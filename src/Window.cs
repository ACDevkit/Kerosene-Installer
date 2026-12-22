using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;
using System.Windows.Shell;
using System.Windows.Automation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Net;

[assembly:AssemblyTitle("Kerosene Installer")]
[assembly:AssemblyDescription("Installs Kerosene, ViceHook, addons and themes for GTA VI offline story mode")]
[assembly:AssemblyProduct("Kerosene Installer")]
[assembly:AssemblyCompany("ACDevkit and contributors")]
[assembly:AssemblyCopyright("Kerosene © ACDevkit and contributors. Installer by mokkamokacaffe. MIT licence.")]
[assembly:AssemblyVersion(KeroseneSetup.Wizard.SetupVersion + ".0")]
[assembly:AssemblyFileVersion(KeroseneSetup.Wizard.SetupVersion + ".0")]
[assembly:AssemblyInformationalVersion(KeroseneSetup.Wizard.SetupVersion)]

namespace KeroseneSetup
{
    static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool first, remove = args.Length == 1 && args[0] == "--uninstall";  // from Installed apps
            bool updated = SelfUpdate.Arrived(args);
            Desktop.Identify();
            // Still the old name, so an older copy, called Kerosene Setup, and this one can't both run and change the
            // same folders at once.
            using (var mutex = new Mutex(false, @"Local\KeroseneSetup-Desktop"))
            {
                try
                {
                    // After an update, the version before is just closing.
                    first = mutex.WaitOne(updated ? 30000 : 0);
                }
                catch (AbandonedMutexException)
                {
                    first = true;
                }
                if (!first)
                {
                    if (remove)
                        MessageBox.Show("Close Kerosene Installer first, then uninstall it.", "Kerosene Installer");
                    else if (!Front())
                        MessageBox.Show("Kerosene Installer is already open.", "Kerosene Installer");
                    return;
                }
                if (remove)
                {
                    Uninstall();
                    return;
                }
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    var d = new Discovery(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                    SetupLog.Start(Path.Combine(d.Home, "Logs"));
                    new Application().Run(new Wizard(d) { updated = updated });
                }
                catch (Exception e)
                {
                    SetupLog.Failure("startup", e);
                    MessageBox.Show(e.Message, "Kerosene Installer", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    SetupLog.Write("setup.closed");
                    SetupLog.Start(null);
                }
            }
        }

