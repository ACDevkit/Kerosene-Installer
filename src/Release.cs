using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.IO.Compression;

namespace KeroseneSetup
{
    sealed class Release
    {
        // The first release that knows Nerr 7, DarlingLucia and Tequila, and the keys of VIctory - Bogdy.
        public const string NewLaunchers = "0.15.0-alpha";
        // And the first that knows Coroq, Suspect, Leila, clancy-larp, Mandy, vcrr, Kestrel Next and ReVIve.
        public const string MoreLaunchers = "0.15.5-alpha";
        // And the first for EngineHook and CNF 2.0. The ViceHook in an older one closes the game at the start on EngineHook, and
        // doesn't find it on CNF 2.0. NewestHook is the first ViceHook that knows both.
        public const string NewestLaunchers = "0.15.7-alpha";
        public const string NewestHook = "0.40.1";
        // The release that's built in, for installing offline. Build.ps1 reads it and both hashes below from here, and
        // tools\bundle_kerosene.ps1 changes them.
        public const string Bundled = "0.15.7-alpha";
        public const string Project = "https://github.com/ACDevkit/Kerosene/releases";
        public readonly string Tag;
        // What's new in it, from its own notes.
        public readonly News News;
        readonly Dictionary<string, string> hashes = new Dictionary<string, string>();
        readonly Dictionary<string, Package> cache = new Dictionary<string, Package>();

        public static bool Valid(string v)
        {
            return v != null &&
                   Regex.IsMatch(v, @"^\d{1,5}\.\d{1,5}\.\d{1,5}(?:-[a-zA-Z]+(?:[.-]?\d{1,5})?)?$");
        }

        public static int Compare(string a, string b)
        {
            Files.Require(Valid(a) && Valid(b), "Cannot compare unknown versions.");
            var x = a.Split('-');
            var y = b.Split('-');
            int cmp = new Version(x[0]).CompareTo(new Version(y[0]));
            if (cmp != 0)
                return cmp;
            if (x.Length != y.Length)
                return y.Length.CompareTo(x.Length);
            if (x.Length == 1)
                return 0;
            var l = Regex.Match(a, @"-([a-zA-Z]+)[.-]?(\d*)$");
            var r = Regex.Match(b, @"-([a-zA-Z]+)[.-]?(\d*)$");
            cmp = String.Compare(l.Groups[1].Value, r.Groups[1].Value, StringComparison.OrdinalIgnoreCase);
            return cmp == 0
                       ? Int32.Parse("0" + l.Groups[2].Value).CompareTo(Int32.Parse("0" + r.Groups[2].Value))
                       : cmp;
        }

        public Release() : this((News)null) {}

        // The one that's built in. Its notes may have been changed on GitHub since.
        Release(News news)
        {
            Tag = Bundled;
            News = news ?? News.BuiltIn();
            hashes.Add("larp", "06f321651fe081ff83741c4c107b2fac58199aac8d78eb38fd21d919c7a18ac0");
            hashes.Add("victory-darner", "389dd6e71fc951017cd82751ac45d31229922551d826234233ca9af19f42f177");
        }

        public static byte[] Resource(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                Files.Require(s != null, "Missing app resource: " + name);
                return Files.Read(s, 64 * 1024 * 1024);
            }
        }

        // How releases are fetched: GitHub over HTTPS only. Tests serve their own.
        internal static Func<string, int, byte[]> Fetch = (address, max) => Get(address, max);

        // Bytes so far and in all, for whoever downloads on this thread. It stops the download by throwing.
        [ThreadStatic]
        internal static Action<long, long> Heard;

        // Public release metadata and Workshop files only. No token, folder names or machine identifiers.
        internal static byte[] Get(string address, int max, string purpose = "release")
        {
            var uri = new Uri(address);
            for (int i = 0; i < 4; i++)
            {
                Files.Require(uri.Scheme == "https" && uri.IsDefaultPort &&
                                  new[] { "github.com", "api.github.com",
                                          "release-assets.githubusercontent.com",
                                          "objects.githubusercontent.com", "kerosene.gg" }
                                      .Contains(uri.Host),
                              "Unexpected download host.");
                var req = (HttpWebRequest)WebRequest.Create(uri);
                req.AllowAutoRedirect = false;
                req.UserAgent = "Kerosene-Installer/" + App.SetupVersion + " (" + purpose + ")";
                req.Timeout = 22000;
                req.ReadWriteTimeout = 22000;
                using (var response = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                    {
                        uri = new Uri(uri, response.Headers["Location"]);
                        continue;
                    }
                    Files.Require(response.StatusCode == HttpStatusCode.OK && response.ContentLength <= max,
                                  "Release download unavailable or too large.");
                    using (var s = response.GetResponseStream()) return Files.Read(s, max, Heard, response.ContentLength);
                }
            }
            throw new IOException("Unexpected redirect chain.");
        }

