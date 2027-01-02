using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // A mod for vicerpf: a ZIP or a folder with a vicerpf-mod.json in it. Only its name is read here. vicerpf checks the rest.
    sealed class GameFile
    {
        public string Id, Path, Name, Version;
        public bool Plugin;  // it has an .asi too, which vicerpf leaves alone

        // null when it's something else.
        public static GameFile Open(string path)
        {
            if (String.IsNullOrWhiteSpace(path))
                return null;
            path = Files.Full(path);
            if (!Directory.Exists(path) && !(File.Exists(path) && Files.CI.Equals(System.IO.Path.GetExtension(path), ".zip")))
                return null;
            string list = null;
            bool plugin = false;
            try
            {
                if (Directory.Exists(path))
                {
                    // A little way into it: a ZIP often unpacks into a folder of its own.
                    var near = new List<string> { path };
                    for (int deep = 0, from = 0; deep < 2; deep++)
                    {
                        int to = near.Count;
                        for (; from < to && near.Count < 1000; from++)
                            near.AddRange(Directory.GetDirectories(near[from]));
                    }
                    string at = near.Select(d => System.IO.Path.Combine(d, Vicerpf.ModFile)).FirstOrDefault(File.Exists);
                    if (at == null)
                        return null;
                    list = new FileInfo(at).Length > Most ? "" : Files.Utf8.GetString(Files.Read(at, Most));
                    plugin = near.Any(d => Directory.GetFiles(d, "*.asi").Length > 0);
                }
                else
                    using (var zip = new ZipArchive(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                    {
                        var at = zip.Entries.FirstOrDefault(e => Files.CI.Equals(e.Name, Vicerpf.ModFile));
                        if (at == null)
                            return null;
                        plugin = zip.Entries.Any(e => e.Name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase));
                        using (var r = new StreamReader(at.Open()))
                            list = at.Length > Most ? "" : r.ReadToEnd();
                    }
            }
            catch (InvalidDataException)
            {
                if (list == null)
                    return null;  // no ZIP, or a damaged one
            }
            var found = new GameFile { Path = path, Name = System.IO.Path.GetFileNameWithoutExtension(path), Version = "", Plugin = plugin };
            try
            {
                var about = new JavaScriptSerializer { MaxJsonLength = Most }.Deserialize<Dictionary<string, object>>(list.TrimStart('\uFEFF')) ?? new Dictionary<string, object>();
                object word;
                if (about.TryGetValue("name", out word) && word is string && ((string)word).Trim().Length > 0)
                    found.Name = Short((string)word);
                if (about.TryGetValue("version", out word) && word is string)
                    found.Version = Short((string)word);
            }
            catch (ArgumentException)
            {
                // vicerpf says what's wrong with it.
            }
            catch (InvalidOperationException)
            {
            }
            return found;
        }
        const int Most = 16 * 1024 * 1024;

        static string Short(string s)
        {
            s = s.Trim();
            return s.Length > 80 ? s.Substring(0, 80) : s;
        }

        // Tells whether any of its files changed since. A mod can be gigabytes, so it goes by size and time.
        public static string Stamp(string path)
        {
            var files = Directory.Exists(path) ? new DirectoryInfo(path).GetFiles("*", SearchOption.AllDirectories) : new[] { new FileInfo(path) };
            Files.Require(files.Length > 0 && files.All(f => f.Exists), "The mod isn’t there any more:\n" + path);
            return Files.Hash(Files.Utf8.GetBytes(String.Join("\n", files.OrderBy(f => f.FullName, StringComparer.Ordinal).Select(f => f.FullName + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks))));
        }
    }

    // Mods that change the game's own files, which vicerpf puts into an emulator (src/Vicerpf.cs). They're looked over and
    // done the same way as everything else: the review adds nothing to the emulator, and a commit does what it showed. Two
    // things are written before that. The app's own folder gets the newest vicerpf, once the player asked for the first one.
    // And vicerpf itself undoes a change that was stopped halfway, whenever it's asked something.
    sealed partial class Bridge
    {
        // What the last review of a game mod found. It goes with "reviewed".
        sealed class GameTask
        {
            public string What, Name, Game, Path, Stamp, Mods;
            public bool Anyway;
        }
        GameTask task;

        Vicerpf Rpf
        {
            get { return new Vicerpf(discovery.Home); }
        }

        // The builds the engine takes for the same emulator aren't all the same, so both have to say yes.
        static readonly HashSet<string> GameBuilds = new HashSet<string> { "LARP", "LarpCity", "VODKA", "VIctory", "VIctory-NVIDIA", "Foxhound", "Ocean Drive", "VIctory / foxhound / Ocean Drive" };
        static bool TakesGameMods(Build b)
        {
            return b.On != null && GameBuilds.Contains(b.Name) && Vicerpf.Works(b.On);
        }

        // The game's folder, which vicerpf reads the original files from: the one the emulator is set to, or the one the player
        // chose. Other builds only count when they all have the same one, as two can be two versions of the game.
        string GameFolder(Build b)
        {
            string own = GameAt(b);
            if (own != null)
                return own;
            string chosen = Chosen(b);
            if (chosen != null)
                return chosen;
            var others = known.Select(GameAt).Where(f => f != null).Distinct(Files.CI).ToList();
            return others.Count == 1 ? others[0] : null;
        }

        // null when it isn't set, when the game isn't there, and when the app can't use that place, like one on a network drive.
        static string GameAt(Build b)
        {
            return Try(() =>
            {
                string folder = b.Title();
                return Vicerpf.IsGame(folder) ? Files.Full(folder) : null;
            });
        }

        // Whether there are files for the mod loader that aren't vicerpf's. Only asked when no mod is left in its list, so all
        // that vicerpf can still have there is what it couldn't remove.
        static bool OwnGameFiles(Target t, IEnumerable<string> leftovers)
        {
            string loose = Path.Combine(t.Mods, "loose");
            try
            {
                var old = leftovers.Select(f => Path.Combine(t.Mods, "rpf", f));
                return Vicerpf.Archives(t).Any(f => !old.Contains(f.FullName, Files.CI)) ||
                       Directory.Exists(loose) && Directory.EnumerateFiles(loose, "*", SearchOption.AllDirectories).Any();
            }
            catch (Exception)
            {
                return true;  // the mod loader does no harm without them
            }
        }

        // What the page shows of them. vicerpf only runs when it's here and there is something to read.
        object GameMods(Dictionary<string, object> m)
        {
            var b = One(m);
            if (!TakesGameMods(b))
                return new { works = false };
            var t = b.On;
            string here = Rpf.Version, game = GameFolder(b);
            bool used = Vicerpf.Used(t);
            var list = here != null && used ? Rpf.List(t, game) : new GameMods();
            bool loader = File.Exists(Vicerpf.LoaderOf(t));
            return new { works = true, here, used, game, chosen = game != null && game == Chosen(b) && GameAt(b) == null, mods = list.Mods.Select(x => new { name = x.Name, version = x.Version, off = x.Off }), conflicts = list.Conflicts, leftovers = list.Leftovers.Count,
                         unfinished = list.Unfinished, outdated = list.Outdated, loader = list.Mods.Count == 0 || !list.Mods.Any(x => !x.Off) ? "" : !loader ? "gone" : Rpf.IsKept(Vicerpf.LoaderOf(t)) ? "" : "other" };
        }

        object GetVicerpf(Dictionary<string, object> m)
        {
            Files.Require(TakesGameMods(One(m)), "Game mods don’t work there yet.");
            Rpf.Fetch(Fetched);
            return GameMods(m);
        }

        // The page waits for one review of a game mod at most. vicerpf can read a big mod for a while, and nothing else is
        // answered meanwhile. So it stops when the page doesn't need it any more.
        // The page counts its reviews and says which one it left, as its requests can get here in another order.
        readonly object turns = new object();
        CancellationTokenSource reading;
        int turn, left;

        // Without a number it's whichever there is, and the page counts from the start again.
        internal void LeaveReview(int last = 0)
        {
            lock (turns)
            {
                if (reading != null && (last == 0 || turn <= last))
                    reading.Cancel();
                left = last == 0 ? 0 : Math.Max(left, last);
                if (last == 0)
                    turn = 0;
            }
        }

        static int Turn(Dictionary<string, object> m)
        {
            object n;
            return m.TryGetValue("turn", out n) && n is int ? (int)n : 0;
        }

        object LookOver(Dictionary<string, object> m)
        {
            using (var mine = new CancellationTokenSource())
            {
                int now = Turn(m);
                lock (turns)
                {
                    if (now > 0 && (now <= left || now < turn))
                        throw new OperationCanceledException();  // left before it got here, or a newer one is here
                    if (reading != null)
                        reading.Cancel();
                    reading = mine;
                    turn = now;
                }
                try
                {
                    lock (gate)
                    {
                        mine.Token.ThrowIfCancellationRequested();
                        reviewed = null;
                        return ReviewGame(m, mine.Token);
                    }
                }
                finally
                {
                    lock (turns)
                        if (reading == mine)
                            reading = null;
                }
            }
        }

        object ReviewGame(Dictionary<string, object> m, CancellationToken cancel)
        {
            object ids;
            Files.Require(m.TryGetValue("targets", out ids) && ids is object[] && ((object[])ids).Length == 1, "Choose one emulator.");
            var b = One(new Dictionary<string, object> { { "target", ((object[])ids)[0] } });
            string what = Word(m, "task"), name = Word(m, "name");
            Files.Require(new[] { "add", "remove", "off", "on", "rebuild" }.Contains(what), "Unknown task.");
            Files.Require(TakesGameMods(b), "The app doesn’t add game mods on " + b.Name + " yet. So far the app adds them on LarpCity, VODKA, the VIctory builds, and a LARP that’s new enough to load mods.");
            var t = b.On;
            Files.Require(what != "add" || t.Installed, "Install Kerosene on " + b.Name + " first.");
            t.CheckClosed();
            string game = GameFolder(b);
            Files.Require(game != null, "The app doesn’t know where your game is. Set the game’s folder in " + b.Name + ", then try again.");
            Files.Require(Rpf.Version != null, "Get vicerpf first.");
            var batch = new Batch(discovery.Home);
            SetupLog.Write("review.start mode=game-" + what);

            // Taking something away has to work without GitHub, and with the vicerpf that put it there.
            string news = what == "add" || what == "on" || what == "rebuild" ? Rpf.Fetch(Fetched, cancel) : null;
            var list = Rpf.Ready(t, game, cancel);
            var now = new GameTask { What = what, Name = name, Game = game, Mods = Now(t, list) };
            List<GameWrite> writes = null;
            string version = "";
            if (what == "add")
            {
                var file = own.Game(Word(m, "own"));
                now.Path = file.Path;
                now.Stamp = GameFile.Stamp(file.Path);
                var look = Rpf.Look(t, game, file.Path, cancel);
                now.Name = look.Name;
                now.Anyway = look.OtherGame;
                version = look.Version;
                var had = list.Mods.FirstOrDefault(x => Files.CI.Equals(x.Name, look.Name));
                if (had != null)
                    batch.Notes.Add("This takes the place of " + Named(had.Name, had.Version) + ", which is there now. To go back to that one, add its ZIP again.");
                if (file.Plugin)
                    batch.Notes.Add("There’s an .asi file in it too, and that isn’t added with it. If the mod’s page says you need it, take that file out and add it on its own.");
                batch.Warnings.AddRange(look.Warnings);
                writes = look.Writes;
            }
            else if (what != "rebuild")
            {
                var mod = list.Mods.FirstOrDefault(x => x.Name == name);
                Files.Require(mod != null, "That mod isn’t there any more. Open this page again.");
                Files.Require(what == "remove" || mod.Off == (what == "on"), mod.Name + " is " + (mod.Off ? "off" : "on") + " already.");
                version = mod.Version;
            }
            else
                Files.Require(list.Mods.Count > 0 || list.Leftovers.Count > 0, "There are no game mods to rebuild.");
            if (writes == null || writes.Any(w => w.Path.StartsWith(@"rpf\", StringComparison.OrdinalIgnoreCase)))
                batch.Notes.Add("vicerpf rebuilds the game archives this changes, inside the mods folder. That can take a few minutes with a big mod.");
            batch.Notes.Add("It’s built from the game in " + game + ". The files there stay as they are.");
            foreach (var w in (writes ?? new List<GameWrite>()).Where(w => w.Change == "moved"))
                batch.Notes.Add("The " + w.From + " that’s there now isn’t vicerpf’s. It’s kept as " + w.Path + ".");
            if (news != null)
                batch.Notes.Add(news);

            string loader = Vicerpf.LoaderOf(t);
            if (what == "add" || what == "on" || what == "rebuild" && list.Mods.Any(x => !x.Off))
                batch.Put(loader, Rpf.LoaderBytes());
            else if (File.Exists(loader) && (what == "remove" ? list.Mods.Count == 1 : what == "rebuild" && list.Mods.Count == 0 && !OwnGameFiles(t, list.Leftovers)))
                if (Rpf.IsOurs(loader))
                    batch.Put(loader, null);  // nothing is left for it to do
                else
                    batch.Notes.Add("vicerpf_mods.dll stays: it isn’t the one this app put there.");
            SetupLog.Write("review.ready changes=" + batch.Changes.Count + " warnings=" + batch.Warnings.Count);
            task = now;
            reviewed = Tuple.Create("game", new List<Target> { t }, batch);
            return new { plan = ++review, name = now.Name, version, listed = writes != null, notes = batch.Notes.Distinct(), warnings = batch.Warnings.Distinct(),
                         changes = batch.Changes.Select(c => new { what = c.After == null ? "Remove" : c.Before == null ? "Add" : "Replace", path = c.Path })
                                       .Concat((writes ?? new List<GameWrite>()).Select(w => new { what = What(w, writes), path = t.Mods + "\\" + w.Path })) };
        }

        // The game mods as they are now, for the review and again before anything is written. Without it the app can't tell
        // whether they changed in between.
        static string Now(Target t, GameMods list)
        {
            string now = Vicerpf.State(t, list);
            Files.Require(now != null, "The app couldn’t read every file of the game mods there. Nothing was changed. Close the game and try again.");
            return now;
        }

        // A file that takes the name of one that moved replaces it, as the player sees it.
        static string What(GameWrite w, List<GameWrite> all)
        {
            return w.Change == "removed" ? "Remove" : w.Change == "replaced" || all.Any(x => x.Change == "moved" && Files.CI.Equals(x.From, w.Path)) ? "Replace" : "Add";
        }

        static string Named(string name, string version)
        {
            return String.IsNullOrEmpty(version) ? name : name + " " + version;
        }

        // The mod loader first, as that's quick to put back, then vicerpf, which does all of its part or nothing.
        // vicerpf only counts while it writes an archive, and a small mod is in before it says anything. So the page hears each
        // step by name, and a number when there is one.
        object WriteGame(Target t, Batch batch, CancellationToken cancel)
        {
            var now = task;
            Exception problem = null;
            var said = new List<string>();
            bool placed = false;
            Action<int, string> status = (percent, archive) => Progress(percent, archive);
            Action<string> step = name => Progress(Uncounted, name);
            SetupLog.Write("install.start mode=game-" + now.What + " changes=" + batch.Changes.Count);
            try
            {
                step("check");
                t.CheckClosed();
                Files.Require(now.Path == null || GameFile.Stamp(now.Path) == now.Stamp, "The mod changed since you looked it over. Review it again.");
                Files.Require(Now(t, Rpf.Ready(t, now.Game, cancel)) == now.Mods, "The game mods there changed since you looked this over. Review it again.");
                if (batch.Changes.Count > 0)
                    step("loader");
                batch.Commit((percent, file) => {}, cancel);
                placed = true;
                step("build");
                said = now.What == "add" ? Rpf.Add(t, now.Game, now.Path, now.Anyway, status, cancel)
                     : now.What == "remove" ? Rpf.Remove(t, now.Game, now.Name, status, cancel)
                     : now.What == "rebuild" ? Rpf.Rebuild(t, now.Game, status, cancel) : Rpf.Turn(t, now.Game, now.Name, now.What == "on", status, cancel);
                step("finish");
                if (now.What == "remove" && batch.Changes.Count > 0 && OwnGameFiles(t, Try(() => Rpf.List(t, now.Game).Leftovers) ?? new List<string>()))
                {
                    Back(batch, c => true);
                    said.Add(batch.Stuck.Count == 0 ? "The mod loader stays, for the files of your own in the mods folder’s rpf or loose folder."
                             : "The mod loader couldn’t be put back, and the files of your own in the mods folder’s rpf or loose folder need it. In the backup it’s " +
                               Path.GetFileName(batch.Changes[0].Backup) + ": copy that into the mods folder and name it vicerpf_mods.dll.");
                }
                status(100, "");
                SetupLog.Write("install.done mode=game-" + now.What);
            }
            catch (Exception e)
            {
                SetupLog.Failure("install", e);
                problem = !placed && e is IOException && e.InnerException != null ? e.InnerException : e;  // Commit wraps it with its own report
                // When the mods may be in, the mod loader has to be there for them.
                if (placed)
                    Back(batch, c => !(e is Unsure) || c.After == null);
                if (e is Unsure)
                    batch.Stuck.Add(Path.Combine(t.Mods, "rpf"));
            }
            // Only the mod loader is in this backup, so the page offers it for that one and for nothing else.
            bool kept = batch.Changes.Any(c => c.Backup != null && batch.Stuck.Contains(c.Path)) && Directory.Exists(batch.Backup);
            if (kept)
                backup = batch.Backup;
            return new { done = problem == null, cancelled = problem is OperationCanceledException, error = problem == null ? null : problem.Message, stuck = batch.Stuck, backup = kept,
                         emulators = Try(Emulators), said };
        }

        // What a commit wrote, as it was before.
        static void Back(Batch batch, Func<Change, bool> which)
        {
            foreach (var c in batch.Changes.Where(which))
                try
                {
                    Batch.Replace(c.Path, c.Backup == null ? null : Files.Read(c.Backup, 128 * 1024 * 1024), c.After);
                }
                catch (Exception e)
                {
                    SetupLog.Failure("game.rollback", e);
                    batch.Stuck.Add(c.Path);
                }
        }
    }
}
