using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace KeroseneSetup
{
    // What's new in a Kerosene release, read from the notes of the release itself, so nothing about it is typed in here.
    // The notes have "## ✨ Highlights" with a "### name", its place in the menu in *italics* and "- **what** more" lines, and
    // "## 🆕 Also new" with such lines only. A small update has neither: then it's "## Fixed" and "## Changed". Notes that look
    // different give fewer items or none, and the page then links to them.
    sealed class News
    {
        public sealed class Item
        {
            public string name, few, place;  // few: what fits on Home
            public string[] lines;
        }

        public string version, on;
        public Item[] items, more;
        public bool small;  // fixes and changes only

        // The notes of the release that's built in: a first line with its version and day, then the notes.
        public static News BuiltIn()
        {
            var text = Files.Utf8.GetString(Release.Resource("News.md")).Split(new[] { '\n' }, 2);
            var head = text[0].Trim().Split(' ');
            return head.Length == 2 && text.Length == 2 ? Read(head[0], head[1], text[1]) : null;
        }

        public static News Read(string tag, string published, string notes)
        {
            DateTime day;
            var news = new News {
                version = tag, items = new Item[0], more = new Item[0],
                on = DateTime.TryParse(published, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out day)
                         ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null
            };
            if (String.IsNullOrEmpty(notes) || notes.Length > 200000)
                return news;
            Item[] fixes = new Item[0], changes = new Item[0];
            foreach (var part in Regex.Split(notes.Replace("\r", ""), @"(?m)^## ").Skip(1))
            {
                string title = part.Split('\n')[0];
                if (Regex.IsMatch(title, @"\bhighlights\b", RegexOptions.IgnoreCase))
                    news.items = Items(part);
                else if (Regex.IsMatch(title, @"\balso new\b", RegexOptions.IgnoreCase))
                    news.more = Items(part);
                else if (Regex.IsMatch(title, @"\bfixed\b", RegexOptions.IgnoreCase))
                    fixes = Items(Own(part));
                else if (Regex.IsMatch(title, @"\bchanged\b", RegexOptions.IgnoreCase))
                    changes = Items(Own(part));
            }
            if (news.items.Length == 0)
            {
                news.items = news.more;
                news.more = new Item[0];
            }
            if (news.items.Length == 0 && fixes.Length + changes.Length > 0)
            {
                news.small = true;
                news.items = fixes.Length > 0 ? fixes : changes;
                news.more = fixes.Length > 0 ? changes : news.more;
            }
            return news;
        }

        // Without what comes after a line like "**Good to know:**", which is about the whole release.
        static string Own(string part)
        {
            return Regex.Split(part, @"(?m)^\*\*[^*\n]+:\*\*[ \t]*$")[0];
        }

        static Item[] Items(string part)
        {
            var all = new List<Item>();
            var parts = Regex.Split(part, @"(?m)^### ");
            Loose(all, parts[0]);
            foreach (string one in parts.Skip(1))
            {
                string name = Regex.Replace(Plain(one.Split('\n')[0]), @"^[^\p{L}\p{N}]+", "");
                if (Files.CI.Equals(name, "And"))  // the rest of the list, under a heading that says nothing
                {
                    Loose(all, one);
                    continue;
                }
                var place = Regex.Match(one, @"(?m)^\*([^*\n]+)\*");
                Add(all, name, place.Success ? Plain(place.Groups[1].Value) : null, Lines(one),
                    Regex.Match(one, @"(?m)^[-*] +\*\*(.+?)\*\*").Groups[1].Value);
            }
            return all.Take(24).ToArray();
        }

        // Lines without a heading over them are items themselves.
        static void Loose(List<Item> all, string part)
        {
            foreach (Match m in Regex.Matches(part, @"(?m)^[-*] +(.+)$"))
            {
                // "**What** (*Where in the menu*): how"
                string line = m.Groups[1].Value;
                var bold = Regex.Match(line, @"^\*\*(.+?)\*\*\s*(?:\(\*([^*]+)\*[^()]*\))?(.*)$");
                string rest = Plain(bold.Groups[3].Value), place = Plain(bold.Groups[2].Value);
                // Two or more things in one line: the whole of it, since the rest makes no sense alone.
                if (Regex.IsMatch(rest, @"^(,|and\b)") && bold.Groups[3].Value.Contains("**"))
                    rest = Plain(line);
                rest = Regex.Replace(rest, @"^[:,.–-]\s*", "");
                Add(all, Plain(bold.Success ? bold.Groups[1].Value : line).TrimEnd('.', ':'), place == "" ? null : place,
                    rest == "" ? new string[0] : new[] { Char.ToUpper(rest[0], CultureInfo.InvariantCulture) + rest.Substring(1) });
            }
        }

        static void Add(List<Item> all, string name, string place, string[] lines, string lead = "")
        {
            if (name != "")
                all.Add(new Item { name = Cut(name, 90), few = Cut(Plain(lead == "" ? lines.FirstOrDefault() ?? "" : lead).TrimEnd('.', ':'), 46, ""),
                                   place = place, lines = lines.Select(l => Cut(l, 400)).ToArray() });
        }

        // The lines under a heading, or its sentences when there are none.
        static string[] Lines(string one)
        {
            var lines = Regex.Matches(one, @"(?m)^[-*] +(.+)$").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            if (lines.Count == 0)
                lines = one.Split('\n').Skip(1).Where(l => !Regex.IsMatch(l, @"^\s*(\*[^*\s]|[|<>#]|---)")).ToList();
            return lines.Select(Plain).Where(l => l != "").Take(6).ToArray();
        }

        // Markdown as plain words. Brackets with nothing but issue numbers go. The page still shows it as text, never as HTML.
        internal static string Plain(string s)
        {
            s = Regex.Replace(s, @"!\[[^\]]*\]\([^)]*\)|<!--.*?-->|</?[a-zA-Z][^>]*>", "");
            s = Regex.Replace(s, @"\[([^\]]*)\]\([^)]*\)", "$1");
            s = Regex.Replace(s, @"\s*\((?:[^()]*?#\d+[^()]*)\)", "");
            s = Regex.Replace(s, @",?\s*(?:who also )?(?:asked for|reported|for)(?: it)?(?: by [\w-]+)?(?: in)?\s+#\d+(?:(?:,| and|, and) #\d+)*", "");
            s = Regex.Replace(s, @"\*\*|`|(?<!\w)\*(?=\S)|(?<=\S)\*(?!\w)", "");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        // Shorter: at the last comma or full stop that fits, or else at a word. What comes before a comma can stand by
        // itself in a headline, which passes an empty more.
        internal static string Cut(string s, int max, string more = "…")
        {
            if (s.Length <= max)
                return s;
            int at = Enumerable.Range(max / 3, max - max / 3).LastOrDefault(i => ",.:;(".IndexOf(s[i]) >= 0 && s[i + 1] == ' ' || s[i] == '(');
            if (at > 0)
                return s.Substring(0, at).Trim() + (s[at] == ',' ? more : "");
            at = s.LastIndexOf(' ', max - 1);
            return s.Substring(0, at > 0 ? at : Char.IsHighSurrogate(s[max - 2]) ? max - 2 : max - 1) + "…";
        }
    }
}
