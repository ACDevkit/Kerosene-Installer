using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// A 1.5.0 copy refuses an update that calls itself anything else.
[assembly:AssemblyTitle(KeroseneSetup.App.AppName)]
[assembly:AssemblyProduct(KeroseneSetup.App.AppName)]
[assembly:AssemblyCompany("ACDevkit and contributors")]
[assembly:AssemblyVersion(KeroseneSetup.App.SetupVersion + ".0")]
[assembly:AssemblyFileVersion(KeroseneSetup.App.SetupVersion + ".0")]
[assembly:AssemblyInformationalVersion(KeroseneSetup.App.SetupVersion)]

namespace KeroseneSetup
{
    // One window whose page (ui\) is drawn by WebView2, in one EXE. See docs\DEVELOPING.md.
    static class App
    {
        // The app's version, and the only place it's written: the file's details, the page and the release use it. Release.ps1
        // and the signing side read it from this file.
        public const string SetupVersion = "2.0.2";
        internal const string AppName = "Kerosene Installer", AppAbout = "Install and update Kerosene, add mods and play";

        // Since Windows started this program, for the page and for measuring.
        internal static double Uptime()
        {
            return (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        }

        [STAThread]
        static void Main(string[] args)
        {
            // First, before WebView2 is looked for: without it the update from 1.5.0 has worked too, and must not be undone.
            bool first, updated = SelfUpdate.Arrived(args), remove = args.Length == 1 && args[0] == "--uninstall";  // from Installed apps
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;  // GitHub needs it
            Desktop.Identify();
            using (var mutex = new Mutex(false, @"Local\KeroseneSetup-Desktop"))
            {
                try
                {
                    first = mutex.WaitOne(updated ? 30000 : 0);
                }
                catch (AbandonedMutexException)
                {
                    first = true;
                }
                while (!first)
                {
                    if (!remove && Front() || MessageBox.Show("Another Kerosene Installer is open. Close it, then choose OK to " + (remove ? "uninstall it." : "open this one."),
                                                              App.AppName, MessageBoxButtons.OKCancel) != DialogResult.OK)
                        return;
                    try
                    {
                        first = mutex.WaitOne(5000);  // it may still be closing
                    }
                    catch (AbandonedMutexException)
                    {
                        first = true;
                    }
                }
                if (remove)
                {
                    Uninstall();
                    return;
                }
                AppDomain.CurrentDomain.AssemblyResolve += Carried.Resolve;
                Desktop.Settling = true;
                Task.Run(() => Settle());
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                SetupLog.Start(Path.Combine(new Discovery(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)).Home, "Logs"));
                try
                {
                    Open();
                }
                finally
                {
                    SetupLog.Write("setup.closed");
                    SetupLog.Start(null);
                }
            }
        }

        // Tidies up after an update, and brings the copy in the Start menu up to date with a newer release.
        static void Settle()
        {
            try
            {
                var app = new Desktop();
                SelfUpdate.CleanUp(app.Source);
                if (app.Refresh())
                    SetupLog.Write("app.update version=" + App.SetupVersion);
            }
            catch (Exception e)
            {
                SetupLog.Failure("app", e);
            }
            finally
            {
                Desktop.Settling = false;
            }
        }

        // Opening the app again brings up the window that's already there. An older version's has to be closed first, or
        // the player would open the new one and get the old one.
        static bool Front()
        {
            try
            {
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcesses())
                    using (p)
                    {
                        if (p.Id == me || !p.ProcessName.StartsWith("Kerosene-", StringComparison.OrdinalIgnoreCase) || p.MainWindowHandle == IntPtr.Zero)
                            continue;
                        var file = FileVersionInfo.GetVersionInfo(p.MainModule.FileName);
                        if (file.ProductName != App.AppName || new Version(file.FileMajorPart, file.FileMinorPart, file.FileBuildPart) < new Version(App.SetupVersion))
                            continue;
                        if (IsIconic(p.MainWindowHandle))
                            ShowWindow(p.MainWindowHandle, 9);
                        return SetForegroundWindow(p.MainWindowHandle);
                    }
            }
            catch (Exception)
            {
            }
            return false;
        }

