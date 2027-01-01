using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KeroseneSetup
{
    // The launchers Kerosene 0.15.5 added, and the ones nobody has told it about. They follow install.bat of Kerosene 0.15.5,
    // which was tried with the launchers themselves.
    sealed partial class Discovery
    {
        // A launcher with one mods folder in the player's AppData, wherever its program is. It loads what's there itself, so
        // it needs no loader, and only Coroq has a setting for it. None of their updates touches that folder.
        sealed class Homed
        {
            public string Name, Word, Folder, Key, Family;  // Word: what Kerosene's own installer calls it
            public Regex Program;                           // its programs' names, as they're downloaded
            public string[] Runs;                           // and the ones that have to be closed
            public bool Beside;                             // it loads mods beside its program, and one folder up, before those
            public string Older;                            // what its folder was called before, which its older versions still use
        }

        static Homed One(string name, string word, string folder, string key, string family, string program, bool beside, params string[] runs)
        {
            return new Homed { Name = name, Word = word, Folder = folder, Key = key, Family = family, Beside = beside, Runs = runs,
                               Program = new Regex(program, RegexOptions.IgnoreCase) };
        }

        static readonly Homed[] Homes = {
            One("Coroq", "coroq", "Coroq", "F7", "victory-darner", @"^coroq(-desktop|-engine[\w-]*)?\.exe$", false,
                 "Coroq", "coroq-desktop", "coroq-cli", "coroq-engine", "coroq-engine-znver4", "coroq-engine-znver5", "coroq-watch", "coroq-nvprofile"),
            One("Suspect", "suspect", "Suspect", "F4", "victory-darner", @"suspect.*\.exe$", false,
                 "suspect-classic", "suspect-classic-znver5", "victory-suspect", "victory-suspect-znver5", "suspect-native", "victory-suspect-native"),
            One("Leila", "leila", "Leila", "F3", "larp", @"leila.*\.exe$", false, "leila"),
            One("clancy-larp", "clancy", "clancy", "F4", "larp", @"^clancy.*\.exe$", true, "clancy", "clancy-game", "clancy-native"),
            One("Mandy", "mandy", "leonida", "F2", "larp", @"^(mandy.*|leonida(?!_).*)\.exe$", true, "leonida", "leonida-native", "leonida-native-game"),
            One("vcrr", "vcrr", "vcrr", "F4", "larp", @"^vcrr.*\.exe$", true, "vcrr", "vcrr-game"),
            One("Kestrel Next", "kestrel", "kestrel-next", "F4", "larp", @"^(kestrel.*\.exe|start-kestrel-(next|classic)\.cmd)$", true, "kestrel-next", "Kestrel-Native"),
            Since31(One("ReVIve", "revive", "ReVIve", "F4", "larp", @"^revive(?!-launcher\.exe).*\.exe$", true, "revive-runtime"))
        };

        // ReVIve changed its folder on 2026-12-31.
        static Homed Since31(Homed h)
        {
            h.Older = "VictoryX";
            return h;
        }

        // Jrjy3's launcher is called ReVIve as well. Its zip has ReVIve-Launcher.exe, and victory.exe in target\release. It reads
        // other folders than VictoryX-dev's, so Kerosene would do nothing there.
        static bool OtherRevive(string root, string named)
        {
            bool built = IsRelease(root);
            string at = built ? Path.GetDirectoryName(Path.GetDirectoryName(root)) : root;
            if (at == null || !File.Exists(Path.Combine(at, "ReVIve-Launcher.exe")) || File.Exists(Path.Combine(at, "revive-runtime.exe")))
                return false;
            return named == null ? built || !OtherIn(at) : named.StartsWith("revive", StringComparison.OrdinalIgnoreCase) || built && Files.CI.Equals(named, "victory.exe");
        }

        // Another emulator's program in this folder as well: that one is meant (a folder full of downloads, say).
        static bool OtherIn(string folder, string but = null)
        {
            return Others.Concat(new[] { "victory.exe", "victory-amd.exe", LuciaProgram, @"bin\larp.exe", @"bin\cnf.exe" })
                .Any(n => !Files.CI.Equals(Path.GetFileName(n), but) && File.Exists(Path.Combine(folder, n)));
        }

        static readonly Regex AnyHome = new Regex("coroq|suspect|leila|clancy|mandy|leonida|vcrr|kestrel|revive", RegexOptions.IgnoreCase);

        // The files that can be one's program. A folder is read once for all of them: Downloads can have thousands of files.
        static string[] Likely(string folder)
        {
            return Directory.Exists(folder) ? Directory.EnumerateFiles(folder).Select(Path.GetFileName).Where(n => AnyHome.IsMatch(n)).ToArray() : new string[0];
        }

        // Where Suspect keeps everything, as its launcher finds it: a folder named in Windows or in home.txt, else its own. That
        // was VIctorySuspect before 3.0.0, and still is while the engines and saves are only there.
        string SuspectHome()
        {
            string named = new[] { "SUSPECT_HOME", "VICTORY_SUSPECT_HOME" }.Select(n => (Env(n) ?? "").Trim().Trim('"')).FirstOrDefault(v => v != "");
            if (named != null)
                return Files.Full(named);
            string now = Path.Combine(local, "Suspect"), before = Path.Combine(local, "VIctorySuspect"), note = Path.Combine(now, "home.txt");
            if (File.Exists(note))
            {
                string to = Files.Text(note).Trim();
                Files.Require(Regex.IsMatch(to, @"^([A-Za-z]:[\\/]|\\\\)") && Directory.Exists(to),
                              "Suspect keeps its files in a folder that isn't there now:\n" + to + "\n\nConnect its drive, or choose the folder in Suspect again.");
                return Files.Full(to);
            }
            Func<string, bool> used = d => new[] { "versions", "data", "native" }.Any(n => Directory.Exists(Path.Combine(d, n)));
            if (!Directory.Exists(before) || Directory.Exists(now) && (used(now) && File.Exists(Path.Combine(now, @"launcher\home.lock")) || !used(before)))
                return now;
            return before;
        }

        // Coroq with a folder "portable" beside Coroq.exe keeps everything in there, from 1.6.0 on. Not in Program Files, and not
        // when Windows says so. at is the folder with its programs, or native in that.
        string Portable(string at)
        {
            if (at != null && Files.CI.Equals(Path.GetFileName(at), "native"))
                at = Path.GetDirectoryName(at);
            string inside = at == null ? null : Path.Combine(at, "portable");
            if (at == null || at.Length <= 3 || Setting("COROQ_PORTABLE") == "0" || !File.Exists(Path.Combine(at, "Coroq.exe")) || !Directory.Exists(inside) ||
                Regex.IsMatch(at, @"^[A-Za-z]:\\Program Files", RegexOptions.IgnoreCase))
                return null;
            return Directory.EnumerateFileSystemEntries(inside).Any() && !new[] { "Roaming", "Local" }.Any(n => Directory.Exists(Path.Combine(inside, n))) ? null : at;
        }

        // The settings of the Coroq in this folder.
        internal string CoroqSettings(string at)
        {
            string own = Portable(at);
            return Path.Combine(own == null ? Coroq(true) : Path.Combine(own, @"portable\Roaming\Coroq"), "settings");
        }

        // Coroq's two folders, which a setting of Windows can move.
        string Coroq(bool settings)
        {
            string moved = (Env("COROQ_PROFILE_DIR") ?? "").Trim().Trim('"');
            return moved == "" ? Path.Combine(settings ? Roaming : local, "Coroq") : Files.Full(Path.Combine(moved, settings ? @"Roaming\Coroq" : @"Local\Coroq"));
        }

        string LeilaPlace()
        {
            string at = Builds.Text(Builds.Json(Path.Combine(Roaming, @"Leila\config.json")), "installDir");
            return String.IsNullOrWhiteSpace(at) || !Directory.Exists(at) ? Path.Combine(local, "Leila") : Files.Full(at);
        }

        // Where one of them keeps its versions and saves. Null while that can't be told.
        internal string PlaceOf(string word)
        {
            return word == "leila" ? LeilaPlace() : PlaceOf(Homes.First(h => h.Word == word));
        }

        string PlaceOf(Homed h)
        {
            try
            {
                return HomeOf(h);
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

        string HomeOf(Homed h)
        {
            return h.Word == "coroq" ? Coroq(false) : h.Word == "suspect" ? SuspectHome() : Path.Combine(local, h.Folder);
        }

        // Two of them run the game in one of two engines, and Kerosene has Darner's keys in the native one.
        static string KeyOf(Homed h, string home, IEnumerable<string> programs)
        {
            if (h.Word == "suspect")
            {
                string engine = Builds.Text(Builds.Json(Path.Combine(home, @"launcher\config.json")), "engine");
                return engine == "native" || String.IsNullOrEmpty(engine) && Directory.Exists(Path.Combine(home, "native")) ? "F6" : h.Key;
            }
            if (h.Word == "clancy")
                foreach (string at in programs)
                    if (Directory.Exists(Path.Combine(at, @"bin\native")))
                    {
                        var set = Regex.Match(Files.Text(Path.Combine(at, "launcher.ini")), @"(?im)^[ \t]*engine[ \t]*=[ \t]*(\S+)");
                        return !set.Success || Files.CI.Equals(set.Groups[1].Value, "native") ? "F6" : h.Key;
                    }
            return h.Key;
        }

        // at is the folder of a program of its, or null. A Kerosene in a mods folder it loads before its own one is the one that
        // runs, so that's the one to look after. Any others there are updated along with it.
        Target Homely(Homed h, string at)
        {
            string home = HomeOf(h), word = h.Word, from = null, portable = h.Word == "coroq" ? Portable(at) : null;
            if (portable != null)
            {
                home = Path.Combine(portable, @"portable\Local\Coroq");
                word = portable;
            }
            string own = Path.Combine(home, h.Word == "coroq" ? "kerosene" : "mods"), mods = own;
            var programs = new List<string>();
            var before = new List<string>();
            if (at != null && h.Beside)
            {
                // The folder with the launcher, then where its engine is.
                programs.Add(Files.CI.Equals(Path.GetFileName(at), "bin") ? Path.GetDirectoryName(at) : at);
                foreach (string d in new[] { Path.Combine(at, "bin"), at })
                    if (h.Runs.Any(n => File.Exists(Path.Combine(d, n + ".exe"))))
                        before.AddRange(new[] { Path.GetDirectoryName(d), d }.Where(p => p != null && p.Length > 3).Select(p => Path.Combine(p, "mods")));
            }
            if (h.Word == "leila")
            {
                string engines = Path.Combine(LeilaPlace(), "engines");
                before.Add(Path.Combine(engines, "mods"));
                if (Directory.Exists(engines))
                    before.AddRange(Directory.EnumerateDirectories(engines).Where(d => !Files.CI.Equals(Path.GetFileName(d), "mods")).Take(64)
                                        .OrderByDescending(Directory.GetLastWriteTimeUtc).Select(d => Path.Combine(d, "mods")));
            }
            before = before.Distinct(Files.CI).Where(m => !Files.CI.Equals(m, own) && File.Exists(Path.Combine(m, "Kerosene.asi"))).ToList();
            string settings = h.Word == "coroq" ? CoroqSettings(at) : null;
            if (h.Word == "coroq")
            {
                // A ViceHook of the player's own that Coroq starts already: Kerosene goes beside that one.
                var hooks = Launchers.CoroqHooks(settings);
                string theirs = hooks.FirstOrDefault(p => Regex.IsMatch(p, @"[\\/]ViceHook\.dll$", RegexOptions.IgnoreCase) && File.Exists(p));
                mods = theirs == null ? own : Path.GetDirectoryName(Files.Full(theirs));
                // And the place of an older try, whose settings come along.
                from = hooks.Where(p => Regex.IsMatch(p, @"[\\/]ViceHookCoroq\.dll$", RegexOptions.IgnoreCase) && Path.IsPathRooted(p))
                           .Select(p => Path.GetDirectoryName(Files.Full(p))).FirstOrDefault(d => !Files.CI.Equals(d, mods) && Directory.Exists(Path.Combine(d, "Kerosene")));
            }
            // vcrr's native version, from 0.7 on, only reads mods in vcrr's own folder. The other one reads that too.
            else if (h.Word == "vcrr" && programs.Count > 0 && (File.Exists(Path.Combine(programs[0], "vcrr-launcher.exe")) || File.Exists(Path.Combine(programs[0], @"bin\vcrr.exe"))) &&
                     !OtherIn(programs[0]))
            {
                word = programs[0];
                mods = Path.Combine(word, "mods");
                from = own;
                before.RemoveAll(m => Files.CI.Equals(m, mods));
                before.Add(own);
            }
            // The one Leila's running engine has of its own goes with that engine, so it's never the place for it.
            else if (before.Count > 0 && (h.Beside || Files.CI.Equals(Path.GetFileName(Path.GetDirectoryName(before[0])), "engines")))
            {
                mods = before[0];
                word = h.Beside ? at : mods;
                before.RemoveAt(0);
                before.Add(own);
            }
            var t = new Target(h.Name, home, null, null, KeyOf(h, home, programs), h.Family, mods) {
                Since = Release.MoreLaunchers, Programs = h.Runs, Arg = word, From = from, Switch = h.Word == "coroq" ? settings : null
            };
            foreach (string more in before)
                t.Also[more] = Files.CI.Equals(more, own) ? h.Word : h.Beside ? "" : more;
            if (h.Older != null)
            {
                string old = Path.Combine(local, h.Older), was = Path.Combine(old, "mods");
                t.Also[was] = "";
                t.From = Files.CI.Equals(mods, own) ? was : null;
                // No sign of a newer version: this one may still be from before.
                t.Twin = Directory.Exists(old) && !new[] { "launcher.toml", "state.json" }.Any(n => File.Exists(Path.Combine(home, n))) ? was : null;
            }
            t.Refresh();
            return t;
        }

        // The one a folder or program belongs to: its own place in AppData, its launcher's or its engine's folder, or its mods.
        Target Homely(string root, string named)
        {
            if (named != null)
                foreach (var h in Homes)
                    if (h.Program.IsMatch(named))
                        return Homely(h, h.Beside || h.Word == "coroq" ? root : null);
            foreach (var h in Homes)
            {
                // Its folder may be on a drive that isn't there. That's said when it's this one that's meant.
                string moved = PlaceOf(h);
                if (new[] { Path.Combine(local, h.Folder), moved, h.Older == null ? null : Path.Combine(local, h.Older) }.Any(d => d != null && root.StartsWith(d, StringComparison.OrdinalIgnoreCase) &&
                        new[] { "", @"\mods", h.Word == "coroq" ? @"\kerosene" : "" }.Contains(root.Substring(d.Length), Files.CI)))
                    return Homely(h, null);
            }
            if (named != null && Others.Contains(named, Files.CI))
                return null;
            string up = Path.GetDirectoryName(root);
            foreach (string at in new[] { root, Files.CI.Equals(Path.GetFileName(root), "mods") ? up : null }.Where(d => d != null && d.Length > 3))
            {
                string[] here = Likely(at), bin = Likely(Path.Combine(at, "bin")), native = Likely(Path.Combine(at, "native"));
                if (here.Length + bin.Length + native.Length == 0 || OtherIn(at))
                    continue;
                foreach (var h in Homes)
                    if (here.Concat(h.Beside ? bin : h.Word == "coroq" ? native : new string[0]).Any(n => h.Program.IsMatch(n)))
                        return Homely(h, h.Beside || h.Word == "coroq" ? at : null);
            }
            return null;
        }

        // Those used on this PC, wherever their programs are.
        void Homely(Action<Target> add)
        {
            foreach (var h in Homes)
            {
                try
                {
                    string home = HomeOf(h);
                    Func<string, bool> has = n => Directory.Exists(Path.Combine(home, n));
                    var t = Homely(h, null);
                    if (t.Installed || (h.Word == "coroq"   ? File.Exists(t.Switch)
                                        : h.Word == "suspect" ? has("launcher") || has("versions") || has("data") || has("native")
                                        : h.Word == "leila"   ? has("engines") || File.Exists(Path.Combine(Roaming, @"Leila\config.json"))
                                        // Jrjy3's ReVIve has a folder of that name too, without these.
                                        : h.Older != null     ? new[] { "launcher.toml", "state.json" }.Any(n => File.Exists(Path.Combine(home, n))) || has("mods") || Directory.Exists(Path.Combine(local, h.Older))
                                                              : Directory.Exists(home)))
                        add(t);
                }
                catch (Exception)
                { /* Behind a link, or its folder isn't there now: its launcher says so when it's found. */
                }
            }
        }

        // ---- Any other launcher ---------------------------------------------------------------------------------------
        // There are dozens of small forks. The game's program of each names both the Xbox runtime it stands in for and
        // xinput1_4.dll, which is the file ViceHook's loader starts as. A launcher's window names at most one of them.
        // That told all 22 programs Kerosene's makers looked at apart. It's only used for a build the player can see here, or
        // a folder they picked: the search itself never guesses.
        internal Target Stranger(string input)
        {
            string root = Files.Full(input), named = null;
            if (File.Exists(root))
            {
                named = root;
                root = Path.GetDirectoryName(root);
            }
            if (!Directory.Exists(root) || root.Length <= 3)
                return null;
            Files.NoLinks(root);
            if (named == null && Files.CI.Equals(Path.GetFileName(root), "mods"))
                root = Path.GetDirectoryName(root);
            string exe = named != null && Engine(named) ? named : null;
            foreach (string at in new[] { root, Path.Combine(root, "bin"), Path.Combine(root, "engine") }.Where(d => exe == null && d.Length > 3 && Directory.Exists(d)))
                exe = exe ?? Directory.EnumerateFiles(at, "*.exe").OrderBy(f => f, Files.CI).Take(64).FirstOrDefault(Engine);
            if (exe == null)
                return null;
            string folder = Path.GetDirectoryName(exe), up = Path.GetDirectoryName(folder), name = Path.GetFileNameWithoutExtension(exe);
            // The loader looks in the mods folder above the program's first, then beside it.
            bool above = up != null && up.Length > 3 && (Files.CI.Equals(Path.GetFileName(folder), "bin") || File.Exists(Path.Combine(up, @"mods\ViceHook.dll")));
            return new Target(name, folder, exe, "xinput1_4.dll", Regex.IsMatch(name, "^(larp|vodka|tequila|minixs|bandaid)", RegexOptions.IgnoreCase) ? "F4" : "F7", "larp",
                              Path.Combine(above ? up : folder, "mods")) { Strange = true };
        }

        static readonly Dictionary<string, bool> engines = new Dictionary<string, bool>();

        // Read once for as long as the file is the same: some are over 100 MB.
        static bool Engine(string exe)
        {
            var f = new FileInfo(exe);
            if (!f.Exists || !Files.CI.Equals(f.Extension, ".exe") || f.Length < 32)
                return false;
            string key = exe.ToUpperInvariant() + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks;
            bool is_;
            lock (engines)
                if (engines.TryGetValue(key, out is_))
                    return is_;
            try
            {
                is_ = Files.HasBoth(exe, "xinput1_4.dll", "xgameruntime");
            }
            catch (Exception)
            {
                return false;  // in use, or not readable now
            }
            lock (engines) engines[key] = is_;
            return is_;
        }
    }
}
