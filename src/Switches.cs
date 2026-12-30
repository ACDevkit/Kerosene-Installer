using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace KeroseneSetup
{
    // Turns addons on and off the way Kerosene's own menu does: by the list of ids it keeps in settings.ini, addon_disabled
    // (src/addons.cpp there). No file of an addon is moved, renamed or changed, and the menu in the game shows the same.
    static class Switches
    {
        // What an addon's file says about itself. Read from the file, which is never loaded or run.
        internal sealed class Facts
        {
            public bool Addon;                     // Kerosene's kind. Another plugin isn't on its list, so it can't be switched
            public string Id, Name, Version = "";  // from its manifest, which the oldest ones don't have
            public string[] Needs = new string[0];
        }

        static readonly ConcurrentDictionary<string, Tuple<long, DateTime, Facts>> known = new ConcurrentDictionary<string, Tuple<long, DateTime, Facts>>(Files.CI);

        internal static Facts Of(string file)
        {
            var i = new FileInfo(file);
            Tuple<long, DateTime, Facts> had;
            if (known.TryGetValue(file, out had) && had.Item1 == i.Length && had.Item2 == i.LastWriteTimeUtc)
                return had.Item3;
            var f = new Facts();
            try
            {
                f = Read(Files.Read(file, 64 << 20));
            }
            catch (InvalidDataException)
            {
                // Too big for an addon, or behind a link.
            }
            known[file] = Tuple.Create(i.Length, i.LastWriteTimeUtc, f);
            return f;
        }

        internal static Facts Of(byte[] file)
        {
            return Read(file);
        }

        static Facts Read(byte[] b)
        {
            var f = new Facts();
            try
            {
                var all = Exports(b);
                f.Addon = all.ContainsKey("kerosene_addon_init") && all.ContainsKey("kerosene_addon_info");
                int at;
                // KeroseneAddonManifestV1: magic, size, two version numbers, then id, name and version as text.
                if (f.Addon && all.TryGetValue("kerosene_addon_manifest", out at) && BitConverter.ToUInt32(b, at) == 0x314D414B && BitConverter.ToUInt32(b, at + 4) >= 211)
                {
                    string id = Word(b, at + 16, 65);
                    if (Valid(id))
                    {
                        f.Id = id;
                        f.Name = Word(b, at + 81, 97).Trim();
                        f.Version = Word(b, at + 178, 33).Trim();
                    }
                }
                if (f.Addon && all.TryGetValue("kerosene_addon_requires", out at))
                    f.Needs = Enumerable.Range(0, 32).Select(i => Word(b, at + i * 128, 128)).TakeWhile(l => l != "").Select(l => Regex.Match(l, @"^\s*([A-Za-z0-9._-]+)").Groups[1].Value)
                                        .Where(id => id != "" && id != "kerosene").Distinct().ToArray();
            }
            catch (ArgumentException)
            {
                // Not a whole Windows program.
            }
            catch (IndexOutOfRangeException)
            {
            }
            return f;
        }

        static bool Valid(string id)
        {
            return Regex.IsMatch(id, @"^(?!\.)(?!.*\.\.)[A-Za-z0-9._-]{1,64}(?<!\.)\z");
        }

        static string Word(byte[] b, int at, int most)
        {
            int end = Array.IndexOf(b, (byte)0, at, Math.Min(most, b.Length - at));
            return end < 0 ? "" : Encoding.UTF8.GetString(b, at, end - at);
        }

        // The names a 64-bit program offers to others, and where each is in the file.
        static Dictionary<string, int> Exports(byte[] b)
        {
            var all = new Dictionary<string, int>(StringComparer.Ordinal);
            int pe = b.Length > 64 && b[0] == 'M' && b[1] == 'Z' ? BitConverter.ToInt32(b, 60) : 0;
            if (pe <= 0 || BitConverter.ToInt32(b, pe) != 0x4550 || BitConverter.ToUInt16(b, pe + 24) != 0x20b)
                return all;
            int parts = BitConverter.ToUInt16(b, pe + 6), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
            Func<int, int> place = rva =>
            {
                for (int i = 0; i < parts; i++)
                {
                    int s = table + 40 * i, start = BitConverter.ToInt32(b, s + 12);
                    if (rva >= start && rva - start < BitConverter.ToInt32(b, s + 16))
                        return BitConverter.ToInt32(b, s + 20) + rva - start;
                }
                return -1;
            };
            int dir = place(BitConverter.ToInt32(b, pe + 24 + 112));
            if (dir < 0)
                return all;
            int count = Math.Min(BitConverter.ToInt32(b, dir + 24), 4096), code = place(BitConverter.ToInt32(b, dir + 28)), names = place(BitConverter.ToInt32(b, dir + 32)), order = place(BitConverter.ToInt32(b, dir + 36));
            for (int i = 0; i < count; i++)
                all[Word(b, place(BitConverter.ToInt32(b, names + 4 * i)), 256)] = place(BitConverter.ToInt32(b, code + 4 * BitConverter.ToUInt16(b, order + 2 * i)));
            return all;
        }

        // The id Kerosene knows the addon in this file by, or null. One without a manifest says it only while it runs, so it
        // has to be in the log of a game that ran before.
        internal static string Id(Target t, string file)
        {
            var f = Of(file);
            if (!f.Addon || f.Id != null)
                return f.Id;
            string log = Path.Combine(t.Mods, "ViceHook.log");
            if (!File.Exists(log))
                return null;
            using (var s = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                s.Seek(-Math.Min(s.Length, 4 << 20), SeekOrigin.End);
                string id = Regex.Matches(new StreamReader(s).ReadToEnd(), @"\baddon ([A-Za-z0-9._-]{1,64}) [^(\r\n]{0,40}\(" + Regex.Escape(Path.GetFileName(file)) + @"\): (?:loaded|waiting|found)", RegexOptions.IgnoreCase)
                                 .Cast<Match>().Select(m => m.Groups[1].Value).LastOrDefault();
                return id != null && Valid(id) ? id : null;
            }
        }

        // Not \s: an empty value would take the next line for its own.
        internal static List<string> Off(string settings)
        {
            var m = Regex.Matches(settings, @"(?m)^[ \t]*addon_disabled[ \t]*=([^\r\n]*)").Cast<Match>().LastOrDefault();
            return m == null ? new List<string>() : m.Groups[1].Value.Split(',').Select(id => id.Trim()).Where(id => id != "").Distinct().ToList();
        }

        internal static bool All(Target t)
        {
            return Plan.ReadOption(t, "addons_enabled", true);
        }

        // file: one addon's, by its name in the mods folder. Null: the switch for all of them.
        internal static void Set(Target t, string file, bool on)
        {
            Files.Require(t.Installed, "Kerosene isn’t installed there any more.");
            string id = null;
            if (file != null)
            {
                Files.Require(Path.GetFileName(file) == file && file.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) && !Files.CI.Equals(file, "Kerosene.asi") &&
                                  File.Exists(Path.Combine(t.Mods, file)), "That addon isn’t there any more. Search again.");
                id = Id(t, Path.Combine(t.Mods, file));
                Files.Require(id != null, "Kerosene can’t switch this one off.");
            }
            Write(t, text =>
            {
                if (id == null)
                    return All(t) == on ? text : Plan.SetOption(text, "addons_enabled", on ? "1" : "0", null);
                var off = Off(text);
                return off.Contains(id) != on ? text : Plan.SetOption(text, "addon_disabled", String.Join(",", on ? off.Where(x => x != id) : off.Concat(new[] { id })), null);
            });
            SetupLog.Write("addon.switched on=" + (on ? 1 : 0) + " all=" + (id == null ? 1 : 0));
        }

        // One safe change of settings.ini, with every other line as it was.
        static void Write(Target t, Func<string, string> change)
        {
            Files.Require(t.Installed, "Kerosene isn’t installed there any more.");
            Files.Require(!t.Carries && !t.Elsewhere, "Kerosene moves to another folder on " + t.Name + ". Update it first.");
            t.CheckClosed();  // the game writes the same file, and would undo this
            string was = Files.Digest(t.Settings), text = t.Text(t.Settings), now = change(text);
            if (now == text)
                return;
            Files.Require(was == null || (File.GetAttributes(t.Settings) & FileAttributes.ReadOnly) == 0, "Kerosene’s settings can’t be changed, the file is read-only:\n" + t.Settings);
            Batch.Replace(t.Settings, Files.Utf8.GetBytes(now), was);
        }

        // As Kerosene reads it: the last line with that name counts.
        internal static string Value(string settings, string key)
        {
            var m = Regex.Matches(settings, @"(?m)^[ \t]*" + Regex.Escape(key) + @"[ \t]*=([^\r\n]*)").Cast<Match>().LastOrDefault();
            return m == null ? null : m.Groups[1].Value.Trim();
        }

        // ---- The theme it starts in -----------------------------------------------------------------------------------
        // Kerosene's own looks, by their number in its settings (kAccentNames in src/ui.cpp there).
        static readonly string[] Own = { "Vice Violet", "Neon Pink", "Ocean Cyan", "Sunset Drive", "Miami Mint", "Christmas (Limited)" };
        const int Christmas = 5;

        internal sealed class Look
        {
            public string key, name;
            public bool worn;
        }

        // What Kerosene starts in: a theme's file, or "own:" and a number.
        internal static string Wearing(string settings)
        {
            int own;
            string file = Value(settings, "theme_file") ?? "", once = Value(settings, "holiday_2026") ?? "";
            if (!Regex.IsMatch(once, "[1-9]"))
                return "own:" + Christmas;  // it starts in that one once, whatever was picked
            return file != "" ? file : "own:" + (Int32.TryParse(Value(settings, "accent") ?? "", out own) && own >= 0 && own < Own.Length ? own : Value(settings, "accent") == null ? Christmas : 0);
        }

        internal static Look[] Looks(string wearing)
        {
            return Own.Select((n, i) => new Look { key = "own:" + i, name = n, worn = wearing == "own:" + i }).ToArray();
        }

        // The looks in one theme: its .ini files, as Kerosene names them.
        internal static Look[] Looks(string wearing, string prefix, IEnumerable<string> inis, Func<string, string> name)
        {
            return inis.OrderBy(f => f, Files.CI).Select(f => new Look { key = prefix + Path.GetFileName(f), name = name(f), worn = Files.CI.Equals(wearing, prefix + Path.GetFileName(f)) }).ToArray();
        }

        // key: one of those listed for this emulator.
        internal static void Wear(Target t, string key)
        {
            Write(t, text =>
            {
                if (Files.CI.Equals(Wearing(text), key))
                    return text;
                bool own = key.StartsWith("own:", StringComparison.Ordinal);
                if (own)
                    text = Plan.SetOption(text, "accent", key.Substring(4), null);
                return Plan.SetOption(Plan.SetOption(text, "theme_file", own ? "" : key, null), "holiday_2026", "1", null);
            });
            SetupLog.Write("theme.chosen own=" + (key.StartsWith("own:", StringComparison.Ordinal) ? 1 : 0));
        }

        // ---- The menu's switches --------------------------------------------------------------------------------------
        static readonly Dictionary<string, string> Options = new Dictionary<string, string> {
            { "update_check", "update_check" }, { "check_start", "workshop_check_start" }, { "themes", "workshop_auto_themes" }, { "addons", "workshop_auto_addons" }, { "workshop", "workshop_enabled" } };

        // On needs both, as in Kerosene: that it may go online, and that it isn't switched off.
        internal static bool Online(Target t)
        {
            return Plan.ReadOption(t, "workshop_consent", false) && Plan.ReadOption(t, "workshop_enabled", true);
        }

        // The Workshop came with 0.13.5.
        internal static bool HasWorkshop(Target t)
        {
            return !Release.Valid(t.Version) || Release.Compare(t.Version, "0.13.5-alpha") >= 0;
        }

        internal static void Option(Target t, string name, bool on)
        {
            string key;
            Files.Require(name != null && Options.TryGetValue(name, out key), "Kerosene has no such setting.");
            key = Options[name];
            Files.Require(name == "update_check" || HasWorkshop(t), "This Kerosene has no Workshop yet. Update it first.");
            Write(t, text =>
            {
                string value = on ? "1" : "0";
                if (name == "workshop" && on && Value(text, "workshop_consent") != "1")
                    text = Plan.SetOption(text, "workshop_consent", "1", null);
                return Value(text, key) == value ? text : Plan.SetOption(text, key, value, null);
            });
            SetupLog.Write("option.set name=" + name + " on=" + (on ? 1 : 0));
        }
    }
}