        static void Uninstall()
        {
            if (MessageBox.Show("Uninstall Kerosene Installer from this PC?\n\nKerosene stays in your emulators, and so do your backups. To take " +
                                    "Kerosene out of an emulator, open the app and do that first.",
                                App.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            try
            {
                using (new Desktop().Remove())
                {
                }
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, App.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Carried.Forget();
            try
            {
                File.Delete(Desktop.Answer(new Discovery(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)).Home));
            }
            catch (Exception)
            {
            }
        }

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr window);

        // Apart from Main, so WebView2's types are only looked for once Carried.Resolve can hand them out.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Open()
        {
            Application.Run(new Frame());
        }
    }

    // WebView2's two files, carried in this EXE as webview2.zip.
    static class Carried
    {
        const string Core = "Microsoft.Web.WebView2.Core", Loader = "WebView2Loader.dll";
        static Assembly core;

        internal static readonly string Home =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Kerosene\Installer");

        static byte[] Read(string name)
        {
            using (var zip = new ZipArchive(new MemoryStream(Release.Resource("webview2.zip"))))
            using (var from = zip.GetEntry(name).Open())
            using (var to = new MemoryStream())
            {
                from.CopyTo(to);
                return to.ToArray();
            }
        }

        // The .NET half never touches the disk.
        internal static Assembly Resolve(object sender, ResolveEventArgs e)
        {
            if (new AssemblyName(e.Name).Name != Core)
                return null;
            return core ?? (core = Assembly.Load(Read(Core + ".dll")));
        }

        // WebView2's own files on this PC: its cache, and the choices made in Settings. Backups are kept elsewhere.
        internal static void Forget()
        {
            try
            {
                Files.NoLinks(Home);
                if (Directory.Exists(Home))
                    Directory.Delete(Home, true);
            }
            catch (Exception)
            {
                // Still in use, or not ours to delete. It's only a cache.
            }
        }

