using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // The app's own updates, from its releases on GitHub. The window looks for one quietly when it opens and says when
    // there is one; nothing is downloaded until the player asks for it.
    //
    // A new version is checked against both the release's checksum list and GitHub's digest, and against this one's signature when it has one, then takes this file's place.
    // Windows lets a running program be renamed but not overwritten, so the old one steps aside as "<name>.old" until the
    // new one has said that it runs. If it doesn't, the old one goes back.
    sealed class SelfUpdate
    {
        public const string Project = "https://github.com/ACDevkit/Kerosene-Installer";
        const string Api = "https://api.github.com/repos/ACDevkit/Kerosene-Installer/releases/latest";
        const string Argument = "--updated", Signal = @"Local\KeroseneInstaller-Updated-";
        internal static TimeSpan StartWait = TimeSpan.FromSeconds(45);  // a virus scanner reads the whole file first

        public readonly string Version;
        readonly Release.Meta meta;

        SelfUpdate(Release.Meta found)
        {
            meta = found;
            Version = found.tag_name.Substring(1);
        }

        public static SelfUpdate Latest()
        {
            var found = new JavaScriptSerializer().Deserialize<Release.Meta>(
                Files.Utf8.GetString(Release.Fetch(Api, 1024 * 1024)));
            Files.Require(found != null && found.assets != null &&
                              Regex.IsMatch(found.tag_name ?? "", @"^v\d{1,5}\.\d{1,5}\.\d{1,5}$"),
                          "Unknown app release format.");
            return new SelfUpdate(found);
        }

        // The latest release when it's newer than this one, or null.
        public static SelfUpdate Newer()
        {
            var latest = Latest();
            return Release.Compare(latest.Version, App.SetupVersion) > 0 ? latest : null;
        }

        // heard: bytes so far and in all. It stops the download by throwing.
        public byte[] Download(Action<long, long> heard = null)
        {
            string url = Project + "/releases/download/v" + Version + "/";
            var asset = meta.assets.SingleOrDefault(a => a.name == Desktop.FileName);
            var line = Regex.Match(
                Files.Utf8.GetString(Release.Fetch(url + "Kerosene-Installer-" + Version + "-SHA256SUMS.txt", 32768)),
                @"(?im)^([0-9a-f]{64})[ \t]+\*?" + Regex.Escape(Desktop.FileName) + @"\r?$");
            Files.Require(asset != null && line.Success && Files.CI.Equals("sha256:" + line.Groups[1].Value, asset.digest),
                          "The new version's published checksums disagree or are unavailable.");
            byte[] bytes;
            Release.Heard = heard;
            try
            {
                bytes = Release.Fetch(url + Desktop.FileName, 128 * 1024 * 1024);
            }
            finally
            {
                Release.Heard = null;
            }
            Files.Require(Files.CI.Equals(Files.Hash(bytes), line.Groups[1].Value),
                          "The download doesn't match its checksum.");
            return bytes;
        }

        // Whether a file is a Kerosene Installer, and which version.
        static string VersionOf(string file)
        {
            var info = FileVersionInfo.GetVersionInfo(file);
            return info.ProductName == App.AppName ? info.ProductVersion : null;
        }

        // Puts the new version in this one's place and starts it. Returns once it runs; it opens its window when this one
        // has closed. Anything else throws, with the old version back where it was.
        public void Apply(string exe, byte[] bytes)
        {
            string fresh = exe + ".new", old = exe + ".old";
            try
            {
                File.Delete(fresh);
                File.WriteAllBytes(fresh, bytes);
                Files.Require(Files.Digest(fresh) == Files.Hash(bytes), "The new version couldn't be written.");
                Files.Require(VersionOf(fresh) == Version, "The download isn't " + App.AppName + " " + Version + ".");
                Files.Require(SamePublisher(Signature.Publisher(exe), Signature.Publisher(fresh)),
                              "The new version isn't signed by this one's publisher.");
                Files.Require(!File.Exists(old) || VersionOf(old) != null, "Move this file away first:\n" + old);
                File.Delete(old);
                Batch.Patiently(() => File.Move(exe, old));
                try
                {
                    Batch.Patiently(() => File.Move(fresh, exe));
                    Start(exe);
                }
                catch (Exception)
                {
                    Batch.Patiently(() => File.Delete(exe), true);
                    Batch.Patiently(() => File.Move(old, exe));
                    throw;
                }
            }
            finally
            {
                try
                {
                    File.Delete(fresh);
                }
                catch (Exception)
                {
                }
            }
        }

        // A signed installer only takes an update with the same publisher's signature. An unsigned one, such as a build of
        // your own, has nothing to hold the update to beyond its checksums.
        internal static bool SamePublisher(string mine, string theirs)
        {
            return mine == null || mine == theirs;
        }

        static void Start(string exe)
        {
            string id = Guid.NewGuid().ToString("N");
            using (var running = new EventWaitHandle(false, EventResetMode.ManualReset, Signal + id))
                using (var p = Process.Start(new ProcessStartInfo(exe, Argument + " " + id) {
                           UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) }))
                {
                    var limit = Stopwatch.StartNew();
                    while (!running.WaitOne(100))
                    {
                        if (!p.HasExited && limit.Elapsed < StartWait)
                            continue;
                        // It may have answered between the two checks.
                        if (running.WaitOne(0))
                            return;
                        Stop(p);
                        throw new IOException("The new version didn't start.");
                    }
                }
        }

        // Ends a program that may be ending by itself.
        internal static void Stop(Process p)
        {
            try
            {
                p.Kill();
            }
            catch (InvalidOperationException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
            p.WaitForExit(10000);
        }

        // The new version's side: whether it was started by an update, and if so, tell the old one that it runs.
        public static bool Arrived(string[] args)
        {
            Guid id;
            if (args.Length != 2 || args[0] != Argument || !Guid.TryParseExact(args[1], "N", out id))
                return false;
            EventWaitHandle waiting;
            if (EventWaitHandle.TryOpenExisting(Signal + id.ToString("N"), out waiting))
                using (waiting) waiting.Set();
            return true;
        }

        // The version an update replaced. It can be deleted once it has closed, which takes a moment.
        public static void CleanUp(string exe)
        {
            string old = exe + ".old";
            for (int attempt = 0; attempt < 20 && File.Exists(old); attempt++)
                try
                {
                    if (VersionOf(old) == null)
                        return;
                    File.Delete(old);
                }
                catch (Exception)
                {
                    Thread.Sleep(500);
                }
        }
    }
}
