using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace KeroseneSetup
{
    sealed partial class Wizard
    {
        readonly Discovery discovery;
        Release source = new Release();
        bool? online;  // whether GitHub said which release is the latest; null when it hasn't been asked
        internal static TimeSpan LookupWait = TimeSpan.FromSeconds(6);
        List<Target> targets = new List<Target>();
        readonly List<Target> selected = new List<Target>();
        readonly List<Addon> plugins = new List<Addon>();
        readonly List<Theme> looks = new List<Theme>();
        Theme wear;
        Mode mode;
        bool? updates, autoAddons;
        // The menu's Workshop switches as settings.ini has them (workshop.cpp: consent off, start check and themes on).
        bool? wsConsent, wsCheckStart, wsAutoThemes, savedConsent;
        bool wsSwitchesOpen;
        bool accepted, fromManage;
        Plan plan;
        string[] notices;
        readonly HashSet<string> manualFolders = new HashSet<string>(Files.CI);
        readonly HashSet<string> optionTargets = new HashSet<string>(Files.CI);
        readonly Dictionary<string, string> optionSettings = new Dictionary<string, string>(Files.CI);
        string pendingPath = "";

        static string Plural(int n, string one, string many = null)
        {
            return n + " " + (n == 1 ? one : many ?? one + "s");
        }

        // What a copy of Kerosene is, in words, against the version the installer has.
        string State(Target t)
        {
            if (!t.Installed)
                return "No Kerosene yet";
            if (!Release.Valid(t.Version))
                return "Unknown version";
            int c = Release.Compare(t.Version, source.Tag);
            return t.Version + (Older(t) ? ", update available" : c == 0 ? ", up to date" : ", newer than the installer's");
        }
        bool Older(Target t)
        {
            return t.Installed && Release.Valid(t.Version) &&
                   (Release.Compare(t.Version, source.Tag) < 0 || Release.Compare(t.Version, source.Tag) == 0 && t.Elsewhere);
        }

        // ---- The first page: your emulators -------------------------------------------------------------------------
        // Every emulator the installer found is a row you can open, with what it needs said in words (and a glyph, never colour
        // alone). The ones that need something come first, and carry the one action they need.
        static int Rank(Target t, Func<Target, bool> older)
        {
            return older(t) ? 0 : t.Installed ? 1 : 2;
        }

        string StateLine(Target t, out string glyph, out Brush color)
        {
            if (!t.Installed)
            {
                glyph = Glyph.Add;
                color = K.Faint;
                return "No Kerosene yet";
            }
            if (!Release.Valid(t.Version))
            {
                glyph = Glyph.Info;
                color = K.Warn;
                return "Kerosene, version unknown";
            }
            int c = Release.Compare(t.Version, source.Tag);
            if (c == 0 && t.Elsewhere)
            {
                glyph = Glyph.Download;
                color = K.Warn;
                return "Update available: " + t.Version + " is in an older folder";
            }
            glyph = c < 0 ? Glyph.Download : c == 0 ? Glyph.Check : Glyph.Info;
            color = c < 0 ? K.Warn : c == 0 ? K.Good : K.Muted;
            return c < 0 ? "Update available: " + t.Version + " to " + source.Tag
                   : c == 0 ? "Up to date, " + t.Version : "Kerosene " + t.Version + ", newer than this installer";
        }

        // What an emulator most needs, if anything: the action its row offers directly.
        Mode? NextStep(Target t)
        {
            if (!t.Installed)
                return Mode.Install;
            return Older(t) ? (Mode?)Mode.Update : null;
        }

        Button EmulatorRow(Target t)
        {
            string glyph;
            Brush color;
            string state = StateLine(t, out glyph, out color);
            if (t.Spare)
                state += ", not the one your launcher starts";
            var open = ButtonFor(t.Name, () => Emulator(t), "K.Action");
            open.Padding = new Thickness(18, 12, 14, 12);
            var g = Columns(28, 0, -1, -1);
            var mark = Mark(glyph, 15, color);
            mark.VerticalAlignment = VerticalAlignment.Center;
            Put(g, mark);
            var copy = new StackPanel();
            var name = Strong(t.Name, 15);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.TextWrapping = TextWrapping.NoWrap;
            copy.Children.Add(name);
            var line = Small(state, color == K.Warn ? K.Text : K.Muted);
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            line.TextWrapping = TextWrapping.NoWrap;
            line.Margin = new Thickness(0, 2, 0, 0);
            copy.Children.Add(line);
            Put(g, copy, 1);
            // Room on the right for the row's own action, which sits above the row as a separate control.
            var next = NextStep(t);
            if (next != null)
                Put(g, new Border { Width = 104 }, 2);
            Put(g, Mark(Glyph.Chevron, 12, K.Muted), 3);
            open.Content = g;
            open.ToolTip = t.Mods;
            AutomationProperties.SetName(open, t.Name + ", " + state + ". Open its page.");
            var row = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            row.Children.Add(open);
            if (next != null)
            {
                var mode2 = next.Value;
                var act = ButtonFor(mode2 == Mode.Update ? "Update" : "Install", () => StartFor(mode2, t));
                act.Height = 32;
                act.MinWidth = 92;
                act.FontSize = 13;
                act.Padding = new Thickness(14, 0, 14, 0);
                act.HorizontalAlignment = HorizontalAlignment.Right;
                act.VerticalAlignment = VerticalAlignment.Center;
                act.Margin = new Thickness(0, 0, 40, 0);
                AutomationProperties.SetName(act, (mode2 == Mode.Update ? "Update Kerosene on " : "Install Kerosene on ") + t.Name);
                row.Children.Add(act);
            }
            Add(row, 0, 2);
            return open;
        }

        Target origin, cameFrom;

        void Welcome()
        {
            origin = null;
            int installed = targets.Count(t => t.Installed), older = targets.Count(Older), fresh = targets.Count - installed;
            string info = targets.Count == 0
                ? "The menu and ViceHook for offline story mode, version " + source.Tag + ". The installer didn't find an emulator on this PC yet."
                : installed == 0
                ? "The installer found " + Plural(targets.Count, "emulator") + ". Open one to install Kerosene " + source.Tag +
                      " on it, or install it on several at once."
                : (installed == targets.Count ? (targets.Count == 1 ? "Kerosene is on your emulator." : "Kerosene is on all " + targets.Count + " of your emulators.")
                                              : "Kerosene is on " + installed + " of your " + targets.Count + " emulators.") +
                      (older > 0 ? " " + (older == 1 ? "One can" : older + " can") + " be updated to " + source.Tag + "." : "") +
                      " Open an emulator to see what it has and what you can do.";
            Begin(0, targets.Count == 0 ? "Set up Kerosene" : "Your emulators", info);
            // Things that aren't about one emulator: a small command bar above the list, icon and words on each.
            var tools = Bar();
            tools.Margin = new Thickness(-10, 0, 0, 6);
            Action<string, string, Action> tool = (glyph, label, go) =>
            {
                var face = new StackPanel { Orientation = Orientation.Horizontal };
                face.Children.Add(new TextBlock { Text = glyph, FontFamily = K.Icons, FontSize = 13,
                                                  VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 7, 0) });
                face.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
                var b = new Button { Content = face, Style = Look("K.Quiet"), Height = 34, FontSize = 13,
                                     Padding = new Thickness(10, 0, 8, 0), Margin = new Thickness(0) };
                AutomationProperties.SetName(b, label.TrimEnd('…'));
                b.Click += (s, e) =>
                {
                    try
                    {
                        go();
                    }
                    catch (Exception ex)
                    {
                        Error(ex);
                    }
                };
                tools.Children.Add(b);
            };
            bool workshopFirst = older == 0 && fresh == 0 && targets.Count > 0;
            if (installed > 0 && !workshopFirst)
                tool(Glyph.Open, "Browse the Workshop", () => Start(Mode.Addons));
            Action add = () => AddFromHome(Browse("Choose the folder you start the game from"));
            tool(Glyph.Folder, "Add a folder…", add);
            tool(Glyph.Refresh, "Search again", async () => await Scan(false));
            tool(Glyph.Download, "Check for updates", async () => await CheckUpdate());
            Add(tools, 0, 8);
            if (targets.Count == 0)
            {
                // An empty list still says what happened and gives the way forward.
                var empty = new StackPanel();
                empty.Children.Add(Strong("No emulators found", 16));
                var d = Body("The installer looked in the usual places. If yours is somewhere else, choose the folder you start " +
                             "the game from and the installer will check it.", K.Muted, 13.5);
                d.Margin = new Thickness(0, 4, 0, 12);
                empty.Children.Add(d);
                var choose = ButtonFor("Choose folder…", add);
                choose.HorizontalAlignment = HorizontalAlignment.Left;
                empty.Children.Add(choose);
                Add(new Border { Background = K.Raised, Padding = new Thickness(18, 14, 18, 18), Child = empty }, 0, 2);
            }
            foreach (var t in targets.OrderBy(t => Rank(t, Older)).ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var row = EmulatorRow(t);
                // Back from an emulator's page lands on its row, not the top of the list.
                if (t == cameFrom)
                    focusNext = row;
            }
            cameFrom = null;
            if (online == false)
                Note("Couldn't check for a newer Kerosene, so this installs " + source.Tag + ", the release built in. " +
                     "Choose Check for updates to try again.", null, 12);
            footLeft.Children.Add(ButtonFor("Close", Close, "K.Quiet"));
            // The one thing most people came for, from what's on this PC.
            primary = older > 0 ? ButtonFor(older == 1 ? "Update" : "Update all " + older,
                                            () => Start(Mode.Update, true, targets.Where(Older).ToList()), "K.Primary")
                      : !workshopFirst ? ButtonFor("Install Kerosene", () => Start(Mode.Install), "K.Primary")
                      : ButtonFor("Browse the Workshop", () => Start(Mode.Addons), "K.Primary");
            buttons.Children.Add(primary);
        }

        // A folder from the first page: identify it, add it to the list, and open its page.
        void AddFromHome(string folder)
        {
            if (folder == null)
                return;
            folder = folder.Trim().Trim('"');
            var all = discovery.All(folder);
            Files.Require(all.Count != 0, "There's no supported emulator in that folder. Choose the folder you start the game from.");
            manualFolders.Add(Files.Full(folder));
            Predicate<Target> again = x => Discovery.Known(all, x);
            targets.RemoveAll(again);
            targets.InsertRange(0, all);
            if (all.Count == 1)
                Emulator(all[0]);
            else
                Welcome();
        }

        // ---- One emulator: what it has, and everything you can do with it ----------------------------------------
        void Emulator(Target t)
        {
            origin = t;
            t.Refresh();
            string glyph;
            Brush color;
            string state = StateLine(t, out glyph, out color);
            Begin(0, t.Name, state + ".");
            var facts = new Grid();
            facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int row = 0;
            Action<string, UIElement> fact = (label, value) =>
            {
                facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var k = Small(label, K.Faint);
                k.Margin = new Thickness(0, 0, 0, 10);
                Put(facts, k, 0, row);
                Put(facts, value, 1, row);
                row++;
            };
            var where = Columns(0, -1);
            var path = Mono(Middle(t.Mods, 52));
            path.Margin = new Thickness(0, 1, 0, 0);
            path.ToolTip = t.Mods;
            Put(where, path);
            string folder = t.Mods;
            var openFolder = new Button { Content = "Open", Style = Look("K.Link"), Margin = new Thickness(12, -5, 0, 0),
                                          VerticalAlignment = VerticalAlignment.Top };
            openFolder.Click += (s, e) => Open(Directory.Exists(folder) ? folder : t.Root);
            AutomationProperties.SetName(openFolder, "Open the mods folder of " + t.Name);
            Put(where, openFolder, 1);
            fact("Mods folder", where);
            if (t.Americas)
                fact("Launcher", Small("Americas Launcher" + (t.Spare ? ", which starts " + t.Name + " from another folder" : ""), K.Text));
            fact("Kerosene", Small(t.Installed ? (t.Version + (Older(t) ? ", " + source.Tag + " is available" : "")) : "Not installed", K.Text));
            if (t.Installed)
            {
                var keys = new WrapPanel();
                keys.Children.Add(Keycap(t.Key));
                var or = Small("in story mode, or", K.Muted);
                or.Margin = new Thickness(4, 0, 8, 0);
                or.VerticalAlignment = VerticalAlignment.Center;
                keys.Children.Add(or);
                keys.Children.Add(Keycap("RB"));
                var plus = Small("+", K.Muted);
                plus.Margin = new Thickness(0, 0, 4, 0);
                plus.VerticalAlignment = VerticalAlignment.Center;
                keys.Children.Add(plus);
                keys.Children.Add(Keycap("D-pad left"));
                keys.Margin = new Thickness(0, -2, 0, 8);
                fact("Opens with", keys);
                var records = Workshop.Records(t).Values.OrderBy(r => r.Name).ToList();
                fact("From the Workshop", Small(records.Count == 0 ? "Nothing yet"
                                                : String.Join(", ", records.Select(r => r.Name + " " + r.Version)), K.Text));
            }
            Add(new Border { Background = K.Raised, Padding = new Thickness(18, 14, 18, 6), Child = facts }, 0, 4);
            Section("What to do", 18);
            var next = NextStep(t);
            bool current = !t.Elsewhere && t.Installed && Release.Valid(t.Version) && Release.Compare(t.Version, source.Tag) == 0;
            if (next == Mode.Install)
                ActionRow("Install Kerosene", "Kerosene " + source.Tag + " and ViceHook, with addons and themes if you like.", null,
                          () => StartFor(Mode.Install, t), true);
            if (next == Mode.Update)
                ActionRow("Update to " + source.Tag, "Your settings, saves, addons and themes stay.", null,
                          () => StartFor(Mode.Update, t), true);
            if (t.Installed)
                ActionRow("Add addons or themes", "Browse the Workshop or add your own. Kerosene and your settings stay as they are.",
                          null, () => StartFor(Mode.Addons, t), next == null);
            if (current)
                ActionRow("Repair Kerosene", "Put back Kerosene's files that are missing or were changed.", null,
                          () => StartFor(Mode.Repair, t));
            if (t.Installed && !Release.Valid(t.Version))
                Note("The installer can't tell which Kerosene this is, so it won't update or repair it. You can still add addons and themes, or install " +
                     source.Tag + " over it from the first page.", K.Warn, 2);
            if (t.Installed || File.Exists(t.Hook))
            {
                string hook = HookRelease.VersionOf(t.Hook);
                ActionRow("Check ViceHook", (hook != null           ? "This emulator has ViceHook " + hook + "."
                                             : File.Exists(t.Hook) ? "ViceHook is here, version unknown."
                                                                   : "ViceHook is missing, and Kerosene needs it.") +
                                                " See if there's a newer one.", null, () => CheckHook(t));
            }
            if (t.Installed)
                ActionRow("Uninstall Kerosene", "Remove the menu. Your settings, saves, addons and themes stay.", null,
                          () => StartFor(Mode.Remove, t));
            footLeft.Children.Add(ButtonFor("Close", Close, "K.Quiet"));
            goBack = ButtonFor("Back", () =>
            {
                cameFrom = t;
                Welcome();
            });
            buttons.Children.Add(goBack);
            if (next != null || t.Installed)
            {
                var main = next ?? Mode.Addons;
                primary = ButtonFor(main == Mode.Install ? "Install" : main == Mode.Update ? "Update" : "Add addons or themes",
                                    () => StartFor(main, t), "K.Primary");
                buttons.Children.Add(primary);
            }
        }

        // A long folder keeps both ends, the drive and the emulator's own folder, and loses its middle.
        static string Middle(string s, int max)
        {
            if (s == null || s.Length <= max)
                return s;
            int tail = max * 3 / 5, head = max - tail - 1;
            return s.Substring(0, head) + "…" + s.Substring(s.Length - tail);
        }

        // A task for one emulator, chosen on its page: the "choose emulators" step is already done.
        void StartFor(Mode m, Target t)
        {
            var keep = t;
            Start(m, false, new List<Target> { t });
            origin = keep;
        }

        async void CheckHook(Target t)
        {
            await LookUpHook(t);
        }

        internal async Task LookUpHook(Target t)
        {
            Working("Checking ViceHook", "Asking GitHub for the latest ViceHook release. Nothing on this PC changes.");
            try
            {
                HookRelease latest = null;
                HookState state = HookState.Current;
                string here = null, tested = null;
                await Task.Run(() =>
                {
                    latest = HookRelease.Latest();
                    state = latest.Check(t);
                    here = HookRelease.VersionOf(t.Hook);
                    // Only the release built in can be read without downloading it.
                    if (source.Tag == Release.Bundled)
                        tested = HookRelease.VersionOf(source.Payload(t.Family).Data["ViceHook.dll"]);
                });
                SetupLog.Write("vicehook.check state=" + state + " latest=" + latest.Tag);
                Emulator(t);
                if (state == HookState.Current || state == HookState.Newer)
                {
                    Dialog("ViceHook is up to date",
                           state == HookState.Current
                               ? "This emulator has ViceHook " + here + ", the latest release."
                               : "This emulator has ViceHook " + here + ", which is newer than the latest release, " + latest.Tag + ".",
                           "Close", null);
                    return;
                }
                string text = state == HookState.Missing ? "ViceHook isn't in this mods folder, and Kerosene can't start without it. The latest release is " + latest.Tag + "."
                              : state == HookState.Unknown
                                  ? "This ViceHook.dll doesn't say which version it is, so it may be a custom build. The latest release is " + latest.Tag + "."
                              : HookRelease.Newer(latest.Tag, here)
                                  ? "This emulator has ViceHook " + here + ". The latest release is " + latest.Tag + "."
                                  : "This emulator has ViceHook " + here + ", the latest release, but its loader is older.";
                text += "\n\nThe installer downloads it from GitHub, checks it" +
                        (state == HookState.Missing ? "" : " and backs up the old one") +
                        ". Kerosene, your addons and your settings stay as they are. Close the game first.";
                if (HookRelease.Newer(latest.Tag, tested))
                    text += "\n\nKerosene " + source.Tag + " was released with ViceHook " + tested + ", so this one is newer than the one it came with.";
                Dialog(state == HookState.Missing ? "ViceHook is missing" : "ViceHook update", text,
                       state == HookState.Missing   ? "Install ViceHook"
                       : state == HookState.Unknown ? "Replace ViceHook"
                                                    : "Update ViceHook",
                       async () => await UpdateHook(t, latest), "Not now");
            }
            catch (Exception e)
            {
                Emulator(t);
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        internal async Task UpdateHook(Target t, HookRelease latest)
        {
            Working("Updating ViceHook", "Downloading ViceHook " + latest.Tag + " and checking it before anything is replaced.");
            try
            {
                await Task.Run(() =>
                {
                    var batch = Plan.UpdateHook(discovery.Home, t, latest);
                    batch.Commit((p, m) => { }, CancellationToken.None);
                });
                SetupLog.Write("vicehook.updated version=" + latest.Tag);
                Emulator(t);
                Dialog("ViceHook is up to date", "This emulator now has ViceHook " + latest.Tag + ". Start the game as usual.",
                       "Close", null);
            }
            catch (Exception e)
            {
                Emulator(t);
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        async Task CheckUpdate()
        {
            Working("Checking for updates", "Asking GitHub for the latest Kerosene release. Nothing on this PC changes.");
            try
            {
                var installer = Task.Run(() => SelfUpdate.Newer());
                var latest = await Task.Run(() => Release.Latest());
                source = latest;
                online = true;
                await LookForUpdate(installer);
                Welcome();
                bool can = targets.Any(Older);
                if (can)
                    Dialog("Update available",
                           "Kerosene " + source.Tag + " is the latest release. The installer downloads it from GitHub when you " +
                               "update and checks it against the published checksums.",
                           "Update", () => Start(Mode.Update, true, targets.Where(Older).ToList()), "Not now");
                else
                    Dialog("You're up to date",
                           "Kerosene " + source.Tag + " is the latest release, and no copy on this PC is older." +
                               (newer == null ? "" : "\n\nThe installer itself can be updated to " + newer.Version +
                                                         ". Choose the download icon at the top of the window."),
                           "Close", null);
            }
            catch (Exception e)
            {
                Welcome();
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        bool chosen;  // the emulators came with the task (from an emulator's page, or Update all)

        void Start(Mode choice, bool manage = false, List<Target> picks = null)
        {
            SetupLog.Write("task.start mode=" + choice + " from=" + (manage ? "manage" : "home"));
            mode = choice;
            fromManage = manage;
            selected.Clear();
            plugins.Clear();
            looks.Clear();
            wear = null;
            ws = new WorkshopChanges { Catalog = catalog };
            onWorkshop = false;
            accepted = false;
            optionTargets.Clear();
            optionSettings.Clear();
            updates = autoAddons = null;
            pendingPath = "";
            origin = null;
            if (picks != null)
                selected.AddRange(picks.Where(t => Unavailable(t) == null));
            else
            {
                var choices = targets.Where(t => Unavailable(t) == null).ToList();
                if (choices.Count == 1 && mode != Mode.Remove && (mode != Mode.Install || !choices[0].Installed))
                    selected.Add(choices[0]);
            }
            chosen = picks != null && selected.Count > 0;
            if (mode == Mode.Remove && chosen)
                Review();
            else if (mode == Mode.Addons && chosen)
                ToOptions();
            else if (mode == Mode.Remove || mode == Mode.Addons)
                Locations();
            else
                Terms();
        }

        // Back from a task's first page: to the emulator it started from, or the first page.
        void Return()
        {
            if (origin != null)
                Emulator(origin);
            else
                Welcome();
        }

        void Terms()
        {
            Begin(1, "Licence",
                  "Kerosene is free and open source, for offline story mode only. These licences come with it.");
            if (notices == null)
            {
                using (var zip = new ZipArchive(new MemoryStream(Release.Resource("larp.zip")), ZipArchiveMode.Read))
                    notices = new[] { "Kerosene-LICENSE.txt", "ViceHook-LICENSE.txt", "THIRD-PARTY.txt", "SDL3-LICENSE.txt",
                                      "ViceHook-NOTICE.md" }
                                  .Select(name =>
                                  {
                                      using (var r = new StreamReader(zip.GetEntry("licenses/" + name).Open()))
                                          return r.ReadToEnd();
                                  })
                                  .Concat(new[] { Files.Utf8.GetString(Release.Resource("fonts-OFL.txt")) })
                                  .Select(Reflow)
                                  .ToArray();
            }
            var doc = new TextBox { IsReadOnly = true, Style = Look("K.Field"), TextWrapping = TextWrapping.Wrap,
                                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Text = notices[0],
                                    FontSize = 13, Height = 236, VerticalContentAlignment = VerticalAlignment.Top,
                                    Padding = new Thickness(12, 10, 4, 10), Foreground = K.Muted };
            AutomationProperties.SetName(doc, "Licence text");
            var tabs = Bar();
            var names = new[] { "Kerosene", "ViceHook", "Third parties", "SDL3", "ViceHook notice", "Fonts" };
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                var b = ButtonFor(names[i], () =>
                {
                    doc.Text = notices[n];
                    doc.ScrollToHome();
                    foreach (Button other in tabs.Children)
                        other.Tag = null;
                }, "K.Tab");
                b.Click += (s, e) => b.Tag = "on";
                if (i == 0)
                    b.Tag = "on";
                tabs.Children.Add(b);
            }
            Add(tabs, 0, 10);
            Add(doc, 0, 12);
            Choice("I accept these licences and will use Kerosene in offline story mode only.", accepted, v =>
            {
                accepted = v == true;
                Allow(accepted, "Accept the licences to continue.");
            });
            Next("Next", () =>
            {
                if (chosen)
                    ToOptions();
                else
                    Locations();
            }, Return);
            Allow(accepted, "Accept the licences to continue.");
        }

        // Licence files are wrapped at 80 columns. Join the lines of each paragraph so they wrap to the window.
        static string Reflow(string text)
        {
            text = text.Replace("\r\n", "\n");
            return System.Text.RegularExpressions.Regex.Replace(
                text, @"(?<=[^\n])\n(?=[^\n\s\-*#=|0-9(\[])", " ");
        }

        string Browse(string title)
        {
            return Picker.Folder(new WindowInteropHelper(this).Handle, title, "Choose folder");
        }

        // Match the version checks in Plan before asking for optional components.
        string Unavailable(Target t)
        {
            if (mode != Mode.Addons && mode != Mode.Remove && t.TooNew(source.Tag))
                return "Needs Kerosene " + t.Since + " or newer. Use Check for updates on the first page.";
            if (!t.Installed)
                return mode == Mode.Install ? null : "Kerosene isn't installed here yet.";
            if (mode == Mode.Addons || mode == Mode.Remove)
                return null;
            if (mode == Mode.Install && fromManage)
                return "Already has Kerosene. Use Update or Repair.";
            if (!Release.Valid(t.Version))
                return mode == Mode.Install ? null : "Unknown version. Check this copy before updating or repairing it.";
            int comparison = Release.Compare(t.Version, source.Tag);
            if (comparison > 0)
                return "Newer than the installer's " + source.Tag + ". Use Check for updates on the first page.";
            if (mode == Mode.Repair && comparison < 0)
                return "Older version. Update it to " + source.Tag + " instead.";
            if (mode == Mode.Update && comparison == 0 && !t.Elsewhere)
                return "Already up to date.";
            return null;
        }

        string Plans(Target t)
        {
            if (mode == Mode.Addons || mode == Mode.Remove)
                return "Kerosene " + t.Version;
            if (!t.Installed)
                return "New install";
            if (!Release.Valid(t.Version))
                return "Replace unknown version";
            int c = Release.Compare(t.Version, source.Tag);
            if (c == 0 && t.Elsewhere)
                return "Move to Darner's own folder";
            return c < 0 ? t.Version + " to " + source.Tag : "Repair " + t.Version;
        }

        void AddTarget(string folder)
        {
            if (folder == null)
                return;
            folder = folder.Trim().Trim('"');
            Files.Require(folder.Length != 0, "Paste a folder path or choose Browse.");
            var all = discovery.All(folder);
            Files.Require(all.Count != 0,
                          "There's no supported emulator in that folder. Choose the folder you start the game from.");
            var ready = all.Where(t => Unavailable(t) == null).ToList();
            Files.Require(ready.Count != 0, Unavailable(all[0]));
            manualFolders.Add(Files.Full(folder));
            pendingPath = "";
            Predicate<Target> again = x => Discovery.Known(all, x);
            selected.RemoveAll(again);
            targets.RemoveAll(again);
            targets.InsertRange(0, all);
            // One emulator was picked by its folder. A whole launcher only fills the list.
            if (all.Count == 1)
                selected.Add(all[0]);
            Locations();
        }

        List<Target> IncludeManualFolders(List<Target> found)
        {
            foreach (var folder in manualFolders)
            {
                try
                {
                    foreach (var item in discovery.All(folder))
                        if (!Discovery.Known(found, item))
                            found.Add(item);
                }
                catch (InvalidDataException) { /* Never reuse an invalid path. */ }
                catch (IOException) { /* A disconnected drive can be searched again later. */ }
                catch (UnauthorizedAccessException) { /* Do not reuse an inaccessible selection. */ }
            }
            return found;
        }

        void RefreshTargets(List<Target> found, bool repeat)
        {
            var keep = new HashSet<string>(selected.Select(t => t.Mods), Files.CI);
            targets = found;
            selected.Clear();
            if (repeat)
            {
                selected.AddRange(found.Where(t => keep.Contains(t.Mods) && Unavailable(t) == null));
                Locations();
                if (selected.Count < keep.Count)
                    Note("An emulator you selected has changed or is gone. Check your choices.", K.Warn, 12);
            }
            else
                Welcome();
        }

        // The latest release, looked up while the emulators are. A slow or missing connection never holds the installer
        // up for long: it goes on with the release built in, and the first page says so.
        async Task UseLatest(Task<Release> lookup)
        {
            bool answered = await Task.WhenAny(lookup, Task.Delay(LookupWait)) == lookup;
            online = answered && lookup.Status == TaskStatus.RanToCompletion;
            if (online == true)
            {
                source = lookup.Result;
                SetupLog.Write("release.latest version=" + source.Tag);
            }
            else if (answered && lookup.Exception != null)
                SetupLog.Failure("release.latest", lookup.Exception.InnerException);
            else
                SetupLog.Write("release.latest timeout");
        }

        async Task Scan(bool repeat, bool opening = false)
        {
            Working("Looking for emulators", "Checking saved launcher locations and common folders on this PC" +
                                                 (opening ? ", and GitHub for the latest Kerosene." : "."),
                    repeat ? 2 : 0);
            try
            {
                var lookup = opening ? Task.Run(() => Release.Latest()) : null;
                var found = await Task.Run(() => IncludeManualFolders(discovery.Find()));
                if (lookup != null)
                    await UseLatest(lookup);
                RefreshTargets(found, repeat);
            }
            catch (Exception e)
            {
                if (repeat)
                    Locations();
                else
                    Welcome();
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        void Locations()
        {
            string title = mode == Mode.Remove   ? "Choose copies to remove"
                           : mode == Mode.Update ? "Choose copies to update"
                           : mode == Mode.Repair ? "Choose copies to repair"
                                                 : "Choose emulators";
            string info = mode == Mode.Addons   ? "Pick the copies of Kerosene to add to. Kerosene, ViceHook and your settings stay as they are."
                          : mode == Mode.Remove ? "The installer removes Kerosene and keeps your settings, saves, addons and themes."
                          : mode == Mode.Update ? "Older copies move to " + source.Tag + ". Your settings, saves, addons and themes stay."
                          : mode == Mode.Repair ? "The installer puts back Kerosene's files that are missing or were changed. Your settings stay."
                                                : "Pick where Kerosene goes. Close the game first. Nothing is written until you've reviewed the changes.";
            Begin(2, title, info);
            var available = targets.Where(x => Unavailable(x) == null).ToList();
            foreach (var item in available)
            {
                var g = Columns(0, -1);
                var name = Strong(item.Name, 15);
                Put(g, name);
                var plans = Small(Plans(item), item.Installed ? K.Muted : K.Good);
                plans.VerticalAlignment = VerticalAlignment.Center;
                plans.TextWrapping = TextWrapping.NoWrap;
                Put(g, plans, 1);
                var copy = new StackPanel();
                copy.Children.Add(g);
                var place = Mono(Middle(item.Mods, 64));
                place.ToolTip = item.Mods;
                copy.Children.Add(place);
                if (item.Spare)
                    copy.Children.Add(Small("Not the one your launcher starts", K.Text));
                var box = new CheckBox { Content = copy, IsChecked = selected.Contains(item), Style = Look("K.Select") };
                Toggled(box, () =>
                {
                    if (box.IsChecked == true && !selected.Contains(item))
                        selected.Add(item);
                    else if (box.IsChecked != true)
                        selected.Remove(item);
                    Allow(selected.Count > 0, "Select at least one emulator.");
                });
                AutomationProperties.SetName(box, item.Name + ", " + Plans(item) + ", " + item.Mods);
                Add(box, 0, 2);
            }
            var skipped = targets.Where(x => (x.Installed || mode == Mode.Install) && Unavailable(x) != null).ToList();
            if (available.Count == 0)
            {
                Note(skipped.Count > 0 ? "None of the copies the installer found fit this task. Add another folder or go back."
                     : mode == Mode.Install ? "The installer didn't find an emulator. Add the folder you start the game from."
                                            : "The installer didn't find a copy of Kerosene. Add an emulator's folder, or install Kerosene first.",
                     K.Warn, 0);
                if (mode != Mode.Install && skipped.Count == 0)
                    Add(ButtonFor("Install Kerosene instead", () => Start(Mode.Install), "K.Button"), 4, 8);
            }
            if (skipped.Count > 0)
            {
                Section("Not available for this task", available.Count > 0 ? 18 : 10);
                foreach (var item in skipped)
                {
                    var s = new StackPanel { Opacity = 0.8 };
                    s.Children.Add(Strong(item.Installed ? item.Name + "  " + item.Version : item.Name, 14, K.Muted));
                    s.Children.Add(Small(Unavailable(item), K.Faint));
                    Add(s, 0, 8);
                }
            }
            Section("Add a folder", 18);
            var manual = new TextBox { Text = pendingPath, Style = Look("K.Field"),
                                       Tag = "Paste an emulator's folder, or its .exe" };
            AutomationProperties.SetName(manual, "Emulator folder or executable path");
            manual.TextChanged += (s, e) => pendingPath = manual.Text;
            var line = Columns(0, -1, -1);
            Put(line, manual);
            var use = ButtonFor("Add", () => AddTarget(manual.Text));
            Put(line, use, 1);
            Put(line, ButtonFor("Browse…", () => AddTarget(Browse("Choose the folder you start the game from"))), 2);
            manual.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    use.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
            Add(line, 0, 4);
            var again = new Button { Content = "Search this PC again", Style = Look("K.Link"),
                                     HorizontalAlignment = HorizontalAlignment.Left };
            again.Click += async (s, e) => await Scan(true);
            Add(again, 2, 0);
            Next("Next", () =>
            {
                if (mode == Mode.Remove)
                    Review();
                else
                    ToOptions();
            }, () =>
            {
                if (mode == Mode.Remove || mode == Mode.Addons)
                    Return();
                else
                    Terms();
            });
            Allow(selected.Count > 0, "Select at least one emulator.");
        }

        // On to the options, with the update choices read from the emulators picked (again if they changed).
        void ToOptions()
        {
            var paths = selected.Select(x => x.Mods).ToList();
            bool changed = mode != Mode.Addons && !optionTargets.SetEquals(paths);
            bool settingsChanged = !changed && mode != Mode.Addons &&
                                   selected.Any(x => !optionSettings.ContainsKey(x.Mods) ||
                                                     !Files.CI.Equals(optionSettings[x.Mods], Files.Digest(x.Settings)));
            bool recheck = changed && optionTargets.Count > 0 || settingsChanged;
            if (changed || settingsChanged)
            {
                updates = Common(false);
                autoAddons = Common(true);
                savedConsent = wsConsent = Common("workshop_consent", false);
                wsCheckStart = Common("workshop_check_start", true);
                wsAutoThemes = Common("workshop_auto_themes", true);
                optionTargets.Clear();
                optionTargets.UnionWith(paths);
                optionSettings.Clear();
                foreach (var item in selected)
                    optionSettings[item.Mods] = Files.Digest(item.Settings);
            }
            Options();
            if (recheck)
                Note(settingsChanged ? "An emulator's settings changed outside the installer. Check the update choices again."
                                     : "You changed the emulators, so check the update choices for them.",
                     K.Warn, 12);
        }

        bool? Common(bool addon)
        {
            var flags = selected.Select(t => Plan.CheckEnabled(t, addon)).Distinct().ToList();
            return flags.Count == 1 ? (bool?)flags[0] : null;
        }

        bool? Common(string key, bool fallback)
        {
            var flags = selected.Select(t => Plan.ReadOption(t, key, fallback)).Distinct().ToList();
            return flags.Count == 1 ? (bool?)flags[0] : null;
        }

        // What the switches change: only what the player can change. A switch that's off because another one is keeps
        // each copy's own value (as Setup 0.1.5 does).
        void ApplySwitches()
        {
            ws.Consent = wsConsent == savedConsent ? null : wsConsent;
            ws.CheckStart = wsConsent == true ? wsCheckStart : null;
            ws.AutoThemes = wsConsent == true && wsCheckStart == true ? wsAutoThemes : null;
        }
        bool? AddonUpdates()
        {
            return mode == Mode.Addons || wsConsent == true && wsCheckStart == true ? autoAddons : null;
        }

        static IEnumerable<string> Nearby()
        {
            var found = new List<string>();
            foreach (var name in new[] { "Addons", "Themes" })
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
                if (!Directory.Exists(dir))
                    continue;
                Files.NoLinks(dir);
                found.AddRange(Directory.EnumerateFileSystemEntries(dir)
                                   .Where(s => Directory.Exists(s) ||
                                               new[] { ".asi", ".ini", ".zip" }.Contains(Path.GetExtension(s).ToLowerInvariant()))
                                   .Take(33));
            }
            return found;
        }

        void Import(IEnumerable<string> paths)
        {
            var next = new List<Addon>(plugins);
            var nextLooks = new List<Theme>(looks);
            foreach (var path in paths)
            {
                if (path == null || next.Any(p => Files.CI.Equals(p.Source, path)) ||
                    nextLooks.Any(p => Files.CI.Equals(p.Source, path)))
                    continue;
                var item = Dropped.Open(path);
                if (item is Addon)
                {
                    next.Add((Addon)item);
                    Addon.Validate(next);
                }
                else
                {
                    nextLooks.Add((Theme)item);
                    Theme.Validate(nextLooks);
                }
            }
            plugins.Clear();
            plugins.AddRange(next);
            looks.Clear();
            looks.AddRange(nextLooks);
            Options();
        }

        void Options()
        {
            bool solo = mode == Mode.Addons;
            onWorkshop = false;
            Begin(3, solo ? "Addons and themes" : "Addons, themes and updates",
                  solo ? "Pick from the Workshop or add your own. The installer checks every file before it writes anything."
                       : "All optional. Pick from the Workshop or add your own, and choose how Kerosene keeps itself up to date.");
            WorkshopSection();
            // Your own files: second, and quieter. A slim strip you can drop onto, with the ways to add beside it.
            Section("Your own", 20);
            var zone = new Grid { AllowDrop = true, Background = Brushes.Transparent };
            var dash = new Rectangle { Stroke = K.Line, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 },
                                       SnapsToDevicePixels = true };
            zone.Children.Add(dash);
            var inside = Columns(-1, 0, -1);
            inside.Margin = new Thickness(16, 8, 10, 8);
            var mark = Mark(Glyph.Upload, 16, K.Muted);
            mark.Margin = new Thickness(0, 0, 12, 0);
            Put(inside, mark);
            var copy = Small("Drop files or folders here", K.Muted);
            zone.ToolTip = "Folders, ZIPs, .asi plugins or theme .ini files";
            copy.VerticalAlignment = VerticalAlignment.Center;
            copy.TextTrimming = TextTrimming.CharacterEllipsis;
            copy.TextWrapping = TextWrapping.NoWrap;
            Put(inside, copy, 1);
            var row = Bar();
            row.Margin = new Thickness(12, 0, 0, 0);
            row.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(ButtonFor("Add files…", () =>
            {
                var picker = new Microsoft.Win32.OpenFileDialog {
                    Multiselect = true, Title = "Choose addons or themes",
                    Filter = "Addons and themes (*.zip, *.asi, *.ini)|*.zip;*.asi;*.ini" };
                if (picker.ShowDialog(this) == true)
                    Import(picker.FileNames);
            }));
            row.Children.Add(ButtonFor("Add folder…", () => Import(new[] { Browse("Choose an addon or theme folder") })));
            row.Children.Add(ButtonFor("Find nearby", () =>
            {
                var found = Nearby().ToList();
                Files.Require(found.Count > 0, "Nothing found. Put addons or themes in an Addons or Themes folder in\n" +
                                                   AppDomain.CurrentDomain.BaseDirectory);
                Import(found);
            }, "K.Quiet"));
            ((Button)row.Children[2]).ToolTip = "Adds what's in the Addons and Themes folders beside the installer";
            foreach (Button b in row.Children)
            {
                b.Style = Look("K.Quiet");
                b.Height = 32;
                b.FontSize = 13;
                b.Padding = new Thickness(10, 0, 10, 0);
            }
            Put(inside, row, 2);
            zone.Children.Add(inside);
            zone.DragEnter += (s, e) => dash.Stroke = K.Accent;
            zone.DragLeave += (s, e) => dash.Stroke = K.Line;
            zone.Drop += (s, e) =>
            {
                dash.Stroke = K.Line;
                try
                {
                    if (e.Data.GetDataPresent(DataFormats.FileDrop))
                        Import((string[])e.Data.GetData(DataFormats.FileDrop));
                }
                catch (Exception ex)
                {
                    Error(ex);
                }
            };
            Add(zone, 4, 6);
            foreach (var plugin in plugins)
                Item(plugin.Name, "Addon, " + Plural(plugin.Data.Count, "file"), plugin.Source, null, () =>
                {
                    plugins.Remove(plugin);
                    Options();
                });
            foreach (var theme in looks)
            {
                var t = theme;
                Item(t.Name, "Theme, " + Plural(t.Data.Count, "file"), t.Source, t, () =>
                {
                    looks.Remove(t);
                    if (wear == t)
                        wear = null;
                    Options();
                });
            }
            if (!solo)
            {
                Section("Updates", 20);
                Choice("Check for Kerosene updates", updates, v => updates = v, !updates.HasValue, "K.Toggle",
                       "Kerosene tells you in game when there's a new version. You choose when to install.");
                Section("The Workshop in the menu", 18);
                if (!wsSwitchesOpen)
                {
                    // Optional, so folded: what it is now, and a way to change it.
                    var line = Columns(0, -1);
                    Put(line, Body(SwitchSummary(), K.Muted, 13.5));
                    var change = new Button { Content = "Change", Style = Look("K.Link"), Margin = new Thickness(16, 0, 0, 0),
                                              VerticalAlignment = VerticalAlignment.Top };
                    change.Click += (s, e) =>
                    {
                        wsSwitchesOpen = true;
                        Options();
                    };
                    AutomationProperties.SetName(change, "Change the menu's Workshop settings");
                    Put(line, change, 1);
                    Add(line, 0, 4);
                }
                else
                    Switches();
                if (!updates.HasValue || wsSwitchesOpen && (!autoAddons.HasValue || !wsConsent.HasValue ||
                                                             !wsCheckStart.HasValue || !wsAutoThemes.HasValue))
                    Note("A dash means your emulators are set differently. Leave it, and each one keeps its own setting.",
                         null, 6);
            }
            Next("Next", Review, Locations);
            Allow(!solo || plugins.Count + looks.Count + ws.Install.Count + ws.Remove.Count != 0,
                  "Add an addon or a theme to continue.");
        }

        string SwitchSummary()
        {
            if (!wsConsent.HasValue)
                return "Set differently on these emulators.";
            if (wsConsent == false)
                return "Off. The menu's Workshop doesn't go online until it's turned on.";
            if (wsCheckStart != true)
                return "On. It doesn't look for updates when the game starts.";
            var auto = new List<string>();
            if (wsAutoThemes == true)
                auto.Add("themes");
            if (autoAddons == true)
                auto.Add("addons");
            return "On. It looks for updates when the game starts" +
                   (auto.Count == 0 ? " and waits for you to install them." : " and updates " + String.Join(" and ", auto) + " by itself.");
        }

        void Switches()
        {
                CheckBox start = null, themes = null, addonsBox = null;
                Action follow = () =>
                {
                    start.IsEnabled = wsConsent == true;
                    themes.IsEnabled = addonsBox.IsEnabled = wsConsent == true && wsCheckStart == true;
                };
                Choice("Turn on the Workshop", wsConsent, v =>
                {
                    wsConsent = v;
                    follow();
                }, !wsConsent.HasValue, "K.Toggle",
                       "Lets the menu browse, install and update themes and addons from kerosene.gg. Off, it doesn't go online for them.");
                start = Choice("Look for updates when the game starts", wsCheckStart, v =>
                {
                    wsCheckStart = v;
                    follow();
                }, !wsCheckStart.HasValue, "K.Toggle", "One small request a few seconds after the game starts.");
                themes = Choice("Update themes automatically", wsAutoThemes, v => wsAutoThemes = v, !wsAutoThemes.HasValue,
                                "K.Toggle", "New versions of Workshop themes install themselves.");
                addonsBox = Choice("Update addons automatically", autoAddons, v => autoAddons = v, !autoAddons.HasValue,
                                   "K.Toggle", "Addons are programs, so they wait for you unless this is on. Addons added from files aren't affected.");
                follow();
        }

        // A row for an addon or theme on the list: what it is, where it came from, and a way to take it off.
        void Item(string name, string what, string from, Theme theme, Action remove)
        {
            var g = Columns(0, -1, -1);
            var copy = new StackPanel();
            var title = Columns(-1, 0);
            Put(title, Strong(name, 14.5));
            var kind = Small(what, K.Faint);
            kind.Margin = new Thickness(10, 1, 0, 0);
            Put(title, kind, 1);
            copy.Children.Add(title);
            copy.Children.Add(Mono(from));
            Put(g, copy);
            if (theme != null)
            {
                var use = new CheckBox { Content = Small("Start in this theme", K.Text), IsChecked = wear == theme,
                                         Style = Look("K.Check"), VerticalAlignment = VerticalAlignment.Center,
                                         Margin = new Thickness(16, 0, 8, 0) };
                Toggled(use, () =>
                {
                    wear = use.IsChecked == true ? theme : null;
                    if (wear != null)
                        ws.Wear = ws.WearName = null;
                    // Rebuild after the toggle has finished, so the one ticked box stays the only one.
                    Dispatcher.BeginInvoke(new Action(Options));
                });
                AutomationProperties.SetName(use, "Start Kerosene in the theme " + name);
                Put(g, use, 1);
            }
            var x = ButtonFor(Glyph.Remove, remove, "K.Caption");
            x.Height = 32;
            x.Width = 36;
            x.ToolTip = "Remove from the list";
            AutomationProperties.SetName(x, "Remove " + name + " from the list");
            Put(g, x, 2);
            Add(new Border { Background = K.Raised, Padding = new Thickness(16, 10, 8, 10), Child = g }, 0, 2);
        }

        void Working(string headline, string message, int step = 0)
        {
            busy = true;
            Begin(step, headline, message, true);
            Add(new ProgressBar { IsIndeterminate = true, Style = Look("K.Progress") }, 8);
        }

        void Stop()
        {
            var pending = cancellation;
            if (pending == null)
            {
                closeWhenIdle = true;
                buttons.Children.Clear();
                buttons.Children.Add(Small("Closing when this check finishes…"));
                return;
            }
            if (pending.IsCancellationRequested)
                return;
            if (testing)
            {
                pending.Cancel();
                return;
            }
            Dialog("Stop and roll back?", "The installer puts back every file it has changed so far, so nothing is left half done.",
                   "Stop and roll back", () =>
                   {
                       if (cancellation == pending)
                           pending.Cancel();
                   }, "Keep going");
        }

        void Revise()
        {
            if (mode == Mode.Remove)
                Locations();
            else
                Options();
        }

        // The latest release couldn't be downloaded, or isn't one this installer can check. The one built in still works,
        // when it's new enough for the copies picked.
        void Unusable(Exception e)
        {
            var latest = source;
            source = new Release();
            bool fits = selected.All(t => Unavailable(t) == null);
            source = latest;
            string text = "Kerosene " + latest.Tag + " couldn't be downloaded and checked. Nothing was changed.\n" + e.Message;
            if (!fits)
                Dialog("Can't get the latest", text, "Close", null);
            else
                Dialog("Can't get the latest", text + "\n\nKerosene " + Release.Bundled + " is built in and ready to use instead.",
                       "Use " + Release.Bundled, () =>
                       {
                           source = new Release();
                           online = null;
                           Revise();
                       }, "Not now");
        }

        async void Review()
        {
            Working("Checking files", "Reading the packages and the files they'd replace. Nothing is written yet.", 4);
            try
            {
                if (mode != Mode.Addons && mode != Mode.Remove && source.Tag != Release.Bundled)
                {
                    lead.Text = "Downloading Kerosene " + source.Tag + " from GitHub and checking it. Nothing is written yet.";
                    var from = source;
                    var families = selected.Select(t => t.Family).Distinct().ToList();
                    Exception problem = null;
                    try
                    {
                        await Task.Run(() => families.ForEach(f => from.Payload(f)));
                    }
                    catch (Exception e)
                    {
                        problem = e;
                    }
                    if (problem != null)
                    {
                        SetupLog.Failure("release.download", problem);
                        Revise();
                        Unusable(problem);
                        return;
                    }
                    lead.Text = "Reading the packages and the files they'd replace. Nothing is written yet.";
                }
                if (ws.Install.Count > 0)
                {
                    // The list again, signed and newer or the same: a pick that changed or was revoked since is caught here.
                    var copies = selected.ToList();
                    var fresh = await Task.Run(() => Workshop.Load(discovery.Home, copies));
                    Workshop.Recheck(ws, fresh);
                    catalog = fresh;
                    await Task.Run(() => DownloadWorkshop(m => Dispatcher.BeginInvoke(new Action(() => lead.Text = "Downloading " + m + "…"))));
                }
                ApplySwitches();
                SetupLog.Write("review.start mode=" + mode + " targets=" + selected.Count + " addons=" + plugins.Count +
                               " themes=" + looks.Count + " workshop=" + ws.Install.Count + " remove=" + ws.Remove.Count);
                var addonUpdates = AddonUpdates();
                plan = await Task.Run(() => new Plan(discovery.Home, source, mode, selected, plugins, updates, addonUpdates,
                                                     looks.ToList(), wear, ws));
                SetupLog.Write("review.ready changes=" + plan.Batch.Changes.Count + " warnings=" + plan.Batch.Warnings.Count);
                Summary();
            }
            catch (Exception e)
            {
                Revise();
                Error(e);
            }
            finally
            {
                busy = false;
                if (closeWhenIdle)
                    Close();
            }
        }

        static string Flag(bool? f)
        {
            return f == null ? "unchanged" : f.Value ? "on" : "off";
        }

        // In the Install task a copy that has Kerosene is updated or repaired: name what actually happens.
        string Verb()
        {
            if (mode == Mode.Remove)
                return "Uninstall";
            if (mode == Mode.Addons)
                return "Add to Kerosene";
            if (mode != Mode.Install || plan == null)
                return mode.ToString();
            var kinds = plan.Targets.Select(t => !t.Installed || t.Elsewhere || !Release.Valid(t.Version) ? "Install"
                                                 : Release.Compare(t.Version, source.Tag) == 0 ? "Repair"
                                                                                               : "Update")
                            .Distinct().ToList();
            return kinds.Count == 1 ? kinds[0] : "Apply changes";
        }

        void Summary()
        {
            var batch = plan.Batch;
            int n = batch.Changes.Count, where = plan.Targets.Count;
            Begin(4, mode == Mode.Addons ? "Ready to add" : "Ready to " + Verb().ToLowerInvariant(),
                  n == 0 ? "Everything already matches, so there's nothing to change."
                  : mode == Mode.Remove ? "The installer will remove " + Plural(n, "file") + " from " + Plural(where, "emulator") +
                                              ", backing each one up first. Settings, addons and themes stay."
                  : mode == Mode.Addons ? "The installer will add " + Plural(n, "file") + " to " + Plural(where, "emulator") +
                                              ". Kerosene and your settings stay as they are."
                                        : "The installer will write " + Plural(n, "file") + " to " + Plural(where, "emulator") +
                                              " and back up any file it replaces.");
            foreach (var t in plan.Targets)
            {
                var g = Columns(0, -1);
                Put(g, Strong(t.Name, 15));
                string what = mode == Mode.Addons   ? "Keep " + t.Version
                              : mode == Mode.Remove ? "Remove " + t.Version
                              : !t.Installed || t.Elsewhere ? "Install " + source.Tag
                              : Release.Valid(t.Version) && Release.Compare(t.Version, source.Tag) == 0
                                                    ? "Repair " + t.Version
                                                    : "Update " + t.Version + " to " + source.Tag;
                var w = Small(what, K.Text);
                w.VerticalAlignment = VerticalAlignment.Center;
                Put(g, w, 1);
                var s = new StackPanel();
                s.Children.Add(g);
                s.Children.Add(Mono(t.Mods));
                if (t.Loader != null && mode != Mode.Addons && mode != Mode.Remove)
                    s.Children.Add(Mono("Loader  " + t.Loader));
                if (mode != Mode.Remove && mode != Mode.Addons)
                {
                    var o = Small("With ViceHook. Update checks " + Flag(updates) + ". Workshop in the menu " +
                                  (wsConsent == null ? "unchanged" : wsConsent.Value ? "on" : "off") +
                                  ", automatic addon updates " + Flag(AddonUpdates()) + ".");
                    o.Margin = new Thickness(0, 6, 0, 0);
                    s.Children.Add(o);
                }
                Add(new Border { Background = K.Raised, Padding = new Thickness(16, 12, 16, 12), Child = s }, 0, 2);
            }
            var details = new List<string>();
            if (plugins.Count + looks.Count + ws.Install.Count + ws.Remove.Count > 0)
            {
                Section("Addons and themes", 16);
                foreach (var it in ws.Install)
                {
                    var r = Columns(0, -1);
                    Put(r, Strong(it.Name, 14));
                    var h = Small("Workshop " + it.Type + " " + it.Version +
                                  (ws.Wear != null && ws.Wear.StartsWith("ws:" + it.Id + "/") ? ", and Kerosene starts in " + ws.WearName : ""),
                                  K.Muted);
                    h.Margin = new Thickness(12, 0, 0, 0);
                    Put(r, h, 1);
                    Add(r, 0, 4);
                    details.Add(it.Name + " (Workshop " + it.Type + " " + it.Version + ")  " + it.Page + "\n");
                }
                foreach (var id in ws.Remove)
                {
                    var it = catalog == null ? null : catalog.Find(id);
                    var r = Columns(0, -1);
                    Put(r, Strong(it != null ? it.Name : id, 14));
                    var h = Small("Remove from Kerosene", K.Warn);
                    h.Margin = new Thickness(12, 0, 0, 0);
                    Put(r, h, 1);
                    Add(r, 0, 4);
                }
                foreach (var plugin in plugins)
                {
                    var r = Columns(0, -1);
                    Put(r, Strong(plugin.Name, 14));
                    var h = Mono("SHA-256 " + plugin.Digest.Substring(0, 16) + "…");
                    h.ToolTip = plugin.Digest;
                    h.Margin = new Thickness(12, 0, 0, 0);
                    Put(r, h, 1);
                    Add(r, 0, 4);
                    details.Add(plugin.Name + " (addon)  " + plugin.Source + "\n  SHA-256 " + plugin.Digest + "\n");
                }
                foreach (var theme in looks)
                {
                    var r = Columns(0, -1);
                    Put(r, Strong(theme.Name, 14));
                    var h = Small(theme == wear ? "Theme, and Kerosene starts in it" : "Theme", K.Muted);
                    h.Margin = new Thickness(12, 0, 0, 0);
                    Put(r, h, 1);
                    Add(r, 0, 4);
                    details.Add(theme.Name + " (theme)  " + theme.Source + "\n");
                }
            }
            foreach (string s in batch.Notes.Distinct())
                Note(s, null, 6);
            foreach (string s in batch.Warnings.Distinct())
                Note(s, K.Warn, 6);
            details.AddRange(batch.Changes.Select(c => (c.After == null    ? "Remove   "
                                                        : c.Before == null ? "Add      "
                                                                           : "Replace  ") + c.Path));
            if (n > 0 || details.Count > 0)
            {
                var all = new Button { Content = "See all " + Plural(n, "file change"), Style = Look("K.Link"),
                                       HorizontalAlignment = HorizontalAlignment.Left };
                all.Click += (s, e) =>
                {
                    var list = new TextBox { Text = String.Join("\r\n", details), IsReadOnly = true, Style = Look("K.Field"),
                                             FontFamily = K.Mono, FontSize = 11.5, Height = 330, TextWrapping = TextWrapping.Wrap,
                                             VerticalContentAlignment = VerticalAlignment.Top, Foreground = K.Muted,
                                             Padding = new Thickness(10, 8, 4, 8),
                                             VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                             HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
                    AutomationProperties.SetName(list, "Planned file changes and addon fingerprints");
                    Dialog("File changes", list, "Close", null, null, null, true);
                };
                Add(all, 6, 6);
            }
            bool trust = plugins.Count == 0 && !ws.Install.Any(i => i.IsAddon), agree = batch.Warnings.Count == 0,
                 remove = mode != Mode.Remove;
            int boxes = (trust ? 0 : 1) + (agree ? 0 : 1) + (remove ? 0 : 1);
            Action allow = () => Allow(trust && agree && remove,
                                       boxes == 1 ? "Tick the box above to continue." : "Tick the boxes above to continue.");
            if (!trust)
                Choice("I trust these addons. They run as programs inside the game, with my Windows account's access.",
                       false, v =>
                       {
                           trust = v == true;
                           allow();
                       });
            if (!agree)
                Choice("Replace the files in the warnings above. The installer keeps a backup.", false, v =>
                {
                    agree = v == true;
                    allow();
                });
            if (!remove)
                Choice("Remove Kerosene from " + (where == 1 ? "this emulator" : "these emulators") + ".", false, v =>
                {
                    remove = v == true;
                    allow();
                });
            Next(n == 0 ? "Continue" : Verb(), Commit, Revise);
            allow();
        }

        async void Commit()
        {
            if (busy)
                return;
            busy = true;
            string verb = Verb();
            Begin(5, verb == "Uninstall"         ? "Uninstalling"
                     : verb == "Add to Kerosene" ? "Adding to Kerosene"
                     : verb == "Update"          ? "Updating"
                     : verb == "Repair"          ? "Repairing"
                     : verb == "Apply changes"   ? "Applying changes"
                                                 : "Installing",
                  "Keep the game closed. If you cancel, the installer puts every file back.");
            var line = Columns(0, -1);
            var status = Strong("Getting ready…", 14);
            Put(line, status);
            var pct = Small("0%", K.Muted);
            Put(line, pct, 1);
            Add(line, 4, 8);
            var progress = new ProgressBar { Style = Look("K.Progress"), Maximum = 100 };
            Add(progress, 0, 14);
            var stages = new[] { "Back up the files it replaces", "Write and check each file", "Save a list of what changed" };
            var marks = new List<TextBlock>();
            foreach (var s in stages)
            {
                var r = Columns(28, 0);
                var m = Mark(Glyph.Chevron, 11, K.Faint);
                marks.Add(m);
                Put(r, m);
                Put(r, Body(s, K.Muted, 13.5), 1);
                Add(r, 0, 6);
            }
            var file = Mono("");
            Add(file, 6, 0);
            cancellation = new CancellationTokenSource();
            SetupLog.Write("install.start mode=" + mode + " changes=" + plan.Batch.Changes.Count);
            buttons.Children.Add(ButtonFor("Cancel and roll back", Stop));
            Action<int> stage = p =>
            {
                int at = p < 25 ? 0 : p < 100 ? 1 : 3;
                for (int i = 0; i < marks.Count; i++)
                {
                    marks[i].Text = i < at ? Glyph.Check : Glyph.Chevron;
                    marks[i].Foreground = i < at ? K.Good : i == at ? K.Accent : K.Faint;
                }
            };
            stage(0);
            try
            {
                await Task.Run(() =>
                {
                    foreach (var t in plan.Targets)
                        t.CheckClosed();
                    plan.Batch.Commit((p, m) => Dispatcher.Invoke(new Action(() =>
                    {
                        progress.Value = p;
                        pct.Text = p + "%";
                        status.Text = p < 25 ? "Backing up files…" : p < 100 ? "Writing files…" : "Finishing…";
                        file.Text = m;
                        stage(p);
                    })), cancellation.Token);
                });
            }
            catch (Exception e)
            {
                SetupLog.Failure("install", e);
                Revise();
                if (!testing && e is OperationCanceledException)
                    Dialog("Nothing changed", "The installer stopped before writing any files.", "Close", null);
                else if (!testing && e is IOException && e.InnerException is OperationCanceledException)
                    Dialog("Rolled back", e.Message, "Close", null, null, null, true);
                else
                    Error(e);
                return;
            }
            finally
            {
                busy = false;
                cancellation.Dispose();
                cancellation = null;
            }
            Done();
        }

        void Done()
        {
            SetupLog.Write("install.done mode=" + mode + " changes=" + plan.Batch.Changes.Count + " verified=true");
            bool removed = mode == Mode.Remove;
            string verb = Verb();
            Begin(5, removed ? "Kerosene is removed"
                     : mode == Mode.Addons ? "Added to Kerosene"
                     : verb == "Update"    ? "Kerosene is up to date"
                     : verb == "Repair"    ? "Kerosene is repaired"
                                           : "Kerosene is ready",
                  removed ? "Your settings, saves, addons and themes are still in each mods folder."
                  : mode == Mode.Addons ? "Start the game, or press Insert in game to reload plugins. New addons are under Addons in the menu."
                                        : "Start the game as usual. In story mode, press the key beside your emulator to open the menu.");
            foreach (var t in plan.Targets)
            {
                var g = Columns(28, 0, -1, -1);
                var tick = Mark(Glyph.Check, 13, K.Good);
                tick.VerticalAlignment = VerticalAlignment.Top;
                tick.Margin = new Thickness(0, 3, 0, 0);
                Put(g, tick);
                var s = new StackPanel();
                s.Children.Add(Strong(t.Name, 15));
                s.Children.Add(Mono(t.Mods));
                Put(g, s, 1);
                if (!removed)
                {
                    var key = Keycap(t.Key);
                    key.Margin = new Thickness(16, 0, 12, 0);
                    AutomationProperties.SetName(key, "Menu key " + t.Key);
                    Put(g, key, 2);
                }
                string folder = t.Mods;
                var open = new Button { Content = "Open folder", Style = Look("K.Link"), VerticalAlignment = VerticalAlignment.Center,
                                        Margin = new Thickness(8, 0, 0, 0) };
                open.Click += (o, e) => Open(folder);
                AutomationProperties.SetName(open, "Open the mods folder of " + t.Name);
                Put(g, open, 3);
                Add(new Border { Background = K.Raised, Padding = new Thickness(16, 12, 16, 12), Child = g }, 0, 2);
            }
            if (!removed && mode != Mode.Addons)
            {
                var pad = new WrapPanel { Margin = new Thickness(0, 14, 0, 4) };
                Action<string> words = w =>
                {
                    var b = Body(w, K.Muted, 13.5);
                    b.VerticalAlignment = VerticalAlignment.Center;
                    b.Margin = new Thickness(0, 0, 6, 0);
                    pad.Children.Add(b);
                };
                words("On a controller, press");
                pad.Children.Add(Keycap("RB"));
                words("and");
                pad.Children.Add(Keycap("D-pad left"));
                words("together (Xbox), or");
                pad.Children.Add(Keycap("R1"));
                words("and");
                pad.Children.Add(Keycap("Left"));
                words("(PlayStation).");
                Add(pad, 10, 6);
            }
            if (wear != null || ws.Wear != null)
                Note("Kerosene starts in the theme " + (wear != null ? wear.Name : ws.WearName) +
                         ". Change it any time in Settings > Appearance.", K.Good, 8);
            if (ws.Install.Count > 0)
                Note("Workshop items are Workshop installs: Main Menu > Workshop keeps them up to date, and can remove them.",
                     null, 6);
            foreach (string note in plan.Batch.Notes.Distinct())
                Note(note, null, 6);
            if (plan.Batch.Changes.Count != 0)
            {
                string backup = plan.Batch.Backup;
                var b = new Button { Content = "Open backups and the list of changes", Style = Look("K.Link"),
                                     HorizontalAlignment = HorizontalAlignment.Left };
                b.Click += (o, e) => Open(backup);
                Add(b, 8, 0);
            }
            footLeft.Children.Add(ButtonFor("Your emulators", async () => await Scan(false), "K.Quiet"));
            primary = ButtonFor("Close", Close, "K.Primary");
            buttons.Children.Add(primary);
        }
    }
}
