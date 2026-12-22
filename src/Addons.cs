using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace KeroseneSetup
{
    // The manual layout in docs/WORKSHOP.md. No package script, extraction or plugin load.
    sealed class Addon
    {
        public string Source, Name;
        public readonly Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>(Files.CI);
        const int MaxBytes = 64 * 1024 * 1024;
        int size, visited;
        static readonly HashSet<string> Reserved = new HashSet<string>(
            ("kerosene vicehook vicevi vicehookloader sdl3 version winmm winhttp wininet dinput8 dinput dsound dxgi " +
             "d3d9 d3d10 d3d11 d3d12 d3dcompiler_47 opengl32 xinput1_3 xinput1_4 xinput9_1_0 kernel32 user32 " +
             "gdi32 advapi32 ws2_32 bcrypt crypt32 ntdll shell32 ole32 comctl32 dbghelp msvcp140 vcruntime140 " +
             "vcruntime140_1 ucrtbase amd_ags_x64 nvapi64 sl.interposer nvngx_dlss libxess ffx_fsr2_api_x64")
                .Split(' '),
            Files.CI);

        static bool IsDll(byte[] b)
        {
            if (b.Length < 88 || b[0] != 'M' || b[1] != 'Z')
                return false;
            int p = BitConverter.ToInt32(b, 60);
            return p >= 64 && p <= b.Length - 24 && BitConverter.ToInt32(b, p) == 0x4550 &&
                   BitConverter.ToUInt16(b, p + 4) == 0x8664 &&
                   (BitConverter.ToUInt16(b, p + 22) & 0x2000) != 0;
        }

        // An .asi or .dll must be a 64-bit Windows DLL, and not Kerosene or ViceHook under another name. The same check
        // covers files from the Workshop (as Setup 0.1.5 does).
        internal static void CheckPlugin(string rel, byte[] bytes)
        {
            string ext = Path.GetExtension(rel).ToLowerInvariant();
            if (ext != ".asi" && ext != ".dll")
                return;
            Files.Require(IsDll(bytes), "Expected a 64-bit Windows plugin: " + rel);
            string text = System.Text.Encoding.ASCII.GetString(bytes);
            Files.Require(!text.Contains("KEROSENE-VERSION:") && !text.Contains("no .asi plugins in the ViceHook folder"),
                          "A renamed Kerosene or ViceHook binary cannot be used as an addon.");
        }

        void Add(Entry entry, string rel)
        {
            Files.Require(rel.Length <= 160 &&
                              rel.Split('\\').All(s => Regex.IsMatch(s, @"^[A-Za-z0-9._ ()-]{1,64}$") &&
                                                       s == s.Trim() && !s.EndsWith(".")),
                          "Unsupported addon path: " + rel);
            Files.Under(Path.GetDirectoryName(Source) ?? Source, rel);
            string[] parts = rel.Split('\\');
            string ext = Path.GetExtension(rel).ToLowerInvariant();
            if (ext == ".asi" || ext == ".dll")
            {
                var stem = Path.GetFileNameWithoutExtension(rel);
                Files.Require(parts.Length == 1 && !Reserved.Contains(stem) &&
                                  !File.Exists(Path.Combine(Environment.SystemDirectory, stem + ".dll")),
                              "Reserved or nested plugin: " + rel);
            }
            else
            {
                Files.Require(Regex.IsMatch(ext, @"^\.(ini|txt|json|png|bin|cfg|toml|lua|dat|xml|csv)$"),
                              "Unsupported addon file: " + rel);
                Files.Require(
                    parts.Length > 1 &&
                        ((parts.Length >= 4 && Files.CI.Equals(parts[0], "Kerosene") &&
                          Files.CI.Equals(parts[1], "addons")) ||
                         (Files.CI.Equals(parts[0], Name) && !Files.CI.Equals(parts[0], "Kerosene-backup") &&
                          !Files.CI.Equals(parts[0], "mods"))),
                    "Addon data must live in its own folder: " + rel);
            }
            Files.Require(Data.Count < 64 && !Data.ContainsKey(rel),
                          "Too many files or a duplicate path: " + rel);
            var bytes = entry.Read(MaxBytes - size);
            CheckPlugin(rel, bytes);
            size += bytes.Length;
            Data.Add(rel, bytes);
        }

        // The layout in docs/ADDONS.md: one .asi at the top (or under mods, or one wrapper folder down), and its data
        // in its own folder or Kerosene\addons\<id>. From a folder, a single .asi or a ZIP read in memory.
        public static Addon Open(string source)
        {
            source = Files.Full(source);
            return From(source, Sources.Open(source));
        }

        public static Addon From(string source, List<Entry> entries)
        {
            var a = new Addon { Source = source };
            string root = "";
            for (int i = 0; i < 2 && !Asi(entries, root).Any(); i++)
            {
                var dirs = Sources.Dirs(entries, root).ToList();
                var mods = dirs.FirstOrDefault(d => Files.CI.Equals(d, "mods"));
                if (mods != null)
                    root += mods + "\\";
                else if (dirs.Count == 1)
                    root += dirs[0] + "\\";
                else
                    break;
            }
            var asi = Asi(entries, root).Take(2).ToArray();
            Files.Require(asi.Length == 1,
                          "Add one addon at a time, with one .asi at its top or in its mods folder.");
            a.Name = Path.GetFileNameWithoutExtension(asi[0].Path);
            foreach (var e in entries.Where(e => e.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            {
                string rel = e.Path.Substring(root.Length);
                string[] parts = rel.Split('\\');
                Files.Require(++a.visited <= 128 && parts.Length <= 6, "Addon folder is too large or too deep.");
                if (parts.Length > 1 && Regex.IsMatch(parts[0], "^(docs|source|licenses)$", RegexOptions.IgnoreCase))
                    continue;
                if (!Sources.Ignored(parts.Last()))
                    a.Add(e, rel);
            }
            Files.Require(a.Data.ContainsKey(a.Name + ".asi"), "Missing addon plugin.");
            return a;
        }

        static IEnumerable<Entry> Asi(List<Entry> entries, string prefix)
        {
            return Sources.FilesAt(entries, prefix)
                .Where(e => Files.CI.Equals(Path.GetExtension(e.Path), ".asi"));
        }

        public string Digest
        {
            get {
                return Files.Hash(Data[Name + ".asi"]);
            }
        }

        public static void Validate(IEnumerable<Addon> addons)
        {
            var files = new HashSet<string>(Files.CI);
            int count = 0;
            long total = 0;
            foreach (var a in addons)
            {
                total += a.size;
                Files.Require(++count <= 16 && total <= 256L * 1024 * 1024,
                              "Choose up to 16 addons and 256 MB at once.");
                foreach (var f in a.Data.Keys)
                    Files.Require(files.Add(f), "Two addons provide the same path: " + f);
            }
        }
    }
}
