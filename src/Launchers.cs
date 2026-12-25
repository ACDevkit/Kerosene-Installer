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