        // Opening the app again brings up the window that's already there.
        static bool Front()
        {
            try
            {
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcesses())
                    using (p)
                    {
                        if (p.Id == me || !p.ProcessName.StartsWith("Kerosene-", StringComparison.OrdinalIgnoreCase) ||
                            p.MainWindowHandle == IntPtr.Zero)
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
            if (MessageBox.Show("Uninstall Kerosene Installer from this PC?\n\nKerosene stays in your emulators, and so do the " +
                                    "backups the installer made. To take Kerosene out of an emulator, open the installer and do " +
                                    "that first.",
                                "Kerosene Installer", MessageBoxButton.YesNo, MessageBoxImage.Question,
                                MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            try
            {
                using (new Desktop().Remove())
                {
                }
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Kerosene Installer", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr window);
    }

    sealed partial class Wizard : Window
    {
        public const double W = 970, H = 690;
        // The installer's version, and the only place it's written: the file's details, the preview and the release use it.
        public const string SetupVersion = "1.0.0";
        internal const string Discord = "https://discord.gg/sDN7XhsYy7", Fluxer = "https://fluxer.gg/FzUNNmdM";
        readonly StackPanel page = new StackPanel(), steps = new StackPanel(), buttons = Bar(), footLeft = Bar();
        readonly ScrollViewer scroll = new ScrollViewer();
        readonly Grid body = new Grid(), layer = new Grid();
        Grid rail;
        readonly StackPanel caption = Bar();
        Button helpButton, updateButton;
        SelfUpdate newer;        // a newer installer, once GitHub has said there is one
        internal bool updated;  // this is the first start after an update
        readonly TextBlock heading = new TextBlock(), lead = new TextBlock(), hint = new TextBlock();
        readonly LinearGradientBrush shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        internal string StepText = "";
        Button primary;
        Button goBack;
        Action dismiss;
        bool editing;
        bool working;
        FrameworkElement focusNext;  // what the next page focuses first, when not its first control
        // Busy with a scan, a check or an install. The wall rests while it is, and starts again when it's done.
        bool busy
        {
            get {
                return working;
            }
            set {
                working = value;
                if (updateButton != null)
                    updateButton.IsEnabled = !value && dismiss == null;
                UpdateMotion();
            }
        }
        bool closeWhenIdle;
        bool closeConfirmed;
        readonly bool testing;
        CancellationTokenSource cancellation;

        // ---- Text in the roles of DESIGN.md -----------------------------------------------------------------------
        static StackPanel Bar()
        {
            return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        }
        static TextBlock Body(string s, Brush color = null, double size = 14)
        {
            return new TextBlock { Text = s, FontFamily = K.Sans, FontSize = size, LineHeight = size + 6,
                                   Foreground = color ?? K.Text, TextWrapping = TextWrapping.Wrap };
        }
        static TextBlock Small(string s, Brush color = null)
        {
            return Body(s, color ?? K.Muted, 12.5);
        }
        static TextBlock Strong(string s, double size = 15, Brush color = null)
        {
            var t = Body(s, color, size);
            t.FontWeight = FontWeights.SemiBold;
            return t;
        }
        static TextBlock Mono(string s, Brush color = null)
        {
            return new TextBlock { Text = s, FontFamily = K.Mono, FontSize = 12, Foreground = color ?? K.Faint,
                                   TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = s,
                                   Margin = new Thickness(0, 3, 0, 0) };
        }
        static TextBlock Mark(string glyph, double size = 14, Brush color = null)
        {
            return new TextBlock { Text = glyph, FontFamily = K.Icons, FontSize = size, Foreground = color ?? K.Muted,
                                   VerticalAlignment = VerticalAlignment.Center };
        }
        static Border Keycap(string s)
        {
            return new Border { BorderBrush = K.Text, BorderThickness = new Thickness(1.5, 1.5, 1.5, 3),
                                CornerRadius = new CornerRadius(3), Padding = new Thickness(7, 1, 7, 1),
                                Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
                                Child = new TextBlock { Text = s, FontFamily = K.Mono, FontSize = 12.5,
                                                        Foreground = K.Text } };
        }
        static Grid Columns(params double[] widths)
        {
            var g = new Grid();
            foreach (var w in widths)
                g.ColumnDefinitions.Add(new ColumnDefinition {
                    Width = w < 0 ? GridLength.Auto : w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            return g;
        }
        static void Put(Grid g, UIElement e, int col = 0, int row = 0)
        {
            Grid.SetColumn(e, col);
            Grid.SetRow(e, row);
            g.Children.Add(e);
        }
        static void Row(Grid g, double size = 0)
        {
            g.RowDefinitions.Add(new RowDefinition {
                Height = size == 0 ? new GridLength(1, GridUnitType.Star) : size < 0 ? GridLength.Auto : new GridLength(size) });
        }
        static BitmapImage Picture(string name)
        {
            var bmp = new BitmapImage();
            using (var ms = new MemoryStream(Release.Resource(name)))
            {
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
            }
            bmp.Freeze();
            return bmp;
        }

        // ---- The window ---------------------------------------------------------------------------------------------
        public Wizard(Discovery d, bool test = false)
        {
            testing = test;
            discovery = d;
            K.Load();
            K.Apply(this);
            Title = "Kerosene Installer";
            Icon = Picture("icon.png");
            FontFamily = K.Sans;
            FontSize = 14;
            Foreground = K.Text;
            Background = K.Surface;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanMinimize;
            Width = Math.Min(W, SystemParameters.WorkArea.Width);
            Height = Math.Min(H, SystemParameters.WorkArea.Height);
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 40, ResizeBorderThickness = new Thickness(0),
                                                                  GlassFrameThickness = new Thickness(0, 0, 0, 1),
                                                                  CornerRadius = new CornerRadius(0),
                                                                  UseAeroCaptionButtons = false });
            SourceInitialized += (s, e) => Frame();

            var root = new Grid { Background = K.Surface };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(268) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rail = Rail();
            Put(root, rail);
            Put(root, Main(), 1);
            layer.Visibility = Visibility.Collapsed;
            layer.Background = K.Scrim;
            Grid.SetColumnSpan(layer, 2);
            root.Children.Add(layer);
            // The caption buttons stay above dialogs: the window can always be minimised or closed.
            Put(root, caption, 1);
            Content = root;

            Closing += (s, e) =>
            {
                if (busy)
                {
                    e.Cancel = true;
                    Stop();
                }
                else if (editing && !closeWhenIdle && !closeConfirmed && !testing)
                {
                    e.Cancel = true;
                    Dialog("Close the installer?", "Nothing has been installed. The choices you made here won't be kept.",
                           "Close installer", () =>
                           {
                               closeConfirmed = true;
                               Dispatcher.BeginInvoke(new Action(Close));
                           }, "Keep going");
                }
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    if (dismiss != null)
                        Dismiss();
                    else if (busy)
                        Stop();
                    else if (goBack != null)
                        goBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    else
                        Close();
                }
                else if (e.Key == Key.Enter && dismiss == null && primary != null && primary.IsEnabled &&
                         !(Keyboard.FocusedElement is ButtonBase) && !(Keyboard.FocusedElement is TextBox))
                {
                    e.Handled = true;
                    primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
            if (!test)
                Loaded += async (s, e) =>
                {
                    var look = LookForUpdate(System.Threading.Tasks.Task.Run(() => SelfUpdate.Newer()));
                    await Scan(false, true);
                    if (updated && !busy && !editing && origin == null)
                        hint.Text = "Kerosene Installer is now " + SetupVersion + ".";
                    await Settle();
                    await look;
                };
            Welcome();
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // A dark frame, Windows 11 corners and a border in the rail's colour. Older Windows ignores what it lacks.
        void Frame()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1, round = 2, border = K.Contrast ? -1 : 0x0040202A;
                DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
                DwmSetWindowAttribute(hwnd, 33, ref round, 4);
                if (!K.Contrast)
                    DwmSetWindowAttribute(hwnd, 34, ref border, 4);
            }
            catch (Exception)
            {
            }
        }

        // The left rail: the sunset, the logo, and the steps drawn like rows of the menu.
        Grid Rail()
        {
            var rail = new Grid { ClipToBounds = true, Background = K.Base };
            // The rail's art fades into its base colour where the steps are. Contrast themes show no art.
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 13, 9, 24), 0.5));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(255, 13, 9, 24), 0.72));
            if (!K.Contrast)
            {
                rail.Children.Add(Wall());
                // The logo keeps a dark ground of its own; lower down, the steps get theirs from the shade.
                var top = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                top.GradientStops.Add(new GradientStop(Color.FromArgb(235, 13, 9, 24), 0));
                top.GradientStops.Add(new GradientStop(Color.FromArgb(200, 13, 9, 24), 0.12));
                top.GradientStops.Add(new GradientStop(Color.FromArgb(0, 13, 9, 24), 0.3));
                rail.Children.Add(new Rectangle { Fill = top, IsHitTestVisible = false });
                rail.Children.Add(new Rectangle { Fill = shade, IsHitTestVisible = false });
            }
            var logo = new Image { Source = Picture("logo.png"), Stretch = Stretch.Uniform, Width = 204,
                                   HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                                   Margin = new Thickness(30, 52, 0, 0) };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            AutomationProperties.SetName(logo, "Kerosene");
            rail.Children.Add(logo);
            steps.VerticalAlignment = VerticalAlignment.Bottom;
            steps.Margin = new Thickness(0, 0, 0, 78);
            rail.Children.Add(steps);
            // The rail's foot: only the site, bottom left.
            var site = new Button { Content = "kerosene.gg", Style = Look("K.Link"), FontSize = 13,
                                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                                    Margin = new Thickness(30, 0, 0, 22) };
            site.Click += (s, e) => Open("https://kerosene.gg/");
            AutomationProperties.SetName(site, "Open kerosene.gg in your browser");
            rail.Children.Add(site);
            return rail;
        }

