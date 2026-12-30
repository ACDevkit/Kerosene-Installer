using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace KeroseneSetup
{
    // What the review adds to the player's picks: the addons those need, and the themes among them that Kerosene can start in.
    static class Shop
    {
        // Puts the Workshop's addons that a picked one needs on the list too, when an emulator here doesn't have them. Answers
        // which, each with the name of what needs it. What the Workshop doesn't have, or can't go in here, isn't added: the
        // review says it's missing.
        internal static List<Tuple<WorkshopItem, string>> Along(WorkshopChanges ws, Catalog list, List<Target> on, Func<Target, string> kerosene, Own.Picked own)
        {
            var added = new List<Tuple<WorkshopItem, string>>();
            var here = on.Select(t => Tuple.Create(t, Workshop.Records(t))).ToList();
            for (int i = 0; i < ws.Install.Count; i++)  // it grows: what's needed can need something itself
                foreach (var n in Workshop.Requirements(ws.Install[i]).Where(n => !n.Optional && !n.Conflict && !Files.CI.Equals(n.Id, "kerosene")).ToList())
                {
                    var it = list.FindAddon(n.Id);
                    if (it == null || ws.Install.Any(o => o.Id == it.Id) || !Workshop.Meets(n, it.Version) || list.RevokedFor(it.Id, it.Version) != null ||
                        on.Any(t => Workshop.Incompatible(it, kerosene(t)) != null) || own.All.Any(a => a.Item3.Id == n.Id || Plugins(it).Contains(a.Item2.Name + ".asi", Files.CI)) ||
                        here.Any(h => h.Item2.ContainsKey(it.Id) && Workshop.Compare(h.Item2[it.Id].Version, it.Version) > 0) || here.All(h => Has(h.Item1, h.Item2, n, it)))
                        continue;
                    ws.Install.Add(it);
                    added.Add(Tuple.Create(it, ws.Install[i].Name));
                }
            return added;
        }

        static IEnumerable<string> Plugins(WorkshopItem it)
        {
            return it.Files.Select(f => f.Path).Where(p => !p.Contains("/") && Workshop.Ext(p) == ".asi");
        }

        // From the Workshop in a version that will do, or put there by hand.
        static bool Has(Target t, Dictionary<string, WorkshopRecord> records, Need n, WorkshopItem it)
        {
            WorkshopRecord r;
            return records.TryGetValue(it.Id, out r) ? Workshop.Meets(n, r.Version) : Plugins(it).Any(p => File.Exists(Path.Combine(t.Mods, p)));
        }

        // Every look in the themes that are about to go in, with the key Kerosene saves for it. One theme can have several.
        internal static List<Switches.Look> Looks(WorkshopChanges ws, List<Theme> own)
        {
            var l = own.Select(t => new Switches.Look { key = t.Key, name = t.Name }).ToList();
            foreach (var it in ws.Install.Where(i => !i.IsAddon))
            {
                var inis = it.ThemeInis.ToList();
                l.AddRange(inis.Select(ini => new Switches.Look { key = "ws:" + it.Id + "/" + ini, name = Named(ws.Data[it.Id][ini]) ?? (inis.Count == 1 ? it.Name : Path.GetFileNameWithoutExtension(ini)) }));
            }
            return l;
        }

        static string Named(byte[] ini)
        {
            try
            {
                var m = Regex.Match(Files.Utf8.GetString(ini), @"(?im)^\s*name\s*=\s*(.{1,80}?)\s*$");
                return m.Success ? m.Groups[1].Value : null;
            }
            catch (ArgumentException)
            {
                return null;  // not text
            }
        }
    }
}
