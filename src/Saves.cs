using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace KeroseneSetup
{
    // Backups of a player's progress: copies of the saves. ViceHook makes its own when the game starts and keeps the last 10
    // (github.com/0x000NULL/vicehook, src/savebackup.cpp). They're only read here, never changed or deleted. The app's own
    // are in its folder, look the same inside, and stay until the player deletes them.
    //
    // The rules for the save folder itself:
    //  - While a game runs, or a restore of ViceHook's waits, nothing here goes near it.
    //  - No file in it is ever written. A restore puts the old saves beside it, whole and checked, and swaps the two folders.
    //  - The saves that go away are in a new backup before that, whole and checked.
    sealed class Saves
    {
        const string Hooks = "ViceHook save backup", Ours = "Kerosene Installer backup", Title = "7952987A";
        const long Most = 1L << 30;

        // What a game's program is called, from ViceHook's list. The builds found on this PC add theirs.
        static readonly string[] Games = {
            "larp", "larp-nerr", "vodka", "vodka-continued", "kovak", "MiniXS", "victory", "victory-amd", "victory-nvidia", "victory-intel", "vesper",
            "kelvaroq-engine", "coroq-engine", "coroq-engine-znver4", "coroq-engine-znver5", "leonida", "leonida-native-game", "darner", "foxhound", "oceandrive", "tequila",
            "suspect-classic", "suspect-classic-znver5", "suspect-native", "victory-suspect", "victory-suspect-znver5", "victory-suspect-native", "leila", "clancy", "clancy-game", "clancy-native",
            "vcrr", "vcrr-game", "kestrel-next", "revive-runtime", "enginehook", "cnf", "shadder-classic", "shadder-legacy-engine", "shadder-nort-engine", "game_scarlett_master" };

        // Where the builds keep their data when nobody moved it, from the same source, and whose it is.
        static readonly string[,] Usual = {
            { "la", @"larp\data", "LARP" }, { "ra", @"GimzzyLarp\data", "GIMZZY’s LARP" }, { "ra", @"app.skuza.vodka\data", "VODKA" }, { "la", @"darner\data", "Darner" },
            { "la", @"kelvaroq\data", "Kelvaroq" }, { "la", @"Coroq\data", "Coroq" }, { "la", @"victory\data", "VIctory" },
            { "ra", @"app.tequila.launcher\data", "Tequila" }, { "la", @"Suspect\data", "Suspect" }, { "la", @"VIctorySuspect\data", "Suspect" }, { "la", @"Leila\data", "Leila" },
            { "la", @"clancy\data", "Clancy" }, { "la", @"leonida\data", "Mandy" }, { "la", @"vcrr\data", "VCRR" }, { "la", @"kestrel-next\data", "Kestrel Next" }, { "la", @"ReVIve\data", "ReVIve" }, { "la", @"VictoryX\data", "ReVIve" } };
        static readonly Dictionary<string, string> Runners = new Dictionary<string, string>(Files.CI) {
            { "vodka.exe", "VODKA" }, { "larp.exe", "LARP" }, { "victory.exe", "VIctory" }, { "darner.exe", "Darner" }, { "kelvaroq-engine.exe", "Kelvaroq" }, { "coroq-engine.exe", "Coroq" }, { "coroq-engine-znver4.exe", "Coroq" }, { "coroq-engine-znver5.exe", "Coroq" }, { "tequila.exe", "Tequila" }, { "leila.exe", "Leila" },
            { "suspect-classic.exe", "Suspect" }, { "suspect-native.exe", "Suspect" }, { "clancy.exe", "Clancy" }, { "clancy-game.exe", "Clancy" }, { "leonida.exe", "Mandy" }, { "vcrr.exe", "VCRR" }, { "vcrr-game.exe", "VCRR" }, { "enginehook.exe", "EngineHook" }, { "cnf.exe", "CNF 2.0" } };

        readonly string local, roaming, hooks, own, note;
        readonly Func<IEnumerable<Build>> builds;
        internal Action<string> Step = what => {};  // the tests stop it halfway

        // The first of these programs that runs now, or null. The tests have their own answer.
        internal static Func<ICollection<string>, string> Runs = names =>
        {
            string one = null;
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p)
                    if (one == null && names.Contains(p.ProcessName) && Commands.IsGame(p.ProcessName + ".exe", p.Id))
                        one = p.ProcessName;
            return one;
        };

        public Saves(Discovery on, Func<IEnumerable<Build>> known)
        {
            local = Path.GetDirectoryName(Path.GetDirectoryName(on.Home));
            roaming = on.Roaming;
            hooks = Path.Combine(local, @"ViceHook\save-backups");
            own = Path.Combine(on.Home, "Progress backups");
            note = Path.Combine(own, "restoring.txt");
            builds = known;
        }

        public string Folder(string which)
        {
            return which == "hooks" ? hooks : own;
        }

        sealed class Point
        {
            public string Id, Kind, At, Source, Runner;  // Kind: auto, mine or before
            public DateTime When;
            public Dictionary<string, Tuple<long, string>> Files;  // inside the save folder: size and SHA-256
        }
        sealed class Slot
        {
            public string Saves;
            public bool There;
            public List<Point> Points = new List<Point>();
        }

        // ---- What there is ----

        public object List()
        {
            Mend();
            return Slots().Select(s => new {
                key = Key(s.Saves), name = NameOf(s), path = s.Saves, there = s.There,
                points = s.Points.Select(p => new { id = p.Id, kind = p.Kind, when = p.When.ToString("s"), saves = Count(p.Files.Keys), size = p.Files.Values.Sum(f => f.Item1) }).ToArray()
            }).ToArray();
        }

        List<Slot> Slots()
        {
            var all = new Dictionary<string, Slot>(Files.CI);
            Func<string, Slot> of = saves =>
            {
                Slot s;
                if (!all.TryGetValue(saves, out s))
                    all[saves] = s = new Slot { Saves = saves, There = Disk.IsFolder(saves) };
                return s;
            };
            foreach (string from in new[] { hooks, own })
                foreach (string slot in Folders(from))
                    foreach (string at in Folders(slot).Concat(from == hooks ? Folders(Path.Combine(slot, "before-restore")) : new string[0]))
                    {
                        var p = Read(at, from == hooks);
                        if (p != null)
                            of(p.Source).Points.Add(p);
                    }
            var places = Enumerable.Range(0, Usual.GetLength(0)).Select(i => Path.Combine(Usual[i, 0] == "la" ? local : roaming, Usual[i, 1]))
                             .Concat(builds().Select(b => b.Saves).Where(d => d != null))
                             .Concat(builds().SelectMany(b => Programs(b).Select(Path.GetDirectoryName).Concat(new[] { b.Root, b.On != null && b.On.Arg != null ? b.On.Root : null }).Where(d => d != null).Select(d => Path.Combine(d, "data"))));
            foreach (string saves in places.Select(d => Path.Combine(d, Title, "saves")).Distinct(Files.CI))
                if (!all.ContainsKey(saves) && Any(saves))
                    of(saves);
            foreach (var s in all.Values)
                s.Points = s.Points.OrderByDescending(p => p.When).ThenBy(p => p.Kind).ToList();
            return all.Values.OrderByDescending(s => s.Points.Count == 0 ? DateTime.MinValue : s.Points[0].When).ThenBy(s => s.Saves, Files.CI).ToList();
        }

        static IEnumerable<string> Folders(string at)
        {
            return Disk.IsFolder(at) ? Disk.List(at).Where(i => i.Folder && !i.Link).Select(i => Path.Combine(at, i.Name)).ToArray() : new string[0];
        }

        static string[] Programs(Build b)
        {
            try
            {
                return b.Games().Where(g => g != null).ToArray();
            }
            catch (Exception)
            {
                return new string[0];  // its settings can't be read now
            }
        }

        static bool Any(string saves)
        {
            try
            {
                return Disk.IsFolder(saves) && Disk.Tree(saves).Count > 0;
            }
            catch (IOException)
            {
                return true;  // there is something. What's wrong with it is said when it's copied
            }
        }

        // A whole copy, or null for anything else. A folder that someone renamed is theirs.
        static Point Read(string at, bool hook)
        {
            DateTime when;
            if (!DateTime.TryParseExact(Path.GetFileName(at), "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                return null;
            try
            {
                var j = new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.DeserializeObject(Files.Utf8.GetString(Disk.Read(Path.Combine(at, "backup.json"), 1 << 24)).TrimStart('\uFEFF')) as Dictionary<string, object>;
                if (j == null || !(hook ? Hooks : Ours).Equals(j["made_by"]) || !Path.GetFileName(at).Equals(j["name"]))
                    return null;
                string source = (string)j["source"];
                if (!Regex.IsMatch(source, @"^[A-Za-z]:\\.+\\" + Title + @"\\saves$", RegexOptions.IgnoreCase) || source.Split('\\').Skip(1).Any(Odd))
                    return null;
                var p = new Point { At = at, Source = source, When = when, Runner = j["runner"] as string, Files = new Dictionary<string, Tuple<long, string>>(Files.CI) };
                foreach (Dictionary<string, object> f in (object[])j["files"])
                {
                    string path = (string)f["path"], hash = (string)f["sha256"];
                    if (!path.StartsWith(@"saves\", StringComparison.Ordinal) || path.Split('\\').Any(Odd) || hash.Length != 64)
                        return null;
                    p.Files.Add(path.Substring(6), Tuple.Create(Convert.ToInt64(f["size"]), hash));
                }
                bool aside = hook ? Path.GetFileName(Path.GetDirectoryName(at)) == "before-restore" : "before".Equals(j["kind"]);
                p.Kind = aside ? "before" : hook ? "auto" : "mine";
                p.Id = (hook ? aside ? "hb-" : "h-" : "k-") + Path.GetFileName(at);
                return p.Files.Count == 0 ? null : p;
            }
            catch (Exception e)
            {
                if (e is OutOfMemoryException)
                    throw;
                return null;  // no copy, or a broken one
            }
        }

        static bool Odd(string part)
        {
            return part.Length == 0 || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal) || part.IndexOfAny("/:*?\"<>|".ToCharArray()) >= 0;
        }

        string NameOf(Slot s)
        {
            string data = Path.GetDirectoryName(Path.GetDirectoryName(s.Saves));
            var b = builds().Where(x => x.Root != null && x.Root.Length > 3 && data.StartsWith(x.Root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Root.Length).FirstOrDefault();
            if (b != null)
                return b.Name;
            string usual = null, runner = s.Points.Select(p => p.Runner).FirstOrDefault(r => !String.IsNullOrEmpty(r)), name;
            for (int i = 0; i < Usual.GetLength(0); i++)
                if (Files.CI.Equals(data, Path.Combine(Usual[i, 0] == "la" ? local : roaming, Usual[i, 1])))
                    usual = Usual[i, 2];
            // LARP's folder is also VODKA's when it was never set up by its launcher.
            if (runner != null && Runners.TryGetValue(runner, out name) && (usual == null || usual == "LARP"))
                return name;
            return usual ?? (Path.GetFileName(data).Equals("data", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Path.GetDirectoryName(data)) : Path.GetFileName(data));
        }

        // The game's own saves. Beside them it keeps the player's profile and settings.
        static int Count(IEnumerable<string> files)
        {
            return files.Select(f => f.Split('\\')).Where(p => p.Length > 3 && p[2].StartsWith("SARC", StringComparison.OrdinalIgnoreCase)).Select(p => String.Join("\\", p.Take(3))).Distinct(Files.CI).Count();
        }

        static string Key(string saves)
        {
            return Files.Hash(Files.Utf8.GetBytes(saves.ToLowerInvariant())).Substring(0, 8);
        }

        Slot One(string key)
        {
            var s = Slots().FirstOrDefault(x => Key(x.Saves) == key);
            Files.Require(s != null, "Those saves aren’t there any more.");
            return s;
        }

        static Point One(Slot s, string id)
        {
            var p = s.Points.FirstOrDefault(x => x.Id == id);
            Files.Require(p != null, "That backup isn’t there any more.");
            return p;
        }

        // ---- What it does ----

        // Null when the newest of the player's own holds the same.
        public string Make(string key)
        {
            var s = One(key);
            using (Hold(s.Saves))
            {
                Mend();
                Files.Require(Any(s.Saves), "There are no saves to copy yet.");
                var now = Look(s.Saves);
                var last = s.Points.FirstOrDefault(p => p.Kind == "mine");
                if (last != null && Same(now, last.Files))
                    return null;
                return Path.GetFileName(Store(s, now, "mine").At);
            }
        }

        // The backup with what was there before, "" when there was nothing, or null when it's the same already.
        public string Restore(string key, string id)
        {
            var s = One(key);
            using (Hold(s.Saves))
            {
                Mend();
                var p = One(s, id);
                string beside = Path.GetDirectoryName(s.Saves);
                Files.Require(Disk.IsFolder(beside), "The folder these saves were in isn’t there any more:\n" + beside);
                foreach (var f in p.Files)
                    Files.Require(Holds(Path.Combine(p.At, "saves", f.Key), f.Value), "This backup is damaged, so your progress was left alone. Try another one.");
                var now = Disk.IsFolder(s.Saves) ? Look(s.Saves) : new Dictionary<string, Tuple<long, string>>();
                if (Same(now, p.Files))
                    return null;
                Room(beside, p.Files);
                var before = now.Count == 0 ? null : Store(s, now, "before");
                string stamp = before != null ? Path.GetFileName(before.At) : Stamp(s), staged = Path.Combine(beside, "kerosene-restore-" + stamp), aside = Path.Combine(beside, "kerosene-before-" + stamp);
                Disk.Make(own);
                Disk.Write(note, Files.Utf8.GetBytes(s.Saves));  // so that the next start of the app can finish this one
                try
                {
                    Copy(Path.Combine(p.At, "saves"), staged, p.Files);
                    Step("staged");
                    Closed(s.Saves);
                    Files.Require(!Disk.IsFolder(s.Saves) || Same(Look(s.Saves), now), Changed);
                    bool had = Disk.IsFolder(s.Saves);
                    if (had)
                        Disk.Move(s.Saves, aside);
                    Step("aside");
                    try
                    {
                        Disk.Move(staged, s.Saves);
                    }
                    catch (IOException)
                    {
                        if (had)
                            Disk.Move(aside, s.Saves);
                        throw;
                    }
                    Step("swapped");
                }
                finally
                {
                    Mend();
                }
                SetupLog.Write("saves.restored");
                return before == null ? "" : Path.GetFileName(before.At);
            }
        }

        // Only one of the app's own, and only the files it put there.
        public void Delete(string key, string id)
        {
            var p = One(One(key), id);
            Files.Require(id.StartsWith("k-", StringComparison.Ordinal), "Automatic backups can’t be deleted here.");
            var mine = p.Files.ToDictionary(f => @"saves\" + f.Key, f => f.Value.Item1, Files.CI);
            mine["backup.json"] = -1;
            Files.Require(Drop(p.At, mine), "There’s something else in that folder, so it was left alone:\n" + p.At);
            SetupLog.Write("saves.deleted");
        }

        const string Changed = "Your saves changed while they were being copied, so nothing was done. Close the game and try again.";

        // ---- Careful parts ----

        void Closed(string saves)
        {
            string runs = Runs(new HashSet<string>(Games.Concat(builds().SelectMany(Programs).Select(Path.GetFileNameWithoutExtension)), Files.CI));
            if (runs != null)
                throw new IOException("Close the game first. " + runs + " is running, and your saves may be in use.");
            string beside = Path.GetDirectoryName(saves);
            if (Disk.IsFolder(beside) && Disk.List(beside).Any(i => i.Folder && Regex.IsMatch(i.Name, "^vicehook-(restore|before)-")))
                throw new IOException("The game is still putting back a backup you chose there. Start the game once so it can finish, or cancel it there under Mods, Save backups.");
        }

        // The name ViceHook holds while a game uses these saves, whatever its program is called.
        Mutex Hold(string saves)
        {
            Closed(saves);
            ulong hash = 14695981039346656037;
            foreach (char c in saves.ToLowerInvariant())
                hash = unchecked((hash ^ c) * 1099511628211);
            bool alone = false;
            Mutex m = null;
            try
            {
                m = new Mutex(false, @"Global\ViceHook-saves-" + hash.ToString("x16"), out alone);
            }
            catch (UnauthorizedAccessException)
            {
                // A game that runs as administrator has it.
            }
            if (alone)
                return m;
            if (m != null)
                m.Dispose();
            throw new IOException("Close the game first. It’s using these saves.");
        }

        static Dictionary<string, Tuple<long, string>> Look(string saves)
        {
            var before = Disk.Tree(saves);
            Files.Require(before.Values.Sum(i => i.Size) <= Most, "These saves are over 1 GB, which can’t be right. Look in the folder:\n" + saves);
            var all = before.ToDictionary(f => f.Key, f => Tuple.Create(f.Value.Size, Files.Hash(Disk.Read(Path.Combine(saves, f.Key), Most))), Files.CI);
            var after = Disk.Tree(saves);
            Files.Require(after.Count == before.Count && before.All(f => after.ContainsKey(f.Key) && after[f.Key].Size == f.Value.Size && after[f.Key].Written == f.Value.Written), Changed);
            return all;
        }

        static bool Same(Dictionary<string, Tuple<long, string>> a, Dictionary<string, Tuple<long, string>> b)
        {
            return a.Count == b.Count && a.All(f => b.ContainsKey(f.Key) && b[f.Key].Equals(f.Value));
        }

        static bool Holds(string file, Tuple<long, string> what)
        {
            try
            {
                return Files.Hash(Disk.Read(file, what.Item1)) == what.Item2;
            }
            catch (IOException)
            {
                return false;
            }
        }

        static void Room(string at, Dictionary<string, Tuple<long, string>> files)
        {
            Files.Require(new DriveInfo(at.Substring(0, 1)).AvailableFreeSpace / 3 > files.Values.Sum(f => f.Item1), "There isn’t enough free space on drive " + at.Substring(0, 2) + " for a copy of your saves.");
        }

        string Stamp(Slot s)
        {
            for (var at = DateTime.Now;; at = at.AddSeconds(1))
            {
                string stamp = at.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), to = Path.Combine(own, Key(s.Saves), stamp);
                if (!Disk.IsFolder(to) && !Disk.IsFolder(to + ".partial"))
                    return stamp;
            }
        }

        // It has its real name only once it's whole and checked.
        Point Store(Slot s, Dictionary<string, Tuple<long, string>> files, string kind)
        {
            Files.NoLinks(own);
            Disk.Make(own);
            Room(own, files);
            string stamp = Stamp(s), at = Path.Combine(own, Key(s.Saves), stamp), part = at + ".partial";
            try
            {
                Copy(s.Saves, Path.Combine(part, "saves"), files);
                Disk.Write(Path.Combine(part, "backup.json"), Files.Utf8.GetBytes(new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Serialize(new Dictionary<string, object> {
                    { "made_by", Ours }, { "version", 1 }, { "name", stamp }, { "kind", kind }, { "source", s.Saves }, { "runner", s.Points.Select(p => p.Runner).FirstOrDefault(r => !String.IsNullOrEmpty(r)) ?? "" },
                    { "files", files.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => new { path = @"saves\" + f.Key, size = f.Value.Item1, sha256 = f.Value.Item2 }).ToArray() } })));
                Step("copied");
                Disk.Move(part, at);
            }
            catch (Exception)
            {
                Clear(part);
                throw;
            }
            var made = Read(at, false);
            Files.Require(made != null && Same(made.Files, files), "The copy of your saves couldn’t be checked, so nothing was changed.");
            SetupLog.Write("saves.copied kind=" + kind);
            return made;
        }

        static void Copy(string from, string to, Dictionary<string, Tuple<long, string>> files)
        {
            foreach (var f in files)
            {
                var bytes = Disk.Read(Path.Combine(from, f.Key), f.Value.Item1);
                Files.Require(Files.Hash(bytes) == f.Value.Item2, Changed);
                string file = Path.Combine(to, f.Key);
                Disk.Make(file.Substring(0, file.LastIndexOf('\\')));
                Disk.Write(file, bytes);
                Files.Require(Holds(file, f.Value), "A file couldn’t be written and checked. Your saves are as they were.");
            }
        }

        // Finishes or takes back a restore that was cut off, by a crash or a power cut. Safe to call at any time.
        public void Mend()
        {
            try
            {
                if (!Disk.IsFile(note))
                    return;
                string saves = Files.Utf8.GetString(Disk.Read(note, 1 << 16)), beside = Path.GetDirectoryName(saves);
                if (!saves.EndsWith("\\" + Title + "\\saves", StringComparison.OrdinalIgnoreCase) || !Disk.IsFolder(beside))
                    return;
                Closed(saves);
                var left = Disk.List(beside).Where(i => i.Folder && !i.Link && Regex.IsMatch(i.Name, @"^kerosene-(before|restore)-\d{8}-\d{6}$")).Select(i => i.Name).OrderByDescending(n => n).ToList();
                foreach (string name in left.Where(n => n.StartsWith("kerosene-before-", StringComparison.Ordinal)))
                {
                    string aside = Path.Combine(beside, name);
                    if (!Disk.IsFolder(saves))
                        Disk.Move(aside, saves);
                    else
                    {
                        // Gone only when the backup with the same files is there.
                        var kept = Read(Path.Combine(own, Key(saves), name.Substring(16)), false);
                        if (kept == null || !Drop(aside, kept.Files.ToDictionary(f => f.Key, f => f.Value.Item1, Files.CI)))
                            SetupLog.Write("saves.aside left");
                    }
                }
                foreach (string name in left.Where(n => n.StartsWith("kerosene-restore-", StringComparison.Ordinal)))
                    Clear(Path.Combine(beside, name));
                if (Disk.IsFolder(saves) && !Disk.List(beside).Any(i => i.Name.StartsWith("kerosene-", StringComparison.Ordinal)))
                    Disk.Delete(note);
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is InvalidDataException))
                    throw;
                SetupLog.Failure("saves", e);  // the next time then
            }
        }

        // Deletes a folder that holds just these files. -1: any size. Anything else in it, and all of it stays.
        static bool Drop(string at, Dictionary<string, long> files)
        {
            var there = Disk.Tree(at);
            if (there.Any(f => !files.ContainsKey(f.Key) || files[f.Key] >= 0 && files[f.Key] != f.Value.Size))
                return false;
            foreach (string f in there.Keys.OrderBy(f => f == "backup.json"))  // last, so that half of it is still known
                Disk.Delete(Path.Combine(at, f));
            Disk.Empty(at);
            return !Disk.IsFolder(at);
        }

        // Only for a folder this app was still filling.
        static void Clear(string at)
        {
            if (!Disk.IsFolder(at))
                return;
            foreach (string f in Disk.Tree(at).Keys)
                Disk.Delete(Path.Combine(at, f));
            Disk.Empty(at);
        }

        // Files by Windows' own calls: a save's path can be longer than the 260 letters .NET stops at here.
        static class Disk
        {
            public sealed class Item
            {
                public string Name;
                public bool Folder, Link;
                public long Size, Written;
            }

            static string Long(string p)
            {
                return @"\\?\" + p;
            }
            static IOException Failed(string what, string at, int error = 0)
            {
                error = error != 0 ? error : Marshal.GetLastWin32Error();
                return new IOException(what + " " + new Win32Exception(error).Message.TrimEnd('.') + ".\n" + at, unchecked((int)0x80070000 | error));
            }
            public static bool IsFolder(string p)
            {
                uint a = GetFileAttributesW(Long(p));
                return a != 0xffffffff && (a & 0x10) != 0;
            }
            public static bool IsFile(string p)
            {
                uint a = GetFileAttributesW(Long(p));
                return a != 0xffffffff && (a & 0x10) == 0;
            }

            public static List<Item> List(string at)
            {
                var all = new List<Item>();
                Found f;
                IntPtr h = FindFirstFileW(Long(at) + @"\*", out f);
                if (h == new IntPtr(-1))
                    throw Failed("A folder can’t be read.", at);
                try
                {
                    do
                        if (f.Name != "." && f.Name != "..")
                            all.Add(new Item { Name = f.Name, Folder = (f.Attributes & 0x10) != 0, Link = (f.Attributes & 0x400) != 0 && (f.Tag & 0x20000000) != 0,
                                               Size = (f.Attributes & 0x441000) != 0 ? -1 : (long)f.SizeHigh << 32 | f.SizeLow, Written = f.Written });
                    while (FindNextFileW(h, out f));
                    int e = Marshal.GetLastWin32Error();
                    if (e != 18)
                        throw Failed("A folder can’t be read.", at, e);
                }
                finally
                {
                    FindClose(h);
                }
                return all;
            }

            // Every file, by its path inside the folder. Links and files that are only online stop it.
            public static Dictionary<string, Item> Tree(string root)
            {
                var all = new Dictionary<string, Item>(Files.CI);
                var next = new Stack<string>(new[] { "" });
                while (next.Count > 0)
                {
                    string rel = next.Pop();
                    foreach (var i in List(rel == "" ? root : root + "\\" + rel))
                    {
                        string path = rel == "" ? i.Name : rel + "\\" + i.Name;
                        if (i.Link)
                            throw new IOException("There’s a link inside this folder, and the app won’t follow it:\n" + root + "\\" + path);
                        if (i.Folder)
                        {
                            next.Push(path);
                            continue;
                        }
                        if (i.Size < 0)
                            throw new IOException("A save is only online, like OneDrive keeps them. Make it available on this PC first:\n" + root + "\\" + path);
                        all[path] = i;
                        if (all.Count > 20000)
                            throw new IOException("There are too many files in this folder to be saves:\n" + root);
                    }
                }
                return all;
            }

            public static byte[] Read(string file, long most)
            {
                using (var h = CreateFileW(Long(file), 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid)
                        throw Failed("A file can’t be read.", file);
                    using (var s = new FileStream(h, FileAccess.Read))
                    {
                        if (s.Length > most)
                            throw new IOException("A file isn’t the size it should be:\n" + file);
                        var bytes = new byte[s.Length];
                        for (int at = 0, n; at < bytes.Length; at += n)
                            if ((n = s.Read(bytes, at, bytes.Length - at)) == 0)
                                throw new IOException("A file got shorter while it was read:\n" + file);
                        return bytes;
                    }
                }
            }

            public static void Write(string file, byte[] bytes)
            {
                using (var h = CreateFileW(Long(file), 0x40000000, 0, IntPtr.Zero, 2, 0x80, IntPtr.Zero))
                {
                    if (h.IsInvalid)
                        throw Failed("A file can’t be written.", file);
                    using (var s = new FileStream(h, FileAccess.Write))
                    {
                        s.Write(bytes, 0, bytes.Length);
                        s.Flush(true);
                    }
                }
            }

            public static void Make(string folder)
            {
                if (IsFolder(folder))
                    return;
                int up = folder.LastIndexOf('\\');
                if (up > 2)
                    Make(folder.Substring(0, up));
                if (!CreateDirectoryW(Long(folder), IntPtr.Zero) && !IsFolder(folder))
                    throw Failed("A folder can’t be made.", folder);
            }

            // A virus scanner can have a file in it open for a moment.
            public static void Move(string from, string to)
            {
                for (int tries = 0; !MoveFileExW(Long(from), Long(to), 8); tries++)
                {
                    int e = Marshal.GetLastWin32Error();
                    if (tries >= 8)
                        throw Failed("Another program is using your saves. Close it and try again.", from, e);
                    Thread.Sleep(250);
                }
            }

            public static void Delete(string file)
            {
                SetFileAttributesW(Long(file), 0x80);
                if (!DeleteFileW(Long(file)) && IsFile(file))
                    throw Failed("A file can’t be deleted.", file);
            }

            // Only folders without files go.
            public static void Empty(string folder)
            {
                foreach (var i in List(folder).Where(i => i.Folder && !i.Link))
                    Empty(folder + "\\" + i.Name);
                RemoveDirectoryW(Long(folder));
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
            struct Found
            {
                public uint Attributes;
                public long Created, Used, Written;
                public uint SizeHigh, SizeLow, Tag, Reserved;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
                public string Name;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
                public string Short;
            }
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern IntPtr FindFirstFileW(string path, out Found found);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool FindNextFileW(IntPtr h, out Found found);
            [DllImport("kernel32")]
            static extern bool FindClose(IntPtr h);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern uint GetFileAttributesW(string path);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool SetFileAttributesW(string path, uint attributes);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool CreateDirectoryW(string path, IntPtr security);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool RemoveDirectoryW(string path);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool DeleteFileW(string path);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern bool MoveFileExW(string from, string to, uint flags);
        }
    }
}
