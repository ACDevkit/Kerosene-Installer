using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KeroseneSetup
{
    enum Mode
    {
        Install,
        Update,
        Repair,
        Addons,
        Remove
    }

    // Only known package paths are eligible for uninstall. Never execute a path from a receipt.
    sealed partial class Plan
    {
        public readonly Batch Batch;
        public readonly List<Target> Targets;
        public readonly Mode Action;
        readonly string home;
        readonly Release release;
        readonly List<Addon> addons;
        readonly List<Theme> themes;
        readonly Theme wear;
        readonly WorkshopChanges ws;
        long pendingSequence;
        readonly bool? updates, workshop;
        readonly List<string> records;

        internal static string Id(string mods)
        {
            return Files.Hash(Files.Utf8.GetBytes(mods.ToUpperInvariant()));
        }

        // What the installer put into a mods folder: a path or a name of its own, and the file's hash.
        string ReceiptOf(string mods, out Dictionary<string, string> owned)
        {
            string receipt = Files.Under(home, @"Receipts\" + Id(mods) + ".txt");
            owned = new Dictionary<string, string>(Files.CI);
            foreach (var line in Files.Text(receipt).Split('\n'))
            {
                string[] pair = line.Trim().Split('|');
                if (pair.Length == 2 && Regex.IsMatch(pair[1], "^[a-f0-9]{64}$"))
                    owned[pair[0]] = pair[1];
            }
            return receipt;
        }

        // ViceHook on its own: Kerosene, addons and settings aren't part of this. What the installer put in stays its to
        // remove, and what it didn't stays someone else's.
        internal static Batch UpdateHook(string home, Target t, HookRelease hook)
        {
            Files.NoLinks(t.Mods);
            t.CheckClosed();
            Files.Require(!hook.TooOld(t), t.Name + " needs ViceHook " + t.NeedsHook + " or newer. The newest one out is " + hook.Tag + ", so nothing was changed.");
            var batch = new Batch(home);
            string receipt = Files.Under(home, @"Receipts\" + Id(t.Mods) + ".txt"), had = Files.Text(receipt), own = had;
            Action<string, string, byte[]> put = (key, path, bytes) =>
            {
                Files.NoLinks(path);
                string old = Files.Digest(path), hash = Files.Hash(bytes);
                batch.Put(path, bytes);
                if (old != null)
                    own = own.Replace(key + "|" + old, key + "|" + hash);
                else if (own.Length > 0 && !Regex.IsMatch(own, "(?im)^" + Regex.Escape(key) + @"\|"))
                    own = own.TrimEnd('\r', '\n') + "\n" + key + "|" + hash;
                else
                    own = Regex.Replace(own, "(?im)^(" + Regex.Escape(key) + @"\|)[a-f0-9]{64}", m => m.Groups[1].Value + hash);
            };
            if (hook.Check(t) != HookState.Current)
                put("ViceHook.dll", t.Hook, hook.Dll);
            if (hook.OldLoader(t))
                put("@loader", t.Loader, hook.Loader);
            string spare = SpareShadder(t, "ViceHook.dll");
            if (spare != null && HookRelease.Newer(hook.Tag, HookRelease.VersionOf(spare)))
                put(ShadderHook, spare, hook.Dll);
            if (own != had)
                batch.Put(receipt, Files.Utf8.GetBytes(own));
            return batch;
        }

        internal static string SetOption(string input, string key, string value, string remove)
        {
            string nl = input.Contains("\r\n") ? "\r\n" : "\n";
            var lines = input.Replace("\r\n", "\n").Split('\n').ToList();
            lines.RemoveAll(s => Regex.IsMatch(s,
                                               @"^\s*(" + key + (remove == null ? "" : "|" + remove) + @")\s*=",
                                               RegexOptions.IgnoreCase));
            while (lines.Count > 0 && lines.Last() == "")
                lines.RemoveAt(lines.Count - 1);
            lines.Add(key + "=" + value);
            return String.Join(nl, lines) + nl;
        }

        public static bool ReadOption(Target t, string key, bool fallback)
        {
            var matches = Regex.Matches(t.Text(t.Settings), @"(?im)^\s*" + Regex.Escape(key) + @"\s*=\s*(\d+)");
            return matches.Count == 0 ? fallback : matches[matches.Count - 1].Groups[1].Value != "0";
        }

        public static bool CheckEnabled(Target t, bool addon = false)
        {
            string key = addon ? "workshop_auto_addons" : "update_check";
            var matches = Regex.Matches(t.Text(t.Settings), @"(?im)^\s*" + key + @"\s*=\s*(\d+)");
            return matches.Count == 0 ? !addon : matches[matches.Count - 1].Groups[1].Value != "0";
        }

        public Plan(string setupHome, Release source, Mode action, IEnumerable<Target> selected,
                    List<Addon> packages, bool? keepUpdated, bool? autoAddons = null,
                    List<Theme> looks = null, Theme wearing = null, WorkshopChanges picks = null)
        {
            Action = action;
            Targets = selected.ToList();
            home = setupHome;
            release = source;
            Batch = new Batch(home);
            addons = packages;
            themes = looks ?? new List<Theme>();
            wear = wearing;
            ws = picks ?? new WorkshopChanges();
            updates = keepUpdated;
            workshop = autoAddons;
            Files.Require(Targets.Count > 0 &&
                              Targets.Select(t => t.Mods).Distinct(Files.CI).Count() == Targets.Count,
                          "Choose distinct installations.");
            Files.Require(action != Mode.Addons || packages.Count + themes.Count > 0 || !ws.Empty,
                          "Add at least one addon or theme.");
            Files.Require(action != Mode.Remove || packages.Count + themes.Count == 0 && ws.Empty,
                          "Uninstall can't add addons or themes.");
            Files.Require(wear == null || ws.Wear == null, "Choose one theme to start in.");
            Files.Require(wear == null || themes.Contains(wear), "Choose a theme from the list.");
            Addon.Validate(addons);
            Theme.Validate(themes);
            string reg = Path.Combine(Path.GetDirectoryName(home), "installs.txt");
            if (action != Mode.Addons)
                records =
                    Files.Text(reg).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (var target in Targets)
            {
                Prepare(target);
                foreach (var other in target.Also)
                    PrepareOther(target, other.Key, other.Value);
            }
            if (action != Mode.Addons)
                Batch.Put(reg,
                          Files.Utf8.GetBytes(records.Count == 0 ? "" : String.Join("\r\n", records) + "\r\n"));
        }

        void Prepare(Target t)
        {
            Files.NoLinks(t.Mods);
            t.CheckClosed();
            if (Action == Mode.Addons)
            {
                // What decides whether these addons suit this copy, though the installer leaves it alone (from Setup 0.1.5).
                Batch.ExpectUnchanged(t.Asi);
                Batch.ExpectUnchanged(t.Hook);
                Batch.ExpectUnchanged(Files.Under(t.Mods, @"Kerosene\version.txt"));
            }
            t.Refresh();
            if (Action != Mode.Install)
                Files.Require(t.Installed, "No Kerosene.asi in " + t.Mods);
            TakeSecond(t);
            if (Action == Mode.Addons)
            {
                Files.Require(File.Exists(t.Hook),
                              "ViceHook is missing. Repair Kerosene before installing addons.");
                AddPlugins(t);
                AddThemes(t);
                AddWorkshop(t, t.Version);
                Settings(t, null, null, false);
                return;
            }
            Dictionary<string, string> existing;
            string receipt = ReceiptOf(t.Mods, out existing);
            Forget(t.Mods);
            if (Action == Mode.Remove)
            {
                // Darner can have Kerosene only in another folder: PrepareOther takes that one out.
                if (File.Exists(t.Asi))
                    Remove(t, existing, receipt);
                return;
            }
            Files.Require(!t.TooNew(release.Tag), t.Name + " needs Kerosene " + t.Since + " or newer. This one is " + release.Tag +
                                                      ". Check for updates first.");
            var package = release.Payload(t.Family);

            if (t.Installed && Release.Valid(t.Version))
            {
                int compare = Release.Compare(t.Version, release.Tag);
                Files.Require(compare <= 0,
                              "A newer version is installed. Check for updates first.\n" + t.Mods);
                if (Action == Mode.Repair)
                    Files.Require(compare == 0, "Choose Update to move this copy to " + release.Tag + ".");
                if (Action == Mode.Update)
                    Files.Require(compare < 0 || t.Elsewhere, "No newer version selected for " + t.Name + ".");
            }
            var manifest = new List<string>();
            PutPackage(t, package, existing, manifest);
            if (t.Loader != null)
                PrepareLoader(t, package, existing, manifest);
            AddThemes(t);
            AddWorkshop(t, release.Tag);
            Settings(t, updates, workshop, true);
            if (t.Name == "Darner")
                PrepareDarner(t);
            if (t.Name == Discovery.Bogdy)
                PrepareBogdy(t, existing, manifest);
            if (t.Name == "SHADDER")
                PrepareShadder(t, package, existing, manifest);
            if (t.Name == "Nerr 7")
                PrepareNerr(t, package);
            if (t.Name == "DarlingLucia")
                PrepareLucia(t);
            if (t.Name == "Tequila")
                TakeTequila(t);
            if (t.Name == "Coroq")
                PrepareCoroq(t);
            else if (t.Arg != null || Regex.IsMatch(t.Name, "^(vodka|Tequila)", RegexOptions.IgnoreCase))
                TakeSwitchedOff(t);
            if (t.Name == Discovery.Hooked)
                PrepareHooked(t, package, existing);
            if (t.Name == "Kestrel Next")
                Batch.Notes.Add("Kestrel Next 0.40 and newer start their Native version, which keeps all mods off, Kerosene too. For Kerosene, start the game with start-kestrel-classic.cmd in its folder. That version has saves of its own.");
            if (t.Name == "Tequila" && File.Exists(Path.Combine(t.Mods, "all-off.txt")))
                Batch.Notes.Add("One more step: mods are switched off in Tequila. Switch them on in its launcher's Mods page.");
            if (t.Strange)
                Batch.Notes.Add("Kerosene hasn't been tried with this emulator, but it's made like LARP's and should work. The message at the start of the game names the menu's key. If anything is wrong, uninstall Kerosene here.");
            if (t.First != null && !Files.CI.Equals(t.First, t.Mods) &&
                File.Exists(Path.Combine(t.First, "ViceHook.dll")))
                Batch.Notes.Add("The Americas Launcher loads mods from this folder first, and it has its own Kerosene. " +
                                "Update that one too, or remove it: " + t.First);
            if (Regex.IsMatch(t.Root, @"\\target\\release$", RegexOptions.IgnoreCase))
                Batch.Notes.Add(t.Name + " was built from source. If a rebuild clears its folder, install Kerosene again.");
            string above = Path.Combine(Path.GetDirectoryName(t.Root) ?? t.Root, @"mods\ViceHook.dll");
            if ((Regex.IsMatch(t.Name, "^(vodka|Tequila)", RegexOptions.IgnoreCase) || t.Name == "LARP-More-Better" && Discovery.MoreBetter(t.Root) != null) &&
                File.Exists(above))
                Batch.Notes.Add("There's another ViceHook one folder up, and it starts instead of this one. Move that mods folder away: " +
                                Path.GetDirectoryName(above));
            if (t.Name == "Nerr")
                Batch.Notes.Add("In Nerr disable its own local DLL/ASI loader to avoid loading twice.");
            if (t.Name == "LARP-More-Better")
                PrepareNative(t, package, existing);
            Batch.Put(receipt, Files.Utf8.GetBytes(String.Join("\n", manifest)));
            string arg = t.Arg != null         ? t.Arg
                         : t.Name == "MiniXS"  ? "minixs"
                         : t.Name == "Darner"  ? "darner"
                         // By its mods folder: Kerosene's own installer took victory*.exe for the shared VIctory folder.
                         : t.Name == Discovery.Bogdy ? t.Mods
                         : t.Name == "VIctory / foxhound / Ocean Drive" ? "victory"
                         : t.Name == "SHADDER" ? Path.GetDirectoryName(t.Root)
                                               : t.Root;
            // "CNF" is what Kerosene's own installer writes down for CNF 2.0.
            records.Add((t.Name == Discovery.Cnf2 ? "CNF" : t.Name) + "|" +
                        // Leila's own copy goes by its folder, which Kerosene's installer takes for one of VIctory's kind.
                        (t.Name == "Leila" && t.Arg == t.Mods ? "vd"
                         : t.Name == "MiniXS" || t.Name == "DarlingLucia" || t.Arg != null ? "any"
                         : t.Family == "larp" ? "larp"
                                              : "vd") +
                        "|" + arg + "|" + t.Mods);
            AddPlugins(t);
            Carry(t);
        }

        void Forget(string mods)
        {
            records.RemoveAll(r => Files.CI.Equals(r.Split('|').Last().TrimEnd('\\'), mods));
        }

        // Kerosene's own themes, which players change.
        static bool Changeable(string key)
        {
            return key.StartsWith(@"Kerosene\themes\", StringComparison.OrdinalIgnoreCase) &&
                   !Files.CI.Equals(key, @"Kerosene\themes\README.txt");
        }

        // Kerosene and ViceHook, with what comes in their folder.
        void PutPackage(Target t, Package package, Dictionary<string, string> existing, List<string> manifest)
        {
            // What an older release had and this one doesn't, as it was put there.
            foreach (var gone in existing.Where(e => e.Key.StartsWith(@"Kerosene\") && Package.Known(e.Key) && !package.Data.ContainsKey(e.Key)))
            {
                string path = Files.Under(t.Mods, gone.Key);
                Files.NoLinks(path);
                if (Files.Digest(path) == gone.Value)
                    Batch.Put(path, null);
            }
            var before = new Dictionary<string, string>();
            if (t.Carries)
                ReceiptOf(t.From, out before);
            foreach (var file in package.Data)
            {
                string dest = Files.Under(t.Mods, file.Key);
                Files.NoLinks(dest);
                // One of Kerosene's themes that the player changed, in the folder used before: Carry brings theirs.
                string mine = t.Carries && Changeable(file.Key) ? Files.Digest(Path.Combine(t.From, file.Key)) : null, was;
                if (mine != null && mine != Files.Hash(file.Value) && !(before.TryGetValue(file.Key, out was) && was == mine))
                {
                    Batch.Notes.Add("Kept your existing theme file: " + file.Key);
                    continue;
                }
                string hash = Files.Hash(file.Value);
                string old = Files.Digest(dest);
                if (old != null && old != hash)
                {
                    if (file.Key == "ViceHook.dll" &&
                        HookRelease.Newer(HookRelease.VersionOf(dest), HookRelease.VersionOf(file.Value)))
                    {
                        Batch.ExpectUnchanged(dest);
                        Batch.Notes.Add("Kept ViceHook " + HookRelease.VersionOf(dest) + " on " + t.Name +
                                        ". It's newer than the one that comes with Kerosene " + release.Tag + ".");
                        if (existing.ContainsKey(file.Key) && existing[file.Key] == old)
                            manifest.Add(file.Key + "|" + old);
                        continue;
                    }
                    if (file.Key == "Kerosene.asi" &&
                        (t.Version == release.Tag || t.Version == "unknown" ||
                         !existing.ContainsKey(file.Key) || existing[file.Key] != old))
                        Batch.Warnings.Add(
                            t.Name +
                            " has a different or unmanaged build of Kerosene. Replacing it could remove custom features. Back it up separately if you want to keep playing that build.");
                    if (file.Key == "ViceHook.dll")
                        Batch.Warnings.Add(t.Name + " has a different ViceHook.dll. Other plugins may use it.");
                    // A theme the player changed stays. One that is as the installer put it, and the folder's guide, are Kerosene's.
                    string ours;
                    if (Changeable(file.Key) &&
                        !(existing.TryGetValue(file.Key, out ours) && ours == old))
                    {
                        Batch.Notes.Add("Kept your existing theme file: " + file.Key);
                        continue;
                    }
                }
                Batch.Put(dest, file.Value);
                if (file.Key != "ViceHook.dll" || old == null || existing.ContainsKey(file.Key))
                    manifest.Add(file.Key + "|" + hash);
            }
            Batch.Put(Files.Under(t.Mods, @"Kerosene\version.txt"), Files.Utf8.GetBytes(release.Tag + "\r\n"));
        }

        // One write of settings.ini for the update choices and the theme to start in.
        void Settings(Target t, bool? check, bool? auto, bool menu)
        {
            string original = t.Text(t.Settings), settings = original;
            if (check.HasValue)
                settings = SetOption(settings, "update_check", check.Value ? "1" : "0", null);
            if (auto.HasValue)
                settings = SetOption(settings, "workshop_auto_addons", auto.Value ? "1" : "0", null);
            // Kerosene picks its own keys there since 0.15.0.
            if (menu && t.Name == Discovery.Bogdy && Release.Compare(release.Tag, Release.NewLaunchers) < 0)
                for (int i = 0; i < BogdyKeys.GetLength(0); i++)
                    if (!Regex.IsMatch(settings, @"(?im)^\s*" + BogdyKeys[i, 0] + @"\s*=\s*(?!auto\s*$)\S"))
                        settings = SetOption(settings, BogdyKeys[i, 0], BogdyKeys[i, 1], null);
            // The menu's Workshop switch, only with Kerosene itself (as Setup 0.1.5): adding addons leaves them be.
            if (menu && ws.Consent.HasValue)
            {
                settings = SetOption(settings, "workshop_consent", ws.Consent.Value ? "1" : "0", null);
                if (ws.Consent.Value)
                    settings = SetOption(settings, "workshop_enabled", "1", null);
            }
            if (pendingSequence > 0)
                settings = SetOption(settings, "workshop_sequence", pendingSequence.ToString(), null);
            if (wear != null || ws.Wear != null)
            {
                settings = SetOption(settings, "theme_file", wear != null ? wear.Key : ws.Wear, null);
                // Otherwise the 2026 holiday edition starts once in the Christmas theme, over the player's choice.
                settings = SetOption(settings, "holiday_2026", "1", null);
            }
            if (settings != original)
                Batch.Put(t.Settings, Files.Utf8.GetBytes(settings));
        }

        void AddThemes(Target t)
        {
            foreach (var theme in themes)
            {
                bool replaced = false;
                foreach (var entry in theme.Data)
                {
                    string dest = Files.Under(t.Mods, @"Kerosene\themes\" + entry.Key);
                    Files.NoLinks(dest);
                    Files.Require(!Batch.Has(dest),
                                  "The theme \"" + theme.Name + "\" uses the name of one of Kerosene's own themes. Rename its file or folder.");
                    var before = Files.Digest(dest);
                    if (before != null && before != Files.Hash(entry.Value))
                        replaced = true;
                    Batch.Put(dest, entry.Value);
                }
                if (replaced)
                    Batch.Warnings.Add("Replace the theme \"" + theme.Name + "\" in " + t.Name +
                                       "? The app backs up the current files first.");
            }
        }

        // Workshop items, as the menu's Workshop installs them (workshop.cpp beginInstall and beginRemove): its folder
        // for a theme, the mods folder's paths for an addon, the player's own settings kept, and the record of every file
        // in Kerosene\workshop\installed.json, so the menu updates and removes them later.
        void AddWorkshop(Target t, string kerosene)
        {
            pendingSequence = 0;
            if (ws.Empty)
                return;
            var root = Workshop.Installed(t);
            var records = Workshop.Records(root);
            object itemsObj;
            var items = root.TryGetValue("items", out itemsObj) && itemsObj is Dictionary<string, object>
                            ? (Dictionary<string, object>)itemsObj
                            : new Dictionary<string, object>();
            // Which Workshop item owns each file: one item never takes another's (from Setup 0.1.5).
            var owners = new Dictionary<string, string>(Files.CI);
            foreach (var r in records.Values)
                foreach (var f in r.Files)
                    owners[f.Path] = r.Id;
            foreach (var it in ws.Install)
            {
                string why = Workshop.Incompatible(it, kerosene);
                Files.Require(why == null, it.Name + " can't go in " + t.Name + ". " + why +
                                               (Release.Valid(kerosene) && Release.Compare(kerosene, Workshop.Oldest) < 0
                                                    ? " Update Kerosene there first." : ""));
                var revoked = ws.Catalog == null ? null : ws.Catalog.RevokedFor(it.Id, it.Version);
                Files.Require(revoked == null, it.Name + " was taken off the Workshop: " + (revoked == null ? "" : revoked.Reason));
                if (it.Targets.Count > 0 && !it.Targets.Contains(t.Family))
                    Batch.Notes.Add(it.Name + " is made for the " + String.Join(" and ", it.Targets) + " download of Kerosene. " +
                                    t.Name + " uses the " + t.Family + " one, so it may not work there.");
                WorkshopRecord old;
                records.TryGetValue(it.Id, out old);
                Files.Require(old == null || old.Type == it.Type,
                              "Another kind of Workshop item already uses the name " + it.Id + " in " + t.Name + ".");
                if (old != null)
                    Files.Require(Workshop.Compare(old.Version, it.Version) <= 0,
                                  t.Name + " has " + it.Name + " " + old.Version + ", newer than the Workshop's " + it.Version +
                                      ". The app won't go back to an older version.");
                var owned = new Dictionary<string, WorkshopFile>(Files.CI);
                if (old != null)
                    foreach (var f in old.Files)
                        owned[f.Path] = f;
                var data = ws.Data[it.Id];
                var targets = new HashSet<string>(Files.CI);
                bool adopt = false;
                var record = new List<object>();
                foreach (var f in it.Files)
                {
                    string rel = Workshop.Target(it, f.Path), dest = Files.Under(t.Mods, rel), owner;
                    Files.NoLinks(dest);
                    Files.Require(!owners.TryGetValue(rel, out owner) || owner == it.Id,
                                  it.Name + " has a file that belongs to the Workshop item " + owner + " in " + t.Name + ": " + rel);
                    Files.Require(data[f.Path].LongLength == f.Size && Files.Hash(data[f.Path]) == f.Sha,
                                  it.Name + " changed since it was downloaded. Review again.");
                    if (it.IsAddon)
                        Addon.CheckPlugin(rel, data[f.Path]);
                    targets.Add(rel);
                    bool exists = File.Exists(dest), mine = owned.ContainsKey(rel);
                    if (exists && !mine)
                        adopt = true;
                    bool keep = false;
                    if (it.IsAddon && Workshop.Config(rel) && exists)
                    {
                        string current = Files.Digest(dest), before = mine ? owned[rel].Sha : null;
                        keep = current == f.Sha || !mine || current != before;
                        if (keep && current != f.Sha)
                            Batch.Notes.Add("Kept your own " + rel + " in " + t.Name + ".");
                    }
                    Files.Require(!Batch.Has(dest), it.Name + " and another addon or theme both have " + rel + ".");
                    if (!keep)
                        Batch.Put(dest, data[f.Path]);
                    record.Add(new Dictionary<string, object> { { "path", rel }, { "sha256", f.Sha }, { "size", f.Size } });
                }
                if (adopt)
                    Batch.Warnings.Add(it.Name + " is already in " + t.Name + ", put there by hand. The app replaces it, " +
                                       "and the Workshop looks after it from now on.");
                if (old != null)
                    foreach (var f in old.Files.Where(f => !targets.Contains(f.Path)))
                        RemoveRecorded(t, it.IsAddon, f);
                items[it.Id] = new Dictionary<string, object> {
                    { "type", it.Type }, { "version", it.Version }, { "name", it.Name }, { "source", "workshop" },
                    { "installed", Workshop.Today() }, { "auto_update", old == null || old.AutoUpdate }, { "files", record.ToArray() } };
            }
            foreach (var id in ws.Remove)
            {
                WorkshopRecord old;
                if (!records.TryGetValue(id, out old))
                    continue;
                foreach (var f in old.Files)
                    RemoveRecorded(t, old.Type == "addon", f);
                items.Remove(id);
            }
            CheckNeeds(t, kerosene, items);
            root["kerosene_workshop_installed"] = 1;
            root["items"] = items;
            string json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 4 << 20 }.Serialize(root);
            Batch.Put(Workshop.InstalledPath(t), Files.Utf8.GetBytes(json));
            CacheCatalog(t);
        }

        // What the addons here need once this is done: a conflict stops the install; a missing or too old requirement is
        // a note, since the game starts an addon only once what it needs is there.
        void CheckNeeds(Target t, string kerosene, Dictionary<string, object> items)
        {
            var have = new Dictionary<string, string>(Files.CI);
            foreach (var r in Workshop.Records(new Dictionary<string, object> { { "items", items } }).Values.Where(r => r.Type == "addon"))
            {
                var listed = ws.Catalog == null ? null : ws.Catalog.Find(r.Id);
                have[listed != null ? listed.AddonIdOrId : r.Id] = r.Version;
            }
            foreach (var it in ws.Install.Where(i => i.IsAddon))
            {
                have[it.AddonIdOrId] = it.Version;
                foreach (var f in it.Files.Where(f => !f.Path.Contains("/") && Workshop.Ext(f.Path) == ".asi"))
                    have[Path.GetFileNameWithoutExtension(f.Path)] = it.Version;
            }
            foreach (string asi in Directory.Exists(t.Mods) ? Directory.EnumerateFiles(t.Mods, "*.asi") : new string[0])
                if (!have.ContainsKey(Path.GetFileNameWithoutExtension(asi)))
                    have[Path.GetFileNameWithoutExtension(asi)] = null;
            foreach (var it in ws.Install)
                foreach (var n in Workshop.Requirements(it).Where(n => !Files.CI.Equals(n.Id, "kerosene")))
                {
                    string version;
                    bool present = have.TryGetValue(n.Id, out version);
                    if (n.Conflict)
                    {
                        Files.Require(!present || version != null && !Workshop.Meets(n, version),
                                      it.Name + " can't run alongside " + n.Id + " (" + n.Line + "). Remove one of them first.");
                        continue;
                    }
                    if (n.Optional)
                        continue;
                    if (!present)
                        Batch.Notes.Add(it.Name + " needs " + n.Line + ", which isn't in " + t.Name +
                                        ". It starts once that's installed.");
                    else if (version != null && !Workshop.Meets(n, version))
                        Batch.Notes.Add(it.Name + " needs " + n.Line + ". " + t.Name + " has " + version + ".");
                }
        }

        // The verified list goes into the game's own Workshop cache, and the game's record of the newest list it has
        // seen moves up to it, so the menu won't take an older one (from Setup 0.1.5). The game checks the signature
        // again when it reads the cache.
        void CacheCatalog(Target t)
        {
            var c = ws.Catalog;
            if (ws.Install.Count == 0 || c == null || c.Index == null || c.Signature == null)
                return;
            long seen = Workshop.Sequence(t);
            Files.Require(c.Sequence >= seen, t.Name + " has seen a newer Workshop list. Open the Workshop again and review.");
            string index = Files.Under(t.Mods, @"Kerosene\workshop\cache\index.json");
            Files.Require(c.Sequence != seen || !File.Exists(index) || Files.Digest(index) == Files.Hash(c.Index),
                          t.Name + " has a different Workshop list under the same number. Open the Workshop in the menu first.");
            Batch.Put(index, c.Index);
            Batch.Put(index + ".sig", c.Signature);
            // Its ETag belongs to the list it replaces: the game asks for the whole list again next time.
            string etag = Files.Under(t.Mods, @"Kerosene\workshop\cache\index.etag");
            if (File.Exists(etag))
                Batch.Put(etag, null);
            if (c.Sequence > seen)
                pendingSequence = c.Sequence;
        }

        // A file the Workshop put there and no longer needs. A settings file the player changed stays.
        void RemoveRecorded(Target t, bool addon, WorkshopFile f)
        {
            string dest = Files.Under(t.Mods, f.Path);
            Files.NoLinks(dest);
            if (!File.Exists(dest) || Batch.Has(dest))
                return;
            if (addon && Workshop.Config(f.Path) && f.Sha.Length > 0 && Files.Digest(dest) != f.Sha)
            {
                Batch.Notes.Add("Kept your own " + f.Path + " in " + t.Name + ".");
                return;
            }
            Batch.Put(dest, null);
        }

        // Another copy of Kerosene, or of ViceHook under another name, would start along with this one. It's taken out, once
        // that's agreed to. Uninstalling takes the menu out wherever it is, and leaves a loader that other mods may use.
        void TakeSecond(Target t)
        {
            if (!Directory.Exists(t.Mods))
                return;
            string nested = Path.Combine(t.Mods, @"mods\Kerosene.asi");
            if (File.Exists(nested))
                TakeSecond(t, nested);
            foreach (string file in Directory.EnumerateFiles(t.Mods))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if ((ext != ".asi" && ext != ".dll") || Files.CI.Equals(file, t.Asi) ||
                    Files.CI.Equals(file, t.Hook) ||
                    (t.Name == Discovery.Bogdy && Files.CI.Equals(file, BogdyMenu(t))))
                    continue;
                Files.NoLinks(file);
                bool other = ext == ".asi"
                                 ? Files.HasText(file, "KEROSENE-VERSION:") ||
                                       (Files.HasText(file, "Despawn Previous") &&
                                        (Files.HasText(file, "[Kerosene] ") || Files.HasText(file, "[ViceVI]")))
                                 : Files.HasText(file, "no .asi plugins in the ViceHook folder");
                if (other && (Action != Mode.Remove || ext == ".asi"))
                    TakeSecond(t, file);
            }
        }

        void TakeSecond(Target t, string file)
        {
            (Action == Mode.Remove ? Batch.Notes : Batch.Warnings).Add(
                t.Name + " has a second copy" + (Action == Mode.Remove ? " of Kerosene. It goes too:\n" : ", and both would start. This one is taken out:\n") + file);
            Batch.Put(file, null);
        }

        static string BogdyMenu(Target t)
        {
            return Path.Combine(t.Mods, "BogdyMenu.asi");
        }

        // VIctory - Bogdy comes with Bogdy Menu, a menu made from Kerosene that uses the same keys, so only one of them
        // can be on. The engine keeps F5 to F10 for itself and Kerosene doesn't know it, so Kerosene gets the keys Bogdy
        // Menu uses there, unless the player has picked their own.
        void PrepareBogdy(Target t, Dictionary<string, string> previous, List<string> manifest)
        {
            string menu = BogdyMenu(t), off = menu + ".off", hash = Files.Digest(menu), prior;
            Files.NoLinks(menu);
            Files.NoLinks(off);
            if (hash != null)
            {
                Batch.Warnings.Add(
                    "Turn off Bogdy Menu? It uses the same keys as Kerosene, so only one of them can be on. Removing Kerosene turns it back on.\n" +
                    menu);
                Batch.Put(off, Files.Read(menu, 64 * 1024 * 1024));
                Batch.Put(menu, null);
                manifest.Add("@bogdymenu|" + hash);
            }
            else if (previous.TryGetValue("@bogdymenu", out prior))
                manifest.Add("@bogdymenu|" + prior);
            Batch.Notes.Add("In VIctory - Bogdy's launcher, set its menu to Off too. An update of it can bring Bogdy Menu back: if it does, run this app again.");
        }

        static readonly string[,] BogdyKeys = { { "menu_key", "F2" },   { "clean_key", "F3" },
                                                { "ghost_key", "F4" },  { "noclip_key", "F11" },
                                                { "first_person_key", "F12" }, { "spooner_key", "Home" } };

        // A file that comes back when Kerosene goes, kept by its hash.
        void KeepOriginal(string path, string digest)
        {
            string restore = Files.Under(home, @"Originals\" + digest + ".bak");
            var original = Files.Read(path, 64 * 1024 * 1024);
            Files.Require(Files.Hash(original) == digest, "A file changed. Review again:\n" + path);
            if (File.Exists(restore))
                Files.Require(Files.Digest(restore) == digest, "An original kept from before has changed:\n" + restore);
            else if (!Batch.Has(restore)) // Two emulators can have the same one.
                Batch.Put(restore, original);
        }

        // null when it's gone or was changed: that mustn't keep Kerosene from being uninstalled.
        byte[] Original(string digest, string path)
        {
            string saved = Files.Under(home, @"Originals\" + digest + ".bak");
            if (Files.Digest(saved) == digest)
                return Files.Read(saved, 64 * 1024 * 1024);
            Batch.Notes.Add("The file that was here before Kerosene can't be put back, because its copy is missing or damaged:\n" + path);
            return null;
        }

        void PrepareLoader(Target t, Package p, Dictionary<string, string> previous, List<string> manifest)
        {
            Files.NoLinks(t.Loader);
            string old = Files.Digest(t.Loader), hash = Files.Hash(p.Loader);
            string prior;
            bool keep = old != null && old != hash &&
                        HookRelease.Newer(HookRelease.VersionOf(t.Loader), HookRelease.VersionOf(p.Loader));
            if (!keep && old != null && old != hash && (!previous.ContainsKey("@loader") || previous["@loader"] != old))
            {
                Batch.Warnings.Add(
                    "Replace a different xinput1_4.dll? This may stop another mod from working. The app will save the original.\n" +
                    t.Loader);
                KeepOriginal(t.Loader, old);
                manifest.Add("@original|" + old);
            }
            else if (previous.TryGetValue("@original", out prior))
                manifest.Add("@original|" + prior);
            if (keep)
            {
                // ViceHook's own, and newer: updated on its own since.
                Batch.ExpectUnchanged(t.Loader);
                if (previous.ContainsKey("@loader") && previous["@loader"] == old)
                    manifest.Add("@loader|" + old);
            }
            else
            {
                if (old != hash || previous.ContainsKey("@loader"))
                    manifest.Add("@loader|" + hash);
                Batch.Put(t.Loader, p.Loader);
            }

            string dir = Path.GetDirectoryName(t.Loader), sdl = Path.Combine(dir, "SDL3.dll");
            if (p.Sdl != null && !File.Exists(Path.Combine(dir, "SDL3.keep")) && !File.Exists(sdl))
            {
                if (t.Exe != null && Files.HasText(t.Exe, "PlayStation pad connected"))
                    Batch.Notes.Add(t.Name + " handles PlayStation pads. Skipping optional SDL3.");
                else
                {
                    Batch.Put(sdl, p.Sdl);
                    manifest.Add("@sdl|" + Files.Hash(p.Sdl));
                }
            }
            else if (previous.TryGetValue("@sdl", out prior))
                manifest.Add("@sdl|" + prior);
        }

        void AddPlugins(Target t)
        {
            if (addons.Count > 0)
            {
                var owned = new Dictionary<string, string>(Files.CI);
                foreach (var r in Workshop.Records(t).Values)
                    foreach (var f in r.Files)
                        owned[f.Path] = r.Name;
                foreach (var a in addons)
                    foreach (var key in a.Data.Keys)
                        Files.Require(!owned.ContainsKey(key), "The Workshop looks after " + key + " (" +
                                                                   (owned.ContainsKey(key) ? owned[key] : "") + ") in " + t.Name +
                                                                   ". Update it from the Workshop instead.");
            }
            foreach (var a in addons)
                foreach (var entry in a.Data)
                {
                    string dest = Files.Under(t.Mods, entry.Key);
                    Files.NoLinks(dest);
                    var before = Files.Digest(dest);
                    if (before != null && before != Files.Hash(entry.Value))
                    {
                        if (entry.Key.Contains("\\"))
                        {
                            Batch.Notes.Add("Kept existing addon data: " + dest);
                            continue;
                        }
                        Batch.Warnings.Add("Back up and replace " + dest);
                    }
                    Batch.Put(dest, entry.Value);
                }
        }

        // Works offline, for every copy. One that's as the app put it goes by its receipt, and files changed since stay. One
        // put there by hand, or updated since by Kerosene's own updater, goes by the names of the files that come with Kerosene.
        // Either way the player's settings, addons and themes stay, and Batch backs up what goes.
        void Remove(Target t, Dictionary<string, string> owned, string receipt)
        {
            string hash;
            bool ours = owned.TryGetValue("Kerosene.asi", out hash) && Files.Digest(t.Asi) == hash;
            Batch.Put(t.Asi, null);
            if (!ours)
                RemoveOther(t, owned);
            foreach (var key in owned.Keys.Where(k => ours && k.StartsWith(@"Kerosene\") && Package.Known(k)))
            {
                hash = owned[key];
                var path = Files.Under(t.Mods, key);
                Files.NoLinks(path);
                if (Files.Digest(path) == hash)
                    Batch.Put(path, null);
                else if (File.Exists(path))
                    Batch.Notes.Add("Kept modified file: " + key);
            }
            string menu = BogdyMenu(t), off = menu + ".off";
            if (owned.TryGetValue("@bogdymenu", out hash) && !File.Exists(menu) && Files.Digest(off) == hash)
            {
                Batch.Put(menu, Files.Read(off, 64 * 1024 * 1024));
                Batch.Put(off, null);
                Batch.Notes.Add("Bogdy Menu is on again.");
            }
            string version = Files.Under(t.Mods, @"Kerosene\version.txt");
            if (!ours || Files.Text(version).Trim() == t.Version)
                Batch.Put(version, null);
            bool shared = Directory.EnumerateFiles(t.Mods).Where(f => !Batch.Has(f)).Any(
                f => (Files.CI.Equals(Path.GetExtension(f), ".asi") && !Files.CI.Equals(f, t.Asi)) ||
                     (Files.CI.Equals(Path.GetExtension(f), ".dll") && !Files.CI.Equals(f, t.Hook)));
            RemoveSwitch(t, owned);
            if (t.Name == "LARP-More-Better")
                TakeBeside(t);
            if (t.Name == "Tequila")
                TakeTequila(t);
            // Installer 1.0.0 gave LARP-More-Better 0.8.1 a loader, as if it were LARP.
            string loader = t.Loader ?? (t.Name == "LARP-More-Better" ? Path.Combine(t.Root, @"bin\xinput1_4.dll") : null);
            if (!shared && owned.TryGetValue("ViceHook.dll", out hash) && Files.Digest(t.Hook) == hash)
            {
                Batch.Put(t.Hook, null);
                if (loader != null && owned.TryGetValue("@loader", out hash) &&
                    Files.Digest(loader) == hash)
                {
                    byte[] original = null;
                    string saved;
                    if (owned.TryGetValue("@original", out saved))
                    {
                        original = Original(saved, loader);
                        if (original != null)
                            Batch.Notes.Add("Your original xinput1_4.dll in " + t.Name + " is put back.");
                    }
                    Batch.Put(loader, original);
                }
                if (loader != null && owned.TryGetValue("@sdl", out hash))
                {
                    var sdl = Path.Combine(Path.GetDirectoryName(loader), "SDL3.dll");
                    if (!File.Exists(Path.Combine(Path.GetDirectoryName(loader), "SDL3.keep")) &&
                        Files.Digest(sdl) == hash)
                        Batch.Put(sdl, null);
                }
            }
            else
                Batch.Notes.Add("ViceHook stays, because other mods may use it. It does nothing on its own.");
            RemoveCoroq(t, shared);
            if (owned.Count > 0)
                Batch.Put(receipt, null);
        }

        void RemoveOther(Target t, Dictionary<string, string> owned)
        {
            var kept = new List<string>();
            var stock = new Release().Payload(t.Family).Data;
            foreach (string key in stock.Keys.Concat(owned.Keys).Where(k => k.StartsWith(@"Kerosene\") && Package.Known(k)).Distinct(Files.CI).ToList())
            {
                string path = Files.Under(t.Mods, key), now = Files.Digest(path), was;
                byte[] with;
                Files.NoLinks(path);
                if (now == null)
                    continue;
                if (Changeable(key) && !(owned.TryGetValue(key, out was) && was == now) && !(stock.TryGetValue(key, out with) && Files.Hash(with) == now))
                    kept.Add(Path.GetFileName(key));
                else
                    Batch.Put(path, null);
            }
            Batch.Notes.Add("The Kerosene in " + t.Name + " wasn't put in by this app, or was changed since. It's backed up first, so you can restore it under Saves.");
            if (kept.Count > 0)
                Batch.Notes.Add("Themes that may be yours stay: " + String.Join(", ", kept) + ".");
        }
    }
}
