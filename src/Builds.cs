using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // What to run so the game starts with the settings the player made in the build itself.
    sealed class Run
    {
        public string File, Args = "", Folder;
        public bool Script;   // a start file that shows nothing: it runs hidden, and what it says is kept for when it fails
        public bool Asks;     // it has a window of its own for questions, and is done when that closes
        public string Log;    // where it says why it failed, when it shows nothing itself
        public string Logs;   // or the folder with a log of each start
        public Dictionary<string, string> Env = new Dictionary<string, string>();
    }

    // One build on this PC: the program a player opens, how it starts the game, and where Kerosene goes in it.
    sealed class Build
    {
        public string Name;
        public string Key;          // the file it was recognised by. Tells it from every other one, also with a shared mods folder
        public string Root;         // the folder a player would call the build's
        public string Program;      // its own launcher. Null when it has none, or it isn't known
        public string Setup;        // what sets it up when it has no launcher for that
        public Target On;           // where Kerosene goes. Null when Kerosene doesn't support the build
        public string Why;          // or when it does, but its mods folder can't be used
        public bool Series;         // Series X or S is chosen when it's started
        public string Saves;        // the folder with its progress, when it has a place of its own for that
        public bool Weak;           // only a part of a build, which counts when nothing better of the same name is found
        public Func<bool, Run> Play;                            // null: only its own launcher can start the game
        public Func<IEnumerable<string>> Games = () => new string[0];  // the programs that are the game itself
        public Func<string> Title = () => null;                 // the folder of the player's game, as the build has it

        // Its launcher and the game can be one program. Then the program running doesn't mean the game is.
        public bool Tells
        {
            get { return Program == null || Commands.Both(Program) || !Games().Contains(Program, Files.CI); }
        }

        public string How
        {
            get { return Play != null ? "play" : Program != null ? "launcher" : ""; }
        }
    }

    // Tells the builds apart by their own files, never by the name or place of a folder: players unpack, install, rename
    // and move them however they like. Where every start here comes from is in docs\BUILDS.md. The rule for all of them: what
    // the build's own shortcut, launcher or start file does. The game's program is never started directly, because it would
    // miss the player's settings, and in some builds the saves too.
    sealed class Builds
    {
        readonly Discovery on;
        readonly string local, roaming;
        public string Hub;                       // XSEmu's launcher, which starts the builds it keeps itself
        public Func<string> Title = () => null;  // a folder with the player's game, from any build that knows it

        const string Game = "game_scarlett_master.exe";

        public Builds(Discovery discovery)
        {
            on = discovery;
            local = discovery.Local;
            roaming = discovery.Roaming;
        }

        // Every file name that can be a build's. Launchers come first: one beside the game's program says more than that program.
        static readonly string[] Launchers = {
            "vodka-continued-launcher.exe", "vodka-launcher.exe", "tequila-launcher.exe", "kovak-launcher.exe", "larp-launcher.exe", "funk-launcher.exe",
            "larp-rtx-launcher.exe", "vcrr-launcher.exe", "COPYRIGHT-GIMZZY.txt", "Nerr.exe", "Nerr Launcher.exe", "Bandaid.exe", "Clancy Launcher.exe",
            "Shadder.exe", "minivi-launcher.exe", "MiniXS Launcher.exe", "Suspect-Launcher.exe", "VIctory-Suspect-Launcher.exe", "jaxe.ps1",
            "coroq-desktop.exe", "kelvaroq-desktop.exe", "launcher-edition.txt", "VIvidia-Launcher.exe", "Foxhound.exe", "OceanDrive.exe", "OceanDrive-AMD.exe",
            "VIctory-Bogdy-Launcher.exe", "revive.exe", "start-kestrel-next.cmd", "Play-VIctory.cmd", "JustCity.exe", "DarlingLucia Launcher.exe",
            "mandy-launcher.exe", "VesperLauncher.exe", "OldWolf.exe", "ReVictory-RDNA3.exe", "Thanos Larp.cmd", "GameSetup.exe",
            "LarpSandwich.exe", "beer-launcher.exe", "Anachronic.exe", "LimberDev-launcher.exe", "HyperportLauncher.exe", "RAZDA4A XEN.bat", "Warm-Shaders.cmd",
            "Play-V7.cmd", "Play-Longroad.cmd", "Play-4GB-VRAM.cmd", "whiplash.ini", "Whiplash-Launcher.exe", "enginehook.exe"
        };
        static readonly HashSet<string> Known = new HashSet<string>(Launchers.Concat(new[] {
            "larp.exe", "larp-znver5.exe", "Yotikz.exe", "MiniXS.exe", "victory.exe", "victory-amd.exe", "Mandy.exe", "XSEmuLauncher.exe",
            "vodka.exe", "vodka-continued.exe", "tequila.exe", "cnf.exe",
            "sixmoon.exe", "shadermaker.exe", "leonida_launcher.py" }), Files.CI);

        public static bool Marks(string file)
        {
            return Known.Contains(file) || file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                       (file.StartsWith("darner", StringComparison.OrdinalIgnoreCase) || file.StartsWith("leila", StringComparison.OrdinalIgnoreCase) || Single(file) != null);
        }

        // Launchers that are one file, which a browser names "Suspect-Launcher (1).exe" the second time.
        static string Single(string file)
        {
            return new[] { "minivi-launcher", "suspect-launcher", "victory-suspect-launcher", "mandy-launcher" }.Where(n => file.StartsWith(n, StringComparison.OrdinalIgnoreCase)).Select(n => n + ".exe").FirstOrDefault();
        }

        // Whether it's a program at all. Only its first two letters are read.
        public static bool Real(string file)
        {
            if (!file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return true;
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return f.ReadByte() == 'M' && f.ReadByte() == 'Z';
            }
            catch (Exception)
            {
                return false;
            }
        }

        // The build this file belongs to, or null. A file that can't be read, or was removed just now, is no build.
        public Build At(string file)
        {
            try
            {
                if (!File.Exists(file))
                    return null;
                refused = null;
                var b = Recognise(Path.GetFullPath(file));
                if (b != null && b.On == null)
                    b.Why = refused;
                // One Kerosene doesn't know by name. JAXE takes other mods out, and Kelvaroq starts none beside its program.
                if (b != null && b.On == null && b.Why == null && b.Name != "JAXE" && b.Name != "Kelvaroq")
                {
                    string game = b.Games().FirstOrDefault(File.Exists);
                    b.On = game == null ? null : Safe(() => on.Stranger(game));
                    if (b.On != null)
                        b.On.Name = b.Name;
                }
                // XSEmu gives the builds it keeps their settings, so only it can start them.
                if (b != null && b.Root.IndexOf(@"\XSEmu\runners\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    b.Play = null;
                    b.Series = false;
                    b.Program = File.Exists(Hub ?? "") ? Hub : b.Program;
                }
                return b;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // The builds in one folder: a search that goes a little way in.
        public IEnumerable<Build> Near(string folder)
        {
            var files = new List<string>();
            foreach (string at in new[] { folder, Path.Combine(folder, "bin"), Path.Combine(folder, @"runtime\bin") })
                if (Directory.Exists(at))
                    files.AddRange(Directory.EnumerateFiles(at).Where(f => Marks(Path.GetFileName(f))));
            return files.Select(At).Where(b => b != null);
        }

        Build Recognise(string file)
        {
            string name = Path.GetFileName(file).ToLowerInvariant(), root = Path.GetDirectoryName(file), up = Path.GetDirectoryName(root) ?? root;
            Func<string, string> here = n => Path.Combine(root, n);
            Func<string, bool> has = n => File.Exists(here(n));
            var b = new Build { Key = file, Root = root, Program = file };
            // Its own argument for starting the game at once, as its own shortcut has it.
            Func<string, Func<bool, Run>> with = args => small => new Run { File = file, Args = args, Folder = root };
            Action<string, string[]> named = (n, games) =>
            {
                b.Name = n;
                b.Games = () => games.Select(here);
            };
            Action kerosene = () => b.On = Safe(file) ?? Safe(root);

            if (name.StartsWith("darner", StringComparison.Ordinal))
                return Darner(b, file, root, up);
            if (name.StartsWith("leila", StringComparison.Ordinal))
                return Leila(b, file, root);
            name = Single(name) ?? name;
            switch (name)
            {
            // ---- VODKA and its forks: "--play" is what their own desktop shortcut runs, since the launcher can make one ----
            case "vodka-continued-launcher.exe":
                named("Vodka Continued", new[] { "vodka-continued.exe" });
                // Its native version, the default since 1.1.4, runs the game from a folder it makes in its cache.
                b.Games = () => new[] { here("vodka-continued.exe"), here(@"native\vodka-native.exe") }.Concat(
                    new[] { Vodka(root, "app.skuza.vodka", "cacheDir"), Path.Combine(roaming, @"app.skuza.vodka\cache"), here("cache") }.Where(d => !String.IsNullOrWhiteSpace(d)).Distinct(Files.CI)
                        .SelectMany(d => Folders(Path.Combine(d, "native"))).Select(d => Path.Combine(d, "larp.exe")));
                b.On = Safe(here("vodka-continued.exe"));
                b.Play = small => Vodka(b, "app.skuza.vodka", here("vodka-continued.exe"), with("--play")(small));
                return b;
            case "vodka-launcher.exe":
                bool legacy = Has(file, "app.cgz12345.vodka-nomesh"), old = !has("vodka.exe") && has("larp.exe");
                named("VODKA", new[] { old ? "larp.exe" : "vodka.exe" });
                b.On = Safe(here(old ? "larp.exe" : "vodka.exe")) ?? Safe(root);
                string readme = First(here("README.md"));
                if (b.On == null && !has("vodka.exe"))
                    return null;
                bool rdna = b.On != null && b.On.Name == "VODKA-RDNA";
                b.Name = legacy ? "VODKA Legacy" : readme.StartsWith("# vodka-biscuit", StringComparison.OrdinalIgnoreCase) ? "Vodka Biscuit" : rdna ? "VODKA-RDNA" : "VODKA";
                if (Has(file, "create_desktop_shortcut"))
                    b.Play = small => Vodka(b, legacy ? "app.cgz12345.vodka-nomesh" : rdna ? "app.vglalala.vodka-rdna" : "app.skuza.vodka", here(old ? "larp.exe" : "vodka.exe"), with("--play")(small));
                b.Title = () => Vodka(root, "app.skuza.vodka", "gameDir");
                return b;
            case "tequila-launcher.exe":
                named("Tequila", new[] { "tequila.exe", @"native\tequila.exe" });
                b.On = Safe(here("tequila.exe"));
                if (Has(file, "--play"))
                    b.Play = small => Vodka(b, "app.tequila.launcher", here("tequila.exe"), with("--play")(small));
                return b;
            case "kovak-launcher.exe":
                named("Project Kovak", new[] { "kovak.exe" });
                return has("kovak.exe") ? b : null;

            // ---- LARP and its forks -----------------------------------------------------------------------------------
            case "larp-launcher.exe":
                // The same names as LARP-More-Better, but its launcher takes no arguments.
                if (Has(file, "org.battlemage.unified"))
                {
                    named("Battlemage Unified", new[] { @"bin\larp.exe" });
                    return b;
                }
                if (has("COPYRIGHT-GIMZZY.txt") || File.Exists(Path.Combine(up, "COPYRIGHT-GIMZZY.txt")) || !Has(file, "--play"))
                    return null;
                named("LARP-More-Better", new[] { "larp.exe", @"bin\larp.exe", @"bin\larp-znver5.exe" });
                kerosene();
                b.Play = with("--play");
                b.Title = () => Value(here("lmb.toml"), "game_dir");
                return b;
            case "funk-launcher.exe":
                named("FUNK", new[] { @"bin\larp.exe" });
                kerosene();
                b.Play = with("--play");
                return b;
            case "larp-rtx-launcher.exe":
                named("LarpRTX", new[] { "larp-rtx.exe" });
                b.Play = with("--play");
                return b;
            case "vcrr-launcher.exe":
                named("VCRR", new[] { @"bin\vcrr.exe", @"bin\vcrr-game.exe" });
                kerosene();
                b.Title = () => Value(here("options.ini"), "game_dir");
                if (Has(here(@"bin\launch.ps1"), "[switch]$SeriesS"))
                {
                    b.Series = true;
                    b.Play = small => Shell(here(@"bin\launch.ps1"), root, small ? " -SeriesS" : "", true);
                }
                return b;
            case "copyright-gimzzy.txt":
                if (!has(@"bin\larp.exe"))
                    return null;
                named("GIMZZY", new[] { @"bin\larp.exe" });
                b.Program = new[] { "GimzzyLarp.exe", "Gimzzy Launcher.exe", "play.cmd" }.Select(here).FirstOrDefault(File.Exists);
                b.Setup = There(here("configure.cmd"));
                b.On = Safe(root);
                b.Title = () => First(here("game-dir.txt"));
                // Its menu, with the choices made last time. GimzzyLarp.exe --play would write over those.
                if (Has(here(@"bin\menu.ps1"), "[switch]$Quick"))
                    b.Play = small => Ready(b, Shell(here(@"bin\menu.ps1"), root, " -Quick", true));
                // Version 6 has no menu there. Its launcher starts the game with the choices made last time, or opens when it can't.
                else if (has("Gimzzy Launcher.exe"))
                    b.Play = small => new Run { File = here("Gimzzy Launcher.exe"), Args = "--quick", Folder = root };
                return b;
            case "nerr.exe":
            case "nerr launcher.exe":
                if (!Directory.Exists(here(@"runtime\bin")) || name == "nerr launcher.exe" && has("Nerr.exe"))
                    return null;
                named(File.Exists(here(@"runtime\bin\hustler_game.dll")) ? "Nerr 7" : "Nerr", new[] { @"runtime\bin\larp.exe" });
                kerosene();
                if (Has(file, Wide("--play")))
                    b.Play = with("--play");
                return b;
            case "bandaid.exe":
                if (!has(@"bin\larp.exe"))
                    return null;
                Larp(b, root);
                b.Name = "Bandaid";
                return b;
            case "larp.exe":
            case "larp-znver5.exe":
                bool bin = Files.CI.Equals(Path.GetFileName(root), "bin");
                string whole = bin && Files.CI.Equals(Path.GetFileName(up), "runtime") ? Path.GetDirectoryName(up) : bin ? up : root;
                if (File.Exists(Path.Combine(whole, @"bin\shadermaker.exe")) && File.Exists(Path.Combine(whole, "PLAY.cmd")))
                    return Recognise(Path.Combine(whole, @"bin\shadermaker.exe"));
                // The program of a build with a launcher of its own, which says which one it is.
                foreach (string l in Launchers.Where(n => File.Exists(Path.Combine(whole, n))))
                {
                    var by = Recognise(Path.Combine(whole, l));
                    if (by != null)
                        return by;
                }
                if (!bin || name != "larp.exe" && File.Exists(Path.Combine(root, "larp.exe")))
                    return null;
                b.Root = whole;
                b.Program = null;
                b.Games = () => new[] { file };
                Larp(b, whole);
                return b.On != null || b.Play != null ? b : null;
            case "clancy launcher.exe":
                named("Clancy", new[] { @"bin\clancy.exe", @"bin\native\clancy-game.exe" });
                kerosene();
                return has(@"bin\clancy.exe") ? b : null;
            case "yotikz.exe":
                named("Yotikz", new[] { @"bin\yotikz.exe" });
                return has(@"bin\yotikz.exe") ? b : null;
            case "shadder.exe":
                kerosene();
                b.Name = "SHADDER";
                b.Games = () => Versions(here("engine"), "shadder*-engine.exe").Concat(new[] { @"engine\shadder-classic.exe", @"engine\native\tequila.exe" }.Select(here));
                return b.On != null ? b : null;
            case "minivi-launcher.exe":
            case "minixs launcher.exe":
                b.Name = "MiniXS";
                b.Games = () => Versions(Path.Combine(local, "minivi-launcher"), "MiniXS.exe").Concat(Versions(here("portable-data"), "MiniXS.exe"));
                b.Title = () => Text(Json(Path.Combine(local, @"minivi-launcher\config.json")), "title_dir");
                b.On = Safe(() => new Target("MiniXS", Path.Combine(local, "larp"), null, null, "F4"));
                return b;
            case "minixs.exe":
                named("MiniXS", new[] { "MiniXS.exe" });
                kerosene();
                b.Program = null;
                b.Weak = true;
                return b;
            case "suspect-launcher.exe":
            case "victory-suspect-launcher.exe":
                b.Name = "Suspect";
                kerosene();
                b.Games = () => new[] { on.PlaceOf("suspect"), Path.Combine(local, "VIctorySuspect") }.Where(d => d != null).SelectMany(
                    d => Versions(d, "suspect-*.exe").Concat(Versions(d, "victory-suspect*.exe"))).Where(g => !g.EndsWith("-maker.exe", StringComparison.OrdinalIgnoreCase));
                b.Play = with("--play");
                return b;
            case "jaxe.ps1":
                named("JAXE", new[] { @"bin\jaxe.exe", @"bin\jaxe-rx6000.exe", @"target\diag\jaxe.exe" });
                b.Program = new[] { "jaxe-launcher.exe", "jaxe Launcher.exe", "jaxe Launcher.cmd" }.Select(here).FirstOrDefault(File.Exists);
                b.Title = () => Value(here("jaxe.ini"), "GameDir");
                if (Has(file, "[switch]$NoGui") || Has(file, "$NoGui"))
                    b.Play = small => Shell(file, root, " -NoGui", false);
                return b.Program != null || b.Games().Any(File.Exists) ? b : null;
            case "thanos larp.cmd":
                named("Thanos Larp", new[] { @"bin\Thanos Larp.exe" });
                return b;
            case "gamesetup.exe":
                if (!has("launch.exe") || !has(@"runner\bin\emu-xbox.exe"))
                    return null;
                named("EMU-XBOX", new[] { @"runner\bin\emu-xbox.exe" });
                b.Play = small => new Run { File = here("launch.exe"), Folder = root };
                return b;

            // ---- LarpSandwich is two programs with one name. The newer one makes its game program itself, like Hustler ------
            case "larpsandwich.exe":
                named(has("START.cmd") ? "LarpSandwich Native" : "LarpSandwich", new[] { @"bin\larp.exe" });
                b.Title = () => First(here("game-dir.txt"));
                if (!has("START.cmd"))
                    return has(@"bin\larp.exe") ? b : null;
                b.Setup = There(here("SETUP.cmd"));
                b.Play = small =>
                {
                    Files.Require(has(@"bin\larp.exe"), b.Name + " isn’t set up yet.\n\nSet it up once, and it makes its program from your game.");
                    return Ready(b, new Run { File = here("START.cmd"), Folder = root, Asks = true });
                };
                return b;
            case "shadermaker.exe":
                string made = Path.Combine(up, "PLAY.cmd");
                if (!File.Exists(made) || !has("hustler.exe"))
                    return null;
                b.Name = "Hustler";
                b.Root = up;
                b.Program = null;
                b.Games = () => new[] { here("larp.exe") };
                b.Title = () => First(Path.Combine(up, "game-dir.txt"));
                b.Play = small => new Run { File = made, Folder = up, Asks = true };  // it asks for what's missing
                return b;
            case "beer-launcher.exe":
                named("Beer", new[] { @"bin\beer.exe" });
                return b;

            // ---- More forks of VODKA ----------------------------------------------------------------------------------
            case "anachronic.exe":
                named("Anachronic", new[] { "vodka.exe" });
                b.Play = small => Vodka(b, "app.skuza.vodka", here("vodka.exe"), with("--play")(small));
                return has("vodka.exe") ? b : null;
            case "limberdev-launcher.exe":
                named("LimberDev", new[] { "LimberDev.exe" });
                b.Play = with("--play");
                return has("LimberDev.exe") ? b : null;
            case "hyperportlauncher.exe":
                named("Hyperport", new[] { "Hyperport.exe" });
                return has("Hyperport.exe") ? b : null;

            // ---- sixmoon: one program for each make of graphics card, which is the launcher and the game ----------------
            case "sixmoon.exe":
                b.Name = "sixmoon";
                b.Games = () => Every(root, "sixmoon*.exe");
                string data = Path.Combine(local, "sixmoon2"), first = Path.Combine(local, "sixmoon");
                if (!Files.CI.Equals(Path.GetFileName(root), "bin"))
                {
                    b.Title = () => Folder(First(Path.Combine(first, "game-path.txt")));
                    b.Play = with("play");
                    return has("recomplauncher.json") ? b : null;
                }
                b.Root = up;
                b.Title = () => Folder(First(Path.Combine(data, "game-path.txt")));
                b.Program = Card(root, First(Path.Combine(data, "build.txt")));
                b.Play = small =>
                {
                    string at = First(Path.Combine(data, "game-path.txt"));
                    Files.Require(File.Exists(at) && at.IndexOf('"') < 0, "sixmoon doesn’t know where your game is.\n\nPick the game in its launcher once.");
                    return new Run { File = b.Program, Args = "play \"" + at + "\"", Folder = root };
                };
                return b;

            // ---- Coroq and Kelvaroq: their shortcuts name the game ------------------------------------------------------
            case "coroq-desktop.exe":
            case "kelvaroq-desktop.exe":
                string own = name == "coroq-desktop.exe" ? "Coroq" : "Kelvaroq";
                b.Name = own;
                b.Games = () => Every(here("native"), own.ToLowerInvariant() + "-engine*.exe");  // Coroq has one for each kind of processor
                if (own == "Coroq")
                    kerosene();
                b.Program = has(own + ".exe") ? here(own + ".exe") : file;
                b.Title = () => Folder(Library(own, root));
                b.Play = small =>
                {
                    string game = Library(own, root);
                    Files.Require(game != null, own + " doesn’t have your game yet. Open its launcher once and add it.");
                    return new Run { File = file, Args = "--play \"" + game + "\"", Folder = root };
                };
                return b;
            case "launcher-edition.txt":
                if (!First(file).StartsWith("palmline", StringComparison.OrdinalIgnoreCase))
                    return null;
                b.Name = "Palmline";
                b.Program = new[] { "Palmline-Launcher.exe", "launcher.cmd" }.Select(here).FirstOrDefault(File.Exists);
                b.Games = () => new[] { root, up }.SelectMany(d => new[] { Path.Combine(d, "palmline.exe"), Path.Combine(d, @"bin\palmline.exe") });
                if (b.Program != null && b.Games().Any(File.Exists))
                    b.Play = small => new Run { File = b.Program, Args = "-Start", Folder = root };
                return b.Program != null ? b : null;

            // ---- EngineHook and CNF 2.0 ------------------------------------------------------------------------------------
            case "enginehook.exe":
                named("EngineHook", new[] { "enginehook.exe" });
                kerosene();
                string toml = here("enginehook.toml"), keeps = b.On != null ? b.On.Data : here("data"), choices = Path.Combine(keeps, @"settings\enginehook-settings.txt");
                b.Saves = Path.Combine(keeps, "saves");
                b.Title = () => Path.Combine(root, Value(toml, "game_dir") ?? "game");
                b.Play = small => Ready(b, Hooked(root, choices, Path.Combine(keeps, "logs")));
                return b;
            case "cnf.exe":
                bool inner = Files.CI.Equals(Path.GetFileName(root), "bin");
                string pack = inner ? up : root, note = Path.Combine(local, @"cnf\game.txt");
                if (File.Exists(Path.Combine(pack, "series-x.cmd")))
                    return null;
                named(Discovery.Cnf2, new[] { "cnf.exe" });
                b.On = Safe(file);
                b.Root = pack;
                b.Program = null;
                b.Setup = There(Path.Combine(pack, "configure.cmd"));
                b.Title = () => Folder(First(note));
                if (inner && File.Exists(Path.Combine(pack, "launch.cmd")))
                    b.Play = small =>
                    {
                        string at = First(note);
                        // It asks for the game itself the first time.
                        Files.Require(at == "" || File.Exists(at), "CNF 2.0 doesn’t find your game any more:\n" + at + "\n\nSet it up again, and pick the game’s program.");
                        return new Run { File = Path.Combine(pack, "launch.cmd"), Folder = pack, Asks = true, Logs = Path.Combine(pack, "logs") };
                    };
                return b;

            // ---- VIctory and its forks --------------------------------------------------------------------------------
            case "foxhound.exe":
            case "oceandrive.exe":
            case "oceandrive-amd.exe":
                if (!has("victory.exe"))
                    return null;
                // One program for NVIDIA cards and one for AMD's, each with settings of its own.
                if (name == "oceandrive-amd.exe" && has("OceanDrive.exe"))
                    return Recognise(here("OceanDrive.exe"));
                bool fox = name == "foxhound.exe", amd = name == "oceandrive-amd.exe" || !fox && has("OceanDrive-AMD.exe") && Cards().Contains("1002") && !Cards().Contains("10DE");
                if (amd)
                    b.Program = file = here("OceanDrive-AMD.exe");
                named(fox ? "Foxhound" : "Ocean Drive", new[] { "victory.exe" });
                kerosene();
                b.Title = () => Folder(Value(Path.Combine(local, fox ? @"foxhound\launcher.ini" : amd ? @"OceanDrive\amd\launcher.ini" : @"OceanDrive\launcher.ini"), "game_exe"));
                if (Has(file, Wide("--play")))
                    b.Play = with("--play");
                return b;
            case "warm-shaders.cmd":
                if (!First(here("README-INSTALL.txt")).TrimStart('#', ' ', '=', '\uFEFF').StartsWith("Victory Hydra", StringComparison.OrdinalIgnoreCase) || !has("Play-VIctory.cmd"))
                    return null;
                named("VIctory Hydra", new[] { "victory.exe" });
                b.Program = null;
                b.Title = () => has(Game) ? root : null;
                b.Play = small => Beside(b, new Run { File = here("Play-VIctory.cmd"), Folder = root, Asks = true }, "VICTORY_GAME_DIR");
                return b;
            case "play-v7.cmd":
                if (!has("Launcher-V7.cmd"))
                    return null;
                named("HITMAN V7", new[] { @"target\release\GTAVI.exe", @"target\release\victory.exe" });
                b.Program = here("Launcher-V7.cmd");
                b.Title = () => new[] { Path.Combine(up, "game-dump") }.FirstOrDefault(d => File.Exists(Path.Combine(d, Game)));
                b.Play = small =>
                {
                    // The two choices of its launcher, which it gives as words.
                    var set = Json(Path.Combine(roaming, @"HITMAN-X\launcher.json")) ?? new Dictionary<string, object>();
                    object fg, preload;
                    string words = (set.TryGetValue("fg", out fg) && true.Equals(fg) ? "fg " : "") + (set.TryGetValue("preload", out preload) && false.Equals(preload) ? "nowarmup nopanel" : "");
                    return Beside(b, new Run { File = file, Args = words.Trim(), Folder = root, Asks = true }, "VICTORY_GAME_DIR");
                };
                return b;
            case "play-longroad.cmd":
                named("longroad", new[] { @"target\release\longroad.exe", "longroad.exe" });
                b.Program = There(here("Launcher.cmd"));  // its options are only used when it's started from there
                b.Title = () => Value(here("longroad.toml"), "game_dir");
                return b.Program != null ? b : null;
            case "play-4gb-vram.cmd":
                named("VIctory-LITE", new[] { "victory.exe", @"target\release\victory.exe" });
                b.Program = null;
                b.Title = () => First(here(".victory-game-dir.txt"));
                b.Play = small => new Run { File = file, Folder = root, Asks = true };
                return b;
            case "whiplash.ini":
                named("Whiplash", new[] { @"bin\whiplash-nvidia.exe" });
                b.Program = null;
                b.Setup = There(here("setup.cmd"));
                b.Title = () => First(here("game-path.txt"));
                b.Series = true;
                b.Play = small => Ready(b, new Run { File = here(small ? "play-series-s.cmd" : "play-series-x.cmd"), Folder = root, Asks = true });
                return has(@"bin\whiplash-nvidia.exe") && has("play-series-x.cmd") ? b : null;
            case "whiplash-launcher.exe":
                b.Name = "Whiplash Launcher";
                return has("Whiplash.ps1") ? b : null;
            case "razda4a xen.bat":
                named("RAZDA4A-XEN", new[] { "RAZDA4A_XEN.exe" });
                b.Program = has("RAZDA4A XEN Launcher.exe") ? here("RAZDA4A XEN Launcher.exe") : file;
                b.Play = small => new Run { File = file, Args = "--no-gui", Folder = root, Asks = true };
                return has("RAZDA4A_XEN.exe") ? b : null;
            case "leonida_launcher.py":
                b.Name = "kuma";
                b.Root = up;
                b.Program = There(Path.Combine(up, "Launcher.bat"));
                b.Games = () => new[] { "leonida.exe", "leonida_sm.exe" }.Select(n => Path.Combine(up, @"d3d12\target\diag\" + n));
                return b.Program != null ? b : null;
            case "victory-bogdy-launcher.exe":
                string bogdy = Path.Combine(local, @"VIctoryBogdy\launcher"), nvidia = Path.Combine(local, "VIctoryBogdy-NVIDIA");
                b.Name = Discovery.Bogdy;
                Func<string> moved = () => Text(Json(Path.Combine(bogdy, "config.json")), "install_dir");
                b.Games = () => new[] { bogdy, moved(), nvidia }.Where(d => !String.IsNullOrEmpty(d)).SelectMany(
                    d => Versions(d, "victory-amd.exe").Concat(Versions(d, "bogdy-engine.exe")));
                b.Title = () => Text(Json(Path.Combine(bogdy, "config.json")), "game_dir");
                // Each version has its own mods folder. Kerosene goes in the one that's chosen, else the newest.
                string chosen = Text(Json(Path.Combine(bogdy, "config.json")), "selected") ?? "";
                var engines = b.Games().Where(g => Files.CI.Equals(Path.GetFileName(g), "victory-amd.exe")).ToList();
                engines.RemoveAll(g => Files.CI.Equals(Path.GetFileName(Path.GetDirectoryName(g)), "native"));  // each has its mods one up
                string engine = engines.FirstOrDefault(g => chosen != "" && Files.CI.Equals(Path.GetFileName(Path.GetDirectoryName(g)), chosen)) ??
                                engines.OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                b.On = engine == null ? null : Safe(engine);
                b.Play = small => new Run { File = file, Args = "--play", Folder = root, Log = Path.Combine(bogdy, "mobile-play.log") };
                return b;
            case "victory-amd.exe":
                // Its Deluxe versions have a native one too, in a folder inside.
                if (Files.CI.Equals(Path.GetFileName(root), "native") && File.Exists(Path.Combine(up, name)))
                    return Recognise(Path.Combine(up, name));
                named(Discovery.Bogdy, new[] { "victory-amd.exe", @"native\victory-amd.exe" });
                kerosene();
                b.Program = There(here("PLAY.cmd"));
                b.Weak = b.Program == null || root.StartsWith(Path.Combine(local, "VIctoryBogdy"), StringComparison.OrdinalIgnoreCase);
                b.Title = () => First(here("game-folder.txt"));
                if (b.Program != null && First(here("game-folder.txt")) != "")
                    b.Play = small => new Run { File = b.Program, Folder = root, Asks = true };
                return b;
            case "revive.exe":
                named("ReVIve", new[] { "revive-runtime.exe" });
                kerosene();
                b.Play = with("--play");
                return has("revive-runtime.exe") ? b : null;
            case "start-kestrel-next.cmd":
                named("Kestrel Next", new[] { @"bin\kestrel-next.exe", "kestrel-next.exe", @"native\bin\Kestrel-Native.exe" });
                kerosene();
                b.Title = () => First(here("game_dir.txt"));
                b.Play = small => new Run { File = file, Folder = root, Asks = true };
                return b;
            case "play-victory.cmd":
                if (!Has(here(@"scripts\play-nvidia.ps1"), "sandbar-settings.txt"))
                    return null;
                named("VIctory SandBar", new[] { "victory.exe" });
                b.On = Safe(here("victory.exe"));
                b.Play = small => new Run { File = file, Args = "-NoStartScreen", Folder = root, Asks = true };
                return b;
            case "justcity.exe":
                if (!Has(file, "justcity-settings.txt"))
                    return null;
                named("JustCity", new[] { "JustCity.exe" });
                b.Title = () => has(Game) ? root : First(here("oyun-yolu.txt"));
                b.Play = small => Ready(b, new Run { File = file, Args = "play", Folder = root, Asks = true });
                return b;
            case "darlinglucia launcher.exe":
                named("DarlingLucia", new[] { @"bin\victory.exe", @"bin\DarlingLucia.exe" });
                kerosene();
                return has(@"bin\DarlingLucia.exe") ? b : null;
            case "mandy-launcher.exe":
                b.Name = "Mandy";
                b.Games = () => new[] { here("leonida.exe") }.Concat(Versions(here("native"), "leonida-native-game.exe"));
                kerosene();
                return b;
            case "mandy.exe":
                b.Name = "Mandy";
                kerosene();
                b.Weak = true;  // the same launcher, from before it installed itself
                return Has(file, "app.mandy.launcher") ? b : null;
            case "vesperlauncher.exe":
                named("Vesper", new[] { @"vesper\vesper.exe" });
                return b;
            case "oldwolf.exe":
                named("Old Wolf", new[] { "victory.exe" });
                return b;
            case "revictory-rdna3.exe":
                named("ReVictory-RDNA3", new[] { "ReVictory-RDNA3.exe" });
                return b;
            case "vividia-launcher.exe":
                named("VIvidia", new[] { "victory.exe" });
                return b;
            case "victory.exe":
                foreach (string l in Launchers.Where(has))
                {
                    var by = Recognise(here(l));
                    if (by != null)
                        return by;
                }
                named("VIctory", new[] { "victory.exe" });
                if (File.Exists(Path.Combine(up, "DarlingLucia Launcher.exe")))
                    return null;
                if (Has(file, "ReVIctoryLauncher"))
                {
                    b.Name = "ReVIctory";
                    return b;
                }
                if (!Has(file, "victory-settings.txt"))
                    return null;
                b.Name = "VIctory-NVIDIA";
                kerosene();
                b.Title = () => has(Game) ? root : null;
                b.Play = small => Beside(b, new Run { File = file, Folder = root, Asks = true });
                b.Program = null;
                return b;
            case "vodka.exe":
            case "vodka-continued.exe":
            case "tequila.exe":
                // Tequila's native version, and the one SHADDER Native runs the game in, belong to what's one folder up.
                if (Files.CI.Equals(Path.GetFileName(root), "native") && File.Exists(Path.Combine(up, name)))
                    return Recognise(Path.Combine(up, name));
                if (File.Exists(Path.Combine(up, "shadder-native.exe")))
                    return File.Exists(Path.Combine(Path.GetDirectoryName(up) ?? up, "Shadder.exe")) ? Recognise(Path.Combine(Path.GetDirectoryName(up), "Shadder.exe")) : null;
                string mine = here(name.Replace(".exe", "-launcher.exe"));
                var whole_ = File.Exists(mine) ? Recognise(mine) : null;
                if (whole_ == null && has("Anachronic.exe"))
                    return Recognise(here("Anachronic.exe"));
                var alone = whole_ == null ? Safe(file) : null;
                return whole_ ?? (alone == null ? null : Bare(alone));
            case "xsemulauncher.exe":
                Hub = file;
                return null;
            }
            return null;
        }

        // LARP, LarpCity, LARP-AMD and what has their files: series-x.cmd and series-s.cmd run a script in bin.
        void Larp(Build b, string root)
        {
            Func<string, string> here = n => Path.Combine(root, n);
            string up = Path.GetDirectoryName(root) ?? root, x = Files.Text(here("series-x.cmd"));
            b.On = Safe(root);
            b.Name = b.On == null ? "LARP" : b.On.Name;
            b.Program = b.Program ?? new[] { "larpcity-launcher.exe", @"bin\larpcity-launcher.exe", "launcher.cmd", "Launcher.exe" }.Select(here)
                                         .Concat(new[] { Path.Combine(up, "larpcity-launcher.exe") }).FirstOrDefault(File.Exists);
            b.Setup = There(here("configure.cmd"));
            b.Title = () => First(here("game-dir.txt"));
            var named = Regex.Match(x, @"\\bin\\([\w.-]+\.ps1)|dp0bin\\([\w.-]+\.ps1)", RegexOptions.IgnoreCase);
            string script = here(@"bin\" + (named.Success ? named.Groups[1].Value + named.Groups[2].Value : "launch.ps1"));
            // Some have a window of their own that keeps the choice between Series X and S.
            bool amd = b.Name == "LARP-AMD" || File.Exists(here("launcher.ini"));
            Func<bool, bool> series = small => amd ? Files.Text(here("launcher.ini")).Trim().StartsWith("s", StringComparison.OrdinalIgnoreCase) : small;
            if (Has(script, "[switch]$SeriesS"))
                b.Play = small => Ready(b, Shell(script, root, series(small) ? " -SeriesS" : "", File.Exists(here(@"bin\nvheap.ps1"))));
            else if (File.Exists(here("series-x.cmd")) && File.Exists(here("series-s.cmd")))
                b.Play = small => Ready(b, new Run { File = Path.Combine(Environment.SystemDirectory, "cmd.exe"), Script = true, Folder = root,
                                                     Args = "/D /S /C \"call .\\series-" + (series(small) ? "s" : "x") + ".cmd\"" });
            b.Series = b.Play != null && !amd;
        }

        // A single program that starts the game when it's opened, from its own folder. It keeps a second copy in "native".
        Build Darner(Build b, string file, string root, string up)
        {
            if (Files.CI.Equals(Path.GetFileName(root), "native") && Directory.EnumerateFiles(up, "darner*.exe").Any() || !Has(file, "DARNER_GAME_DIR") ||
                Has(file, "justcity-settings.txt"))
                return null;
            // Several versions in one folder: the newest.
            if (!Files.CI.Equals(Directory.EnumerateFiles(root, "darner*.exe").OrderByDescending(File.GetLastWriteTimeUtc).First(), file))
                return null;
            b.Name = "Darner";
            b.On = Safe(file);
            b.Program = null;
            b.Games = () => new[] { Path.Combine(root, @"native\darner.exe"), file };
            b.Title = () => File.Exists(Path.Combine(root, Game)) ? root : null;
            b.Play = small => Beside(b, new Run { File = file, Folder = root, Asks = true });
            return b;
        }

        // Leila's launcher has any name, and its game's program is leila.exe too, with engine.txt beside it.
        Build Leila(Build b, string file, string root)
        {
            if (File.Exists(Path.Combine(root, "engine.txt")) || !Has(file, "dev.tshado.leila"))
                return null;
            b.Name = "Leila";
            b.On = Safe(file);
            if (Has(file, "--play"))
                b.Play = small => new Run { File = file, Args = "--play", Folder = root };
            b.Games = () =>
            {
                string at = on.PlaceOf("leila");
                return Every(Path.Combine(at, "engine"), "leila.exe").Concat(Directory.Exists(Path.Combine(at, "engines"))
                    ? Directory.EnumerateDirectories(Path.Combine(at, "engines")).SelectMany(d => Every(d, "leila.exe")) : new string[0]);
            };
            return b;
        }

        // A build whose mods folder is known, but nothing more: found by the engine, or left from a build that's gone.
        public Build Bare(Target t)
        {
            var b = new Build { Name = t.Name, Key = t.Exe ?? t.Mods, Root = t.Root, On = t };
            // The folder several builds share says nothing about which one is here.
            if (t.Exe == null && Files.CI.Equals(t.Mods, Path.Combine(local, @"larp\mods")))
                b.Name = "LARP’s shared mods folder";
            if (t.Exe != null)
            {
                b.Games = () => new[] { t.Exe };
                bool inside = new[] { "bin", "engine", "runtime" }.Contains(Path.GetFileName(t.Root), Files.CI);
                b.Program = Any(t.Root) ?? (inside ? Any(Path.GetDirectoryName(t.Root)) : null);
            }
            return b;
        }

        // A build this app doesn't know: the one program in its folder that calls itself a launcher.
        static string Any(string root)
        {
            var l = Every(root, "*launcher*.exe").Where(f => !Regex.IsMatch(Path.GetFileName(f), "setup|install|update|crash|helper|report", RegexOptions.IgnoreCase)).ToList();
            return l.Count == 1 ? l[0] : null;
        }

        // What EngineHook's own Play button does: the same program with "play", and the two choices it gives along. It reads the
        // others itself. It has no window while it prepares, and nothing to ask, so what it writes goes nowhere: its log has it.
        static Run Hooked(string root, string choices, string logs)
        {
            Func<string, string> last = key => Regex.Matches(Files.Text(choices), @"(?m)^[ \t]*" + key + @"[ \t]*=[ \t]*([^\r\n]*?)[ \t]*\r?$").Cast<Match>().Select(m => m.Groups[1].Value).LastOrDefault();
            var run = new Run { File = Path.Combine(Environment.SystemDirectory, "cmd.exe"), Folder = root, Script = true, Logs = logs,
                                Args = "/D /S /C \".\\enginehook.exe play" + (last("skip_intro") == "0" ? "" : " -- -skipToIIS") + " <nul >nul 2>nul\"" };
            if (!String.IsNullOrEmpty(last("ENGINEHOOK_FULLSCREEN")) && String.IsNullOrEmpty(Environment.GetEnvironmentVariable("ENGINEHOOK_FULLSCREEN")))
                run.Env["ENGINEHOOK_FULLSCREEN"] = last("ENGINEHOOK_FULLSCREEN");
            return run;
        }

        // ---- Before it starts ---------------------------------------------------------------------------------------
        // These start files only write that the game is missing into a window that closes. So that's said here.
        static Run Ready(Build b, Run run)
        {
            string at = b.Title();
            Files.Require(!String.IsNullOrEmpty(at) && File.Exists(Path.Combine(at, Game)), b.Name + " doesn’t know where your game is" +
                (String.IsNullOrEmpty(at) ? "." : ":\n" + at) + "\n\n" + (b.Setup != null ? "Set it up once, and pick the game’s folder." : b.Program != null ? "Pick the game’s folder in its launcher once." : "Its own guide says how to pick the game’s folder."));
            return run;
        }

        // The ones that look for the game beside themselves, or where a setting of this name says.
        Run Beside(Build b, Run run, string setting = "DARNER_GAME_DIR")
        {
            if (b.Title() != null)
                return run;
            string at = b.Name == "VIctory-NVIDIA" ? null : Title();
            Files.Require(at != null, b.Name + " looks for your game in its own folder, and it isn’t there:\n" + b.Root + "\n\nPut it in the folder of your game.");
            run.Env[setting] = at;
            return run;
        }

        // What would make a VODKA launcher start something else than this copy with Kerosene. The launcher itself says
        // what's wrong with the rest of its settings.
        Run Vodka(Build b, string app, string exe, Run run)
        {
            var all = Json(VodkaFile(b.Root, app));
            string other = Text(Under(all, "paths"), "larpExe");
            Files.Require(String.IsNullOrWhiteSpace(other) || !File.Exists(other) || Files.CI.Equals(Path.GetFullPath(other), exe),
                          b.Name + "’s launcher is set to start another copy:\n" + other + "\n\nChange it in the launcher, under Settings, Launcher, Folders. Or choose that copy here.");
            object off;
            var launch = Under(all, "launch");
            Files.Require(b.On == null || !b.On.Installed || launch == null || !launch.TryGetValue("disableNativeMods", out off) || !true.Equals(off),
                          "Native mods are turned off in " + b.Name + "’s launcher, so Kerosene wouldn’t load.\n\nTurn them on in the launcher, under Mods.");
            return run;
        }

        // Its settings are beside the launcher when they, or vodka-portable.txt, are there.
        string VodkaFile(string root, string app)
        {
            string beside = Path.Combine(root, "launcher-config.json");
            return File.Exists(beside) || File.Exists(Path.Combine(root, "vodka-portable.txt")) ? beside : Path.Combine(roaming, app, "launcher-config.json");
        }

        string Vodka(string root, string app, string key)
        {
            return Text(Under(Json(VodkaFile(root, app)), "paths"), key);
        }

        // The program for this PC's graphics card: the one picked in sixmoon, unless that is NVIDIA's and there's no such card.
        static string Card(string root, string picked)
        {
            var cards = new[] { "10DE", "1002", "8086" };
            var names = new[] { "sixmoon.exe", "sixmoon-amd.exe", "sixmoon-intel.exe" };
            var here = Cards();
            int own = Array.FindIndex(cards, here.Contains), want = Array.IndexOf(new[] { "nvidia", "amd", "intel" }, picked);
            if (want < 0 || want == 0 && own > 0)
                want = Math.Max(0, own);
            string exe = Path.Combine(root, names[want]);
            return File.Exists(exe) ? exe : Path.Combine(root, names[0]);
        }

        // Who made the graphics cards of this PC. The tests have their own answer.
        internal static Func<HashSet<string>> Cards = () =>
        {
            var here = new HashSet<string>();
            var d = new Display { Size = Marshal.SizeOf(typeof(Display)) };
            for (int i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
                here.Add(Regex.Match(d.Id ?? "", "VEN_(....)").Groups[1].Value.ToUpperInvariant());
            return here;
        };

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Display
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Text;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Key;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string device, int number, ref Display display, int flags);

        static Run Shell(string script, string root, string more, bool asks)
        {
            return new Run { File = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), Folder = root, Script = !asks, Asks = asks,
                             Args = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"" + more };
        }

        // The game Coroq and Kelvaroq were given: the one played last.
        string Library(string app, string root)
        {
            object l;
            var all = Json(app == "Coroq" ? on.CoroqSettings(root) : Path.Combine(roaming, app, "settings"));
            if (all == null || !all.TryGetValue("library", out l) || !(l is object[]))
                return null;
            return ((object[])l).OfType<Dictionary<string, object>>().OrderByDescending(g => { object n; return g.TryGetValue("lastPlayed", out n) && n is long ? (long)n : 0; })
                .Select(g => Text(g, "path")).FirstOrDefault(p => p != null && p.IndexOf('"') < 0 && File.Exists(p));
        }

        // ---- Reading --------------------------------------------------------------------------------------------------
        Target Safe(string path)
        {
            return Safe(() => on.Identify(path));
        }

        [ThreadStatic] static string refused;

        static Target Safe(Func<Target> find)
        {
            try
            {
                return find();
            }
            catch (Exception e)
            {
                refused = e.Message;  // behind a link, or not readable now
                return null;
            }
        }

        static readonly Dictionary<string, bool> marked = new Dictionary<string, bool>();

        // Whether a file has this text in it. Some are large, so the answer is kept for as long as the file is the same.
        internal static bool Has(string file, string text)
        {
            var f = new FileInfo(file);
            if (!f.Exists)
                return false;
            string key = file + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks + "|" + text;
            bool has;
            lock (marked)
                if (marked.TryGetValue(key, out has))
                    return has;
            has = Files.HasText(file, text);
            lock (marked) marked[key] = has;
            return has;
        }

        // .NET programs keep their texts two bytes a letter.
        internal static string Wide(string text)
        {
            return String.Join("\0", text.ToCharArray());
        }

        static string There(string file)
        {
            return File.Exists(file) ? file : null;
        }

        static string Folder(string file)
        {
            return String.IsNullOrEmpty(file) ? null : Path.GetDirectoryName(file);
        }

        static string First(string file)
        {
            return Files.Text(file).Split('\n')[0].Trim().Trim('"');
        }

        // key=value or key = "value", as in .ini and .toml files.
        internal static string Value(string file, string key)
        {
            var m = Regex.Match(Files.Text(file), @"(?im)^[ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*(.*?)[ \t]*\r?$");
            return m.Success && m.Groups[1].Value != "" ? m.Groups[1].Value.Trim('"', '\'').Replace(@"\\", @"\") : null;
        }

        static string[] Folders(string at)
        {
            return Directory.Exists(at) ? Directory.GetDirectories(at) : new string[0];
        }

        static IEnumerable<string> Every(string folder, string name)
        {
            return Directory.Exists(folder) ? Directory.GetFiles(folder, name) : new string[0];
        }

        // Launchers keep each version of the game's program in a folder of its own, at most three down.
        static IEnumerable<string> Versions(string root, string name, int deep = 4)
        {
            if (!Directory.Exists(root))
                return new string[0];
            var l = Every(root, name).ToList();
            if (deep > 0)
                foreach (string d in Directory.GetDirectories(root))
                    if (!Regex.IsMatch(Path.GetFileName(d), "cache|data|logs|saves|webview", RegexOptions.IgnoreCase) || deep == 4 && Files.CI.Equals(Path.GetFileName(d), "portable-data"))
                        l.AddRange(Versions(d, name, deep - 1));
            return l;
        }

        internal static Dictionary<string, object> Json(string file)
        {
            try
            {
                return new JavaScriptSerializer().DeserializeObject(Files.Text(file)) as Dictionary<string, object>;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static Dictionary<string, object> Under(Dictionary<string, object> of, string key)
        {
            object o;
            return of != null && of.TryGetValue(key, out o) ? o as Dictionary<string, object> : null;
        }

        internal static string Text(Dictionary<string, object> of, string key)
        {
            object o;
            return of != null && of.TryGetValue(key, out o) ? o as string : null;
        }
    }

    // The builds found, for the next start: a search through every drive takes a while. In one small file on this PC.
    sealed class Finds
    {
        readonly string file;
        public readonly HashSet<string> Programs = new HashSet<string>(Files.CI);
        public readonly Dictionary<string, string> Starts = new Dictionary<string, string>(Files.CI);  // a program the player chose, by build
        public DateTime Looked;
        public string Hub;

        public Finds(string home)
        {
            file = Path.Combine(home, "builds.json");
            var all = Builds.Json(file) ?? new Dictionary<string, object>();
            object o;
            if (all.TryGetValue("programs", out o) && o is object[])
                Programs.UnionWith(((object[])o).OfType<string>());
            if (all.TryGetValue("starts", out o) && o is Dictionary<string, object>)
                foreach (var pair in (Dictionary<string, object>)o)
                    if (pair.Value is string)
                        Starts[pair.Key] = (string)pair.Value;
            if (all.TryGetValue("hub", out o))
                Hub = o as string;
            if (all.TryGetValue("looked", out o) && o is string)
                DateTime.TryParse((string)o, null, System.Globalization.DateTimeStyles.RoundtripKind, out Looked);
        }

        // Antivirus opens a new file for a moment to look at it, and then it can't be replaced. So it's tried for two seconds.
        public void Save()
        {
            for (int i = 0; !Saved() && i < 20; i++)
                Thread.Sleep(10 + i * 10);
        }

        bool Saved()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file + ".new", new JavaScriptSerializer().Serialize(new { programs = Programs, starts = Starts, hub = Hub, looked = Looked.ToString("o") }), Files.Utf8);
                if (File.Exists(file))
                    File.Replace(file + ".new", file, null);
                else
                    File.Move(file + ".new", file);
                return true;
            }
            catch (IOException)
            {
                return false;  // in the end it's searched for again next time
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
