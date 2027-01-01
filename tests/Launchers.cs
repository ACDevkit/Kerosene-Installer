using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace KeroseneSetup
{
    // The launchers Kerosene 0.15.0 added, each in made-up folders: where the files go, the launcher's own switch, the
    // player's settings, a second run, uninstalling, and what can't be changed. The same cases as Kerosene's own
    // tests/installer/launchers_test.py.
    static partial class Tests
    {
        // A release with this version, made from the one built in.
        static Release Pretend(string tag)
        {
            if (tag == Release.Bundled)
                return new Release();
            var files = new Dictionary<string, byte[]>();
            string sums = "", assets = "";
            foreach (var family in new[] { "larp", "victory-darner" })
            {
                var ms = new MemoryStream();
                var stock = Release.Resource(family + ".zip");
                ms.Write(stock, 0, stock.Length);
                using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Update, true))
                {
                    var latin = System.Text.Encoding.GetEncoding(28591);
                    string asi;
                    var entry = zip.GetEntry("mods/Kerosene.asi");
                    using (var r = new StreamReader(entry.Open(), latin, false)) asi = r.ReadToEnd();
                    entry.Delete();
                    var stamped = latin.GetBytes(asi.Replace("KEROSENE-VERSION:" + Release.Bundled, "KEROSENE-VERSION:" + tag));
                    using (var o = zip.CreateEntry("mods/Kerosene.asi").Open()) o.Write(stamped, 0, stamped.Length);
                    // Its themes and their guide were different too.
                    foreach (string name2 in new[] { "README.txt", "midnight_gold.ini" })
                        using (var o = zip.GetEntry("mods/Kerosene/themes/" + name2).Open())
                        {
                            o.Seek(0, SeekOrigin.End);
                            o.Write(Files.Utf8.GetBytes("\r\n; old\r\n"), 0, 9);
                        }
                    // And it had files that this one doesn't.
                    foreach (string letter in new[] { "a", "b" })
                        using (var o = zip.CreateEntry("mods/Kerosene/pricedown/" + letter + ".png").Open()) o.WriteByte((byte)letter[0]);
                }
                string name = "Kerosene-" + tag + "-" + family + ".zip", hash = Files.Hash(ms.ToArray());
                files[name] = ms.ToArray();
                sums += hash + " *" + name + "\r\n";
                assets += (assets == "" ? "" : ",") + "{\"name\":\"" + name + "\",\"digest\":\"sha256:" + hash + "\"}";
            }
            var fetch = Release.Fetch;
            Release.Fetch = (address, max) =>
            {
                string name = address.Split('/').Last();
                return name.EndsWith("SHA256SUMS.txt") ? Files.Utf8.GetBytes(sums) : files[name];
            };
            try
            {
                var made = new Release(new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Release.Meta>(
                    "{\"tag_name\":\"v" + tag + "\",\"assets\":[" + assets + "]}"));
                made.Payload("larp"); // Now, while these are the files that are served.
                made.Payload("victory-darner");
                return made;
            }
            finally
            {
                Release.Fetch = fetch;
            }
        }

        // One made-up PC.
        sealed class Pc
        {
            public string Name, Local, Roaming, Games;
            public Discovery Found;
            public Dictionary<string, string> Env = new Dictionary<string, string>(Files.CI);
            public Pc(string name)
            {
                Name = name;
                Local = Path.Combine(root, name, "la");
                Roaming = Path.Combine(root, name, "ra");
                Games = Path.Combine(root, name, "Games");
                Directory.CreateDirectory(Games);
                Found = new Discovery(Local) { Roaming = Roaming, Places = new[] { Games }, Env = key => Env.ContainsKey(key) ? Env[key] : null };
            }
            public string Put(string path, string value = "x")
            {
                return FileAt(Name + "\\" + path, value);
            }
            public string At(string path)
            {
                return Path.Combine(root, Name, path);
            }
            public bool Has(string path)
            {
                return File.Exists(At(path));
            }
            public string Text(string path)
            {
                return Files.Text(At(path));
            }
            public string Records
            {
                get {
                    return Files.Text(Path.Combine(Local, @"Kerosene\installs.txt"));
                }
            }
            public Plan Do(Release release, Mode mode, Target t)
            {
                var p = new Plan(Found.Home, release, mode, new[] { t }, none, null);
                Apply(p);
                return p;
            }
            // Every file here but the installer's own backups and notes, to see what a second run or a refusal changed.
            public string State()
            {
                return String.Join("\n", Directory.EnumerateFiles(Path.Combine(root, Name), "*", SearchOption.AllDirectories)
                                             .Where(f => !f.StartsWith(Found.Home + "\\", StringComparison.OrdinalIgnoreCase))
                                             .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                                             .Select(f => f + "|" + Files.Digest(f)));
            }
        }

        // An install while a launcher's settings can't be written.
        static Plan Locked(Pc pc, Release release, Target t, string settings)
        {
            File.SetAttributes(settings, FileAttributes.ReadOnly);
            try
            {
                return pc.Do(release, Mode.Install, t);
            }
            finally
            {
                File.SetAttributes(settings, FileAttributes.Normal);
            }
        }

        static bool Says(Plan p, string text)
        {
            return p.Batch.Notes.Any(n => n.Contains(text));
        }

        // The backup of a file this plan changed.
        static bool Backed(Plan p, string value)
        {
            return Directory.GetFiles(p.Batch.Backup, "*.bak").Any(f => Files.Digest(f) == Files.Hash(Files.Utf8.GetBytes(value)));
        }

        static bool Whole(Target t, Release release)
        {
            var package = release.Payload(t.Family);
            return package.Data.All(f => Files.Digest(Path.Combine(t.Mods, f.Key)) == Files.Hash(f.Value)) && t.Version == release.Tag;
        }

        // A second install and a repair change nothing, and leave one line for Kerosene's updater.
        static void Twice(Pc pc, Release release, Target t, string line)
        {
            Is(pc.Records.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Count(l => l == line) == 1,
               t.Name + ": Kerosene's updater knows it");
            string before = pc.State();
            pc.Do(release, Mode.Install, t);
            pc.Do(release, Mode.Repair, t);
            Is(pc.State() == before, t.Name + ": running it again changes nothing");
        }

        static Target Only(Pc pc, string name)
        {
            return pc.Found.Find().Single(t => t.Name == name);
        }

        static void CheckLaunchers(string[] only)
        {
            var running = Target.Running;
            Target.Running = name => false;
            try
            {
                Release release = new Release(), old = Pretend("0.14.5-alpha");
                Is(Release.Compare(release.Tag, Release.NewLaunchers) >= 0 && old.Tag == "0.14.5-alpha", "the Kerosene that's built in knows the new launchers");
                var checks = new Dictionary<string, Action> {
                    { "nerr", () => CheckNerr7(release, old) },   { "shadder", () => CheckShadder(release) },
                    { "lucia", () => CheckLucia(release, old) },
                    { "bogdy", () => CheckBogdy(release) },       { "forks", () => { CheckForks(release, old); CheckNative(release, old); } },
                    { "darner", () => CheckDarner(release, old) },     { "closing", () => CheckClosing(release, old) },
                    { "themes", () => CheckStockThemes(release, old) },
                    { "coroq", () => CheckCoroq(Pretend(Release.MoreLaunchers), Pretend(Release.NewLaunchers)) },
                    { "homes", () => { var next = Pretend(Release.MoreLaunchers); CheckHomes(next); CheckSuspect(next); CheckLeila(next); } },
                    { "more", () => CheckMore(Pretend(Release.MoreLaunchers)) },
                    { "hooked", () => CheckHooked(Pretend(Release.NewestLaunchers), Pretend(Release.MoreLaunchers)) },
                    { "cnf", () => CheckCnf(Pretend(Release.NewestLaunchers), Pretend(Release.MoreLaunchers)) },
                    { "moved", () => CheckMoved(Pretend(Release.MoreLaunchers)) }
                };
                foreach (string name in only.Length > 0 ? only : checks.Keys.ToArray())
                    checks[name]();
            }
            finally
            {
                Target.Running = running;
            }
        }

        static void Nerr7At(Pc pc, string folder, string options = "console_model = series-x\r\nrain_fix = on\r\n")
        {
            pc.Put(folder + @"\Nerr.exe");
            pc.Put(folder + @"\runtime\bin\hustler_game.dll");
            pc.Put(folder + @"\runtime\bin\hustler.exe");
            if (options != null)
                pc.Put(folder + @"\runtime\options.ini", options);
        }

        static void CheckNerr7(Release release, Release old)
        {
            var pc = new Pc("nerr7");
            Nerr7At(pc, @"Games\N & 7");
            string runtime = pc.At(@"Games\N & 7\runtime"), options = @"Games\N & 7\runtime\options.ini";
            var t = Only(pc, "Nerr 7");
            Is(t.Root == runtime && t.Mods == runtime + @"\kerosene" && t.Loader == null && t.Key == "F11" && t.Family == "larp",
               "Nerr 7: found, with its own folder for Kerosene");
            pc.Put(@"Games\N & 7\runtime\bin\larp.exe");
            Is(new[] { "", @"\Nerr.exe", @"\runtime", @"\runtime\bin", @"\runtime\kerosene", @"\runtime\bin\larp.exe" }.All(
                   f => f.EndsWith("kerosene") ? pc.Found.Identify(Directory.CreateDirectory(pc.At(@"Games\N & 7") + f).FullName).Mods == t.Mods
                                               : pc.Found.Identify(pc.At(@"Games\N & 7") + f).Mods == t.Mods),
               "Nerr 7: any of its folders or programs will do");
            string untouched = pc.State();
            Block(() => pc.Do(old, Mode.Install, t), "Nerr 7: a Kerosene without support for it is refused");
            Is(pc.State() == untouched, "Nerr 7: a refusal changes nothing");
            var p = pc.Do(release, Mode.Install, t);
            const string on = "console_model = series-x\r\nrain_fix = on\r\ntrainer = kerosene\r\n";
            Is(Whole(t, release) && !Directory.Exists(runtime + @"\mods") && !File.Exists(runtime + @"\bin\xinput1_4.dll") &&
                   pc.Text(options) == on,
               "Nerr 7: files in runtime\\kerosene, no loader, trainer = kerosene");
            Is(Backed(p, "console_model = series-x\r\nrain_fix = on\r\n"), "Nerr 7: options.ini is backed up");
            Twice(pc, release, t, "Nerr 7|larp|" + runtime + "|" + t.Mods);
            pc.Do(release, Mode.Remove, t);
            Is(!t.Installed && !File.Exists(t.Hook) && pc.Text(options) == on.Replace("kerosene", "off") && pc.Records == "",
               "Nerr 7: uninstalling switches it off");

            int i = 0;
            foreach (var pair in new[] {
                         new[] { "trainer = off\r\nx = 1\r\n", "trainer = kerosene\r\nx = 1\r\n" },
                         new[] { "x = 1\r\n  trainer=menyoo  \r\n", "x = 1\r\n  trainer=kerosene  \r\n" },
                         new[] { "x = 1", "x = 1\r\ntrainer = kerosene\r\n" },
                         new[] { null, "trainer = kerosene\r\n" },
                         new[] { "a = b\nq = c\n", "a = b\nq = c\ntrainer = kerosene\n" },
                         new[] { "trainer = off\r\ntrainer = menyoo\r\n", "trainer = kerosene\r\ntrainer = kerosene\r\n" } })
            {
                pc = new Pc("nerr-options" + i++);
                Nerr7At(pc, @"Games\N", pair[0]);
                pc.Do(release, Mode.Install, Only(pc, "Nerr 7"));
                Is(pc.Text(@"Games\N\runtime\options.ini") == pair[1], "Nerr 7: options.ini " + i);
            }

            // Kerosene as it was in Nerr 6, put there by this installer.
            pc = new Pc("nerr-moved");
            pc.Put(@"Games\N\Nerr Launcher.exe");
            pc.Put(@"Games\N\runtime\bin\larp.exe");
            string mine = pc.Put(@"Games\N\runtime\bin\xinput1_4.dll", "from before");
            var six = pc.Found.Identify(pc.At(@"Games\N"));
            Is(six.Name == "Nerr" && six.Key == "F5", "Nerr 6 stays as it was");
            pc.Do(old, Mode.Install, six);
            Is(six.Installed && Files.Digest(mine) == Files.Hash(old.Payload("larp").Loader), "Nerr 6: mods and loader");
            pc.Put(@"Games\N\runtime\mods\Kerosene\settings.ini", "language=fr-FR\r\n");
            pc.Put(@"Games\N\runtime\mods\Kerosene\places.ini", "mine");
            pc.Put(@"Games\N\runtime\mods\ViceHook.ini", "vh");
            pc.Put(@"Games\N\runtime\mods\other.asi", "o");
            pc.Put(@"Games\N\runtime\mods\ViceHookLoader.log", "log");
            pc.Put(@"Games\N\runtime\mods\Kerosene\themes\midnight_gold.ini", "name = My Gold");
            pc.Put(@"Games\N\runtime\mods\Shop.asi", "bought");
            pc.Put(@"Games\N\runtime\mods\Shop\a.ini", "a=1");
            pc.Put(@"Games\N\runtime\mods\Kerosene\workshop\installed.json",
                   "{\"items\":{\"shop\":{\"type\":\"addon\",\"version\":\"1.0.0\",\"name\":\"Shop\",\"files\":[" +
                       "{\"path\":\"Shop.asi\",\"sha256\":\"x\",\"size\":6},{\"path\":\"Shop/a.ini\",\"sha256\":\"x\",\"size\":3}]}}}");
            using (var big = File.Create(pc.At(@"Games\N\runtime\mods\Kerosene\song.bin"))) big.SetLength(128L * 1024 * 1024 + 1);
            Nerr7At(pc, @"Games\N");
            t = Only(pc, "Nerr 7");
            Is(!t.Installed && Plan.CheckEnabled(t), "Nerr 7: after an update of Nerr, Kerosene isn't in yet");
            var moved = pc.Do(release, Mode.Install, t);
            Is(!pc.Has(@"Games\N\runtime\mods\Kerosene.asi") && !pc.Has(@"Games\N\runtime\mods\ViceHook.dll") &&
                   Files.Text(mine) == "from before",
               "Nerr 7: the older copy and its loader go, or Nerr won't start");
            Is(Files.Text(t.Settings).Contains("language=fr-FR") && pc.Text(@"Games\N\runtime\kerosene\Kerosene\places.ini") == "mine" &&
                   pc.Text(@"Games\N\runtime\kerosene\ViceHook.ini") == "vh" && pc.Has(@"Games\N\runtime\mods\Kerosene\places.ini"),
               "Nerr 7: the player's settings come along, and stay where they were");
            Is(pc.Has(@"Games\N\runtime\mods\other.asi") && Says(moved, "Other addons are still in"), "Nerr 7: other addons stay, and it says so");
            Is(pc.Text(@"Games\N\runtime\kerosene\Kerosene\themes\midnight_gold.ini") == "name = My Gold" && Says(moved, "Kept your existing theme file"),
               "Nerr 7: a theme the player changed comes along");
            Is(pc.Text(@"Games\N\runtime\kerosene\Shop.asi") == "bought" && pc.Text(@"Games\N\runtime\kerosene\Shop\a.ini") == "a=1",
               "Nerr 7: Workshop addons come along with their record");
            Is(!Directory.Exists(pc.At(@"Games\N\runtime\kerosene\Kerosene\pricedown")), "Nerr 7: files of an older Kerosene don't");
            Is(!pc.Has(@"Games\N\runtime\kerosene\Kerosene\song.bin") && Says(moved, "Too big to bring along"), "Nerr 7: a huge file is named, not a failure");
            File.Delete(pc.At(@"Games\N\runtime\mods\Kerosene\song.bin"));
            Twice(pc, release, t, "Nerr 7|larp|" + t.Root + "|" + t.Mods);
            Is(Files.Text(mine) == "from before", "Nerr 7: the loader that was given back stays, with ViceHook's log still there");
            Is(!pc.Records.Contains(@"\runtime\mods"), "Nerr 7: the old folder is forgotten");

            // Put there by hand, or by install.bat.
            pc = new Pc("nerr-hand");
            Nerr7At(pc, @"Games\N");
            pc.Put(@"Games\N\runtime\mods\Kerosene.asi", "KEROSENE-VERSION:0.14.5-alpha:");
            pc.Put(@"Games\N\runtime\mods\ViceHook.dll", "old");
            pc.Put(@"Games\N\runtime\bin\xinput1_4.dll", "someone's");
            t = Only(pc, "Nerr 7");
            pc.Do(release, Mode.Install, t);
            Is(!pc.Has(@"Games\N\runtime\mods\Kerosene.asi") && pc.Text(@"Games\N\runtime\bin\xinput1_4.dll") == "someone's",
               "Nerr 7: a loader that isn't ViceHook's stays");
            File.WriteAllBytes(pc.At(@"Games\N\runtime\bin\xinput1_4.dll"), release.Payload("larp").Loader);
            pc.Do(release, Mode.Repair, t);
            Is(!pc.Has(@"Games\N\runtime\bin\xinput1_4.dll"), "Nerr 7: repair takes ViceHook's loader out");

            pc = new Pc("nerr-readonly");
            Nerr7At(pc, @"Games\N");
            t = Only(pc, "Nerr 7");
            p = Locked(pc, release, t, t.Switch);
            Is(t.Installed && Says(p, "One more step") && !Files.Text(t.Switch).Contains("trainer"), "Nerr 7: read-only options.ini stays, and it says so");

            pc = new Pc("nerr-already");
            Nerr7At(pc, @"Games\N", "trainer = kerosene\r\n");
            t = Only(pc, "Nerr 7");
            Is(!Says(Locked(pc, release, t, t.Switch), "One more step"), "Nerr 7: a read-only options.ini that's right already is fine");
            pc = new Pc("nerr-utf16");
            Nerr7At(pc, @"Games\N");
            t = Only(pc, "Nerr 7");
            File.WriteAllText(t.Switch, "x = 1\r\n", System.Text.Encoding.Unicode);
            string wide = Files.Digest(t.Switch);
            Is(Says(pc.Do(release, Mode.Install, t), "One more step") && Files.Digest(t.Switch) == wide, "Nerr 7: an options.ini in UTF-16 is left alone");

            pc = new Pc("hustler");
            pc.Put(@"Games\Hustler\bin\hustler_game.dll");
            pc.Put(@"Games\H2\runtime\bin\hustler_game.dll");
            Is(pc.Found.Identify(pc.At(@"Games\Hustler")) == null && pc.Found.Find().Count == 0, "another Hustler build isn't Nerr 7");
        }

        static void CheckShadder(Release release)
        {
            const string e = @"Games\SHADDER-v12.0\engine\", ini = @"Games\SHADDER-v12.0\shadder-v12.ini";
            Func<string, Pc> make = name =>
            {
                var made = new Pc(name);
                made.Put(@"Games\SHADDER-v12.0\Shadder.exe");
                made.Put(e + "shadder-v12-engine.exe");
                made.Put(e + "shadder-legacy-engine.exe");
                made.Put(e + "shadder-nort-engine.exe");
                made.Put(e + "larp.exe");
                made.Put(e + @"mods-optional\Kerosene.asi", "its own KEROSENE-VERSION:0.14.4-alpha:");
                made.Put(e + @"mods-optional\ViceHook.dll", "its own hook");
                made.Put(e + @"mods-optional\worldsmith.dll", "trainer");
                return made;
            };
            var pc = make("shadder");
            const string settings = "[Launcher]\r\nWidth=1920\r\nModMenu=worldsmith\r\nEnableWorldSmith=1\r\n";
            pc.Put(ini, settings);
            var t = Only(pc, "SHADDER");
            Is(t.Root == pc.At(e.TrimEnd('\\')) && t.Exe.EndsWith("shadder-v12-engine.exe") && t.Loader == null && t.Key == "F4" &&
                   pc.Found.Identify(pc.At(@"Games\SHADDER-v12.0\Shadder.exe")).Mods == t.Mods && pc.Found.Identify(t.Root).Mods == t.Mods,
               "SHADDER 12: found, with its numbered engine");
            var p = pc.Do(release, Mode.Install, t);
            var asi = Files.Digest(t.Asi);
            Is(Whole(t, release) && Files.Digest(pc.At(e + @"mods-optional\Kerosene.asi")) == asi &&
                   Files.Digest(pc.At(e + @"mods-optional\ViceHook.dll")) == Files.Digest(t.Hook) && !pc.Has(e + "xinput1_4.dll"),
               "SHADDER 12: the copy its launcher puts back at every Play is this version too");
            Is(pc.Text(ini) == "[Launcher]\r\nWidth=1920\r\nModMenu=kerosene\r\nEnableWorldSmith=0\r\n" && Backed(p, settings) &&
                   Backed(p, "its own hook"),
               "SHADDER 12: its Mod Menu is Kerosene, with backups");
            Twice(pc, release, t, "SHADDER|larp|" + pc.At(@"Games\SHADDER-v12.0") + "|" + t.Mods);
            pc.Do(release, Mode.Remove, t);
            Is(!t.Installed && pc.Text(e + @"mods-optional\ViceHook.dll") == "its own hook" &&
                   pc.Text(e + @"mods-optional\Kerosene.asi").StartsWith("its own") && pc.Text(ini).Contains("ModMenu=off"),
               "SHADDER 12: uninstalling gives its own copy back and switches the Mod Menu off");

            pc = make("shadder-already");
            pc.Put(ini, "ModMenu=kerosene\r\nEnableWorldSmith=0\r\n");
            t = Only(pc, "SHADDER");
            Locked(pc, release, t, t.Switch);
            Is(Whole(t, release), "SHADDER 12: a read-only ini that's right already is fine");

            pc = make("shadder-fresh");
            pc.Put(@"Games\SHADDER-v12.0\shadder-v9.ini", "Width=9\r\n");
            pc.Put(@"Games\SHADDER-v12.0\shadder-v11.ini", "Width=11\r\n");
            File.WriteAllBytes(pc.Put(e + "xinput1_4.dll"), release.Payload("larp").Loader);
            t = Only(pc, "SHADDER");
            p = pc.Do(release, Mode.Install, t);
            Is(pc.Text(ini) == "Width=11\r\nEnableWorldSmith=0\r\nModMenu=kerosene\r\n" && pc.Text(@"Games\SHADDER-v12.0\shadder-v11.ini") == "Width=11\r\n",
               "SHADDER 12: before its first start, the last version's settings come along");
            Is(!pc.Has(e + "xinput1_4.dll") && Says(p, "loads its mods folder itself"), "SHADDER: a second loader goes");

            pc = new Pc("shadder-old");
            pc.Put(@"Games\SHADDER\engine\shadder-v11-engine.exe");
            pc.Put(@"Games\SHADDER\engine\mods\worldsmith.dll");
            t = Only(pc, "SHADDER");
            p = pc.Do(release, Mode.Install, t);
            Is(Whole(t, release) && !pc.Has(@"Games\SHADDER\shadder-v11.ini") && !Directory.Exists(pc.At(@"Games\SHADDER\engine\mods-optional")) &&
                   Says(p, "worldsmith"),
               "an older SHADDER only gets the files");
        }

        const string LuciaSettings = "{\n  \"allowNativeMods\": false,\n  \"appearance\": {\n    \"blurPx\": 14\n  },\n  \"dataDir\": \"\",\n  \"revision\": 639337702944930666,\n  \"zz\": \"\u00E9\"\n}";

        static void LuciaAt(Pc pc, string folder, string settings = LuciaSettings)
        {
            foreach (string f in new[] { @"\DarlingLucia Launcher.exe", @"\bin\DarlingLucia.exe", @"\bin\victory.exe", @"\portable.txt" })
                pc.Put(folder + f);
            if (settings != null)
                pc.Put(folder + @"\Data\launcher-settings.json", settings);
        }

        static void CheckLucia(Release release, Release old)
        {
            var pc = new Pc("lucia");
            const string d = @"Games\sub\DL 2";
            LuciaAt(pc, d);
            var t = Only(pc, "DarlingLucia");
            string folder = pc.At(d);
            Is(t.Root == folder && t.Mods == folder + @"\Data\Mods" && t.Loader == null && t.Key == "F9" && t.Family == "victory-darner",
               "DarlingLucia: a portable copy is found");
            Is(new[] { @"\DarlingLucia Launcher.exe", @"\bin\victory.exe", @"\Data", @"\bin" }.All(f => pc.Found.Identify(folder + f).Mods == t.Mods),
               "DarlingLucia: any of its folders or programs will do");
            Block(() => pc.Do(old, Mode.Install, t), "DarlingLucia: a Kerosene without support for it is refused");
            var p = pc.Do(release, Mode.Install, t);
            Is(Whole(t, release) && pc.Text(d + @"\Data\launcher-settings.json") == LuciaSettings.Replace("\"allowNativeMods\": false", "\"allowNativeMods\": true") &&
                   Backed(p, LuciaSettings) && !Directory.Exists(pc.At(@"la\victory")),
               "DarlingLucia: files, and only its switch for mods changes, with a backup");
            Is(pc.Found.Identify(t.Mods).Mods == t.Mods, "DarlingLucia: its Mods folder");
            Twice(pc, release, t, "DarlingLucia|any|" + folder + "|" + t.Mods);
            p = pc.Do(release, Mode.Remove, t);
            Is(!t.Installed && pc.Text(d + @"\Data\launcher-settings.json").Contains("\"allowNativeMods\": true") && Says(p, "still loads mods"),
               "DarlingLucia: uninstalling leaves mods on for others");
            // A build that was copied in, as install.bat or a player does it.
            foreach (var file in release.Payload(t.Family).Data)
                File.WriteAllBytes(pc.Put(d + @"\Data\Mods\" + file.Key), file.Key == "Kerosene.asi" ? Files.Utf8.GetBytes("KEROSENE-VERSION:0.15.0-alpha:another build") : file.Key.EndsWith("en-US.ini") ? Files.Utf8.GetBytes("another build's") : file.Value);
            pc.Put(d + @"\Data\Mods\Kerosene\settings.ini", "mine");
            t = Only(pc, "DarlingLucia");
            p = pc.Do(release, Mode.Remove, t);
            Is(!t.Installed && p.Batch.Warnings.Count == 0 && Says(p, "backed up first") && pc.Text(d + @"\Data\Mods\Kerosene\settings.ini") == "mine" &&
                   !pc.Has(d + @"\Data\Mods\Kerosene\locales\en-US.ini"),
               "DarlingLucia: a build that was copied in can be uninstalled");

            pc = new Pc("lucia-installed");
            pc.Put(@"la\DarlingLucia\launcher-settings.json", LuciaSettings);
            t = Only(pc, "DarlingLucia");
            pc.Do(release, Mode.Install, t);
            Is(pc.Has(@"la\DarlingLucia\Mods\Kerosene.asi") && pc.Text(@"la\DarlingLucia\launcher-settings.json").Contains("\"allowNativeMods\": true"),
               "DarlingLucia: an installed copy");
            pc.Put(@"Games\prog\DarlingLucia Launcher.exe");
            Is(pc.Found.Identify(pc.At(@"Games\prog")).Mods == t.Mods, "DarlingLucia: without portable.txt it's the installed one");

            pc = new Pc("lucia-data");
            LuciaAt(pc, @"Games\A", LuciaSettings.Replace("\"dataDir\": \"\"", "\"dataDir\": \".\\\\Elsewhere\""));
            LuciaAt(pc, @"Games\B", LuciaSettings.Replace("\"dataDir\": \"\"", "\"dataDir\": \"" + pc.At("far \u4e2d").Replace("\\", "\\\\") + "\""));
            Is(pc.Found.Identify(pc.At(@"Games\A")).Mods == pc.At(@"Games\A\Elsewhere\Mods") && pc.Found.Identify(pc.At(@"Games\B")).Mods == pc.At("far \u4e2d\\Mods"),
               "DarlingLucia: a data folder of the player's own");

            int i = 0;
            foreach (string bad in new[] { null, "{broken", "{\"dataDir\":\"\"}" })
            {
                pc = new Pc("lucia-bad" + i++);
                LuciaAt(pc, @"Games\DL", bad);
                t = Only(pc, "DarlingLucia");
                p = pc.Do(release, Mode.Install, t);
                Is(t.Installed && Says(p, "One more step") && (bad == null ? !File.Exists(t.Switch) : Files.Text(t.Switch) == bad),
                   "DarlingLucia: settings that can't be changed stay, and it says so " + i);
            }
            pc = new Pc("lucia-readonly");
            LuciaAt(pc, @"Games\DL");
            t = Only(pc, "DarlingLucia");
            p = Locked(pc, release, t, t.Switch);
            Is(t.Installed && Says(p, "One more step") && Files.Text(t.Switch) == LuciaSettings, "DarlingLucia: read-only settings stay, and it says so");
            pc = new Pc("lucia-already");
            LuciaAt(pc, @"Games\DL", LuciaSettings.Replace("\"allowNativeMods\": false", "\"allowNativeMods\": true"));
            t = Only(pc, "DarlingLucia");
            Is(!Says(Locked(pc, release, t, t.Switch), "One more step"), "DarlingLucia: read-only settings that are right already are fine");
            pc = new Pc("lucia-pending");
            LuciaAt(pc, @"Games\DL");
            pc.Put(@"Games\DL\Data\launcher-settings.pending");
            pc.Put(@"Games\DL\Data\Mods\Kerosene.asi.disabled", "KEROSENE-VERSION:0.14.5-alpha:");
            t = Only(pc, "DarlingLucia");
            p = pc.Do(release, Mode.Install, t);
            Is(Files.Text(t.Switch) == LuciaSettings && Says(p, "One more step"), "DarlingLucia: a change it's still saving is left alone");
            Is(!File.Exists(t.Asi + ".disabled") && Says(p, "switched-off copy"), "DarlingLucia: a switched-off copy goes");

            // Other emulators beside the launcher keep their own folders.
            pc = new Pc("lucia-beside");
            LuciaAt(pc, "Games\\All");
            Is(pc.Found.Identify(pc.Put(@"Games\All\darner.exe")).Name == "Darner" && pc.Found.Identify(pc.Put(@"Games\All\foxhound\foxhound.exe")).Key == "F7" &&
                   pc.Found.Identify(pc.At(@"Games\All")).Name == "DarlingLucia",
               "DarlingLucia: another emulator beside it is still itself");
        }

        static void CheckBogdy(Release release)
        {
            var pc = new Pc("bogdy");
            pc.Put(@"Games\Bog & dy\victory-amd.exe");
            pc.Put(@"Games\Bog & dy\victory.exe");
            string menu = pc.Put(@"Games\Bog & dy\mods\BogdyMenu.asi", "bogdy KEROSENE-VERSION:1.0.0:");
            pc.Put(@"Games\Bog & dy\mods\Kerosene\settings.ini", "ghost_key=Num 9\r\n");
            var t = Only(pc, Discovery.Bogdy);
            Is(t.Mods == pc.At(@"Games\Bog & dy\mods") && t.Loader == null && t.Key == "F4", "VIctory - Bogdy: found, F4");
            var p = pc.Do(release, Mode.Install, t);
            Is(Whole(t, release) && !Files.Text(t.Settings).Contains("menu_key") && Files.Text(t.Settings).Contains("ghost_key=Num 9") && t.Key == "F4",
               "VIctory - Bogdy: 0.15.0 has its own keys there");
            Is(!File.Exists(menu) && Says(p, "set its menu to Off") && !Directory.Exists(pc.At(@"la\victory")), "VIctory - Bogdy: its own menu is off");
            Twice(pc, release, t, Discovery.Bogdy + "|vd|" + t.Mods + "|" + t.Mods);
            pc.Do(release, Mode.Remove, t);
            Is(File.Exists(menu), "VIctory - Bogdy: uninstalling brings its menu back");
        }

        static void CheckForks(Release release, Release old)
        {
            foreach (var pair in new[] { new[] { "Vodka Continued", "vodka-continued" }, new[] { "Tequila", "tequila" }, new[] { "VODKA", "vodka" } })
            {
                string id = pair[1];
                var pc = new Pc("fork-" + id);
                pc.Put(@"Games\sub\V\" + id + ".exe");
                var t = id == "vodka" ? pc.Found.Identify(pc.At(@"Games\sub\V")) : Only(pc, pair[0]);
                Is(t.Name == pair[0] && t.Loader == t.Root + @"\xinput1_4.dll" && t.Key == "F4", pair[0] + ": found");
                if (id == "tequila")
                    Block(() => pc.Do(old, Mode.Install, t), "Tequila: a Kerosene without support for it is refused");
                pc.Put(@"Games\sub\V\xinput1_4.dll", "own loader");
                var p = pc.Do(release, Mode.Install, t);
                Is(Whole(t, release) && Files.Digest(t.Loader) == Files.Hash(release.Payload("larp").Loader) && Backed(p, "own loader"),
                   pair[0] + ": files and loader, with a backup");
                Twice(pc, release, t, pair[0] + "|larp|" + t.Root + "|" + t.Mods);
                pc.Do(release, Mode.Remove, t);
                Is(!t.Installed && Files.Text(t.Loader) == "own loader", pair[0] + ": uninstall");
                pc = new Pc("fork-al-" + id);
                pc.Put(@"la\" + id + @"\" + id + ".exe");
                Is(Files.CI.Equals(Only(pc, pair[0]).Root, pc.At(@"la\" + id)), pair[0] + ": in the Americas Launcher's folder");
                pc.Put(@"Games\src\target\release\" + id + ".exe");
                Is(pc.Found.Identify(pc.Put(@"Games\src\target\release\deps\" + id + ".exe")).Root == pc.At(@"Games\src\target\release"),
                   pair[0] + ": a build's deps folder means the folder above");
                if (id != "tequila")
                    continue;
                // Its native version runs as native\tequila.exe and loads the mods beside the one above.
                pc = new Pc("fork-native");
                pc.Put(@"Games\T\tequila.exe");
                string native = pc.Put(@"Games\T\native\tequila.exe");
                Is(pc.Found.Identify(native).Root == pc.At(@"Games\T") &&
                   pc.Found.Identify(Path.GetDirectoryName(native)).Root == pc.At(@"Games\T"),
                   "Tequila: its native folder means the folder above");
                // What Kerosene 0.15.0's own installer put in the native folder.
                const string n = @"Games\T\native\", mods = n + @"mods\";
                File.WriteAllBytes(pc.Put(mods + "Kerosene.asi"), release.Payload("larp").Data["Kerosene.asi"]);
                File.WriteAllBytes(pc.Put(mods + "ViceHook.dll"), release.Payload("larp").Data["ViceHook.dll"]);
                File.WriteAllBytes(pc.Put(n + "xinput1_4.dll"), release.Payload("larp").Loader);
                pc.Put(mods + @"Kerosene\settings.ini", "language=de-DE\r\n");
                t = pc.Found.Identify(native);
                Is(!t.Installed && t.Carries, "Tequila: a copy in its native folder isn't one it loads");
                p = pc.Do(release, Mode.Install, t);
                Is(Whole(t, release) && Files.Text(t.Settings).Contains("language=de-DE") && !pc.Has(mods + "Kerosene.asi") && !pc.Has(mods + "ViceHook.dll") &&
                   !pc.Has(n + "xinput1_4.dll") && Says(p, "native folder goes") && Says(p, "come along"),
                   "Tequila: that copy goes, and its settings come along");
                File.WriteAllBytes(pc.Put(mods + "Kerosene.asi"), release.Payload("larp").Data["Kerosene.asi"]);
                pc.Put(n + "xinput1_4.dll", "own loader");
                t = pc.Found.Identify(native);
                pc.Do(release, Mode.Remove, t);
                Is(!t.Installed && !pc.Has(mods + "Kerosene.asi") && pc.Text(n + "xinput1_4.dll") == "own loader", "Tequila: uninstall takes it out too, and another mod's loader stays");
            }
        }

        // LARP-More-Better loads mods itself. ViceHook's loader from before goes, anyone else's stays.
        static void CheckNative(Release release, Release old)
        {
            const string l = @"Games\larp\", loader = l + @"bin\xinput1_4.dll";
            int i = 0;
            foreach (var pair in new[] { new[] { "BUILD.txt", "larp-more-better v0.6.3" }, new[] { @"bin\BUILD.txt", "LarpMoreBetter 0.8.1" },
                                         new[] { "README.md", "# LarpMoreBetter" } })
            {
                var pc = new Pc("native" + i++);
                pc.Put(l + @"bin\larp.exe");
                pc.Put(loader, "own loader");
                // Installer 1.0.0 took the newest one for LARP.
                var t = pc.Found.Identify(pc.At(@"Games\larp"));
                Is(t.Name == "LARP" && t.Loader != null, "LARP before " + pair[1]);
                pc.Do(old, Mode.Install, t);
                pc.Put(l + pair[0], pair[1] + "\r\n");
                t = pc.Found.Identify(pc.At(@"Games\larp"));
                Is(t.Name == "LARP-More-Better" && t.Loader == null, "LARP-More-Better: known by " + pair[0]);
                var p = pc.Do(release, Mode.Update, t);
                Is(Whole(t, release) && pc.Text(loader) == "own loader" && Says(p, "loads its mods folder itself"),
                   "LARP-More-Better: ViceHook's loader goes, and what was there comes back " + pair[0]);
                pc.Put(@"Games\larp\mods\ViceHookLoader.log", "log");
                Twice(pc, release, t, "LARP-More-Better|larp|" + t.Root + "|" + t.Mods);
                pc.Do(release, Mode.Remove, t);
                Is(!t.Installed && !File.Exists(t.Hook) && pc.Text(loader) == "own loader", "LARP-More-Better: uninstall " + pair[0]);
            }
            var by = new Pc("native-hand");
            by.Put(l + @"bin\larp.exe");
            by.Put(l + "BUILD.txt", "larp-more-better v0.6.3");
            by.Put(l + @"mods\Kerosene.asi", "KEROSENE-VERSION:0.14.5-alpha:");
            File.WriteAllBytes(by.Put(loader), release.Payload("larp").Loader);
            var n = by.Found.Identify(by.At(@"Games\larp"));
            by.Do(release, Mode.Install, n);
            Is(!by.Has(loader), "LARP-More-Better: a loader put there by hand goes too");

            // From 0.9 on its program is beside the launcher, and made when it's set up.
            const string beside = l + "xinput1_4.dll", moon = @"Games\In\Lmb 0.9 & (1)\";
            by = new Pc("native-09");
            by.Put(l + "larp-launcher.exe");
            by.Put(l + "release-manifest.json", "{}");
            by.Put(l + @"bin\fsr\x.dll");
            n = by.Found.Identify(by.At(@"Games\larp"));
            Is(n.Name == "LARP-More-Better" && n.Loader == null && n.Exe == null && Files.CI.Equals(n.Mods, by.At(@"Games\larp\mods")),
               "LARP-More-Better 0.9: known before it's set up");
            by.Put(l + "larp.exe");
            by.Put(l + "larp_runtime.dll");
            Is(new[] { "", "larp.exe", "larp-launcher.exe" }.All(f => {
                var one = by.Found.Identify(by.At(l + f));
                return one != null && one.Name == "LARP-More-Better" && Files.CI.Equals(one.Exe, by.At(l + "larp.exe"));
            }), "LARP-More-Better 0.9: known by its folder, program and launcher");
            Is(by.Found.Find().Count(x => x.Name == "LARP-More-Better") == 1, "LARP-More-Better 0.9: found by itself");
            n = by.Found.Identify(by.At(@"Games\larp"));
            by.Do(release, Mode.Install, n);
            Is(Whole(n, release) && !by.Has(beside) && !by.Has(loader), "LARP-More-Better 0.9: no loader is added");
            Twice(by, release, n, "LARP-More-Better|larp|" + n.Root + "|" + n.Mods);
            File.WriteAllBytes(by.Put(beside), release.Payload("larp").Loader);
            by.Do(release, Mode.Remove, n);
            Is(!n.Installed && !by.Has(beside) && by.Has(l + "larp-launcher.exe") && by.Has(l + "larp.exe"), "LARP-More-Better 0.9: uninstall");

            // An update from an older copy, with the ZIP's loader beside larp.exe and an older ViceHook in bin (#594).
            by.Put(l + @"mods\Kerosene.asi", "KEROSENE-VERSION:0.14.5-alpha:");
            by.Put(l + @"mods\Kerosene\settings.ini", "mine");
            File.WriteAllBytes(by.Put(beside), release.Payload("larp").Loader);
            File.WriteAllBytes(by.Put(loader), release.Payload("larp").Loader);
            File.WriteAllBytes(by.Put(l + @"bin\ViceHook.dll"), release.Payload("larp").Data["ViceHook.dll"]);
            n = by.Found.Identify(by.At(@"Games\larp"));
            var q = by.Do(release, Mode.Update, n);
            Is(Whole(n, release) && !by.Has(beside) && !by.Has(loader) && !by.Has(l + @"bin\ViceHook.dll") && Says(q, "beside larp.exe goes") &&
                   by.Text(l + @"mods\Kerosene\settings.ini") == "mine",
               "LARP-More-Better 0.9: an update takes the loaders out and keeps the settings");

            // Anyone else's stays, and is named.
            by.Put(beside, "another mod's");
            q = by.Do(release, Mode.Repair, n);
            Is(by.Text(beside) == "another mod's" && Says(q, "Another mod's xinput1_4.dll"), "LARP-More-Better 0.9: another mod's file stays");
            by.Put(@"Games\mods\ViceHook.dll");
            Is(Says(by.Do(release, Mode.Repair, n), "one folder up"), "LARP-More-Better 0.9: a mods folder above it is named");

            // A larp.exe copied into bin, as people were told to do for 1.5.0.
            by = new Pc("native-09-copied");
            foreach (string f in new[] { "larp-launcher.exe", "larp_runtime.dll", "larp.exe", @"bin\larp.exe" })
                by.Put(moon + f);
            Is(by.Found.Find().Count(x => x.Name == "LARP-More-Better") == 1, "LARP-More-Better 0.9: found two folders down");
            n = by.Found.Identify(by.At(moon + @"bin\larp.exe"));
            Is(n.Name == "LARP-More-Better" && n.Loader == null && Files.CI.Equals(n.Exe, by.At(moon + "larp.exe")), "LARP-More-Better 0.9: with a copy in bin");
            by.Do(release, Mode.Install, n);
            Is(Whole(n, release) && !by.Has(moon + @"bin\xinput1_4.dll"), "LARP-More-Better 0.9: and installs without a loader");
            by.Put(l + "larp-launcher.exe");
            by.Put(l + "release-manifest.json");
            by.Put(l + @"bin\larp.exe");
            Is(by.Found.Identify(by.At(@"Games\larp")).Name == "LARP", "LARP with a launcher stays LARP");
            by.Put(moon + "COPYRIGHT-GIMZZY.txt");
            n = by.Found.Identify(by.At(moon));
            Is(n == null || n.Name != "LARP-More-Better", "GIMZZY isn't taken for LARP-More-Better");

            // Uninstalled without an update first.
            by = new Pc("native-remove");
            by.Put(l + @"bin\larp.exe");
            by.Put(loader, "own loader");
            by.Do(old, Mode.Install, by.Found.Identify(by.At(@"Games\larp")));
            by.Put(l + @"bin\BUILD.txt", "LarpMoreBetter 0.8.1");
            n = by.Found.Identify(by.At(@"Games\larp"));
            by.Do(release, Mode.Remove, n);
            Is(!n.Installed && by.Text(loader) == "own loader", "LARP-More-Better: uninstalling takes that loader out too");
        }

        static void CheckDarner(Release release, Release old)
        {
            const string stale = "KEROSENE-VERSION:0.14.5-alpha:";
            var pc = new Pc("darner");
            string own = pc.At(@"la\darner\mods");
            pc.Put(@"Games\GTA6\darner.exe");
            pc.Put(@"Games\GTA6\mods\Kerosene.asi", stale);
            pc.Put(@"Games\GTA6\mods\ViceHook.dll", "old");
            pc.Put(@"Games\GTA6\mods\Kerosene\settings.ini", "language=fr-FR\r\n");
            pc.Put(@"Games\GTA6\mods\addon.asi", "o");
            var t = Only(pc, "Darner");
            Is(t.Mods == own && t.Loader == null && t.Key == "F6", "Darner: found, with its one mods folder");
            var p = pc.Do(release, Mode.Install, t);
            Is(Whole(t, release) && Files.Digest(pc.At(@"Games\GTA6\mods\Kerosene.asi")) == Files.Digest(t.Asi) &&
                   Files.Digest(pc.At(@"Games\GTA6\mods\ViceHook.dll")) == Files.Digest(t.Hook),
               "Darner: the copy beside darner.exe, which runs first, is updated too");
            Is(pc.Text(@"Games\GTA6\mods\Kerosene\settings.ini") == "language=fr-FR\r\n" && pc.Has(@"Games\GTA6\mods\addon.asi") && Says(p, "first"),
               "Darner: that copy keeps its settings and addons");
            Is(pc.Text(@"la\darner\darner-settings.txt").Contains("DARNER_MODS=1"), "Darner: mods are on in darner-settings.txt");
            Is(pc.Records.Contains("Darner|vd|darner|" + own) && pc.Records.Contains("|" + pc.At(@"Games\GTA6\mods")), "Darner: both are known to the updater");
            Twice(pc, release, t, "Darner|vd|darner|" + own);
            var snow = new Plan(pc.Found.Home, release, Mode.Addons, new[] { t }, new List<Addon> { Addon.Open(Plugin(@"darner-addon\Snow.asi")) }, null);
            Is(snow.Batch.Changes.Single().Path == own + @"\Snow.asi" && Says(snow, "first"), "Darner: addons go in its own folder, and it says which one runs");
            pc.Do(release, Mode.Remove, t);
            Is(!File.Exists(t.Asi) && !pc.Has(@"Games\GTA6\mods\Kerosene.asi") && pc.Has(@"Games\GTA6\mods\addon.asi") &&
                   pc.Text(@"Games\GTA6\mods\Kerosene\settings.ini") == "language=fr-FR\r\n" && pc.Records == "",
               "Darner: uninstalling takes both out and keeps settings");

            // A home the player picked.
            pc = new Pc("darner-home");
            own = pc.At(@"la\darner\mods");
            string home = pc.At(@"Games\Picked");
            pc.Put(@"la\darner\folders.txt", "DARNER_HOME=" + home + "\n");
            pc.Put(@"Games\Picked\darner-settings.txt", "A=1\nDARNER_NO_MODS=1\n");
            pc.Put(@"Games\Picked\mods\Kerosene.asi", stale);
            pc.Put(@"Games\Picked\mods\Kerosene\settings.ini", "language=fr-FR\r\n");
            pc.Put(@"Games\Picked\mods\Kerosene\places.ini", "mine");
            t = Only(pc, "Darner");
            Is(t.Mods == own && pc.Found.Identify(home).Mods == own, "Darner: a picked home still means Darner's own mods folder");
            p = pc.Do(release, Mode.Install, t);
            Is(Whole(t, release) && Files.Text(t.Settings).Contains("language=fr-FR") && pc.Text(@"la\darner\mods\Kerosene\places.ini") == "mine",
               "Darner: settings from the picked home come along");
            Is(pc.Text(@"Games\Picked\darner-settings.txt") == "A=1\nDARNER_MODS=1\n" && Backed(p, "A=1\nDARNER_NO_MODS=1\n") &&
                   !pc.Has(@"la\darner\darner-settings.txt"),
               "Darner: the picked home's darner-settings.txt, with a backup");
            Is(Files.Digest(pc.At(@"Games\Picked\mods\Kerosene.asi")) == Files.Digest(t.Asi), "Darner: the copy in the picked home is updated for older versions");
            Twice(pc, release, t, "Darner|vd|darner|" + own);

            pc = new Pc("darner-readonly");
            pc.Put(@"la\darner\darner-settings.txt", "A=1\n");
            t = Only(pc, "Darner");
            p = Locked(pc, release, t, pc.At(@"la\darner\darner-settings.txt"));
            Is(t.Installed && Says(p, "read-only") && pc.Text(@"la\darner\darner-settings.txt") == "A=1\n", "Darner: read-only darner-settings.txt stays, and it says so");

            pc = new Pc("darner-both");
            pc.Put(@"Games\G\Sub\darner.exe");
            pc.Put(@"Games\G\mods\Kerosene.asi", stale);
            pc.Put(@"Games\G\mods\Kerosene\settings.ini", "language=fr-FR\r\n");
            pc.Put(@"la\darner\mods\Kerosene\settings.ini", "language=de-DE\r\n");
            t = pc.Found.Identify(pc.At(@"Games\G\Sub\darner.exe"));
            pc.Do(release, Mode.Install, t);
            Is(Files.Digest(pc.At(@"Games\G\mods\Kerosene.asi")) == Files.Digest(t.Asi) && Files.Text(t.Settings).Contains("de-DE") &&
                   pc.Text(@"Games\G\mods\Kerosene\settings.ini").Contains("fr-FR"),
               "Darner: a copy one folder up, each with its own settings");

            // Vodka and Darner in one folder: the mods folder there is Vodka's.
            pc = new Pc("darner-vodka");
            pc.Put(@"Games\Two\vodka.exe");
            var v = pc.Found.Identify(pc.At(@"Games\Two"));
            pc.Do(release, Mode.Install, v);
            string line = "VODKA|larp|" + v.Root + "|" + v.Mods;
            t = pc.Found.Identify(pc.Put(@"Games\Two\darner.exe"));
            pc.Do(release, Mode.Install, t);
            Is(pc.Records.Contains(line) && pc.Records.Contains("Darner|vd|darner|"), "Darner: Vodka's copy in the same folder stays Vodka's");
            pc.Do(release, Mode.Remove, t);
            Is(File.Exists(v.Asi) && pc.Records.Contains(line), "Darner: uninstalling leaves Vodka's");
            pc.Do(release, Mode.Remove, v);
            Is(!File.Exists(v.Asi) && !File.Exists(v.Loader), "Vodka's still uninstalls whole");

            // Darner in a folder inside another emulator's: the mods folder there is that one's.
            foreach (string program in new[] { @"bin\larp.exe", "larp.exe", "bandaid.exe" })
            {
                pc = new Pc("darner-in-" + program.Replace('\\', '-'));
                pc.Put(@"Games\L\" + program);
                if (program == "larp.exe")
                    pc.Put(@"Games\L\vodka-launcher.exe");
                var l = pc.Found.Identify(pc.At(@"Games\L"));
                if (l.Loader != null)
                    File.WriteAllText(Directory.CreateDirectory(Path.GetDirectoryName(l.Loader)).FullName + @"\" + Path.GetFileName(l.Loader), "own loader");
                pc.Do(release, Mode.Install, l);
                string was = pc.Records.Trim(), files = pc.State();
                t = pc.Found.Identify(Path.GetDirectoryName(pc.Put(@"Games\L\darner\darner.exe")));
                Is(!t.Installed, "Darner: " + l.Name + "'s Kerosene isn't Darner's " + program);
                pc.Do(release, Mode.Install, t);
                Is(pc.Records.Contains(was), "Darner: " + l.Name + " is still known to the updater " + program);
                pc.Do(release, Mode.Remove, t);
                Is(Whole(l, release) && pc.Records.Trim() == was && files.Split('\n').All(f => pc.State().Contains(f)),
                   "Darner: uninstalling leaves all of " + l.Name + " " + program);
                pc.Do(release, Mode.Remove, l);
                Is(!File.Exists(l.Asi) && (l.Loader == null || Files.Text(l.Loader) == "own loader"), l.Name + " still uninstalls whole " + program);
            }

            // Installer 1.0.0 put Kerosene in the picked home.
            foreach (bool current in new[] { false, true })
                foreach (bool remove in new[] { true, false })
                {
                    var with = current ? release : old;
                    pc = new Pc("darner-before-" + current + remove);
                    home = pc.At(@"Games\Picked");
                    pc.Put(@"la\darner\folders.txt", "DARNER_HOME=" + home + "\n");
                    Directory.CreateDirectory(home);
                    pc.Do(with, Mode.Install, new Target("Darner", home, null, null, "F6"));
                    pc.Put(@"Games\Picked\mods\Kerosene\places.ini", "mine");
                    t = Only(pc, "Darner");
                    Is(t.Version == with.Tag && t.Elsewhere && pc.Records.Contains("|" + home + @"\mods"), "Darner: a copy in the picked home is seen " + with.Tag);
                    if (remove)
                    {
                        pc.Do(release, Mode.Remove, t);
                        Is(!pc.Has(@"Games\Picked\mods\Kerosene.asi") && pc.Has(@"Games\Picked\mods\Kerosene\places.ini") && pc.Records == "",
                           "Darner: and can be uninstalled " + with.Tag);
                    }
                    else
                    {
                        pc.Do(release, Mode.Update, t);
                        Is(Whole(t, release) && !t.Elsewhere && pc.Text(@"la\darner\mods\Kerosene\places.ini") == "mine",
                           "Darner: and an update moves it to Darner's own folder " + with.Tag);
                        Is(!Directory.Exists(pc.At(@"la\darner\mods\Kerosene\pricedown")) && !pc.Has(@"Games\Picked\mods\Kerosene\pricedown\a.png"),
                           "Darner: without files of an older Kerosene " + with.Tag);
                    }
                }

            // Settings of Darner's that can't be read don't hide other emulators.
            foreach (string bad in new[] { "none", "utf", "path", "locked" })
            {
                pc = new Pc("darner-unread-" + bad);
                pc.Put(@"Games\larp\bin\larp.exe");
                string note = pc.Put(@"la\darner\folders.txt", "DARNER_HOME=");
                if (bad == "utf")
                    File.WriteAllBytes(note, new byte[] { 0x44, 0xFF, 0xFE, 0xC3 });
                if (bad == "path")
                    pc.Env["DARNER_HOME"] = "C:\\a|b<c";
                using (bad == "locked" ? File.Open(note, FileMode.Open, FileAccess.Read, FileShare.None) : null)
                {
                    string seen = String.Join(", ", pc.Found.Find().Select(f => f.Name).OrderBy(f => f));
                    Is(seen == "Darner, LARP", "Darner: a setting that can't be read hides nothing " + bad + ": " + seen);
                }
            }

            pc = new Pc("darner-gone");
            pc.Env["DARNER_HOME"] = @"\\?\bad";
            Directory.CreateDirectory(pc.At(@"la\darner"));
            Is(Only(pc, "Darner").Mods == pc.At(@"la\darner\mods"), "Darner: a home that isn't a folder here is ignored");
        }

        // An update brings Kerosene's own themes and their guide up to date, and leaves the player's.
        static void CheckStockThemes(Release release, Release old)
        {
            const string themes = @"Games\L\mods\Kerosene\themes\";
            Func<string, Pc> make = name =>
            {
                var made = new Pc(name);
                made.Put(@"Games\L\bin\larp.exe");
                return made;
            };
            var pc = make("themes");
            var t = pc.Found.Identify(pc.At(@"Games\L"));
            pc.Do(old, Mode.Install, t);
            string guide = pc.Text(themes + "README.txt");
            pc.Put(themes + "Mine.ini", "name = Mine");
            var p = pc.Do(release, Mode.Update, t);
            Is(Whole(t, release) && Backed(p, guide) && !Says(p, "theme file") && pc.Text(themes + "Mine.ini") == "name = Mine",
               "an update brings Kerosene's own themes along");

            Is(!pc.Has(@"Games\L\mods\Kerosene\pricedown\a.png") && !pc.Has(@"Games\L\mods\Kerosene\pricedown\b.png"), "an update takes out files the new version doesn't have");

            pc = make("themes-changed");
            t = pc.Found.Identify(pc.At(@"Games\L"));
            pc.Do(old, Mode.Install, t);
            pc.Put(themes + "midnight_gold.ini", "name = My Gold");
            pc.Put(themes + "README.txt", "an older guide");
            pc.Put(@"Games\L\mods\Kerosene\pricedown\a.png", "mine");
            p = pc.Do(release, Mode.Update, t);
            Is(pc.Text(themes + "midnight_gold.ini") == "name = My Gold" && Says(p, "Kept your existing theme file") &&
                   Files.Digest(pc.At(themes + "README.txt")) == Files.Hash(release.Payload("larp").Data[@"Kerosene\themes\README.txt"]),
               "a theme the player changed stays, and the guide is always the new one");
            Is(pc.Text(@"Games\L\mods\Kerosene\pricedown\a.png") == "mine" && !pc.Has(@"Games\L\mods\Kerosene\pricedown\b.png"),
               "of the files the new version doesn't have, one the player changed stays");
        }

        // A launcher that runs would write its settings back over the change.
        static void CheckClosing(Release release, Release old)
        {
            var pc = new Pc("closing");
            Nerr7At(pc, @"Games\N");
            LuciaAt(pc, @"Games\DL");
            pc.Put(@"Games\S\Shadder.exe");
            pc.Put(@"Games\S\engine\shadder-v12-engine.exe");
            string before = pc.State();
            foreach (var pair in new[] { new[] { "Nerr 7", "Nerr" }, new[] { "DarlingLucia", "DarlingLucia Launcher" },
                                         new[] { "SHADDER", "Shadder" } })
            {
                var t = Only(pc, pair[0]);
                Target.Running = name => name == pair[1];
                bool stopped = false;
                try
                {
                    pc.Do(release, Mode.Install, t);
                }
                catch (IOException e)
                {
                    stopped = e.Message.Contains("Close " + pair[1]);
                }
                Target.Running = name => false;
                Is(stopped && pc.State() == before, pair[0] + ": it has to be closed first");
            }
            // All of them in one go.
            var all = pc.Found.Find();
            Apply(new Plan(pc.Found.Home, release, Mode.Install, all, none, true, false));
            Is(all.Count == 3 && all.All(t => t.Version == release.Tag), "all of them in one go");
        }
    }
}
