using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;

namespace KeroseneSetup
{
    static class Files
    {
        internal static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static void Require(bool valid, string message)
        {
            if (!valid)
                throw new InvalidDataException(message);
        }

        public static string Full(string path)
        {
            Require(!String.IsNullOrWhiteSpace(path) && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") &&
                        !path.Substring(2).Contains(":"),
                    "Choose an absolute, local Windows folder.");
            var full = Path.GetFullPath(path);
            Require(new DriveInfo(full.Substring(0, 3)).DriveType != DriveType.Network,
                    "Choose a local folder, not a network drive.");
            return full.Length > 3 ? full.TrimEnd('\\') : full;
        }

        public static void NoLinks(string path)
        {
            for (string p = Full(path); p != null; p = Path.GetDirectoryName(p))
            {
                try
                {
                    Require((File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0,
                            "The app won't follow a link or junction. Choose its actual folder.\n" + p);
                }
                catch (FileNotFoundException)
                {
                }
                catch (DirectoryNotFoundException)
                {
                }
            }
        }

        public static string Under(string root, string relative)
        {
            root = Full(root);
            Require(!Path.IsPathRooted(relative) && !relative.Contains(":") &&
                        !relative.Split('\\', '/').Any(
                            s => s.Length == 0 || s.Trim() != s || s.EndsWith(".") ||
                                 s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                                 Regex.IsMatch(s, @"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",
                                               RegexOptions.IgnoreCase)),
                    "Invalid relative file name: " + relative);
            string dest = Full(Path.Combine(root, relative));
            Require(dest.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase), "Invalid destination.");
            return dest;
        }

        public static byte[] Read(Stream input, int limit, Action<long, long> heard = null, long all = 0)
        {
            using (var buf = new MemoryStream())
            {
                byte[] part = new byte[65536];
                int n;
                while ((n = input.Read(part, 0, part.Length)) != 0)
                {
                    Require(buf.Length + n <= limit, "File exceeds the size limit.");
                    buf.Write(part, 0, n);
                    if (heard != null)
                        heard(buf.Length, all);
                }
                return buf.ToArray();
            }
        }

        public static byte[] Read(string path, int limit)
        {
            NoLinks(path);
            using (var stream = File.OpenRead(path)) return Read(stream, limit);
        }

