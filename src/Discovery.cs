using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    sealed class Target
    {
        public string Name, Root, Mods, Loader, Exe, Version, Family;
        readonly string key;

        // The first release of Kerosene that works here, and the programs that have to be closed.
        public string Since;
        public string[] Programs;

        // And the first ViceHook that does, when that can come without a new Kerosene.
        public string NeedsHook;

        // The launcher's own file that switches Kerosene on.
        public string Switch;

        // A mods folder this emulator used before: the player's settings there come along to a folder without any.
        // Moved means nothing loads it any more, so the copy there goes.
        public string From;
        public bool Moved;

        // One of Also that gets a Kerosene as well, because this emulator's older versions only look there.
        public string Twin;

        // The folder a launcher keeps its data in, when it isn't the one with its mods.
        public string Data;

        // The other mods folders it can load a Kerosene from, each with what Kerosene's own installer calls it ("" for
        // nothing), and every darner-settings.txt Darner may read.
        public readonly Dictionary<string, string> Also = new Dictionary<string, string>(Files.CI);
        public readonly HashSet<string> Settle = new HashSet<string>(Files.CI);

        // What Kerosene's own installer calls it, when that isn't its folder: it's how update.bat finds it again.
        public string Arg;

        // A launcher Kerosene doesn't know by name. It goes in the way that works for LARP's forks.
        public bool Strange;

        // Which programs run now. The tests have their own answer.
        internal static Func<string, bool> Running = name =>
        {
            var all = Process.GetProcessesByName(name);
            foreach (var p in all)
                p.Dispose();
            return all.Length > 0;
        };

        // Whether the game of a launcher runs that is the same program as its game.
        internal static Func<string, bool> Playing = program => Session.Find(new[] { program }) != null;

        // The Americas Launcher's part, for a copy it manages: First is a mods folder it has the emulator load before
        // the copy's own, and Spare means the launcher starts another copy of the same emulator.
        public bool Americas, Spare;
        public string First;
        public string Asi
        {
            get {
                return Path.Combine(Mods, "Kerosene.asi");
            }
        }
        public string Settings
        {
            get {
                return Path.Combine(Mods, @"Kerosene\settings.ini");
            }
        }
        public string Hook
        {
            get {
                return Path.Combine(Mods, "ViceHook.dll");
            }
        }
        // VIctory - Bogdy: the installer wrote F2 there for a Kerosene that didn't know it.
        public string Key
        {
            get {
                var own = Name == Discovery.Bogdy ? Regex.Match(Files.Text(Settings), @"(?im)^\s*menu_key\s*=\s*(\S+)\s*$") : null;
                return own != null && own.Success && !Files.CI.Equals(own.Groups[1].Value, "auto") ? own.Groups[1].Value : key;
            }
        }

        // Whether the player's settings still have to come along from the folder used before.
        public bool Carries
        {
            get {
                return From != null && !Directory.Exists(Path.Combine(Mods, "Kerosene")) &&
                       Directory.Exists(Path.Combine(From, "Kerosene"));
            }
        }

        // Whether Kerosene is only in the folder used before, where this emulator's newer versions don't look.
        public bool Elsewhere
        {
            get {
                return Installed && From != null && !File.Exists(Asi) && File.Exists(Path.Combine(From, "Kerosene.asi"));
            }
        }

        // A text file of the mods folder, from the folder used before while it hasn't come along yet.
        public string Text(string path)
        {
            return Files.Text(Carries && path.StartsWith(Mods + "\\", StringComparison.OrdinalIgnoreCase)
                                  ? From + path.Substring(Mods.Length)
                                  : path);
        }

        public bool Installed
        {
            get {
                return Version != null;
            }
        }

        public Target(string name, string root, string exe, string loader, string key, string family = null,
                      string mods = null)
        {
            Name = name;
            Root = Files.Full(root);
            Mods = mods == null ? Files.Under(Root, "mods") : Files.Full(mods);
            Files.NoLinks(Mods);
            Exe = exe;
            Loader = loader == null ? null : Files.Under(Root, loader);
            this.key = key;
            Family = family ?? (key == "F6" || key == "F7" ? "victory-darner" : "larp");
            Refresh();
        }

        // Whether this emulator needs a newer Kerosene than this one.
        public bool TooNew(string tag)
        {
            return Since != null && Release.Compare(tag, Since) < 0;
        }

        // One emulator found twice, knowing more each time.
        public void Join(Target other)
        {
            foreach (var more in other.Also)
                Also[more.Key] = more.Value;
            Settle.UnionWith(other.Settle);
            From = From ?? other.From;
            if (other.Also.Count > 0)
                Refresh();
        }

        // With another copy that loads first, the oldest one counts: it's the one to update. That can be the only one.
        public void Refresh()
        {
            Version = VersionIn(Mods);
            if (Version == null && Name != "Darner" && From == null)
                return;
            foreach (string mods in Also.Keys)
            {
                string other = Version == null && Discovery.Shared(mods) ? null : VersionIn(mods);
                if (other != null && (Version == null || Release.Valid(Version) &&
                                                             (!Release.Valid(other) || Release.Compare(other, Version) < 0)))
                    Version = other;
            }
        }

        // What each Kerosene.asi says, for as long as the file is the same: it's 10 MB, and there's one for each emulator.
        static readonly Dictionary<string, string> versions = new Dictionary<string, string>();

        internal static string VersionIn(string mods)
        {
            string asi = Path.Combine(mods, "Kerosene.asi"), said;
            var file = new FileInfo(asi);
            if (!file.Exists)
                return null;
            string key = asi.ToUpperInvariant() + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks + "|" + file.CreationTimeUtc.Ticks;
            bool known;
            lock (versions) known = versions.TryGetValue(key, out said);
            if (!known)
            {
                var tag = Regex.Match(Encoding.ASCII.GetString(Files.Read(asi, 64 * 1024 * 1024)), @"KEROSENE-VERSION:([0-9A-Za-z.+-]+):");
                said = tag.Success ? tag.Groups[1].Value : null;
                lock (versions) versions[key] = said;
            }
            string value = said ?? Files.Text(Path.Combine(mods, @"Kerosene\version.txt")).Trim();
            return Release.Valid(value) ? value : "unknown";
        }

        public void CheckClosed()
        {
            if (Exe != null)
                Files.Require(File.Exists(Exe), "Emulator moved. Scan again: " + Name);
            string[] processes = Programs != null ? Programs
                                 : Exe == null
                                     ? (Name == "Darner"   ? new[] { "darner" }
                                        : Name == "MiniXS" ? new[] { "MiniXS" }
                                                           : new[] { "victory", "foxhound", "oceandrive" })
                                     : new[] { Path.GetFileNameWithoutExtension(Exe) };
            foreach (string name in processes)
                if (Running(name))
                    throw new IOException("Close " + name + " and try again. The app won't stop it for you.");
            if (Name == Discovery.Hooked && Playing(Exe))
                throw new IOException("Close the game on EngineHook and try again. Its own window can stay open.");
            foreach (string path in new[] { Asi, Hook, Loader })
                if (path != null && File.Exists(path))
                {
                    Files.NoLinks(path);
                    try
                    {
                        // A game holds these for as long as it runs; a virus scan only for a moment.
                        Batch.Patiently(() =>
                        {
                            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                            {
                            }
                        });
                    }
                    catch (IOException)
                    {
                        throw new IOException("In use. Close the game and try again:\n" + path);
                    }
                }
        }
    }

    sealed partial class Discovery
    {
        // What VIctory - Bogdy is called here. Unlike the other VIctory builds it loads the mods beside its program.
        public const string Bogdy = "VIctory - Bogdy";
        public const string Hooked = "EngineHook";
        public const string Cnf2 = "CNF 2.0";
        readonly string local;
        internal string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        // The tests have their own, and folders of their own to look in instead of this PC's.
        internal Func<string, string> Env = Environment.GetEnvironmentVariable;
        internal string[] Places = null;
        internal string Local
        {
            get {
                return local;
            }
        }
        public string Home
        {
            get {
                // Still "Setup": the backups, receipts and logs from before the app was renamed are here.
                return Path.Combine(local, @"Kerosene\Setup");
            }
        }
        public Discovery(string localData)
        {
            local = Files.Full(localData);
        }

        // Darner's home, with darner-settings.txt: its own folder, or one the player picked in its menu or in Windows.
        string DarnerHome()
        {
            string own = Path.Combine(local, "darner");
            try
            {
                string pick = Env("DARNER_HOME");
                if (String.IsNullOrWhiteSpace(pick))
                {
                    pick = null;
                    foreach (var l in Files.Text(Path.Combine(own, "folders.txt")).Split('\n'))
                        if (l.StartsWith("DARNER_HOME=", StringComparison.OrdinalIgnoreCase))
                            pick = l.Substring(12);
                }
                pick = String.IsNullOrWhiteSpace(pick) ? own : Files.Full(pick.Trim().Trim('"'));
                return Directory.Exists(Path.GetPathRoot(pick)) ? pick : own;
            }
            catch (Exception)
            {
                return own; // Not a folder here, or a file that can't be read: its mods load from its own one either way.
            }
        }

        // Whether a mods folder is another emulator's too, with its program there: Darner reads it, but it isn't Darner's.
        internal static bool Shared(string mods)
        {
            string root = Path.GetDirectoryName(mods);
            return new[] { "vodka*.exe", "tequila.exe", "victory-amd.exe", "larp*.exe", "bandaid*.exe", "enginehook.exe", "cnf.exe" }.Any(n => MatchExe(root, n) != null) ||
                   MatchExe(Path.Combine(root, "bin"), "larp*.exe") != null || File.Exists(Path.Combine(root, @"bin\cnf.exe"));
        }

        // Darner loads mods from %LOCALAPPDATA%\darner\mods, wherever darner.exe is and whatever home is picked. Before
        // that it reads mods beside darner.exe and one folder up, and a file it already has is skipped: a Kerosene there is
        // the one that runs. Up to v2026.12.08.01 it read the picked home's mods instead, and only with DARNER_MODS=1.
        Target Darner(string given)
        {
            string own = Path.Combine(local, "darner"), home = DarnerHome();
            string inner = Path.Combine(given, "bin");
            string program = MatchExe(given, "darner*.exe") != null ? given : MatchExe(inner, "darner*.exe") != null ? inner : null;
            bool source = File.Exists(Path.Combine(given, ".darner-root"));
            if (program == null && !source && File.Exists(Path.Combine(given, "darner-settings.txt")))
                home = given;
            var t = new Target("Darner", own, null, null, "F6");
            Action<string, string> also = (folder, arg) =>
            {
                string mods = folder == null ? null : Path.Combine(folder, "mods");
                if (mods != null && !Files.CI.Equals(mods, t.Mods) && !t.Also.ContainsKey(mods))
                    t.Also[mods] = arg;
            };
            if (program != null)
            {
                also(Path.GetDirectoryName(program), program);
                also(program, program);
            }
            also(home, home);
            if (!Files.CI.Equals(home, own))
                t.From = Path.Combine(home, "mods");
            t.Settle.Add(Path.Combine(home, "darner-settings.txt"));
            if (source)
                t.Settle.Add(Path.Combine(given, "darner-settings.txt"));
            t.Refresh();
            return t;
        }

        // Installed, DarlingLucia keeps everything in %LOCALAPPDATA%. Portable, in its Data folder. "dataDir" in its
        // settings can move the mods.
        Target Lucia(string root)
        {
            string data = File.Exists(Path.Combine(root, "portable.txt")) ? Path.Combine(root, "Data") : null;
            if (data == null)
                data = root = Path.Combine(local, "DarlingLucia");
            string settings = Path.Combine(data, "launcher-settings.json"), moved = Launchers.LuciaData(settings);
            return new Target("DarlingLucia", root, null, null, "F9", "victory-darner",
                              Path.Combine(moved == null ? data : Path.Combine(root, moved), "Mods")) {
                Since = Release.NewLaunchers, Switch = settings,
                Programs = new[] { "DarlingLucia Launcher", "DarlingLucia", "victory" }
            };
        }

        const string LuciaProgram = "DarlingLucia Launcher.exe";

        // Its folder, or its own bin, Data and Data\Mods. Another emulator's folder may be beside its launcher.
        Target LuciaIn(string root)
        {
            string own = Path.Combine(local, "DarlingLucia");
            if (Files.CI.Equals(root, own) || Files.CI.Equals(root, Path.Combine(own, "Mods")))
                return Lucia(own);
            if (!File.Exists(Path.Combine(root, LuciaProgram)))
            {
                if (Files.CI.Equals(Path.GetFileName(root), "Mods"))
                    root = Path.GetDirectoryName(root);
                if (!new[] { "Data", "bin" }.Contains(Path.GetFileName(root), Files.CI))
                    return null;
                root = Path.GetDirectoryName(root);
            }
            return File.Exists(Path.Combine(root, LuciaProgram)) ? Lucia(root) : null;
        }

        // Nerr 7 has a place of its own for Kerosene, needs no loader, and doesn't start while an older copy and its loader
        // are still there. Other builds have hustler_game.dll too, so it only counts with Nerr.exe beside runtime.
        static bool IsNerr7(string runtime)
        {
            string up = runtime == null ? null : Path.GetDirectoryName(runtime);
            return up != null && File.Exists(Path.Combine(runtime, @"bin\hustler_game.dll")) &&
                   File.Exists(Path.Combine(up, "Nerr.exe"));
        }

        static Target Nerr7(string root)
        {
            string up = Path.GetDirectoryName(root);
            string runtime = IsNerr7(root) ? root
                             : IsNerr7(Path.Combine(root, "runtime")) ? Path.Combine(root, "runtime")
                             : IsNerr7(up) && new[] { "bin", "mods", "kerosene" }.Contains(Path.GetFileName(root), Files.CI) ? up
                                                                                                                         : null;
            if (runtime == null)
                return null;
            return new Target("Nerr 7", runtime, Path.Combine(Path.GetDirectoryName(runtime), "Nerr.exe"), null, "F11", "larp",
                              Path.Combine(runtime, "kerosene")) {
                Since = Release.NewLaunchers, Switch = Path.Combine(runtime, "options.ini"),
                From = Path.Combine(runtime, "mods"), Moved = true,
                Programs = new[] { "Nerr", "Nerr Launcher", "larp", "hustler" }
            };
        }

        // Vodka and its forks share one layout. The one that was picked, or the one that's there.
        static Target Vodka(string root, string named, string source)
        {
            var kinds = new[] { "vodka-continued.exe", "tequila.exe", "vodka.exe" };
            string exe = kinds.OrderBy(k => Files.CI.Equals(k, named) ? 0 : 1)
                             .Select(k => MatchExe(root, k))
                             .FirstOrDefault(e => e != null);
            if (exe == null && File.Exists(Path.Combine(root, "vodka-launcher.exe")))
                exe = MatchExe(root, "larp.exe");
            if (exe == null)
                return null;
            string program = Path.GetFileName(exe);
            bool tequila = Files.CI.Equals(program, "tequila.exe");
            string native = tequila ? Path.Combine(root, @"native\mods") : null;
            if (native != null && Target.VersionIn(native) == null)
                native = null;
            return new Target(tequila ? "Tequila"
                              : Files.CI.Equals(program, "vodka-continued.exe") ? "Vodka Continued"
                              : StartsWith(source, "README.md", "# vodka-rdna") ? "VODKA-RDNA"
                                                                                : "VODKA",
                              root, exe, "xinput1_4.dll", "F4") {
                Since = tequila ? Release.NewLaunchers : null, From = native, Moved = native != null,
                // Its native version runs the game in a larp.exe that it makes in its cache.
                Programs = Files.CI.Equals(program, "vodka-continued.exe") ? new[] { "vodka-continued", "larp" } : null
            };
        }

        // SHADDER's engine: the newest numbered one, not the legacy or No-RT one beside it. SHADDER Native has none of those.
        static string ShadderEngine(string root)
        {
            if (!Directory.Exists(root))
                return null;
            return MatchExe(root, "shadder-native.exe") ?? MatchExe(root, "shadder-classic.exe") ?? Directory.EnumerateFiles(root, "shadder*-engine.exe")
                .OrderByDescending(s => Int64.Parse(
                    "0" + Regex.Match(Path.GetFileName(s), @"^shadder-v(\d{1,9})", RegexOptions.IgnoreCase).Groups[1].Value))
                .ThenBy(s => s.Length)
                .FirstOrDefault();
        }

        static Target Shadder(string exe)
        {
            string engine = Path.GetDirectoryName(exe), name = Path.GetFileNameWithoutExtension(exe);
            // Both versions of SHADDER Native share one settings file, and its native one runs the game in a tequila.exe.
            bool native = !name.EndsWith("-engine", StringComparison.OrdinalIgnoreCase);
            return new Target("SHADDER", engine, exe, null, "F4") {
                Switch = Path.Combine(Path.GetDirectoryName(engine) ?? engine, native ? "shadder-native.ini" : name.Substring(0, name.Length - 7) + ".ini"),
                Programs = native ? new[] { "Shadder", "shadder-native", "shadder-classic", "shadder-legacy-engine", "shadder-nort-engine", "tequila" }
                                  : new[] { "Shadder", name, "shadder-legacy-engine", "shadder-nort-engine" }
            };
        }

        // Programs that mean their own emulator when they're picked, whatever else is in the folder.
        static readonly string[] Others = {
            "darner.exe", "foxhound.exe", "OceanDrive.exe", "vodka.exe", "vodka-launcher.exe", "vodka-continued.exe",
            "tequila.exe", "larp.exe", "larp-launcher.exe", "MiniXS.exe", "bandaid.exe", "Shadder.exe", "Nerr.exe",
            "Nerr Launcher.exe", "enginehook.exe", "cnf.exe"
        };

        // The launchers that don't load mods from a folder beside their program, and those whose files look like another's.
        Target Particular(string root, string named)
        {
            bool other = named != null && (Others.Contains(named, Files.CI) || Homes.Any(h => h.Program.IsMatch(named)));
            return (other ? null : LuciaIn(root)) ?? Nerr7(root) ?? EngineHook(root, named) ?? Cnf(root, named) ?? Homely(root, named);
        }

        // EngineHook is one program: its launcher, and the game when it's started with "play". It loads what's in mods beside it
        // by itself. The mods folder in its data is for changed game files, and nothing starts from there.
        Target EngineHook(string root, string named)
        {
            const string program = "enginehook.exe";
            Func<string, bool> has = d => d != null && d.Length > 3 && File.Exists(Path.Combine(d, program));
            string at = root, name = Path.GetFileName(root);
            if (!has(at) && (Files.CI.Equals(name, "mods") || Files.CI.Equals(name, "data")))
            {
                at = Path.GetDirectoryName(root);
                if (!has(at) && Files.CI.Equals(name, "mods") && Files.CI.Equals(Path.GetFileName(at), "data"))
                    at = Path.GetDirectoryName(at);
            }
            if (!has(at) || !Files.CI.Equals(named, program) && OtherIn(at, program))
                return null;
            string data = Setting("ENGINEHOOK_HOME") ?? Builds.Value(Path.Combine(at, "enginehook.toml"), "data_dir") ?? "data";
            return new Target(Hooked, at, Path.Combine(at, program), null, "F4", "larp") {
                Since = Release.NewestLaunchers, NeedsHook = Release.NewestHook, Arg = at, Programs = new string[0], Data = Path.Combine(at, data)
            };
        }

        // CNF 2.0 is cnf.exe in bin, with launch.cmd above it. It loads no mods itself, but it does load xinput1_4.dll, so it gets
        // ViceHook's loader as LARP does. An older launcher had a bin\cnf.exe too, beside series-x.cmd, and isn't this one.
        static Target Cnf(string root, string named)
        {
            const string program = "cnf.exe";
            bool picked = Files.CI.Equals(named, program);
            if (!picked && Files.CI.Equals(Path.GetFileName(root), "mods"))
                root = Path.GetDirectoryName(root);
            if (root == null || root.Length <= 3)
                return null;
            string bin = File.Exists(Path.Combine(root, program)) ? root : Path.Combine(root, "bin");
            bool flat = !Files.CI.Equals(Path.GetFileName(bin), "bin");
            string whole = flat ? bin : Path.GetDirectoryName(bin);
            if (whole == null || whole.Length <= 3 || !File.Exists(Path.Combine(bin, program)) || File.Exists(Path.Combine(whole, "series-x.cmd")) ||
                !picked && (OtherIn(whole, program) || OtherIn(bin, program)))
                return null;
            // The loader looks in the mods folder above the program's first, then beside it.
            string above = Path.Combine(Path.GetDirectoryName(bin), "mods"), beside = Path.Combine(bin, "mods"), hook = "ViceHook.dll";
            bool up = flat ? above.Length > 7 && File.Exists(Path.Combine(above, hook))
                           : File.Exists(Path.Combine(above, hook)) || !File.Exists(Path.Combine(beside, hook)) && (Directory.Exists(above) || !Directory.Exists(beside));
            return new Target(Cnf2, whole, Path.Combine(bin, program), flat ? "xinput1_4.dll" : @"bin\xinput1_4.dll", "F7", "larp", up ? above : beside) {
                Since = Release.NewestLaunchers, NeedsHook = Release.NewestHook
            };
        }

        string Setting(string name)
        {
            string value = (Env(name) ?? "").Trim().Trim('"');
            return value == "" ? null : value;
        }

        static string MatchExe(string root, string name)
        {
            if (!Directory.Exists(root))
                return null;
            return Directory.EnumerateFiles(root, name).OrderBy(s => s.Length).FirstOrDefault();
        }

        static bool StartsWith(string root, string file, string start)
        {
            string path = Path.Combine(root, file);
            if (!File.Exists(path))
                return false;
            Files.NoLinks(path);
            using (var reader = File.OpenText(path)) return (reader.ReadLine() ?? "")
                .StartsWith(start, StringComparison.OrdinalIgnoreCase);
        }

        static bool Runs(string root)
        {
            return new[] { "vodka.exe", "vodka-continued.exe", "tequila.exe", "victory*.exe", "foxhound*.exe", "oceandrive*.exe", "darner*.exe",
                           "MiniXS.exe" }.Any(n => MatchExe(root, n) != null);
        }

        // Built from source, the program that starts is in target\release. The copy in its deps folder is only the
        // compiler's: nothing starts it, so Kerosene there never loads (ACDevkit/Kerosene#359).
        static string Built(string root)
        {
            string up = Path.GetDirectoryName(root);
            if (Files.CI.Equals(Path.GetFileName(root), "deps") && IsRelease(up))
                return up;
            // Tequila's native version runs as a tequila.exe of its own, in its native folder. Both versions load the
            // mods beside the one above it. SHADDER Native and VIctory - Bogdy have such a folder too.
            if (Files.CI.Equals(Path.GetFileName(root), "native") && up != null &&
                new[] { "tequila.exe", "victory-amd.exe", "shadder-native.exe" }.Any(n => MatchExe(up, n) != null))
                return up;
            if (!Runs(root))
                foreach (string inner in new[] { @"target\release", "release" })
                {
                    string built = Path.Combine(root, inner);
                    if (IsRelease(built) && Runs(built))
                        return built;
                }
            return root;
        }

        static bool IsRelease(string root)
        {
            return root != null && Files.CI.Equals(Path.GetFileName(root), "release") &&
                   Files.CI.Equals(Path.GetFileName(Path.GetDirectoryName(root) ?? ""), "target");
        }

        // LARP's builds share one layout. BUILD.txt names some of them, and GIMZZY's has its own start files.
        static string Larp(string root)
        {
            string build = Files.Text(Path.Combine(root, "BUILD.txt"));
            return build.StartsWith("LarpCity", StringComparison.OrdinalIgnoreCase) ? "LarpCity"
                   : Regex.IsMatch(build, "iceboerg00(/|--)larp-amd", RegexOptions.IgnoreCase) ? "LARP-AMD"
                   : File.Exists(Path.Combine(root, "play.cmd")) && File.Exists(Path.Combine(root, @"bin\launch.ps1"))
                       ? "GIMZZY"
                       : "LARP";
        }

        // From 0.9 on, LARP-More-Better's program is beside its launcher, and only there once it has been set up. A larp.exe
        // in bin is a copy someone made for the older installer, or left from a version before.
        internal static Target MoreBetter(string root)
        {
            Func<string, bool> has = n => File.Exists(Path.Combine(root, n));
            if (!has("larp-launcher.exe") || has("COPYRIGHT-GIMZZY.txt") ||
                !(has("larp_runtime.dll") ||
                  MatchExe(Path.Combine(root, "bin"), "larp*.exe") == null && (has("release-manifest.json") || has("larp-manifest.json"))))
                return null;
            return new Target("LARP-More-Better", root, has("larp.exe") ? Path.Combine(root, "larp.exe") : null, null, "F4") {
                Programs = new[] { "larp", "larp-znver5", "larp-launcher" }
            };
        }

        public Target Identify(string input)
        {
            var root = Files.Full(input);
            string named = null;
            if (File.Exists(root))
            {
                named = Path.GetFileName(root);
                root = Path.GetDirectoryName(root);
            }
            if (!Directory.Exists(root) || root.Length <= 3)
                return null;
            Files.NoLinks(root);
            Files.Require(!OtherRevive(root, named), "This ReVIve is another launcher with the same name, by Jrjy3. Kerosene doesn’t support it yet.");
            var particular = Particular(root, named);
            if (particular != null)
                return particular;
            bool darner = named != null && Regex.IsMatch(named, @"^darner.*\.exe$", RegexOptions.IgnoreCase);
            bool fork = new[] { "vodka-continued.exe", "tequila.exe" }.Contains(named, Files.CI);
            if (Files.CI.Equals(Path.GetFileName(root), "mods"))
                root = Path.GetDirectoryName(root);
            if (Files.CI.Equals(Path.GetFileName(root), "bin") && MatchExe(root, "larp*.exe") != null &&
                !File.Exists(Path.Combine(root, "vodka-launcher.exe")))
                root = Path.GetDirectoryName(root);
            if (root == null || root.Length <= 3)
                return null;
            Files.NoLinks(root);
            root = Built(root);
            Files.NoLinks(root);
            // The source folder of a build, which has its README.md and .larp-root.
            string source = IsRelease(root) ? Path.GetDirectoryName(Path.GetDirectoryName(root)) : root;
            string exe = MatchExe(root, "victory-amd.exe");
            if (exe != null && !(named != null && Others.Concat(new[] { "victory.exe" }).Contains(named, Files.CI)))
                return new Target(Bogdy, root, exe, null, "F4", "victory-darner");
            if (!darner && !fork &&
                (Files.CI.Equals(root, Path.Combine(local, "victory")) ||
                 MatchExe(root, "victory*.exe") != null || MatchExe(root, "foxhound*.exe") != null ||
                 MatchExe(root, "oceandrive*.exe") != null))
                return new Target("VIctory / foxhound / Ocean Drive", Path.Combine(local, "victory"), null,
                                  null, "F7");
            if (!fork &&
                (Files.CI.Equals(root, Path.Combine(local, "darner")) || MatchExe(root, "darner*.exe") != null ||
                 MatchExe(Path.Combine(root, "bin"), "darner*.exe") != null || File.Exists(Path.Combine(root, ".darner-root")) ||
                 File.Exists(Path.Combine(root, "darner-settings.txt")) || Files.CI.Equals(root, DarnerHome())))
                return Darner(root);
            if (File.Exists(Path.Combine(root, "MiniXS.exe")) ||
                (Files.CI.Equals(root, Path.Combine(local, "larp")) &&
                 Directory.Exists(Path.Combine(root, "mods"))))
                return new Target("MiniXS", Path.Combine(local, "larp"), null, null, "F4");
            if (MatchExe(Path.Combine(root, "runtime", "bin"), "larp*.exe") != null)
                root = Path.Combine(root, "runtime");
            var better = MoreBetter(root);
            if (better != null)
                return better;
            exe = MatchExe(Path.Combine(root, "bin"), "larp*.exe");
            if (exe != null)
            {
                bool nerr = File.Exists(Path.Combine(Path.GetDirectoryName(root), "Nerr Launcher.exe")) ||
                            Files.CI.Equals(Path.GetFileName(root), "runtime");
                // Up to 0.6.3 it's "larp-more-better", in 0.8.1 "LarpMoreBetter" and in bin.
                bool native = new[] { "larp-more-better", "LarpMoreBetter" }.Any(
                    n => StartsWith(root, "BUILD.txt", n) || StartsWith(root, @"bin\BUILD.txt", n) || StartsWith(root, "README.md", "# " + n));
                return new Target(nerr     ? "Nerr"
                                  : native ? "LARP-More-Better"
                                           : Larp(root),
                                  root, exe, native ? null : @"bin\xinput1_4.dll", nerr ? "F5" : "F4") {
                    // Some have one for each kind of processor.
                    Programs = Directory.EnumerateFiles(Path.GetDirectoryName(exe), "larp*.exe").Select(Path.GetFileNameWithoutExtension).ToArray()
                };
            }
            if (File.Exists(Path.Combine(root, @"bin\vodka.exe")))
                root = Path.Combine(root, "bin");
            var vodka = Vodka(root, named, source);
            if (vodka != null)
                return vodka;
            exe = ShadderEngine(Path.Combine(root, "engine")) ?? ShadderEngine(root);
            if (exe != null)
                return Shadder(exe);
            exe = MatchExe(Path.Combine(root, "target", "release"), "bandaid*.exe") ??
                  MatchExe(root, "bandaid*.exe");
            if (exe == null && File.Exists(Path.Combine(source, ".larp-root")))
                exe = MatchExe(Path.Combine(source, "target", "release"), "larp*.exe");
            if (exe != null)
                return new Target("bandaid / LARP source", Path.GetDirectoryName(exe), exe, "xinput1_4.dll",
                                  "F4");
            return null;
        }

        // Every copy in a folder someone picked: the emulator there, or all the emulators of an Americas Launcher.
        public List<Target> All(string input)
        {
            var one = Identify(input);
            if (one != null)
                return new List<Target> { one };
            var root = Files.Full(input);
            if (File.Exists(root))
                root = Path.GetDirectoryName(root);
            string portable = Path.Combine(root, @"LauncherData\AmericasLauncher");
            return Directory.Exists(portable) ? Americas(portable)
                   : File.Exists(Path.Combine(root, "AmericasLauncher.exe")) ||
                           Files.CI.Equals(root, Path.Combine(local, "AmericasLauncher"))
                       ? Americas(Path.Combine(local, "AmericasLauncher"))
                       : new[] { Stranger(input) }.Where(t => t != null).ToList();
        }

        // The Americas Launcher's settings, or those from before its last save when a crash cut the file off.
        static Dictionary<string, object> Settings(string data)
        {
            foreach (string name in new[] { "config.json", "config.json.bak" })
            {
                try
                {
                    var read = new JavaScriptSerializer().DeserializeObject(Files.Text(Path.Combine(data, name)))
                                   as Dictionary<string, object>;
                    if (read != null)
                        return read;
                }
                catch (Exception)
                {
                }
            }
            return new Dictionary<string, object>();
        }

        static string Inside(string root, string relative)
        {
            try
            {
                return relative == "" ? null : Files.Under(root, relative);
            }
            catch (InvalidDataException)
            {
                return null; // A damaged note counts as none.
            }
        }

        // The program a release of the Americas Launcher starts, from the note it keeps beside it. active is false when
        // the player has built the emulator from source since: the launcher starts that build instead.
        static string ReleaseExe(string root, out bool active)
        {
            string exe = null;
            active = true;
            foreach (string line in Files.Text(Path.Combine(root, ".al-release.txt")).Split('\n'))
            {
                string value = line.Substring(line.IndexOf('=') + 1).Trim();
                if (line.StartsWith("exe=", StringComparison.OrdinalIgnoreCase))
                    exe = Inside(root, value);
                if (line.StartsWith("active=", StringComparison.OrdinalIgnoreCase))
                    active = value != "0";
            }
            active = active && exe != null && File.Exists(exe);
            return exe;
        }

        // Whether this one is in the list already. What it knows more is added there.
        internal static bool Known(List<Target> found, Target t)
        {
            var same = found.FirstOrDefault(o => Files.CI.Equals(o.Mods, t.Mods));
            if (same != null && same != t)
                same.Join(t);
            return same != null;
        }

        // Every emulator the Americas Launcher manages: the folders it installs into, those chosen in its settings, the
        // player's own copies it starts, and its downloads and builds of Vodka and the custom runners. data is the
        // folder with its config.json. This only reads.
        internal List<Target> Americas(string data)
        {
            var found = new List<Target>();
            if (!Directory.Exists(data))
                return found;
            var config = Settings(data);
            Func<string, string> get = key =>
            {
                object value;
                var text = config.TryGetValue(key, out value) ? value as string : null;
                return String.IsNullOrWhiteSpace(text) ? null : text.Trim().Trim('"');
            };
            string home = Path.GetDirectoryName(data), runners = get("CustomRunnersDir") ?? data;
            string vodka = get("VodkaInstallDir") ?? Path.Combine(local, "vodka");
            Action<string, string, bool> add = (path, id, spare) =>
            {
                try
                {
                    if (path == null)
                        return;
                    var t = Identify(path);
                    bool family = id == "vodka" || id == "vodka-rdna";
                    // A build of Vodka can still be named larp.exe, as Vodka's program once was.
                    if (t == null && family && File.Exists(path) && Files.CI.Equals(Path.GetFileName(path), "larp.exe"))
                        t = new Target("VODKA", Path.GetDirectoryName(path), path, "xinput1_4.dll", "F4");
                    if (t == null || Known(found, t))
                        return;
                    if (id == "vodka-rdna" && t.Name == "VODKA")
                        t.Name = "VODKA-RDNA";
                    if (family)
                        t.First = id == "vodka" ? Path.Combine(vodka, "mods")
                                                : Path.Combine(Roaming, @"app.vglalala.vodka-rdna\mods");
                    t.Americas = true;
                    t.Spare = spare;
                    found.Add(t);
                }
                catch (Exception)
                { /* A setting can name a folder that is gone or on another PC. */
                }
            };

            // One emulator can be here three times. The launcher starts the player's own copy, else the release, else
            // the build.
            var linked = new Dictionary<string, string>(Files.CI);
            object links;
            if (config.TryGetValue("LinkedRunners", out links) && links is Dictionary<string, object>)
                foreach (var pair in (Dictionary<string, object>)links)
                    if (pair.Value is string)
                        linked[pair.Key] = (string)pair.Value;
            var ids = new HashSet<string>(linked.Keys, Files.CI) { "vodka", "vodka-rdna" };
            foreach (string kind in new[] { "sources", "releases" })
            {
                try
                {
                    foreach (string folder in Directory.EnumerateDirectories(Path.Combine(runners, kind)).Take(64))
                        ids.Add(Path.GetFileName(folder));
                }
                catch (Exception)
                {
                }
            }
            ids.Remove("victory-bogdy"); // Only its package is started, never a build.
            foreach (string id in ids)
            {
                string own;
                bool active = false, chosen = linked.TryGetValue(id, out own);
                add(own, id, false);
                try
                {
                    string root = id == "vodka" ? vodka : Path.Combine(runners, "releases", id);
                    string exe = ReleaseExe(root, out active);
                    string source = Path.Combine(runners, "sources", id);
                    string built = Inside(source, Files.Text(Path.Combine(source, ".al-exe.txt")).Trim()) ?? source;
                    bool build = File.Exists(built) || Identify(source) != null;
                    add(exe != null && File.Exists(exe) ? exe : root, id, chosen || (!active && build));
                    add(File.Exists(built) ? built : source, id, chosen || active);
                }
                catch (Exception)
                {
                }
            }

            foreach (var folder in new[] {
                         get("CnfFolder") ?? Path.Combine(home, "CNF-Larp"),
                         get("CnfCommunityFolder") ?? Path.Combine(home, "CNF-Larp-Community"),
                         get("CnfAmdFolder") ?? Path.Combine(home, "CNF-Larp-AMD"),
                         Path.Combine(local, "gimzzylarp"),
                         Path.Combine(local, "larp-more-better"),
                         get("MiniXsLinkedDir") ?? Path.Combine(get("MiniXsFolder") ?? local, "minixs"),
                         get("DarnerFolder"),
                         get("ReVIctoryFolder") ?? Path.Combine(local, "revictory"),
                         get("FoxHoundFolder") ?? Path.Combine(data, "foxhound"),
                         Path.Combine(local, "VIctoryBogdy"),
                         Path.Combine(local, "vodka-continued"),
                         Path.Combine(local, "tequila"),
                         Path.Combine(local, "tequila-n"),
                         Path.Combine(local, "cnf"),
                     })
                add(folder, null, false);
            object more;
            if (config.TryGetValue("PlayerRunnerFolders", out more) && more is object[])
                foreach (var folder in ((object[])more).OfType<string>().Take(64))
                    add(folder, null, false);
            return found;
        }

        // Folders of any name that hold one of these launchers.
        static void Marked(string root, int levels, Action<string> add, int most = 512)
        {
            try
            {
                if (!Directory.Exists(root))
                    return;
                Files.NoLinks(root);
                foreach (var child in Directory.EnumerateDirectories(root).Take(most))
                {
                    foreach (string program in new[] { LuciaProgram, "Nerr.exe", "Shadder.exe", "vodka-continued.exe",
                                                       "tequila.exe", "victory-amd.exe", "darner.exe", "coroq-desktop.exe",
                                                       "Suspect-Launcher.exe", "leila.exe", "Clancy Launcher.exe", "mandy-launcher.exe",
                                                       "vcrr-launcher.exe", "start-kestrel-next.cmd", "revive.exe", "enginehook.exe",
                                                       @"bin\cnf.exe" })
                        if (File.Exists(Path.Combine(child, program)))
                            add(Path.Combine(child, program));
                    if (MoreBetter(child) != null)
                        add(child);
                    if (levels > 1)
                        Marked(child, levels - 1, add, 128);
                }
            }
            catch (Exception)
            { /* A folder that can't be read is skipped. */
            }
        }

        public List<Target> Find()
        {
            var found = new List<Target>();
            var seen = new HashSet<string>(Files.CI);
            Action<string> launcher = p =>
            {
                try
                {
                    foreach (var t in Americas(p))
                        if (!Known(found, t))
                            found.Add(t);
                }
                catch (Exception)
                {
                }
            };
            launcher(Path.Combine(local, "AmericasLauncher"));
            Action<string> add = p =>
            {
                if (String.IsNullOrWhiteSpace(p) || !seen.Add(p))
                    return;
                try
                {
                    var t = Identify(p);
                    if (t != null && !Known(found, t))
                        found.Add(t);
                }
                catch (Exception)
                { /* Unavailable locations can be retried manually. */
                }
            };
            foreach (string name in new[] { "VODKA", "vodka-rdna", "larp", "victory", "darner", "MiniXS",
                                         "larp-more-better", "gimzzylarp", "VIctoryBogdy",
                                         "vodka-continued", "tequila", "tequila-n", "cnf" })
                add(Path.Combine(local, name));
            try
            {
                add(DarnerHome());
            }
            catch (Exception)
            {
            }
            // On this PC once it has been started, wherever its program is.
            try
            {
                var t = Lucia(Path.Combine(local, "DarlingLucia"));
                if ((File.Exists(t.Switch) || File.Exists(t.Asi)) && !Known(found, t))
                    found.Add(t);
            }
            catch (Exception)
            {
            }
            Homely(t =>
            {
                if (!Known(found, t))
                    found.Add(t);
            });
            // GIMZZY's setup writes down where it put it. NEVAR is what that launcher was called before.
            foreach (string name in new[] { "Gimzzy", "NEVAR" })
            {
                try
                {
                    string at = Files.Text(Path.Combine(local, name + @"-Launcher\install.txt")).Trim();
                    if (at != "" && File.Exists(Path.Combine(at, @"bin\larp.exe")))
                        add(at);
                }
                catch (Exception)
                {
                }
            }
            var shared = Path.Combine(local, "Kerosene");
            foreach (var file in new[] { "installs.txt", "installer-larp-folder.txt",
                                         "installer-vodka-folder.txt", "installer-vodka-rdna-folder.txt",
                                         "installer-vodka-continued-folder.txt", "installer-tequila-folder.txt" })
            {
                try
                {
                    foreach (string l in Files.Text(Path.Combine(shared, file)).Split('\n').Take(128))
                    {
                        var parts = l.Trim().Split('|');
                        add(parts.Last().Trim('"'));
                        if (parts.Length != 4)
                            continue;
                        if (parts[2].Contains("\\"))
                            add(parts[2]);
                        // One Kerosene doesn't know by name, which the player installed it in before.
                        if (parts[1] == "larp" && File.Exists(Path.Combine(parts[3], "Kerosene.asi")) && !found.Any(o => Files.CI.Equals(o.Mods, parts[3])))
                        {
                            var t = Stranger(parts[2]);
                            if (t != null && !Known(found, t))
                                found.Add(t);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            foreach (string app in new[] { "app.skuza.vodka", "app.vglalala.vodka-rdna", "app.tequila.launcher" })
            {
                try
                {
                    string json = Files.Text(
                        Path.Combine(Roaming, app, "launcher-config.json"));
                    var config = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
                    add((string)((Dictionary<string, object>)config["paths"])["larpExe"]);
                }
                catch (Exception)
                {
                }
            }
            var roots = new List<string>(Places ?? new string[0]);
            // Two folders down in these: a ZIP often unpacks into a folder of its own.
            var deep = new HashSet<string>(roots, Files.CI);
            foreach (var d in Places != null ? new DriveInfo[0] : DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady)
                    continue;
                roots.Add(d.Name);
                foreach (var n in new[] { "Games", "ModTesting", "Emulators", "XboxGames", "LARP", "VODKA",
                                          "Nerr-Windows-x64", "SHADDER" })
                    roots.Add(Path.Combine(d.Name, n));
            }
            string cloud = Env("OneDrive");
            foreach (var up in Places != null ? new string[0]
                                              : new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), cloud })
                foreach (var n in new[] { "Desktop", "Downloads", "Games", "Documents" })
                    if (!String.IsNullOrWhiteSpace(up))
                    {
                        roots.Add(Path.Combine(up, n));
                        deep.Add(Path.Combine(up, n));
                    }
            foreach (var r in roots)
            {
                Marked(r, deep.Contains(r) ? 2 : 1, add);
                try
                {
                    if (!Directory.Exists(r))
                        continue;
                    Files.NoLinks(r);
                    add(r);
                    // A portable Americas Launcher keeps everything in its own folder.
                    foreach (var child in new[] { r }.Concat(
                                 Directory.EnumerateDirectories(r, "*americas*launcher*").Take(16)))
                        launcher(Path.Combine(child, @"LauncherData\AmericasLauncher"));
                    foreach (
                        var child in Directory.EnumerateDirectories(r)
                            .Where(
                                s => Regex.IsMatch(
                                    Path.GetFileName(s),
                                    "larp|vodka|nerr|shadder|bandaid|gimzzy|MiniXS|victory|darner|foxhound|ocean.?drive|tequila|coroq|suspect|leila|clancy|mandy|vcrr|kestrel|revive|enginehook|cnf",
                                    RegexOptions.IgnoreCase))
                            .Take(64))
                        add(child);
                }
                catch (Exception)
                {
                }
            }
            return found;
        }
    }
}
