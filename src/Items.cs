using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KeroseneSetup
{
    // One file of something the player dropped: a folder, a single file or a ZIP read in memory.
    // Nothing here is extracted, executed or loaded. Bytes reach the disk only through a reviewed Batch.
    sealed class Entry
    {
        public string Path;
        public long Length;
        public Func<int, byte[]> Read;
    }

    static class Sources
    {
        const int MaxEntries = 256, MaxDepth = 7, MaxZip = 96 * 1024 * 1024;

        public static string Stem(string path)
        {
            string stem = System.IO.Path.GetFileNameWithoutExtension(path);
            // Theme Studio exports are <folder>-1.0.0.zip
            return Regex.Replace(stem, @"-\d{1,4}\.\d{1,4}\.\d{1,4}$", "");
        }

        public static List<Entry> Open(string source)
        {
            source = Files.Full(source);
            Files.NoLinks(source);
            var list = new List<Entry>();
            if (File.Exists(source))
            {
                if (Files.CI.Equals(System.IO.Path.GetExtension(source), ".zip"))
                    return Zip(source);
                string file = source;
                list.Add(new Entry { Path = System.IO.Path.GetFileName(source), Length = new FileInfo(source).Length,
                                     Read = limit => Files.Read(file, limit) });
                return list;
            }
            Files.Require(Directory.Exists(source) && System.IO.Path.GetDirectoryName(source) != null,
                          "Choose an addon or theme: a folder, a ZIP, an .asi or an .ini file.");
            Walk(source, source, 0, list);
            return list;
        }

        static void Walk(string root, string dir, int depth, List<Entry> list)
        {
            Files.Require(depth <= MaxDepth, "That folder is nested too deeply to be an addon or theme.");
            Files.NoLinks(dir);
            foreach (var path in Directory.EnumerateFileSystemEntries(dir))
            {
                Files.NoLinks(path);
                Files.Require(list.Count < MaxEntries, "That folder has too many files to be an addon or theme.");
                if (Directory.Exists(path))
                    Walk(root, path, depth + 1, list);
                else
                {
                    string file = path;
                    list.Add(new Entry { Path = path.Substring(root.Length + 1), Length = new FileInfo(path).Length,
                                         Read = limit => Files.Read(file, limit) });
                }
            }
        }

        static List<Entry> Zip(string source)
        {
            byte[] bytes = Files.Read(source, MaxZip);
            var list = new List<Entry>();
            ZipArchive zip;
            try
            {
                zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            }
            catch (InvalidDataException)
            {
                throw new InvalidDataException("That ZIP can't be read. Download it again.");
            }
            using (zip)
            {
                foreach (var e in zip.Entries)
                {
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\"))
                        continue;
                    string rel = e.FullName.Replace('/', '\\');
                    Files.Require(!System.IO.Path.IsPathRooted(rel) && !rel.Contains(":") &&
                                      rel.Split('\\').All(s => s.Length > 0 && s != "." && s != ".."),
                                  "That ZIP has an unsafe path: " + e.FullName);
                    Files.Require(list.Count < MaxEntries, "That ZIP has too many files to be an addon or theme.");
                    Files.Require(rel.Split('\\').Length <= MaxDepth + 1, "That ZIP is nested too deeply.");
                    // Read now, while the archive is open. Lengths in the header are checked again while reading.
                    byte[] data;
                    using (var s = e.Open()) data = Files.Read(s, (int)Math.Min(MaxZip, 64L * 1024 * 1024));
                    list.Add(new Entry { Path = rel, Length = data.Length, Read = limit =>
                    {
                        Files.Require(data.Length <= limit, "File exceeds the size limit.");
                        return data;
                    } });
                }
            }
            Files.Require(list.Select(x => x.Path).Distinct(Files.CI).Count() == list.Count,
                          "That ZIP lists the same file twice.");
            return list;
        }

        // Folders directly under a prefix ("" for the top).
        public static IEnumerable<string> Dirs(List<Entry> entries, string prefix)
        {
            return entries.Where(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                                      e.Path.Substring(prefix.Length).Contains("\\"))
                .Select(e => e.Path.Substring(prefix.Length).Split('\\')[0])
                .Distinct(Files.CI);
        }

        public static IEnumerable<Entry> FilesAt(List<Entry> entries, string prefix)
        {
            return entries.Where(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                                      !e.Path.Substring(prefix.Length).Contains("\\"));
        }

        public static bool Ignored(string name)
        {
            return Regex.IsMatch(name, @"^(?:readme|credits|license|licence|changelog)(?:\..*)?$|\.(?:pdf|md)$",
                                 RegexOptions.IgnoreCase);
        }
    }

    // A theme as Kerosene finds it: mods\Kerosene\themes\<folder>\theme.ini with its pictures, fonts and sounds,
    // or a single mods\Kerosene\themes\<file>.ini. See data/themes/README.txt in Kerosene.
    sealed class Theme
    {
        public string Source, Name, Folder, File;
        public readonly Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>(Files.CI);
        const int MaxBytes = 8 * 1024 * 1024, MaxFiles = 64, MaxIni = 64 * 1024;
        int size;

        // theme_file in settings.ini, exactly as Kerosene saves it.
        public string Key
        {
            get {
                return Folder != null ? "dir:" + Folder + "/theme.ini" : File;
            }
        }
        public string Main
        {
            get {
                return Folder != null ? Folder + @"\theme.ini" : File;
            }
        }
        public string Digest
        {
            get {
                return Files.Hash(Data[Main]);
            }
        }

        static string Safe(string name)
        {
            name = Regex.Replace(name.Trim(), @"[^A-Za-z0-9._ ()-]", "").Trim().TrimEnd('.');
            Files.Require(name.Length > 0 && name.Length <= 64 &&
                              !Regex.IsMatch(name, @"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",
                                             RegexOptions.IgnoreCase),
                          "Rename the theme's folder to letters and numbers, then add it again.");
            return name;
        }

        void Add(string rel, Entry e)
        {
            Files.Require(rel.Split('\\').All(s => Regex.IsMatch(s, @"^[A-Za-z0-9._ ()-]{1,64}$") &&
                                                   s == s.Trim() && !s.EndsWith(".")) &&
                              rel.Split('\\').Length <= 4,
                          "Unsupported theme file name: " + rel);
            string ext = Path.GetExtension(rel).ToLowerInvariant();
            Files.Require(Regex.IsMatch(ext, @"^\.(ini|png|jpe?g|gif|bmp|ttf|otf|wav|mp3)$"),
                          "Themes hold .ini files, pictures, fonts and sounds. This isn't one: " + rel);
            Files.Require(Data.Count < MaxFiles && !Data.ContainsKey(rel), "Too many theme files, or one twice: " + rel);
            var bytes = e.Read(Math.Min(MaxBytes - size, ext == ".ini" ? MaxIni : MaxBytes));
            if (ext == ".ini")
            {
                string text;
                try
                {
                    text = Files.Utf8.GetString(bytes);
                }
                catch (ArgumentException)
                {
                    throw new InvalidDataException("A theme file isn't UTF-8 text: " + rel);
                }
                Files.Require(text.IndexOf('\0') < 0, "A theme file isn't text: " + rel);
            }
            size += bytes.Length;
            Data.Add(rel, bytes);
        }

        static string ReadName(byte[] ini)
        {
            var m = Regex.Match(Files.Utf8.GetString(ini).TrimStart('\uFEFF'), @"(?im)^\s*name\s*=\s*(.+?)\s*$");
            return m.Success ? m.Groups[1].Value.Trim('"', ' ') : null;
        }

        public static Theme From(string source, List<Entry> all)
        {
            var t = new Theme { Source = source };
            var entries = all.Where(e => !Sources.Ignored(Path.GetFileName(e.Path))).ToList();
            Files.Require(entries.Count > 0, "No theme found.");
            // A Theme Studio export or a mods folder: ...\Kerosene\themes\<theme>
            var marker = new Regex(@"^((?:[^\\]+\\){0,2}?)Kerosene\\themes\\", RegexOptions.IgnoreCase);
            var match = entries.Select(e => marker.Match(e.Path)).FirstOrDefault(m => m.Success);
            string prefix;
            if (match != null)
            {
                prefix = match.Value;
                Files.Require(entries.All(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
                              "That ZIP has files outside Kerosene\\themes. Use an addon or theme by itself.");
                var dirs = Sources.Dirs(entries, prefix).ToList();
                var top = Sources.FilesAt(entries, prefix).ToList();
                Files.Require(dirs.Count + top.Count == 1, "Add one theme at a time.");
                if (top.Count == 1)
                    return Flat(t, top[0], Path.GetFileName(top[0].Path));
                t.Folder = Safe(dirs[0]);
                Files.Require(entries.Any(e => Files.CI.Equals(e.Path, prefix + dirs[0] + @"\theme.ini")),
                              "A theme folder needs a theme.ini: " + dirs[0]);
                foreach (var e in entries)
                    t.Add(t.Folder + "\\" + e.Path.Substring(prefix.Length + dirs[0].Length + 1), e);
                return t.Done();
            }
            // A folder or ZIP holding the theme itself, possibly wrapped in one more folder.
            prefix = "";
            for (int i = 0; i < 2 && !Sources.FilesAt(entries, prefix).Any(e => e.Path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)); i++)
            {
                var dirs = Sources.Dirs(entries, prefix).ToList();
                if (dirs.Count != 1 || Sources.FilesAt(entries, prefix).Any())
                    break;
                prefix += dirs[0] + "\\";
            }
            var inis = Sources.FilesAt(entries, prefix)
                           .Where(e => e.Path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)).ToList();
            Files.Require(inis.Count > 0, "No theme found. A theme has a theme.ini or another .ini at its top.");
            Files.Require(entries.All(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
                          "Add one theme at a time.");
            if (entries.Count == 1 && !Files.CI.Equals(Path.GetFileName(inis[0].Path), "theme.ini"))
                return Flat(t, inis[0], Path.GetFileName(inis[0].Path));
            var main = inis.FirstOrDefault(e => Files.CI.Equals(Path.GetFileName(e.Path), "theme.ini"));
            Files.Require(main != null || inis.Count == 1,
                          "That theme has several .ini files and no theme.ini, so Kerosene wouldn't know which to use.");
            string folder = prefix.Length > 0 ? prefix.TrimEnd('\\').Split('\\').Last()
                            : System.IO.File.Exists(source) ? Sources.Stem(source) : Path.GetFileName(source);
            t.Folder = Safe(folder);
            foreach (var e in entries)
            {
                string rel = e.Path.Substring(prefix.Length);
                // A lone .ini under another name becomes the folder's theme.ini, which is what Kerosene looks for.
                if (main == null && e == inis[0])
                    rel = "theme.ini";
                t.Add(t.Folder + "\\" + rel, e);
            }
            return t.Done();
        }

        static Theme Flat(Theme t, Entry e, string file)
        {
            t.File = Safe(file);
            t.Add(t.File, e);
            return t.Done();
        }

        Theme Done()
        {
            Name = ReadName(Data[Main]) ?? (Folder ?? Path.GetFileNameWithoutExtension(File));
            if (Name.Length > 48)
                Name = Name.Substring(0, 48);
            return this;
        }

        public static void Validate(IEnumerable<Theme> themes)
        {
            var seen = new HashSet<string>(Files.CI);
            int n = 0;
            foreach (var t in themes)
            {
                Files.Require(++n <= 16, "Choose up to 16 themes at once.");
                Files.Require(seen.Add(t.Folder ?? t.File), "Two themes use the same name: " + (t.Folder ?? t.File));
            }
        }
    }

    static class Dropped
    {
        // An addon if it has a plugin, otherwise a theme if it has an .ini.
        public static object Open(string path)
        {
            Files.Require(!String.IsNullOrWhiteSpace(path), "Choose an addon or theme.");
            path = Files.Full(path);
            var entries = Sources.Open(path);
            if (entries.Any(e => Files.CI.Equals(Path.GetExtension(e.Path), ".asi")))
                return Addon.From(path, entries);
            if (entries.Any(e => Files.CI.Equals(Path.GetExtension(e.Path), ".ini")))
                return Theme.From(path, entries);
            throw new InvalidDataException("No addon or theme in " + Path.GetFileName(path) +
                                           ". An addon has an .asi file and a theme has an .ini file.");
        }
    }
}