        // ---- The rail's moving wall (docs/DESIGN.md) --------------------------------------------------------------
        // Real panels of the menu drifting in two tilted columns, as the Workshop's header on kerosene.gg drifts its
        // listings. Each column holds its panels twice and moves exactly one set's height, so the loop never shows.
        readonly List<AnimationClock> drift = new List<AnimationClock>();
        internal static readonly string[][] WallColumns = {
            new[] { "main", "car", "favorites", "about", "weapons" }, new[] { "search", "sports", "duke", "spawner" } };

        FrameworkElement Wall()
        {
            const double width = 156, gap = 12, rail = 268;
            // The canvas is the rail's own width (WPF won't centre a wider child); the columns overhang it evenly.
            var wall = new Canvas { Width = rail, Height = 900, IsHitTestVisible = false, Opacity = 0.55,
                                    VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -60, 0, 0),
                                    // Tilted around the part people see (behind the logo and the top half), so it stays centred there.
                                    RenderTransformOrigin = new Point(0.5, 0.29), RenderTransform = new RotateTransform(-6) };
            double left = (rail - (2 * width + gap)) / 2;
            for (int c = 0; c < WallColumns.Length; c++)
            {
                var column = new StackPanel();
                double set = 0;
                for (int copy = 0; copy < 2; copy++)
                    foreach (var name in WallColumns[c])
                    {
                        var picture = Picture("panel-" + name + ".png");
                        double height = Math.Round(width * picture.PixelHeight / picture.PixelWidth);
                        var image = new Image { Source = picture, Width = width, Height = height, Stretch = Stretch.Fill,
                                                Margin = new Thickness(0, 0, 0, gap) };
                        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                        column.Children.Add(image);
                        if (copy == 0)
                            set += height + gap;
                    }
                var move = new TranslateTransform();
                column.RenderTransform = move;
                Canvas.SetLeft(column, left + c * (width + gap));
                wall.Children.Add(column);
                // Up in one column, down in the other, at speeds that never line up: about 18 and 12 pixels a second.
                var run = new DoubleAnimation(c == 0 ? 0 : -set, c == 0 ? -set : 0, TimeSpan.FromSeconds(c == 0 ? 70 : 95)) {
                    RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(run, 30);
                var clock = run.CreateClock();
                move.ApplyAnimationClock(TranslateTransform.YProperty, clock);
                drift.Add(clock);
            }
            Activated += (s, e) => UpdateMotion();
            Deactivated += (s, e) => UpdateMotion();
            StateChanged += (s, e) => UpdateMotion();
            SystemParameters.StaticPropertyChanged += (s, e) => Dispatcher.BeginInvoke(new Action(UpdateMotion));
            return wall;
        }

