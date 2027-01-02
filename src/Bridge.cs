using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace KeroseneSetup
{
    // What the page can ask of the engine. The page never sends a path or an address to use, only the number of an emulator
    // or of a file the player dropped, or the name of a link. Only "commit" and "hookupdate" change an emulator's files. A commit names a review, and does
    // exactly what that review showed: the engine refuses it when any of the files has changed since. "gameget" only writes to
    // the app's own folder, and vicerpf undoes a change of its own that was stopped halfway, whenever it's asked something.
    sealed partial class Bridge
    {
        readonly Discovery discovery;
        readonly List<Build> known = new List<Build>();  // a build's number is its place here, for as long as the app is open
        readonly Builds builds;
        readonly Finds finds;
        internal readonly Saves saves;
        internal Desktop Desk = new Desktop();  // this app itself: its file, and its place in the Start menu
        internal string Beside = AppDomain.CurrentDomain.BaseDirectory;
        SelfUpdate newer;     // a newer version of it, once GitHub has said there is one
        readonly Own own = new Own();
        CancellationTokenSource looking;  // set while the drives are searched
        Release source = new Release();
        Catalog catalog;
        HookRelease hook;
        Tuple<string, List<Target>, Batch> reviewed;        // the last review, until it's done once
        int review;           // and its number
        string backup;        // the last backup folder made here
        CancellationTokenSource stop;  // set for as long as files may be changing
        readonly object gate = new object();

        // The game that was started or found running, and its news, from the thread that watches it.
        Session game;
        readonly Playtime played;
        internal Action<object> Playing = state => {};

        // How much of the app's own update is here, or of vicerpf.
        internal Action<int> Fetched = percent => {};

        // The builds so far, from the search through the drives.
        internal Action<object> Found = emulators => {};

        // Percent and the file being written, from the thread that writes. Uncounted is a step that nobody has a number for, and
        // then its name comes in place of the file.
        internal Action<int, string> Progress = (percent, file) => {};
        internal const int Uncounted = -1;

        internal Bridge(Discovery on = null)
        {
            discovery = on ?? new Discovery(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            played = new Playtime(discovery.Home);
            finds = new Finds(discovery.Home);
            saves = new Saves(discovery, () => known);
            builds = new Builds(discovery) { Hub = finds.Hub };
            // Any build that knows where the game is can say so to one that doesn't.
            builds.Title = () => known.Select(b => Try(b.Title)).FirstOrDefault(at => !String.IsNullOrEmpty(at) && File.Exists(Path.Combine(at, "game_scarlett_master.exe")));
        }

        static T Try<T>(Func<T> read) where T : class
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return null;  // a file that can't be read now
            }
        }

        internal bool Busy
        {
            get { return stop != null; }
        }

        // The app's own update: closing the window stops it, without asking.
        internal bool Renewing { get; private set; }

        // Puts back everything written so far. Doesn't wait for the gate, which the running commit holds.
        internal void Stop()
        {
            try
            {
                var now = stop;
                if (now != null)
                    now.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // It finished just now.
            }
        }

        public object Answer(string ask, Dictionary<string, object> m, string webview)
        {
            if (ask == "cancel")
            {
                Stop();
                return null;
            }
            if (ask == "leavereview")
            {
                LeaveReview(Turn(m));
                return null;
            }
            if (ask == "review" && "game".Equals(m.ContainsKey("mode") ? m["mode"] : null))
                return LookOver(m);
            if (ask == "commit" || ask == "hookupdate")
                return Change(ask, m);
            if (ask == "appupdate")
                return Renew();
            if (ask == "search")
                return Search(m.ContainsKey("again") && true.Equals(m["again"]));
            lock (gate)
                switch (ask)
                {
                case "scan":
                    saves.Mend();  // a restore that a crash cut off
                    return new { version = source.Tag, news = source.News, builtin = Release.Bundled, app = new { version = App.SetupVersion, webview }, emulators = Emulators() };
                case "play":
                    var one = One(m);
                    object small;
                    Files.Require(one.Play != null, one.Name + " can’t be started from here.");
                    Files.Require(game == null || game.Over, "A game is already running.");
                    game = Session.Begin(one, m.TryGetValue("small", out small) && true.Equals(small), played, s => Playing(s.State()));
                    return game.State();
                case "game":
                    // Started from here, or by hand before this app was opened.
                    if (game == null || game.Over)
                    {
                        var programs = known.Where(b => b.Tells).Select(b => new { b, all = (Try(() => b.Games().ToArray()) ?? new string[0]) }).ToList();
                        var runs = programs.Count == 0 ? null : Session.Find(programs.SelectMany(x => x.all).ToList());
                        if (runs != null)
                            game = Session.Join(programs.First(x => x.all.Contains(runs.Item3, Files.CI)).b, played, s => Playing(s.State()));
                    }
                    return game == null || game.Over ? null : game.State();
                case "leave":
                    if (game != null)
                        game.Leave();
                    return null;
                case "launcher":
                    Launch(One(m).Program, "Its launcher isn’t there any more. Search for emulators again.");
                    return null;
                case "setup":
                    Launch(One(m).Setup, "What sets it up isn’t there any more. Search for emulators again.");
                    return null;
                case "root":
                    Open(One(m).Root);
                    return null;
                case "builtin":
                    source = new Release();
                    reviewed = null;
                    return null;
                case "check":
                    source = Release.Latest();
                    newer = SelfUpdate.Newer();
                    return new { version = source.Tag, news = source.News, newApp = newer == null ? null : newer.Version };
                case "start":
                    return Start();
                case "startmenu":
                    Files.Require(!Later(), "A newer version is in your Start menu already.");
                    Desk.Add();
                    SetupLog.Write("app.add version=" + App.SetupVersion);
                    return Start();
                case "catalog":
                    catalog = Workshop.Load(discovery.Home, known.Where(b => b.On != null).Select(b => b.On).ToList());
                    return catalog.Items.Where(i => catalog.RevokedFor(i.Id, i.Version) == null).Select(Item).ToArray();
                case "pulled":
                    // Installed somewhere here, and taken off the Workshop since.
                    return catalog == null ? new object[0]
                         : known.Where(b => b.On != null).SelectMany(b => Workshop.Records(b.On).Values).Select(r => new { r.Id, r.Version, why = catalog.RevokedFor(r.Id, r.Version) })
                                .Where(r => r.why != null).GroupBy(r => r.Id + " " + r.Version).Select(g => new { id = g.First().Id, version = g.First().Version, why = g.First().why.Reason }).ToArray();
                case "near":
                    return Own.Near(Beside).Count;
                case "nearby":
                    return own.Take(Own.Near(Beside), Names(m, "keep"));
                case "startlater":
                    Directory.CreateDirectory(discovery.Home);
                    File.WriteAllText(Desktop.Answer(discovery.Home), App.SetupVersion + "\r\n");
                    return null;
                case "saves":
                    return saves.List();
                case "backups":
                    return Backups.List(discovery.Home, known);
                case "savecopy":
                    return new { made = saves.Make(Word(m, "slot")), list = saves.List() };
                case "restore":
                    return new { before = saves.Restore(Word(m, "slot"), Word(m, "id")), list = saves.List() };
                case "savedrop":
                    saves.Delete(Word(m, "slot"), Word(m, "id"));
                    return saves.List();
                case "switch":
                    object way;
                    Files.Require(m.TryGetValue("on", out way) && way is bool, "On or off?");
                    Switches.Set(Holds(m), Word(m, "file"), (bool)way);
                    return Emulators();
                case "option":
                    object which;
                    Files.Require(m.TryGetValue("on", out which) && which is bool, "On or off?");
                    Switches.Option(Holds(m), Word(m, "name"), (bool)which);
                    return Emulators();
                case "wear":
                    var dressed = Holds(m);
                    string look = Word(m, "look");
                    Files.Require(look != null && Themes(dressed).SelectMany(x => x.Item2).Any(x => x.key == look), "That theme isn’t there any more. Search again.");
                    Switches.Wear(dressed, look);
                    return Emulators();
                case "review":
                    return Review(m);
                case "gamemods":
                    return GameMods(m);
                case "gameget":
                    return GetVicerpf(m);
                case "hook":
                    var on = Holds(m);
                    hook = HookRelease.Latest();
                    // The one Kerosene was released with, when this one is newer. Only for the release in this app: another would have to be downloaded.
                    string tested = source.Tag == Release.Bundled ? HookRelease.VersionOf(source.Payload(on.Family).Data["ViceHook.dll"]) : null;
                    Files.Require(!hook.TooOld(on), on.Name + " needs ViceHook " + on.NeedsHook + " or newer, and that isn’t out yet. The newest one is " + hook.Tag + ".");
                    return new { state = hook.Check(on).ToString(), here = HookRelease.VersionOf(on.Hook), latest = hook.Tag, tested = HookRelease.Newer(hook.Tag, tested) ? tested : null };
                case "licences":
                    return Licences();
                case "log":
                    return Log();
                case "folder":
                    var target = Holds(m);
                    Open(Directory.Exists(target.Mods) ? target.Mods : target.Root);
                    return null;
                case "open":
                    Open(Link(Word(m, "link"), Word(m, "id")));
                    return null;
                }
            throw new InvalidOperationException("Unknown request.");
        }

        // The folder comes from Windows' own dialog, not from the page.
        public object Add(string folder)
        {
            lock (gate)
            {
                // A little way into it: a ZIP often unpacks into a folder of its own.
                var files = new List<string>();
                Seek.For(new[] { folder }, Builds.Marks, f => { lock (files) files.Add(f); }, CancellationToken.None, 3);
                var found = files.Select(builds.At).Where(b => b != null).ToList();
                foreach (var t in discovery.All(folder))
                    if (!found.Any(b => Same(b, t)))
                        found.Add(builds.Bare(t));
                found = Sorted(found);
                finds.Programs.UnionWith(found.Where(b => File.Exists(b.Key)).Select(b => b.Key));
                finds.Save();
                return found.Select(Describe).ToArray();
            }
        }

        // The player's own addons and themes. The paths come from Windows: its dialog, or what was dropped on the window.
        public object Bring(Dictionary<string, object> m, IList<string> paths)
        {
            lock (gate) return own.Take(paths, Names(m, "keep"));
        }

        // The program a player starts a build with, when it wasn't found. Also from Windows' own dialog.
        public object Choose(Dictionary<string, object> m, string program)
        {
            lock (gate)
            {
                var on = One(m);
                var is_ = builds.At(program);
                if (is_ != null && is_.On != null && on.On != null && Files.CI.Equals(is_.On.Mods, on.On.Mods))
                    finds.Programs.Add(is_.Key);
                else
                    finds.Starts[on.Key] = program;
                finds.Save();
                return Emulators();
            }
        }

        static string Word(Dictionary<string, object> m, string name)
        {
            object w;
            return m.TryGetValue(name, out w) ? w as string : null;
        }

        static void Launch(string program, string gone)
        {
            Files.Require(program != null && File.Exists(program), gone);
            using (Process.Start(new ProcessStartInfo(program) { WorkingDirectory = Path.GetDirectoryName(program), UseShellExecute = true }))
            {
            }
        }

        Build One(Dictionary<string, object> m)
        {
            object n;
            Files.Require(m.TryGetValue("target", out n) && n is int && (int)n >= 0 && (int)n < known.Count, "Unknown emulator. Search again.");
            return known[(int)n];
        }

        // For what is about Kerosene's files.
        Target Holds(Dictionary<string, object> m)
        {
            var b = One(m);
            Files.Require(b.On != null, "Kerosene doesn’t support " + b.Name + " yet.");
            return b.On;
        }

        static bool Same(Build b, Target t)
        {
            return b.On != null && Files.CI.Equals(b.On.Mods, t.Mods);
        }

        // One entry for each program, and a mere part of a build only when the build itself isn't there.
        static List<Build> Sorted(IEnumerable<Build> all)
        {
            var l = all.GroupBy(b => b.Key, Files.CI).Select(g => g.First()).ToList();
            return l.Where(b => !b.Weak || !l.Any(o => !o.Weak && (o.Name == b.Name || b.On != null && Same(o, b.On)))).ToList();
        }

        // What the engine knows of, what was found before, and what the player added. Quick: the drives aren't searched.
        object[] Emulators()
        {
            var targets = discovery.Find();
            foreach (var b in known.Where(k => k.On != null && k.On.Exe != null && Directory.Exists(k.On.Root) && !targets.Any(t => Same(k, t))))
            {
                b.On.Refresh();
                targets.Add(b.On);  // a folder the player added
            }
            // A build only the engine knows, which the player added before.
            foreach (var t in finds.Programs.Where(p => !Builds.Marks(Path.GetFileName(p)) && File.Exists(p)).Select(p => Try(() => discovery.Identify(p) ?? discovery.Stranger(p))).ToList())
                if (t != null && !targets.Any(o => Files.CI.Equals(o.Mods, t.Mods)))
                    targets.Add(t);
            var all = finds.Programs.Concat(known.Select(k => k.Key)).Distinct(Files.CI).Where(File.Exists)
                          .AsParallel().AsOrdered().Select(builds.At).Where(b => b != null).ToList();
            foreach (var t in targets)
            {
                if (!all.Any(b => Same(b, t)))
                    all.AddRange(new[] { t.Root, t.Exe == null ? null : Path.GetDirectoryName(t.Root) }.Where(d => d != null && d.Length > 3).SelectMany(d => Try(() => builds.Near(d).ToList()) ?? new List<Build>())
                                     .Where(b => Same(b, t)));
                // A build Kerosene doesn't support, which the engine takes for the one it was made from. Installed there already? Then it's looked after.
                var other = t.Exe == null ? null : all.FirstOrDefault(b => b.On == null && (Files.CI.Equals(b.Root, t.Root) || (Try(() => b.Games().ToArray()) ?? new string[0]).Contains(t.Exe, Files.CI)));
                if (other != null && !t.Installed)
                    continue;
                if (other != null)
                    other.On = t;
                var same = all.Where(b => Same(b, t)).ToList();
                foreach (var b in same)
                {
                    t.Join(b.On);
                    if (t.Strange)
                        t.Name = b.Name;
                    b.On = t;
                }
                // The place in AppData of one with a copy beside its program, which starts first and looks after both.
                if (same.Count == 0 && all.Any(b => b.On != null && b.On.Name == t.Name && b.On.Also.ContainsKey(t.Mods)))
                    continue;
                // Data left in AppData is no build. It counts when Kerosene is there, or a player added it.
                if (same.Count == 0 && (t.Exe != null || t.Installed || known.Any(k => Same(k, t))))
                    all.Add(builds.Bare(t));
            }
            return Sorted(all).Select(Describe).ToArray();
        }

        // Every folder of every drive, for programs of builds. Players keep them anywhere. Only when it's asked for, when it
        // was never done, a week later, or when something that was found is gone.
        object Search(bool again)
        {
            lock (gate)
            {
                bool gone = finds.Programs.RemoveWhere(p => !File.Exists(p)) > 0;
                if (looking != null || !again && !gone && finds.Looked > DateTime.UtcNow.AddDays(-7))
                    return null;
                looking = new CancellationTokenSource();
            }
            try
            {
                var roots = discovery.Places ?? DriveInfo.GetDrives().Where(d => (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady).Select(d => d.Name).ToArray();
                // Those most players use come first, so their builds show up at once.
                var first = discovery.Places != null ? new string[0] : new[] { "Desktop", "Downloads", "Games", "Documents" }.Select(
                    n => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), n)).Where(Directory.Exists).ToArray();
                int count = 0;
                var since = Stopwatch.StartNew();
                Action<string> found = file =>
                {
                    var b = Builds.Real(file) ? builds.At(file) : null;
                    if (b == null || !Builds.Real(b.Key))
                        return;
                    lock (gate)
                        if (finds.Programs.Add(b.Key))
                        {
                            count++;
                            if (since.ElapsedMilliseconds < 1500)
                                return;
                            try
                            {
                                Found(Emulators());
                            }
                            catch (Exception e)
                            {
                                SetupLog.Failure("search", e);  // the window closed, or a file went. The whole list comes at the end
                            }
                            since.Restart();
                        }
                };
                if (first.Length > 0)
                    Seek.For(first, Builds.Marks, found, looking.Token, 5);
                Seek.For(roots, Builds.Marks, found, looking.Token);
                lock (gate)
                {
                    finds.Looked = DateTime.UtcNow;
                    finds.Hub = builds.Hub;
                    finds.Save();
                    SetupLog.Write("search.done builds=" + finds.Programs.Count + " new=" + count);
                    return Emulators();
                }
            }
            finally
            {
                looking = null;
            }
        }

        object Describe(Build b)
        {
            int id = known.FindIndex(k => Files.CI.Equals(k.Key, b.Key));
            if (id < 0)
            {
                id = known.Count;
                known.Add(b);
            }
            else
                known[id] = b;
            string start;
            if (b.Play == null && finds.Starts.TryGetValue(b.Key, out start) && File.Exists(start))
                b.Program = start;
            var t = b.On;
            string folder = Path.GetFileName(b.Root.TrimEnd('\\'));
            if (t == null)
                return new { id, uid = b.Key, name = b.Name, folder, root = b.Root, mods = "", version = "", state = "no", why = b.Why, key = "", play = b.How, launcher = b.Program != null,
                             setup = b.Setup != null, series = b.Series, played = played.Of(b), hook = (string)null, items = new object[0], menu = (object)null };
            string state = "none", why = null, needs = null;
            int c = 0;
            if (t.Installed)
            {
                c = Release.Valid(t.Version) ? Release.Compare(t.Version, source.Tag) : 0;
                state = !Release.Valid(t.Version) ? "unknown" : c < 0 || c == 0 && t.Elsewhere ? "update" : c == 0 ? "ready" : "newer";
            }
            if (t.TooNew(source.Tag) && (state == "none" || Release.Valid(t.Version) && c <= 0))
            {
                // It comes with an update of Kerosene, not of this app. held: one that's too old for this emulator is in there,
                // put in by hand. It can only go.
                needs = t.Since.Split('-')[0];
                why = t.Name + " needs Kerosene " + needs + " or newer, and this app has " + source.Tag.Split('-')[0] + ". Check for updates on Home. Once " + needs + " is out, you can " + (state == "none" ? "install" : "update") + " it here. " +
                      (state == "none" ? "You can start the game already." : "The one that’s in there now may not work.");
                state = state == "none" ? "no" : "held";
            }
            // spare: its launcher starts another copy. moved: up to date, but in a folder its newer versions don't look in.
            return new { id, uid = b.Key, name = b.Name, folder, root = b.Root, mods = t.Mods, version = t.Version ?? "", state, why, needs, key = t.Strange ? "" : t.Key, spare = t.Spare, moved = state == "update" && c == 0,
                         play = b.How, launcher = b.Program != null, setup = b.Setup != null, series = b.Series, played = played.Of(b),
                         hook = HookRelease.VersionOf(t.Hook), items = t.Installed ? Mods(t) : new object[0], stopped = t.Installed && !Switches.All(t),
                         menu = !t.Installed ? null : (object)new { update_check = Plan.ReadOption(t, "update_check", true), has_workshop = Switches.HasWorkshop(t), workshop = Switches.Online(t),
                                                                    check_start = Plan.ReadOption(t, "workshop_check_start", true),
                                                                    themes = Plan.ReadOption(t, "workshop_auto_themes", true), addons = Plan.ReadOption(t, "workshop_auto_addons", false) } };
        }

        // The themes Kerosene brings along, such as neon_glass.ini.
        static readonly HashSet<string> Included = new HashSet<string>(Entries("mods/Kerosene/themes/"), Files.CI);
        static IEnumerable<string> Entries(string folder)
        {
            using (var zip = new ZipArchive(new MemoryStream(Release.Resource("larp.zip"))))
                return zip.Entries.Where(e => e.FullName == folder + e.Name).Select(e => e.Name).ToArray();
        }

        // A theme's own name, or its file's.
        static string ThemeName(string at)
        {
            string ini = Directory.Exists(at) ? Path.Combine(at, "theme.ini") : at;
            var m = new FileInfo(ini).Length > 1 << 20 ? Match.Empty : Regex.Match(File.ReadAllText(ini), @"(?im)^\s*name\s*=\s*(.{1,80}?)\s*$");
            return m.Success ? m.Groups[1].Value : Path.GetFileNameWithoutExtension(at);
        }

        // The Workshop's list of installs, then what the player put there: addons in the mods folder, and themes.
        static object[] Mods(Target t)
        {
            var records = Workshop.Records(t).Values.ToList();
            var off = Switches.Off(t.Text(t.Settings));
            var list = records.Where(r => r.Type == "addon").Select(r => Addon(t, r, r.Files.Select(f => f.Path).FirstOrDefault(f => Regex.IsMatch(f, @"^[^\\/]+\.asi$", RegexOptions.IgnoreCase)), off)).ToList();
            list.AddRange(Loose(t).Select(file => Addon(t, null, file, off)));
            foreach (var x in Themes(t))
                list.Add(new { name = x.Item1.Name, type = "theme", version = x.Item1.Version ?? "", ws = x.Item1.Id, kit = x.Item3, looks = x.Item2, worn = x.Item2.Any(l => l.worn) });
            return list.ToArray();
        }

        // The addons the player put there. Bogdy Menu belongs to its build.
        internal static List<string> Loose(Target t)
        {
            var listed = new HashSet<string>(Workshop.Records(t).Values.SelectMany(r => r.Files).Select(f => f.Path.Replace('/', '\\')), Files.CI);
            return (Try(() => Directory.Exists(t.Mods) ? Directory.GetFiles(t.Mods, "*.asi") : new string[0]) ?? new string[0])
                .Where(f => !Files.CI.Equals(f, t.Asi)).Select(Path.GetFileName).Where(f => !listed.Contains(f) && !(t.Name == Discovery.Bogdy && Files.CI.Equals(f, "BogdyMenu.asi"))).ToList();
        }

        // Every theme there: the Workshop's, the player's, those Kerosene brings, and its own looks. Each with the looks in it.
        internal static List<Tuple<WorkshopRecord, Switches.Look[], bool>> Themes(Target t)
        {
            string wearing = Switches.Wearing(t.Text(t.Settings));
            var list = new List<Tuple<WorkshopRecord, Switches.Look[], bool>>();
            foreach (var r in Workshop.Records(t).Values.Where(r => r.Type == "theme"))
            {
                string at = Path.Combine(t.Mods, @"Kerosene\workshop\themes", r.Id);
                list.Add(Tuple.Create(r, Try(() => Switches.Looks(wearing, "ws:" + r.Id + "/", Directory.GetFiles(at, "*.ini"), ThemeName)) ?? new Switches.Look[0], false));
            }
            string themes = Path.Combine(t.Mods, @"Kerosene\themes");
            foreach (string at in Try(() => Directory.GetDirectories(themes).Where(d => File.Exists(Path.Combine(d, "theme.ini"))).Concat(Directory.GetFiles(themes, "*.ini")).ToArray()) ?? new string[0])
            {
                string name = Try(() => ThemeName(at)) ?? Path.GetFileNameWithoutExtension(at), file = Path.GetFileName(at);
                list.Add(Tuple.Create(new WorkshopRecord { Name = name }, Switches.Looks(wearing, Directory.Exists(at) ? "dir:" + file + "/" : "", new[] { Directory.Exists(at) ? "theme.ini" : at }, f => name), Included.Contains(file)));
            }
            list.Add(Tuple.Create(new WorkshopRecord { Name = "Kerosene’s own looks" }, Switches.Looks(wearing), true));
            return list;
        }

        // sw: can it be switched? "yes", "once" after the game ran with it, or "no" when it isn't one of Kerosene's kind.
        static object Addon(Target t, WorkshopRecord r, string file, List<string> off)
        {
            string at = file == null ? null : Path.Combine(t.Mods, file), id = null;
            var f = new Switches.Facts();
            try
            {
                if (at != null && File.Exists(at))
                {
                    f = Switches.Of(at);
                    id = Switches.Id(t, at);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            return new { name = r != null ? r.Name : String.IsNullOrEmpty(f.Name) ? Path.GetFileNameWithoutExtension(file) : f.Name, type = "addon", version = r != null ? r.Version : f.Version, ws = r == null ? null : r.Id,
                         worn = false, file, id, off = id != null && off.Contains(id), needs = f.Needs, sw = id != null ? "yes" : f.Addon ? "once" : "no" };
        }

        object Item(WorkshopItem i)
        {
            // at: the same as no, for each version that's installed here.
            var versions = known.Where(b => b.On != null && b.On.Installed).Select(b => b.On.Version).Distinct();
            return new { id = i.Id, type = i.Type, name = i.Name, author = i.Author, summary = i.Summary, description = i.Description, version = i.Version,
                         changelog = i.Changelog, thumb = i.Thumb, size = i.Size, downloads = i.Downloads, updated = (i.Updated ?? "").Split('T')[0],
                         featured = i.Featured, reviewed = i.Reviewed, tags = i.Tags, no = Workshop.Incompatible(i, source.Tag),
                         at = versions.ToDictionary(v => v, v => Workshop.Incompatible(i, v)), page = !String.IsNullOrEmpty(i.Page),
                         needs = Workshop.Needs(i).Select(id => { var n = catalog.FindAddon(id); return n == null ? id : n.Name; }).ToArray() };
        }

        // The engine works out every file change and writes none of them. What it found waits for a commit with its number.
        object Review(Dictionary<string, object> m)
        {
            reviewed = null;
            Mode mode;
            object ids;
            if ("back".Equals(m.ContainsKey("mode") ? m["mode"] : null))
            {
                Files.Require(m.TryGetValue("targets", out ids) && ids is object[] && ((object[])ids).Length > 0, "Choose an emulator.");
                var there = ((object[])ids).Select(n => Holds(new Dictionary<string, object> { { "target", n } })).GroupBy(t => t.Mods, Files.CI).Select(g => g.First()).ToList();
                return Reviewed("back", there, Backups.Back(discovery.Home, Word(m, "backup"), known, there));
            }
            Files.Require(m.ContainsKey("mode") && Regex.IsMatch(m["mode"] as string ?? "", "^[a-z]+$") &&
                              Enum.TryParse((string)m["mode"], true, out mode), "Unknown task.");
            mode = (Mode)Enum.Parse(typeof(Mode), (string)m["mode"], true);
            Files.Require(m.TryGetValue("targets", out ids) && ids is object[], "Choose an emulator.");
            var on = ((object[])ids).Select(n => Holds(new Dictionary<string, object> { { "target", n } }))
                                           .GroupBy(t => t.Mods, Files.CI).Select(g => g.First()).ToList();  // several builds can share one mods folder
            var add = mode == Mode.Addons || mode == Mode.Install ? Names(m, "items") : new List<string>();
            var mine = own.Pick(mode == Mode.Addons || mode == Mode.Install ? Names(m, "own") : new List<string>());
            var ws = new WorkshopChanges();
            var along = new List<Tuple<WorkshopItem, string>>();
            if (mode == Mode.Addons)
                ws.Remove.UnionWith(Names(m, "remove"));
            if (mode != Mode.Addons && mode != Mode.Remove && source.Tag != Release.Bundled)
                try
                {
                    foreach (string family in on.Select(t => t.Family).Distinct())
                        source.Payload(family);
                }
                catch (Exception e)
                {
                    SetupLog.Failure("release.download", e);
                    throw new IOException("Kerosene " + source.Tag + " couldn't be downloaded and checked. Nothing was changed.\n" + e.Message, e);
                }
            if (add.Count > 0)
            {
                // The signed list again: something that changed or was taken off since it was picked is caught here.
                var was = catalog;
                var now = Workshop.Load(discovery.Home, on);
                foreach (string id in add)
                {
                    var item = (was ?? now).Find(id);
                    Files.Require(item != null, "The Workshop doesn't have " + id + " any more.");
                    ws.Install.Add(item);
                }
                Workshop.Recheck(ws, now);
                catalog = now;
                along = Shop.Along(ws, now, on, t => mode == Mode.Addons ? t.Version : source.Tag, mine);
                foreach (var item in ws.Install)
                    ws.Data[item.Id] = Workshop.Download(item, null);
            }
            ws.Catalog = catalog;
            var drop = mode == Mode.Addons ? Names(m, "drop") : new List<string>();
            Files.Require(drop.Count == 0 && ws.Remove.Count == 0 || add.Count + mine.Addons.Count + mine.Themes.Count == 0, "Add or remove, one at a time.");
            SetupLog.Write("review.start mode=" + mode + " targets=" + on.Count + " workshop=" + ws.Install.Count + " own=" + (mine.Addons.Count + mine.Themes.Count) + " remove=" + (ws.Remove.Count + drop.Count));
            if (drop.Count + ws.Remove.Count > 0)
            {
                Files.Require(on.Count == 1, "Choose one emulator.");
                object data;
                var batch = ws.Remove.Count > 0 ? new Plan(discovery.Home, source, mode, on, new List<Addon>(), null, null, null, null, ws).Batch : new Batch(discovery.Home);
                var saved = Removing.Add(on[0], drop, ws.Remove, m.TryGetValue("data", out data) && true.Equals(data), batch);
                return Reviewed("Drop", on, batch, saved.Files == 0 ? null : new { files = saved.Files, size = saved.Size, folders = saved.Folders });
            }
            Own.Twice(mine, ws);
            var looks = Shop.Looks(ws, mine.Themes);
            var wear = looks.FirstOrDefault(l => l.key == Word(m, "wear"));  // one that's off the list again counts as none
            var worn = wear == null ? null : mine.Themes.FirstOrDefault(t => t.Key == wear.key);
            if (wear != null && worn == null)
            {
                ws.Wear = wear.key;
                ws.WearName = wear.name;
            }
            // Two of Kerosene's own settings can be chosen along with it. What wasn't touched stays, on each emulator.
            object set, menu = mode != Mode.Install ? null : new { update_check = Common(on, t => Plan.CheckEnabled(t)), workshop = Common(on, Switches.Online) };
            var chosen = mode == Mode.Install && m.TryGetValue("menu", out set) ? set as Dictionary<string, object> : null;
            ws.Consent = Choice(chosen, "workshop");
            var plan = new Plan(discovery.Home, source, mode, on, mine.Addons, Choice(chosen, "update_check"), null, mine.Themes, worn, ws);
            plan.Targets.ForEach(t => Own.Check(t, mine, ws, plan.Batch));
            return Reviewed(mode.ToString(), plan.Targets, plan.Batch, null, along.Select(a => new { id = a.Item1.Id, need = a.Item2 }).ToArray(), looks, wear == null ? null : wear.key, menu);
        }

        // null when they aren't all the same.
        static bool? Common(List<Target> on, Func<Target, bool> read)
        {
            var l = on.Select(read).Distinct().ToList();
            return l.Count == 1 ? l[0] : (bool?)null;
        }

        static bool? Choice(Dictionary<string, object> of, string name)
        {
            object v;
            return of != null && of.TryGetValue(name, out v) ? v as bool? : null;
        }

        object Reviewed(string what, List<Target> on, Batch batch, object saved = null, object along = null, List<Switches.Look> looks = null, string wear = null, object menu = null)
        {
            SetupLog.Write("review.ready changes=" + batch.Changes.Count + " warnings=" + batch.Warnings.Count);
            reviewed = Tuple.Create(what, on, batch);
            return new { plan = ++review, saved, along = along ?? new object[0], looks = looks ?? new List<Switches.Look>(), wear, menu, notes = batch.Notes.Distinct(), warnings = batch.Warnings.Distinct(),
                         changes = batch.Changes.Select(c => new { what = c.After == null ? "Remove" : c.Before == null ? "Add" : "Replace", path = c.Path }) };
        }

        static List<string> Names(Dictionary<string, object> m, string key)
        {
            object l;
            return m.TryGetValue(key, out l) && l is object[] ? ((object[])l).OfType<string>().Distinct().ToList() : new List<string>();
        }

        // Whether the copy in the Start menu is newer than this one.
        bool Later()
        {
            Version there;
            return Version.TryParse(Desk.There ?? "", out there) && there > new Version(App.SetupVersion);
        }

        // state: "no" when Windows Search can't find it, "here" when it's this very app, "newer", or "other" for an older one
        // or another build. busy: ask again in a moment. replaced: the older version this one took the place of just now.
        object Start()
        {
            return new { state = !Desk.Installed ? "no" : Later() ? "newer" : !Desk.Linked ? "no" : Desk.Same ? "here" : "other", version = Desk.There, running = Desk.Running,
                         asked = Desktop.Asked(discovery.Home), busy = Desktop.Settling, replaced = Desktop.Replaced };
        }

        // The app's own update. Nothing else can start meanwhile. Once it says done, the new version runs and waits for this
        // window to close. Until the download is whole it can be stopped, and any failure leaves this version in place.
        object Renew()
        {
            using (var mine = new CancellationTokenSource())
            {
                Files.Require(Interlocked.CompareExchange(ref stop, mine, null) == null, "Wait until the other task is done.");
                try
                {
                    Renewing = true;
                    SelfUpdate to;
                    lock (gate)
                    {
                        Files.Require(game == null || game.Over, "Close the game first.");
                        to = newer;
                    }
                    Files.Require(to != null, "Check for updates first.");
                    int last = -1;
                    var bytes = to.Download((got, all) =>
                    {
                        mine.Token.ThrowIfCancellationRequested();
                        int percent = all > 0 ? (int)Math.Min(99, got * 100 / all) : 0;
                        if (percent != last)
                            Fetched(last = percent);
                    });
                    mine.Token.ThrowIfCancellationRequested();
                    Fetched(100);
                    to.Apply(Desk.Source, bytes);
                    SetupLog.Write("app.updated version=" + to.Version);
                    return new { done = true };
                }
                catch (OperationCanceledException)
                {
                    return new { done = false };
                }
                catch (Exception e)
                {
                    SetupLog.Failure("app.update", e);
                    throw;
                }
                finally
                {
                    Renewing = false;
                    stop = null;
                }
            }
        }

        // Everything that changes an emulator's files goes through here, one at a time.
        object Change(string ask, Dictionary<string, object> m)
        {
            using (var mine = new CancellationTokenSource())
            {
                Files.Require(Interlocked.CompareExchange(ref stop, mine, null) == null, "Wait until the other task is done.");
                try
                {
                    lock (gate)
                    {
                        if (ask == "hookupdate")
                        {
                            var on = Holds(m);
                            Files.Require(hook != null, "Check ViceHook first.");
                            return Write("vicehook", new List<Target> { on }, Plan.UpdateHook(discovery.Home, on, hook), mine.Token);
                        }
                        object n;
                        var plan = reviewed;
                        Files.Require(plan != null && m.TryGetValue("plan", out n) && n is int && (int)n == review, "Look over the changes again first.");
                        reviewed = null;
                        if (plan.Item1 == "game")
                            return WriteGame(plan.Item2[0], plan.Item3, mine.Token);
                        return Write(plan.Item1, plan.Item2, plan.Item3, mine.Token);
                    }
                }
                finally
                {
                    stop = null;
                }
            }
        }

        object Write(string what, List<Target> on, Batch batch, CancellationToken cancel)
        {
            Exception problem = null;
            SetupLog.Write("install.start mode=" + what + " changes=" + batch.Changes.Count);
            try
            {
                on.ForEach(t => t.CheckClosed());
                batch.Commit((percent, file) => Progress(percent, file), cancel);
                if (what == "Drop")
                    on.ForEach(t => Removing.Tidy(t, batch));
                SetupLog.Write("install.done mode=" + what + " changes=" + batch.Changes.Count + " verified=true");
            }
            catch (Exception e)
            {
                SetupLog.Failure("install", e);
                problem = e is IOException && e.InnerException != null ? e.InnerException : e;  // Commit wraps it with its own report
            }
            bool kept = batch.Changes.Count > 0 && Directory.Exists(batch.Backup);
            if (kept)
                backup = batch.Backup;
            object[] now = null;
            try
            {
                now = Emulators();
            }
            catch (Exception e)
            {
                SetupLog.Failure("scan", e);  // what was written is written: the page searches again
            }
            return new { done = problem == null, cancelled = problem is OperationCanceledException, error = problem == null ? null : problem.Message,
                         stuck = batch.Stuck, backup = kept, emulators = now };
        }

        static object Licences()
        {
            var names = new[] { "Kerosene-LICENSE.txt", "ViceHook-LICENSE.txt", "THIRD-PARTY.txt", "SDL3-LICENSE.txt", "ViceHook-NOTICE.md" };
            var titles = new[] { "Kerosene", "ViceHook", "Third parties", "SDL3", "ViceHook notice", "Fonts", "WebView2", "Icons" };
            using (var zip = new ZipArchive(new MemoryStream(Release.Resource("larp.zip"))))
                return names.Select(n =>
                {
                    using (var r = new StreamReader(zip.GetEntry("licenses/" + n).Open())) return r.ReadToEnd();
                }).Concat(new[] { "fonts-OFL.txt", "webview2-LICENSE.txt", "lucide-LICENSE.txt" }.Select(n => Files.Utf8.GetString(Release.Resource(n)))).Select((text, i) => new { name = titles[i], text }).ToArray();
        }

        string Log()
        {
            var logs = new DirectoryInfo(Path.Combine(discovery.Home, "Logs"));
            var last = logs.Exists ? logs.GetFiles("*.log").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault() : null;
            if (last == null)
                return "";
            using (var r = new StreamReader(new FileStream(last.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                return r.ReadToEnd();
        }

        string Link(string name, string id)
        {
            switch (name)
            {
            case "item":
                var item = catalog == null ? null : catalog.Find(id);
                Files.Require(item != null && !String.IsNullOrEmpty(item.Page), "It has no page.");
                return item.Page;  // the signed list only has pages on kerosene.gg
            case "logs": return Path.Combine(discovery.Home, "Logs");
            case "guide": return "https://kerosene.gg/docs/#install";
            case "releases": return Release.Project + "/tag/v" + source.Tag;
            case "source": return SelfUpdate.Project;
            case "discord": return "https://discord.gg/sDN7XhsYy7";
            case "fluxer": return "https://fluxer.gg/FzUNNmdM";
            case "apps": return "ms-settings:appsfeatures";
            case "appnews": return SelfUpdate.Project + "/releases/tag/v" + (newer == null ? App.SetupVersion : newer.Version);
            case "appget": return SelfUpdate.Project + "/releases/latest";
            case "kofi": return "https://ko-fi.com/kerosenemenu";
            case "backups": return discovery.Home;
            case "keptfiles": return Backups.At(discovery.Home);
            case "backup": return backup ?? discovery.Home;
            case "hooksaves": return saves.Folder("hooks");
            case "mysaves": return saves.Folder("own");
            }
            throw new InvalidOperationException("Unknown link.");
        }

        static void Open(string what)
        {
            Files.Require(what.StartsWith("https://", StringComparison.Ordinal) || what == "ms-settings:appsfeatures" || Directory.Exists(what), "That folder isn't there yet.");
            using (Process.Start(new ProcessStartInfo(what) { UseShellExecute = true }))
            {
            }
        }
    }
}
