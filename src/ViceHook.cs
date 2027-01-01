using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    enum HookState
    {
        Missing,
        Unknown, // a ViceHook.dll that doesn't say which version it is
        Older,
        Current,
        Newer
    }

    // ViceHook's own releases (0x000NULL/vicehook on GitHub), which Kerosene takes its ViceHook from. A release's ZIPs are
    // checked against both GitHub's digest and the .sha256 file published beside them, and nothing in them is run.
    sealed class HookRelease
    {
        const string Repo = "0x000NULL/vicehook", Product = "V\0i\0c\0e\0H\0o\0o\0k\0";
        static readonly Encoding Latin = Encoding.GetEncoding(28591);
        public readonly string Tag;
        readonly Release.Meta meta;
        byte[] dll, loader;

        HookRelease(Release.Meta found)
        {
            meta = found;
            Tag = found.tag_name.Substring(1);
        }

        public static HookRelease Latest()
        {
            var found = new JavaScriptSerializer().Deserialize<Release.Meta>(Files.Utf8.GetString(
                Release.Fetch("https://api.github.com/repos/" + Repo + "/releases/latest", 1024 * 1024)));
            Files.Require(found != null && found.assets != null &&
                              Regex.IsMatch(found.tag_name ?? "", @"^v\d{1,5}\.\d{1,5}\.\d{1,5}$"),
                          "Unknown ViceHook release format.");
            return new HookRelease(found);
        }

        public byte[] Dll
        {
            get {
                return dll ?? (dll = File("ViceHook-" + Tag + "-windows-x64.zip", "bin/ViceHook.dll"));
            }
        }

        public byte[] Loader
        {
            get {
                return loader ?? (loader = File("ViceHook-loader-" + Tag + "-x64.zip", "xinput1_4.dll"));
            }
        }

        byte[] File(string name, string path)
        {
            string url = "https://github.com/" + Repo + "/releases/download/v" + Tag + "/" + name;
            var asset = meta.assets.SingleOrDefault(a => a.name == name);
            var line = Regex.Match(Files.Utf8.GetString(Release.Fetch(url + ".sha256", 4096)),
                                   @"^([0-9a-fA-F]{64})[ \t]+\*?" + Regex.Escape(name) + @"\s*$");
            Files.Require(asset != null && line.Success && Files.CI.Equals("sha256:" + line.Groups[1].Value, asset.digest),
                          "ViceHook's published checksums disagree or are unavailable. Nothing was changed.");
            var bytes = Release.Fetch(url, 64 * 1024 * 1024);
            Files.Require(Files.CI.Equals(Files.Hash(bytes), line.Groups[1].Value),
                          "ViceHook's download doesn't match its checksum. Nothing was changed.");
            using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
            {
                var entry = zip.GetEntry(path);
                Files.Require(entry != null && entry.Length <= 32 * 1024 * 1024, "ViceHook's release has no " + path + ".");
                using (var s = entry.Open())
                {
                    var data = Files.Read(s, 32 * 1024 * 1024);
                    Files.Require(VersionOf(data) == Tag, "This file isn't ViceHook " + Tag + ": " + path);
                    return data;
                }
            }
        }

        // The version in a ViceHook file's own version details. Null when it isn't ViceHook's, or doesn't say.
        public static string VersionOf(byte[] file)
        {
            string text = Latin.GetString(file);
            // Windows marks the numbers with this signature and the format's version, 1.0.
            int at = text.IndexOf("\u00BD\u0004\u00EF\u00FE\0\0\u0001\0", StringComparison.Ordinal);
            if (at < 0 || at + 16 > file.Length || text.IndexOf(Product, StringComparison.Ordinal) < 0)
                return null;
            return BitConverter.ToUInt16(file, at + 10) + "." + BitConverter.ToUInt16(file, at + 8) + "." +
                   BitConverter.ToUInt16(file, at + 14);
        }

        public static string VersionOf(string path)
        {
            return System.IO.File.Exists(path) ? VersionOf(Files.Read(path, 64 * 1024 * 1024)) : null;
        }

        // Whether one ViceHook file is newer than another. An unknown version is never newer.
        public static bool Newer(string a, string b)
        {
            return a != null && b != null && new Version(a) > new Version(b);
        }

        // Whether this one doesn't work on that emulator yet, and the next one will.
        public bool TooOld(Target t)
        {
            return Newer(t.NeedsHook, Tag);
        }

        public HookState Check(Target t)
        {
            if (!System.IO.File.Exists(t.Hook))
                return HookState.Missing;
            string here = VersionOf(t.Hook);
            return here == null       ? HookState.Unknown
                   : Newer(here, Tag) ? HookState.Newer
                   : Newer(Tag, here) || OldLoader(t) ? HookState.Older
                                                      : HookState.Current;
        }

        // Only ViceHook's own loader is ever updated. Another program's xinput1_4.dll isn't touched.
        public bool OldLoader(Target t)
        {
            return t.Loader != null && Newer(Tag, VersionOf(t.Loader));
        }
    }
}
