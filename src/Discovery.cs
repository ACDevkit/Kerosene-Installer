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
        public string Name, Root, Mods, Loader, Exe, Key, Version, Family;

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
        public bool Installed
        {
            get {
                return Version != null;
            }
        }

        public Target(string name, string root, string exe, string loader, string key, string family = null)
        {
            Name = name;
            Root = Files.Full(root);
            Mods = Files.Under(Root, "mods");
            Files.NoLinks(Mods);
            Exe = exe;
            Loader = loader == null ? null : Files.Under(Root, loader);
            Key = key;
            Family = family ?? (key == "F6" || key == "F7" ? "victory-darner" : "larp");
            Refresh();
        }

        public void Refresh()
        {
            Version = null;
            if (!File.Exists(Asi))
                return;
            var bytes = Files.Read(Asi, 64 * 1024 * 1024);
            var tag = Regex.Match(Encoding.ASCII.GetString(bytes), @"KEROSENE-VERSION:([0-9A-Za-z.+-]+):");
            string value = tag.Success ? tag.Groups[1].Value
                                       : Files.Text(Path.Combine(Mods, @"Kerosene\version.txt")).Trim();
            Version = Release.Valid(value) ? value : "unknown";
        }

        public void CheckClosed()
        {
            if (Exe != null)
                Files.Require(File.Exists(Exe), "Emulator moved. Scan again: " + Name);
            string[] processes = Exe == null
                                     ? (Name == "Darner"   ? new[] { "darner" }
                                        : Name == "MiniXS" ? new[] { "MiniXS" }
                                                           : new[] { "victory", "foxhound", "oceandrive" })
                                     : new[] { Path.GetFileNameWithoutExtension(Exe) };
            foreach (string name in processes)
                foreach (var p in Process.GetProcessesByName(name))
                    using (p)
                    {
                        throw new IOException("Close " + name + " and try again. The installer won't stop it for you.");
                    }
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

    sealed class Discovery
    {
        // What VIctory - Bogdy is called here. Unlike the other VIctory builds it loads the mods beside its program.
        public const string Bogdy = "VIctory - Bogdy";
        readonly string local;
        internal string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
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

        string Darner()
        {
            var env = Environment.GetEnvironmentVariable("DARNER_HOME");
            if (!String.IsNullOrWhiteSpace(env))
                return Files.Full(env.Trim('"'));
            string root = Path.Combine(local, "darner");
            foreach (var l in Files.Text(Path.Combine(root, "folders.txt")).Split('\n'))
                if (l.StartsWith("DARNER_HOME=", StringComparison.OrdinalIgnoreCase))
                    return Files.Full(l.Substring(12).Trim().Trim('"'));
            return root;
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
            return new[] { "vodka.exe", "victory*.exe", "foxhound*.exe", "oceandrive*.exe", "darner*.exe",
                           "MiniXS.exe" }.Any(n => MatchExe(root, n) != null);
        }

        // Built from source, the program that starts is in target\release. The copy in its deps folder is only the
        // compiler's: nothing starts it, so Kerosene there never loads (ACDevkit/Kerosene#359).
        static string Built(string root)
        {
            string up = Path.GetDirectoryName(root);
            if (Files.CI.Equals(Path.GetFileName(root), "deps") && IsRelease(up))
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

        public Target Identify(string input)
        {
            var root = Files.Full(input);
            if (File.Exists(root))
                root = Path.GetDirectoryName(root);
            if (!Directory.Exists(root) || root.Length <= 3)
                return null;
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
            if (exe != null)
                return new Target(Bogdy, root, exe, null, "F2", "victory-darner");
            if (Files.CI.Equals(root, Path.Combine(local, "victory")) ||
                MatchExe(root, "victory*.exe") != null || MatchExe(root, "foxhound*.exe") != null ||
                MatchExe(root, "oceandrive*.exe") != null)
                return new Target("VIctory / foxhound / Ocean Drive", Path.Combine(local, "victory"), null,
                                  null, "F7");
            if (Files.CI.Equals(root, Path.Combine(local, "darner")) || MatchExe(root, "darner*.exe") != null ||
                File.Exists(Path.Combine(root, "darner-settings.txt")))
                return new Target("Darner", Darner(), null, null, "F6");
            if (File.Exists(Path.Combine(root, "MiniXS.exe")) ||
                (Files.CI.Equals(root, Path.Combine(local, "larp")) &&
                 Directory.Exists(Path.Combine(root, "mods"))))
                return new Target("MiniXS", Path.Combine(local, "larp"), null, null, "F4");
            if (MatchExe(Path.Combine(root, "runtime", "bin"), "larp*.exe") != null)
                root = Path.Combine(root, "runtime");
            exe = MatchExe(Path.Combine(root, "bin"), "larp*.exe");
            if (exe != null)
            {
                bool nerr = File.Exists(Path.Combine(Path.GetDirectoryName(root), "Nerr Launcher.exe")) ||
                            Files.CI.Equals(Path.GetFileName(root), "runtime");
                bool native = StartsWith(root, "BUILD.txt", "larp-more-better") ||
                              StartsWith(root, "README.md", "# larp-more-better");
                return new Target(nerr     ? "Nerr"
                                  : native ? "LARP-More-Better"
                                           : Larp(root),
                                  root, exe, native ? null : @"bin\xinput1_4.dll", nerr ? "F5" : "F4");
            }
            if (File.Exists(Path.Combine(root, @"bin\vodka.exe")))
                root = Path.Combine(root, "bin");
            exe = MatchExe(root, "vodka.exe") ??
                  (File.Exists(Path.Combine(root, "vodka-launcher.exe")) ? MatchExe(root, "larp.exe") : null);
            if (exe != null)
                return new Target(StartsWith(source, "README.md", "# vodka-rdna") ? "VODKA-RDNA" : "VODKA", root,
                                  exe, "xinput1_4.dll", "F4");
            if (Directory.Exists(Path.Combine(root, "engine")))
                exe = MatchExe(Path.Combine(root, "engine"), "shadder*-engine.exe");
            if (exe == null)
                exe = MatchExe(root, "shadder*-engine.exe");
            if (exe != null)
                return new Target("SHADDER", Path.GetDirectoryName(exe), exe, null, "F4");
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
                       : new List<Target>();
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
                    if (t == null || found.Any(o => Files.CI.Equals(o.Mods, t.Mods)))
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
                     })
                add(folder, null, false);
            object more;
            if (config.TryGetValue("PlayerRunnerFolders", out more) && more is object[])
                foreach (var folder in ((object[])more).OfType<string>().Take(64))
                    add(folder, null, false);
            return found;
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
                        if (!found.Any(o => Files.CI.Equals(o.Mods, t.Mods)))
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
                    if (t != null && !found.Any(o => Files.CI.Equals(o.Mods, t.Mods)))
                        found.Add(t);
                }
                catch (Exception)
                { /* Unavailable locations can be retried manually. */
                }
            };
            foreach (string name in new[] { "VODKA", "vodka-rdna", "larp", "victory", "darner", "MiniXS",
                                         "larp-more-better", "gimzzylarp", "VIctoryBogdy" })
                add(Path.Combine(local, name));
            try
            {
                add(Darner());
            }
            catch (Exception)
            {
            }
            var shared = Path.Combine(local, "Kerosene");
            foreach (var file in new[] { "installs.txt", "installer-larp-folder.txt",
                                         "installer-vodka-folder.txt", "installer-vodka-rdna-folder.txt" })
            {
                try
                {
                    foreach (string l in Files.Text(Path.Combine(shared, file)).Split('\n').Take(128))
                    {
                        var parts = l.Trim().Split('|');
                        add(parts.Last().Trim('"'));
                        if (parts.Length == 4)
                            add(parts[2]);
                    }
                }
                catch (Exception)
                {
                }
            }
            foreach (string app in new[] { "app.skuza.vodka", "app.vglalala.vodka-rdna" })
            {
                try
                {
                    string json = Files.Text(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), app,
                                     "launcher-config.json"));
                    var config = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
                    add((string)((Dictionary<string, object>)config["paths"])["larpExe"]);
                }
                catch (Exception)
                {
                }
            }
            var roots = new List<string>();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady)
                    continue;
                roots.Add(d.Name);
                foreach (var n in new[] { "Games", "ModTesting", "Emulators", "XboxGames", "LARP", "VODKA",
                                          "Nerr-Windows-x64", "SHADDER" })
                    roots.Add(Path.Combine(d.Name, n));
            }
            foreach (var n in new[] { "Desktop", "Downloads", "Games", "Documents" })
                roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), n));
            foreach (var r in roots)
            {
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
                                    "larp|vodka|nerr|shadder|bandaid|gimzzy|MiniXS|victory|darner|foxhound|ocean.?drive",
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
