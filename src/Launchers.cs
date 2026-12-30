using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace KeroseneSetup
{
    // The settings of launchers that load Kerosene only when they're told to. Each of these takes a file's text (or bytes)
    // and gives back the new one, the same one when nothing has to change, or null when it isn't a file to change.
    // They follow install.bat of Kerosene 0.15.0, which was tried with the launchers themselves.
    static class Launchers
    {
        // One byte is one character, so everything but the edited line stays exactly as it was, in any encoding.
        static readonly Encoding Latin = Encoding.GetEncoding(28591);
        const string Mark = "\u00EF\u00BB\u00BF";

        static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        }

        static Dictionary<string, object> Parse(string text)
        {
            try
            {
                return Json().DeserializeObject(text.TrimStart('\uFEFF')) as Dictionary<string, object>;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        static string Decode(byte[] bytes)
        {
            try
            {
                return Files.Utf8.GetString(bytes);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        static byte[] Edit(byte[] file, Func<string, string> edit)
        {
            if (file != null && Array.IndexOf(file, (byte)0) >= 0)
                return null; // UTF-16, or no text at all.
            string text = Latin.GetString(file ?? new byte[0]), mark = text.StartsWith(Mark, StringComparison.Ordinal) ? Mark : "";
            string old = text.Substring(mark.Length), now = edit(old);
            return now == old && file != null ? file : Latin.GetBytes(mark + now);
        }

        static string Append(string text, string line, string end)
        {
            return text + (text.Length > 0 && !text.EndsWith("\n") ? end : "") + line + end;
        }

        // Nerr 7: "trainer = kerosene" (or off, or menyoo) in runtime\options.ini.
        public static byte[] Nerr(byte[] file, bool on)
        {
            return Edit(file, text =>
            {
                var line = new Regex(@"(?m)^([ \t]*trainer[ \t]*=[ \t]*)([^\r\n]*?)([ \t]*\r?)$");
                if (!on)
                    return line.Replace(text, m => m.Groups[2].Value == "kerosene" ? m.Groups[1].Value + "off" + m.Groups[3].Value
                                                                                   : m.Value);
                if (line.IsMatch(text))
                    return line.Replace(text, m => m.Groups[1].Value + "kerosene" + m.Groups[3].Value);
                return Append(text, "trainer = kerosene", text.Contains("\n") && !text.Contains("\r\n") ? "\n" : "\r\n");
            });
        }

        // SHADDER 12: its Mod Menu, in shadder-v12.ini. Its launcher sets engine\mods up by it at every Play.
        public static byte[] Shadder(byte[] file, bool on)
        {
            return Edit(file, text =>
            {
                Func<string, string, string> set = (key, value) =>
                {
                    var line = new Regex(@"(?mi)^[ \t]*" + key + @"[ \t]*=[^\r\n]*");
                    return line.IsMatch(text) ? line.Replace(text, key + "=" + value) : Append(text, key + "=" + value, "\r\n");
                };
                if (on)
                {
                    text = set("EnableWorldSmith", "0");
                    return set("ModMenu", "kerosene");
                }
                return Regex.IsMatch(text, @"(?mi)^[ \t]*ModMenu[ \t]*=[ \t]*kerosene[ \t]*\r?$") ? set("ModMenu", "off") : text;
            });
        }

        // DarlingLucia: "allowNativeMods" in launcher-settings.json. Only that word changes.
        public static byte[] Lucia(byte[] file)
        {
            string text = Decode(file);
            var had = text == null ? null : Parse(text);
            object value;
            if (had == null || !had.TryGetValue("allowNativeMods", out value) || !(value is bool))
                return null;
            if ((bool)value)
                return file;
            var line = new Regex("(\"allowNativeMods\"\\s*:\\s*)false");
            if (line.Matches(text).Count != 1)
                return null;
            text = line.Replace(text, "${1}true");
            had = Parse(text);
            return had != null && true.Equals(had["allowNativeMods"]) ? Files.Utf8.GetBytes(text) : null;
        }

        // ---- Coroq ----------------------------------------------------------------------------------------------------
        // Coroq starts a DLL with the game only when its settings list it, by its full path, under "scriptHooks". A game in
        // its library can have a list of its own. The file is one line with numbers no parser keeps, so only the lists
        // that have to change are written again.

        // Where each part of an object or list is, by its name or place: from its first character to the one behind it.
        static List<KeyValuePair<string, int[]>> Parts(string json, int at)
        {
            var parts = new List<KeyValuePair<string, int[]>>();
            bool named = json[at] == '{';
            int i = Skip(json, at + 1);
            while (json[i] != '}' && json[i] != ']')
            {
                string name = null;
                if (named)
                {
                    int end = End(json, i);
                    name = (string)Json().DeserializeObject(json.Substring(i, end - i));
                    i = Skip(json, end);
                    Files.Require(json[i] == ':', "Not JSON");
                    i = Skip(json, i + 1);
                }
                int stop = End(json, i);
                parts.Add(new KeyValuePair<string, int[]>(name, new[] { i, stop }));
                i = Skip(json, stop);
                if (json[i] == ',')
                    i = Skip(json, i + 1);
            }
            return parts;
        }

        static int Skip(string json, int i)
        {
            while (" \t\r\n".IndexOf(json[i]) >= 0)
                i++;
            return i;
        }

        // Behind the value that starts here.
        static int End(string json, int i)
        {
            if (json[i] == '"')
            {
                for (i++; json[i] != '"'; i++)
                    if (json[i] == '\\')
                        i++;
                return i + 1;
            }
            if (json[i] != '{' && json[i] != '[')
            {
                int from = i;
                while (",]} \t\r\n".IndexOf(json[i]) < 0)
                    i++;
                Files.Require(i > from, "Not JSON");
                return i;
            }
            int depth = 0;
            do
            {
                if (json[i] == '"')
                {
                    i = End(json, i);
                    continue;
                }
                depth += json[i] == '{' || json[i] == '[' ? 1 : json[i] == '}' || json[i] == ']' ? -1 : 0;
                i++;
            } while (depth > 0);
            return i;
        }

        static string Quote(string s)
        {
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        static readonly Regex OldHook = new Regex(@"[\\/]ViceHook(Coroq|Kelvaroq)\.dll$", RegexOptions.IgnoreCase),
                              AnyHook = new Regex(@"[\\/]ViceHook\.dll$", RegexOptions.IgnoreCase);

        static List<string> Strings(Dictionary<string, object> at, string name)
        {
            object list;
            return at.TryGetValue(name, out list) && list is object[] ? ((object[])list).OfType<string>().ToList() : new List<string>();
        }

        // The DLLs its settings list for every game.
        public static List<string> CoroqHooks(string settings)
        {
            try
            {
                return Strings(Parse(Files.Text(settings)) ?? new Dictionary<string, object>(), "scriptHooks");
            }
            catch (Exception)
            {
                return new List<string>();  // it can't be read now
            }
        }

        // hook in the lists, or out of them. Null when that can't be, and why says what's in the way ("" for the file itself).
        public static byte[] Coroq(byte[] file, string hook, bool on, out string why)
        {
            why = "";
            string text = file == null ? null : Decode(file);
            if (text == null)
                return null;
            string mark = text.StartsWith("\uFEFF", StringComparison.Ordinal) ? "\uFEFF" : "", json = text.Substring(mark.Length);
            var read = Parse(json);
            if (read == null || !read.ContainsKey("schema_version"))
                return null;
            var edits = new List<Tuple<int, int, string>>();
            Func<string, string> plain = p => p.Replace('/', '\\');
            // One list. must: Kerosene doesn't start without it.
            Func<int, Dictionary<string, object>, bool, string> list = (at, now, must) =>
            {
                List<string> before = Strings(now, "scriptHooks"), resting = Strings(now, "scriptHooksOff");
                var hooks = before.Where(p => !(on && OldHook.IsMatch(p)) && !Files.CI.Equals(plain(p), hook)).ToList();
                if (on)
                {
                    if (must && hooks.Any(p => AnyHook.IsMatch(p) && File.Exists(p)))
                        return "its settings start another ViceHook, and only one can run";
                    int place = before.FindIndex(p => Files.CI.Equals(plain(p), hook));
                    if (place >= 0)
                        hooks.Insert(Math.Min(before.Take(place).Count(hooks.Contains), hooks.Count), before[place]);
                    else if (hooks.Count < 16)
                        hooks.Add(hook);
                    else if (must)
                        return "all 16 of its script hooks are used";
                }
                var off = resting.Where(p => !(on && OldHook.IsMatch(p)) && !Files.CI.Equals(plain(p), hook)).ToList();
                var parts = Parts(json, at);
                foreach (var change in new[] { Tuple.Create("scriptHooks", before, hooks), Tuple.Create("scriptHooksOff", resting, off) })
                {
                    if (change.Item2.SequenceEqual(change.Item3))
                        continue;
                    string with = "[" + String.Join(",", change.Item3.Select(Quote)) + "]";
                    var had = parts.Where(p => p.Key == change.Item1).ToList();
                    if (had.Count > 0)
                        edits.Add(Tuple.Create(had.Last().Value[0], had.Last().Value[1], with));
                    else
                        edits.Add(Tuple.Create(at + 1, at + 1, Quote(change.Item1) + ":" + with + (parts.Count > 0 ? "," : "")));
                }
                return null;
            };
            try
            {
                int top = Skip(json, 0);
                why = list(top, read, true);
                if (why != null)
                    return null;
                object games;
                if (read.TryGetValue("library", out games) && games is object[])
                {
                    var places = Parts(json, Parts(json, top).Last(p => p.Key == "library").Value[0]);
                    for (int i = 0; i < places.Count; i++)
                    {
                        var game = ((object[])games)[i] as Dictionary<string, object>;
                        object own;
                        bool must = game != null && game.TryGetValue("ownMods", out own) && true.Equals(own);
                        if (game == null || !must && Strings(game, "scriptHooks").Count == 0)
                            continue;
                        why = list(places[i].Value[0], game, must);
                        if (why != null)
                            return null;
                    }
                }
                foreach (var e in edits.OrderByDescending(e => e.Item1))
                    json = json.Substring(0, e.Item1) + e.Item3 + json.Substring(e.Item2);
                // Read again, as Coroq will.
                read = Parse(json);
                why = "";
                return read != null && Strings(read, "scriptHooks").Any(p => Files.CI.Equals(plain(p), hook)) == on ? Files.Utf8.GetBytes(mark + json) : null;
            }
            catch (Exception)
            {
                why = "";  // not quite JSON: Coroq's own page is the way
                return null;
            }
        }

        // Where DarlingLucia keeps its mods, when its settings move them.
        public static string LuciaData(string settings)
        {
            object folder = null;
            try
            {
                var read = File.Exists(settings) ? Parse(Files.Text(settings)) : null;
                if (read != null)
                    read.TryGetValue("dataDir", out folder);
            }
            catch (Exception)
            { /* A damaged file moves nothing. */
            }
            return String.IsNullOrWhiteSpace(folder as string) ? null : (string)folder;
        }
    }
}
