using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // The Workshop as kerosene.gg serves it to Kerosene (docs/WORKSHOP.md, src/workshop.cpp): a signed catalog, files by
    // hash, pictures by hash. The installer trusts the signature, not the server, and checks every item and file the way the
    // game does, then records what it installed in the game's own Kerosene\workshop\installed.json, so the menu's
    // Workshop updates and removes it like any other Workshop install.
    sealed class WorkshopFile
    {
        public string Path, Sha;
        public long Size;
    }

    sealed class WorkshopItem
    {
        public string Id, Type, Name, Author, Summary, Description, Version, MinKerosene, Changelog, Thumb, Page, Updated,
            AddonId;
        public int Api;
        public bool Featured, Reviewed;
        public long Downloads, Size;
        public readonly List<string> Tags = new List<string>(), Targets = new List<string>(), Requires = new List<string>();
        public readonly List<WorkshopFile> Files = new List<WorkshopFile>();
        public bool IsAddon
        {
            get {
                return Type == "addon";
            }
        }
        public string AddonIdOrId
        {
            get {
                return String.IsNullOrEmpty(AddonId) ? Id : AddonId;
            }
        }
        // The theme files Kerosene lists, one per top-level .ini, as theme_file names them.
        public IEnumerable<string> ThemeInis
        {
            get {
                return Files.Where(f => !f.Path.Contains("/") && Workshop.Ext(f.Path) == ".ini").Select(f => f.Path)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    sealed class Revoked
    {
        public string Id, Version, Reason;
    }

    sealed class Catalog
    {
        public long Sequence;
        public byte[] Index, Signature;  // exactly as signed: the game's own cache can hold them
        public readonly List<WorkshopItem> Items = new List<WorkshopItem>();
        public readonly List<Revoked> Revoked = new List<Revoked>();
        public WorkshopItem Find(string id)
        {
            return Items.FirstOrDefault(i => i.Id == id);
        }
        public WorkshopItem FindAddon(string addonId)
        {
            return Items.FirstOrDefault(i => i.IsAddon && i.AddonIdOrId == addonId);
        }
        public Revoked RevokedFor(string id, string version)
        {
            return Revoked.FirstOrDefault(r => r.Id == id && (r.Version == "*" || r.Version == version));
        }
    }

    // A Workshop install as installed.json has it.
    sealed class WorkshopRecord
    {
        public string Id, Type, Version, Name;
        public bool AutoUpdate = true;
        public readonly List<WorkshopFile> Files = new List<WorkshopFile>();
    }

    // What the player chose in the Workshop: items to install or update (with their verified files), items to remove,
    // the Workshop theme to start in ("ws:<id>/<file>.ini"), and the menu's Workshop switches (null: unchanged).
    sealed class WorkshopChanges
    {
        public bool? Consent;
        public readonly List<WorkshopItem> Install = new List<WorkshopItem>();
        public readonly HashSet<string> Remove = new HashSet<string>();
        public readonly Dictionary<string, Dictionary<string, byte[]>> Data =
            new Dictionary<string, Dictionary<string, byte[]>>();
        public Catalog Catalog;
        public string Wear, WearName;
        public bool Empty
        {
            get {
                return Install.Count == 0 && Remove.Count == 0;
            }
        }
    }

    // One line of an addon's KEROSENE_ADDON_REQUIRES: "lib >= 1.2" needs it, "?lib" would like it, "!lib" can't run with it.
    sealed class Need
    {
        public string Id, Op, Version, Line;
        public bool Optional, Conflict;
    }

    static class Workshop
    {
        public const string Base = "https://kerosene.gg/workshop/v1/";
        public const string Oldest = "0.13.5";  // the first Kerosene with the Workshop (and addon API 1.3)
        public const int Api = 3;
        const int IndexMax = 4 << 20, ThumbMax = 256 << 10, ThemeMax = 8 << 20, AddonMax = 64 << 20, MaxFiles = 64;

        // src/workshop_keys.inc: the keys whose signature this build accepts. Tests add their own.
        public static readonly List<byte[]> Keys = new List<byte[]> {
            Ed25519.Hex("ba414a005987c9aab18dcd5a91a7e04c7a791b0a57f1a7e5d6ef07800536e2cf"),  // kerosene.gg, 2026-12-17
        };

        // The network: kerosene.gg over HTTPS only (Release.Get). Tests serve a folder instead.
        public static Func<string, int, string, byte[]> Get = (rel, max, purpose) =>
            Release.Get(Base + rel, max, "workshop " + purpose);

        static readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
        static readonly object gate = new object();

        // ---- versions ------------------------------------------------------------------------------------------------
        // Workshop authors write "1.0" and "v1.2.3" too: compare them as 1.0.0 and 1.2.3 (as Setup 0.1.5 does).
        public static string Version(string tag)
        {
            string v = (tag ?? "").Trim().TrimStart('v', 'V').Split('+')[0];
            v = Regex.Replace(v, @"^(\d+\.\d+)(?=-|$)", "$1.0");
            return Release.Valid(v) ? v : null;
        }

        // Above zero when a is newer than b. Versions that can't be read compare equal.
        public static int Compare(string a, string b)
        {
            string x = Version(a), y = Version(b);
            return x == null || y == null ? 0 : Release.Compare(x, y);
        }

        public static IEnumerable<Need> Requirements(WorkshopItem it)
        {
            foreach (var raw in it.Requires)
            {
                var m = Regex.Match(raw, @"^\s*([?!]?)\s*([A-Za-z0-9._-]+)\s*(?:(>=|<=|>|<|=)\s*([vV]?[0-9][0-9A-Za-z.+-]*))?\s*$");
                if (m.Success)
                    yield return new Need { Line = raw.Trim(), Id = m.Groups[2].Value, Optional = m.Groups[1].Value == "?",
                                            Conflict = m.Groups[1].Value == "!",
                                            Op = m.Groups[3].Success ? m.Groups[3].Value : null,
                                            Version = m.Groups[4].Success ? m.Groups[4].Value : null };
            }
        }

        // Does this version meet the line's condition? No version on the line: any version does.
        public static bool Meets(Need n, string version)
        {
            if (n.Version == null)
                return true;
            int c = Compare(version, n.Version);
            return n.Op == ">" ? c > 0 : n.Op == "<" ? c < 0 : n.Op == "<=" ? c <= 0 : n.Op == "=" ? c == 0 : c >= 0;
        }

        // ---- the rules the game applies (workshop.cpp checkItem and friends) ---------------------------------------
        public static string Ext(string p)
        {
            int s = p.LastIndexOfAny(new[] { '.', '/' });
            return s < 0 || p[s] != '.' ? "" : p.Substring(s).ToLowerInvariant();
        }

        static bool Reserved(string seg)
        {
            seg = seg.ToLowerInvariant();
            int dot = seg.IndexOf('.');
            if (dot >= 0)
                seg = seg.Substring(0, dot);
            return Regex.IsMatch(seg, "^(con|prn|aux|nul|com[0-9]|lpt[0-9])$");
        }

        public static bool ValidId(string id)
        {
            return !String.IsNullOrEmpty(id) && id.Length <= 64 && id[0] != '.' && id[0] != '-' &&
                   Regex.IsMatch(id, @"^[A-Za-z0-9._-]+$") && !Files.CI.Equals(id, "kerosene") &&
                   !Files.CI.Equals(id, "vicehook");
        }

        static bool ValidPath(string p)
        {
            if (String.IsNullOrEmpty(p) || p.Length > 160 || p.EndsWith("/"))
                return false;
            var segs = p.Split('/');
            return segs.Length <= 6 &&
                   segs.All(s => s.Length > 0 && s.Length <= 64 && s != "." && s != ".." && !s.EndsWith(".") &&
                                 !s.EndsWith(" ") && !s.StartsWith(" ") && Regex.IsMatch(s, @"^[A-Za-z0-9._ ()-]+$") &&
                                 !Reserved(s));
        }

        static bool ValidSha(string s)
        {
            return s != null && Regex.IsMatch(s, "^[0-9a-f]{64}$");
        }

        static readonly string[] SystemDlls =
            ("version winmm winhttp wininet dinput8 dinput dsound dxgi d3d9 d3d10 d3d11 d3d12 d3dcompiler_47 opengl32 " +
             "xinput1_3 xinput1_4 xinput9_1_0 kernel32 user32 gdi32 advapi32 ws2_32 bcrypt crypt32 ntdll shell32 ole32 " +
             "comctl32 dbghelp msvcp140 vcruntime140 vcruntime140_1 ucrtbase amd_ags_x64 nvapi64 sl.interposer nvngx_dlss " +
             "libxess ffx_fsr2_api_x64").Split(' ');

        static string AddonPathProblem(string path)
        {
            string l = path.ToLowerInvariant(), ext = Ext(l);
            bool top = !l.Contains("/");
            if (!new[] { ".asi", ".dll", ".ini", ".txt", ".json", ".png", ".bin", ".cfg", ".toml", ".lua", ".dat", ".xml", ".csv" }
                     .Contains(ext))
                return "a kind of file an addon may not install: " + path;
            if ((ext == ".asi" || ext == ".dll") && !top)
                return "an .asi or .dll goes beside Kerosene.asi, not in a folder: " + path;
            if (l == "kerosene.asi" || l == "vicehook.dll" || l == "vicehook.ini" || l.StartsWith("kerosene-backup/"))
                return "Kerosene's own file: " + path;
            if (l.StartsWith("kerosene/") && (!l.StartsWith("kerosene/addons/") || l.Count(c => c == '/') < 3))
                return "an addon's files in Kerosene's folder go in Kerosene/addons/<its folder>/: " + path;
            if (ext == ".dll" && SystemDlls.Contains(l.Substring(0, l.Length - 4)))
                return "a DLL named like one of Windows' or the game's: " + path;
            return null;
        }

        static string ThemeFileProblem(string ext, long size)
        {
            long max = ext == ".ini" ? 64 << 10 : ext == ".ttf" || ext == ".otf" ? 4 << 20
                       : ext == ".wav" || ext == ".mp3"                     ? 1 << 20
                       : ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".gif" ? 8 << 20 : -1;
            if (max < 0)
                return "a kind of file a theme may not hold";
            return size <= max ? null : "too big for a theme's " + ext + " file";
        }

        static string Problem(WorkshopItem it)
        {
            if (!ValidId(it.Id))
                return "bad id";
            if (it.Type != "theme" && it.Type != "addon")
                return "unknown type " + it.Type;
            if (Version(it.Version) == null)
                return "bad version " + it.Version;
            if (String.IsNullOrEmpty(it.Name))
                return "no name";
            if (it.Files.Count == 0 || it.Files.Count > MaxFiles)
                return "no files, or too many";
            if (!String.IsNullOrEmpty(it.Thumb) && !ValidSha(it.Thumb))
                return "bad picture hash";
            if (!String.IsNullOrEmpty(it.MinKerosene) && Version(it.MinKerosene) == null)
                return "bad min_kerosene";
            long total = 0;
            int asi = 0, ini = 0;
            var seen = new HashSet<string>(Files.CI);
            foreach (var f in it.Files)
            {
                if (!ValidPath(f.Path))
                    return "bad path " + f.Path;
                if (!seen.Add(f.Path))
                    return "the same path twice: " + f.Path;
                if (!ValidSha(f.Sha) || f.Size < 0)
                    return "bad hash for " + f.Path;
                total += f.Size;
                string ext = Ext(f.Path), why;
                if (it.Type == "theme")
                {
                    if ((why = ThemeFileProblem(ext, f.Size)) != null)
                        return why + ": " + f.Path;
                    if (ext == ".ini" && !f.Path.Contains("/"))
                        ini++;
                }
                else
                {
                    if ((why = AddonPathProblem(f.Path)) != null)
                        return why;
                    if (ext == ".asi")
                        asi++;
                }
            }
            if (it.Type == "theme" && ini == 0)
                return "a theme without an .ini at its top";
            if (it.Type == "addon" && asi < 1)
                return "an addon without an .asi";
            if (total > (it.Type == "theme" ? ThemeMax : AddonMax))
                return "too big";
            return null;
        }

        // Where a package file goes, relative to the mods folder (workshop.cpp targetOf).
        public static string Target(WorkshopItem it, string path)
        {
            string p = path.Replace('/', '\\');
            return it.Type == "theme" ? @"Kerosene\workshop\themes\" + it.Id + "\\" + p : p;
        }

        // Kerosene's version after the change, and whether this item suits it (workshop.cpp compatible).
        public static string Incompatible(WorkshopItem it, string kerosene)
        {
            if (!Release.Valid(kerosene) || Release.Compare(kerosene, Oldest) < 0)
                return "The Workshop needs Kerosene " + Oldest + " or newer.";
            if (!String.IsNullOrEmpty(it.MinKerosene) && Compare(it.MinKerosene, kerosene) > 0)
                return "Needs Kerosene " + it.MinKerosene + " or newer.";
            foreach (var n in Requirements(it).Where(n => Files.CI.Equals(n.Id, "kerosene") && !n.Optional))
                if (!Meets(n, kerosene))
                    return "Needs " + n.Line + ".";
            if (it.IsAddon && it.Api > Api)
                return "Needs a newer Kerosene (addon API 1." + it.Api + ").";
            return null;
        }

        // ---- the catalog --------------------------------------------------------------------------------------------
        static Dictionary<string, object> Obj(object o)
        {
            return o as Dictionary<string, object> ?? new Dictionary<string, object>();
        }
        static string Str(Dictionary<string, object> d, string k, string fallback = "")
        {
            object v;
            return d.TryGetValue(k, out v) && v is string ? (string)v : fallback;
        }
        static double Num(Dictionary<string, object> d, string k)
        {
            object v;
            if (!d.TryGetValue(k, out v) || v == null || v is string || v is bool)
                return 0;
            try
            {
                return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return 0;
            }
        }
        static IEnumerable<object> List(Dictionary<string, object> d, string k)
        {
            object v;
            return d.TryGetValue(k, out v) && v is object[] ? (object[])v : new object[0];
        }
        static string Cut(string s, int n)
        {
            return s.Length <= n ? s : s.Substring(0, n);
        }

        static bool Signed(byte[] index, byte[] signature)
        {
            var sig = Ed25519.Hex(Files.Utf8.GetString(signature ?? new byte[0]));
            return sig != null && sig.Length == 64 && Keys.Any(k => Ed25519.Verify(sig, index, k));
        }

        public static Catalog Parse(byte[] index, byte[] signature)
        {
            Files.Require(Signed(index, signature),
                          "The Workshop's list isn't signed by kerosene.gg, so the app won't use it.");
            Dictionary<string, object> root;
            try
            {
                root = Obj(new JavaScriptSerializer { MaxJsonLength = IndexMax }.DeserializeObject(
                    Files.Utf8.GetString(index).TrimStart('\uFEFF')));
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("The Workshop's list can't be read.");
            }
            Files.Require(Num(root, "kerosene_workshop") == 1, "That isn't a Kerosene Workshop list.");
            var c = new Catalog { Sequence = (long)Math.Max(0, Num(root, "sequence")), Index = index, Signature = signature };
            var ids = new HashSet<string>();
            foreach (var o in List(root, "items"))
            {
                var j = Obj(o);
                var it = new WorkshopItem {
                    Id = Str(j, "id"), Type = Str(j, "type"), Name = Cut(Str(j, "name"), 48), Author = Cut(Str(j, "author"), 48),
                    Summary = Cut(Str(j, "summary"), 200), Description = Cut(Str(j, "description"), 1500),
                    Version = Str(j, "version"), MinKerosene = Str(j, "min_kerosene"), Changelog = Cut(Str(j, "changelog"), 1000),
                    Thumb = Str(j, "thumb"), Page = Str(j, "page"), Updated = Str(j, "updated"), AddonId = Cut(Str(j, "addon_id"), 64),
                    Api = (int)Num(j, "api"), Featured = j.ContainsKey("featured") && j["featured"] is bool && (bool)j["featured"],
                    Reviewed = j.ContainsKey("reviewed") && j["reviewed"] is bool && (bool)j["reviewed"],
                    Downloads = (long)Math.Max(0, Num(j, "downloads")) };
                foreach (var t in List(j, "targets").OfType<string>())
                    if (t == "larp" || t == "victory-darner")
                        it.Targets.Add(t);
                foreach (var t in List(j, "tags").OfType<string>().Where(t => t.Length > 0).Take(8))
                    it.Tags.Add(Cut(t, 24));
                foreach (var r in List(j, "requires").OfType<string>().Where(r => r.Length > 0).Take(32))
                    it.Requires.Add(Cut(r, 127));
                foreach (var fo in List(j, "files"))
                {
                    var f = Obj(fo);
                    var file = new WorkshopFile { Path = Str(f, "path"), Sha = Str(f, "sha256"), Size = (long)Num(f, "size") };
                    it.Size += Math.Max(0, file.Size);
                    it.Files.Add(file);
                }
                // The page is only ever opened in the browser, and only on kerosene.gg.
                if (!Regex.IsMatch(it.Page ?? "", @"^https://kerosene\.gg/[A-Za-z0-9/._-]*$"))
                    it.Page = "";
                if (Problem(it) != null || !ids.Add(it.Id))
                    continue;
                c.Items.Add(it);
            }
            foreach (var o in List(root, "revoked"))
            {
                var j = Obj(o);
                var r = new Revoked { Id = Str(j, "id"), Version = Str(j, "version", "*"), Reason = Cut(Str(j, "reason"), 200) };
                if (ValidId(r.Id))
                    c.Revoked.Add(r);
            }
            return c;
        }

        // The newest list from kerosene.gg. One older than any already seen (by the installer, or by a selected copy of
        // Kerosene) is refused, so an old list can't be replayed to hide a revocation.
        public static Catalog Load(string setupHome, IEnumerable<Target> copies)
        {
            byte[] index = Get("index.json", IndexMax, "catalog"), sig = Get("index.json.sig", 1024, "catalog");
            // A list replaced between the two downloads doesn't match its signature. Both are fetched once more, then it's refused.
            if (!Signed(index, sig))
            {
                index = Get("index.json", IndexMax, "catalog");
                sig = Get("index.json.sig", 1024, "catalog");
            }
            var c = Parse(index, sig);
            long seen = 0;
            string mark = Path.Combine(setupHome, "workshop-sequence.txt"), digest = Files.Hash(index);
            var saved = Files.Text(mark).Trim().Split(' ');
            Int64.TryParse(saved[0], out seen);
            Files.Require(c.Sequence != seen || saved.Length < 2 || saved[1] == digest,
                          "kerosene.gg sent a different Workshop list under a number already seen, so the app won't use it.");
            foreach (var t in copies)
            {
                long s = Sequence(t);
                seen = Math.Max(seen, s);
                string cached = Files.Under(t.Mods, @"Kerosene\workshop\cache\index.json");
                Files.Require(s != c.Sequence || !File.Exists(cached) || Files.Digest(cached) == digest,
                              "kerosene.gg sent a different Workshop list under a number " + t.Name + " has already seen.");
            }
            Files.Require(c.Sequence >= seen,
                          "kerosene.gg sent an older Workshop list than one already seen, so the app won't use it. Try again later.");
            if (c.Sequence > seen || saved.Length < 2)
            {
                try
                {
                    Directory.CreateDirectory(setupHome);
                    File.WriteAllText(mark, c.Sequence + " " + digest);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
            return c;
        }

        // The newest list a copy of Kerosene has seen (settings.ini, as the game keeps it).
        public static long Sequence(Target t)
        {
            var m = Regex.Match(t.Text(t.Settings), @"(?im)^\s*workshop_sequence\s*=\s*(\d+)");
            long s;
            return m.Success && Int64.TryParse(m.Groups[1].Value, out s) ? s : 0;
        }

        // At review, against a list fetched again: each pick must still be listed, unchanged and not revoked.
        public static void Recheck(WorkshopChanges ws, Catalog fresh)
        {
            foreach (var it in ws.Install)
            {
                var now = fresh.Find(it.Id);
                Files.Require(now != null && now.Version == it.Version && now.Type == it.Type &&
                                  now.Files.Count == it.Files.Count &&
                                  now.Files.All(f => it.Files.Any(o => o.Path == f.Path && o.Sha == f.Sha && o.Size == f.Size)),
                              it.Name + " changed on the Workshop since you picked it. Pick it again.");
                var r = fresh.RevokedFor(it.Id, it.Version);
                Files.Require(r == null, it.Name + " was taken off the Workshop: " + (r == null ? "" : r.Reason));
            }
            ws.Catalog = fresh;
        }

        public static byte[] Thumb(string sha)
        {
            Files.Require(ValidSha(sha), "No picture.");
            lock (gate)
                if (files.ContainsKey("thumb:" + sha))
                    return files["thumb:" + sha];
            var b = Get("thumbs/" + sha + ".png", ThumbMax, "picture");
            Files.Require(Files.Hash(b) == sha, "A Workshop picture didn't match its hash.");
            lock (gate) files["thumb:" + sha] = b;
            return b;
        }

        // Every file of an item, checked against the signed list's hash and size. Nothing is written here.
        public static Dictionary<string, byte[]> Download(WorkshopItem it, Action<string> status)
        {
            var data = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var f in it.Files)
            {
                byte[] b;
                lock (gate) files.TryGetValue(f.Sha, out b);
                if (b == null)
                {
                    if (status != null)
                        status(it.Name + ": " + f.Path);
                    b = Get("files/" + f.Sha, (int)Math.Min(AddonMax, Math.Max(0, f.Size)), "download");
                    Files.Require(b.Length == f.Size && Files.Hash(b) == f.Sha,
                                  it.Name + ": " + f.Path + " isn't the file the Workshop lists. Nothing was installed.");
                    lock (gate) files[f.Sha] = b;
                }
                data[f.Path] = b;
            }
            return data;
        }

        // ---- installed.json -------------------------------------------------------------------------------------------
        public static string InstalledPath(Target t)
        {
            return Files.Under(t.Mods, @"Kerosene\workshop\installed.json");
        }

        public static Dictionary<string, object> Installed(Target t)
        {
            string text = t.Text(InstalledPath(t));
            if (text.Trim().Length == 0)
                return new Dictionary<string, object>();
            try
            {
                return Obj(new JavaScriptSerializer { MaxJsonLength = 4 << 20 }.DeserializeObject(text));
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("The Workshop's list of installs in " + t.Name +
                                               " can't be read. Open the Workshop in the menu once to repair it.");
            }
        }

        public static Dictionary<string, WorkshopRecord> Records(Dictionary<string, object> root)
        {
            var list = new Dictionary<string, WorkshopRecord>();
            foreach (var kv in Obj(root.ContainsKey("items") ? root["items"] : null))
            {
                var o = Obj(kv.Value);
                var r = new WorkshopRecord { Id = kv.Key, Type = Str(o, "type"), Version = Str(o, "version"),
                                             Name = Str(o, "name", kv.Key),
                                             AutoUpdate = !o.ContainsKey("auto_update") || !(o["auto_update"] is bool) ||
                                                          (bool)o["auto_update"] };
                bool ok = ValidId(r.Id) && (r.Type == "theme" || r.Type == "addon");
                foreach (var fo in List(o, "files"))
                {
                    var f = Obj(fo);
                    var file = new WorkshopFile { Path = Str(f, "path"), Sha = Str(f, "sha256"), Size = (long)Num(f, "size") };
                    if (file.Path.Length == 0 || file.Path.Contains("..") || file.Path.Contains(":") ||
                        file.Path.StartsWith("\\") || file.Path.StartsWith("/"))
                        ok = false;
                    r.Files.Add(file);
                }
                if (ok)
                    list[r.Id] = r;
            }
            return list;
        }

        public static Dictionary<string, WorkshopRecord> Records(Target t)
        {
            try
            {
                return Records(Installed(t));
            }
            catch (InvalidDataException)
            {
                return new Dictionary<string, WorkshopRecord>();
            }
        }

        // What a settings file is: kept when the player changed it (workshop.cpp configFile).
        public static bool Config(string path)
        {
            string e = Ext(path.Replace('\\', '/'));
            return e == ".ini" || e == ".json" || e == ".cfg" || e == ".toml" || e == ".txt" || e == ".xml";
        }

        public static string Today()
        {
            return DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        // The addon ids an item needs (its requirement lines without "?" or "!"), Kerosene itself left out.
        public static IEnumerable<string> Needs(WorkshopItem it)
        {
            foreach (var raw in it.Requires)
            {
                string l = raw.Trim();
                if (l.StartsWith("?") || l.StartsWith("!"))
                    continue;
                var m = Regex.Match(l, @"^\s*([A-Za-z0-9._-]+)");
                if (m.Success && !Files.CI.Equals(m.Groups[1].Value, "kerosene"))
                    yield return m.Groups[1].Value;
            }
        }
    }
}
