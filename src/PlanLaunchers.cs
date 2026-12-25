using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KeroseneSetup
{
    // What some launchers need besides Kerosene's files: their own switch for it, another place for the files, or an older
    // copy out of the way. The same as install.bat of Kerosene 0.15.0 does.
    sealed partial class Plan
    {
        const string ShadderAsi = "@shadder-asi", ShadderHook = "@shadder-hook";
        const int MaxFile = 128 * 1024 * 1024;

        // A launcher's own settings file. One that can't be changed stays as it is, and a note says what to do by hand.
        bool Flip(string path, byte[] now)
        {
            if (now != null && Files.Digest(path) == Files.Hash(now))
            {
                Batch.ExpectUnchanged(path);
                return true;
            }
            if (now == null || File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
                return false;
            Batch.Put(path, now);
            return true;
        }

        static byte[] Bytes(string path)
        {
            return File.Exists(path) ? Files.Read(path, MaxFile) : null;
        }

        // The player's settings, saves and themes from the folder used before. The files there stay.
        void Carry(Target t)
        {
            string ours;
            if (t.From == null || !(t.Carries || t.Moved))
                return;
            if (t.Carries)
            {
                Dictionary<string, string> before;
                ReceiptOf(t.From, out before);
                Copy(Path.Combine(t.From, "Kerosene"), Path.Combine(t.Mods, "Kerosene"), 0,
                     path => before.TryGetValue(path.Substring(t.From.Length + 1), out ours) && ours == Files.Digest(path));
                // The Workshop's record of its addons comes along, so their files do too.
                foreach (var item in Workshop.Records(t).Values.Where(
                             r => r.Type == "addon" && !ws.Remove.Contains(r.Id) && !ws.Install.Any(i => i.Id == r.Id)))
                    foreach (var file in item.Files)
                    {
                        string had = Files.Under(t.From, file.Path), put = Files.Under(t.Mods, file.Path);
                        Files.NoLinks(had);
                        if (File.Exists(had) && !File.Exists(put) && !Batch.Has(put))
                            Batch.Put(put, Files.Read(had, MaxFile));
                    }
                string ini = Path.Combine(t.From, "ViceHook.ini"), dest = Path.Combine(t.Mods, "ViceHook.ini");
                if (File.Exists(ini) && !File.Exists(dest) && !Batch.Has(dest))
                    Batch.Put(dest, Files.Read(ini, MaxFile));
                Batch.Notes.Add("Your settings from " + t.From + " come along. " + t.Name + " uses " + t.Mods + " now.");
            }
            if (Directory.Exists(t.From) &&
                Directory.EnumerateFiles(t.From, "*.asi").Any(f => !Files.CI.Equals(Path.GetFileName(f), "Kerosene.asi") &&
                                                                  !File.Exists(Path.Combine(t.Mods, Path.GetFileName(f))) &&
                                                                  !Batch.Has(Path.Combine(t.Mods, Path.GetFileName(f)))))
                Batch.Notes.Add("Other addons are still in " + t.From + ", where " + t.Name + " doesn't load them. Add them to " +
                                t.Mods + ".");
        }

        // What the installer put there itself, and is as it was, isn't the player's.
        void Copy(string from, string to, int depth, Func<string, bool> stock)
        {
            Files.NoLinks(from);
            Files.Require(depth < 16, "That folder is nested too deeply:\n" + from);
            foreach (string path in Directory.EnumerateFileSystemEntries(from))
            {
                var kind = File.GetAttributes(path);
                string dest = Path.Combine(to, Path.GetFileName(path));
                if ((kind & FileAttributes.ReparsePoint) != 0)
                    continue;
                if ((kind & FileAttributes.Directory) != 0)
                    Copy(path, dest, depth + 1, stock);
                else if (new FileInfo(path).Length > MaxFile)
                    Batch.Notes.Add("Too big to bring along, so copy it yourself: " + path);
                else if (!Batch.Has(dest) && !stock(path))
                    Batch.Put(dest, Files.Read(path, MaxFile));
            }
        }

        // ---- Darner ---------------------------------------------------------------------------------------------------
        void PrepareDarner(Target t)
        {
            foreach (string path in t.Settle)
            {
                bool there = File.Exists(path);
                var text = there ? Files.Text(path) : "DARNER_MENU_SETTINGS_VERSION=3\r\n";
                var on = Regex.Matches(text, @"(?im)^[ \t]*DARNER_MODS[ \t]*=[ \t]*([^\r\n]*?)[ \t]*\r?$");
                if (on.Count == 1 && on[0].Groups[1].Value == "1" && !Regex.IsMatch(text, @"(?im)^[ \t]*DARNER_NO_MODS[ \t]*="))
                    continue;
                bool done = Flip(path, Files.Utf8.GetBytes(SetOption(text, "DARNER_MODS", "1", "DARNER_NO_MODS")));
                Batch.Notes.Add(done ? "DARNER_MODS=1 goes in " + path + ". Darner v2026.12.08.01 needs it, and newer versions load mods without it."
                                     : "Can't change " + path + " (read-only). Only Darner v2026.12.08.01 needs DARNER_MODS=1 there.");
            }
        }

        // A Kerosene in another folder Darner reads. One beside darner.exe runs instead of the one in Darner's own folder, so
        // it's updated where it is, with its settings and addons.
        void PrepareOther(Target t, string mods, string arg)
        {
            if (!File.Exists(Path.Combine(mods, "Kerosene.asi")) || Targets.Any(o => Files.CI.Equals(o.Mods, mods)))
                return;
            string root = Path.GetDirectoryName(mods);
            bool first = Directory.Exists(arg) && Directory.EnumerateFiles(arg, "darner*.exe").Any();
            // Another emulator's too, with its program beside darner.exe: its own note for updates stays.
            bool foreign = Discovery.Shared(mods) ||
                           Action != Mode.Addons && records.Any(r => Files.CI.Equals(r.Split('|').Last().TrimEnd('\\'), mods) &&
                                                                     !Files.CI.Equals(r.Split('|')[0], t.Name));
            var other = new Target(t.Name, root, null, null, t.Key, t.Family, mods) { Programs = new string[0] };
            string runs = first ? "Darner loads the Kerosene in " + mods + " first, with the settings, addons and themes there." : null;
            if (Action == Mode.Addons)
            {
                if (first)
                    Batch.Notes.Add(runs + " Add them there if they don't show up.");
                return;
            }
            Dictionary<string, string> existing;
            string receipt = ReceiptOf(mods, out existing), hash;
            if (Action == Mode.Remove)
            {
                if (!foreign && existing.TryGetValue("Kerosene.asi", out hash) && Files.Digest(other.Asi) == hash)
                {
                    other.CheckClosed();
                    Forget(mods);
                    Remove(other, existing, receipt);
                }
                else
                    Batch.Notes.Add("Another Kerosene stays in " + mods + ". Delete Kerosene.asi there if you don't want it.");
                return;
            }
            Files.NoLinks(mods);
            other.CheckClosed();
            Files.Require(!Release.Valid(other.Version) || Release.Compare(other.Version, release.Tag) <= 0,
                          "A newer version is installed. Check for updates first.\n" + mods);
            CheckDuplicates(other);
            var manifest = new List<string>();
            PutPackage(other, release.Payload(other.Family), existing, manifest);
            // Its loader and what else is kept for uninstalling it.
            manifest.AddRange(existing.Where(e => e.Key.StartsWith("@")).Select(e => e.Key + "|" + e.Value));
            if (!foreign || existing.Count > 0)
                Batch.Put(receipt, Files.Utf8.GetBytes(String.Join("\n", manifest)));
            if (!foreign)
            {
                Forget(mods);
                records.Add(t.Name + "|vd|" + arg + "|" + mods);
            }
            Batch.Notes.Add(first ? runs + " It's updated too."
                                  : "The Kerosene in " + mods + " is updated too. Only older versions of Darner read it.");
        }

        // ---- A launcher that needs no loader --------------------------------------------------------------------------
        // ViceHook's loader from an older install goes, and what it replaced comes back. Anyone else's stays.
        bool TakeLoader(string loader, Package package, Dictionary<string, string> before, bool logged)
        {
            string had = Files.Digest(loader), ours, saved;
            if (had == null || !(logged || had == Files.Hash(package.Loader) || HookRelease.VersionOf(loader) != null ||
                                 before.TryGetValue("@loader", out ours) && ours == had))
                return false;
            Batch.Put(loader, before.TryGetValue("@original", out saved) ? Original(saved) : null);
            return true;
        }

        // LARP-More-Better starts what's in mods itself.
        bool PrepareNative(Target t, Package package, Dictionary<string, string> before)
        {
            // Without notes of the installer's, ViceHook's log tells whose loader it is.
            if (!TakeLoader(Path.Combine(t.Root, @"bin\xinput1_4.dll"), package, before,
                            before.Count == 0 && File.Exists(Path.Combine(t.Mods, "ViceHookLoader.log"))))
                return false;
            Batch.Notes.Add("LARP-More-Better loads its mods folder itself, so ViceHook's older loader in its bin folder goes.");
            return true;
        }

        // ---- Nerr 7 ---------------------------------------------------------------------------------------------------
        // Nerr 7 doesn't start while the older copy and its loader are still there. Its Kerosene folder stays.
        void PrepareNerr(Target t, Package package)
        {
            Dictionary<string, string> before;
            string receipt = ReceiptOf(t.From, out before), loader = Path.Combine(t.Root, @"bin\xinput1_4.dll");
            bool moved = false;
            foreach (string name in new[] { "Kerosene.asi", "ViceHook.dll" })
            {
                string path = Path.Combine(t.From, name);
                if (!File.Exists(path))
                    continue;
                Batch.Put(path, null);
                moved = true;
            }
            // ViceHook's log stays when the older copy goes, and says nothing about a loader put there since.
            moved |= TakeLoader(loader, package, before, File.Exists(Path.Combine(t.From, "ViceHookLoader.log")) &&
                                                             (before.Count > 0 || File.Exists(Path.Combine(t.From, "ViceHook.dll"))));
            if (File.Exists(receipt))
                Batch.Put(receipt, null);
            Forget(t.From);
            if (moved)
                Batch.Notes.Add("Nerr 7 has a folder of its own for Kerosene and needs no loader. The older copy moves out, or Nerr wouldn't start.");
            var file = Bytes(t.Switch);
            var now = Launchers.Nerr(file, true);
            if (!Flip(t.Switch, now))
                Batch.Notes.Add("One more step: turn Kerosene on in Nerr's Mods page. The installer can't change " + t.Switch + ".");
            else if (now != file)
                Batch.Notes.Add("Kerosene is switched on in Nerr: trainer = kerosene in options.ini. Its Mods page has the same switch.");
        }

        // ---- SHADDER --------------------------------------------------------------------------------------------------
        // SHADDER 12 brings a Kerosene of its own in engine\mods-optional. Null when this one doesn't.
        static string SpareShadder(Target t, string file)
        {
            string folder = Path.Combine(t.Root, "mods-optional");
            return t.Name == "SHADDER" && File.Exists(Path.Combine(folder, "Kerosene.asi")) ? Path.Combine(folder, file) : null;
        }

        // Its launcher copies that one over engine\mods at every Play, or deletes Kerosene there, by its Mod Menu setting. So
        // this version goes there too, and the Mod Menu is set to Kerosene.
        void PrepareShadder(Target t, Package package, Dictionary<string, string> previous, List<string> manifest)
        {
            string stray = Path.Combine(t.Root, "xinput1_4.dll");
            if (File.Exists(stray) && (Files.Digest(stray) == Files.Hash(package.Loader) || HookRelease.VersionOf(stray) != null))
            {
                Batch.Put(stray, null);
                Batch.Notes.Add("SHADDER loads its mods folder itself. The loader beside its engine goes, or ViceHook would start twice.");
            }
            if (SpareShadder(t, "") == null)
            {
                if (File.Exists(Path.Combine(t.Mods, "worldsmith.dll")))
                    Batch.Notes.Add("SHADDER's own trainer, worldsmith, also opens on RB and D-pad left. Switch it off in SHADDER's Launcher > Mods, " +
                                    "or give Kerosene another combo in Settings > Hotkeys.");
                return;
            }
            // A newer ViceHook that's kept stays the one SHADDER starts.
            byte[] hook = package.Data["ViceHook.dll"];
            if (HookRelease.Newer(HookRelease.VersionOf(t.Hook), HookRelease.VersionOf(hook)))
                hook = Files.Read(t.Hook, MaxFile);
            Spare(SpareShadder(t, "Kerosene.asi"), ShadderAsi, package.Data["Kerosene.asi"], previous, manifest);
            Spare(SpareShadder(t, "ViceHook.dll"), ShadderHook, hook, previous, manifest);

            // Before its first start there's no file for this version: its launcher takes the last one's, and so does this.
            string from = t.Switch;
            if (!File.Exists(from))
                from = Directory.EnumerateFiles(Path.GetDirectoryName(from), "shadder-v*.ini")
                           .OrderBy(f => Double.Parse("0" + Regex.Replace(Path.GetFileNameWithoutExtension(f), @"\D", "")))
                           .LastOrDefault() ?? from;
            var file = Bytes(from);
            var now = Launchers.Shadder(file, true);
            Files.Require(Flip(t.Switch, now), "The installer can't change this file. It's read-only or not plain text:\n" + t.Switch);
            if (now != file || from != t.Switch)
                Batch.Notes.Add("SHADDER's Mod Menu is set to Kerosene, so its launcher keeps this version. That switches worldsmith off: SHADDER runs one of the two.");
        }

        void Spare(string path, string key, byte[] bytes, Dictionary<string, string> previous, List<string> manifest)
        {
            string old = Files.Digest(path), hash = Files.Hash(bytes), ours, prior;
            if (old != null && old != hash && !(previous.TryGetValue(key, out ours) && ours == old))
            {
                KeepOriginal(path, old);
                manifest.Add(key + "-original|" + old);
            }
            else if (previous.TryGetValue(key + "-original", out prior))
                manifest.Add(key + "-original|" + prior);
            if (old != hash || previous.ContainsKey(key))
                manifest.Add(key + "|" + hash);
            Batch.Put(path, bytes);
        }

        // ---- DarlingLucia ---------------------------------------------------------------------------------------------
        void PrepareLucia(Target t)
        {
            // Its Add-ons page switches a file off by its name. This install switches it on again.
            foreach (string file in new[] { t.Asi + ".disabled", t.Hook + ".disabled" })
                if (File.Exists(file))
                {
                    Batch.Put(file, null);
                    Batch.Notes.Add("A switched-off copy goes: " + file);
                }
            if (HookRelease.VersionOf(Path.Combine(t.Root, @"bin\xinput1_4.dll")) != null)
                Batch.Notes.Add("DarlingLucia doesn't need the loader in its bin folder. You can delete xinput1_4.dll there.");
            const string again = " and close it, then repair Kerosene here. The installer switches mods on in its settings.";
            if (!File.Exists(t.Switch))
            {
                Batch.Notes.Add("One more step: start DarlingLucia Launcher once, wait for \"Profile switched to AUTO\"" + again);
                return;
            }
            if (File.Exists(Path.Combine(Path.GetDirectoryName(t.Switch), "launcher-settings.pending")))
            {
                Batch.Notes.Add("One more step: DarlingLucia is saving a change of its own. Start DarlingLucia Launcher" + again);
                return;
            }
            var file2 = Bytes(t.Switch);
            var now = Launchers.Lucia(file2);
            if (!Flip(t.Switch, now))
                Batch.Notes.Add("One more step: with DarlingLucia closed, change \"allowNativeMods\": false to true in " + t.Switch +
                                ". The installer can't change it (read-only or damaged?).");
            else if (now != file2)
                Batch.Notes.Add("DarlingLucia's mods are switched on: \"allowNativeMods\" in its settings.");
        }

        // ---- Uninstalling: the launcher's switch goes back too --------------------------------------------------------
        void RemoveSwitch(Target t, Dictionary<string, string> owned)
        {
            if (t.Name == "Nerr 7" && File.Exists(t.Switch) && !Flip(t.Switch, Launchers.Nerr(Bytes(t.Switch), false)))
                Batch.Notes.Add("Turn Kerosene off in Nerr's Mods page. The installer can't change " + t.Switch + ".");
            if (t.Name == "DarlingLucia")
                Batch.Notes.Add("DarlingLucia still loads mods, for others you have.");
            if (SpareShadder(t, "") == null)
                return;
            foreach (var pair in new[] { new[] { ShadderAsi, "Kerosene.asi" }, new[] { ShadderHook, "ViceHook.dll" } })
            {
                string path = SpareShadder(t, pair[1]), ours, original;
                if (owned.TryGetValue(pair[0], out ours) && Files.Digest(path) == ours)
                    Batch.Put(path, owned.TryGetValue(pair[0] + "-original", out original) ? Original(original) : null);
            }
            if (!File.Exists(t.Switch))
                return;
            var file = Bytes(t.Switch);
            var now = Launchers.Shadder(file, false);
            Files.Require(Flip(t.Switch, now), "The installer can't change this file. It's read-only or not plain text:\n" + t.Switch);
            if (now != file)
                Batch.Notes.Add("SHADDER's Mod Menu is off now. Pick another one in SHADDER's Launcher > Mods.");
        }
    }
}