        // Windows only loads the native half from a file. It's written once, and checked before every use.
        internal static string LoaderFolder()
        {
            var bytes = Read(Loader);
            string hash = Files.Hash(bytes), folder = Path.Combine(Home, "loader-" + hash.Substring(0, 12)),
                   file = Path.Combine(folder, Loader);
            if (!File.Exists(file) || !Files.CI.Equals(Files.Digest(file), hash))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(file, bytes);
            }
            return folder;
        }
    }

    sealed class Frame : Form
    {
        internal const string Origin = "https://app.kerosene.invalid";  // never looked up: every request is answered here
        const int Edge = 4;  // the strip above the page that resizes the window
        static readonly Color Base = Color.FromArgb(13, 9, 24);

        // The only files the page can ask for: address, resource, type.
        static readonly Dictionary<string, string[]> Served = new Dictionary<string, string[]> {
            { "/", new[] { "ui-index.html", "text/html; charset=utf-8" } },
            { "/app.css", new[] { "ui-app.css", "text/css; charset=utf-8" } },
            { "/core.js", new[] { "ui-core.js", "text/javascript; charset=utf-8" } },
            { "/flame.js", new[] { "ui-flame.js", "text/javascript; charset=utf-8" } },
            { "/pages.js", new[] { "ui-pages.js", "text/javascript; charset=utf-8" } },
            { "/app.js", new[] { "ui-app.js", "text/javascript; charset=utf-8" } },
            { "/logo.png", new[] { "logo.png", "image/png" } },
            { "/kofi.png", new[] { "kofi.png", "image/png" } },
            { "/display-800.woff2", new[] { "ui-display-800.woff2", "font/woff2" } },
            { "/sans-400.woff2", new[] { "ui-sans-400.woff2", "font/woff2" } },
            { "/sans-600.woff2", new[] { "ui-sans-600.woff2", "font/woff2" } },
            { "/sans-wide-700.woff2", new[] { "ui-sans-wide-700.woff2", "font/woff2" } },
            { "/mono-400.woff2", new[] { "ui-mono-400.woff2", "font/woff2" } },
        };

        CoreWebView2Environment environment;
        CoreWebView2Controller controller;
        double painted;
        int crashes;
        bool settling, loaded;
        bool plain;  // with Windows' own title bar, when there's no page to draw one

        internal Frame()
        {
            Text = App.AppName;
            using (var s = new MemoryStream(Release.Resource("icon.png")))
            using (var picture = new Bitmap(s)) Icon = Icon.FromHandle(picture.GetHicon());
            BackColor = Base;
            ForeColor = Color.FromArgb(243, 239, 248);
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            var area = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(Scaled(1120), area.Width), h = Math.Min(Scaled(720), area.Height);
            Bounds = new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
            MinimumSize = new Size(Math.Min(Scaled(720), area.Width), Math.Min(Scaled(520), area.Height));
            bridge.Progress = Progress;
            bridge.Playing = game => BeginInvoke(new Action(() => Tell(new { game })));
            bridge.Fetched = fetched => BeginInvoke(new Action(() => Tell(new { fetched })));
            bridge.Found = found => BeginInvoke(new Action(() => Tell(new { found })));
            Shown += async (s, e) => await Open();
        }

        // Form.DeviceDpi always says 96 here: it needs a config file beside the EXE.
        uint Dpi
        {
            get { return IsHandleCreated ? GetDpiForWindow(Handle) : GetDpiForSystem(); }
        }

        int Scaled(int n)
        {
            return n * (int)Dpi / 96;
        }

        // ---- The page -----------------------------------------------------------------------------------------------
        async Task Open()
        {
            Controls.Clear();
            Exception why = null;
            try
            {
                await Browser();
            }
            catch (Exception e)
            {
                why = e;
            }
            if (why != null && !IsDisposed)
                Without(why);
        }

        async Task Browser()
        {
            if (!loaded)
                CoreWebView2Environment.SetLoaderDllFolderPath(Carried.LoaderFolder());  // only allowed once
            loaded = true;
            CoreWebView2Environment.GetAvailableBrowserVersionString();  // throws when WebView2 is missing
            environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Carried.Home, "WebView2"));
            controller = await environment.CreateCoreWebView2ControllerAsync(Handle);
            Bar(false);
            controller.DefaultBackgroundColor = Base;
            Fit();
            var web = controller.CoreWebView2;
            var s = web.Settings;
            s.AreDevToolsEnabled = s.AreDefaultContextMenusEnabled = s.AreDefaultScriptDialogsEnabled = s.AreHostObjectsAllowed =
                s.AreBrowserAcceleratorKeysEnabled = s.IsStatusBarEnabled = s.IsGeneralAutofillEnabled =
                    s.IsPasswordAutosaveEnabled = s.IsSwipeNavigationEnabled = s.IsBuiltInErrorPageEnabled = false;
            s.IsNonClientRegionSupportEnabled = true;  // the page's title bar drags the window
            web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            web.WebResourceRequested += Serve;
            web.NavigationStarting += (o, e) =>
            {
                e.Cancel = e.Uri != Origin + "/";
                if (!e.Cancel)
                    bridge.LeaveReview();  // also when the page starts again after a crash
            };
            web.FrameNavigationStarting += (o, e) => e.Cancel = true;
            web.NewWindowRequested += (o, e) => e.Handled = true;
            web.DownloadStarting += (o, e) => e.Cancel = true;
            web.PermissionRequested += (o, e) => e.State = CoreWebView2PermissionState.Deny;
            web.WebMessageReceived += Asked;
            web.ProcessFailed += (o, e) =>
            {
                bool page = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited;
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited || page && ++crashes > 2)
                    BeginInvoke(new Action(() => Without(new IOException("WebView2 stopped."))));
                else if (page)
                    web.Reload();
            };
            web.Navigate(Origin + "/");
        }

        // From inside the EXE. The only other thing is a Workshop picture, which the engine fetches and checks itself.
        async void Serve(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            string path = e.Request.Uri.StartsWith(Origin + "/", StringComparison.Ordinal) && e.Request.Method == "GET"
                              ? e.Request.Uri.Substring(Origin.Length) : "";
            string[] file;
            if (Served.TryGetValue(path, out file))
                e.Response = Reply(Release.Resource(file[0]), file[1]);
            else if (path.StartsWith("/thumb/", StringComparison.Ordinal))
                using (e.GetDeferral())
                {
                    byte[] picture = null;
                    try
                    {
                        picture = await Task.Run(() => Workshop.Thumb(path.Substring(7)));
                    }
                    catch (Exception)
                    {
                    }
                    e.Response = Reply(picture, "image/png");
                }
            else
                e.Response = Reply(null, null);
        }

        CoreWebView2WebResourceResponse Reply(byte[] bytes, string type)
        {
            return bytes == null
                       ? environment.CreateWebResourceResponse(null, 403, "Forbidden", "")
                       : environment.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK",
                             "Content-Type: " + type + "\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; " +
                                 "script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self'; font-src 'self'; base-uri 'none'; form-action 'none'");
        }

        // {"id": 3, "ask": "scan"} from the page. Bridge has the fixed list of what can be asked. Anything else is ignored.
        async void Asked(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != Origin + "/")
                return;
            Dictionary<string, object> m;
            try
            {
                string text = e.TryGetWebMessageAsString();
                m = text.Length > 65536 ? null : new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
            }
            catch (ArgumentException)
            {
                return;
            }
            object id, ask;
            if (m == null || !m.TryGetValue("id", out id) || !(id is int) || !m.TryGetValue("ask", out ask) || !(ask is string))
                return;
            switch ((string)ask)
            {
            case "painted":
                if (painted == 0)
                {
                    painted = App.Uptime();
                    controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
                }
                return;
            case "minimise":
                WindowState = FormWindowState.Minimized;
                return;
            case "maximise":
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                return;
            case "close":
                BeginInvoke(new Action(Close));
                return;
            }
            // A dropped file's path is known to WebView2, and never to the page.
            var brought = (string)ask == "own" ? e.AdditionalObjects.OfType<CoreWebView2File>().Select(f => f.Path).ToList() : null;
            object data = null;
            string failed = null, webview = environment.BrowserVersionString;  // WebView2 only answers on this thread
            try
            {
                if ((string)ask == "addfolder")
                {
                    string folder = Picker.Folder(Handle, "Choose the folder you start the game from", "Choose folder");
                    data = folder == null ? null : await Task.Run(() => bridge.Add(folder));
                }
                else if ((string)ask == "program")
                {
                    string program = Program();
                    data = program == null ? null : await Task.Run(() => bridge.Choose(m, program));
                }
                else if ((string)ask == "gamefolder")
                {
                    string folder = Picker.Folder(Handle, "Choose the folder your game is in", "Choose folder");
                    data = folder == null ? null : await Task.Run(() => bridge.ChooseGame(m, folder));
                }
                else if ((string)ask == "own" || (string)ask == "ownfiles" || (string)ask == "ownfolder")
                {
                    var paths = brought ?? ((string)ask == "ownfiles" ? OwnFiles() : new[] { Picker.Folder(Handle, "Choose the folder of an addon, a theme or a game mod", "Choose folder") }.Where(p => p != null).ToList());
                    data = paths.Count == 0 ? null : await Task.Run(() => bridge.Bring(m, paths));
                }
                else if ((string)ask == "copylog")
                {
                    var log = await Task.Run(() => bridge.Answer("log", m, webview)) as string;
                    if (!String.IsNullOrEmpty(log))
                        Clipboard.SetDataObject(log, true, 5, 100);  // another program can hold it for a moment
                }
                else
                    data = await Task.Run(() => bridge.Answer((string)ask, m, webview));
            }
            catch (Exception x)
            {
                failed = x.Message;
            }
            Tell(new { id, data, failed });
            if ((string)ask == "appupdate" && failed == null && new { done = true }.Equals(data))
                leaving = true;  // the new version runs, and waits for this window to close
            if (leaving && !bridge.Busy)
                Close();
        }
        readonly Bridge bridge = new Bridge();

        string Program()
        {
            using (var d = new OpenFileDialog { Title = "Choose the program you start it with", Filter = "Programs and start files|*.exe;*.cmd;*.bat", CheckFileExists = true, RestoreDirectory = true })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        List<string> OwnFiles()
        {
            using (var d = new OpenFileDialog { Title = "Choose addons, themes or a game mod", Filter = "Addons, themes and game mods|*.zip;*.asi;*.ini", Multiselect = true, CheckFileExists = true, RestoreDirectory = true })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileNames.ToList() : new List<string>();
        }

        void Tell(object what)
        {
            if (!IsDisposed && controller != null)
                controller.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer { MaxJsonLength = 16 << 20 }.Serialize(what));
        }

        // Comes from the thread that writes the files, and never makes it wait. At most 30 a second, and always the last
        // and every step without a number.
        readonly Stopwatch since = Stopwatch.StartNew();
        void Progress(int percent, string file)
        {
            if (percent < 100 && percent != Bridge.Uncounted && since.ElapsedMilliseconds < 33)
                return;
            since.Restart();
            BeginInvoke(new Action(() => Tell(new { progress = new object[] { percent, file } })));
        }

        // Files are never left half written. The page asks whether to stop. Without a page, or when Windows shuts down,
        // everything goes back first and then the window closes.
        bool leaving;
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!bridge.Busy)
            {
                bridge.LeaveReview();
                return;
            }
            e.Cancel = true;
            if (controller != null && e.CloseReason == CloseReason.UserClosing && !bridge.Renewing)
            {
                Tell(new { closing = true });
                return;
            }
            leaving = true;
            bridge.Stop();
        }

        // ---- Without WebView2 ---------------------------------------------------------------------------------------
        // Windows' own controls, since there's no page to draw on.
        void Without(Exception why)
        {
            if (controller != null)
            {
                controller.Close();
                controller = null;
            }
            Controls.Clear();
            Bar(true);
            bool missing = why is WebView2RuntimeNotFoundException;
            var all = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                                            AutoScroll = true, Padding = new Padding(Scaled(56), Scaled(64), Scaled(56), Scaled(40)) };
            Action<string, int, FontStyle, Color, int> say = (text, size, style, color, gap) => all.Controls.Add(new Label {
                Text = text, AutoSize = true, MaximumSize = new Size(Scaled(560), 0), ForeColor = color, UseMnemonic = false,
                Font = new Font("Segoe UI", Scaled(size), style, GraphicsUnit.Pixel),
                Margin = new Padding(0, 0, 0, Scaled(gap)) });
            var muted = Color.FromArgb(173, 164, 190);
            say(missing ? "One Windows part is missing" : "The window couldn't open", 30, FontStyle.Bold, ForeColor, 14);
            say(missing ? "Kerosene Installer draws its window with Microsoft Edge WebView2, and this PC doesn't have it. It's free, from " +
                              "Microsoft, and about 2 MB to download. Install it, then press Try again."
                        : why.Message, 16, FontStyle.Regular, muted, 10);
            say("Kerosene in your emulators keeps working either way.", 16, FontStyle.Regular, muted, 26);
            var row = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty, WrapContents = true };
            if (missing)
                row.Controls.Add(Press("Get WebView2 from Microsoft", true, () => Process.Start(new ProcessStartInfo(
                    "https://go.microsoft.com/fwlink/p/?LinkId=2124703") { UseShellExecute = true })));
            row.Controls.Add(Press("Try again", !missing, async () => await Open()));
            row.Controls.Add(Press("Close", false, Close));
            all.Controls.Add(row);
            Controls.Add(all);
            row.Controls[0].Select();
        }

        Button Press(string text, bool main, Action action)
        {
            var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, MinimumSize = new Size(0, Scaled(44)),
                                 Padding = new Padding(Scaled(14), 0, Scaled(14), 0), Margin = new Padding(0, 0, Scaled(10), Scaled(10)),
                                 Font = new Font("Segoe UI", Scaled(15), FontStyle.Bold, GraphicsUnit.Pixel),
                                 BackColor = main ? Color.FromArgb(255, 31, 90) : Color.FromArgb(42, 32, 64),
                                 ForeColor = main ? Color.FromArgb(22, 15, 32) : ForeColor };
            b.FlatAppearance.BorderSize = Scaled(2);
            b.FlatAppearance.BorderColor = b.BackColor;
            b.GotFocus += (s, e) => b.FlatAppearance.BorderColor = Color.White;
            b.LostFocus += (s, e) => b.FlatAppearance.BorderColor = b.BackColor;
            b.Click += (s, e) => action();
            return b;
        }

        void Bar(bool windows)
        {
            if (plain == windows)
                return;
            plain = windows;
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37);  // only has Windows work out the frame again
        }

        // ---- The frame ----------------------------------------------------------------------------------------------
        void Fit()
        {
            if (controller == null)
                return;
            // A minimised window draws nothing at all, also when it starts that way.
            bool seen = WindowState != FormWindowState.Minimized;
            if (controller.IsVisible != seen)
                controller.IsVisible = seen;
            if (!seen)
                return;
            int top = WindowState == FormWindowState.Maximized ? 0 : Scaled(Edge);
            controller.Bounds = new Rectangle(0, top, ClientSize.Width, Math.Max(0, ClientSize.Height - top));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Fit();
        }

        // The page knows where the window is, so the fire leans when it's dragged.
        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (controller != null)
                controller.NotifyParentWindowPositionChanged();
        }

        // Windows has the right size already when a window is restored. Windows Forms then adds a title bar that isn't there.
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            if (plain || !settling)
                base.SetBoundsCore(x, y, width, height, specified);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (controller != null)
                controller.Close();
            base.OnFormClosed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1, round = 2, border = 0x0040202A;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
            DwmSetWindowAttribute(Handle, 34, ref border, 4);
        }

        protected override void WndProc(ref Message m)
        {
            const int CalcSize = 0x83, HitTest = 0x84, Moved = 0x3, DpiChanged = 0x2E0;
            if (!plain && m.Msg == CalcSize && m.WParam != IntPtr.Zero)
            {
                // Windows' own borders and snapping stay. Only its title bar goes.
                int top = Marshal.ReadInt32(m.LParam, 4);
                base.WndProc(ref m);
                if (IsZoomed(Handle))
                    top += GetSystemMetricsForDpi(33, Dpi) + GetSystemMetricsForDpi(92, Dpi);
                Marshal.WriteInt32(m.LParam, 4, top);
                return;
            }
            bool before = settling;  // messages arrive inside one another
            settling |= m.Msg == 0x47;  // WM_WINDOWPOSCHANGED
            base.WndProc(ref m);
            settling = before;
            if (!plain && m.Msg == HitTest && (int)m.Result == 1 && WindowState == FormWindowState.Normal &&
                PointToClient(new Point((short)(long)m.LParam, (short)((long)m.LParam >> 16))).Y < Scaled(Edge))
                m.Result = (IntPtr)12;
            else if (m.Msg == Moved && controller != null)
                controller.NotifyParentWindowPositionChanged();
            else if (m.Msg == DpiChanged)
            {
                var r = (Rect)Marshal.PtrToStructure(m.LParam, typeof(Rect));
                Bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        static extern uint GetDpiForSystem();
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")]
        static extern int GetSystemMetricsForDpi(int index, uint dpi);
    }
}
