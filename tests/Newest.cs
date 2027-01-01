using System;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // EngineHook and CNF 2.0, which Kerosene 0.15.7 added, and the launchers that changed their folders since 0.15.5. The same
    // cases as Kerosene's own tests/installer/launchers_test.py.
    static partial class Tests
    {
        const string Old = "KEROSENE-VERSION:0.14.0-alpha:";

        static void CheckHooked(Release next, Release old)
        {
            const string at = @"Games\E ^&(x)\";
            var pc = new Pc("hooked");
            pc.Put(at + "enginehook.exe");
            pc.Put(at + "enginehook.toml", "[paths]\r\ngame_dir = 'C:\\Games\\It'\r\n");
            pc.Put(at + @"data\settings\enginehook-settings.txt", "skip_intro=1\r\n");
            string folder = pc.At(at.TrimEnd('\\'));
            var t = Only(pc, "EngineHook");
            Is(t.Root == folder && t.Mods == folder + @"\mods" && t.Loader == null && t.Key == "F4" && t.Family == "larp" && t.Data == folder + @"\data", "EngineHook: found by its program");
            Directory.CreateDirectory(folder + @"\mods");
            Directory.CreateDirectory(folder + @"\data\mods");
            Is(new[] { "", @"\enginehook.exe", @"\mods", @"\data", @"\data\mods" }.All(f => pc.Found.Identify(folder + f).Mods == t.Mods), "EngineHook: any of its folders will do");
            string before = pc.State();
            Block(() => pc.Do(old, Mode.Install, t), "EngineHook: a Kerosene without support for it is refused");
            Is(pc.State() == before, "EngineHook: a refusal changes nothing");
            // ViceHook's loader from a try as if it were LARP, copies where EngineHook doesn't look, and one it switched off.
            File.WriteAllBytes(pc.Put(at + "xinput1_4.dll"), old.Payload("larp").Loader);
            pc.Put(at + @"data\mods\Kerosene.asi", Old);
            pc.Put(at + @"data\mods\ViceHook.dll", "x");
            pc.Put(at + @"data\mods\theirs.rpf", "x");
            pc.Put(at + @"mods\Kerosene.asi.disabled", Old);
            pc.Put(at + @"mods\other.asi.disabled", "x");
            var p = pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && !pc.Has(at + "xinput1_4.dll") && !pc.Has(at + @"data\mods\Kerosene.asi") && !pc.Has(at + @"data\mods\ViceHook.dll") && pc.Has(at + @"data\mods\theirs.rpf") &&
                   !pc.Has(at + @"mods\Kerosene.asi.disabled") && pc.Has(at + @"mods\other.asi.disabled"), "EngineHook: in mods, without a loader, and nothing where it doesn't belong");
            Is(Says(p, "After a game that crashed") && !Says(p, "One more step"), "EngineHook: what a crash does is said");
            Twice(pc, next, t, "EngineHook|any|" + folder + "|" + t.Mods);
            pc.Put(at + @"data\mods\.enginehook\held-off", "");
            Is(Says(pc.Do(next, Mode.Install, t), "One more step: EngineHook keeps all mods off now"), "EngineHook: mods that are held off are said");
            pc.Put(at + @"mods\Kerosene\settings.ini", "mine");
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && !File.Exists(t.Hook) && pc.Text(at + @"mods\Kerosene\settings.ini") == "mine" && pc.Has(at + @"mods\other.asi.disabled") && pc.Records == "", "EngineHook: uninstalled, and the settings stay");
            // Someone else's file of that name stays.
            pc.Put(at + "xinput1_4.dll", "VISE");
            pc.Do(next, Mode.Install, t);
            Is(pc.Text(at + "xinput1_4.dll") == "VISE", "EngineHook: someone else's loader stays");

            // Its game has to be closed, but its own window can stay open.
            var playing = Target.Playing;
            string asked = null, says = null;
            Target.Playing = program => { asked = program; return true; };
            try
            {
                pc.Do(next, Mode.Repair, t);
            }
            catch (IOException e)
            {
                says = e.Message;
            }
            Target.Playing = playing;
            Is(asked == folder + @"\enginehook.exe" && says != null && says.Contains("Close the game on EngineHook"), "EngineHook: not while its game runs");
            Is(new[] { "\"D:\\a b\\enginehook.exe\" play", @"D:\a\EngineHook.exe  play game.exe -- -skipToIIS", @".\enginehook.exe play" }.All(Commands.Plays) &&
                   !new[] { "\"D:\\play\\enginehook.exe\"", "enginehook.exe benchmark", "enginehook.exe replay", "", null }.Any(Commands.Plays), "EngineHook: only \"play\" is the game");

            // Data somewhere else.
            pc = new Pc("hooked-data");
            pc.Put(@"Games\E\enginehook.exe");
            pc.Put(@"Games\E\enginehook.toml", "[paths]\ndata_dir = '" + pc.At("far") + "'\n");
            pc.Put(@"far\mods\.enginehook\held-off", "");
            Is(Says(pc.Do(next, Mode.Install, Only(pc, "EngineHook")), "One more step"), "EngineHook: the data folder its settings name");
            pc.Env["ENGINEHOOK_HOME"] = pc.At("farther");
            Is(Only(pc, "EngineHook").Data == pc.At("farther"), "EngineHook: the data folder Windows names");

            // With another emulator's program there it's that one, unless enginehook.exe is picked.
            foreach (string[] other in new[] { new[] { "darner.exe", "Darner" }, new[] { "vodka.exe", "VODKA" }, new[] { @"bin\larp.exe", "LARP" }, new[] { "OceanDrive.exe", "VIctory / foxhound / Ocean Drive" } })
            {
                pc = new Pc("hooked-" + other[1].Substring(0, 3));
                pc.Put(@"Games\M\enginehook.exe");
                pc.Put(@"Games\M\" + other[0]);
                Is(pc.Found.Identify(pc.At(@"Games\M")).Name == other[1] && pc.Found.Identify(pc.At(@"Games\M\" + other[0])).Name == other[1] && pc.Found.Identify(pc.At(@"Games\M\enginehook.exe")).Name == "EngineHook",
                   "EngineHook: a folder with " + other[0] + " too");
            }
        }

        static void CheckCnf(Release next, Release old)
        {
            const string at = @"Games\C ^&(x)\";
            Action<Pc, string> make = (made, to) =>
            {
                foreach (string f in new[] { "launch.cmd", "configure.cmd", @"bin\cnf.exe", @"logs\cnf-1.log" })
                    made.Put(to + f);
                made.Put(to + @"bin\SDL3.dll", "its own");
            };
            var pc = new Pc("cnf");
            make(pc, at);
            string folder = pc.At(at.TrimEnd('\\'));
            var t = Only(pc, "CNF 2.0");
            Is(t.Root == folder && t.Mods == folder + @"\mods" && t.Loader == folder + @"\bin\xinput1_4.dll" && t.Key == "F7" && t.Family == "larp" && !t.Strange, "CNF 2.0: found by its program");
            Is(new[] { "", @"\bin", @"\bin\cnf.exe", @"\launch.cmd" }.All(f => pc.Found.Identify(folder + f).Mods == t.Mods), "CNF 2.0: any of its folders or files will do");
            string before = pc.State();
            Block(() => pc.Do(old, Mode.Install, t), "CNF 2.0: a Kerosene without support for it is refused");
            Is(pc.State() == before, "CNF 2.0: a refusal changes nothing");
            pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && Files.Digest(t.Loader) == Files.Hash(next.Payload("larp").Loader) && pc.Text(at + @"bin\SDL3.dll") == "its own", "CNF 2.0: in mods, with the loader in bin, and its own SDL3 stays");
            Is(pc.Found.Identify(folder + @"\mods").Mods == t.Mods, "CNF 2.0: its mods folder will do too");
            Twice(pc, next, t, "CNF|larp|" + folder + "|" + t.Mods);
            pc.Put(at + @"mods\Kerosene\settings.ini", "mine");
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && !File.Exists(t.Hook) && !File.Exists(t.Loader) && pc.Text(at + @"bin\SDL3.dll") == "its own" && pc.Text(at + @"mods\Kerosene\settings.ini") == "mine" && pc.Records == "", "CNF 2.0: uninstalled");
            var running = Target.Running;
            Target.Running = n => n == "cnf";
            string says = null;
            try
            {
                pc.Do(next, Mode.Install, t);
            }
            catch (IOException e)
            {
                says = e.Message;
            }
            Target.Running = running;
            Is(says != null && says.Contains("Close cnf"), "CNF 2.0: not while it runs");

            // One that this app 2.0.1 put in as an emulator it didn't know. It's updated in place.
            pc = new Pc("cnf-before");
            make(pc, @"Games\C\");
            pc.Put(@"Games\C\mods\Kerosene.asi", Old);
            File.WriteAllBytes(pc.Put(@"Games\C\bin\xinput1_4.dll"), old.Payload("larp").Loader);
            pc.Put(@"la\Kerosene\installs.txt", "cnf|larp|" + pc.At(@"Games\C\bin") + "|" + pc.At(@"Games\C\mods") + "\r\n");
            t = Only(pc, "CNF 2.0");
            Is(pc.Found.Find().Count == 1 && t.Version == "0.14.0-alpha", "CNF 2.0: one from before is there once");
            pc.Do(next, Mode.Update, t);
            Is(Whole(t, next) && pc.Records == "CNF|larp|" + t.Root + "|" + t.Mods + "\r\n", "CNF 2.0: and it's updated");
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && pc.Records == "", "CNF 2.0: and can go");

            // The mods folder that's there already, as the loader looks for it.
            pc = new Pc("cnf-places");
            make(pc, @"Games\A\");
            Directory.CreateDirectory(pc.At(@"Games\A\bin\mods"));
            Is(pc.Found.Identify(pc.At(@"Games\A")).Mods == pc.At(@"Games\A\bin\mods"), "CNF 2.0: the only mods folder is in bin");
            Directory.CreateDirectory(pc.At(@"Games\A\mods"));
            Is(pc.Found.Identify(pc.At(@"Games\A")).Mods == pc.At(@"Games\A\mods"), "CNF 2.0: with two, the one beside bin");
            pc.Put(@"Games\A\bin\mods\ViceHook.dll");
            Is(pc.Found.Identify(pc.At(@"Games\A")).Mods == pc.At(@"Games\A\bin\mods"), "CNF 2.0: unless ViceHook is in the other");
            pc.Put(@"Games\A\mods\ViceHook.dll");
            Is(pc.Found.Identify(pc.At(@"Games\A")).Mods == pc.At(@"Games\A\mods"), "CNF 2.0: the loader takes the one beside bin first");
            pc.Put(@"Games\F\flat\cnf.exe");
            t = pc.Found.Identify(pc.At(@"Games\F\flat"));
            Is(t.Mods == pc.At(@"Games\F\flat\mods") && t.Loader == pc.At(@"Games\F\flat\xinput1_4.dll"), "CNF 2.0: without a bin folder");
            pc.Put(@"Games\F\mods\ViceHook.dll");
            Is(pc.Found.Identify(pc.At(@"Games\F\flat")).Mods == pc.At(@"Games\F\mods"), "CNF 2.0: and with a ViceHook one folder up");

            // Others.
            pc = new Pc("cnf-others");
            make(pc, @"Games\O\");
            pc.Put(@"Games\O\series-x.cmd");
            Is(pc.Found.Identify(pc.At(@"Games\O")) == null && pc.Found.Identify(pc.At(@"Games\O\bin\cnf.exe")) == null, "an older launcher with a cnf.exe isn't CNF 2.0");
            make(pc, @"Games\L\");
            pc.Put(@"Games\L\bin\larp.exe");
            Is(pc.Found.Identify(pc.At(@"Games\L")).Name == "LARP" && pc.Found.Identify(pc.At(@"Games\L\bin\larp.exe")).Name == "LARP" && pc.Found.Identify(pc.At(@"Games\L\bin\cnf.exe")).Name == "CNF 2.0", "CNF 2.0: a folder with larp.exe too");
            pc.Put(@"la\cnf\game.txt", "C:\\x.exe");
            Is(!pc.Found.Find().Any(x => x.Root.StartsWith(pc.Local)), "CNF 2.0: its settings alone are no emulator");
            make(pc, @"la\cnf\");
            Is(pc.Found.Find().Any(x => x.Mods == pc.At(@"la\cnf\mods")), "CNF 2.0: where the Americas Launcher puts it");
        }

        // ReVIve and vcrr read other folders now, Coroq can be portable, and the Americas Launcher has a new folder for Tequila.
        static void CheckMoved(Release next)
        {
            var pc = new Pc("revive-old");
            string now = pc.At(@"la\ReVIve\mods"), was = pc.At(@"la\VictoryX\mods");
            pc.Put(@"Games\R\revive.exe");
            pc.Put(@"Games\R\revive-runtime.exe");
            pc.Put(@"la\VictoryX\mods\Kerosene.asi", Old);
            pc.Put(@"la\VictoryX\mods\Kerosene\settings.ini", "mine");
            var t = Only(pc, "ReVIve");
            Is(t.Mods == now && t.Version == "0.14.0-alpha" && t.Elsewhere, "ReVIve: a Kerosene in its older folder has to move");
            pc.Do(next, Mode.Update, t);
            Is(Whole(t, next) && Files.Text(t.Settings) == "mine" && Target.VersionIn(was) == next.Tag, "ReVIve: it's in the new folder with its settings, and the other copy is updated too");
            Twice(pc, next, t, "ReVIve|any|revive|" + now);
            Is(new[] { @"la\VictoryX", @"la\VictoryX\mods", @"la\ReVIve", @"la\ReVIve\mods" }.All(f => pc.Found.Identify(pc.At(f)).Mods == now), "ReVIve: any of its folders will do");
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && !File.Exists(was + @"\Kerosene.asi") && pc.Records == "", "ReVIve: uninstalled in both");

            // A version from before, by what it left behind: it gets one in both.
            pc = new Pc("revive-both");
            pc.Put(@"la\VictoryX\launcher.toml");
            t = Only(pc, "ReVIve");
            Is(Says(pc.Do(next, Mode.Install, t), "goes there too") && Whole(t, next) && Target.VersionIn(pc.At(@"la\VictoryX\mods")) == next.Tag, "ReVIve: with only its older folder, Kerosene goes in both");
            pc = new Pc("revive-new");
            pc.Put(@"la\VictoryX\launcher.toml");
            pc.Put(@"la\ReVIve\launcher.toml");
            pc.Do(next, Mode.Install, Only(pc, "ReVIve"));
            Is(!Directory.Exists(pc.At(@"la\VictoryX\mods")) && pc.Has(@"la\ReVIve\mods\Kerosene.asi"), "ReVIve: a new version only needs the new one");

            // Jrjy3's.
            pc = new Pc("revive-other");
            pc.Put(@"Games\J\ReVIve-Launcher.exe");
            pc.Put(@"Games\J\target\release\victory.exe");
            pc.Put(@"Games\J\target\release\ReVIve.exe");
            Directory.CreateDirectory(pc.At(@"la\ReVIve\data"));
            foreach (string f in new[] { "", @"\ReVIve-Launcher.exe", @"\target\release", @"\target\release\victory.exe", @"\target\release\ReVIve.exe" })
                Block(() => pc.Found.Identify(pc.At(@"Games\J") + f), "the other ReVIve is refused: " + f);
            Is(pc.Found.Find().Count == 0, "and isn't found by itself");
            pc.Put(@"Games\get\ReVIve-Launcher.exe");
            pc.Put(@"Games\get\darner.exe");
            Is(pc.Found.Identify(pc.At(@"Games\get")).Name == "Darner", "its launcher among other downloads is in nobody's way");

            // vcrr: the one in AppData moves into vcrr's own folder.
            pc = new Pc("vcrr-moved");
            pc.Put(@"Games\V\vcrr-launcher.exe");
            pc.Put(@"Games\V\bin\vcrr-game.exe");
            pc.Put(@"la\vcrr\mods\Kerosene.asi", Old);
            pc.Put(@"la\vcrr\mods\Kerosene\settings.ini", "mine");
            pc.Put(@"la\Kerosene\installs.txt", "vcrr|any|vcrr|" + pc.At(@"la\vcrr\mods") + "\r\n");
            t = pc.Found.Identify(pc.At(@"Games\V"));
            Is(t.Mods == pc.At(@"Games\V\mods") && t.Elsewhere && t.Programs.Contains("vcrr-game"), "vcrr: its native version doesn't read the one in AppData");
            pc.Do(next, Mode.Update, t);
            Is(Whole(t, next) && Files.Text(t.Settings) == "mine" && Target.VersionIn(pc.At(@"la\vcrr\mods")) == next.Tag && pc.Records.Contains("vcrr|any|" + pc.At(@"Games\V") + "|" + t.Mods + "\r\n") &&
                   pc.Records.Contains("vcrr|any|vcrr|" + pc.At(@"la\vcrr\mods") + "\r\n"), "vcrr: it's in vcrr's own folder now, and the other stays as new");

            // Kestrel Next.
            pc = new Pc("kestrel-native");
            foreach (string f in new[] { "start-kestrel-next.cmd", "start-kestrel-classic.cmd", @"bin\kestrel-next.exe", @"native\bin\Kestrel-Native.exe" })
                pc.Put(@"Games\K\" + f);
            t = pc.Found.Identify(pc.At(@"Games\K\start-kestrel-classic.cmd"));
            Is(t.Name == "Kestrel Next" && t.Programs.Contains("Kestrel-Native") && Says(pc.Do(next, Mode.Install, t), "start-kestrel-classic.cmd"), "Kestrel Next: its native version keeps mods off, and that's said");

            // Coroq with everything beside its program.
            pc = new Pc("coroq-portable");
            foreach (string f in new[] { "Coroq.exe", "coroq-desktop.exe", @"native\coroq-engine.exe" })
                pc.Put(@"Games\Q\" + f);
            const string set = @"Games\Q\portable\Roaming\Coroq\settings";
            Directory.CreateDirectory(pc.At(@"Games\Q\portable"));
            string own = pc.At(@"Games\Q\portable\Local\Coroq\kerosene");
            Is(pc.Found.Identify(pc.At(@"Games\Q")).Mods == own, "Coroq: an empty folder called portable makes it portable");
            pc.Put(set, Coroqs);
            pc.Put(@"ra\Coroq\settings", Coroqs);
            Is(new[] { "", @"\Coroq.exe", @"\coroq-desktop.exe", @"\native\coroq-engine.exe" }.All(f => pc.Found.Identify(pc.At(@"Games\Q") + f).Mods == own), "Coroq: portable, from any of its files");
            Is(pc.Found.Find().Count(x => x.Name == "Coroq") == 2, "Coroq: and the one in AppData is another");
            t = pc.Found.Identify(pc.At(@"Games\Q"));
            pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && Launchers.CoroqHooks(pc.At(set)).Single() == t.Hook && pc.Text(@"ra\Coroq\settings") == Coroqs, "Coroq: portable, its own settings start it");
            Twice(pc, next, t, "Coroq|any|" + pc.At(@"Games\Q") + "|" + own);
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && pc.Text(set) == Coroqs && pc.Records == "", "Coroq: portable, uninstalled");
            pc.Env["COROQ_PORTABLE"] = "0";
            Is(pc.Found.Identify(pc.At(@"Games\Q")).Mods == pc.At(@"la\Coroq\kerosene"), "Coroq: Windows can turn portable off");
            pc.Env.Clear();
            pc.Put(@"Games\P\Coroq.exe");
            pc.Put(@"Games\P\portable\readme.txt");
            Is(pc.Found.Identify(pc.At(@"Games\P")).Mods == pc.At(@"la\Coroq\kerosene"), "Coroq: a folder of that name with something else in it");

            // Tequila where the Americas Launcher puts it now, and a copy that was switched off in a launcher of VODKA's kind.
            pc = new Pc("tequila-n");
            pc.Put(@"la\tequila-n\tequila.exe");
            pc.Put(@"la\tequila-n\mods\Kerosene.asi.disabled", Old);
            pc.Put(@"la\tequila-n\mods\other.asi.disabled");
            t = Only(pc, "Tequila");
            pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && !pc.Has(@"la\tequila-n\mods\Kerosene.asi.disabled") && pc.Has(@"la\tequila-n\mods\other.asi.disabled"), "Tequila: found in its new folder, and a switched-off copy goes");
        }
    }
}