        // It moves only when Windows animates, the window is in front, and the installer isn't busy.
        internal bool Moving { get; private set; }
        void UpdateMotion()
        {
            if (drift.Count == 0)
                return;
            bool allowed = SystemParameters.ClientAreaAnimation && !testing;
            bool run = allowed && IsActive && WindowState != WindowState.Minimized && !busy;
            foreach (var clock in drift)
                if (clock.Controller != null)
                {
                    if (run)
                        clock.Controller.Resume();
                    else
                        clock.Controller.Pause();
                }
            Moving = run;
        }

        Grid Main()
        {
            Row(body, 40);
            Row(body, -1);
            Row(body);
            Row(body, 76);
            caption.HorizontalAlignment = HorizontalAlignment.Right;
            caption.VerticalAlignment = VerticalAlignment.Top;
            var help = helpButton = CaptionButton(Glyph.Help, "Help", Help);
            help.FontSize = 13;
            // Only there when there's something to update to. It never opens anything by itself.
            updateButton = CaptionButton(Glyph.Download, "Update the installer", OfferUpdate);
            updateButton.FontSize = 13;
            updateButton.Foreground = K.Accent;
            updateButton.Visibility = Visibility.Collapsed;
            caption.Children.Add(updateButton);
            caption.Children.Add(help);
            caption.Children.Add(CaptionButton(Glyph.Minimize, "Minimise", () => WindowState = WindowState.Minimized));
            var close = CaptionButton(Glyph.Close, "Close installer", Close);
            close.Style = Look("K.CaptionClose");
            caption.Children.Add(close);
            var top = new StackPanel { Margin = new Thickness(40, 18, 40, 0) };
            heading.FontFamily = K.Display;
            heading.FontWeight = FontWeights.ExtraBold;
            heading.FontSize = 36;
            heading.LineHeight = 36;
            heading.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            heading.Foreground = K.Text;
            heading.TextWrapping = TextWrapping.Wrap;
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level1);
            lead.FontFamily = K.Sans;
            lead.FontSize = 14.5;
            lead.LineHeight = 21;
            lead.Foreground = K.Muted;
            lead.TextWrapping = TextWrapping.Wrap;
            lead.MaxWidth = 580;
            lead.HorizontalAlignment = HorizontalAlignment.Left;
            lead.Margin = new Thickness(0, 10, 0, 0);
            top.Children.Add(heading);
            top.Children.Add(lead);
            Put(body, top, 0, 1);
            scroll.Content = page;
            scroll.Focusable = false;
            scroll.Margin = new Thickness(40, 20, 14, 0);
            page.Margin = new Thickness(0, 0, 26, 24);
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            Put(body, scroll, 0, 2);
            var foot = Columns(-1, 0, -1);
            foot.Margin = new Thickness(26, 0, 40, 0);
            Put(foot, footLeft);
            hint.FontFamily = K.Sans;
            hint.FontSize = 12.5;
            hint.Foreground = K.Faint;
            hint.TextAlignment = TextAlignment.Right;
            hint.TextWrapping = TextWrapping.Wrap;
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(16, 0, 8, 0);
            Put(foot, hint, 1);
            Put(foot, buttons, 2);
            Put(body, new Border { BorderBrush = K.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = foot,
                                   Margin = new Thickness(0, 0, 0, 0) }, 0, 3);
            return body;
        }

        Style Look(string key)
        {
            return (Style)FindResource(key);
        }

        Button CaptionButton(string glyph, string name, Action click)
        {
            var b = ButtonFor(glyph, click, "K.Caption");
            AutomationProperties.SetName(b, name);
            b.ToolTip = name;
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            return b;
        }

        static void Open(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception)
            {
            }
        }

        // The current task's steps, with the selected one marked as the menu marks its selected row.
        void Rail(string[] names, int current)
        {
            steps.Children.Clear();
            shade.GradientStops[0].Offset = names == null ? 0.62 : 0.46;
            shade.GradientStops[1].Offset = names == null ? 0.84 : 0.61;
            StepText = names == null ? "" : "Step " + (current + 1) + " of " + names.Length + ": " + names[current];
            AutomationProperties.SetName(steps, StepText);
            if (names == null)
                return;
            for (int i = 0; i < names.Length; i++)
            {
                bool now = i == current, done = i < current;
                var row = Columns(3, 0, -1);
                row.Height = 38;
                if (now)
                {
                    row.Background = K.Tint;
                    Put(row, new Rectangle { Fill = K.Accent });
                }
                var label = Body(names[i], now ? K.Text : done ? K.Muted : K.Faint, 14);
                label.FontWeight = now ? FontWeights.SemiBold : FontWeights.Normal;
                label.VerticalAlignment = VerticalAlignment.Center;
                label.Margin = new Thickness(27, 0, 0, 0);
                Put(row, label, 1);
                if (done)
                {
                    var tick = Mark(Glyph.Check, 12, K.Good);
                    tick.Margin = new Thickness(0, 0, 22, 0);
                    Put(row, tick, 2);
                }
                AutomationProperties.SetName(row, names[i] + (now ? ", current step" : done ? ", done" : ""));
                steps.Children.Add(row);
            }
        }

        void Help()
        {
            var info = new StackPanel();
            Func<string, string, string, Button> web = (text, url, name) =>
            {
                var b = new Button { Content = text, Style = Look("K.Link"), ToolTip = url };
                b.Click += (s, e) => Open(url);
                AutomationProperties.SetName(b, name);
                return b;
            };
            // What someone asking for help needs first: which version this is, and where to ask.
            var top = Columns(-1, 0);
            top.Margin = new Thickness(0, 0, 0, 14);
            var version = new StackPanel();
            version.Children.Add(Strong("Kerosene Installer " + SetupVersion, 14.5));
            var installs = Body("Installs Kerosene " + source.Tag + (online == true ? ", the latest release" : online == false ? ", built in" : ""),
                                K.Muted, 13.5);
            installs.Margin = new Thickness(0, 3, 0, 0);
            version.Children.Add(installs);
            if (newer != null)
            {
                var get = new Button { Content = "Update to Kerosene Installer " + newer.Version, Style = Look("K.Link"),
                                       HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 0) };
                get.Click += (s, e) => Dispatcher.BeginInvoke(new Action(OfferUpdate));
                version.Children.Add(get);
            }
            Put(top, version);
            var community = Bar();
            community.HorizontalAlignment = HorizontalAlignment.Right;
            community.VerticalAlignment = VerticalAlignment.Top;
            var discord = web("Discord", Discord, "Open Kerosene's Discord in your browser");
            discord.Margin = new Thickness(0, 0, 20, 0);
            community.Children.Add(discord);
            community.Children.Add(web("Fluxer", Fluxer, "Open Kerosene's Fluxer in your browser"));
            Put(top, community, 1);
            info.Children.Add(top);
            var app = Columns(0, -1);
            app.Margin = new Thickness(0, 0, 0, 14);
            var place = new StackPanel();
            place.Children.Add(Strong("On this PC", 14.5));
            var where = Body(desktop.Installed ? "In your Start menu and Windows Search. Uninstall it from Installed apps."
                                               : "Not in your Start menu yet. It works without that too.", K.Muted, 13.5);
            where.Margin = new Thickness(0, 3, 0, 0);
            place.Children.Add(where);
            Put(app, place);
            var act = desktop.Installed ? web("Installed apps", "ms-settings:appsfeatures", "Open Installed apps in Windows Settings")
                                        : new Button { Content = "Add to Start menu", Style = Look("K.Link") };
            act.VerticalAlignment = VerticalAlignment.Top;
            act.Margin = new Thickness(16, 0, 12, 0);
            if (!desktop.Installed)
                act.Click += (s, e) => Dispatcher.BeginInvoke(new Action(AddToWindows));
            Put(app, act, 1);
            info.Children.Add(app);
            Action<string, string> part = (h, s) =>
            {
                info.Children.Add(Strong(h, 14.5));
                var t = Body(s, K.Muted, 13.5);
                t.Margin = new Thickness(0, 3, 0, 14);
                info.Children.Add(t);
            };
            part("Where the installer looks",
                 "Saved emulator locations, the launchers' own settings and common folders such as Games and Downloads. " +
                 "If yours is missing, choose Add folder and pick the folder you start the game from.");
            part("Addons and themes",
                 "Drop a folder, a ZIP, an .asi or a theme .ini. The installer checks every file before anything is written. " +
                 "Addons are programs that run inside the game, so only add ones you trust.");
            part("Backups",
                 "Every file the installer replaces or removes is copied first, with a list of what changed, to\n" + discovery.Home);
            part("Credits",
                 "Installer originally by mokkamokacaffe. The installer, Kerosene and its artwork © ACDevkit and contributors, MIT licence.");
            var links = Bar();
            var log = new Button { Content = "Installation log", Style = Look("K.Link"), Margin = new Thickness(0, 0, 20, 0) };
            log.Click += (s, e) => Dispatcher.BeginInvoke(new Action(ShowLog));
            links.Children.Add(log);
            var docs = web("Installation guide", "https://kerosene.gg/docs/#install", "Open the installation guide in your browser");
            docs.Margin = new Thickness(0, 0, 20, 0);
            links.Children.Add(docs);
            var game = web("Kerosene on GitHub", "https://github.com/ACDevkit/Kerosene", "Open Kerosene on GitHub in your browser");
            game.Margin = new Thickness(0, 0, 20, 0);
            links.Children.Add(game);
            links.Children.Add(web("Source code", SelfUpdate.Project, "Open the installer's source code on GitHub in your browser"));
            info.Children.Add(links);
            Dialog("Help", info, "Close", null, null, null, true);
        }

        internal Desktop desktop = new Desktop();

        // Asked once, after the first look around. The answer is kept beside the installer's other records, and Help can
        // still add it later.
        string Asked
        {
            get {
                return Path.Combine(discovery.Home, "start-menu.txt");
            }
        }

        // Quiet both ways: a newer installer only shows its icon, and no answer from GitHub shows nothing at all.
        internal async System.Threading.Tasks.Task LookForUpdate(System.Threading.Tasks.Task<SelfUpdate> lookup)
        {
            try
            {
                newer = await lookup;
                SetupLog.Write("installer.latest " + (newer == null ? "current" : "version=" + newer.Version));
            }
            catch (Exception e)
            {
                SetupLog.Failure("installer.latest", e);
            }
            if (newer == null)
                return;
            string name = "Update to Kerosene Installer " + newer.Version;
            updateButton.ToolTip = name;
            AutomationProperties.SetName(updateButton, name);
            updateButton.Visibility = Visibility.Visible;
        }

        void OfferUpdate()
        {
            if (busy || newer == null)
                return;
            var info = new StackPanel();
            info.Children.Add(Body("Kerosene Installer " + newer.Version + " is out, and you have " + SetupVersion +
                                   ". The installer downloads it from GitHub, checks it and opens again.\n\n" +
                                   "Kerosene, your addons and your settings stay as they are." +
                                   (editing ? " The choices you made here won't be kept." : ""), K.Muted));
            var news = new Button { Content = "What's new", Style = Look("K.Link"), HorizontalAlignment = HorizontalAlignment.Left,
                                    Margin = new Thickness(0, 12, 0, 0) };
            string url = SelfUpdate.Project + "/releases/tag/v" + newer.Version;
            news.ToolTip = url;
            news.Click += (s, e) => Open(url);
            AutomationProperties.SetName(news, "See what's new on GitHub in your browser");
            info.Children.Add(news);
            Dialog("Installer update", info, "Update and restart", async () => await UpdateSelf(desktop.Source), "Not now");
        }

        internal async System.Threading.Tasks.Task UpdateSelf(string exe)
        {
            var to = newer;
            Working("Updating the installer", "Downloading Kerosene Installer " + to.Version +
                                                  " and checking it before anything is replaced.");
            try
            {
                var bytes = await System.Threading.Tasks.Task.Run(() => to.Download());
                if (!closeWhenIdle)
                {
                    await System.Threading.Tasks.Task.Run(() => to.Apply(exe, bytes));
                    SetupLog.Write("installer.updated version=" + to.Version);
                    // The new version is running and waits for this window to close.
                    closeWhenIdle = true;
                }
            }
            catch (Exception e)
            {
                SetupLog.Failure("installer.update", e);
                Welcome();
                Dialog("Couldn't update the installer",
                       e.Message + "\n\nThis version still works, and nothing else changed. You can also download the new one yourself.",
                       "Open download page", () => Open(SelfUpdate.Project + "/releases/latest"), "Close");
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        async System.Threading.Tasks.Task Settle()
        {
            try
            {
                await System.Threading.Tasks.Task.Run(() => SelfUpdate.CleanUp(desktop.Source));
                if (await System.Threading.Tasks.Task.Run(() => desktop.Refresh()))
                    SetupLog.Write("app.update version=" + SetupVersion);
            }
            catch (Exception e)
            {
                SetupLog.Failure("app", e);
            }
            // Never over another message, or a page someone has already opened.
            if (!desktop.Installed && !File.Exists(Asked) && dismiss == null && !busy && !editing && origin == null)
                Offer();
        }

        void Offer()
        {
            Dialog("Keep it on this PC?",
                   "Add Kerosene Installer to your Start menu, and you can open it from Windows Search whenever you want to update " +
                       "Kerosene or add to it. You can uninstall it like any other app.",
                   "Add to Start menu", AddToWindows, "Not now", () =>
                   {
                       try
                       {
                           Directory.CreateDirectory(discovery.Home);
                           File.WriteAllText(Asked, "no\r\n");
                       }
                       catch (Exception)
                       {
                       }
                   });
        }

        void AddToWindows()
        {
            try
            {
                desktop.Add();
                SetupLog.Write("app.add version=" + SetupVersion);
                Dialog("It's in your Start menu",
                       "Search Windows for Kerosene to open it. You can delete the file you downloaded once this window is closed.",
                       "Done", null);
            }
            catch (Exception e)
            {
                Error(e);
            }
        }

        // This session's log: event codes only, so it's safe to copy into a bug report.
        void ShowLog()
        {
            string text = SetupLog.Snapshot();
            var info = new StackPanel();
            info.Children.Add(Body("What the installer did this session, as codes with times. It has no file names, paths or other " +
                                   "personal details, so you can paste it into a bug report.", K.Muted, 13.5));
            var box = new TextBox { Text = String.IsNullOrWhiteSpace(text) ? "No log for this session." : text, IsReadOnly = true,
                                    Style = Look("K.Field"), FontFamily = K.Mono, FontSize = 11.5, Height = 260,
                                    TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top,
                                    Foreground = K.Muted, Padding = new Thickness(10, 8, 4, 8), Margin = new Thickness(0, 12, 0, 8),
                                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            AutomationProperties.SetName(box, "Installation log");
            info.Children.Add(box);
            var folder = new Button { Content = "Open the logs folder", Style = Look("K.Link"), HorizontalAlignment = HorizontalAlignment.Left };
            folder.Click += (s, e) => Open(Path.Combine(discovery.Home, "Logs"));
            info.Children.Add(folder);
            Dialog("Installation log", info, String.IsNullOrWhiteSpace(text) ? "Close" : "Copy log", () =>
            {
                if (String.IsNullOrWhiteSpace(text))
                    return;
                try
                {
                    Clipboard.SetText(text);
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                }
            }, String.IsNullOrWhiteSpace(text) ? null : "Close", null, true);
        }

        // ---- Dialogs drawn in the window ---------------------------------------------------------------------------
        internal void Dialog(string title, object content, string yes, Action onYes, string no = null, Action onNo = null,
                             bool wide = false)
        {
            layer.Children.Clear();
            var card = new Border { Background = K.Raised, BorderBrush = K.Line, BorderThickness = new Thickness(K.Contrast ? 2 : 1),
                                    Width = wide ? 600 : 470, Padding = new Thickness(30, 26, 30, 24),
                                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                                    MaxHeight = H - 90 };
            var stack = new Grid();
            Row(stack, -1);
            Row(stack);
            Row(stack, -1);
            var t = new TextBlock { Text = title.ToUpperInvariant(), FontFamily = K.Display, FontWeight = FontWeights.ExtraBold,
                                    FontSize = 28, Foreground = K.Text, TextWrapping = TextWrapping.Wrap,
                                    Margin = new Thickness(0, 0, 0, 12) };
            AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2);
            Put(stack, t);
            var inner = content as UIElement ?? Body(content as string ?? "", K.Muted, 14);
            Put(stack, new ScrollViewer { Content = inner, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                          Focusable = false }, 0, 1);
            var row = Bar();
            row.HorizontalAlignment = HorizontalAlignment.Right;
            row.Margin = new Thickness(0, 22, 0, 0);
            Action close = () =>
            {
                layer.Visibility = Visibility.Collapsed;
                layer.Children.Clear();
                body.IsEnabled = true;
                rail.IsEnabled = true;
                helpButton.IsEnabled = true;
                updateButton.IsEnabled = !busy;
                dismiss = null;
            };
            if (no != null)
                row.Children.Add(ButtonFor(no, () =>
                {
                    close();
                    if (onNo != null)
                        onNo();
                }, "K.Button"));
            var go = ButtonFor(yes, () =>
            {
                close();
                if (onYes != null)
                    onYes();
            }, "K.Primary");
            row.Children.Add(go);
            Put(stack, row, 0, 2);
            card.Child = stack;
            layer.Children.Add(card);
            AutomationProperties.SetName(card, title);
            dismiss = () =>
            {
                close();
                if (onNo != null)
                    onNo();
            };
            body.IsEnabled = false;
            rail.IsEnabled = false;
            helpButton.IsEnabled = false;
            updateButton.IsEnabled = false;
            layer.Visibility = Visibility.Visible;
            if (IsLoaded)
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() => go.Focus()));
        }

        void Dismiss()
        {
            var d = dismiss;
            if (d != null)
                d();
        }

        void Error(Exception e)
        {
            SetupLog.Failure(StepText.Length > 0 ? "step" : "page", e);
            if (testing)
                throw new InvalidOperationException("Test wizard error", e);
            string title = e is InvalidDataException ? "Can't use that"
                           : e is IOException          ? "Not yet"
                           : e is WebException         ? "Can't reach GitHub"
                                                       : "Something went wrong";
            Dialog(title, e.Message, "Close", null);
        }

        Button ButtonFor(string title, Action click, string style = "K.Button")
        {
            var b = new Button { Content = title, Style = Look(style) };
            b.Click += (s, e) =>
            {
                try
                {
                    click();
                }
                catch (Exception ex)
                {
                    Error(ex);
                }
            };
            AutomationProperties.SetName(b, title);
            return b;
        }

        // ---- Pages ------------------------------------------------------------------------------------------------
        void Begin(int step, string title, string info, bool working = false)
        {
            page.Children.Clear();
            buttons.Children.Clear();
            footLeft.Children.Clear();
            hint.Text = "";
            goBack = null;
            primary = null;
            editing = step > 0 && step < 5;
            scroll.ScrollToTop();
            UpdateMotion();
            heading.Text = (title ?? "").ToUpperInvariant();
            lead.Text = info ?? "";
            lead.Visibility = info == null ? Visibility.Collapsed : Visibility.Visible;
            if (step == 0)
                Rail(null, 0);
            else
            {
                // Addons skip the licence. Uninstall also skips addons and updates.
                int skip = mode == Mode.Remove ? (step >= 4 ? 2 : 1) : mode == Mode.Addons ? 1 : 0;
                Rail(StepNames(), step - 1 - skip);
            }
            if (!testing && SystemParameters.ClientAreaAnimation && !K.Contrast)
            {
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                page.BeginAnimation(OpacityProperty, fade);
            }
            if (IsLoaded && !testing)
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
                {
                    var want = focusNext;
                    focusNext = null;
                    if (want != null && want.IsVisible && !busy && IsActive && dismiss == null)
                    {
                        want.Focus();
                        want.BringIntoView();
                    }
                    else if (!busy && IsActive && dismiss == null)
                    {
                        page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                        // A page opens at its top, even when its first control is further down.
                        scroll.ScrollToTop();
                    }
                }));
        }

        string[] StepNames()
        {
            if (mode == Mode.Remove)
                return new[] { "Emulators", "Review", "Uninstall" };
            if (mode == Mode.Addons)
                return new[] { "Emulators", "Addons and themes", "Review", "Add" };
            return new[] { "Licence", "Emulators", "Addons and themes", "Review", mode.ToString() };
        }

        void Add(UIElement c, double top = 0, double bottom = 8)
        {
            var f = c as FrameworkElement;
            if (f != null)
                f.Margin = new Thickness(0, top, 0, bottom);
            page.Children.Add(c);
        }

        void Section(string title, double top = 22)
        {
            Add(Strong(title, 15), top, 10);
        }

        // A note in the page: what to know, or what to check. Never colour alone: each kind has its glyph.
        void Note(string message, Brush color = null, double top = 4)
        {
            bool warn = color == K.Warn;
            var g = Columns(-1, 0);
            var mark = Mark(warn ? Glyph.Warning : color == K.Good ? Glyph.Check : Glyph.Info, 15, color ?? K.Muted);
            mark.VerticalAlignment = VerticalAlignment.Top;
            mark.Margin = new Thickness(0, 2, 12, 0);
            Put(g, mark);
            Put(g, Body(message, warn ? K.Text : K.Muted, 13.5), 1);
            Add(new Border { Background = K.Raised, BorderBrush = color ?? K.Faint, BorderThickness = new Thickness(3, 0, 0, 0),
                             Padding = new Thickness(14, 11, 16, 11), Child = g }, top, 6);
        }

        void Next(string title, Action go, Action back = null, string cancel = "Cancel")
        {
            if (cancel != null)
                footLeft.Children.Add(ButtonFor(cancel, Close, "K.Quiet"));
            if (back != null)
            {
                goBack = ButtonFor("Back", back);
                buttons.Children.Add(goBack);
            }
            primary = ButtonFor(title, go, "K.Primary");
            buttons.Children.Add(primary);
        }

        // Enable the primary button, or say in the footer what's missing.
        void Allow(bool ok, string why)
        {
            if (primary != null)
                primary.IsEnabled = ok;
            hint.Text = ok ? "" : why;
        }

        Button ActionRow(string title, string detail, string right, Action click, bool marked = false)
        {
            var b = ButtonFor(title, click, "K.Action");
            var g = Columns(0, -1, -1);
            var copy = new StackPanel();
            copy.Children.Add(Strong(title, 15));
            var d = Small(detail);
            d.Margin = new Thickness(0, 2, 0, 0);
            copy.Children.Add(d);
            Put(g, copy);
            if (right != null)
            {
                var r = Small(right, K.Faint);
                r.VerticalAlignment = VerticalAlignment.Center;
                r.TextWrapping = TextWrapping.NoWrap;
                r.Margin = new Thickness(16, 0, 14, 0);
                Put(g, r, 1);
            }
            Put(g, Mark(Glyph.Chevron, 12, K.Muted), 2);
            b.Content = g;
            if (marked)
                b.Tag = "on";
            AutomationProperties.SetName(b, title);
            AutomationProperties.SetHelpText(b, detail);
            Add(b, 0, 2);
            return b;
        }

        // Checked, unchecked or mixed, by mouse, keyboard or accessibility tools (which don't raise Click).
        static void Toggled(CheckBox box, Action changed)
        {
            RoutedEventHandler h = (s, e) => changed();
            box.Checked += h;
            box.Unchecked += h;
            box.Indeterminate += h;
        }

        CheckBox Choice(string label, bool? value, Action<bool?> change, bool mixed = false, string style = "K.Check",
                        string detail = null)
        {
            object content = Body(label, K.Text, 14);
            if (detail != null)
            {
                var s = new StackPanel();
                s.Children.Add(Strong(label, 14));
                var d = Small(detail);
                d.Margin = new Thickness(0, 3, 0, 0);
                s.Children.Add(d);
                content = s;
            }
            var box = new CheckBox { Content = content, IsChecked = value, IsThreeState = mixed, Style = Look(style),
                                     HorizontalAlignment = HorizontalAlignment.Left };
            bool settling = false;
            Toggled(box, () =>
            {
                if (settling)
                    return;
                if (box.IsThreeState)
                {
                    // Once changed, a mixed setting becomes on or off for every selected emulator.
                    settling = true;
                    box.IsThreeState = false;
                    if (box.IsChecked == null)
                        box.IsChecked = false;
                    settling = false;
                }
                change(box.IsChecked);
            });
            AutomationProperties.SetName(box, label);
            Add(box, 8, 6);
            return box;
        }
    }
}