        public sealed class Meta
        {
            public string tag_name { get; set; }
            public string body { get; set; }
            public string published_at { get; set; }
            public Asset[] assets { get; set; }
        }
        public sealed class Asset
        {
            public string name { get; set; }
            public string digest { get; set; }
            public long size { get; set; }
        }
        string Url(string name)
        {
            return Project + "/download/v" + Tag + "/Kerosene-" + Tag + "-" + name;
        }

        public static Release Latest()
        {
            var meta = new JavaScriptSerializer().Deserialize<Meta>(Files.Utf8.GetString(
                Fetch("https://api.github.com/repos/ACDevkit/Kerosene/releases/latest", 1024 * 1024)));
            Files.Require(meta != null && meta.tag_name != null && meta.tag_name.StartsWith("v") &&
                              Valid(meta.tag_name.Substring(1)),
                          "Unknown Kerosene release format.");
            if (meta.tag_name == "v" + Bundled && !String.IsNullOrEmpty(meta.body))
                return new Release(News.Read(Bundled, meta.published_at, meta.body));
            if (Compare(meta.tag_name.Substring(1), Bundled) <= 0)
                return new Release();
            return new Release(meta);
        }

        internal Release(Meta meta)
        {
            Tag = meta.tag_name.Substring(1);
            News = News.Read(Tag, meta.published_at, meta.body);
            var manifest = Files.Utf8.GetString(Fetch(Url("SHA256SUMS.txt"), 32768));
            foreach (string family in new[] { "larp", "victory-darner" })
            {
                var name = "Kerosene-" + Tag + "-" + family + ".zip";
                var line =
                    Regex.Match(manifest, @"(?im)^([0-9a-f]{64})[ \t]+\*?" + Regex.Escape(name) + @"\r?$");
                var asset = meta.assets.SingleOrDefault(a => a.name == name);
                Files.Require(line.Success && asset != null &&
                                  Files.CI.Equals("sha256:" + line.Groups[1].Value, asset.digest),
                              "The published package checksums disagree or are unavailable.");
                hashes.Add(family, line.Groups[1].Value);
            }
        }

        public Package Payload(string family)
        {
            if (!cache.ContainsKey(family))
            {
                var bytes =
                    Tag == Bundled ? Resource(family + ".zip") : Fetch(Url(family + ".zip"), 64 * 1024 * 1024);
                Files.Require(Files.CI.Equals(Files.Hash(bytes), hashes[family]),
                              "Release checksum mismatch. Nothing was installed.");
                cache.Add(family, new Package(bytes, family == "larp"));
            }
            return cache[family];
        }
    }

    sealed class Package
    {
        public readonly Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>(Files.CI);
        public byte[] Loader, Sdl;

        // The files a release may put in a mods folder, by their path there.
        public static bool Known(string path)
        {
            path = path.Replace('\\', '/');
            return !path.Contains("..") &&
                   (path == "Kerosene.asi" || path == "ViceHook.dll" ||
                    Regex.IsMatch(
                        path,
                        @"^Kerosene/(?:[\w.-]+\.(?:png|txt)|(?:locales|themes|pricedown|xmas)/[\w ./()-]+\.(?:png|txt|ini|json)|update\.(bat|sh)|updater/install\.(bat|sh))$"));
        }

        public Package(byte[] bytes, bool larp)
        {
            using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
            {
                int left = 128 * 1024 * 1024;
                Files.Require(zip.Entries.Count <= 2048, "Too many release files.");
                foreach (var e in zip.Entries)
                {
                    if (String.IsNullOrEmpty(e.Name))
                        continue;
                    string path = e.FullName;
                    if (path != "bin/xinput1_4.dll" && path != "sdl3/SDL3.dll" && !path.StartsWith("mods/"))
                        continue;
                    Files.Require(e.Length <= left, "Release payload is too large.");
                    byte[] data;
                    using (var s = e.Open()) data = Files.Read(s, left);
                    left -= data.Length;
                    if (path == "bin/xinput1_4.dll")
                    {
                        Loader = data;
                        continue;
                    }
                    if (path == "sdl3/SDL3.dll")
                    {
                        Sdl = data;
                        continue;
                    }
                    path = path.Substring(5);
                    Files.Require(
                        !path.Contains("\\") && Known(path),
                        "Unexpected release file. Use the latest official version of this app.\n" + path);
                    Data.Add(path.Replace('/', '\\'), data);
                }
            }
            Files.Require(Data.ContainsKey("Kerosene.asi") && Data.ContainsKey("ViceHook.dll") &&
                              Data.ContainsKey(@"Kerosene\banner.png") && (!larp || Loader != null),
                          "Release files are missing.");
        }
    }
}
