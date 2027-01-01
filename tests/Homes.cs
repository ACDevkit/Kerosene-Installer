using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // The launchers Kerosene 0.15.5 added, on made-up PCs: the cases of its own installer's tests, and what only this app does.
    static partial class Tests
    {
        const string Coroqs = "{\"schema_version\":2,\"cache\":\"C:\\\\x\",\"rate\":19.605527363874891,\"library\":[{\"path\":\"p, ]}\",\"added\":639337702944930666,\"ownMods\":false,\"scriptHooks\":null},{\"path\":\"q\",\"ownMods\":false}],\"scriptHooks\":[],\"scriptHooksOff\":[],\"zz\":\"\u00E9\"}";

        static string Esc(string path)
        {
            return path.Replace("\\", "\\\\");
        }

        static void CheckCoroq(Release next, Release old)
        {
            const string at = @"ra\Coroq\settings";
            var pc = new Pc("coroq ^&(x)");
            pc.Put(at, Coroqs);
            string own = pc.At(@"la\Coroq\kerosene"), hook = own + @"\ViceHook.dll", on = Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[\"" + Esc(hook) + "\"]");
            var t = Only(pc, "Coroq");
            Is(t.Mods == own && t.Loader == null && t.Key == "F7" && t.Family == "victory-darner" && t.Switch == pc.At(at), "Coroq: found by its settings, with a folder of its own for Kerosene");
            Block(() => pc.Do(old, Mode.Install, t), "Coroq: a Kerosene without support for it is refused");
            var p = pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && pc.Text(at) == on && Backed(p, Coroqs), "Coroq: its hook is on, every other byte stays, with a backup");
            Twice(pc, next, t, "Coroq|any|coroq|" + own);
            foreach (string f in new[] { @"Games\page\Coroq.exe", @"Games\page\coroq-desktop.exe", @"Games\page\native\coroq-engine.exe" })
                pc.Put(f);
            Is(new[] { @"Games\page", @"Games\page\Coroq.exe", @"Games\page\coroq-desktop.exe", @"Games\page\native\coroq-engine.exe", @"la\Coroq", @"la\Coroq\kerosene" }.All(
                   f => pc.Found.Identify(pc.At(f)).Mods == own), "Coroq: any of its folders or programs will do");
            p = pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && !File.Exists(t.Hook) && pc.Text(at) == Coroqs && pc.Records == "", "Coroq: uninstalling takes the hook out, and its settings are as they were");
            // Put there by install.bat: its ViceHook stays, and Coroq mustn't start it for nothing.
            foreach (var file in next.Payload(t.Family).Data)
                File.WriteAllBytes(pc.Put(@"la\Coroq\kerosene\" + file.Key), file.Value);
            pc.Put(at, on);
            pc.Do(next, Mode.Remove, Only(pc, "Coroq"));
            Is(!File.Exists(t.Asi) && pc.Text(at) == Coroqs, "Coroq: one that was copied in can be uninstalled too");

            int i = 0;
            Func<string, Pc> with = settings =>
            {
                var made = new Pc("coroq" + i++);
                Directory.CreateDirectory(made.At(@"la\Coroq"));
                if (settings != null)
                    made.Put(at, settings.Replace("$", Esc(made.At("home"))));
                return made;
            };
            // Lists of the player's own, for every game and for one.
            pc = with(Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[\"D:\\\\other.dll\",\"C:\\\\old\\\\ViceHookCoroq.dll\"]").Replace("\"scriptHooksOff\":[]", "\"scriptHooksOff\":[\"C:/old/vicehookcoroq.dll\"]")
                          .Replace("\"ownMods\":false,\"scriptHooks\":null", "\"ownMods\":true,\"scriptHooks\":[\"E:\\\\x.dll\"]"));
            t = pc.Found.Identify(pc.At(@"la\Coroq"));
            pc.Do(next, Mode.Install, t);
            string h = "\"" + Esc(t.Hook) + "\"";
            Is(pc.Text(at).Contains("\"scriptHooks\":[\"D:\\\\other.dll\"," + h + "],\"scriptHooksOff\":[]") && pc.Text(at).Contains("\"ownMods\":true,\"scriptHooks\":[\"E:\\\\x.dll\"," + h + "]") &&
                   pc.Text(at).Contains("{\"path\":\"q\",\"ownMods\":false}"), "Coroq: other hooks stay, an older one goes, and a game with a list of its own gets it too");
            // No lists at all yet, one that only has the resting one, and a game with nothing.
            pc = with("{ \"schema_version\" : 1 , \"library\" : [ { \"ownMods\" : true } ] }");
            t = Only(pc, "Coroq");
            pc.Do(next, Mode.Install, t);
            h = "\"" + Esc(t.Hook) + "\"";
            Is(pc.Text(at) == "{\"scriptHooks\":[" + h + "], \"schema_version\" : 1 , \"library\" : [ {\"scriptHooks\":[" + h + "], \"ownMods\" : true } ] }", "Coroq: lists that aren't there yet are added");
            pc = with(Coroqs);
            t = Only(pc, "Coroq");
            pc.Put(at, Coroqs.Replace("\"scriptHooksOff\":[]", "\"scriptHooksOff\":[\"" + Esc(t.Hook) + "\"]"));
            pc.Do(next, Mode.Install, t);
            Is(pc.Text(at) == Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[\"" + Esc(t.Hook) + "\"]"), "Coroq: one that was switched off is on again, once");

            // Settings that can't be changed stay as they are, and it says so.
            foreach (string bad in new[] { null, "", "{\"schema_version\":2,", "{\"scriptHooks\":[]}", "[1]" })
            {
                pc = with(bad);
                t = pc.Found.Identify(Directory.CreateDirectory(pc.At(@"la\Coroq")).FullName);
                Is(Says(pc.Do(next, Mode.Install, t), "One more step") && t.Installed && (bad == null ? !pc.Has(at) : pc.Text(at) == bad), "Coroq: damaged or missing settings are left alone " + i);
            }
            pc = with(Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[" + String.Join(",", Enumerable.Range(0, 16).Select(n => "\"C:\\\\" + n + ".dll\"")) + "]"));
            string full = pc.Text(at);
            Is(Says(pc.Do(next, Mode.Install, Only(pc, "Coroq")), "all 16") && pc.Text(at) == full, "Coroq: a full list");
            pc = with(Coroqs);
            t = Only(pc, "Coroq");
            Is(Says(Locked(pc, next, t, t.Switch), "One more step") && pc.Text(at) == Coroqs, "Coroq: read-only settings");
            pc.Do(next, Mode.Install, t);
            Is(!Says(Locked(pc, next, t, t.Switch), "One more step"), "Coroq: read-only settings that are right already are fine");

            // A ViceHook of the player's own that Coroq starts already. One that's gone doesn't count.
            pc = with(Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[\"E:\\\\a.dll\",\"$\\\\my mods\\\\ViceHook.dll\"]"));
            pc.Put(@"home\my mods\ViceHook.dll", "theirs");
            pc.Put(@"home\my mods\other.asi");
            full = pc.Text(at);
            t = Only(pc, "Coroq");
            pc.Do(next, Mode.Install, t);
            Is(t.Mods == pc.At(@"home\my mods") && pc.Has(@"home\my mods\Kerosene.asi") && pc.Text(at) == full, "Coroq: Kerosene goes beside a ViceHook that's in the list already");
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && pc.Text(at) == full && File.Exists(t.Hook), "Coroq: and that one stays when Kerosene goes");
            pc = with(Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[\"$\\\\gone\\\\ViceHook.dll\"]"));
            t = Only(pc, "Coroq");
            pc.Do(next, Mode.Install, t);
            Is(t.Mods == pc.At(@"la\Coroq\kerosene") && Launchers.CoroqHooks(t.Switch).Count == 2, "Coroq: a ViceHook that isn't there any more is passed over");
            pc = with(Coroqs.Replace("\"ownMods\":false,\"scriptHooks\":null", "\"ownMods\":true,\"scriptHooks\":[\"$\\\\own\\\\ViceHook.dll\"]"));
            pc.Put(@"home\own\ViceHook.dll");
            full = pc.Text(at);
            Is(Says(pc.Do(next, Mode.Install, Only(pc, "Coroq")), "another ViceHook") && pc.Text(at) == full, "Coroq: a game whose own list starts another ViceHook");

            // The older way to start it, whose settings come along.
            pc = with(Coroqs.Replace("\"scriptHooks\":[]", "\"scriptHooks\":[\"$\\\\k\\\\ViceHookCoroq.dll\"]"));
            pc.Put(@"home\k\Kerosene\settings.ini", "mine");
            pc.Put(@"home\k\ViceHook.ini", "vh");
            t = Only(pc, "Coroq");
            pc.Do(next, Mode.Install, t);
            Is(Files.Text(t.Settings) == "mine" && File.Exists(Path.Combine(t.Mods, "ViceHook.ini")) && pc.Has(@"home\k\Kerosene\settings.ini") && Launchers.CoroqHooks(t.Switch).Single() == t.Hook,
               "Coroq: settings from an older place come along");
            pc = with(Coroqs);
            pc.Put(@"la\Coroq\kerosene\ViceHookCoroq.dll");
            pc.Do(next, Mode.Install, Only(pc, "Coroq"));
            Is(!pc.Has(@"la\Coroq\kerosene\ViceHookCoroq.dll"), "Coroq: the older starter goes");

            pc = new Pc("coroq-profile");
            pc.Env["COROQ_PROFILE_DIR"] = pc.At("prof").Replace('\\', '/');
            pc.Put(@"prof\Roaming\Coroq\settings", Coroqs);
            t = Only(pc, "Coroq");
            pc.Do(next, Mode.Install, t);
            Is(t.Mods == pc.At(@"prof\Local\Coroq\kerosene") && Launchers.CoroqHooks(pc.At(@"prof\Roaming\Coroq\settings")).Single() == t.Hook, "Coroq: folders of its own that Windows names");
        }

        // clancy-larp, Mandy, vcrr, Kestrel Next and ReVIve.
        static void CheckHomes(Release next)
        {
            var all = new[] {
                new[] { "clancy-larp", "clancy", "clancy", @"bin\clancy.exe", "Clancy Launcher.exe", "F4" }, new[] { "Mandy", "mandy", "leonida", "leonida.exe", "mandy-launcher.exe", "F2" },
                new[] { "vcrr", "vcrr", "vcrr", @"bin\vcrr.exe", "vcrr-launcher.exe", "F4" }, new[] { "Kestrel Next", "kestrel", "kestrel-next", "kestrel-next.exe", "start-kestrel-next.cmd", "F4" },
                new[] { "ReVIve", "revive", "ReVIve", "revive-runtime.exe", "revive.exe", "F4" } };
            foreach (var one in all)
            {
                string name = one[0], word = one[1], home = @"la\" + one[2];
                var pc = new Pc("home ^&(x) " + word);
                pc.Put(@"Games\it\" + one[3]);
                pc.Put(@"Games\it\" + one[4]);
                // vcrr's native version only reads the folder beside its launcher.
                bool inside = word == "vcrr";
                string where = inside ? @"Games\it" : home, mods = pc.At(where + @"\mods");
                Is(new[] { @"Games\it", @"Games\it\" + one[3], @"Games\it\" + one[4] }.All(f => pc.Found.Identify(pc.At(f)).Mods == mods && pc.Found.Identify(pc.At(f)).Name == name),
                   name + ": its folder and its programs lead to its place in AppData");
                Is(Only(pc, name).Mods == mods, name + ": found by its program, with nothing of it in AppData yet");
                var t = pc.Found.Identify(pc.At(@"Games\it"));
                Is(t.Key == one[5] && t.Loader == null && t.Programs.Length > 0, name + ": its key");
                pc.Put(where + @"\mods\Kerosene.asi.disabled", "KEROSENE-VERSION:0.14.0-alpha:");
                pc.Put(where + @"\mods\other.asi.disabled");
                var p = pc.Do(next, Mode.Install, t);
                Is(Whole(t, next) && !Directory.Exists(pc.At((inside ? home : @"Games\it") + @"\mods")) && !pc.Has(where + @"\mods\Kerosene.asi.disabled") && pc.Has(where + @"\mods\other.asi.disabled"),
                   name + ": in its own mods folder, and a switched-off copy goes");
                Twice(pc, next, t, name + "|any|" + (inside ? pc.At(where) : word) + "|" + mods);
                Is(Only(pc, name).Mods == mods && pc.Found.Identify(mods).Mods == mods && pc.Found.Identify(pc.At(where)).Mods == mods, name + ": found by its place in AppData");
                pc.Do(next, Mode.Remove, t);
                Is(!t.Installed && !File.Exists(t.Hook) && pc.Has(where + @"\mods\other.asi.disabled") && pc.Records == "", name + ": uninstalled");

                // A Kerosene beside its program starts first, so that's the one to look after.
                pc = new Pc("beside " + word);
                pc.Put(@"Games\it\" + one[3]);
                pc.Put(@"Games\it\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.0-alpha:");
                pc.Put(@"Games\it\mods\Kerosene\settings.ini", "mine");
                t = pc.Found.Identify(pc.At(@"Games\it"));
                Is(t.Mods == pc.At(@"Games\it\mods") && t.Version == "0.14.0-alpha" && t.Also.Count == (word == "revive" ? 2 : 1), name + ": a copy beside its program is the one that counts");
                pc.Do(next, Mode.Update, t);
                Is(Whole(t, next) && !Directory.Exists(pc.At(home)) && Files.Text(t.Settings) == "mine" && pc.Records == name + "|any|" + pc.At(@"Games\it") + "|" + t.Mods + "\r\n",
                   name + ": it's updated where it is");
                pc.Put(home + @"\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.0-alpha:");
                t = pc.Found.Identify(pc.At(@"Games\it"));
                Is(t.Version == "0.14.0-alpha", name + ": the older of the two is what's to update");
                pc.Do(next, Mode.Update, t);
                Is(t.Version == next.Tag && Target.VersionIn(pc.At(home + @"\mods")) == next.Tag, name + ": both are updated");
                pc.Do(next, Mode.Remove, t);
                Is(!pc.Has(home + @"\mods\Kerosene.asi") && !pc.Has(@"Games\it\mods\Kerosene.asi") && pc.Records == "", name + ": and both go");
            }

            // Mods beside the engine, and the one the native engine of clancy-larp uses.
            var c = new Pc("clancy");
            c.Put(@"Games\c\Clancy Launcher.exe");
            c.Put(@"Games\c\bin\clancy.exe");
            c.Put(@"Games\c\bin\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.0-alpha:");
            Is(new[] { "", @"\bin", @"\bin\clancy.exe", @"\Clancy Launcher.exe" }.All(f => c.Found.Identify(c.At(@"Games\c") + f).Mods == c.At(@"Games\c\bin\mods")), "clancy-larp: a copy beside its engine");
            c.Put(@"Games\c\bin\native\clancy-game.exe");
            Is(c.Found.Identify(c.At(@"Games\c")).Key == "F6", "clancy-larp: its native engine is the one it starts with");
            c.Put(@"Games\c\launcher.ini", "console = series-x\r\nengine = normal\r\n");
            Is(c.Found.Identify(c.At(@"Games\c")).Key == "F4", "clancy-larp: the engine the player chose");

            // Another emulator's program there as well: that one is meant.
            var o = new Pc("other-in");
            o.Put(@"Games\get\Suspect-Launcher.exe");
            o.Put(@"Games\get\darner.exe");
            Is(o.Found.Identify(o.At(@"Games\get")).Name == "Darner" && o.Found.Identify(o.At(@"Games\get\Suspect-Launcher.exe")).Name == "Suspect", "a folder with darner.exe is Darner's, unless the other program is picked");
            o.Put(@"Games\k\d3d12\leonida_sm.exe");
            Is(o.Found.Identify(o.At(@"Games\k\d3d12")) == null, "kuma isn't Mandy");
            var closing = Target.Running;
            Target.Running = n => n == "clancy-game";
            string running = null;
            try
            {
                c.Do(next, Mode.Install, c.Found.Identify(c.At(@"Games\c")));
            }
            catch (IOException e)
            {
                running = e.Message;
            }
            Is(running != null && running.Contains("clancy-game"), "clancy-larp: not while its game runs");
            Target.Running = closing;
        }

        static void CheckSuspect(Release next)
        {
            int i = 0;
            Func<Pc> made = () => new Pc("suspect" + i++);
            var pc = made();
            pc.Put(@"la\Suspect\launcher\config.json", "{}");
            var t = Only(pc, "Suspect");
            Is(t.Mods == pc.At(@"la\Suspect\mods") && t.Key == "F4" && t.Loader == null, "Suspect: found by its folder");
            pc.Put(@"la\Suspect\mods\Kerosene.asi.disabled");
            pc.Put(@"la\Suspect\mods\theirs.asi.disabled");
            pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && !pc.Has(@"la\Suspect\mods\Kerosene.asi.disabled") && pc.Has(@"la\Suspect\mods\theirs.asi.disabled") && !pc.Has(@"la\Suspect\xinput1_4.dll"), "Suspect: in, and switched on again");
            Twice(pc, next, t, "Suspect|any|suspect|" + t.Mods);
            int n = 0;
            foreach (string f in new[] { "Suspect-Launcher.exe", "Suspect-Launcher (1).exe", "suspect-native.exe", "victory-suspect-znver5.exe" })
                Is(pc.Found.Identify(pc.Put(@"Games\" + ++n + @"\" + f)).Mods == t.Mods && pc.Found.Identify(pc.At(@"Games\" + n)).Mods == t.Mods, "Suspect: " + f);
            pc.Put(@"la\Suspect\launcher\config.json", "{\"engine\":\"native\"}");
            Is(Only(pc, "Suspect").Key == "F6", "Suspect: its native engine has another key");

            pc = made();
            Directory.CreateDirectory(pc.At("far away"));
            pc.Put(@"la\Suspect\home.txt", "\uFEFF" + pc.At("far away") + "\r\n");
            Is(pc.Found.Identify(pc.At(@"la\Suspect")).Mods == pc.At(@"far away\mods"), "Suspect: the folder home.txt names");
            pc.Put(@"la\Suspect\home.txt", "Z:\\gone");
            Block(() => pc.Found.Identify(pc.At(@"la\Suspect")), "Suspect: one that isn't there");
            Is(pc.Found.Find().Count == 0, "Suspect: and it isn't found by itself");
            foreach (string name in new[] { "SUSPECT_HOME", "VICTORY_SUSPECT_HOME" })
            {
                pc = made();
                pc.Env[name] = pc.At("own");
                Is(pc.Found.Identify(pc.Put(@"Games\s\Suspect-Launcher.exe")).Mods == pc.At(@"own\mods"), "Suspect: " + name);
            }
            foreach (var pair in new[] { new[] { @"VIctorySuspect\versions", null, null, "VIctorySuspect" }, new[] { @"VIctorySuspect\versions", @"Suspect\native", @"Suspect\launcher\home.lock", "Suspect" },
                                         new[] { @"VIctorySuspect\data", "Suspect", null, "VIctorySuspect" }, new[] { "VIctorySuspect", "Suspect", null, "Suspect" } })
            {
                pc = made();
                foreach (string d in pair.Take(2).Where(d => d != null))
                    Directory.CreateDirectory(pc.At(@"la\" + d));
                if (pair[2] != null)
                    pc.Put(@"la\" + pair[2]);
                Is(pc.Found.Identify(pc.Put(@"Games\s\Suspect-Launcher.exe")).Mods == pc.At(@"la\" + pair[3] + @"\mods"), "Suspect: its older folder, " + i);
            }
        }

        static void CheckLeila(Release next)
        {
            var pc = new Pc("leila");
            pc.Put(@"ra\Leila\config.json", "{broken");
            var t = Only(pc, "Leila");
            Is(t.Mods == pc.At(@"la\Leila\mods") && t.Key == "F3" && t.Loader == null, "Leila: found by its settings, damaged or not");
            pc.Do(next, Mode.Install, t);
            Is(Whole(t, next), "Leila: in");
            Twice(pc, next, t, "Leila|any|leila|" + t.Mods);
            Is(new[] { @"Games\a\leila.exe", @"Games\b\leila (1).exe" }.All(f => pc.Found.Identify(pc.Put(f)).Mods == t.Mods && pc.Found.Identify(Path.GetDirectoryName(pc.At(f))).Mods == t.Mods), "Leila: its program, whatever a browser called it");

            // The mods beside its engines start before those in AppData.
            pc = new Pc("leila-engines");
            pc.Put(@"ra\Leila\config.json", "{\"installDir\":\"" + Esc(pc.At("my games")) + "\"}");
            pc.Put(@"my games\engines\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.0-alpha:");
            pc.Put(@"my games\engines\abc\mods\other.asi");
            pc.Put(@"la\Leila\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.5-alpha:");
            t = Only(pc, "Leila");
            Is(t.Mods == pc.At(@"my games\engines\mods") && t.Version == "0.14.0-alpha", "Leila: the copy it loads first");
            pc.Do(next, Mode.Update, t);
            Is(Whole(t, next) && Target.VersionIn(pc.At(@"la\Leila\mods")) == next.Tag && !pc.Has(@"my games\engines\abc\mods\Kerosene.asi"), "Leila: both are updated, and no engine gets one it hadn't");
            Is(pc.Records.Contains("Leila|vd|" + t.Mods + "|" + t.Mods + "\r\n") && pc.Records.Contains("Leila|any|leila|" + pc.At(@"la\Leila\mods") + "\r\n"), "Leila: Kerosene's updater finds both");
            // One in an engine's own folder is updated with the main one.
            pc.Put(@"my games\engines\abc\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.0-alpha:");
            t = Only(pc, "Leila");
            var p = pc.Do(next, Mode.Update, t);
            Is(Target.VersionIn(pc.At(@"my games\engines\abc\mods")) == next.Tag && Says(p, "Leila loads the Kerosene in"), "Leila: one in an engine's folder too");
            pc.Do(next, Mode.Remove, Only(pc, "Leila"));
            Is(!Directory.EnumerateFiles(pc.At(""), "Kerosene.asi", SearchOption.AllDirectories).Any(f => !f.Contains(@"\Backups\")) && pc.Records == "", "Leila: uninstalling takes out every copy");
        }

        static void CheckMore(Release next)
        {
            // SHADDER Native: two programs, one settings file, and a game that runs as tequila.exe.
            const string e = @"Games\S\engine\", ini = @"Games\S\shadder-native.ini";
            var pc = new Pc("shadder-native");
            pc.Put(@"Games\S\Shadder.exe");
            foreach (string f in new[] { "shadder-native.exe", "shadder-classic.exe", @"native\tequila.exe", @"nort\shadder-nort-engine.exe", @"legacy\shadder-legacy-engine.exe", @"mods-optional\Kerosene.asi", @"mods-optional\ViceHook.dll" })
                pc.Put(e + f, "its own");
            pc.Put(ini, "EngineMode=native\r\nModMenu=off\r\n");
            var t = Only(pc, "SHADDER");
            Is(t.Root == pc.At(e.TrimEnd('\\')) && t.Switch == pc.At(ini) && t.Loader == null && t.Key == "F4" && t.Programs.Contains("tequila") && t.Programs.Contains("shadder-classic"), "SHADDER Native: found, with its own settings file");
            Is(new[] { @"Games\S", @"Games\S\Shadder.exe", @"Games\S\engine", @"Games\S\engine\mods", @"Games\S\engine\native", @"Games\S\engine\native\tequila.exe", @"Games\S\engine\shadder-classic.exe" }.All(f =>
               { if (f.EndsWith("mods")) Directory.CreateDirectory(pc.At(f)); var x = pc.Found.Identify(pc.At(f)); return x != null && x.Name == "SHADDER" && x.Mods == t.Mods; }), "SHADDER Native: any of its folders or programs will do, and its tequila.exe isn't Tequila");
            pc.Do(next, Mode.Install, t);
            Is(Whole(t, next) && Files.Digest(pc.At(e + @"mods-optional\Kerosene.asi")) == Files.Digest(t.Asi) && pc.Text(ini) == "EngineMode=native\r\nModMenu=kerosene\r\nEnableWorldSmith=0\r\n" &&
                   Directory.GetFiles(pc.At(@"Games\S"), "*.ini").Length == 1, "SHADDER Native: both engines load it, and the chosen engine stays");
            Twice(pc, next, t, "SHADDER|larp|" + pc.At(@"Games\S") + "|" + t.Mods);
            pc.Do(next, Mode.Remove, t);
            Is(!t.Installed && pc.Text(e + @"mods-optional\Kerosene.asi") == "its own" && pc.Text(ini).Contains("ModMenu=off"), "SHADDER Native: uninstalled");

            // VIctory - Bogdy's Deluxe versions: one mods folder for both.
            pc = new Pc("bogdy-deluxe");
            pc.Put(@"Games\B\victory-amd.exe");
            pc.Put(@"Games\B\native\victory-amd.exe");
            t = Only(pc, Discovery.Bogdy);
            Is(t.Mods == pc.At(@"Games\B\mods") && pc.Found.Identify(pc.At(@"Games\B\native\victory-amd.exe")).Mods == t.Mods && pc.Found.Identify(pc.At(@"Games\B\native")).Mods == t.Mods, "VIctory - Bogdy: its native version loads the same mods");

            // Vodka Continued's native version runs as larp.exe. Another ViceHook one folder up starts instead, for every VODKA.
            pc = new Pc("vodkas");
            foreach (string name in new[] { "vodka", "vodka-continued", "tequila" })
                pc.Put(@"Games\" + name + @"\in\" + name + ".exe");
            foreach (string name in new[] { "vodka", "vodka-continued", "tequila" })
            {
                t = pc.Found.Identify(pc.At(@"Games\" + name + @"\in"));
                pc.Put(@"Games\" + name + @"\mods\ViceHook.dll");
                Is(Says(pc.Do(next, Mode.Install, t), "one folder up"), name + ": another ViceHook one folder up is named");
                Is(name != "vodka-continued" || t.Programs.Contains("larp"), "Vodka Continued: its native game has to be closed too");
            }
            pc.Put(@"Games\tequila\in\mods\all-off.txt");
            Is(Says(pc.Do(next, Mode.Install, t), "switched off in Tequila"), "Tequila: all its mods are switched off");

            // GIMZZY's setup says where it is.
            pc = new Pc("gimzzy");
            pc.Put(@"far\G ^&(x)\bin\larp.exe");
            pc.Put(@"far\G ^&(x)\COPYRIGHT-GIMZZY.txt");
            pc.Put(@"la\Gimzzy-Launcher\install.txt", "\uFEFF" + pc.At(@"far\G ^&(x)"));
            pc.Put(@"la\NEVAR-Launcher\install.txt", "Z:\\gone");
            Is(pc.Found.Find().Single().Mods == pc.At(@"far\G ^&(x)\mods"), "GIMZZY: found by its setup's note");

            // Any other launcher, when the player shows it.
            const string engine = "MZ..XINPUT1_4.dll..xgameruntime.dll..";
            foreach (string sub in new[] { "", @"bin\", @"engine\" })
            {
                pc = new Pc("strange" + sub.Length);
                pc.Put(@"Games\Fork\" + sub + "fork.exe", engine);
                pc.Put(@"Games\Fork\launcher.exe", "MZ xinput1_4.dll");
                Is(pc.Found.Find().Count == 0 && pc.Found.Identify(pc.At(@"Games\Fork")) == null, "another launcher is never found by itself");
                t = pc.Found.All(pc.At(@"Games\Fork")).Single();
                Is(t.Strange && t.Name == "fork" && t.Mods == pc.At(@"Games\Fork\" + (sub == @"engine\" ? sub : "") + "mods") && t.Loader == pc.At(@"Games\Fork\" + sub + "xinput1_4.dll"), "another launcher: " + sub);
                var p = pc.Do(next, Mode.Install, t);
                Is(Whole(t, next) && Files.Digest(t.Loader) == Files.Hash(next.Payload("larp").Loader) && Says(p, "hasn't been tried"), "another launcher: Kerosene and its loader");
                Twice(pc, next, t, "fork|larp|" + t.Root + "|" + t.Mods);
                Is(Only(pc, "fork").Installed && pc.Found.All(t.Mods).Single().Mods == t.Mods, "another launcher: it's known from then on");
                pc.Do(next, Mode.Remove, t);
                Is(!t.Installed && !File.Exists(t.Loader) && pc.Found.Find().Count == 0, "another launcher: uninstalled");
            }
            pc = new Pc("strange-no");
            pc.Put(@"Games\a\it.exe", "MZ xinput1_4.dll");
            pc.Put(@"Games\b\it.exe", "MZ xgameruntime");
            Is(pc.Found.All(pc.At(@"Games\a")).Count == 0 && pc.Found.All(pc.At(@"Games\b\it.exe")).Count == 0, "a program that isn't the game's is no launcher");
            pc.Put(@"Games\c\it.exe", engine);
            pc.Put(@"Games\c\xinput1_4.dll", "VISE");
            t = pc.Found.All(pc.At(@"Games\c")).Single();
            var changed = pc.Do(next, Mode.Install, t);
            pc.Do(next, Mode.Remove, t);
            Is(changed.Batch.Warnings.Any(w => w.Contains("xinput1_4.dll")) && pc.Text(@"Games\c\xinput1_4.dll") == "VISE", "another launcher: someone else's loader needs a yes, and comes back");
        }
    }
}
