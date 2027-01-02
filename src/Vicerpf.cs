using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // The latest vicerpf and the mod loader it works with, each from its own GitHub releases. As with ViceHook's, the
    // checksum published beside a file has to match the digest GitHub lists for it, and the download has to match both.
    sealed class VicerpfRelease
    {
        const string Tool = "0x000NULL/vicerpf", Loader = "0x000NULL/vicerpf-modloader";
        public readonly string Tag, LoaderTag;
        readonly Release.Meta tool, loader;
        readonly CancellationToken cancel;
        Action<int> heard = percent => {};
        long got, all;
        int last = -1;

        VicerpfRelease(Release.Meta forTool, Release.Meta forLoader, CancellationToken token)
        {
            cancel = token;
            tool = forTool;
            loader = forLoader;
            Tag = tool.tag_name.Substring(1);
            LoaderTag = loader.tag_name.Substring(1);
        }

        // cancel: stops before the next request, or in the middle of a download.
        public static VicerpfRelease Latest(CancellationToken cancel)
        {
            return new VicerpfRelease(Meta(Tool, cancel), Meta(Loader, cancel), cancel);
        }

        static Release.Meta Meta(string repo, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var found = new JavaScriptSerializer().Deserialize<Release.Meta>(Files.Utf8.GetString(
                Release.Fetch("https://api.github.com/repos/" + repo + "/releases/latest", 1024 * 1024)));
            Files.Require(found != null && found.assets != null && Regex.IsMatch(found.tag_name ?? "", @"^v\d{1,5}\.\d{1,5}\.\d{1,5}$"),
                          "Unknown vicerpf release format.");
            return found;
        }

        // Who hears how much is here, in percent of what will be downloaded: the mod loader, and the program when that's newer.
        // GitHub says how big they are. 100 comes when the last byte is here, or when it goes wrong, but not when it was stopped.
        public void Follow(Action<int> who, bool program)
        {
            heard = who;
            all = Size(loader, Vicerpf.LoaderFile) + (program ? Size(tool, Zip) : 0);
        }

        public void Over()
        {
            if (last >= 0 && last < 100 && !cancel.IsCancellationRequested)
                heard(last = 100);
        }

        static long Size(Release.Meta meta, string name)
        {
            return meta.assets.Where(a => a.name == name).Sum(a => a.size);
        }

        string Zip
        {
            get { return "vicerpf-v" + Tag + "-windows-x64.zip"; }
        }

        // vicerpf.exe with its licence and notices, by file name.
        public Dictionary<string, byte[]> Program()
        {
            var files = new Dictionary<string, byte[]>(Files.CI);
            using (var zip = new ZipArchive(new MemoryStream(Download(Tool, tool, Zip, "SHA256SUMS")), ZipArchiveMode.Read))
                foreach (string file in new[] { Vicerpf.Exe, "LICENSE", "THIRD_PARTY_NOTICES.md" })
                {
                    var entry = zip.GetEntry("vicerpf-v" + Tag + "-windows-x64/" + file);
                    Files.Require(entry != null && entry.Length <= 128 * 1024 * 1024, "vicerpf’s release has no " + file + ".");
                    using (var s = entry.Open()) files.Add(file, Files.Read(s, 128 * 1024 * 1024));
                }
            return files;
        }

        public string LoaderHash
        {
            get {
                return Sum(Loader, loader, Vicerpf.LoaderFile, Vicerpf.LoaderFile + ".sha256");
            }
        }

        public byte[] LoaderBytes()
        {
            return Download(Loader, loader, Vicerpf.LoaderFile, Vicerpf.LoaderFile + ".sha256");
        }

        string Sum(string repo, Release.Meta meta, string name, string sums)
        {
            cancel.ThrowIfCancellationRequested();
            var asset = meta.assets.SingleOrDefault(a => a.name == name);
            var line = Regex.Match(Files.Utf8.GetString(Release.Fetch(Url(repo, meta, sums), 32768)),
                                   @"(?im)^([0-9a-f]{64})[ \t]+\*?" + Regex.Escape(name) + @"\r?$");
            Files.Require(asset != null && line.Success && Files.CI.Equals("sha256:" + line.Groups[1].Value, asset.digest),
                          "vicerpf’s published checksums disagree or are unavailable. Nothing was changed.");
            return line.Groups[1].Value.ToLowerInvariant();
        }

        byte[] Download(string repo, Release.Meta meta, string name, string sums)
        {
            string sum = Sum(repo, meta, name, sums);
            byte[] bytes;
            cancel.ThrowIfCancellationRequested();
            Release.Heard = (now, size) =>
            {
                cancel.ThrowIfCancellationRequested();
                int percent = all > 0 ? (int)Math.Min(99, (got + now) * 100 / all) : -1;
                if (percent > last)
                    heard(last = percent);
            };
            try
            {
                bytes = Release.Fetch(Url(repo, meta, name), 64 * 1024 * 1024);
            }
            finally
            {
                Release.Heard = null;
            }
            got += bytes.Length;
            Files.Require(Files.Hash(bytes) == sum, "vicerpf’s download doesn’t match its checksum. Nothing was changed.");
            return bytes;
        }

        static string Url(string repo, Release.Meta meta, string name)
        {
            return "https://github.com/" + repo + "/releases/download/" + meta.tag_name + "/" + name;
        }
    }

    // One mod in vicerpf's list, in load order.
    sealed class GameMod
    {
        public string Name, Version;
        public bool Off;
    }

    sealed class GameMods
    {
        public readonly List<GameMod> Mods = new List<GameMod>();
        // Files that more than one mod changes, as vicerpf puts it.
        public readonly List<string> Conflicts = new List<string>();
        // Old archives the game had open during a removal.
        public List<string> Leftovers = new List<string>();  // old archives that couldn't be removed, as paths in the rpf folder
        // A change that isn't finished and couldn't be undone, and mods built for another version of the game, or null.
        public string Unfinished, Outdated;
    }

    // One file vicerpf changes: new, replaced, removed or moved, and the name it had before when it's moved.
    sealed class GameWrite
    {
        public string Path, Change, From;
    }

    // What vicerpf says of a mod before anything is written.
    sealed class GameCheck
    {
        public string Name, Version, Author;
        public readonly List<string> Warnings = new List<string>();
        // It's made for another version of the game. vicerpf only adds it when it's told to.
        public bool OtherGame;
        // Every file it changes in the mods folder, or null when vicerpf doesn't say.
        public List<GameWrite> Writes;
    }

    // The mods folder may not be as it was before a change that failed.
    sealed class Unsure : IOException
    {
        public Unsure(string message, Exception why) : base(message, why)
        {
        }
    }

    // vicerpf (github.com/0x000NULL/vicerpf) adds mods that change the game's own files, such as textures, sounds and maps.
    // It rebuilds the archives they go into inside the mods folder, where its mod loader gives them to the game, so the
    // game's own files never change. The app runs vicerpf.exe as a program of its own and reads what it says.
    sealed class Vicerpf
    {
        public const string Exe = "vicerpf.exe", LoaderFile = "vicerpf_mods.dll", GameExe = "game_scarlett_master.exe", ModFile = "vicerpf-mod.json",
                            Least = "0.18.0";  // the first that says everything the app asks
        const int Biggest = 64 * 1024 * 1024;
        readonly string home;

        public Vicerpf(string setupHome)
        {
            home = Files.Under(setupHome, "vicerpf");
        }

        // The mod loader has run in the game on LarpCity, VODKA and VIctory-NVIDIA. LARP and the other VIctory builds load
        // mods the same way. The rest are added as they are tried. The first LARP (CNF-Larp) loads no mods of its own, so a
        // LARP has to have the setting that turns them off.
        public static bool Works(Target t)
        {
            if (t.Name == "LARP" || t.Name == "LarpCity")
                try
                {
                    return t.Exe != null && File.Exists(t.Exe) && Files.HasText(t.Exe, "LARP_NO_MODS");
                }
                catch (Exception)
                {
                    return false;  // it's being updated, or it's a link
                }
            return t.Name == "VODKA" || t.Name == "VIctory / foxhound / Ocean Drive";
        }

        public static string LoaderOf(Target t)
        {
            return Path.Combine(t.Mods, LoaderFile);
        }

        // Whether vicerpf ever put a mod there. It keeps its list in that folder.
        public static bool Used(Target t)
        {
            return Directory.Exists(Path.Combine(t.Mods, "vicerpf"));
        }

        // The newest version on this PC, or null. Older than Least counts as none.
        public string Version
        {
            get {
                return !Directory.Exists(home)
                           ? null
                           : Directory.GetDirectories(home)
                                 .Select(Path.GetFileName)
                                 .Where(v => Regex.IsMatch(v, @"^\d{1,5}\.\d{1,5}\.\d{1,5}$") && File.Exists(Path.Combine(home, v, Exe)) && new Version(v) >= new Version(Least))
                                 .OrderByDescending(v => new Version(v))
                                 .FirstOrDefault();
            }
        }

        // The mod loader that came with it.
        string Kept
        {
            get {
                return Version == null ? null : Path.Combine(home, Version, LoaderFile);
            }
        }

        public byte[] LoaderBytes()
        {
            string kept = Kept;
            Files.Require(kept != null && File.Exists(kept), "vicerpf isn’t on this PC yet.");
            return Files.Read(kept, Biggest);
        }

        // Whether the mod loader there is the one that comes with it.
        public bool IsKept(string loader)
        {
            string kept = Kept, there = kept == null ? null : Files.Digest(kept);
            return there != null && Files.Digest(loader) == there;
        }

        // Whether this app put it there: that one, or one it downloaded before. Their checksums are kept, one a line.
        public bool IsOurs(string loader)
        {
            return IsKept(loader) || Known.Split('\n').Contains(Files.Digest(loader));
        }

        string Loaders
        {
            get { return Path.Combine(home, "loaders.txt"); }
        }

        // Not with Files.Text, as a damaged list only means that it isn't known.
        string Known
        {
            get { return File.Exists(Loaders) ? File.ReadAllText(Loaders) : ""; }
        }

        void Remember(string hash)
        {
            string text = Known;
            if (!text.Split('\n').Contains(hash))
                Batch.Replace(Loaders, Files.Utf8.GetBytes(text + hash + "\n"), Files.Digest(Loaders));
        }

        // Puts the latest vicerpf and mod loader in the app's own folder. When that doesn't work, the copy that's here does,
        // as it was checked when it came. Answers with what the player should know of it, or null. heard: percent downloaded.
        public string Fetch(Action<int> heard, CancellationToken cancel = default(CancellationToken))
        {
            string had = Version;
            VicerpfRelease latest = null;
            try
            {
                latest = VicerpfRelease.Latest(cancel);
                string hash = latest.LoaderHash;
                if (had == null || new Version(latest.Tag) > new Version(had))
                {
                    Files.Require(new Version(latest.Tag) >= new Version(Least), "This app needs vicerpf " + Least + " or newer, and that isn’t out yet.");
                    latest.Follow(heard, true);
                    var files = latest.Program();
                    files.Add(LoaderFile, latest.LoaderBytes());
                    latest.Over();
                    Remember(hash);
                    Keep(latest.Tag, files);
                    SetupLog.Write("vicerpf.fetched version=" + latest.Tag + " loader=" + latest.LoaderTag);
                    return had == null ? null : "vicerpf was updated to " + latest.Tag + " first.";
                }
                string there = Files.Digest(Kept);
                if (there == hash)
                    return null;
                Remember(hash);
                latest.Follow(heard, false);
                Batch.Replace(Kept, latest.LoaderBytes(), there);
                SetupLog.Write("vicerpf.fetched loader=" + latest.LoaderTag);
                return "The mod loader was updated to " + latest.LoaderTag + " first.";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                SetupLog.Failure("vicerpf.fetch", e);
                if (Kept != null && File.Exists(Kept))
                    return (e is WebException ? "GitHub can’t be reached" : "The newest vicerpf couldn’t be checked or saved") + ", so this uses the vicerpf " + Version + " that’s on this PC.";
                if (e is WebException)
                    throw new IOException("vicerpf couldn’t be downloaded. Check your connection. Nothing was changed.\n" + e.Message, e);
                throw;
            }
            finally
            {
                if (latest != null)
                    latest.Over();
            }
        }

        // All of it or nothing: written beside its place, then moved there. The older versions go.
        void Keep(string version, Dictionary<string, byte[]> files)
        {
            Files.NoLinks(home);
            Directory.CreateDirectory(home);
            string to = Path.Combine(home, version), temp = Path.Combine(home, ".new-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temp);
                foreach (var f in files)
                    File.WriteAllBytes(Path.Combine(temp, f.Key), f.Value);
                Gone(to);
                // A virus scan holds a new program for a moment.
                for (int attempt = 0;; attempt++)
                    try
                    {
                        Directory.Move(temp, to);
                        break;
                    }
                    catch (IOException)
                    {
                        if (attempt >= 15)
                            throw;
                        Thread.Sleep(40 + attempt * 30);
                    }
            }
            finally
            {
                Gone(temp);
            }
            foreach (string old in Directory.GetDirectories(home).Where(d => !Files.CI.Equals(d, to)))
                Gone(old);
        }

        static void Gone(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
            catch (IOException)
            {
                // An older version that's left does no harm.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public static bool IsGame(string folder)
        {
            return !String.IsNullOrEmpty(folder) && File.Exists(Path.Combine(folder, GameExe));
        }

        // How long the list may take. It's there in a moment, also after a change that was stopped halfway, as undoing that only
        // moves files back. If it's stopped meanwhile, the next one goes on with it.
        internal static int Patience = 120000;  // milliseconds

        // Also undoes a change that was stopped halfway: vicerpf does that at the start of every command. When it can't, the
        // list still comes, with Unfinished set. With the game's folder it can undo more, and tells when the game was updated.
        public GameMods List(Target t, string game, CancellationToken cancel = default(CancellationToken))
        {
            var words = new[] { "mod", "list", "--mods", t.Mods, "--json" };
            Result result;
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                limit.CancelAfter(Patience);
                try
                {
                    result = Run(limit.Token, null, game == null ? words : words.Concat(new[] { "--game", game }).ToArray());
                    // The game can be halfway through an update, or open. The list doesn't need it.
                    if (result.Code != 0 && game != null)
                        result = Run(limit.Token, null, words);
                }
                catch (OperationCanceledException)
                {
                    cancel.ThrowIfCancellationRequested();
                    throw new IOException("vicerpf took too long to list the game mods, so the app stopped it. Close the game and try again.");
                }
            }
            result.Check();
            const string undone = "; the list is as it was before that change";
            string note = Lines(result.Err).FirstOrDefault(l => l.StartsWith("note: ") && l.EndsWith(undone));
            var built = Regex.Match(result.Err, @"(?m)^warning: the mods were built from game version (.+?), the game is now (.+?): run ");
            var found = new GameMods {
                Unfinished = note == null ? null : Plain(note.Substring(6, note.Length - 6 - undone.Length)),
                Outdated = !built.Success ? null : "They were built for version " + built.Groups[1].Value + " of the game, and it’s now " + built.Groups[2].Value + "." };
            foreach (var line in result.Json())
                if (line.ContainsKey("name"))
                    found.Mods.Add(new GameMod { Name = Text(line, "name"), Version = Text(line, "version"), Off = line.ContainsKey("off") && true.Equals(line["off"]) });
                else if (line.ContainsKey("conflict"))
                {
                    var names = Many(line, "mods").ToList();
                    found.Conflicts.Add(String.Join(", ", names.Take(names.Count - 1)) + " and " + names.LastOrDefault() + " change the same file, " +
                                        Text(line, "conflict").Split('/').Last() + ". " + Plain(Text(line, "outcome")));
                }
                else if (line.ContainsKey("leftovers"))
                    found.Leftovers.AddRange(Many(line, "leftovers").Select(f => f.Replace('/', '\\')));
            return found;
        }

        // The list, when nothing is in the way of another change.
        public GameMods Ready(Target t, string game, CancellationToken cancel)
        {
            var list = List(t, game, cancel);
            Files.Require(list.Unfinished == null, "An earlier change isn’t finished. " + list.Unfinished + " Close the game and try again.");
            return list;
        }

        // Reads a mod the way adding it would, and writes nothing. What stops it from being added is thrown.
        public GameCheck Look(Target t, string game, string mod, CancellationToken cancel)
        {
            var result = Run(cancel, null, "mod", "check", "--mods", t.Mods, "--json", "--", game, mod);
            var said = result.Json().LastOrDefault();
            if (said == null || !said.ContainsKey("errors"))
            {
                result.Check();
                throw new IOException(Silent);
            }
            var errors = Many(said, "errors").Select(Plain).ToList();
            Files.Require(errors.Count == 0, String.Join("\n", errors));
            result.Check();
            var check = new GameCheck { Name = Text(said, "name"), Version = Text(said, "version"), Author = Text(said, "author") };
            foreach (string warning in Many(said, "warnings"))
            {
                if (OfLoader(warning))
                    continue;
                var other = Regex.Match(warning, @"^the manifest says game version ""(.*?)"", the game is (\S+?)\.?$");
                check.OtherGame |= other.Success;
                check.Warnings.Add(other.Success ? "It’s made for version " + other.Groups[1].Value + " of the game, and yours is " + other.Groups[2].Value + ". It may not work." : Plain(warning));
            }
            object writes;
            if (said.TryGetValue("writes", out writes))
                check.Writes = Writes(writes as System.Collections.IEnumerable);
            return check;
        }

        // The app puts the mod loader in with the mod, and its page says when it's gone.
        static bool OfLoader(string warning)
        {
            return warning.StartsWith("the mod loader", StringComparison.Ordinal);
        }

        // An older vicerpf has no such list. A change this app doesn't know means the list can't be shown either.
        static List<GameWrite> Writes(System.Collections.IEnumerable list)
        {
            if (list == null || list is string)
                return null;
            var writes = new List<GameWrite>();
            foreach (var one in list.Cast<object>().Select(x => x as Dictionary<string, object>))
            {
                var write = one == null ? null : new GameWrite { Path = Text(one, "path").Replace('/', '\\'), Change = Text(one, "change"), From = Text(one, "from").Replace('/', '\\') };
                if (write == null || write.Path == "" || write.Change == "moved" && write.From == "" || !new[] { "new", "replaced", "removed", "moved" }.Contains(write.Change))
                    return null;
                writes.Add(write);
            }
            return writes;
        }

        // Adds a mod, or updates it when it's there already. Answers with what vicerpf warned about.
        public List<string> Add(Target t, string game, string mod, bool anyway, Action<int, string> status, CancellationToken cancel)
        {
            var words = new List<string> { "mod", "install", "--mods", t.Mods, "--json" };
            if (anyway)
                words.Add("--force");
            words.AddRange(new[] { "--", game, mod });
            return Change(t, game, status, cancel, words.ToArray());
        }

        public List<string> Remove(Target t, string game, string name, Action<int, string> status, CancellationToken cancel)
        {
            return Change(t, game, status, cancel, "mod", "uninstall", "--mods", t.Mods, "--json", "--", game, name);
        }

        public List<string> Turn(Target t, string game, string name, bool on, Action<int, string> status, CancellationToken cancel)
        {
            return Change(t, game, status, cancel, "mod", on ? "on" : "off", "--mods", t.Mods, "--json", "--", game, name);
        }

        // Builds the mods again from the game as it is now, after an update of the game.
        public List<string> Rebuild(Target t, string game, Action<int, string> status, CancellationToken cancel)
        {
            return Change(t, game, status, cancel, "mod", "redeploy", "--mods", t.Mods, "--json", "--", game);
        }

        static FileInfo[] Under(string folder)
        {
            return Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories) : new FileInfo[0];
        }

        // The archives and texture stores the mod loader gives to the game. They have the same paths as in the game's folder.
        public static IEnumerable<FileInfo> Archives(Target t)
        {
            return Under(Path.Combine(t.Mods, "rpf")).Where(f => Files.CI.Equals(f.Extension, ".rpf") || Files.CI.Equals(f.Extension, ".ttpf"));
        }

        // The list, and the size and time of every file vicerpf builds or keeps for a mod in it. It's the same again after a
        // change that was undone, and another one after a change that went through, as those write some of them anew. Only
        // building mods without any archive again leaves it the same, and then nothing changed either. A folder of a mod that
        // isn't on the list doesn't count: vicerpf couldn't delete it yet. The archives can be the player's own too, and may be left
        // out. null when it can't be told.
        public static string State(Target t, GameMods list, bool archives = true)
        {
            try
            {
                var files = (archives ? Archives(t) : new FileInfo[0]).Concat(list.Mods.SelectMany(m => Under(Path.Combine(t.Mods, @"vicerpf\packages", m.Name))));
                return String.Join("\n", list.Mods.Select(m => m.Name + "|" + m.Version + "|" + m.Off).Concat(
                    files.Select(f => f.FullName + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks).OrderBy(f => f, StringComparer.Ordinal)));
            }
            catch (Exception e)
            {
                SetupLog.Failure("vicerpf.state", e);
                return null;
            }
        }

        // All or nothing: after a stop or a failure the mods folder is put back before anyone hears about it. One that comes
        // after everything was written changes nothing any more, so then it's done. When neither is sure, it throws Unsure.
        // Every change but a rebuild shows in the list or in the mod's own files. So only a rebuild is told by the archives.
        List<string> Change(Target t, string game, Action<int, string> status, CancellationToken cancel, params string[] words)
        {
            bool rebuild = words[1] == "redeploy";
            string before = State(t, Ready(t, game, cancel), rebuild);
            Result result = null;
            try
            {
                result = Run(cancel, status, words);
                result.Check();
                return result.Warnings().ToList();
            }
            catch (Exception e)
            {
                string now = null;
                try
                {
                    var list = List(t, game);
                    if (list.Unfinished == null)
                        now = State(t, list, rebuild);
                }
                catch (Exception x)
                {
                    SetupLog.Failure("vicerpf.look", x);
                }
                if (now == null || before == null)
                    throw new Unsure(e is OperationCanceledException ? "Stopped before it was done." : e.Message, e);
                if (now == before)
                    throw;
                SetupLog.Failure("vicerpf.late", e);
                var said = new List<string> { e is OperationCanceledException ? "It was done before it could be stopped." : "It’s done, but something went wrong at the end" + (e is InvalidDataException ? ": " + e.Message : ".") };
                if (result != null)
                    said.AddRange(result.Warnings());
                return said;
            }
        }

        const string Silent = "vicerpf stopped before it finished, and didn’t say why.";

        sealed class Result
        {
            public int Code;
            public string Out, Err;

            public void Check()
            {
                if (Code == 0)
                    return;
                if (Code == 3)
                    throw new IOException("Another program has one of the files open. Close the game, and anything that has the mod open, and try again.");
                var said = Json().LastOrDefault(l => l.ContainsKey("error"));
                if (Code == 1 && said != null)
                    throw new InvalidDataException(Plain(Text(said, "error")));
                throw new IOException(Silent);
            }

            // Notes are for people who make mods, so they stay out.
            public IEnumerable<string> Warnings()
            {
                return Lines(Err).Where(l => l.StartsWith("warning: ")).Select(l => l.Substring(9)).Where(l => !OfLoader(l)).Select(
                    l => l.Contains("no longer used by any installed mod")
                             ? "The game or another program still has an old archive open, so the game may still use it. Close it, then choose Clean up under Mods."
                             : Plain(l)).Distinct();
            }

            // One object a line.
            public IEnumerable<Dictionary<string, object>> Json()
            {
                return Lines(Out).Where(l => l.StartsWith("{")).Select(Read);
            }
        }

        static Dictionary<string, object> Read(string line)
        {
            try
            {
                return new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(line);
            }
            catch (ArgumentException)
            {
                throw new IOException("This version of vicerpf answers in a way the app doesn’t know. Check for a newer app.");
            }
        }

        static IEnumerable<string> Lines(string s)
        {
            return s.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0);
        }

        static string Text(Dictionary<string, object> line, string key)
        {
            object value;
            return line.TryGetValue(key, out value) ? Convert.ToString(value) : "";
        }

        static int Number(Dictionary<string, object> line, string key, int otherwise)
        {
            object value;
            return line.TryGetValue(key, out value) && value is int ? (int)value : otherwise;
        }

        static IEnumerable<string> Many(Dictionary<string, object> line, string key)
        {
            object value;
            var list = line.TryGetValue(key, out value) ? value as System.Collections.IEnumerable : null;
            return list == null || value is string ? Enumerable.Empty<string>() : list.Cast<object>().Select(Convert.ToString);
        }

        // vicerpf's own words, without what only helps someone at a command line, and without the paths the player chose.
        internal static string Plain(string s)
        {
            s = Regex.Replace(s, @"^checking .+?: ", "");
            s = Regex.Replace(s, @"^.+? can't be installed in .+?: ", "");
            s = Regex.Replace(s, @"^[^,:]+ is not installed: ", "");
            s = Regex.Replace(s, @"\s*\([^()]*(?:command line|--\w|os error|`)[^()]*\)", "");
            s = Regex.Replace(s, @"(archive or texture store of) .+?(?=, so )", "$1 the game");
            s = s.Replace("`", "").Replace('\'', '’').Trim();
            if (s.Length == 0)
                return s;
            s = Char.ToUpperInvariant(s[0]) + s.Substring(1);
            return ".!?".IndexOf(s[s.Length - 1]) < 0 ? s + "." : s;
        }

        // How Windows programs split their command line: quotes and the backslashes before one are escaped.
        internal static string Quote(string word)
        {
            return "\"" + Regex.Replace(Regex.Replace(word, @"(\\*)""", @"$1$1\"""), @"(\\+)$", "$1$1") + "\"";
        }

        // It says how far it is with each archive it rebuilds. All of them together make the percent, which only goes up.
        static void Tell(string line, Action<int, string> status, ref int last)
        {
            if (status == null || !line.StartsWith("{") || !line.Contains("\"progress\""))
                return;
            var at = Read(line);
            int parts = Math.Max(1, Number(at, "parts", 1)), part = Math.Min(parts, Math.Max(1, Number(at, "part", 1)));
            last = Math.Max(last, Math.Min(99, ((part - 1) * 100 + Number(at, "percent", 0)) / parts));
            status(last, Text(at, "progress"));
        }

        Result Run(CancellationToken cancel, Action<int, string> status, params string[] words)
        {
            string version = Version;
            Files.Require(version != null, "vicerpf isn’t on this PC yet.");
            var start = new ProcessStartInfo(Path.Combine(home, version, Exe), String.Join(" ", words.Select(Quote))) {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = home, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            cancel.ThrowIfCancellationRequested();
            SetupLog.Write("vicerpf.start command=" + words[1] + " version=" + version);
            var clock = Stopwatch.StartNew();
            using (var p = Process.Start(start))
            using (cancel.Register(() => Kill(p)))
            {
                // It never asks: without an answer it stops.
                p.StandardInput.Close();
                var error = p.StandardError.ReadToEndAsync();
                var output = new StringBuilder();
                int last = 0;
                try
                {
                    for (string line; (line = p.StandardOutput.ReadLine()) != null;)
                    {
                        output.Append(line).Append('\n');
                        Tell(line, status, ref last);
                    }
                }
                catch (Exception)
                {
                    Kill(p);  // nobody listens to it any more
                    p.WaitForExit();
                    throw;
                }
                p.WaitForExit();
                SetupLog.Write("vicerpf.done command=" + words[1] + " code=" + p.ExitCode + " ms=" + clock.ElapsedMilliseconds);
                // One that finished before it could be stopped is done.
                if (p.ExitCode != 0)
                    cancel.ThrowIfCancellationRequested();
                return new Result { Code = p.ExitCode, Out = output.ToString(), Err = error.Result };
            }
        }

        static void Kill(Process p)
        {
            try
            {
                p.Kill();
            }
            catch (InvalidOperationException)
            {
                // It just finished.
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // It's finishing.
            }
        }
    }
}
