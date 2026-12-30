using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace KeroseneSetup
{
    // Takes the player's own addons and themes out of an emulator, on the same review as Workshop mods. Every file is backed
    // up first, so Saves can put them back. As in Kerosene's menu, what an addon saved stays unless the player says so.
    static class Removing
    {
        const int MostFiles = 1000;
        const long MostBytes = 512L << 20;

        internal sealed class Found
        {
            public int Files;
            public long Size;
            public List<string> Folders = new List<string>();
        }

        // own: "addon:<file>.asi" or "theme:<its key in Kerosene's settings>", each one that Mods lists as the player's.
        // shop: the Workshop mods that go too, whose files are in the batch already. Returns what the addons have saved.
        internal static Found Add(Target t, List<string> own, ICollection<string> shop, bool data, Batch batch)
        {
            Files.NoLinks(t.Mods);
            t.CheckClosed();
            t.Refresh();
            Files.Require(t.Installed, "Kerosene isn’t installed there any more.");
            Files.Require(!t.Carries && !t.Elsewhere, "Kerosene moves to another folder on " + t.Name + ". Update it first.");
            var records = Workshop.Records(t);
            var kept = new HashSet<string>(records.Values.Where(r => !shop.Contains(r.Id)).SelectMany(r => r.Files).Select(f => Path.Combine(t.Mods, f.Path.Replace('/', '\\'))), Files.CI);
            var gone = new Dictionary<string, string>(Files.CI);  // each .asi that goes, and its id
            var saved = new List<string>();                       // where their addons keep things
            var looks = shop.Select(id => "ws:" + id + "/").ToList();
            foreach (string id in shop)
            {
                WorkshopRecord r;
                if (!records.TryGetValue(id, out r) || r.Type != "addon")
                    continue;
                saved.Add(@"Kerosene\addons\" + r.Id);
                foreach (var f in r.Files.Where(f => !f.Path.Contains("/") && !f.Path.Contains("\\") && Files.CI.Equals(Path.GetExtension(f.Path), ".asi")))
                    gone[f.Path] = Id(t, f.Path);
            }
            foreach (string one in own)
            {
                string what = one.StartsWith("addon:", StringComparison.Ordinal) ? one.Substring(6) : null, key = one.StartsWith("theme:", StringComparison.Ordinal) ? one.Substring(6) : null;
                if (what != null)
                {
                    Files.Require(Bridge.Loose(t).Contains(what), "That addon isn’t there any more. Search again.");
                    gone[what] = Id(t, what);
                    batch.Put(Path.Combine(t.Mods, what), null);
                    saved.Add(Path.GetFileNameWithoutExtension(what));
                    continue;
                }
                Files.Require(key != null && Bridge.Themes(t).Any(x => x.Item1.Id == null && !x.Item3 && x.Item2.Any(l => l.key == key)), "That theme isn’t there any more. Search again.");
                looks.Add(key);
                string at = Path.Combine(t.Mods, @"Kerosene\themes", key.StartsWith("dir:", StringComparison.Ordinal) ? key.Substring(4).Split('/')[0] : key);
                foreach (string file in Directory.Exists(at) ? Whole(at) : new List<string> { at })
                    batch.Put(file, null);
            }
            Pictures(t, batch);
            saved.AddRange(gone.Values.Where(id => id != null).Select(id => @"Kerosene\addons\" + id));
            looks.AddRange(gone.Values.Where(id => id != null).Select(id => id + "/"));

            var found = new Found();
            foreach (string folder in saved.Distinct(Files.CI).Where(f => Theirs(Path.GetFileName(f)) && Directory.Exists(Path.Combine(t.Mods, f))))
            {
                var files = Whole(Path.Combine(t.Mods, folder)).Where(f => !kept.Contains(f) && !batch.Has(f)).ToList();
                if (files.Count == 0)
                    continue;
                found.Files += files.Count;
                found.Size += files.Sum(f => new FileInfo(f).Length);
                found.Folders.Add(folder);
                if (data)
                    files.ForEach(f => batch.Put(f, null));
            }

            // Kerosene keeps a removed theme's number, which can be another theme by now. Its first own look instead, as its menu does.
            string text = t.Text(t.Settings), wearing = Switches.Wearing(text);
            if (looks.Any(l => l.EndsWith("/") ? wearing.StartsWith(l, StringComparison.OrdinalIgnoreCase) : Files.CI.Equals(wearing, l)))
            {
                batch.Put(t.Settings, Files.Utf8.GetBytes(Plan.SetOption(Plan.SetOption(text, "theme_file", "", null), "accent", "0", null)));
                batch.Notes.Add("Kerosene starts in one of these now. After this it starts in Vice Violet.");
            }
            foreach (string file in Directory.GetFiles(t.Mods, "*.asi").Select(Path.GetFileName).Where(f => !gone.ContainsKey(f)))
            {
                var facts = Switches.Of(Path.Combine(t.Mods, file));
                foreach (string id in facts.Needs.Where(n => gone.Values.Contains(n)))
                    batch.Notes.Add((String.IsNullOrEmpty(facts.Name) ? file : facts.Name) + " needs " + id + ", which goes. It won’t start without it.");
            }
            return found;
        }

        // A theme that's one file has its pictures next to it, where other themes can use them too.
        static void Pictures(Target t, Batch batch)
        {
            string themes = Path.Combine(t.Mods, @"Kerosene\themes");
            if (!Directory.Exists(themes))
                return;
            var all = Directory.GetFiles(themes, "*.ini").ToLookup(f => batch.Has(f));
            Func<string, IEnumerable<string>> named = ini => Regex.Matches(Files.Text(ini), @"(?m)^[ \t]*\w+[ \t]*=[ \t]*([^\r\n\\/:*?""<>|]+\.(?:png|jpe?g|gif|webp|bmp))[ \t]*\r?$", RegexOptions.IgnoreCase).Cast<Match>().Select(m => Path.Combine(themes, m.Groups[1].Value.Trim()));
            foreach (string picture in all[true].SelectMany(named).Except(all[false].SelectMany(named), Files.CI).Where(File.Exists).ToList())
                batch.Put(picture, null);
        }

        static string Id(Target t, string file)
        {
            string at = Path.Combine(t.Mods, file);
            return File.Exists(at) ? Switches.Id(t, at) : null;
        }

        // A folder with an addon's name isn't always the addon's.
        static bool Theirs(string name)
        {
            return !new[] { "", "Kerosene", "Kerosene-backup", "ViceHook", "mods", "addons", "themes", "workshop" }.Contains(name, Files.CI);
        }

        // Every file in a folder, never through a link.
        static List<string> Whole(string folder)
        {
            var all = new List<string>();
            var next = new Stack<string>(new[] { folder });
            long size = 0;
            while (next.Count > 0)
            {
                string at = next.Pop();
                Files.NoLinks(at);
                foreach (string d in Directory.GetDirectories(at))
                    next.Push(d);
                foreach (string f in Directory.GetFiles(at))
                {
                    all.Add(f);
                    size += new FileInfo(f).Length;
                }
                Files.Require(all.Count <= MostFiles && size <= MostBytes, "This folder is too big to back up. Move it away yourself, then try again:\n" + folder);
            }
            return all;
        }

        // The folders that are empty now, up to those Kerosene always has.
        internal static void Tidy(Target t, Batch batch)
        {
            var stay = new HashSet<string>(new[] { "", @"\Kerosene", @"\Kerosene\themes", @"\Kerosene\addons", @"\Kerosene\workshop", @"\Kerosene\workshop\themes" }.Select(d => t.Mods.TrimEnd('\\') + d), Files.CI);
            foreach (var c in batch.Changes.Where(c => c.After == null && c.Path.StartsWith(t.Mods.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
                try
                {
                    for (string at = Path.GetDirectoryName(c.Path); !stay.Contains(at) && Directory.Exists(at) && !Directory.EnumerateFileSystemEntries(at).Any(); at = Path.GetDirectoryName(at))
                        Directory.Delete(at);
                }
                catch (Exception e)
                {
                    SetupLog.Failure("tidy", e);  // an empty folder in use does no harm
                }
        }
    }
}
