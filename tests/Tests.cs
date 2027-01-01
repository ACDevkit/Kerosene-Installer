using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    static partial class Tests
    {
        static int passed;
        static readonly List<Addon> none = new List<Addon>();
        static string dist = AppDomain.CurrentDomain.BaseDirectory;
        static string root = Path.Combine(dist, "fixture-" + Guid.NewGuid().ToString("N"));
        static string FileAt(string path, string value = "")
        {
            string p = Files.Under(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, value, Files.Utf8);
            return p;
        }
        internal static string Example(string path)
        {
            return FileAt(path);
        }
        public static void Is(bool ok, string name)
        {
            if (!ok)
                throw new Exception("Failed: " + name);
            Console.WriteLine("PASS   " + name);
            passed++;
        }
        static void Block(Action test, string name)
        {
            try
            {
                test();
            }
            catch (InvalidDataException)
            {
                Is(true, name);
                return;
            }
            throw new Exception("Expected refusal: " + name);
        }
        static void Apply(Plan p)
        {
            p.Batch.Commit((n, s) =>
                           {},
                           CancellationToken.None);
            foreach (var t in p.Targets)
                t.Refresh();
        }
        static byte[] Pe()
        {
            byte[] pe = new byte[128];
            pe[0] = 77;
            pe[1] = 90;
            pe[60] = 64;
            pe[64] = 80;
            pe[65] = 69;
            pe[68] = 0x64;
            pe[69] = 0x86;
            pe[87] = 32;
            return pe;
        }
        internal static string Plugin(string path)
        {
            string name = FileAt(path);
            File.WriteAllBytes(name, Pe());
            return name;
        }
        static string Zip(string path, params object[] pairs)
        {
            string p = FileAt(path);
            using (var file = new FileStream(p, FileMode.Create))
            using (var zip = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create))
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    var bytes = pairs[i + 1] as byte[] ?? Files.Utf8.GetBytes((string)pairs[i + 1]);
                    using (var s = zip.CreateEntry((string)pairs[i]).Open())
                        s.Write(bytes, 0, bytes.Length);
                }
            return p;
        }
        // A signed Workshop catalog of test items, served from memory instead of kerosene.gg.
        static readonly byte[] TestSeed = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        static readonly Dictionary<string, byte[]> Served = new Dictionary<string, byte[]>();
        static string RevokeId = "bad-one";
        static object Serve(string path, byte[] data)
        {
            string sha = Files.Hash(data);
            Served["files/" + sha] = data;
            return new Dictionary<string, object> { { "path", path }, { "sha256", sha }, { "size", data.Length } };
        }
        static Dictionary<string, object> WsItem(string id, string type, string version, params object[] files)
        {
            return new Dictionary<string, object> { { "id", id }, { "type", type }, { "name", id.Replace("-", " ") },
                                                    { "author", "Tests" }, { "summary", "A " + type + " for the tests" },
                                                    { "version", version }, { "downloads", 10 }, { "files", files } };
        }
        static Catalog Publish(long sequence, params Dictionary<string, object>[] items)
        {
            var root = new Dictionary<string, object> { { "kerosene_workshop", 1 }, { "sequence", sequence },
                                                        { "base", Workshop.Base }, { "items", items },
                                                        { "revoked", new object[] { new Dictionary<string, object> {
                                                            { "id", RevokeId }, { "version", "*" }, { "reason", "flagged" } } } } };
            var index = Files.Utf8.GetBytes(new JavaScriptSerializer().Serialize(root));
            Served["index.json"] = index;
            Served["index.json.sig"] = Files.Utf8.GetBytes(
                BitConverter.ToString(Ed25519.Sign(index, TestSeed)).Replace("-", "").ToLowerInvariant());
            return Workshop.Parse(index, Served["index.json.sig"]);
        }
        // What came over from Setup 0.1.5: its Workshop safeguards, the switches, the pinned inputs and the log.
        static void CheckPorted(Discovery d, Release release, Target a, Dictionary<string, object> packItem,
                                Dictionary<string, object> lib)
        {
            var single = new[] { a };
            var none = new List<Addon>();
            Func<WorkshopChanges, Plan> plan = w => new Plan(d.Home, release, Mode.Addons, single, none, null, null, null, null, w);
            Func<Catalog, string[], WorkshopChanges> pick = (cat, ids) =>
            {
                var w = new WorkshopChanges { Catalog = cat };
                foreach (var id in ids)
                {
                    w.Install.Add(cat.Find(id));
                    w.Data[id] = Workshop.Download(cat.Find(id), null);
                }
                return w;
            };
            Is(Workshop.Compare("1.0", "1.0.0") == 0 && Workshop.Compare("v1.2.3", "1.2.2") > 0 && Workshop.Version("soon") == null,
               "Workshop versions written as 1.0 or v1.2.3");
            var two = WsItem("test-two", "theme", "1.0", Serve("two.ini", Files.Utf8.GetBytes("name = Two")));
            var notPe = WsItem("test-notpe", "addon", "1.0.0", Serve("NotPe.asi", Files.Utf8.GetBytes("not a plugin at all")));
            var thief = WsItem("test-thief", "addon", "1.0.0", Serve("TestLib.asi", Pe()));
            var older = WsItem("test-lib", "addon", "0.9.0", Serve("TestLib.asi", Pe()));
            var rival = WsItem("test-rival", "addon", "1.0.0", Serve("Rival.asi", Pe()));
            rival["requires"] = new object[] { "!test-lib" };
            var needy = WsItem("test-needy", "addon", "1.0.0", Serve("Needy.asi", Pe()));
            needy["requires"] = new object[] { "test-lib >= 2.0" };
            var c = Publish(600, packItem, lib, two, notPe, thief, rival, needy);
            Is(c.Find("test-two") != null, "a two-part version is listed");
            Block(() => plan(pick(c, new[] { "test-notpe" })), "a Workshop .asi that isn't a plugin is refused");
            Block(() => plan(pick(c, new[] { "test-thief" })), "one Workshop item can't take another's file");
            Block(() => plan(pick(c, new[] { "test-rival" })), "an addon that can't run alongside one installed is refused");
            Is(plan(pick(c, new[] { "test-needy" })).Batch.Notes.Any(n => n.Contains("test-lib >= 2.0")),
               "a too old requirement is pointed out");
            Block(() => plan(pick(Publish(601, older), new[] { "test-lib" })), "a Workshop item is never downgraded");
            // The same number with another list: refused, by the installer's memory and by the copy's cache.
            Workshop.Load(d.Home, single);
            Publish(601, two);
            Block(() => Workshop.Load(d.Home, single), "a different list under a number already seen is refused");
            c = Publish(602, packItem, lib, two);
            Workshop.Load(d.Home, single);
            var w2 = pick(c, new[] { "test-two" });
            Apply(plan(w2));
            Is(Files.Hash(File.ReadAllBytes(Path.Combine(a.Mods, @"Kerosene\workshop\cache\index.json"))) == Files.Hash(c.Index) &&
                   File.Exists(Path.Combine(a.Mods, @"Kerosene\workshop\cache\index.json.sig")) &&
                   Workshop.Sequence(a) == 602,
               "the verified list goes into the game's Workshop cache, with its number");
            // Picks are checked again at review against the list as it is then.
            var w3 = pick(c, new[] { "test-lib" });
            var changedLib = WsItem("test-lib", "addon", "1.0.0", Serve("TestLib.asi", Pe().Concat(new byte[] { 0 }).ToArray()));
            Block(() => Workshop.Recheck(w3, Publish(603, packItem, changedLib, two)), "a pick that changed since is caught");
            RevokeId = "test-lib";
            Block(() => Workshop.Recheck(w3, Publish(604, packItem, lib, two)), "a pick revoked since is caught");
            RevokeId = "bad-one";
            // The menu's switches: written with Kerosene itself, left alone when only adding.
            var sw = new WorkshopChanges { Consent = true };
            Apply(new Plan(d.Home, release, Mode.Repair, single, none, null, null, null, null, sw));
            string settings = Files.Text(a.Settings);
            Is(settings.Contains("workshop_consent=1") && settings.Contains("workshop_enabled=1"),
               "the menu's Workshop switch is written with Kerosene");
            c = Publish(605, packItem, lib, two);
            var w4 = pick(c, new[] { "test-two" });
            w4.Consent = false;
            Is(!Files.Text(a.Settings).Contains("workshop_consent=0") &&
                   plan(w4).Batch.Changes.All(ch => !ch.Path.EndsWith("settings.ini") || ch.Bytes == null ||
                                                   !Files.Utf8.GetString(ch.Bytes).Contains("workshop_consent=0")),
               "adding addons leaves the switches alone");
            Block(() => new Plan(d.Home, release, Mode.Addons, single,
                                 new List<Addon> { Addon.Open(Plugin(@"owned\TestLib.asi")) }, null),
                  "a local addon can't overwrite a Workshop addon's file");
            // A review is a promise about the files it read: a changed Kerosene.asi stops the install.
            var pinned = new Plan(d.Home, release, Mode.Addons, single, new List<Addon> { Addon.Open(Plugin(@"pinned\Pin.asi")) }, null);
            byte[] asi = File.ReadAllBytes(a.Asi);
            File.WriteAllBytes(a.Asi, asi.Concat(new byte[] { 1 }).ToArray());
            Block(() => pinned.Batch.Commit((n, m) => {}, CancellationToken.None), "a Kerosene.asi changed after review stops the install");
            File.WriteAllBytes(a.Asi, asi);
            Is(!File.Exists(Path.Combine(a.Mods, "Pin.asi")), "nothing was written");
            // The log: codes only, nothing personal, never past 64 KB.
            string logs = Path.Combine(root, "logs");
            SetupLog.Start(logs);
            SetupLog.Write("test.event n=1");
            SetupLog.Write(@"C:\Users\someone\secret");
            SetupLog.Failure("test", new IOException(@"C:\Users\someone\secret"));
            string text = SetupLog.Snapshot();
            Is(text.Contains("test.event n=1") && text.Contains("redacted") && text.Contains("failure stage=test type=IOException") &&
                   !text.Contains("someone"),
               "the log keeps codes and nothing personal");
            for (int i = 0; i < 3000; i++)
                SetupLog.Write("test.fill n=" + i);
            string file = SetupLog.LogPath;
            SetupLog.Start(null);
            Is(new FileInfo(file).Length <= 64 * 1024 && File.ReadAllText(file).Contains("log.limit"), "the log stops at 64 KB");
        }

        static void CheckWorkshop(Discovery d, Release release, Target a, Target other)
        {
            var seed = Ed25519.Hex("9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60");
            Is(Files.Hash(Ed25519.Sign(new byte[0], seed)) == Files.Hash(Ed25519.Hex(
                   "e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25bf5f0595bbe24655141438e7a100b")) &&
                   Ed25519.Verify(Ed25519.Sign(new byte[] { 0x72 }, seed), new byte[] { 0x72 }, Ed25519.PublicKey(seed)),
               "Ed25519 matches RFC 8032");
            string fixtures = Path.GetFullPath(Path.Combine(dist, @"..\tests\fixtures"));
            var real = File.ReadAllBytes(Path.Combine(fixtures, "workshop-index.json"));
            var realSig = File.ReadAllBytes(Path.Combine(fixtures, "workshop-index.json.sig"));
            Is(Workshop.Parse(real, realSig).Items.Count == 8, "kerosene.gg's own signed catalog is accepted");
            real[200] ^= 1;
            Block(() => Workshop.Parse(real, realSig), "a changed catalog is refused");
            Block(() => Publish(1), "a catalog signed by another key is refused");
            Workshop.Keys.Add(Ed25519.PublicKey(TestSeed));
            var get = Workshop.Get;
            Workshop.Get = (rel, max, why) =>
            {
                Files.Require(Served.ContainsKey(rel), "Not on the test Workshop: " + rel);
                Files.Require(Served[rel].Length <= max, "Too big.");
                return Served[rel];
            };
            try
            {
                var thumb = Release.Resource("icon.png");
                Served["thumbs/" + Files.Hash(thumb) + ".png"] = thumb;
                var packItem = WsItem("test-pack", "theme", "1.0.0",
                                      Serve("vice.ini", Files.Utf8.GetBytes("name = Vice Night\r\naccent = #FF1F5A\r\n")),
                                      Serve("dusk.ini", Files.Utf8.GetBytes("name = Soft Dusk\r\n")),
                                      Serve("pics/banner.png", thumb));
                packItem["thumb"] = Files.Hash(thumb);
                packItem["tags"] = new object[] { "pack", "pink" };
                packItem["featured"] = true;
                var lib = WsItem("test-lib", "addon", "1.0.0", Serve("TestLib.asi", Pe()));
                lib["reviewed"] = true;
                var addonV1 = WsItem("test-addon", "addon", "1.0.0", Serve("TestAddon.asi", Pe()),
                                     Serve("Kerosene/addons/test-addon/values.ini", Files.Utf8.GetBytes("speed=1")),
                                     Serve("Kerosene/addons/test-addon/old.txt", Files.Utf8.GetBytes("goes in 1.1")));
                addonV1["requires"] = new object[] { "kerosene >= 0.13.5", "test-lib >= 1.0" };
                addonV1["thumb"] = Files.Hash(thumb);
                var future = WsItem("test-future", "addon", "1.0.0", Serve("Future.asi", Pe()));
                future["min_kerosene"] = "9.0.0";
                var bad = WsItem("test-bad", "addon", "1.0.0", Serve("../escape.asi", Pe()));
                var system = WsItem("test-system", "addon", "1.0.0", Serve("winmm.dll", Pe()), Serve("Sys.asi", Pe()));
                var c = Publish(500, packItem, lib, addonV1, future, bad, system);
                Is(c.Items.Count == 4 && c.Find("test-bad") == null && c.Find("test-system") == null,
                   "unsafe Workshop items are left out, as the game does");
                Is(Workshop.Load(d.Home, new[] { a }).Sequence == 500, "a signed catalog loads");
                var plain = Workshop.Get;
                int asked = 0;
                Publish(500, packItem, lib, addonV1, future, bad, system);
                Workshop.Get = (rel, max, why) => rel == "index.json" && asked++ == 0 ? new byte[] { 1 } : plain(rel, max, why);
                Is(Workshop.Load(d.Home, new[] { a }).Sequence == 500 && asked == 2, "a list replaced during the download is fetched again");
                asked = 0;
                Workshop.Get = (rel, max, why) => rel == "index.json" ? new[] { (byte)++asked } : plain(rel, max, why);
                Block(() => Workshop.Load(d.Home, new[] { a }), "a list that doesn't match its signature is refused");
                Is(asked == 2, "it's fetched twice at most");
                Workshop.Get = plain;
                Publish(499, packItem);
                Block(() => Workshop.Load(d.Home, new[] { a }), "an older catalog than one seen is refused");
                c = Publish(501, packItem, lib, addonV1, future);
                Served["files/" + Files.Hash(Pe())] = new byte[] { 1, 2, 3 };
                Block(() => Workshop.Download(c.Find("test-lib"), null), "a Workshop file that isn't the listed one is refused");
                Served["files/" + Files.Hash(Pe())] = Pe();
                var ws = new WorkshopChanges { Catalog = c, Wear = "ws:test-pack/vice.ini", WearName = "Vice Night" };
                foreach (var id in new[] { "test-pack", "test-addon", "test-lib" })
                {
                    ws.Install.Add(c.Find(id));
                    ws.Data[id] = Workshop.Download(c.Find(id), null);
                }
                var single = new[] { a };
                Apply(new Plan(d.Home, release, Mode.Addons, single, new List<Addon>(), null, null, null, null, ws));
                var records = Workshop.Records(a);
                Is(File.Exists(Path.Combine(a.Mods, @"Kerosene\workshop\themes\test-pack\pics\banner.png")) &&
                       File.Exists(Path.Combine(a.Mods, "TestAddon.asi")) &&
                       File.Exists(Path.Combine(a.Mods, @"Kerosene\addons\test-addon\values.ini")) &&
                       records.Count == 3 && records["test-addon"].Version == "1.0.0" &&
                       records["test-pack"].Files.Any(f => f.Path == @"Kerosene\workshop\themes\test-pack\vice.ini") &&
                       Files.Text(Workshop.InstalledPath(a)).Contains("\"source\":\"workshop\""),
                   "Workshop items install where the game's Workshop puts them, with its records");
                Is(Files.Text(a.Settings).Contains("theme_file=ws:test-pack/vice.ini"), "start in a Workshop theme");
                // The player changes the addon's settings; 1.1.0 drops old.txt and changes values.ini.
                File.WriteAllText(Path.Combine(a.Mods, @"Kerosene\addons\test-addon\values.ini"), "speed=9");
                var addonV2 = WsItem("test-addon", "addon", "1.1.0", Serve("TestAddon.asi", Pe()),
                                     Serve("Kerosene/addons/test-addon/values.ini", Files.Utf8.GetBytes("speed=2")));
                addonV2["requires"] = addonV1["requires"];
                c = Publish(502, packItem, lib, addonV2, future);
                ws = new WorkshopChanges { Catalog = c };
                ws.Install.Add(c.Find("test-addon"));
                ws.Data["test-addon"] = Workshop.Download(c.Find("test-addon"), null);
                var update = new Plan(d.Home, release, Mode.Addons, single, new List<Addon>(), null, null, null, null, ws);
                Is(update.Batch.Notes.Any(n => n.Contains("Kept your own")), "an update keeps settings the player changed");
                Apply(update);
                Is(Files.Text(Path.Combine(a.Mods, @"Kerosene\addons\test-addon\values.ini")) == "speed=9" &&
                       !File.Exists(Path.Combine(a.Mods, @"Kerosene\addons\test-addon\old.txt")) &&
                       Workshop.Records(a)["test-addon"].Version == "1.1.0" && Workshop.Records(a).Count == 3,
                   "an update drops old files and records the new version");
                ws = new WorkshopChanges { Catalog = c };
                ws.Remove.Add("test-addon");
                Apply(new Plan(d.Home, release, Mode.Addons, single, new List<Addon>(), null, null, null, null, ws));
                Is(!File.Exists(Path.Combine(a.Mods, "TestAddon.asi")) &&
                       File.Exists(Path.Combine(a.Mods, @"Kerosene\addons\test-addon\values.ini")) &&
                       !Workshop.Records(a).ContainsKey("test-addon") && Workshop.Records(a).ContainsKey("test-pack"),
                   "removing a Workshop addon keeps the player's settings and the other items");
                File.WriteAllBytes(Path.Combine(a.Mods, "TestAddon.asi"), Pe());
                ws = new WorkshopChanges { Catalog = c };
                ws.Install.Add(c.Find("test-addon"));
                ws.Data["test-addon"] = Workshop.Download(c.Find("test-addon"), null);
                Is(new Plan(d.Home, release, Mode.Addons, single, new List<Addon>(), null, null, null, null, ws)
                       .Batch.Warnings.Any(w => w.Contains("put there by hand")),
                   "a copy put there by hand is taken over only with approval");
                ws = new WorkshopChanges { Catalog = c };
                ws.Install.Add(c.Find("test-future"));
                ws.Data["test-future"] = Workshop.Download(c.Find("test-future"), null);
                Block(() => new Plan(d.Home, release, Mode.Addons, single, new List<Addon>(), null, null, null, null, ws),
                      "an item for a newer Kerosene is refused");
                Is(Workshop.Incompatible(c.Find("test-lib"), "0.13.1-alpha") != null, "the Workshop needs Kerosene 0.13.5");
                CheckPorted(d, release, a, packItem, lib);
            }
            finally
            {
                Workshop.Get = get;
            }
        }

        // What's new, read from the notes of a release.
        static void CheckNews()
        {
            var own = News.BuiltIn();
            Is(own != null && own.version == Release.Bundled && own.on != null && own.items.Length > 0 && own.items.All(i => i.few.Length <= 47),
               "the built in release has news: its notes are in src/News.md");
            var n = News.Read("1.2.3", "2026-12-25T08:31:06Z", "**Lead.**\r\n\r\n## \u2728 Highlights\r\n\r\n### \U0001F4FB KERO Radio\r\n*Vehicle > KERO Radio* (EXP)\r\n\r\n" +
                "- **Your own songs**: drop them in `mods\\Kerosene`. By [me](https://x.y/z) ([#1](https://x.y/1), [#2](u)), asked for in [#3](u) and [#4](u)\r\n- More\r\n\r\n### Bare\r\n*Player*\r\n\r\nJust a sentence.\r\n" +
                "## \U0001F195 Also new\r\n- **My Plate** (*Spawner > Cars*): up to 8 letters\r\n- **Heal** ([#5](u)) and **Shoeless** ([#6](u)). Both by [me](u)\r\n- **Noclip keys**: `.` and `,` work\r\n- Plain one\r\n## Fixed\r\n- **Nothing**\r\n");
            var a = n.items;
            Is(n.on == "2026-12-25" && a.Length == 2 && a[0].name == "KERO Radio" && a[0].place == "Vehicle > KERO Radio" && a[0].few == "Your own songs" &&
                   String.Join("|", a[0].lines) == "Your own songs: drop them in mods\\Kerosene. By me|More" && a[1].place == "Player" && a[1].lines.Single() == "Just a sentence." && a[1].few == "Just a sentence",
               "news: headings, places, lines and links");
            a = n.more;
            Is(String.Join("|", a.Select(i => i.name + "/" + i.place + "/" + String.Join(" ", i.lines))) ==
                   "My Plate/Spawner > Cars/Up to 8 letters|Heal//Heal and Shoeless. Both by me|Noclip keys//. and , work|Plain one//", "news: lines without headings");
            Is(News.Read("1.2.3", null, null).items.Length == 0 && News.Read("1.2.3", "?", "## Highlights\n").items.Length == 0 && News.Read("1.2.3", "", "Hello\n## Known\n- x").items.Length == 0 &&
                   News.Read("1.2.3", "", "## Also new\n- x").items.Length == 1 && News.Read("1.2.3", "", "## Highlights\n" + new string('*', 100000)).items.Length == 0,
               "news: other notes give less or nothing, never an error");
            Is(!n.small && !n.more.Any(i => i.name == "Nothing"), "news: fixes aren't among what's new");
            n = News.Read("1.2.3", "", "**A small update.**\n\n## \U0001F6E0\uFE0F Fixed\n\n### \U0001F527 Mod Shop\n- **It opens**, by [me](u) ([#1](u))\n- **No more drop**\n\n### And\n- **Searches** find every I\n\n## \U0001F504 Changed\n- **ViceHook 1** in both\n\n**Good to know:**\n- **A wheel** is still missing\n\n## Download\n- no\n");
            Is(n.small && String.Join("|", n.items.Select(i => i.name + "/" + i.few + "/" + String.Join(" ", i.lines))) == "Mod Shop/It opens/It opens, by me No more drop|Searches/Find every I/Find every I" &&
                   n.more.Single().name == "ViceHook 1", "news: a small update has its fixes and changes");
            n = News.Read("1.2.3", "", "## Changed\n- **One** two");
            Is(n.small && n.items.Single().name == "One" && n.more.Length == 0, "news: or only its changes");
            Is(News.Cut("Korean, and the whole menu in all of them", 34) == "Korean, and the whole menu in all…" && News.Cut("Your own plate stays, and it comes off again", 34) == "Your own plate stays…" &&
                   News.Cut(new string('x', 50), 10).Length == 10, "news: long names end at a comma or a word");
        }

        // A newer release than the one built in, served as GitHub serves them, with a file the built in one doesn't have.
        static void NewerRelease(Discovery d)
        {
            // As long as the real version, so it can take its place in Kerosene.asi, which is where a copy's version is read.
            string tag = "9" + Release.Bundled.Substring(1);
            var fetch = Release.Fetch;
            try
            {
                var files = new Dictionary<string, byte[]>();
                string sums = "", assets = "";
                foreach (var family in new[] { "larp", "victory-darner" })
                {
                    var ms = new MemoryStream();
                    var stock = Release.Resource(family + ".zip");
                    ms.Write(stock, 0, stock.Length);
                    using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Update, true))
                    {
                        using (var w = new StreamWriter(zip.CreateEntry("mods/Kerosene/locales/xx-XX.ini").Open())) w.Write("new=1");
                        var latin = System.Text.Encoding.GetEncoding(28591);
                        string asi;
                        var entry = zip.GetEntry("mods/Kerosene.asi");
                        using (var r = new StreamReader(entry.Open(), latin, false)) asi = r.ReadToEnd();
                        entry.Delete();
                        var stamped = latin.GetBytes(asi.Replace("KEROSENE-VERSION:" + Release.Bundled, "KEROSENE-VERSION:" + tag));
                        using (var o = zip.CreateEntry("mods/Kerosene.asi").Open()) o.Write(stamped, 0, stamped.Length);
                    }
                    string name = "Kerosene-" + tag + "-" + family + ".zip", hash = Files.Hash(ms.ToArray());
                    files[name] = ms.ToArray();
                    sums += hash + " *" + name + "\r\n";
                    assets += (assets == "" ? "" : ",") + "{\"name\":\"" + name + "\",\"digest\":\"sha256:" + hash + "\"}";
                }
                Func<string, string> meta = v => "{\"tag_name\":\"v" + v + "\",\"assets\":[" + assets + "]}";
                string answer = meta(tag);
                int calls = 0;
                Release.Fetch = (address, max) =>
                {
                    calls++;
                    string name = address.Split('/').Last();
                    return name == "latest" ? Files.Utf8.GetBytes(answer)
                           : name.EndsWith("SHA256SUMS.txt") ? Files.Utf8.GetBytes(sums) : files[name];
                };
                var latest = Release.Latest();
                Is(latest.Tag == tag && latest.Payload("larp").Data.ContainsKey(@"Kerosene\locales\xx-XX.ini"),
                   "a newer release is fetched and checked");
                Is(latest.News.version == tag && latest.News.items.Length == 0, "a release without notes has no news");
                answer = meta(tag).Replace("\"assets\"", "\"published_at\":\"2027-01-02T23:30:00Z\",\"body\":\"## Highlights\\r\\n### One\\r\\n- **Two** three\",\"assets\"");
                latest = Release.Latest();
                Is(latest.News.on == "2027-01-02" && latest.News.items.Single().name == "One", "a newer release brings its own news");
                answer = meta(Release.Bundled).Replace("\"assets\"", "\"body\":\"## Highlights\\n### Changed later\",\"assets\"");
                Is(Release.Latest().News.items.Single().name == "Changed later", "notes changed after the release count for the one built in too");
                answer = meta("0.13.5-alpha");
                Is(Release.Latest().News.items.Length > 0 && Release.Latest().News.version == Release.Bundled, "the one built in keeps its news");
                Is(Release.Latest().Tag == Release.Bundled, "an older release never replaces the one built in");
                answer = meta(tag).Replace("sha256:", "sha256:0");
                Block(() => Release.Latest(), "a release whose checksums disagree is refused");
                answer = meta(tag);

                var t = d.Identify(FileAt(@"newer\bin\larp-newer-fixture.exe"));
                new Plan(d.Home, latest, Mode.Install, new[] { t }, none, true).Batch.Commit((n, s) => {}, CancellationToken.None);
                t.Refresh();
                string extra = Path.Combine(t.Mods, @"Kerosene\locales\xx-XX.ini");
                Is(t.Version == tag && File.Exists(extra), "the latest release installs");
                calls = 0;
                Release.Fetch = (address, max) => { calls++; throw new System.Net.WebException("offline"); };
                new Plan(d.Home, latest, Mode.Remove, new[] { t }, none, null).Batch.Commit((n, s) => {}, CancellationToken.None);
                Is(calls == 0 && !File.Exists(t.Asi) && !File.Exists(extra),
                   "uninstall works offline and removes files only the newer release has");

                Release.Fetch = (address, max) =>
                {
                    string name = address.Split('/').Last();
                    return name == "latest" ? Files.Utf8.GetBytes(answer)
                           : name.EndsWith("SHA256SUMS.txt") ? Files.Utf8.GetBytes(sums) : files[name];
                };
                var broken = Release.Latest();
                files["Kerosene-" + tag + "-larp.zip"] = new byte[] { 1 };
                var late = d.Identify(FileAt(@"latest\bin\larp-latest-fixture.exe"));
                Block(() => new Plan(d.Home, broken, Mode.Install, new[] { late }, none, true), "a latest release that fails its checksum is refused");
                Is(!late.Installed && new Plan(d.Home, new Release(), Mode.Install, new[] { late }, none, true).Batch.Changes.Count > 0,
                   "and the built in one can go in instead");
            }
            finally
            {
                Release.Fetch = fetch;
            }
        }

        // The Americas Launcher's own folders, settings, downloads and builds, made up in the fixture folder.
        static void CheckAmericas(Release release)
        {
            string data = Path.Combine(root, @"al\AmericasLauncher"), local = Path.Combine(root, "al");
            var d = new Discovery(local) { Roaming = Path.Combine(root, "al-roaming") };
            Is(d.Americas(data).Count == 0, "no Americas Launcher on this PC");
            Func<string, string> json = s => s.Replace("\\", "\\\\");
            Func<List<Target>, string, Target> at = (list, path) =>
                list.SingleOrDefault(t => Files.CI.Equals(t.Root, Path.Combine(root, path)));

            // Its folders before anything was chosen.
            FileAt(@"al\CNF-Larp\bin\larp.exe");
            FileAt(@"al\CNF-Larp-Community\bin\larp.exe");
            FileAt(@"al\CNF-Larp-Community\BUILD.txt", "LarpCity 1.2.4");
            FileAt(@"al\CNF-Larp-AMD\bin\larp.exe");
            FileAt(@"al\CNF-Larp-AMD\BUILD.txt", "built from iceboerg00/larp-amd");
            FileAt(@"al\gimzzylarp\bin\larp.exe");
            FileAt(@"al\gimzzylarp\bin\launch.ps1");
            FileAt(@"al\gimzzylarp\play.cmd");
            FileAt(@"al\larp-more-better\bin\larp.exe");
            FileAt(@"al\larp-more-better\BUILD.txt", "larp-more-better 0.8.0");
            FileAt(@"al\minixs\MiniXS.exe");
            FileAt(@"al\revictory\victory.exe");
            FileAt(@"al\VIctoryBogdy\victory-amd.exe");
            FileAt(@"al\vodka\vodka.exe");
            FileAt(@"al\vodka\.al-release.txt", "tag=v0.5\r\nexe=vodka.exe\r\nactive=1\r\n");
            string deps = FileAt(@"al\AmericasLauncher\sources\vodka\target\release\deps\vodka.exe");
            FileAt(@"al\AmericasLauncher\sources\vodka\target\release\vodka.exe");
            FileAt(@"al\AmericasLauncher\releases\vodka-rdna\vodka.exe");
            FileAt(@"al\AmericasLauncher\sources\custom\target\release\bandaid.exe");
            FileAt(@"al\AmericasLauncher\sources\custom2\target\release\tequila.exe");
            var all = d.Americas(data);
            Is(at(all, @"al\CNF-Larp").Name == "LARP" && at(all, @"al\CNF-Larp-Community").Name == "LarpCity" &&
                   at(all, @"al\CNF-Larp-AMD").Name == "LARP-AMD" && at(all, @"al\gimzzylarp").Name == "GIMZZY" &&
                   at(all, @"al\larp-more-better").Name == "LARP-More-Better",
               "Americas Launcher: every LARP runner in its own folder");
            Is(at(all, @"al\larp").Name == "MiniXS" && at(all, @"al\victory").Key == "F7",
               "Americas Launcher: MiniXS and ReVIctory");
            const string build = @"al\AmericasLauncher\sources\vodka\target\release";
            Is(!at(all, @"al\vodka").Spare && at(all, build).Spare && all.All(t => t.Americas),
               "Americas Launcher: the Vodka release starts, the build is spare");
            Is(at(all, @"al\AmericasLauncher\releases\vodka-rdna").Name == "VODKA-RDNA" &&
                   at(all, @"al\AmericasLauncher\sources\custom\target\release").Name.StartsWith("bandaid") &&
                   all.Count == 13,
               "Americas Launcher: Vodka-RDNA and custom runners");
            Is(at(all, @"al\AmericasLauncher\sources\custom2\target\release").Name == "Tequila", "Americas Launcher: Tequila");

            // The compiler's copy in deps is what issue 359 installed into.
            Is(d.Identify(deps).Root == Path.Combine(root, build) &&
                   d.Identify(Path.Combine(root, @"al\AmericasLauncher\sources\vodka")).Root == Path.Combine(root, build) &&
                   d.Identify(Path.Combine(root, @"al\AmericasLauncher\sources\vodka\target")).Root ==
                       Path.Combine(root, build),
               "a Vodka build means target\\release, not deps");
            Is(d.Identify(FileAt(@"stray\target\release\deps\vodka.exe")) == null, "deps alone isn't an emulator");
            Is(d.All(data).Count == 13 && d.All(deps).Count == 1 && d.All(Path.Combine(root, "game")).Count == 0,
               "picking the launcher's folder finds all its emulators");

            // Building from source again makes the build the one that starts, and Vodka reads the release's mods first.
            FileAt(@"al\vodka\.al-release.txt", "exe=vodka.exe\r\nactive=0\r\n");
            all = d.Americas(data);
            Is(at(all, @"al\vodka").Spare && !at(all, build).Spare, "Americas Launcher: a newer build takes over");
            FileAt(@"al\vodka\mods\ViceHook.dll");
            var built = new Plan(d.Home, release, Mode.Install, new[] { at(all, build) }, new List<Addon>(), false, false);
            Is(built.Batch.Notes.Any(n => n.Contains(Path.Combine(root, @"al\vodka\mods"))) &&
                   built.Batch.Notes.Any(n => n.Contains("rebuild")),
               "a build says which mods folder comes first, and what a rebuild does");
            FileAt(@"al\vodka\.al-release.txt", @"exe=..\..\outside.exe");
            all = d.Americas(data);
            Is(all.Count == 13 && at(all, @"al\vodka").Spare && !at(all, build).Spare,
               "a release note that points outside its folder is ignored");
            FileAt(@"al\vodka\.al-release.txt", "exe=vodka.exe\r\nactive=1\r\n");

            // Folders and copies chosen in its settings.
            string own = FileAt(@"mine\vodka\vodka.exe");
            FileAt(@"mine\city\bin\larp.exe");
            FileAt(@"mine\other\bin\larp.exe");
            FileAt(@"runners\sources\vodka-rdna\target\release\larp.exe");
            FileAt(@"runners\sources\vodka-rdna\.al-exe.txt", @"target\release\larp.exe");
            string config = json("{\"CnfCommunityFolder\":\"" + Path.Combine(root, @"mine\city") + "\",\"CustomRunnersDir\":\"" +
                                 Path.Combine(root, "runners") + "\",\"LinkedRunners\":{\"vodka\":\"" + own +
                                 "\"},\"PlayerRunnerFolders\":[\"" + Path.Combine(root, @"mine\other") +
                                 "\",\"Z:\\gone\",7],\"CnfFolder\":\"\"}");
            FileAt(@"al\AmericasLauncher\config.json", config);
            all = d.Americas(data);
            Is(at(all, @"mine\city") != null && at(all, @"mine\other") != null && at(all, @"al\CNF-Larp") != null &&
                   at(all, @"al\CNF-Larp-Community") == null,
               "Americas Launcher: chosen folders replace the usual ones");
            Is(!at(all, @"mine\vodka").Spare && at(all, @"al\vodka").Spare, "Americas Launcher: your own copy starts");
            Is(at(all, @"runners\sources\vodka-rdna\target\release").Name == "VODKA-RDNA" && at(all, build) == null,
               "Americas Launcher: a moved runners folder, and a build with another program name");
            FileAt(@"al\AmericasLauncher\config.json", config.Substring(0, 40));
            FileAt(@"al\AmericasLauncher\config.json.bak", config);
            Is(at(d.Americas(data), @"mine\city") != null, "Americas Launcher: a damaged config.json falls back to its backup");

            // Portable: everything beside the launcher.
            FileAt(@"usb\AmericasLauncher.exe");
            FileAt(@"usb\portable.txt");
            FileAt(@"usb\LauncherData\AmericasLauncher\config.json", "{}");
            FileAt(@"usb\LauncherData\CNF-Larp-AMD\bin\larp.exe");
            Is(at(d.All(Path.Combine(root, @"usb\AmericasLauncher.exe")), @"usb\LauncherData\CNF-Larp-AMD") != null,
               "Americas Launcher: portable");

            // VIctory - Bogdy: mods beside its program, its own menu off and back on, and keys its engine leaves free.
            var bogdy = at(d.Americas(data), @"al\VIctoryBogdy");
            string menu = FileAt(@"al\VIctoryBogdy\mods\BogdyMenu.asi", "bogdy KEROSENE-VERSION:1.0.0:");
            string hook = FileAt(@"al\VIctoryBogdy\mods\ViceHook.dll", "its hook");
            FileAt(@"al\VIctoryBogdy\mods\Kerosene\settings.ini", "menu_key=auto\r\nghost_key=Num 9\r\n");
            Is(bogdy.Name == Discovery.Bogdy && bogdy.Family == "victory-darner" && bogdy.Loader == null && bogdy.Key == "F4",
               "VIctory - Bogdy layout");
            var one = new[] { bogdy };
            release = Pretend("0.14.5-alpha"); // Before Kerosene had keys of its own there.
            var p = new Plan(d.Home, release, Mode.Install, one, new List<Addon>(), false, false);
            Is(p.Batch.Warnings.Count(w => w.StartsWith("Turn off Bogdy Menu?")) == 1 && File.Exists(menu),
               "turning Bogdy Menu off is asked first");
            Apply(p);
            string set = Files.Text(bogdy.Settings);
            Is(File.Exists(bogdy.Asi) && !File.Exists(menu) && Files.Text(menu + ".off").StartsWith("bogdy"),
               "Kerosene replaces Bogdy Menu");
            Is(bogdy.Key == "F2" && set.Contains("menu_key=F2") && set.Contains("clean_key=F3") && set.Contains("ghost_key=Num 9") &&
                   !set.Contains("ghost_key=F4"),
               "VIctory - Bogdy's keys, keeping the player's own");
            Is(Files.Text(Path.Combine(d.Home, @"..\installs.txt")).Contains("|vd|" + bogdy.Mods + "|" + bogdy.Mods),
               "Kerosene's updater gets the mods folder of VIctory - Bogdy");
            Apply(new Plan(d.Home, release, Mode.Repair, one, new List<Addon>(), false, false));
            Apply(new Plan(d.Home, release, Mode.Remove, one, new List<Addon>(), false, false));
            Is(!File.Exists(bogdy.Asi) && File.Exists(menu) && !File.Exists(menu + ".off") && File.Exists(hook),
               "removing Kerosene turns Bogdy Menu back on");
        }

        // The installer's own updates, with a stand-in program (tests/Stub.cs) as the new version.
        static void CheckSelfUpdate(Release release)
        {
            byte[] next = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestStub.exe"));
            const string version = "99.0.1";
            string tag = "v" + version, listed = Files.Hash(next), digest = listed;
            var fetch = Release.Fetch;
            Release.Fetch = (address, max) =>
            {
                Is(address.StartsWith("https://github.com/ACDevkit/Kerosene-Installer/") ||
                       address == "https://api.github.com/repos/ACDevkit/Kerosene-Installer/releases/latest",
                   "the installer updates from its own releases");
                return address.EndsWith("latest") ? Files.Utf8.GetBytes("{\"tag_name\":\"" + tag + "\",\"assets\":[{\"name\":\"" + Desktop.FileName +
                                                                        "\",\"digest\":\"sha256:" + digest + "\"}]}")
                       : address.EndsWith("/Kerosene-Installer-" + version + "-SHA256SUMS.txt")
                           ? Files.Utf8.GetBytes(listed + "  " + Desktop.FileName + "\n")
                           : next;
            };
            // Another file than the new version: the same program with something after its end.
            Func<string, string> running = name =>
            {
                string file = Path.Combine(root, name, "Kerosene-Installer (1).exe");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, next.Concat(new byte[] { 1 }).ToArray());
                return file;
            };
            Func<string, int> count = file => Directory.GetFiles(Path.GetDirectoryName(file)).Length;
            try
            {
                var good = SelfUpdate.Newer();
                Is(good.Version == version && good.Download().Length == next.Length, "a newer installer is found and checked");
                foreach (string same in new[] { App.SetupVersion, "0.9.9" })
                {
                    tag = "v" + same;
                    Is(SelfUpdate.Newer() == null, "installer " + same + " isn't an update");
                }
                tag = "v99.0.1-beta";
                Block(() => SelfUpdate.Newer(), "an unknown installer release is refused");
                tag = "v" + version;
                digest = new string('0', 64);
                Block(() => SelfUpdate.Latest().Download(), "an installer whose checksums disagree is refused");
                digest = listed = new string('1', 64);
                Block(() => SelfUpdate.Latest().Download(), "a changed installer download is refused");
                digest = listed = Files.Hash(next);

                // Over a program that's running, as it is for real.
                string exe = running("self");
                string up = Guid.NewGuid().ToString("N");
                using (var started = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\KeroseneInstaller-Updated-" + up))
                using (var open = Process.Start(new ProcessStartInfo(exe, "--sleep " + up) { UseShellExecute = false }))
                {
                    try
                    {
                        // Windows still reads the file while a program starts, so it isn't moved before that's over.
                        Is(started.WaitOne(60000) && !open.HasExited, "the version to replace is running");
                        good.Apply(exe, next);
                        Is(Files.Digest(exe) == Files.Hash(next) && File.Exists(exe + ".old") && !File.Exists(exe + ".new"),
                           "the new version takes a running one's place");
                    }
                    finally
                    {
                        SelfUpdate.Stop(open);
                    }
                }
                SelfUpdate.CleanUp(exe);
                Is(count(exe) == 1, "the version before is cleaned up");
                File.WriteAllText(exe + ".old", "mine");
                SelfUpdate.CleanUp(exe);
                Is(Files.Text(exe + ".old") == "mine", "a file that isn't the installer's is never cleaned up");
                Block(() => good.Apply(exe, next), "a file that isn't the installer's is never replaced");
                Is(Files.Text(exe + ".old") == "mine", "it's still there");

                // A new version that closes, hangs or can't run: the old one goes back, and nothing is left behind.
                var wait = SelfUpdate.StartWait;
                SelfUpdate.StartWait = TimeSpan.FromSeconds(3);
                foreach (string mode in new[] { "quit", "hang" })
                {
                    exe = running(mode);
                    string before = Files.Digest(exe);
                    File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe), "stub.txt"), mode);
                    try
                    {
                        good.Apply(exe, next);
                        Is(false, "a new version that doesn't start is noticed: " + mode);
                    }
                    catch (IOException)
                    {
                        Is(Files.Digest(exe) == before && count(exe) == 2, "the old version goes back: " + mode);
                    }
                }
                SelfUpdate.StartWait = wait;
                exe = running("wrong");
                string kept = Files.Digest(exe);
                Block(() => good.Apply(exe, release.Payload("larp").Data["ViceHook.dll"]), "another program is never put in place");
                Is(Files.Digest(exe) == kept && count(exe) == 1, "a refused update changes nothing");

                // Signatures, on a real signed file: ViceHook's.
                string signed = Path.Combine(root, "signed.dll");
                File.WriteAllBytes(signed, release.Payload("larp").Data["ViceHook.dll"]);
                string publisher = Signature.Publisher(signed);
                Is(!String.IsNullOrEmpty(publisher), "a signed file's publisher is read");
                var changed = File.ReadAllBytes(signed);
                changed[changed.Length / 2] ^= 1;
                File.WriteAllBytes(signed, changed);
                Is(Signature.Publisher(signed) == null && Signature.Publisher(exe) == null, "a changed or unsigned file has no publisher");
                Is(SelfUpdate.SamePublisher(null, null) && SelfUpdate.SamePublisher(null, "A") && SelfUpdate.SamePublisher("A", "A") &&
                       !SelfUpdate.SamePublisher("A", null) && !SelfUpdate.SamePublisher("A", "B"),
                   "a signed installer only takes its own publisher's updates");
                Is(!SelfUpdate.Arrived(new string[0]) && !SelfUpdate.Arrived(new[] { "--updated", @"..\x" }) &&
                       SelfUpdate.Arrived(new[] { "--updated", Guid.NewGuid().ToString("N") }),
                   "only an update's own start counts as one");

            }
            finally
            {
                Release.Fetch = fetch;
            }
        }

        // The same ViceHook file with another version in its version details.
        static byte[] Stamp(byte[] file, int minor, int patch)
        {
            var copy = (byte[])file.Clone();
            for (int i = 0; i < copy.Length - 24; i++)
                if (copy[i] == 0xBD && copy[i + 1] == 4 && copy[i + 2] == 0xEF && copy[i + 3] == 0xFE && copy[i + 6] == 1)
                {
                    BitConverter.GetBytes((ushort)minor).CopyTo(copy, i + 8);
                    BitConverter.GetBytes((ushort)patch).CopyTo(copy, i + 14);
                    return copy;
                }
            throw new Exception("No version details in the ViceHook fixture.");
        }

        static byte[] Packed(string path, byte[] data)
        {
            var ms = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
                using (var o = zip.CreateEntry(path).Open()) o.Write(data, 0, data.Length);
            return ms.ToArray();
        }

        // ViceHook on its own, against a made-up newer release built from the real files.
        static void CheckHook(Release release)
        {
            var d = new Discovery(Path.Combine(root, "hook"));
            var stock = release.Payload("larp");
            byte[] dll = stock.Data["ViceHook.dll"], newer = Stamp(dll, 934, 4), loader = Stamp(stock.Loader, 934, 4);
            string had = HookRelease.VersionOf(dll);
            Is(Regex.IsMatch(had ?? "", @"^\d+\.\d+\.\d+$") && HookRelease.VersionOf(newer) == "0.934.4" &&
                   HookRelease.VersionOf(stock.Loader) == had && HookRelease.VersionOf(new byte[64]) == null &&
                   HookRelease.VersionOf(Release.Resource("icon.png")) == null,
               "ViceHook's version is read from the file");
            string main = "ViceHook-0.934.4-windows-x64.zip", side = "ViceHook-loader-0.934.4-x64.zip";
            var files = new Dictionary<string, byte[]> { { main, Packed("bin/ViceHook.dll", newer) },
                                                         { side, Packed("xinput1_4.dll", loader) } };
            var sums = files.ToDictionary(f => f.Key, f => Files.Hash(f.Value));
            string tag = "v0.934.4";
            var fetch = Release.Fetch;
            Release.Fetch = (address, max) =>
            {
                string name = address.Split('/').Last();
                Is(address.Contains("0x000NULL/vicehook"), "ViceHook comes from its own releases");
                return name == "latest"
                           ? Files.Utf8.GetBytes("{\"tag_name\":\"" + tag + "\",\"assets\":[" +
                                                 String.Join(",", sums.Select(s => "{\"name\":\"" + s.Key + "\",\"digest\":\"sha256:" + s.Value + "\"}")) + "]}")
                       : name.EndsWith(".sha256") ? Files.Utf8.GetBytes(sums[name.Substring(0, name.Length - 7)] + " *" + name.Substring(0, name.Length - 7) + "\n")
                                                  : files[name];
            };
            try
            {
                Target u_, t = d.Identify(FileAt(@"hooked\bin\larp-hook-fixture.exe"));
                Is(HookRelease.Latest().Check(t) == HookState.Missing, "a missing ViceHook is noticed");
                Apply(new Plan(d.Home, release, Mode.Install, new[] { t }, none, true));
                string asi = Files.Digest(t.Asi), settings = Files.Text(t.Settings);
                Is(HookRelease.VersionOf(t.Hook) == had && HookRelease.Latest().Check(t) == HookState.Older, "the one Kerosene came with is older");
                Plan.UpdateHook(d.Home, t, HookRelease.Latest()).Commit((n, s) => {}, CancellationToken.None);
                Is(Files.Digest(t.Hook) == Files.Hash(newer) && Files.Digest(t.Loader) == Files.Hash(loader) &&
                       Files.Digest(t.Asi) == asi && Files.Text(t.Settings) == settings,
                   "only ViceHook and its loader change");
                Is(Directory.GetFiles(Path.Combine(d.Home, "Backups"), "*.bak", SearchOption.AllDirectories)
                       .Any(f => Files.Digest(f) == Files.Hash(dll)),
                   "the old ViceHook is backed up");

                // Repairing Kerosene doesn't bring the older one back, and uninstalling still takes the newer one out.
                var repair = new Plan(d.Home, release, Mode.Repair, new[] { t }, none, true);
                Is(repair.Batch.Warnings.Count == 0 && repair.Batch.Notes.Any(n => n.StartsWith("Kept ViceHook 0.934.4")),
                   "repair keeps a newer ViceHook and says so");
                Apply(repair);
                Is(Files.Digest(t.Hook) == Files.Hash(newer) && Files.Digest(t.Loader) == Files.Hash(loader), "repair never downgrades ViceHook");
                Apply(new Plan(d.Home, release, Mode.Remove, new[] { t }, none, null));
                Is(!File.Exists(t.Hook) && !File.Exists(t.Loader) && !File.Exists(t.Asi), "uninstall removes the updated ViceHook");

                // An emulator that only a newer ViceHook knows.
                u_ = d.Identify(FileAt(@"hooked3\enginehook.exe"));
                FileAt(@"hooked3\mods\Kerosene.asi");
                Is(!HookRelease.Latest().TooOld(u_), "a ViceHook that knows EngineHook can go in");
                u_.NeedsHook = "0.934.5";
                Is(HookRelease.Latest().TooOld(u_), "one that doesn't know it yet is too old");
                Block(() => Plan.UpdateHook(d.Home, u_, HookRelease.Latest()), "and isn't put in");

                // Files that aren't the installer's, or aren't ViceHook's.
                var u = d.Identify(FileAt(@"hooked2\bin\larp-hook-two.exe"));
                File.WriteAllBytes(FileAt(@"hooked2\mods\ViceHook.dll"), Stamp(dll, 1, 0));
                string foreign = FileAt(@"hooked2\bin\xinput1_4.dll", "another loader");
                var latest = HookRelease.Latest();
                Is(latest.Check(u) == HookState.Older, "an older ViceHook is noticed");
                Plan.UpdateHook(d.Home, u, latest).Commit((n, s) => {}, CancellationToken.None);
                Is(latest.Check(u) == HookState.Current && Files.Text(foreign) == "another loader", "another program's loader is left alone");
                File.WriteAllText(u.Hook, "custom");
                Is(latest.Check(u) == HookState.Unknown, "a ViceHook without a version is unknown, not current");
                File.WriteAllBytes(u.Hook, Stamp(dll, 940, 0));
                Is(latest.Check(u) == HookState.Newer, "a newer ViceHook is never downgraded");

                files[main] = Packed("bin/ViceHook.dll", dll);
                Block(() => { var x = HookRelease.Latest().Dll; }, "a changed ViceHook download is refused");
                sums[main] = Files.Hash(files[main]);
                Block(() => { var x = HookRelease.Latest().Dll; }, "a ViceHook file with the wrong version is refused");
                tag = "nightly";
                Block(() => HookRelease.Latest(), "an unknown ViceHook release is refused");
            }
            finally
            {
                Release.Fetch = fetch;
            }
        }

        // The app's own Start menu and Installed apps entries, in the fixture folder and a registry key of the test's own.
        static void CheckDesktop()
        {
            string key = @"Software\KeroseneInstallerTests\" + Guid.NewGuid().ToString("N") + @"\";
            string source = Path.Combine(root, @"download\Kerosene-Installer (1).exe");
            Directory.CreateDirectory(Path.GetDirectoryName(source));
            File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, source);
            // A name with characters the clean-up command could trip over.
            string programs = Path.Combine(root, "A & B (100%) Programs"), start = Path.Combine(root, "Start");
            var app = new Desktop(programs, start, key, source);
            try
            {
                Is(!app.Installed && !app.Refresh() && !Directory.Exists(programs), "a download adds nothing by itself");
                app.Add();
                Is(Files.Digest(app.Exe) == Files.Digest(source) && !File.Exists(app.Exe + ".new"), "the app is copied and checked");
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic link = shell.CreateShortcut(app.Shortcut);
                Is(Files.CI.Equals((string)link.TargetPath, app.Exe) && ((string)link.Description).Contains("Kerosene"),
                   "the Start menu shortcut opens it");
                dynamic folder = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"))).NameSpace(start);
                dynamic file = folder.ParseName(Path.GetFileName(app.Shortcut));
                Is((string)file.ExtendedProperty("System.AppUserModel.ID") == Desktop.AppId, "the shortcut has the app's own ID");
                using (var entry = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(app.Uninstall))
                    Is((string)entry.GetValue("DisplayName") == "Kerosene Installer" &&
                           (string)entry.GetValue("DisplayVersion") == App.SetupVersion &&
                           (string)entry.GetValue("UninstallString") == "\"" + app.Exe + "\" --uninstall",
                       "Installed apps lists it and can uninstall it");
                using (var entry = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(app.AppPath))
                    Is((string)entry.GetValue("") == app.Exe, "Windows can start it by name");
                Is(!app.Refresh(), "the same version changes nothing");
                using (var more = File.Open(source, FileMode.Append)) more.WriteByte(0);
                Is(!app.Same && !app.Refresh() && Files.Digest(app.Exe) != Files.Digest(source), "a build that isn't signed changes nothing by itself");
                app.Publisher = f => f == source ? "A" : "B";
                Is(!app.Refresh(), "nor does another publisher's");
                app.Publisher = f => f == source ? "A" : null;
                dynamic old = shell.CreateShortcut(app.Shortcut);
                old.TargetPath = Path.Combine(root, "gone.exe");
                old.Description = "What 1.5.0 said";
                old.Save();
                Desktop.Replaced = null;
                Is(app.Refresh() && app.Same && Files.Digest(app.Exe) == Files.Digest(source), "opening a newer build updates the app on this PC");
                link = shell.CreateShortcut(app.Shortcut);
                Is(Files.CI.Equals((string)link.TargetPath, app.Exe) && (string)link.Description == App.AppAbout && Directory.GetFiles(start).Length == 1 && Desktop.Replaced == App.SetupVersion,
                   "its one shortcut opens the new one, and the app can say what it replaced");
                File.WriteAllText(app.Exe, "broken");
                Is(app.Refresh() && app.Same, "a broken copy is replaced");
                var self = new Desktop(programs, start, key, app.Exe);
                Is(self.Running && !self.Refresh(), "the app knows when it's the one on this PC");
                using (var entry = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(app.Uninstall, true)) entry.SetValue("DisplayVersion", "0.9.0");
                Is(self.Refresh() && !self.Refresh(), "after updating itself, Installed apps shows the new version");
                FileAt(@"A & B (100%) Programs\Kerosene Installer\mine.txt", "keep");
                FileAt(@"A & B (100%) Programs\Kerosene Installer\Kerosene-Installer.exe.old", "left");
                using (var after = app.Remove()) Is(after.WaitForExit(20000), "uninstall finishes");
                Is(!File.Exists(app.Exe + ".old"), "with what an update left");
                Is(!File.Exists(app.Exe) && !File.Exists(app.Shortcut) && File.Exists(Path.Combine(app.Folder, "mine.txt")) &&
                       Microsoft.Win32.Registry.CurrentUser.OpenSubKey(app.Uninstall) == null &&
                       Microsoft.Win32.Registry.CurrentUser.OpenSubKey(app.AppPath) == null,
                   "uninstall removes the app and leaves files it didn't make");
                File.Delete(Path.Combine(app.Folder, "mine.txt"));
                app.Add();
                using (var after = app.Remove()) after.WaitForExit(20000);
                Is(!Directory.Exists(app.Folder), "uninstall removes its empty folder");

                // Nothing half done: a Start menu that can't be written takes the rest back out.
                var stuck = new Desktop(programs, FileAt(@"not-a-folder", "file"), key, source);
                bool failed = false;
                try
                {
                    stuck.Add();
                }
                catch (Exception)
                {
                    failed = true;
                }
                Is(failed && !stuck.Installed && !Directory.Exists(stuck.Folder), "a failed add leaves nothing behind");
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(key.TrimEnd('\\'), false);
            }
        }

        static void Run()
        {
            var d = new Discovery(Path.Combine(root, "Local"));
            var release = new Release();
            var larp = release.Payload("larp");
            var vd = release.Payload("victory-darner");
            Is(larp.Loader != null && larp.Data.Count > 50 && vd.Data.Count > 50 && vd.Loader == null,
               "verified embedded release packages");
            Is(Release.Compare("0.14.0-alpha", "0.13.9") > 0 && Release.Compare("0.14.0", "0.14.0-alpha") > 0 &&
                   Release.Compare("0.14.0-alpha9", "0.14.0-alpha10") < 0,
               "release order");
            string exe = FileAt(@"LARP\bin\larp-setup-fixture.exe");
            string vok = FileAt(@"Vodka\vodka.exe");
            var a = d.Identify(exe);
            var b = d.Identify(vok);
            // Avoid interacting with a real emulator process if one is running.
            b.Exe = FileAt(@"Vodka\fixture-only.exe");
            Is(a.Name == "LARP" && a.Loader.EndsWith(@"bin\xinput1_4.dll") && !a.Installed, "LARP layout");
            Is(b.Name == "VODKA" && b.Loader == Path.Combine(b.Root, "xinput1_4.dll"), "VODKA layout");
            Is(d.Identify(FileAt(@"Nerr\runtime\bin\larp.exe")).Key == "F5", "Nerr controls");
            Is(d.Identify(FileAt(@"shadder\engine\shadder-foo-engine.exe")).Loader == null, "SHADDER loader");
            Is(d.Identify(FileAt(@"v\victory.exe")).Family == "victory-darner", "second package selection");
            Is(d.Identify(FileAt(@"game\unrelated.exe")) == null, "reject arbitrary folder");
            CheckAmericas(release);
            CheckDesktop();
            CheckHook(release);
            CheckSelfUpdate(release);
            Block(() => Files.Under(root, @"a\..\Kerosene.asi"), "parent traversal");
            Block(() => Files.Under(root, @"C:\unrelated"), "absolute destination");
            Block(() => Files.Under(root, @"a.txt:stream"), "alternate stream");
            Block(() => Addon.Open(Plugin(@"bad\ViceHook.asi")), "reserved plugin");
            Block(() => Addon.Open(FileAt(@"bad\test.asi", "wrong")), "invalid plugin");
            var one = Addon.Open(Plugin(@"first\Rain.asi"));
            Plugin(@"wrapped\clouds-1\mods\Clouds.asi");
            FileAt(@"wrapped\clouds-1\mods\Kerosene\addons\clouds\values.ini", "default");
            FileAt(@"wrapped\clouds-1\mods\README.md", "readme");
            var two = Addon.Open(Path.Combine(root, "wrapped"));
            Is(two.Data.Count == 2, "wrapped Workshop addon with data");
            Block(() => Addon.Validate(new[] { two, two }), "duplicate destinations");
            Plugin(@"denied\Plugin.asi");
            FileAt(@"denied\Kerosene\settings.ini", "bad");
            Block(() => Addon.Open(Path.Combine(root, "denied")), "prevent addon settings overwrite");
            Plugin(@"scripts\Unsafe.asi");
            FileAt(@"scripts\setup.bat");
            Block(() => Addon.Open(Path.Combine(root, "scripts")), "reject installer scripts");
            var targets = new[] { a, b };
            Block(() => new Plan(d.Home, release, Mode.Addons, targets, new List<Addon> { one }, true),
                  "addon only requires existing Kerosene");
            FileAt(@"LARP\mods\Kerosene\settings.ini", "language=fr-FR\r\nupdate_check=1\r\nnew_tags=0\r\n");
            string save = FileAt(@"LARP\mods\Kerosene\places.ini", "mine");
            string external = FileAt(@"Vodka\xinput1_4.dll", "previous");
            string originalData = FileAt(@"LARP\mods\Kerosene\addons\clouds\values.ini", "keep");
            var p = new Plan(d.Home, release, Mode.Install, targets, new List<Addon> { two }, false, true);
            Is(p.Batch.Warnings.Count == 1 && !File.Exists(a.Asi) && !Directory.Exists(d.Home),
               "loader conflict flagged without writes");
            FileAt(@"looks\Neon\theme.ini", "name = Neon Nights\r\nbanner_image = banner.png\r\n");
            FileAt(@"looks\Neon\banner.png", "picture");
            FileAt(@"looks\Neon\README.md", "ignored");
            var neon = (Theme)Dropped.Open(Path.Combine(root, @"looks\Neon"));
            Is(neon.Key == "dir:Neon/theme.ini" && neon.Name == "Neon Nights" && neon.Data.Count == 2, "theme folder");
            var flat = (Theme)Dropped.Open(FileAt(@"looks\Sunset.ini", "name = Sunset Strip\r\naccent = #FF5A1F\r\n"));
            Is(flat.Key == "Sunset.ini" && flat.Folder == null && flat.Name == "Sunset Strip", "single theme file");
            var gold = (Theme)Dropped.Open(Zip(@"looks\Gold-1.0.2.zip", "Kerosene/themes/Gold/theme.ini", "name = Gold",
                                            "Kerosene/themes/Gold/logo.png", "picture"));
            Is(gold.Key == "dir:Gold/theme.ini" && gold.Data.ContainsKey(@"Gold\logo.png"), "Theme Studio export ZIP");
            var lone = (Theme)Dropped.Open(Zip(@"looks\Lone-1.0.0.zip", "Lone/look.ini", "accent = #FFFFFF", "Lone/a.png", "p"));
            Is(lone.Key == "dir:Lone/theme.ini" && lone.Data.ContainsKey(@"Lone\theme.ini"), "a lone .ini becomes theme.ini");
            var zipped = (Addon)Dropped.Open(Zip(@"zips\Rocket.zip", "Rocket-1.0/mods/Rocket.asi", Pe(),
                                              "Rocket-1.0/mods/Kerosene/addons/rocket/values.ini", "speed=2",
                                              "Rocket-1.0/README.md", "readme"));
            Is(zipped.Name == "Rocket" && zipped.Data.Count == 2, "addon ZIP read in memory");
            Block(() => Dropped.Open(Zip(@"zips\escape.zip", "../escape.ini", "name = x")), "ZIP path traversal");
            Block(() => Dropped.Open(Zip(@"zips\script.zip", "Bad.asi", Pe(), "install.bat", "rem")), "ZIP installer script");
            FileAt(@"badtheme\theme.ini", "name = Bad");
            FileAt(@"badtheme\run.exe", "MZ");
            Block(() => Dropped.Open(Path.Combine(root, "badtheme")), "themes hold no programs");
            Block(() => Dropped.Open(FileAt(@"nothing\notes.txt", "hello")), "neither an addon nor a theme");
            Apply(p);
            Is(targets.All(t => t.Version == release.Tag && File.Exists(t.Hook) && File.Exists(t.Loader)),
               "batch install and version readback");
            Is(targets.All(t => Files.Digest(t.Asi) == Files.Hash(larp.Data["Kerosene.asi"])),
               "official ASI hash");
            Is(targets.All(t => !Plan.CheckEnabled(t) && Plan.CheckEnabled(t, true)) &&
                   Files.Text(a.Settings).Contains("language=fr-FR"),
               "update preferences and personal settings");
            Is(Files.Text(originalData) == "keep" && File.Exists(Path.Combine(b.Mods, "Clouds.asi")),
               "bundle addons while preserving existing data");
            Is(File.Exists(Path.Combine(p.Batch.Backup, "files.txt")), "backup index");
            var backup = Directory.GetFiles(p.Batch.Backup, "*.bak").Any(s => Files.Text(s) == "previous");
            Is(backup, "backup of existing loader");
            var single = new[] { a };
            var extra = new Plan(d.Home, release, Mode.Addons, single, new List<Addon> { one }, true, false);
            Is(extra.Batch.Changes.Count == 1 && extra.Batch.Changes[0].Path.EndsWith("Rain.asi"),
               "addon only changes plugins exclusively");
            Apply(extra);
            Is(!Plan.CheckEnabled(a) && Plan.CheckEnabled(a, true), "addon only preserves in-game choices");
            var repeat = new Plan(d.Home, release, Mode.Addons, single, new List<Addon> { one }, null);
            Is(repeat.Batch.Changes.Count == 0, "matching files left untouched");
            File.Delete(a.Hook);
            Apply(new Plan(d.Home, release, Mode.Repair, single, none, true, false));
            Is(File.Exists(a.Hook) && Plan.CheckEnabled(a) && !Plan.CheckEnabled(a, true),
               "repair missing dependency and change preferences");
            Block(() => new Plan(d.Home, release, Mode.Update, single, none, null), "skip current version");
            File.WriteAllText(a.Asi, "KEROSENE-VERSION:9.0.0:");
            a.Refresh();
            Block(() => new Plan(d.Home, release, Mode.Install, single, none, null), "prevent downgrades");
            File.WriteAllText(a.Asi, "KEROSENE-VERSION:" + release.Tag + ":custom");
            a.Refresh();
            Is(new Plan(d.Home, release, Mode.Install, single, none, null).Batch.Warnings.Count > 0,
               "custom build warning");
            var custom = new Plan(d.Home, release, Mode.Remove, single, none, null).Batch;
            Is(custom.Changes.Any(c => c.Path == a.Asi && c.Before != null && c.After == null) && custom.Changes.All(c => c.Path != a.Settings && c.Path != a.Hook) &&
                   custom.Warnings.Count == 0,
               "a custom build can be uninstalled");
            File.WriteAllText(a.Asi, "KEROSENE-VERSION:0.13.1-alpha:");
            Apply(new Plan(d.Home, release, Mode.Update, single, none, null));
            Is(a.Version == release.Tag && Files.Text(save) == "mine", "upgrade keeps personal files");
            Apply(new Plan(d.Home, release, Mode.Addons, single, none, null, null, new List<Theme> { neon, flat }, neon));
            string settings = Files.Text(a.Settings);
            Is(File.Exists(Path.Combine(a.Mods, @"Kerosene\themes\Neon\banner.png")) &&
                   File.Exists(Path.Combine(a.Mods, @"Kerosene\themes\Sunset.ini")) &&
                   settings.Contains("theme_file=dir:Neon/theme.ini") && settings.Contains("holiday_2026=1") &&
                   settings.Contains("language=fr-FR"),
               "themes installed, one worn, personal settings kept");
            File.WriteAllText(Path.Combine(root, @"looks\Neon\theme.ini"), "name = Neon Nights 2\r\n");
            var neon2 = (Theme)Dropped.Open(Path.Combine(root, @"looks\Neon"));
            Is(new Plan(d.Home, release, Mode.Addons, single, none, null, null, new List<Theme> { neon2 })
                   .Batch.Warnings.Any(s => s.Contains("Replace the theme")),
               "replacing an installed theme asks first");
            CheckWorkshop(d, release, a, b);
            var clash = (Theme)Dropped.Open(FileAt(@"clash\midnight_gold.ini", "name = Mine"));
            Block(() => new Plan(d.Home, release, Mode.Repair, single, none, null, null, new List<Theme> { clash }),
                  "a theme can't take the name of Kerosene's own");
            Apply(new Plan(d.Home, release, Mode.Remove, single, none, null));
            Is(!a.Installed && File.Exists(a.Hook) && File.Exists(a.Loader) && File.Exists(save) &&
                   File.Exists(Path.Combine(a.Mods, "Clouds.asi")),
               "shared uninstall preserves addons and loaders");
            File.Delete(Path.Combine(b.Mods, "Clouds.asi"));
            Apply(new Plan(d.Home, release, Mode.Remove, new[] { b }, none, null));
            Is(!b.Installed && Files.Text(external) == "previous" && !File.Exists(b.Hook),
               "restore original loader on last uninstall");
            var held = FileAt(@"held\scan.txt", "before");
            var scanned = new Batch(d.Home);
            scanned.Put(held, Files.Utf8.GetBytes("after"));
            var hold = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read);
            System.Threading.Tasks.Task.Delay(300).ContinueWith(_ => hold.Dispose());
            scanned.Commit((n, m) => {}, CancellationToken.None);
            Is(Files.Text(held) == "after", "a file a scanner holds for a moment is written once it's free");
            var batch = new Batch(d.Home);
            var mod = FileAt(@"batch\old.txt", "older");
            var add = Path.Combine(root, "batch", "new.txt");
            batch.Put(mod, Files.Utf8.GetBytes("newer"));
            batch.Put(add, Files.Utf8.GetBytes("added"));
            var stop = new CancellationTokenSource();
            try
            {
                batch.Commit(
                    (n, s) =>
                    {
                        if (n > 25)
                            stop.Cancel();
                    },
                    stop.Token);
            }
            catch (IOException e)
            {
                Is(e.Message.Contains("rolled back"), "cancellation reported");
            }
            Is(Files.Text(mod) == "older" && !File.Exists(add), "rollback restores originals");
            var fail = new Batch(d.Home);
            fail.Put(add, Files.Utf8.GetBytes("added"));
            fail.Put(mod, null);
            try
            {
                fail.Commit(
                    (n, s) =>
                    {
                        if (n == 100)
                            throw new IOException("simulated interruption");
                    },
                    CancellationToken.None);
            }
            catch (IOException e)
            {
                Is(e.Message.Contains("rolled back"), "interruption reported");
            }
            Is(Files.Text(mod) == "older" && !File.Exists(add),
               "interruption rollback after deletion and addition");
            var changed = new Batch(d.Home);
            changed.Put(mod, null);
            File.WriteAllText(mod, "external edit");
            try
            {
                changed.Commit((n, s) =>
                               {},
                               CancellationToken.None);
            }
            catch (IOException)
            {
            }
            Is(Files.Text(mod) == "external edit", "preserve edits made during review");
            CheckNews();
            NewerRelease(d);
        }
        [STAThread]
        public static int Main(string[] args)
        {
            // No game is open, whatever runs on this PC: tests\app starts a made-up vodka.exe at the same time.
            Target.Running = name => false;
            try
            {
                if (args.SequenceEqual(new[] { "--release-check" }))
                {
                    System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
                    Console.WriteLine(Release.Latest().Tag);
                    return 0;
                }
                if (args.SequenceEqual(new[] { "--app-check" }))
                {
                    // The published installer, for real: found, downloaded, checked, put in place of a copy and started. This
                    // holds the installer's own lock, so the new version says it runs and then waits, and no window opens.
                    System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
                    var latest = SelfUpdate.Latest();
                    var bytes = latest.Download();
                    string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app-check"), exe = Path.Combine(folder, Desktop.FileName);
                    Directory.CreateDirectory(folder);
                    using (var gate = new Mutex(false, @"Local\KeroseneSetup-Desktop"))
                    {
                        bool mine = gate.WaitOne(0);
                        File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, exe, true);
                        latest.Apply(exe, bytes);
                        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                            using (p) if (Files.CI.Equals(p.MainModule.FileName, exe))
                            {
                                SelfUpdate.Stop(p);
                            }
                        if (mine)
                            gate.ReleaseMutex();
                    }
                    Console.WriteLine(latest.Version + "  " + Files.Digest(exe) + "  signed by " + (Signature.Publisher(exe) ?? "nobody"));
                    SelfUpdate.CleanUp(exe);
                    File.Delete(exe);
                    Directory.Delete(folder);
                    return 0;
                }
                if (args.SequenceEqual(new[] { "--vicehook-check" }))
                {
                    System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
                    var hook = HookRelease.Latest();
                    Console.WriteLine(hook.Tag + "  ViceHook.dll " + Files.Hash(hook.Dll) + "  loader " + Files.Hash(hook.Loader));
                    var here = new Discovery(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                    foreach (var t in here.Find())
                        Console.WriteLine(t.Name + "  " + (HookRelease.VersionOf(t.Hook) ?? "-") + "  " + hook.Check(t));
                    return 0;
                }
                if (args.SequenceEqual(new[] { "--detect" }))
                {
                    var d = new Discovery(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                    foreach (var t in d.Find())
                        Console.WriteLine(t.Name + "  " + (t.Version ?? "fresh") + "  " + t.Key);
                    return 0;
                }
                // Build.ps1 runs parts of this side by side: "--main", and "--launchers" with the names of some.
                if (!args.Contains("--launchers"))
                    Run();
                if (!args.Contains("--main"))
                    CheckLaunchers(args.Where(a => !a.StartsWith("-")).ToArray());
                Console.WriteLine("Passed " + passed + " checks");
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
            finally
            {
                string full = Path.GetFullPath(root);
                if (Directory.Exists(full) && Path.GetDirectoryName(full) == dist.TrimEnd('\\') &&
                    System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(full),
                                                                 @"^fixture-[0-9a-f]{32}$"))
                    Directory.Delete(full, true);
            }
        }
    }
}
