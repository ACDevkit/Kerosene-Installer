using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // Every build the app knows, as its files are in the real package, in folders whose names say nothing. What each start
    // should be comes from docs\BUILDS.md.
    static partial class BridgeTests
    {
        const string Ps = "param([switch]$Intro, [switch]$SeriesS)", Title = @"Title\game_scarlett_master.exe";

        // A program with these texts in it, both ways programs keep them.
        static string Exe(params string[] texts)
        {
            return "MZ" + String.Join("\0", texts.Select(t => t + "\0" + Builds.Wide(t)));
        }

        static void Kinds()
        {
            string at = Path.Combine(root, "kinds"), la = Path.Combine(at, "la"), ra = Path.Combine(at, "ra"), title = Path.Combine(at, "Title");
            Action<string, string> put = (file, text) =>
            {
                string p = Path.Combine(at, file);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllText(p, text);
            };
            put(Title, "x");
            string game = Path.Combine(title, "game_scarlett_master.exe"), dir = title + "\r\n", larp = "@echo off\r\npowershell -NoProfile -File \"%~dp0bin\\launch.ps1\" %*\r\n";
            put(@"la\OceanDrive\launcher.ini", "[launcher]\r\ngame_exe=" + game + "\r\n");
            put(@"ra\Coroq\settings", "{\"library\":[{\"path\":\"" + game.Replace("\\", "\\\\") + "\"}]}");
            put(@"la\minivi-launcher\builds\v2\MiniXS.exe", Exe());
            put(@"la\VIctoryBogdy\launcher\versions\v9\victory-amd.exe", Exe());
            put(@"la\VIctoryBogdy\launcher\versions\v8\victory-amd.exe", Exe());
            put(@"la\VIctoryBogdy\launcher\config.json", "{\"selected\":\"v8\"}");
            put(@"la\Suspect\versions\1\suspect-classic.exe", Exe());
            var found = new Discovery(la) { Roaming = ra, Places = new string[0], Env = k => null };
            var builds = new Builds(found) { Title = () => title };

            // The file it's known by, its other files, then: name, what the button does, what's started, and Kerosene's folder.
            var all = new List<Tuple<string, string[], string>>();
            Action<string, string, string[]> kind = (file, want, files) => all.Add(Tuple.Create(file, files, want));
            string play = Exe("--play");
            kind("vodka-launcher.exe=" + Exe("create_desktop_shortcut"), "VODKA|play|vodka-launcher.exe --play|mods", new[] { "vodka.exe=" + Exe() });
            kind("vodka-launcher.exe=" + Exe("create_desktop_shortcut", "app.cgz12345.vodka-nomesh"), "VODKA Legacy|play|vodka-launcher.exe --play|mods", new[] { "vodka.exe=" + Exe() });
            kind("vodka-launcher.exe=" + Exe("nothing"), "VODKA|launcher||mods", new[] { "vodka.exe=" + Exe() });
            kind("vodka-continued-launcher.exe=" + Exe(), "Vodka Continued|play|vodka-continued-launcher.exe --play|mods", new[] { "vodka-continued.exe=" + Exe() });
            kind("tequila-launcher.exe=" + Exe(), "Tequila|launcher||mods", new[] { "tequila.exe=" + Exe() });
            kind("tequila-launcher.exe=" + play, "Tequila|play|tequila-launcher.exe --play|mods", new[] { "tequila.exe=" + Exe(), @"native\tequila.exe=" + Exe() });
            kind("kovak-launcher.exe=" + Exe(), "Project Kovak|launcher||", new[] { "kovak.exe=" + Exe() });
            // One Kerosene doesn't know by name gets it as LARP's forks do, when its program is that kind.
            string engine = Exe("XINPUT1_4.dll", "xgameruntime");
            kind("kovak-launcher.exe=" + Exe("xinput1_4.dll"), "Project Kovak|launcher||mods", new[] { "kovak.exe=" + engine });
            kind("Yotikz.exe=" + Exe(), "Yotikz|launcher||mods", new[] { @"bin\yotikz.exe=" + engine });
            kind("VIvidia-Launcher.exe=" + Exe(), "VIvidia|launcher||mods", new[] { "victory.exe=" + engine });
            kind("jaxe.ps1=param([switch]$NoGui)", "JAXE|play|powershell.exe jaxe.ps1 -NoGui|", new[] { @"bin\jaxe.exe=" + engine, "jaxe Launcher.exe=" + Exe() });
            kind("kelvaroq-desktop.exe=" + Exe(), "Kelvaroq|play|! doesn’t have your game yet|", new[] { "Kelvaroq.exe=" + Exe(), @"native\kelvaroq-engine.exe=" + engine });
            kind("Shadder.exe=" + Exe(), "SHADDER|launcher||engine\\mods", new[] { @"engine\shadder-native.exe=" + Exe(), @"engine\shadder-classic.exe=" + engine, @"engine\native\tequila.exe=" + Exe() });
            kind("larp-launcher.exe=" + play, "LARP-More-Better|play|larp-launcher.exe --play|mods", new[] { @"bin\larp.exe=" + Exe(), @"bin\BUILD.txt=LarpMoreBetter 0.8.1" });
            kind("larp-launcher.exe=" + play, "LARP-More-Better|play|larp-launcher.exe --play|mods", new[] { "release-manifest.json={}" });
            kind(@"bin\larp.exe=" + Exe(), "LARP|play|powershell.exe launch.ps1|mods", new[] { @"bin\launch.ps1=" + Ps, "series-x.cmd=" + larp, "series-s.cmd=" + larp, "game-dir.txt=" + dir });
            kind(@"bin\larp.exe=" + Exe(), "LARP|play|powershell.exe other.ps1|mods", new[] { @"bin\launch.ps1=" + Ps, @"bin\other.ps1=" + Ps, "series-x.cmd=" + larp.Replace("launch", "other"), "game-dir.txt=" + dir });
            kind("Bandaid.exe=" + Exe(), "Bandaid|play|powershell.exe launch.ps1|mods", new[] { @"bin\larp.exe=" + Exe(), @"bin\launch.ps1=" + Ps, "series-x.cmd=" + larp, "game-dir.txt=" + dir });
            kind("COPYRIGHT-GIMZZY.txt=x", "GIMZZY|play|powershell.exe menu.ps1 -Quick|mods", new[] { @"bin\larp.exe=" + Exe(), @"bin\menu.ps1=param([switch]$Quick)", "game-dir.txt=" + dir, "GimzzyLarp.exe=" + play });
            kind("COPYRIGHT-GIMZZY.txt=x", "GIMZZY|launcher||mods", new[] { @"bin\larp.exe=" + Exe(), "play.cmd=x" });
            kind("Nerr Launcher.exe=" + play, "Nerr|play|Nerr Launcher.exe --play|runtime\\mods", new[] { @"runtime\bin\larp.exe=" + Exe() });
            kind("Nerr.exe=" + play, "Nerr 7|play|Nerr.exe --play|*", new[] { @"runtime\bin\larp.exe=" + Exe(), @"runtime\bin\hustler_game.dll=x" });
            kind("funk-launcher.exe=" + Exe(), "FUNK|play|funk-launcher.exe --play|*", new[] { @"bin\larp.exe=" + Exe() });
            kind("larp-rtx-launcher.exe=" + Exe(), "LarpRTX|play|larp-rtx-launcher.exe --play|", new[] { "larp-rtx.exe=" + Exe() });
            kind("vcrr-launcher.exe=" + Exe(), "VCRR|play|powershell.exe launch.ps1|mods", new[] { @"bin\vcrr.exe=" + Exe(), @"bin\launch.ps1=" + Ps });
            kind("Clancy Launcher.exe=" + Exe(), "Clancy|launcher||*la\\clancy\\mods", new[] { @"bin\clancy.exe=" + Exe() });
            kind("Yotikz.exe=" + Exe(), "Yotikz|launcher||", new[] { @"bin\yotikz.exe=" + Exe() });
            kind("MiniVI-Launcher-portable.exe=" + Exe(), "MiniXS|launcher||*", new string[0]);
            kind("VIctory-Suspect-Launcher.exe=" + Exe(), "Suspect|play|VIctory-Suspect-Launcher.exe --play|*la\\Suspect\\mods", new string[0]);
            kind("Suspect-Launcher (2).exe=" + Exe(), "Suspect|play|Suspect-Launcher (2).exe --play|*la\\Suspect\\mods", new string[0]);
            kind("jaxe.ps1=param([switch]$NoGui)", "JAXE|play|powershell.exe jaxe.ps1 -NoGui|", new[] { @"bin\jaxe.exe=" + Exe(), "jaxe Launcher.exe=" + Exe() });
            kind("Thanos Larp.cmd=x", "Thanos Larp|launcher||", new string[0]);
            kind("GameSetup.exe=" + Exe(), "EMU-XBOX|play|launch.exe |", new[] { "launch.exe=" + Exe(), @"runner\bin\emu-xbox.exe=" + Exe() });
            kind("coroq-desktop.exe=" + Exe(), "Coroq|play|coroq-desktop.exe --play \"" + game + "\"|*la\\Coroq\\kerosene", new[] { "Coroq.exe=" + Exe() });
            kind("kelvaroq-desktop.exe=" + Exe(), "Kelvaroq|play|! doesn’t have your game yet|", new[] { "Kelvaroq.exe=" + Exe() });
            kind("launcher-edition.txt=palmline 3", "Palmline|play|Palmline-Launcher.exe -Start|", new[] { "Palmline-Launcher.exe=" + Exe(), "palmline.exe=" + Exe() });
            kind("Foxhound.exe=" + play, "Foxhound|play|Foxhound.exe --play|*", new[] { "victory.exe=" + Exe() });
            kind("OceanDrive.exe=" + play, "Ocean Drive|play|OceanDrive.exe --play|*", new[] { "victory.exe=" + Exe() });
            kind("VIctory-Bogdy-Launcher.exe=" + Exe(), "VIctory - Bogdy|play|VIctory-Bogdy-Launcher.exe --play|*v8", new string[0]);
            kind("revive.exe=" + Exe(), "ReVIve|play|revive.exe --play|*la\\ReVIve\\mods", new[] { "revive-runtime.exe=" + Exe() });
            string eh = Exe() + "enginehook", toml = "[paths]\ngame_dir = '" + title + "'\n";
            kind("enginehook.exe=" + eh, "EngineHook|play|cmd.exe /D /S /C \".\\enginehook.exe play -- -skipToIIS <nul >nul 2>nul\"|mods", new[] { "enginehook.toml=" + toml });
            kind("enginehook.exe=" + eh, "EngineHook|play|cmd.exe /D /S /C \".\\enginehook.exe play <nul >nul 2>nul\"|mods", new[] { "enginehook.toml=" + toml, "data\\settings\\enginehook-settings.txt=skip_intro=1\r\nskip_intro=0\r\n" });
            kind("enginehook.exe=" + eh, "EngineHook|play|cmd.exe /D /S /C \".\\enginehook.exe play -- -skipToIIS <nul >nul 2>nul\"|mods", new[] { @"game\game_scarlett_master.exe=x" });
            kind("enginehook.exe=" + eh, "EngineHook|play|! doesn’t know where your game is|mods", new string[0]);
            kind(@"bin\cnf.exe=" + Exe(), "CNF 2.0|play|launch.cmd |mods", new[] { "launch.cmd=x", "configure.cmd=x", @"bin\SDL3.dll=x" });
            kind(@"bin\cnf.exe=" + Exe(), "CNF 2.0|||mods", new[] { "readme.txt=x" });
            kind("COPYRIGHT-GIMZZY.txt=x", "GIMZZY|play|Gimzzy Launcher.exe --quick|mods", new[] { @"bin\larp.exe=" + Exe(), "Gimzzy Launcher.exe=" + Exe() });
            kind("OceanDrive-AMD.exe=" + play, "Ocean Drive|play|OceanDrive-AMD.exe --play|*", new[] { "victory.exe=" + Exe() });
            kind("start-kestrel-next.cmd=x", "Kestrel Next|play|start-kestrel-next.cmd |*la\\kestrel-next\\mods", new[] { @"bin\kestrel-next.exe=" + Exe() });
            kind("JustCity.exe=" + Exe("justcity-settings.txt", "DARNER_GAME_DIR"), "JustCity|play|JustCity.exe play|", new[] { "oyun-yolu.txt=" + dir });
            kind("darner-0.4.exe=" + Exe("DARNER_GAME_DIR"), "Darner|play|darner-0.4.exe |*", new string[0]);
            kind("leila-1.2.exe=" + Exe("dev.tshado.leila"), "Leila|launcher||*la\\Leila\\mods", new string[0]);
            kind("leila.exe=" + Exe("dev.tshado.leila", "--play"), "Leila|play|leila.exe --play|*la\\Leila\\mods", new string[0]);
            kind("mandy-launcher.exe=" + Exe(), "Mandy|launcher||*la\\leonida\\mods", new[] { "leonida.exe=" + Exe() });
            kind("VesperLauncher.exe=" + Exe(), "Vesper|launcher||", new string[0]);
            kind("OldWolf.exe=" + Exe(), "Old Wolf|launcher||", new[] { "victory.exe=" + Exe() });
            kind("VIvidia-Launcher.exe=" + Exe(), "VIvidia|launcher||", new[] { "victory.exe=" + Exe() });
            kind("victory.exe=" + Exe("ReVIctoryLauncher"), "ReVIctory|launcher||", new string[0]);
            kind("victory.exe=" + Exe("victory-settings.txt"), "VIctory-NVIDIA|play|! looks for your game in its own folder|*", new string[0]);

            kind("larp-launcher.exe=" + Exe("org.battlemage.unified"), "Battlemage Unified|launcher||", new[] { @"bin\larp.exe=" + Exe() });
            kind("LarpSandwich.exe=" + Exe(), "LarpSandwich|launcher||", new[] { @"bin\larp.exe=" + Exe() });
            kind("LarpSandwich.exe=" + Exe(), "LarpSandwich Native|play|START.cmd |", new[] { "START.cmd=x", "SETUP.cmd=x", @"bin\larp.exe=" + Exe(), "game-dir.txt=" + dir });
            kind("LarpSandwich.exe=" + Exe(), "LarpSandwich Native|play|! isn’t set up yet|", new[] { "START.cmd=x", "SETUP.cmd=x" });
            kind("beer-launcher.exe=" + Exe(), "Beer|launcher||", new[] { @"bin\beer.exe=" + Exe() });
            kind("Anachronic.exe=" + Exe(), "Anachronic|play|Anachronic.exe --play|", new[] { "vodka.exe=" + Exe() });
            kind("LimberDev-launcher.exe=" + Exe(), "LimberDev|play|LimberDev-launcher.exe --play|", new[] { "LimberDev.exe=" + Exe() });
            kind("HyperportLauncher.exe=" + Exe(), "Hyperport|launcher||", new[] { "Hyperport.exe=" + Exe() });
            kind("sixmoon.exe=" + Exe(), "sixmoon|play|sixmoon.exe play|", new[] { "recomplauncher.json={}" });
            kind("Warm-Shaders.cmd=x", "VIctory Hydra|play|Play-VIctory.cmd |", new[] { "README-INSTALL.txt=Victory Hydra 3.0\r\n", "Play-VIctory.cmd=x", "victory.exe=" + Exe() });
            kind("Play-V7.cmd=x", "HITMAN V7|play|Play-V7.cmd fg nowarmup nopanel|", new[] { "Launcher-V7.cmd=x" });
            kind("Play-Longroad.cmd=x", "longroad|launcher||", new[] { "Launcher.cmd=x" });
            kind("Play-4GB-VRAM.cmd=x", "VIctory-LITE|play|Play-4GB-VRAM.cmd |", new[] { @"target\release\victory.exe=" + Exe() });
            kind("whiplash.ini=x", "Whiplash|play|play-series-x.cmd |", new[] { @"bin\whiplash-nvidia.exe=" + Exe(), "play-series-x.cmd=x", "play-series-s.cmd=x", "game-path.txt=" + dir });
            kind("RAZDA4A XEN.bat=x", "RAZDA4A-XEN|play|RAZDA4A XEN.bat --no-gui|", new[] { "RAZDA4A_XEN.exe=" + Exe() });
            kind("jaxe.ps1=# jaxe launcher (NVIDIA)", "JAXE|launcher||", new[] { "jaxe Launcher.cmd=x" });
            put(@"ra\HITMAN-X\launcher.json", "{\"fg\":true,\"preload\":false}");
            put(@"la\sixmoon2\game-path.txt", game);
            put(@"la\sixmoon2\build.txt", "amd");
            foreach (string f in new[] { "sixmoon.exe", "sixmoon-amd.exe", "sixmoon-intel.exe" })
                put(@"six\bin\" + f, Exe());
            var six = builds.At(Path.Combine(at, @"six\bin\sixmoon.exe"));
            Is(six.Root == Path.Combine(at, "six") && six.Play(false).Args == "play \"" + game + "\"" && six.Play(false).File.EndsWith("sixmoon-amd.exe"), "sixmoon's program is the one picked in it");
            // What EngineHook and CNF 2.0 need besides.
            put(@"eh\enginehook.exe", Exe());
            put(@"eh\enginehook.toml", "[paths]\ngame_dir = '" + title + "'\ndata_dir = 'far'\n");
            put(@"eh\far\settings\enginehook-settings.txt", "# ENGINEHOOK_FULLSCREEN=0\nENGINEHOOK_FULLSCREEN=1\n");
            var hooked = builds.At(Path.Combine(at, @"eh\enginehook.exe"));
            var begun = hooked.Play(false);
            Is(begun.Env["ENGINEHOOK_FULLSCREEN"] == "1" && begun.Script && begun.Logs == Path.Combine(at, @"eh\far\logs") && hooked.Saves == Path.Combine(at, @"eh\far\saves") && hooked.Title() == title && hooked.Tells,
               "EngineHook starts full screen when that's chosen, and its data can be elsewhere");
            put(@"cf\bin\cnf.exe", Exe());
            put(@"cf\launch.cmd", "x");
            put(@"cf\configure.cmd", "x");
            var cnf = builds.At(Path.Combine(at, @"cf\bin\cnf.exe"));
            Is(cnf.Play(false).Asks && cnf.Title() == null && cnf.Setup == Path.Combine(at, @"cf\configure.cmd") && cnf.Tells, "CNF 2.0 asks for the game itself the first time");
            put(@"la\cnf\game.txt", game + "\r\n");
            Is(cnf.Play(false) != null && cnf.Title() == title, "CNF 2.0 knows the game it was given");
            put(@"la\cnf\game.txt", @"Z:\gone\x.exe");
            string gone = null;
            try { cnf.Play(false); } catch (InvalidDataException e) { gone = e.Message; }
            Is(gone != null && gone.Contains("doesn’t find your game"), "CNF 2.0: a game that's gone is said");
            File.Delete(Path.Combine(at, @"la\cnf\game.txt"));
            put(@"cf\series-x.cmd", "x");
            Is(builds.At(Path.Combine(at, @"cf\bin\cnf.exe")) == null, "an older launcher with a cnf.exe isn't CNF 2.0");

            // Ocean Drive has one program for each make of card.
            foreach (string f in new[] { "OceanDrive.exe", "OceanDrive-AMD.exe", "victory.exe" })
                put(@"od\" + f, play);
            var cards = Builds.Cards;
            foreach (var pair in new[] { new[] { "1002", "OceanDrive-AMD.exe" }, new[] { "10DE", "OceanDrive.exe" }, new[] { "1002 10DE", "OceanDrive.exe" }, new[] { "8086", "OceanDrive.exe" } })
            {
                Builds.Cards = () => new HashSet<string>(pair[0].Split(' '));
                var drive = new[] { "OceanDrive.exe", "OceanDrive-AMD.exe", "victory.exe" }.Select(f => builds.At(Path.Combine(at, @"od\" + f))).ToList();
                Is(drive.All(d => d.Key == Path.Combine(at, @"od\OceanDrive.exe") && Path.GetFileName(d.Play(false).File) == pair[1] && d.Program == d.Play(false).File), "Ocean Drive on a PC with " + pair[0]);
            }
            Builds.Cards = cards;
            put(@"ra\app.skuza.vodka\launcher-config.json", "{\"paths\":{\"cacheDir\":\"" + Path.Combine(at, "cache far").Replace("\\", "\\\\") + "\"}}");
            put(@"cache far\native\1\larp.exe", Exe());
            put(@"vn\vodka-continued-launcher.exe", Exe());
            put(@"vn\vodka-continued.exe", Exe());
            Is(builds.At(Path.Combine(at, @"vn\vodka-continued.exe")).Games().Contains(Path.Combine(at, @"cache far\native\1\larp.exe")), "Vodka Continued's native game, in the cache its settings name");
            File.Delete(Path.Combine(at, @"ra\app.skuza.vodka\launcher-config.json"));
            put(@"hu\PLAY.cmd", "x");
            foreach (string f in new[] { "shadermaker.exe", "hustler.exe", "larp.exe" })
                put(@"hu\bin\" + f, Exe());
            Is(new[] { "shadermaker.exe", "larp.exe" }.All(f => builds.At(Path.Combine(at, @"hu\bin\" + f)).Name == "Hustler"), "Hustler, from any of its files");

            // The games of builds with two engines, which tell when it runs.
            foreach (string f in new[] { @"su\Suspect-Launcher.exe", @"cl\Clancy Launcher.exe", @"cl\bin\clancy.exe", @"cl\bin\native\clancy-game.exe", @"sh\Shadder.exe", @"sh\engine\shadder-native.exe", @"sh\engine\shadder-classic.exe",
                                         @"sh\engine\native\tequila.exe", @"la\Suspect\native\native\suspect-native.exe", @"la\Suspect\native\native\suspect-native-maker.exe", @"ma\mandy-launcher.exe", @"ma\leonida.exe", @"ma\native\apps\leonida-native-game.exe",
                                         @"co\coroq-desktop.exe", @"co\native\coroq-engine.exe", @"co\native\coroq-engine-znver5.exe" })
                put(f, Exe());
            foreach (var pair in new[] { new[] { @"su\Suspect-Launcher.exe", @"la\Suspect\versions\1\suspect-classic.exe", @"la\Suspect\native\native\suspect-native.exe" }, new[] { @"cl\Clancy Launcher.exe", @"cl\bin\clancy.exe", @"cl\bin\native\clancy-game.exe" },
                                         new[] { @"sh\Shadder.exe", @"sh\engine\shadder-classic.exe", @"sh\engine\native\tequila.exe" }, new[] { @"ma\mandy-launcher.exe", @"ma\leonida.exe", @"ma\native\apps\leonida-native-game.exe" },
                                         new[] { @"co\coroq-desktop.exe", @"co\native\coroq-engine.exe", @"co\native\coroq-engine-znver5.exe" } })
            {
                var games = builds.At(Path.Combine(at, pair[0])).Games().Where(File.Exists).OrderBy(g => g, Files.CI).ToArray();
                Is(games.SequenceEqual(pair.Skip(1).Select(f => Path.Combine(at, f)).OrderBy(g => g, Files.CI), Files.CI), pair[0] + ": both of its engines are known: " + String.Join(", ", games));
            }
            Is(builds.At(Path.Combine(at, @"sh\engine\native\tequila.exe")).Name == "SHADDER", "the tequila.exe of SHADDER Native isn't Tequila");

            var wrong = new List<string>();
            int n = 0;
            foreach (var k in all)
            {
                string folder = @"a b\stuff " + ++n, first = null;
                foreach (string f in new[] { k.Item1 }.Concat(k.Item2))
                {
                    string name = f.Substring(0, f.IndexOf('='));
                    first = first ?? name;
                    put(folder + "\\" + name, f.Substring(name.Length + 1));
                }
                string home = Path.Combine(at, folder);
                var b = builds.At(Path.Combine(home, first));
                var want = k.Item3.Split('|');
                if (b == null)
                {
                    wrong.Add(want[0] + ": not recognised");
                    continue;
                }
                string start = "";
                try
                {
                    var run = b.Play == null ? null : b.Play(false);
                    if (run != null)
                    {
                        start = Path.GetFileName(run.File) + " " + run.Args.Replace("-NoProfile -ExecutionPolicy Bypass -File ", "").Replace("\"" + Path.Combine(home, "bin") + "\\", "").Replace("\"" + home + "\\", "").Replace(".ps1\"", ".ps1");
                        if (run.Folder != b.Root || !File.Exists(run.File))
                            wrong.Add(want[0] + ": starts in " + run.Folder);
                    }
                }
                catch (Exception e)
                {
                    start = "!" + e.Message;
                }
                string mods = b.On == null ? "" : b.On.Mods.StartsWith(home) ? b.On.Mods.Substring(home.Length + 1) : b.On.Mods;
                bool right = b.Name == want[0] && b.How == want[1] && (want[2].StartsWith("!") ? start.StartsWith("!") && start.Contains(want[2].Substring(1).Trim()) : start == want[2]) &&
                             (want[3].StartsWith("*") ? mods != "" && mods.Contains(want[3].Substring(1)) : mods == want[3]) && (b.How != "launcher" || File.Exists(b.Program));
                if (!right)
                    wrong.Add(k.Item3 + "\n   is " + String.Join("|", b.Name, b.How, start, mods));
                Is(b.Root == home, want[0] + ": its folder is " + b.Root);
            }
            Is(wrong.Count == 0, "every build is known by its files:\n" + String.Join("\n", wrong));
            foreach (string f in new[] { @"x1\larp.exe", @"x2\victory.exe", @"x3\darner.exe", @"x4\leila.exe", @"x5\Nerr.exe", @"x6\Mandy.exe", @"x7\GameSetup.exe", @"x8\kovak-launcher.exe", @"x9\Clancy Launcher.exe" })
            {
                put(f, Exe());
                Is(builds.At(Path.Combine(at, f)) == null, "a program that only has the name is no build: " + f);
            }
        }

        // The launchers whose mods are in AppData, or beside their program: one entry for each, whichever folder it's in.
        static void Homes()
        {
            const string old = "KEROSENE-VERSION:0.14.0-alpha:";
            var pc = new Pc("homes");
            pc.Put(@"la\clancy\mods\Kerosene.asi", old);
            pc.Put(@"la\Suspect\launcher\config.json", "{\"engine\":\"native\"}");
            pc.Put(@"Games\c\Clancy Launcher.exe", Exe());
            pc.Put(@"Games\c\bin\clancy.exe", Exe());
            pc.Put(@"Games\c\mods\Kerosene.asi", old);
            pc.Put(@"Games\s\Suspect-Launcher (1).exe", Exe());
            pc.Put(@"Games\k\kovak-launcher.exe", Exe());
            pc.Put(@"Games\k\kovak.exe", Exe("xinput1_4.dll", "xgameruntime"));
            pc.Ask("search");
            pc = new Pc(pc);
            Is(pc.Emulators.Length == 3, "each is there once: " + String.Join(", ", pc.Emulators.Select(e => e["name"] + " " + e["mods"])));
            Func<string, Dictionary<string, object>> one = name => pc.Emulators.Single(e => (string)e["name"] == name);
            Is(((string)one("Clancy")["mods"]).EndsWith(@"Games\c\mods") && (string)one("Clancy")["state"] == "update", "the copy it starts first is the one that's looked after");
            Is((string)one("Suspect")["key"] == "F6" && (string)one("Suspect")["play"] == "play" && (string)one("Suspect")["state"] == "none", "the key is the one of the engine that's chosen");
            var kovak = one("Project Kovak");
            Is((string)kovak["key"] == "" && (string)kovak["state"] == "none" && ((string)kovak["mods"]).EndsWith(@"Games\k\mods"), "one Kerosene doesn't know by name can have it too");
            if (Release.Compare(Release.Bundled, Release.MoreLaunchers) < 0)
                Is(pc.Refused("review", "{\"mode\":\"install\",\"targets\":[" + one("Suspect")["id"] + "]}").Contains("needs Kerosene 0.15.5"), "an older Kerosene isn't put in one it doesn't know");
            pc.Do("install", "", kovak["id"].ToString());
            pc = new Pc(pc);
            Is((string)one("Project Kovak")["state"] == "ready" && File.Exists(Path.Combine(pc.At, @"Games\k\xinput1_4.dll")), "it goes in, with its loader");
            pc.Do("remove", "", one("Project Kovak")["id"].ToString());
            Is((string)one("Project Kovak")["state"] == "none" && !File.Exists(Path.Combine(pc.At, @"Games\k\xinput1_4.dll")), "and out again");
            // EngineHook and CNF 2.0 wait for a newer Kerosene, and can be played without.
            foreach (var pair in new[] { new[] { "EngineHook", @"h\enginehook.exe" }, new[] { "CNF 2.0", @"n\bin\cnf.exe" } })
            {
                string there = pc.Put(@"Games\" + pair[1], Exe());
                pc.Put(@"Games\n\launch.cmd", "x");
                pc.Ask("search", "{\"again\":true}");
                pc.Take(pc.Ask("scan"));
                var e = one(pair[0]);
                string before = pc.Snap();
                if (Release.Compare(Release.Bundled, Release.NewestLaunchers) < 0)
                    Is((string)e["state"] == "no" && (string)e["needs"] == "0.15.7" && ((string)e["why"]).Contains(pair[0] + " needs Kerosene 0.15.7 or newer") && (string)e["play"] == "play" && (string)e["mods"] != "" &&
                           pc.Refused("review", "{\"mode\":\"install\",\"targets\":[" + e["id"] + "]}").Contains("needs Kerosene 0.15.7") && pc.Snap() == before, pair[0] + " waits for the Kerosene that knows it");
                else
                    Is((string)e["state"] == "none" && e["needs"] == null, pair[0] + " can have it");
                // One put in by hand.
                string asi = pc.Put(@"Games\" + pair[1].Split('\\')[0] + @"\mods\Kerosene.asi", "KEROSENE-VERSION:0.15.5-alpha:");
                pc.Take(pc.Ask("scan"));
                e = one(pair[0]);
                if (Release.Compare(Release.Bundled, Release.NewestLaunchers) < 0)
                    Is((string)e["state"] == "held" && (string)e["needs"] == "0.15.7" && pc.Ask("review", "{\"mode\":\"remove\",\"targets\":[" + e["id"] + "]}")["plan"] != null, pair[0] + ": one that's too old isn't offered an update, and can go");
                else
                    Is((string)e["state"] == "update", pair[0] + ": an older one is updated");
                File.Delete(asi);
                File.Delete(there);
                pc.Take(pc.Ask("scan"));
            }
            // Picked by the player, with no launcher the app knows.
            pc.Put(@"Far\x\some.exe", Exe("xinput1_4.dll", "xgameruntime"));
            Is(((object[])pc.Bridge.Add(Path.Combine(pc.At, @"Far\x"))).Length == 1, "a folder with any other one can be added");
            pc = new Pc(pc);
            Is(pc.Emulators.Length == 4 && (string)one("some")["state"] == "none", "and is still there the next time");
        }

        // Builds nobody told the app about, that move, share a name, or have no launcher it knows.
        static void Finding()
        {
            var pc = new Pc("finding");
            Func<string, Dictionary<string, object>[]> search = more =>
            {
                var a = pc.Bridge.Answer("search", new Dictionary<string, object> { { "again", more != "" } }, "") as object[];
                if (a == null)
                    return null;
                pc.Take(pc.Ask("scan"));
                return pc.Emulators;
            };
            Action<string> vodka = at =>
            {
                pc.Put(at + @"\vodka.exe", Exe());
                pc.Put(at + @"\vodka-launcher.exe", Exe("create_desktop_shortcut"));
            };
            vodka(@"Games\one\two\three\my stuff");
            pc.Put(@"Games\zip\kovak-launcher.exe", Exe());
            pc.Put(@"Games\zip\kovak.exe", Exe());
            pc.Put(@"Games\page\Coroq\coroq-desktop.exe", "<html>");
            var l = search("");
            Is(l.Length == 2 && l.Count(e => (string)e["name"] == "VODKA" && (string)e["play"] == "play") == 1, "builds are found anywhere, and only real programs: " + String.Join(", ", l.Select(e => e["name"])));
            var kovak = l.Single(e => (string)e["name"] == "Project Kovak");
            Is((string)kovak["state"] == "no" && pc.Refused("review", "{\"mode\":\"install\",\"targets\":[" + kovak["id"] + "]}").Contains("doesn’t support"), "Kerosene isn’t put in a build it isn’t made for");
            Is(search("") == null, "the drives aren't searched every time");

            // A new start has them at once. A moved one is looked for.
            pc = new Pc(pc);
            Is(pc.Emulators.Length == 2 && search("") == null, "they're remembered");
            string from = Path.Combine(pc.At, @"Games\one\two\three\my stuff"), to = Path.Combine(pc.At, @"Games\moved");
            Directory.Move(from, to);
            pc = new Pc(pc);
            Is(pc.Emulators.Length == 1 && search("").Length == 2 && pc.Emulators.Any(e => (string)e["root"] == to), "a moved build is found again");

            // Two of the same.
            vodka(@"Games\second");
            Is(search("again").Count(e => (string)e["name"] == "VODKA") == 2, "two of the same build are two");

            // One the app doesn't know how to start, on another drive.
            pc.Put(@"Elsewhere\old\vodka.exe", Exe());
            string start = pc.Put(@"Elsewhere\begin.cmd", "x");
            var added = (object[])pc.Bridge.Add(Path.Combine(pc.At, "Elsewhere"));
            Is(added.Length == 1, "a folder the player picks is looked through: " + added.Length);
            pc = new Pc(pc);
            var old = pc.Emulators.Single(e => ((string)e["root"]).EndsWith("old"));
            Is((string)old["play"] == "" && pc.Emulators.Length == 4, "it's still there the next time, and hides no other");
            // Something has the app's list open just then, as antivirus does.
            var held = File.Open(Path.Combine(pc.Found.Home, "builds.json"), FileMode.Open, FileAccess.Read, FileShare.Read);
            System.Threading.Tasks.Task.Delay(300).ContinueWith(t => held.Dispose());
            pc.Bridge.Choose(new Dictionary<string, object> { { "target", old["id"] } }, start);
            pc = new Pc(pc);
            Is((string)pc.Emulators.Single(e => ((string)e["root"]).EndsWith("old"))["play"] == "launcher", "a program the player chose is remembered");

            // Several that load from one folder.
            foreach (string f in new[] { "Foxhound", "OceanDrive" })
            {
                pc.Put(@"Games\" + f + "\\" + f + ".exe", Exe("--play"));
                pc.Put(@"Games\" + f + @"\victory.exe", Exe());
            }
            search("again");
            var both = pc.Emulators.Where(e => (string)e["name"] == "Foxhound" || (string)e["name"] == "Ocean Drive").ToArray();
            Is(both.Length == 2 && (string)both[0]["mods"] == (string)both[1]["mods"], "two builds, one mods folder");
            pc.Do("install", "", both[0]["id"] + "," + both[1]["id"]);
            Is(pc.Emulators.Count(e => (string)e["state"] == "ready") == 2, "Kerosene goes in once, for both");

            // The ones XSEmu keeps are started by XSEmu.
            pc.Put(@"Games\XSEmu\runners\a\Clancy Launcher.exe", Exe());
            pc.Put(@"Games\XSEmu\runners\a\bin\clancy.exe", Exe());
            string hub = pc.Put(@"Games\XSEmuLauncher\bin\XSEmuLauncher.exe", Exe());
            search("again");
            pc = new Pc(pc);
            Is(pc.Emulators.Length == 7 && pc.Hub() == hub, "XSEmu's launcher is remembered too");
        }
    }
}
