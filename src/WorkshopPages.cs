using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KeroseneSetup
{
    // The Workshop inside the installer: kerosene.gg's checked themes and addons, browsed and picked here, then installed with
    // everything else on the Review page, as Workshop installs the menu's own Workshop keeps up to date.
    sealed partial class Wizard
    {
        WorkshopChanges ws = new WorkshopChanges();
        Catalog catalog;
        string catalogError;
        bool catalogLoading;
        string wsType = "theme", wsQuery = "";
        bool wsStaff;
        int wsSort;
        WrapPanel wsGrid;
        bool onWorkshop;
        readonly Dictionary<string, BitmapSource> pictures = new Dictionary<string, BitmapSource>();
        // A theme pack's looks, as the menu lists them: its top-level .ini files and their names.
        readonly Dictionary<string, List<KeyValuePair<string, string>>> looksOf =
            new Dictionary<string, List<KeyValuePair<string, string>>>();

        static readonly string[] Sorts = { "Popular", "Newest", "Name" };

        // Kerosene's version on a copy once this task is done: the Workshop's items are checked against it.
        string KeroseneAfter(Target t)
        {
            return mode == Mode.Addons ? t.Version : source.Tag;
        }

        Dictionary<Target, Dictionary<string, WorkshopRecord>> InstalledRecords()
        {
            return selected.ToDictionary(t => t, t => Workshop.Records(t));
        }

        // Its state across the selected copies, in words: "Installed", "Update available", or null.
        string StateOf(WorkshopItem it, Dictionary<Target, Dictionary<string, WorkshopRecord>> records)
        {
            if (ws.Install.Any(i => i.Id == it.Id))
                return "Added";
            if (ws.Remove.Contains(it.Id))
                return "Removing";
            var mine = records.Values.Where(r => r.ContainsKey(it.Id)).Select(r => r[it.Id]).ToList();
            if (mine.Count == 0)
                return null;
            if (mine.Any(r => Workshop.Compare(it.Version, r.Version) > 0))
                return "Update available";
            return mine.Count == records.Count ? "Installed" : "Installed in " + mine.Count + " of " + records.Count;
        }

        async void LoadCatalog()
        {
            if (catalogLoading)
                return;
            catalogLoading = true;
            catalogError = null;
            try
            {
                var copies = selected.ToList();
                catalog = await Task.Run(() => Workshop.Load(discovery.Home, copies));
                ws.Catalog = catalog;
                SetupLog.Write("workshop.list sequence=" + catalog.Sequence + " items=" + catalog.Items.Count);
            }
            catch (Exception e)
            {
                SetupLog.Failure("workshop.list", e);
                catalogError = e is System.Net.WebException || e is IOException && !(e is InvalidDataException)
                                   ? "The installer can't reach kerosene.gg right now. Check your connection and try again."
                                   : e.Message;
            }
            finally
            {
                catalogLoading = false;
            }
            if (onWorkshop)
                Browse();
            else if (catalog != null && !busy && primary != null && dismiss == null && StepText.Contains("Addons and themes"))
                Options();
        }

        // ---- The Workshop's front page -------------------------------------------------------------------------------
        void Browse()
        {
            onWorkshop = true;
            Begin(3, "Workshop",
                  "Themes and addons from kerosene.gg. The Kerosene team checks each release, and it's scanned for viruses, before it's listed here.");
            buttons.Children.Clear();
            footLeft.Children.Add(ButtonFor("Cancel", Close, "K.Quiet"));
            goBack = ButtonFor("Back", LeaveWorkshop);
            buttons.Children.Add(goBack);
            primary = ButtonFor("Done", LeaveWorkshop, "K.Primary");
            buttons.Children.Add(primary);
            if (catalog == null)
            {
                if (catalogError != null)
                {
                    Note(catalogError, K.Warn, 0);
                    Add(ButtonFor("Try again", () =>
                    {
                        catalogError = null;
                        Browse();
                    }), 6, 0);
                    return;
                }
                Add(Small("Getting the Workshop's list from kerosene.gg…"), 0, 4);
                Add(new ProgressBar { IsIndeterminate = true, Style = Look("K.Progress") }, 4);
                if (!testing)
                    LoadCatalog();
                return;
            }
            var bar = Columns(-1, 0, -1);
            var tabs = Bar();
            foreach (var type in new[] { "theme", "addon" })
            {
                string t = type;
                int count = catalog.Items.Count(i => i.Type == t);
                var tab = ButtonFor((t == "theme" ? "Themes " : "Addons ") + count, () =>
                {
                    wsType = t;
                    Browse();
                }, "K.Tab");
                if (wsType == t)
                    tab.Tag = "on";
                tabs.Children.Add(tab);
            }
            // The team's picks, from the signed list (Setup 0.1.5 has this filter too). Everything listed is checked by
            // the team already: kerosene.gg lists nothing else, so that needs no filter.
            var staff = ButtonFor("Staff picks", () =>
            {
                wsStaff = !wsStaff;
                Browse();
            }, "K.Tab");
            if (wsStaff)
                staff.Tag = "on";
            staff.Margin = new Thickness(14, 0, 22, 0);
            staff.ToolTip = "Only what the Kerosene team picked";
            tabs.Children.Add(staff);
            Put(bar, tabs);
            var sort = ButtonFor("Sort: " + Sorts[wsSort], () =>
            {
                wsSort = (wsSort + 1) % Sorts.Length;
                Browse();
            }, "K.Tab");
            sort.ToolTip = "Popular, newest or by name";
            Put(bar, sort, 2);
            Add(bar, 0, 8);
            var search = new TextBox { Text = wsQuery, Style = Look("K.Field"), Tag = "Search names, authors and tags" };
            AutomationProperties.SetName(search, "Search the Workshop");
            search.TextChanged += (s, e) =>
            {
                wsQuery = search.Text;
                Fill();
            };
            Add(search, 0, 12);
            wsGrid = new WrapPanel { Orientation = Orientation.Horizontal };
            Add(wsGrid, 0, 0);
            Fill();
        }

        void LeaveWorkshop()
        {
            onWorkshop = false;
            Options();
        }

        IEnumerable<WorkshopItem> Listed()
        {
            string q = wsQuery.Trim();
            var list = catalog.Items.Where(i => i.Type == wsType && (!wsStaff || i.Featured));
            if (q.Length > 0)
                list = list.Where(i => new[] { i.Name, i.Author, i.Summary, String.Join(" ", i.Tags) }.Any(
                                      s => (s ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
            return wsSort == 1   ? list.OrderByDescending(i => i.Updated, StringComparer.Ordinal).ThenBy(i => i.Name)
                   : wsSort == 2 ? list.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                                 : list.OrderByDescending(i => i.Featured).ThenByDescending(i => i.Downloads).ThenBy(i => i.Name);
        }

        void Fill()
        {
            wsGrid.Children.Clear();
            var records = InstalledRecords();
            var items = Listed().ToList();
            if (items.Count == 0)
            {
                wsGrid.Children.Add(new Border { Width = 600, Child = Body(wsQuery.Trim().Length > 0
                                                                               ? "Nothing matches \"" + wsQuery.Trim() + "\"."
                                                                               : wsStaff ? "No staff picks here yet."
                                                                                                      : "Nothing here yet.", K.Muted, 14) });
                return;
            }
            foreach (var it in items)
                wsGrid.Children.Add(Card(it, StateOf(it, records)));
        }

        // A card: the picture, the name, who made it, and where it stands on the selected copies.
        Button Card(WorkshopItem it, string state)
        {
            var b = ButtonFor(it.Name, () => Details(it), "K.Action");
            b.Width = 294;
            b.Padding = new Thickness(0);
            b.Margin = new Thickness(0, 0, 10, 10);
            b.VerticalContentAlignment = VerticalAlignment.Top;
            var g = new StackPanel();
            g.Children.Add(Picture(it, 294, 165));
            var copy = new StackPanel { Margin = new Thickness(16, 12, 14, 14) };
            var name = Strong(it.Name, 15);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.TextWrapping = TextWrapping.NoWrap;
            copy.Children.Add(name);
            var by = Columns(0, -1);
            Put(by, Small(it.Author.Length > 0 ? "By " + it.Author : (it.IsAddon ? "Addon" : "Theme"), K.Faint));
            if (it.Featured)
            {
                var pick = Small("Staff pick", K.Accent);
                pick.FontWeight = FontWeights.SemiBold;
                pick.Margin = new Thickness(10, 0, 0, 0);
                Put(by, pick, 1);
            }
            copy.Children.Add(by);
            var summary = Small(it.Summary);
            summary.Margin = new Thickness(0, 6, 0, 0);
            summary.MaxHeight = 37;
            summary.TextTrimming = TextTrimming.WordEllipsis;
            copy.Children.Add(summary);
            var foot = Columns(0, -1);
            foot.Margin = new Thickness(0, 10, 0, 0);
            Put(foot, Small(it.Version + "   " + it.Downloads.ToString("N0", CultureInfo.CurrentCulture) + " downloads", K.Faint));
            if (state != null)
            {
                var s = Small(state, state == "Update available" || state == "Removing" ? K.Warn : K.Good);
                s.FontWeight = FontWeights.SemiBold;
                Put(foot, s, 1);
            }
            copy.Children.Add(foot);
            g.Children.Add(copy);
            b.Content = g;
            AutomationProperties.SetName(b, it.Name + (state != null ? ", " + state : "") + ". " + it.Summary);
            return b;
        }

        // The item's picture, fetched by its hash and checked, then kept for this session.
        FrameworkElement Picture(WorkshopItem it, double width, double height)
        {
            var frame = new Grid { Width = width, Height = height, Background = K.Base, ClipToBounds = true };
            // Until (or unless) the picture arrives: Kerosene's mark, faint.
            frame.Children.Add(new Image { Source = Icon, Width = 40, Height = 40, Opacity = 0.18,
                                           HorizontalAlignment = HorizontalAlignment.Center,
                                           VerticalAlignment = VerticalAlignment.Center });
            var img = new Image { Stretch = Stretch.UniformToFill, Width = width, Height = height };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            frame.Children.Add(img);
            if (String.IsNullOrEmpty(it.Thumb) || K.Contrast)
                return frame;
            BitmapSource cached;
            if (pictures.TryGetValue(it.Thumb, out cached))
            {
                img.Source = cached;
                return frame;
            }
            string sha = it.Thumb;
            Task.Run(() =>
            {
                var bmp = new BitmapImage();
                using (var ms = new MemoryStream(Workshop.Thumb(sha)))
                {
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 640;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                }
                bmp.Freeze();
                return bmp;
            }).ContinueWith(t =>
            {
                if (t.Status != TaskStatus.RanToCompletion)
                    return;
                pictures[sha] = t.Result;
                img.Source = t.Result;
            }, TaskScheduler.FromCurrentSynchronizationContext());
            return frame;
        }

        // ---- One item --------------------------------------------------------------------------------------------------
        void Details(WorkshopItem it)
        {
            onWorkshop = true;
            Begin(3, it.Name, it.Summary.Length > 0 ? it.Summary : null);
            var records = InstalledRecords();
            var top = Columns(-1, 0);
            Put(top, Picture(it, 300, 169));
            var facts = new Grid { Margin = new Thickness(20, 0, 0, 0) };
            facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var rows = new List<KeyValuePair<string, string>> {
                new KeyValuePair<string, string>("Type", it.IsAddon ? "Addon" : "Theme"),
                new KeyValuePair<string, string>("By", it.Author.Length > 0 ? it.Author : "Unknown"),
                new KeyValuePair<string, string>("Version", it.Version + (it.Updated.Length > 0 ? ", " + it.Updated : "")),
                new KeyValuePair<string, string>("Downloads", it.Downloads.ToString("N0", CultureInfo.CurrentCulture)),
                new KeyValuePair<string, string>("Size", it.Size < 1 << 20 ? Math.Max(1, it.Size / 1024) + " KB"
                                                                           : (it.Size / 1048576.0).ToString("0.0", CultureInfo.CurrentCulture) + " MB"),
            };
            if (it.Featured || it.Reviewed)
                rows.Add(new KeyValuePair<string, string>("Listing", it.Featured && it.Reviewed ? "Staff pick, checked by the team"
                                                                     : it.Featured ? "Staff pick" : "Checked by the team"));
            if (!String.IsNullOrEmpty(it.MinKerosene))
                rows.Add(new KeyValuePair<string, string>("Needs", "Kerosene " + it.MinKerosene + " or newer"));
            var needs = Workshop.Needs(it).ToList();
            if (needs.Count > 0)
                rows.Add(new KeyValuePair<string, string>("Also needs", String.Join(", ", needs.Select(n =>
                {
                    var other = catalog.FindAddon(n);
                    return other != null ? other.Name : n;
                }))));
            if (it.Targets.Count > 0)
                rows.Add(new KeyValuePair<string, string>("Made for", String.Join(" and ", it.Targets) + " downloads of Kerosene"));
            for (int i = 0; i < rows.Count; i++)
            {
                facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var k = Small(rows[i].Key, K.Faint);
                k.Margin = new Thickness(0, 0, 0, 6);
                Put(facts, k, 0, i);
                var v = Small(rows[i].Value, K.Text);
                Put(facts, v, 1, i);
            }
            Put(top, facts, 1);
            Add(top, 0, 14);
            // On the selected copies: what's there, and anything that stops it.
            foreach (var t in selected)
            {
                Dictionary<string, WorkshopRecord> r;
                WorkshopRecord rec = records.TryGetValue(t, out r) && r.ContainsKey(it.Id) ? r[it.Id] : null;
                string why = Workshop.Incompatible(it, KeroseneAfter(t));
                if (why != null)
                    Note(t.Name + ": " + why, K.Warn, 2);
                else if (rec != null)
                    Note(t.Name + ": version " + rec.Version + " is installed" +
                             (Workshop.Compare(it.Version, rec.Version) > 0 ? ". " + it.Version + " is out."
                          : Workshop.Compare(it.Version, rec.Version) < 0 ? ", newer than the Workshop's." : "."),
                         null, 2);
            }
            var revoked = catalog.RevokedFor(it.Id, it.Version);
            if (revoked != null)
                Note("Taken off the Workshop: " + revoked.Reason, K.Warn, 2);
            if (it.Description.Length > 0)
                Add(Body(it.Description, K.Muted, 13.5), 12, 6);
            if (it.Changelog.Length > 0)
            {
                Section("What's new in " + it.Version, 14);
                Add(Body(it.Changelog, K.Muted, 13.5), 0, 6);
            }
            if (it.Tags.Count > 0)
                Add(Small("Tags: " + String.Join(", ", it.Tags), K.Faint), 8, 4);
            if (it.Page.Length > 0)
            {
                string page = it.Page;
                var link = new Button { Content = "Open on kerosene.gg", Style = Look("K.Link"), HorizontalAlignment = HorizontalAlignment.Left };
                link.Click += (s, e) => Open(page);
                Add(link, 4, 0);
            }
            // The footer: back to the list, and the one thing to do with it.
            footLeft.Children.Add(ButtonFor("Cancel", Close, "K.Quiet"));
            goBack = ButtonFor("Back", Browse);
            buttons.Children.Add(goBack);
            bool added = ws.Install.Any(i => i.Id == it.Id), removing = ws.Remove.Contains(it.Id);
            bool anywhere = records.Values.Any(r => r.ContainsKey(it.Id));
            bool upToDate = selected.Count > 0 &&
                            records.Values.All(r => r.ContainsKey(it.Id) && Workshop.Compare(r[it.Id].Version, it.Version) >= 0);
            bool blocked = revoked != null || selected.Any(t => Workshop.Incompatible(it, KeroseneAfter(t)) != null);
            if (added || removing)
            {
                primary = ButtonFor(added ? "Take off the list" : "Keep it", () =>
                {
                    Unpick(it);
                    Browse();
                }, "K.Primary");
            }
            else if (upToDate)
            {
                primary = ButtonFor("Remove", () =>
                {
                    ws.Remove.Add(it.Id);
                    Browse();
                }, "K.Primary");
                primary.ToolTip = "Removes it from the selected copies when you install. Your own settings stay.";
            }
            else
            {
                primary = ButtonFor(anywhere ? "Update" : "Add", () => Pick(it), "K.Primary");
                if (blocked)
                    Allow(false, revoked != null ? "Taken off the Workshop." : "Not for these copies of Kerosene.");
            }
            buttons.Children.Add(primary);
            if (anywhere && !upToDate && !added && !removing)
            {
                var rm = ButtonFor("Remove", () =>
                {
                    ws.Remove.Add(it.Id);
                    Browse();
                });
                buttons.Children.Insert(1, rm);
            }
        }

        // Add an item and whatever addons it needs that the selected copies don't have yet.
        void Pick(WorkshopItem it)
        {
            var added = new List<WorkshopItem>();
            var missing = new List<string>();
            var records = InstalledRecords();
            Action<WorkshopItem> add = null;
            add = item =>
            {
                if (ws.Install.Any(i => i.Id == item.Id) || added.Contains(item))
                    return;
                added.Add(item);
                foreach (var n in Workshop.Requirements(item).Where(n => !n.Optional && !n.Conflict &&
                                                                          !Files.CI.Equals(n.Id, "kerosene")))
                {
                    var other = catalog.FindAddon(n.Id);
                    // On every selected copy at a version that will do: from the Workshop, or put there by hand.
                    bool have = selected.Count > 0 && selected.All(t =>
                        (records[t].ContainsKey(other != null ? other.Id : n.Id) &&
                         Workshop.Meets(n, records[t][other != null ? other.Id : n.Id].Version)) ||
                        (other != null && !records[t].ContainsKey(other.Id) &&
                         other.Files.Any(f => !f.Path.Contains("/") && Workshop.Ext(f.Path) == ".asi" &&
                                              File.Exists(Path.Combine(t.Mods, f.Path)))));
                    if (have)
                        continue;
                    if (other == null || !Workshop.Meets(n, other.Version))
                        missing.Add(item.Name + " needs " + n.Line + ", which the Workshop doesn't have.");
                    else
                        add(other);
                }
            };
            add(it);
            ws.Remove.Remove(it.Id);
            ws.Install.AddRange(added);
            onWorkshop = true;
            Browse();
            foreach (var m in missing)
                Note(m, K.Warn, 0);
            if (added.Count > 1)
                Note("Also added " + String.Join(", ", added.Skip(1).Select(a => a.Name)) + ", which " + it.Name + " needs.",
                     K.Good, 0);
            if (!it.IsAddon)
                LoadLooks(it);
        }

        void Unpick(WorkshopItem it)
        {
            ws.Install.RemoveAll(i => i.Id == it.Id);
            ws.Remove.Remove(it.Id);
            ws.Data.Remove(it.Id);
            if (ws.Wear != null && ws.Wear.StartsWith("ws:" + it.Id + "/"))
                ws.Wear = ws.WearName = null;
        }

        // A theme's top-level .ini files are small: read them now, so "Start in" can name each look in a pack.
        void LoadLooks(WorkshopItem it)
        {
            if (looksOf.ContainsKey(it.Id))
                return;
            var inis = it.ThemeInis.ToList();
            Task.Run(() =>
            {
                var names = new List<KeyValuePair<string, string>>();
                foreach (var ini in inis)
                {
                    var f = it.Files.First(x => x.Path == ini);
                    var b = Workshop.Get("files/" + f.Sha, (int)f.Size, "download");
                    Files.Require(b.Length == f.Size && Files.Hash(b) == f.Sha, "A Workshop file didn't match the list.");
                    var m = System.Text.RegularExpressions.Regex.Match(Files.Utf8.GetString(b).TrimStart('\uFEFF'),
                                                                        @"(?im)^\s*name\s*=\s*(.+?)\s*$");
                    names.Add(new KeyValuePair<string, string>(ini, m.Success ? m.Groups[1].Value.Trim('"', ' ')
                                                                              : inis.Count == 1 ? it.Name : Path.GetFileNameWithoutExtension(ini)));
                }
                return names;
            }).ContinueWith(t =>
            {
                looksOf[it.Id] = t.Status == TaskStatus.RanToCompletion
                                     ? t.Result
                                     : inis.Select(i => new KeyValuePair<string, string>(i, inis.Count == 1 ? it.Name : Path.GetFileNameWithoutExtension(i))).ToList();
                if (!onWorkshop && !busy && dismiss == null && StepText.Contains("Addons and themes"))
                    Options();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---- On the Addons and themes page ------------------------------------------------------------------------------
        void WorkshopSection()
        {
            // The Workshop leads the page: most people come here for it. A panel of its own, with a way straight into
            // each tab, and your own files below it.
            var panel = new Grid();
            panel.Children.Add(new Border { Background = K.Brand, Width = 3, HorizontalAlignment = HorizontalAlignment.Left });
            var inside = new StackPanel { Margin = new Thickness(22, 16, 20, 18) };
            var head = Columns(-1, 0);
            Put(head, Strong("The Workshop", 17));
            int themes = catalog == null ? 0 : catalog.Items.Count(i => i.Type == "theme"),
                addons = catalog == null ? 0 : catalog.Items.Count(i => i.Type == "addon");
            var from = Small("kerosene.gg", K.Faint);
            from.VerticalAlignment = VerticalAlignment.Center;
            from.HorizontalAlignment = HorizontalAlignment.Right;
            Put(head, from, 1);
            inside.Children.Add(head);
            var about = Small("Themes and addons from the community. The Kerosene team checks each release, and it's scanned " +
                              "for viruses, before it's listed.", K.Muted);
            about.Margin = new Thickness(0, 4, 0, 14);
            inside.Children.Add(about);
            var go = Bar();
            go.Margin = new Thickness(0);
            foreach (var type in new[] { "theme", "addon" })
            {
                string t = type;
                int n = t == "theme" ? themes : addons;
                var b = ButtonFor((t == "theme" ? "Browse themes" : "Browse addons") + (n > 0 ? "  " + n : ""), () =>
                {
                    wsType = t;
                    Browse();
                });
                b.Margin = new Thickness(0, 0, 10, 0);
                AutomationProperties.SetName(b, t == "theme" ? "Browse Workshop themes" : "Browse Workshop addons");
                go.Children.Add(b);
            }
            inside.Children.Add(go);
            panel.Children.Add(inside);
            Add(new Border { Background = K.Raised, Child = panel }, 0, 4);
            // Nothing reaches kerosene.gg until the player opens the Workshop, as in the menu.
            if (catalog != null)
            {
                var records = InstalledRecords();
                var updates = catalog.Items.Where(i => !ws.Install.Any(x => x.Id == i.Id) && !ws.Remove.Contains(i.Id) &&
                                                       StateOf(i, records) == "Update available" &&
                                                       selected.All(t => Workshop.Incompatible(i, KeroseneAfter(t)) == null))
                                  .ToList();
                if (updates.Count > 0)
                {
                    Note(Plural(updates.Count, "Workshop item") + " on these copies " + (updates.Count == 1 ? "has" : "have") +
                             " an update: " + String.Join(", ", updates.Select(u => u.Name)) + ".", K.Warn, 4);
                    Add(ButtonFor(updates.Count == 1 ? "Add the update" : "Add the updates", () =>
                    {
                        ws.Install.AddRange(updates);
                        Options();
                    }), 2, 6);
                }
            }
            foreach (var it in ws.Install.ToList())
                WorkshopRow(it, false);
            foreach (var id in ws.Remove.ToList())
            {
                var it = catalog == null ? null : catalog.Find(id);
                if (it != null)
                    WorkshopRow(it, true);
            }
        }

        void WorkshopRow(WorkshopItem it, bool removing)
        {
            var g = Columns(0, -1);
            var copy = new StackPanel();
            var title = Columns(-1, 0);
            Put(title, Strong(it.Name, 14.5));
            var kind = Small(removing ? "Workshop " + it.Type + ", to remove" : "Workshop " + it.Type + ", " + it.Version, removing ? K.Warn : K.Faint);
            kind.Margin = new Thickness(10, 1, 0, 0);
            Put(title, kind, 1);
            copy.Children.Add(title);
            if (!it.IsAddon && !removing)
            {
                List<KeyValuePair<string, string>> names;
                if (looksOf.TryGetValue(it.Id, out names))
                {
                    var choices = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                    foreach (var look in names)
                    {
                        string key = "ws:" + it.Id + "/" + look.Key, label = look.Value;
                        var box = new CheckBox { Content = Small(names.Count == 1 ? "Start in this theme" : "Start in " + label, K.Text),
                                                 IsChecked = ws.Wear == key, Style = Look("K.Check"),
                                                 Margin = new Thickness(0, 2, 18, 2) };
                        Toggled(box, () =>
                        {
                            if (box.IsChecked == true)
                            {
                                ws.Wear = key;
                                ws.WearName = label;
                                wear = null;
                            }
                            else if (ws.Wear == key)
                                ws.Wear = ws.WearName = null;
                            Dispatcher.BeginInvoke(new Action(Options));
                        });
                        AutomationProperties.SetName(box, "Start Kerosene in the theme " + label);
                        choices.Children.Add(box);
                    }
                    copy.Children.Add(choices);
                }
                else
                    LoadLooks(it);
            }
            else if (!removing)
                copy.Children.Add(Small(it.Summary, K.Faint));
            Put(g, copy);
            var x = ButtonFor(Glyph.Remove, () =>
            {
                Unpick(it);
                Options();
            }, "K.Caption");
            x.Height = 32;
            x.Width = 36;
            x.ToolTip = "Take off the list";
            AutomationProperties.SetName(x, "Take " + it.Name + " off the list");
            Put(g, x, 1);
            Add(new Border { Background = K.Raised, Padding = new Thickness(16, 10, 8, 10), Child = g }, 0, 2);
        }

        // Before the review: every chosen Workshop file, downloaded and checked against the signed list.
        void DownloadWorkshop(Action<string> status)
        {
            foreach (var it in ws.Install.ToList())
                if (!ws.Data.ContainsKey(it.Id))
                    ws.Data[it.Id] = Workshop.Download(it, status);
        }
    }
}