        public static string Hash(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes))
                .Replace("-", "")
                .ToLowerInvariant();
        }

        public static string Digest(string path)
        {
            if (!File.Exists(path))
                return null;
            NoLinks(path);
            using (SHA256 sha = SHA256.Create()) using (var file = File.OpenRead(path)) return BitConverter
                .ToString(sha.ComputeHash(file))
                .Replace("-", "")
                .ToLowerInvariant();
        }

        public static string Text(string path)
        {
            return File.Exists(path) ? Utf8.GetString(Read(path, 2097152)).TrimStart('\uFEFF') : "";
        }

        // Input is never executed or loaded as a library.
        public static bool HasText(string path, string marker)
        {
            NoLinks(path);
            using (var stream = File.OpenRead(path))
            {
                byte[] block = new byte[65536];
                string previous = "";
                int n;
                while ((n = stream.Read(block, 0, block.Length)) > 0)
                {
                    string current = previous + Encoding.ASCII.GetString(block, 0, n);
                    if (current.Contains(marker))
                        return true;
                    previous = current.Substring(Math.Max(0, current.Length - marker.Length));
                }
            }
            return false;
        }

        // Whether both of these are in it, in any case.
        public static bool HasBoth(string path, string one, string other)
        {
            NoLinks(path);
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] block = new byte[1 << 20];
                string previous = "";
                bool first = false, second = false;
                int n, keep = Math.Max(one.Length, other.Length);
                while ((n = stream.Read(block, 0, block.Length)) > 0)
                {
                    string current = previous + Encoding.ASCII.GetString(block, 0, n);
                    first = first || current.IndexOf(one, StringComparison.OrdinalIgnoreCase) >= 0;
                    second = second || current.IndexOf(other, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (first && second)
                        return true;
                    previous = current.Substring(Math.Max(0, current.Length - keep));
                }
            }
            return false;
        }
    }

    sealed class Change
    {
        public string Path, Before, After, Backup;
        public byte[] Bytes;
    }

    // Plan all destinations, including metadata, before committing any of them.
    sealed class Batch
    {
        readonly HashSet<string> paths = new HashSet<string>(Files.CI);
        readonly Dictionary<string, string> unchanged = new Dictionary<string, string>(Files.CI);
        readonly string home;
        public readonly List<Change> Changes = new List<Change>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> Stuck = new List<string>();  // what a roll back couldn't put back
        public readonly string Backup;
        public Batch(string setupHome)
        {
            home = setupHome;
            Backup = Files.Under(home, "Backups\\" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" +
                                           Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        public bool Has(string path)
        {
            return paths.Contains(Files.Full(path));
        }

        string Reserve(string path)
        {
            path = Files.Full(path);
            Files.NoLinks(path);
            Files.Require(paths.Add(path), "Two files target the same location:\n" + path);
            Files.Require(!Directory.Exists(path), "A directory is in the way:\n" + path);
            return path;
        }

        // A file the review's decisions depend on, though the installer leaves it alone: if it changes, or appears, before the
        // changes are written, nothing is written. (From Setup 0.1.5.)
        public void ExpectUnchanged(string path)
        {
            path = Reserve(path);
            unchanged.Add(path, Files.Digest(path));
        }

        public void Put(string path, byte[] bytes)
        {
            path = Reserve(path);
            string before = Files.Digest(path);
            string after = bytes == null ? null : Files.Hash(bytes);
            if (before == after)
            {
                unchanged.Add(path, before);
                return;
            }
            if (before != null)
            {
                Files.Require((File.GetAttributes(path) & FileAttributes.ReadOnly) == 0,
                              "This file is read-only. Right-click it, choose Properties and untick Read-only, then try again:\n" + path);
                long length = 0;
                Patiently(() =>
                {
                    using (var f = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                        length = f.Length;
                });
                Files.Require(length <= 128 * 1024 * 1024, "Please back up this large file manually:\n" + path);
            }
            Changes.Add(new Change { Path = path, Before = before, After = after, Bytes = bytes });
        }

        // Antivirus and indexers open new files for a moment to scan them. A sharing or lock violation from one of them
        // is retried for up to about four seconds; any other error, or one that lasts, goes on to roll back.
        // A program that has only just closed is denied for a moment, not in use: closing says to wait for that too.
        internal static void Patiently(Action io, bool closing = false)
        {
            for (int attempt = 0;; attempt++)
            {
                try
                {
                    io();
                    return;
                }
                catch (IOException e)
                {
                    int code = e.HResult & 0xFFFF;
                    if (attempt >= 15 || (code != 32 && code != 33))
                        throw;
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt >= 15 || !closing)
                        throw;
                }
                Thread.Sleep(40 + attempt * 30);
            }
        }

        internal static void Replace(string path, byte[] bytes, string expected)
        {
            Files.NoLinks(path);
            Files.Require(Files.Digest(path) == expected, "The file changed. Review again:\n" + path);
            if (bytes == null)
            {
                Patiently(() => File.Delete(path));
                return;
            }
            string dir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir, ".ks-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    f.Write(bytes, 0, bytes.Length);
                    f.Flush(true);
                }
                Files.NoLinks(path);
                Files.Require(Files.Digest(path) == expected, "File changed while installing:\n" + path);
                if (expected == null)
                    Patiently(() => File.Move(temp, path));
                else
                    Patiently(() => File.Replace(temp, path, null));
            }
            finally
            {
                if (File.Exists(temp))
                    Patiently(() => File.Delete(temp));
            }
        }

        public void Commit(Action<int, string> status, CancellationToken cancel)
        {
            var applied = new Stack<Change>();
            foreach (var pair in unchanged)
            {
                cancel.ThrowIfCancellationRequested();
                Files.NoLinks(pair.Key);
                Files.Require(!Directory.Exists(pair.Key) && Files.Digest(pair.Key) == pair.Value,
                              "File changed since review. Review again:\n" + pair.Key);
            }
            if (Changes.Count == 0)
            {
                status(100, "All selected files already match.");
                return;
            }
            Files.NoLinks(Backup);
            Files.Require(!Directory.Exists(Backup), "Backup already exists. Please retry.");
            Directory.CreateDirectory(Backup);
            string index = Path.Combine(Backup, "files.txt");
            try
            {
                int i = 0;
                foreach (Change c in Changes)
                {
                    cancel.ThrowIfCancellationRequested();
                    Files.NoLinks(c.Path);
                    Files.Require(Files.Digest(c.Path) == c.Before, "Review again. File changed:\n" + c.Path);
                    if (c.Before != null)
                    {
                        c.Backup = Path.Combine(Backup, i.ToString("D5") + ".bak");
                        Patiently(() => File.Copy(c.Path, c.Backup, false));
                        Files.Require(Files.Digest(c.Backup) == c.Before, "Backup verification failed.");
                    }
                    File.AppendAllText(index,
                                       (c.Backup == null ? "new" : Path.GetFileName(c.Backup)) + " | " +
                                           (c.Before ?? "-") + " | " + (c.After ?? "-") + " | " + c.Path +
                                           Environment.NewLine,
                                       Files.Utf8);
                    status(25 * ++i / Changes.Count, "Checking files and saving backups");
                }
                foreach (Change c in Changes)
                {
                    cancel.ThrowIfCancellationRequested();
                    Replace(c.Path, c.Bytes, c.Before);
                    applied.Push(c);
                    Files.Require(Files.Digest(c.Path) == c.After, "Verification failed:\n" + c.Path);
                    status(25 + 75 * applied.Count / Changes.Count, "Verified " + Path.GetFileName(c.Path));
                }
                cancel.ThrowIfCancellationRequested();
            }
            catch (Exception problem)
            {
                SetupLog.Write("game.rollback count=" + applied.Count);
                var failed = new List<string>();
                foreach (var c in applied)
                {
                    try
                    {
                        var bytes = c.Backup == null ? null : Files.Read(c.Backup, 128 * 1024 * 1024);
                        Files.Require(bytes == null || Files.Hash(bytes) == c.Before, "Backup changed.");
                        Replace(c.Path, bytes, c.After);
                        Files.Require(Files.Digest(c.Path) == c.Before, "Restore verification failed.");
                    }
                    catch
                    {
                        failed.Add(c.Path);
                    }
                }
                Stuck.AddRange(failed);
                SetupLog.Write("game.rollback unresolved=" + failed.Count);
                throw new IOException(problem.Message +
                                          (failed.Count == 0
                                               ? "\nAll file changes were rolled back."
                                               : "\nManual recovery required:\n" + String.Join("\n", failed)) +
                                          "\nBackup index: " + index,
                                      problem);
            }
        }
    }
}
