using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // The player's own addons and themes: dropped on the window, or picked in Windows' own dialog. Each is read and checked
    // once, in memory, by the engine (src/Items.cs, src/Addons.cs). What was checked is what a commit writes, whatever
    // happens to the files after that. The page only gets a number for each.
    sealed class Own
    {
        sealed class Held
        {
            public string Id, Path, Name;
            public object Item;  // an Addon or a Theme
            public Switches.Facts Facts;
            public string Main
            {
                get { return Item is Addon ? ((Addon)Item).Name + ".asi" : ((Theme)Item).Folder ?? ((Theme)Item).File; }
            }
        }

        readonly List<Held> held = new List<Held>();
        GameFile game;  // the last mod for vicerpf, which goes in on its own and never on the list
        int count;

        // keep: those still on the page's list. The others are let go.
        internal object Take(IList<string> paths, ICollection<string> keep)
        {
            Files.Require(paths.Count <= 32, "That’s a lot at once. Add up to 32 files or folders.");
            held.RemoveAll(h => !keep.Contains(h.Id));
            var added = new List<Held>();
            var refused = new List<object>();
            GameFile mod = null;
            foreach (string path in paths)
                try
                {
                    var one = GameFile.Open(path);
                    if (one != null)
                    {
                        Files.Require(mod == null, "Game mods go in one at a time. Add this one after " + (mod == null ? "" : mod.Name) + ".");
                        one.Id = "game:" + ++count;
                        mod = game = one;
                        continue;
                    }
                    var h = Read(path);
                    var rest = held.Where(o => !Files.CI.Equals(o.Path, h.Path)).ToList();
                    var same = rest.FirstOrDefault(o => o.Item is Addon == h.Item is Addon && Files.CI.Equals(o.Main, h.Main));
                    Files.Require(same == null, h.Main + " is on your list already, from " + (same == null ? "" : same.Path) + ". Take that one off first.");
                    rest.Add(h);
                    Addon.Validate(rest.Select(o => o.Item).OfType<Addon>());
                    Theme.Validate(rest.Select(o => o.Item).OfType<Theme>());
                    var was = held.FirstOrDefault(o => Files.CI.Equals(o.Path, h.Path));  // the same one again: as it is now
                    h.Id = was != null ? was.Id : "own:" + ++count;
                    held.Remove(was);
                    held.Add(h);
                    added.RemoveAll(o => o.Id == h.Id);
                    added.Add(h);
                }
                catch (Exception e)
                {
                    SetupLog.Failure("own.read", e);
                    refused.Add(new { name = Name(path), why = e.Message });
                }
            SetupLog.Write("own.read added=" + added.Count + " game=" + (mod == null ? 0 : 1) + " refused=" + refused.Count);
            return new { added = added.Select(Say).ToArray(), refused, game = mod == null ? null : new { id = mod.Id, name = mod.Name, version = mod.Version, from = Name(mod.Path) } };
        }

        internal GameFile Game(string id)
        {
            Files.Require(game != null && game.Id == id, "That mod isn’t on the list any more. Add it again.");
            return game;
        }

        static string Name(string path)
        {
            string name = path == null ? "" : path.TrimEnd('\\').Split('\\').Last();
            return name == "" ? "That" : name;
        }

        static Held Read(string path)
        {
            var h = new Held { Item = Dropped.Open(path), Path = Files.Full(path) };
            var a = h.Item as Addon;
            h.Facts = a == null ? new Switches.Facts() : Switches.Of(a.Data[a.Name + ".asi"]);
            h.Name = a == null ? ((Theme)h.Item).Name : String.IsNullOrEmpty(h.Facts.Name) ? a.Name : h.Facts.Name;
            return h;
        }

        static object Say(Held h)
        {
            var a = h.Item as Addon;
            var data = a != null ? a.Data : ((Theme)h.Item).Data;
            return new { id = h.Id, own = true, type = a != null ? "addon" : "theme", name = h.Name, version = h.Facts.Version, from = Name(h.Path), files = data.Count, sha = a == null ? null : a.Digest };
        }

        // What's in folders named Addons and Themes beside the app, for a pack that comes with both.
        internal static List<string> Near(string beside)
        {
            var l = new List<string>();
            foreach (string dir in new[] { "Addons", "Themes" }.Select(n => System.IO.Path.Combine(beside, n)).Where(Directory.Exists))
            {
                Files.NoLinks(dir);
                l.AddRange(Directory.EnumerateFileSystemEntries(dir).Where(s => Directory.Exists(s) || new[] { ".asi", ".ini", ".zip" }.Contains(System.IO.Path.GetExtension(s).ToLowerInvariant())).Take(33));
            }
            return l;
        }

        // Those with these numbers, for one review.
        internal sealed class Picked
        {
            public readonly List<Addon> Addons = new List<Addon>();
            public readonly List<Theme> Themes = new List<Theme>();
            internal readonly List<Tuple<string, Addon, Switches.Facts>> All = new List<Tuple<string, Addon, Switches.Facts>>();
        }

        internal Picked Pick(IEnumerable<string> ids)
        {
            var p = new Picked();
            foreach (string id in ids)
            {
                var h = held.FirstOrDefault(o => o.Id == id);
                Files.Require(h != null, "One of your files isn’t on the list any more. Add it again.");
                if (h.Item is Theme)
                    p.Themes.Add((Theme)h.Item);
                else
                {
                    p.Addons.Add((Addon)h.Item);
                    p.All.Add(Tuple.Create(h.Name, (Addon)h.Item, h.Facts));
                }
            }
            return p;
        }

        // The same addon twice on one list, wherever it goes.
        internal static void Twice(Picked own, WorkshopChanges ws)
        {
            foreach (var a in own.All)
            {
                string id = a.Item3.Id;
                Files.Require(id == null || own.All.Count(o => o.Item3.Id == id) == 1, a.Item1 + " is on your list twice, under two file names. Take one of them off.");
                foreach (var item in ws.Install)
                    Files.Require(!(item.IsAddon && item.AddonIdOrId == id) && !item.Files.Any(f => a.Item2.Data.ContainsKey(Workshop.Target(item, f.Path))),
                                  a.Item1 + " is on your list twice, as your own file and from the Workshop. Take one of them off.");
            }
        }

        // What the engine doesn't look at. Kerosene runs one addon of each id, so a second one under another file name would
        // leave it to chance which.
        internal static void Check(Target t, Picked own, WorkshopChanges ws, Batch batch)
        {
            var there = new Dictionary<string, string>(StringComparer.Ordinal);  // id, file
            var names = new HashSet<string>(Files.CI);
            var shop = Workshop.Records(t).Values.Where(r => r.Type == "addon").ToList();
            foreach (string file in Directory.Exists(t.Mods) ? Directory.GetFiles(t.Mods, "*.asi") : new string[0])
            {
                string id = Files.CI.Equals(file, t.Asi) ? null : Switches.Id(t, file);
                names.Add(Path.GetFileNameWithoutExtension(file));
                if (id != null)
                    there[id] = Path.GetFileName(file);
            }
            names.UnionWith(shop.Select(r => r.Id));
            foreach (var item in ws.Install.Where(i => i.IsAddon))
            {
                names.Add(item.Id);
                names.Add(item.AddonIdOrId);
            }
            names.UnionWith(there.Keys);
            names.UnionWith(own.All.SelectMany(a => new[] { a.Item2.Name, a.Item3.Id }).Where(n => n != null));
            var off = Switches.Off(t.Text(t.Settings));
            foreach (var a in own.All)
            {
                string id = a.Item3.Id, file = a.Item2.Name + ".asi", other;
                if (id != null)
                {
                    if (there.TryGetValue(id, out other) && !Files.CI.Equals(other, file))
                    {
                        bool looked = shop.Any(r => r.Files.Any(f => Files.CI.Equals(f.Path, other)));
                        throw new InvalidDataException(a.Item1 + " is already in " + t.Name + " as " + other + ", and Kerosene runs only one of them. " +
                                                       (looked ? "That one is from the Workshop: update it there, or remove it first." : "Move the old file out of the mods folder first."));
                    }
                    if (off.Contains(id))
                        batch.Notes.Add(a.Item1 + " is switched off in " + t.Name + ". You can turn it on under Mods.");
                }
                foreach (string need in a.Item3.Needs.Where(n => !names.Contains(n)))
                    batch.Notes.Add(a.Item1 + " needs " + need + ", which isn’t in " + t.Name + ". It starts once that’s installed.");
            }
        }
    }
}
