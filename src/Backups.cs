using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // The files every install, update, repair, uninstall and mod change replaced, as Batch keeps them: a folder named by its
    // UTC time, with a files.txt that says what each one was. Nothing in there is ever changed.
    //
    // Going back to one puts an emulator back as it was at that moment, also when more was changed since: for each file, what
    // the first change from then on found there. That holds for a change that was cancelled halfway too.
    static class Backups
    {
        const string None = "-";
        static readonly ConcurrentDictionary<string, string> versions = new ConcurrentDictionary<string, string>(Files.CI);

        sealed class Touch
        {
            public string Copy, Before, After, Path;  // Copy: null when there was no file
        }

        sealed class Kept
        {
            public string At;
            public DateTime When, Written;
            public List<Touch> Files;
        }

        internal static string At(string home)
        {
            return Path.Combine(home, "Backups");
        }

        // Newest first.
        static List<Kept> Read(string home)
        {
            var all = new List<Kept>();
            if (!Directory.Exists(At(home)))
                return all;
            foreach (string at in Directory.GetDirectories(At(home)))
            {
                var m = Regex.Match(Path.GetFileName(at), @"^(\d{8}-\d{6})-[0-9a-f]{8}$");
                DateTime when;
                if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out when))
                    continue;
                try
                {
                    // name of the copy | hash before | hash after | where it was
                    string index = Path.Combine(at, "files.txt");
                    all.Add(new Kept { At = at, When = when, Written = File.GetLastWriteTimeUtc(index),
                                       Files = File.ReadAllLines(index, Files.Utf8).Select(l => l.Split(new[] { " | " }, 4, StringSplitOptions.None))
                                                   .Where(l => l.Length == 4 && Regex.IsMatch(l[0], @"^(new|\d{5}\.bak)$") && Regex.IsMatch(l[1], "^(-|[a-f0-9]{64})$") && Regex.IsMatch(l[3], @"^[A-Za-z]:\\") && !Regex.IsMatch(l[3], @"\\\.\.?(\\|$)"))
                                                   .Select(l => new Touch { Copy = l[0] == "new" ? null : Path.Combine(at, l[0]), Before = l[1], After = l[2], Path = l[3] }).ToList() });
                }
                catch (IOException)
                {
                    // Someone tidied up in there.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            return all.OrderByDescending(k => k.When).ThenByDescending(k => k.Written).ToList();
        }

        // ---- Whose file is it? ----------------------------------------------------------------------------------------
        static string Receipt(string home, string mods)
        {
            return Path.Combine(home, @"Receipts\" + Plan.Id(mods) + ".txt");
        }

        static IEnumerable<string> Folders(Target t)
        {
            return new[] { t.Mods, t.From }.Concat(t.Also.Keys).Where(f => f != null);
        }

        static bool Theirs(Target t, string path)
        {
            return Files.CI.Equals(t.Switch, path) || t.Settle.Contains(path);
        }

        // The emulator a file belongs to, or several that share a mods folder: the one with the nearest folder around it.
        static List<Target> Owners(string home, List<Target> known, string path)
        {
            var best = new List<Target>();
            int near = 0;
            foreach (var t in known)
            {
                int n = Theirs(t, path) || Files.CI.Equals(t.Loader, path) || Folders(t).Any(f => Files.CI.Equals(Receipt(home, f), path)) ? Int32.MaxValue
                                                       : Folders(t).Concat(new[] { t.Root }).Where(f => !String.IsNullOrEmpty(f) && path.StartsWith(f.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                                                             .Select(f => f.TrimEnd('\\').Length).DefaultIfEmpty(0).Max();
                if (n == 0 || n < near)
                    continue;
                if (n > near)
                    best.Clear();
                near = n;
                best.Add(t);
            }
            return best;
        }

        // Game mods have no backup, so the mod loader they need stays with them whatever goes back.
        static bool ForGameMods(string path)
        {
            return Files.CI.Equals(Path.GetFileName(path), Vicerpf.LoaderFile);
        }

        // ---- The list -------------------------------------------------------------------------------------------------
        internal static object[] List(string home, IEnumerable<Build> builds)
        {
            var known = builds.Where(b => b.On != null).ToList();
            var targets = known.Select(b => b.On).ToList();
            var owners = new Dictionary<string, List<Target>>(Files.CI);
            var menu = targets.Select(t => t.Asi).Distinct(Files.CI).ToDictionary(p => p, p => File.Exists(p), Files.CI);  // was Kerosene there, at the moment reached
            var all = new List<object>();
            foreach (var k in Read(home))
            {
                var on = new HashSet<Target>();
                foreach (var f in k.Files)
                {
                    List<Target> of;
                    if (!owners.TryGetValue(f.Path, out of))
                        owners[f.Path] = of = Owners(home, targets, f.Path);
                    on.UnionWith(of);
                    if (menu.ContainsKey(f.Path))
                        menu[f.Path] = f.Before != None;
                }
                try
                {
                    var kept = k.Files.Where(f => f.Copy != null && !ForGameMods(f.Path) && !f.Path.StartsWith(home + "\\", StringComparison.OrdinalIgnoreCase)).ToList();
                    if (kept.Count == 0)
                        continue;  // a first install replaces nothing
                    var asi = kept.FirstOrDefault(f => Files.CI.Equals(Path.GetFileName(f.Path), "Kerosene.asi"));
                    var here = known.Where(b => on.Contains(b.On)).ToList();
                    all.Add(new { id = Path.GetFileName(k.At), when = k.When.ToString("s"), names = here.Select(b => b.Name).Distinct().ToArray(), version = asi == null ? "" : Version(asi.Copy), files = kept.Count,
                                  size = kept.Sum(f => new FileInfo(f.Copy).Length), on = here.Where(b => menu[b.On.Asi]).Select(b => b.Key).ToArray() });
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            return all.ToArray();
        }

        static string Version(string asi)
        {
            return versions.GetOrAdd(asi, f =>
            {
                var m = new FileInfo(f).Length > 64 << 20 ? Match.Empty : Regex.Match(Encoding.ASCII.GetString(File.ReadAllBytes(f)), @"KEROSENE-VERSION:([0-9A-Za-z.+-]+):");
                return m.Success ? m.Groups[1].Value : "";
            });
        }

        // ---- Going back -----------------------------------------------------------------------------------------------
        // Every change it takes, for the review. Written like any other task: checked, backed up first, and undone if it fails.
        internal static Batch Back(string home, string id, IEnumerable<Build> builds, List<Target> on)
        {
            var known = builds.Where(b => b.On != null).Select(b => b.On).ToList();
            var all = Read(home);
            int at = all.FindIndex(k => Path.GetFileName(k.At) == id);
            Files.Require(at >= 0, "That backup isn’t there any more.");
            var batch = new Batch(home);
            string installs = Path.Combine(Path.GetDirectoryName(home), "installs.txt");
            foreach (var t in on)
            {
                Files.NoLinks(t.Mods);
                t.CheckClosed();
                t.Refresh();
            }
            // From the newest to the one chosen, so what's left is what the first change found.
            var was = new Dictionary<string, Touch>(Files.CI);
            var ours = new Dictionary<string, HashSet<string>>(Files.CI);  // what the app found or left there: anything else is someone's change since
            var owned = new Dictionary<string, bool>(Files.CI);
            for (int i = 0; i <= at; i++)
                foreach (var f in all[i].Files)
                {
                    bool mine;
                    if (!owned.TryGetValue(f.Path, out mine))
                        owned[f.Path] = mine = Files.CI.Equals(f.Path, installs) || Owners(home, known, f.Path).Any(o => on.Any(t => Files.CI.Equals(t.Mods, o.Mods)));
                    if (!mine || ForGameMods(f.Path))
                        continue;
                    was[f.Path] = f;
                    if (!ours.ContainsKey(f.Path))
                        ours[f.Path] = new HashSet<string>();
                    ours[f.Path].Add(f.Before);
                    ours[f.Path].Add(f.After);
                }
            foreach (var t in on)
            {
                Touch asi;
                Files.Require(was.TryGetValue(t.Asi, out asi) ? asi.Before != None : File.Exists(t.Asi), "Kerosene wasn’t on " + t.Name + " before that. Uninstall it instead.");
                Files.Require(all[at].Files.Any(f => Owners(home, known, f.Path).Any(o => Files.CI.Equals(t.Mods, o.Mods))), "That backup has nothing for " + t.Name + ".");
            }
            // Kerosene's own record of Workshop mods changes when the player adds or removes one in the game. Then those mods
            // stay as they are now, record and files.
            var leave = new HashSet<string>(Files.CI);
            foreach (var t in on)
            {
                string record = Workshop.InstalledPath(t);
                Touch f;
                foreach (string part in new[] { "index.json", "index.json.sig", "index.etag" })
                    leave.Add(Path.Combine(t.Mods, @"Kerosene\workshop\cache", part));  // signed and numbered: an older one would be refused
                if (!was.TryGetValue(record, out f) || ours[record].Contains(Files.Digest(record) ?? None))
                    continue;
                leave.Add(record);
                foreach (string text in new[] { Files.Text(record), f.Copy == null ? "" : Encoding.UTF8.GetString(Whole(f)) })
                    leave.UnionWith(Mods(text).Select(p => Path.Combine(t.Mods, p.Replace('/', '\\'))));
                batch.Notes.Add("Workshop mods on " + t.Name + " stay as they are now, because they changed in the game since then.");
            }
            var mineNow = new List<string>();
            foreach (var pair in was.Where(p => !leave.Contains(p.Key) && !Files.CI.Equals(p.Key, installs)))
            {
                var f = pair.Value;
                string now = Files.Digest(f.Path) ?? None;
                bool changed = !ours[f.Path].Contains(now);
                // The player's own changes stay: settings, and anything put where there was nothing.
                if (changed && now != None && (f.Before == None || Regex.IsMatch(f.Path, @"\.(ini|json|cfg)$", RegexOptions.IgnoreCase) || on.Any(t => Theirs(t, f.Path))))
                {
                    mineNow.Add(f.Path);
                    continue;
                }
                batch.Put(f.Path, f.Before == None ? null : Whole(f));
            }
            Touch list;
            if (was.TryGetValue(installs, out list))
            {
                // One line for each install, which Kerosene's own updater reads. Only the lines of these emulators go back.
                Func<string, bool> theirs = l => on.SelectMany(Folders).Any(m => Files.CI.Equals(l.Split('|').Last().TrimEnd('\\'), m.TrimEnd('\\')));
                Func<string, string[]> lines = s => s.TrimStart('\uFEFF').Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                string[] have = lines(Files.Text(installs)), had = list.Copy == null ? new string[0] : lines(Encoding.UTF8.GetString(Whole(list)));
                if (have.Where(l => !theirs(l)).OrderBy(l => l).SequenceEqual(had.Where(l => !theirs(l)).OrderBy(l => l)))
                    batch.Put(installs, list.Copy == null ? null : Whole(list));
                else if (!have.Where(theirs).SequenceEqual(had.Where(theirs)))
                    batch.Put(installs, Files.Utf8.GetBytes(String.Concat(have.Where(l => !theirs(l)).Concat(had.Where(theirs)).Select(l => l + "\r\n"))));
            }
            foreach (var t in on)
            {
                Touch asi;
                string then = was.TryGetValue(t.Asi, out asi) ? Version(asi.Copy) : t.Version, now = t.Version ?? "";
                if (!String.IsNullOrEmpty(then) && then != now)
                    batch.Notes.Insert(0, t.Name + (now == "" ? " gets Kerosene " + Short(then) + " back." : " goes from Kerosene " + Short(now) + " to " + Short(then) + "."));
            }
            if (mineNow.Any(p => on.Any(t => Files.CI.Equals(t.Settings, p))))
                batch.Notes.Add("Your Kerosene settings stay as they are now.");
            int others = mineNow.Count(p => !on.Any(t => Files.CI.Equals(t.Settings, p)));
            if (others > 0)
                batch.Notes.Add((others == 1 ? "1 other file you changed since then stays as it is." : others + " other files you changed since then stay as they are."));
            return batch;
        }

        static string Short(string version)
        {
            return version.Replace("-alpha", "");
        }

        // A copy, but only when it's still what was backed up.
        static byte[] Whole(Touch f)
        {
            byte[] b = File.Exists(f.Copy) ? Files.Read(f.Copy, 128 * 1024 * 1024) : null;
            Files.Require(b != null && Files.Hash(b) == f.Before, "This backup is damaged, so nothing was changed. Try another one.\n" + f.Copy);
            return b;
        }

        static IEnumerable<string> Mods(string record)
        {
            try
            {
                var root = record.Trim() == "" ? null : new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.DeserializeObject(record) as Dictionary<string, object>;
                return root == null ? new string[0] : Workshop.Records(root).Values.SelectMany(r => r.Files).Select(f => f.Path).ToArray();
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("The list of Workshop mods can’t be read. Open the Workshop in Kerosene’s menu once to repair it.");
            }
        }
    }
}
