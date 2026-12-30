using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace KeroseneSetup
{
    // Looks through every folder of this PC for programs with certain names, because players keep emulators anywhere and
    // call their folders anything. It only lists folders: no file is opened, and nothing leaves this PC.
    static class Seek
    {
        // Folders that never hold an emulator somebody plays, or hold so much that the search would take minutes.
        static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Windows", "Windows.old", "$Recycle.Bin", "$WinREAgent", "System Volume Information", "Recovery", "WindowsApps", "Packages", "INetCache",
            "Temp", "node_modules", "site-packages", "__pycache__", ".git", ".cargo", ".rustup", ".nuget", "deps", "incremental", ".fingerprint"
        };

        // From the top of each root down, so what isn't buried is found first. found is called from several threads.
        public static void For(IEnumerable<string> roots, Func<string, bool> wanted, Action<string> found, CancellationToken stop, int deepest = 9)
        {
            var todo = new BlockingCollection<KeyValuePair<string, int>>(new ConcurrentQueue<KeyValuePair<string, int>>());
            int left = 1;
            Action<string, int> add = (folder, deep) =>
            {
                Interlocked.Increment(ref left);
                todo.Add(new KeyValuePair<string, int>(folder, deep));
            };
            Action done = () =>
            {
                if (Interlocked.Decrement(ref left) == 0)
                    todo.CompleteAdding();
            };
            foreach (string root in roots.Select(r => r.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase))
                add(root, 0);
            done();
            // Few and unhurried: the player may be doing something else, or have a hard disk.
            var threads = Enumerable.Range(0, Math.Max(2, Math.Min(4, Environment.ProcessorCount / 2))).Select(n =>
            {
                var t = new Thread(() =>
                {
                    foreach (var next in todo.GetConsumingEnumerable())
                    {
                        if (!stop.IsCancellationRequested)
                            List(next.Key, folder =>
                            {
                                if (next.Value < deepest && !Skip.Contains(folder))
                                    add(next.Key + "\\" + folder, next.Value + 1);
                            }, file =>
                            {
                                if (wanted(file))
                                    found(next.Key + "\\" + file);
                            });
                        done();
                    }
                }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Seek" };
                t.Start();
                return t;
            }).ToList();
            threads.ForEach(t => t.Join());
        }

        // Windows' own listing, several entries at a time. .NET's opens an exception for every folder that can't be read.
        static void List(string at, Action<string> folder, Action<string> file)
        {
            Entry e;
            IntPtr h = FindFirstFileEx((at.Length > 240 ? @"\\?\" : "") + at + @"\*", 1, out e, 0, IntPtr.Zero, 2);
            if (h == new IntPtr(-1))
                return;
            try
            {
                do
                {
                    // A link leads somewhere that is searched anyway, or in a circle. OneDrive's folders are marked like
                    // one, but without this bit.
                    bool link = (e.Attributes & 0x400) != 0 && (e.Tag & 0x20000000) != 0;
                    if ((e.Attributes & 0x10) == 0)
                        file(e.Name);
                    else if (!link && e.Name != "." && e.Name != "..")
                        folder(e.Name);
                }
                while (FindNextFile(h, out e));
            }
            finally
            {
                FindClose(h);
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        struct Entry
        {
            public uint Attributes;
            public long Created, Used, Written;
            public uint High, Low, Tag, Unused;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string Short;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindFirstFileExW")]
        static extern IntPtr FindFirstFileEx(string path, int level, out Entry first, int what, IntPtr filter, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindNextFileW")]
        static extern bool FindNextFile(IntPtr search, out Entry next);
        [DllImport("kernel32.dll")]
        static extern bool FindClose(IntPtr search);
    }
}
