using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    static class Starter
    {
        // Starts it. The process given back is only worth waiting for when a start file does all the work.
        public static Process Start(Run run, StringBuilder says)
        {
            Files.Require(File.Exists(run.File), "This was moved or removed:\n" + run.File + "\n\nSearch for emulators again.");
            var how = new ProcessStartInfo(run.File, run.Args) { WorkingDirectory = run.Folder, UseShellExecute = !run.Script && !run.Asks };
            if (run.Script)
                foreach (var pair in run.Env)
                    how.EnvironmentVariables[pair.Key] = pair.Value;
            if (run.Asks)
            {
                // A window for its questions. Windows runs a .cmd from here only through its own program.
                if (Regex.IsMatch(run.File, @"\.(cmd|bat)$", RegexOptions.IgnoreCase))
                {
                    how.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                    how.Arguments = "/D /S /C \"call \".\\" + Path.GetFileName(run.File) + "\" " + run.Args + "\"";
                }
                foreach (var pair in run.Env)
                    how.EnvironmentVariables[pair.Key] = pair.Value;
            }
            if (!run.Script)
            {
                var opened = Process.Start(how);
                if (run.Asks)
                    return opened;
                if (opened != null)
                    opened.Dispose();
                return null;
            }
            how.CreateNoWindow = how.RedirectStandardInput = how.RedirectStandardOutput = how.RedirectStandardError = true;
            var p = new Process { StartInfo = how };
            p.OutputDataReceived += (s, e) => {};
            p.ErrorDataReceived += (s, e) =>
            {
                if (e.Data != null)
                    lock (says)
                        if (says.Length < 4000)
                            says.Append(e.Data).Append('\n');
            };
            p.Start();
            p.StandardInput.Close();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return p;
        }

        // PowerShell's own report is long. Only what the start file itself says. It breaks long lines, also right after "At".
        public static string Why(string says)
        {
            string text = Regex.Split(says, @"\r?\n(?:At|In)\s+[A-Za-z]:\\|\r?\n\s*\+ ")[0];
            text = Regex.Replace(text, @"\s*\r?\n\s*", " ").Trim();
            return text.Length > 400 ? text.Substring(0, 400) + "…" : text;
        }
    }

    // EngineHook's launcher and its game are one program. Only "enginehook.exe play" is the game.
    static class Commands
    {
        public static bool Both(string program)
        {
            return Files.CI.Equals(Path.GetFileName(program), "enginehook.exe");
        }

        public static bool IsGame(string program, int id)
        {
            return !Both(program) || Plays(Line(id));
        }

        internal static bool Plays(string line)
        {
            return Regex.IsMatch(line ?? "", @"enginehook(\.exe)?""?\s+play(\s|$)", RegexOptions.IgnoreCase);
        }

        // What a program was started with. Null when Windows doesn't say: the files the game holds tell then.
        static string Line(int id)
        {
            IntPtr p = OpenProcess(0x1000, false, id), at = IntPtr.Zero;
            if (p == IntPtr.Zero)
                return null;
            try
            {
                int size = 1 << 16, got;
                at = Marshal.AllocHGlobal(size);
                if (NtQueryInformationProcess(p, 60, at, size, out got) != 0)
                    return null;
                int length = Marshal.ReadInt16(at) & 0xFFFF;
                IntPtr text = Marshal.ReadIntPtr(at, IntPtr.Size);
                return length == 0 || text == IntPtr.Zero ? null : Marshal.PtrToStringUni(text, length / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(at);
                CloseHandle(p);
            }
        }

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr process, int what, IntPtr into, int size, out int got);
    }

    // One game, from the press of Play until its program is gone. It only ever watches: nothing here ends a program.
    sealed class Session
    {
        // Is a program with exactly one of these paths running? Its number, start and path, or null. One with a window first.
        internal static Func<ICollection<string>, Tuple<int, DateTime, string>> Find = programs =>
        {
            Tuple<int, DateTime, string> found = null;
            var names = new HashSet<string>(programs.Select(Path.GetFileNameWithoutExtension), Files.CI);
            foreach (var p in Process.GetProcesses())
                using (p)
                    try
                    {
                        string at = names.Contains(p.ProcessName) ? PathOf(p.Id) : null;
                        if (at != null && programs.Contains(at, Files.CI) && Commands.IsGame(at, p.Id) && (found == null || !Shows(found.Item1)))
                            found = Tuple.Create(p.Id, StartOf(p), at);
                    }
                    catch (InvalidOperationException)
                    {
                        // It ended just now.
                    }
            return found;
        };
        static DateTime StartOf(Process p)
        {
            try
            {
                return p.StartTime;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return DateTime.Now;  // it runs as administrator, which hides when it started
            }
        }
        // The game has a window. While it only prepares shaders it has none, or just a text window.
        internal static Func<int, bool> Shows = id =>
        {
            bool shows = false;
            EnumWindows((window, x) =>
            {
                int of;
                GetWindowThreadProcessId(window, out of);
                if (of != id || !IsWindowVisible(window) || GetWindow(window, 4) != IntPtr.Zero)
                    return true;
                var kind = new StringBuilder(64);
                GetClassName(window, kind, kind.Capacity);
                shows = kind.ToString() != "ConsoleWindowClass" && kind.ToString() != "PseudoConsoleWindow";
                return !shows;
            }, IntPtr.Zero);
            return shows;
        };
        internal static int Step = 500, Gap = 3000, Patience = 45000;  // milliseconds

        public readonly Build On;
        public string Stage = "starting", Text = "";
        readonly Playtime times;
        readonly Action<Session> report;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        string[] games;
        DateTime began;

        Session(Build on, Playtime played, Action<Session> tell)
        {
            On = on;
            games = on.Games().Distinct(Files.CI).ToArray();
            times = played;
            report = tell;
        }

        public bool Over
        {
            get { return Stage == "ended" || Stage == "failed"; }
        }

        // For the page, which knows a build by its key.
        public object State()
        {
            return new { uid = On.Key, stage = Stage, text = Text, seconds = Stage == "playing" || Stage == "ended" && began != default(DateTime) ? (int)(DateTime.Now - began).TotalSeconds : 0,
                         played = times.Of(On) };
        }

        public static Session Begin(Build on, bool seriesS, Playtime played, Action<Session> tell)
        {
            var s = new Session(on, played, tell);
            var says = new StringBuilder();
            Run run = s.games.Length > 0 && on.Tells && Find(s.games) != null ? null : on.Play(seriesS);
            Process helper = run == null ? null : Starter.Start(run, says);
            Task.Run(() => s.Watch(helper, says, run));
            return s;
        }

        // One that runs already, started from anywhere.
        public static Session Join(Build on, Playtime played, Action<Session> tell)
        {
            var s = new Session(on, played, tell);
            Task.Run(() => s.Watch(null, null, null));
            return s;
        }

        // Stops looking. The game isn't touched.
        public void Leave()
        {
            stop.Cancel();
        }

        void Now(string stage, string text = "")
        {
            if (Stage == stage && Text == text)
                return;
            Stage = stage;
            Text = text;
            SetupLog.Write("play." + stage);
            try
            {
                report(this);
            }
            catch (InvalidOperationException)
            {
                // The window closed just now.
            }
        }

        void Watch(Process helper, StringBuilder says, Run run)
        {
            var asked = Stopwatch.StartNew();
            var gone = new Stopwatch();
            long saved = 0;
            string launcher = helper == null && run != null ? run.File : null;
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    // The first start of a version can be what puts the game's program there.
                    if (Stage != "playing")
                        games = On.Games().Distinct(Files.CI).ToArray();
                    var game = Find(games);
                    if (game != null)
                    {
                        gone.Reset();
                        if (Stage != "playing" && Shows(game.Item1))
                        {
                            began = game.Item2;
                            times.Save(On, began, 0);
                            Now("playing");
                        }
                        else if (Stage != "playing")
                            Now("preparing");
                        else if ((long)(DateTime.Now - began).TotalMinutes > saved)
                            times.Save(On, began, (saved = (long)(DateTime.Now - began).TotalMinutes) * 60);
                    }
                    else
                    {
                        if (!gone.IsRunning)
                            gone.Restart();
                        // A moment of nothing can be the launcher going from preparing to playing.
                        bool quiet = gone.ElapsedMilliseconds >= Gap;
                        if (Stage == "playing" && quiet)
                        {
                            times.Save(On, began, (long)(DateTime.Now - began).TotalSeconds - gone.ElapsedMilliseconds / 1000);
                            Now("ended");
                            return;
                        }
                        if (helper != null && helper.HasExited && quiet)
                        {
                            helper.WaitForExit();  // until all it said is read
                            string why;
                            lock (says) why = Starter.Why(says.ToString());
                            Now("failed", why != "" ? why : On.Name + " closed before the game had a window." + (File.Exists(Path.Combine(On.Root, @"logs\play.log")) ? " Its log is logs\\play.log in its folder."
                                                                                       : run.Logs != null && Directory.Exists(run.Logs)            ? " Its log is the newest file in " + run.Logs + "."
                                                                                                                                                   : ""));
                            return;
                        }
                        if (Stage != "playing" && helper != null && run.Asks && !helper.HasExited && gone.ElapsedMilliseconds > Patience)
                            Now("waiting");
                        if (Stage != "playing" && helper == null)
                        {
                            bool open = launcher != null && Find(new[] { launcher }) != null;
                            if (!open && quiet && asked.ElapsedMilliseconds > Gap * 2)
                            {
                                Now("failed", Stage == "preparing" ? "It closed before the game had a window." : On.Name + "’s launcher closed without starting the game." + Last(run));
                                return;
                            }
                            if (open && gone.ElapsedMilliseconds > Patience)
                                Now("waiting");
                        }
                    }
                    stop.Token.WaitHandle.WaitOne(Step);
                }
                began = default(DateTime);
                Now("ended");
            }
            catch (Exception e)
            {
                SetupLog.Failure("play", e);
                Now("failed", e.Message);
            }
            finally
            {
                if (helper != null)
                    helper.Dispose();
            }
        }

        // What a launcher that shows nothing wrote down just now.
        static string Last(Run run)
        {
            try
            {
                if (run == null || run.Log == null || File.GetLastWriteTimeUtc(run.Log) < DateTime.UtcNow.AddMinutes(-2))
                    return "";
                string line = Files.Text(run.Log).Split('\n').Select(l => l.Trim()).LastOrDefault(l => l != "") ?? "";
                return line == "" ? "" : "\n\nIt says: " + (line.Length > 300 ? line.Substring(0, 300) + "…" : line);
            }
            catch (Exception)
            {
                return "";
            }
        }

        // Also says it for a program that runs as administrator.
        static string PathOf(int id)
        {
            IntPtr p = OpenProcess(0x1000, false, id);
            if (p == IntPtr.Zero)
                return null;
            try
            {
                int n = 1024;
                var path = new StringBuilder(n);
                return QueryFullProcessImageName(p, 0, path, ref n) ? path.ToString() : null;
            }
            finally
            {
                CloseHandle(p);
            }
        }

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        delegate bool Each(IntPtr window, IntPtr x);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(Each each, IntPtr x);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr window, int which);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    }

    // When each build was last played and for how long, in one small file on this PC. Never sent anywhere.
    sealed class Playtime
    {
        readonly string file;
        readonly Dictionary<string, object> all;

        public Playtime(string home)
        {
            file = Path.Combine(home, "played.json");
            try
            {
                all = new JavaScriptSerializer().DeserializeObject(Files.Text(file)) as Dictionary<string, object>;
            }
            catch (Exception)
            {
                // Not readable: start again.
            }
            all = all ?? new Dictionary<string, object>();
        }

        static long Number(Dictionary<string, object> d, string key)
        {
            object o;
            return d.TryGetValue(key, out o) && (o is int || o is long) ? Math.Max(0, Convert.ToInt64(o)) : 0;
        }

        // Earlier previews knew a build by its mods folder.
        Dictionary<string, object> Row(Build b)
        {
            object o;
            return all.TryGetValue(b.Key.ToUpperInvariant(), out o) || b.On != null && b.On.Exe != null && all.TryGetValue(b.On.Mods.ToUpperInvariant(), out o)
                       ? o as Dictionary<string, object> : null;
        }

        public object Of(Build b)
        {
            lock (all)
            {
                var r = Row(b);
                object when;
                return r == null || !r.TryGetValue("when", out when) || !(when is string) ? null
                           : (object)new { when, last = Number(r, "last"), total = Number(r, "total") };
            }
        }

        // The same session again, longer, replaces what was there of it.
        public void Save(Build b, DateTime began, long seconds)
        {
            lock (all)
            {
                string when = began.ToString("s");
                var r = Row(b) ?? new Dictionary<string, object>();
                object was;
                bool same = r.TryGetValue("when", out was) && when.Equals(was);
                long last = Math.Max(0, same ? Math.Max(seconds, Number(r, "last")) : seconds);
                all[b.Key.ToUpperInvariant()] = new Dictionary<string, object> {
                    { "when", when }, { "last", last }, { "total", Number(r, "total") - (same ? Number(r, "last") : 0) + last } };
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllText(file + ".new", new JavaScriptSerializer().Serialize(all), Files.Utf8);
                    if (File.Exists(file))
                        File.Replace(file + ".new", file, null);
                    else
                        File.Move(file + ".new", file);
                }
                catch (IOException)
                {
                    // Playtime isn't worth stopping for.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
