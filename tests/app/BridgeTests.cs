using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // Real installs through the bridge, asked for the way the page asks, on made-up PCs in throwaway folders. Nothing of
    // this PC's is looked at or changed, and nothing goes online. Run by Build.ps1 -Test.
    static partial class BridgeTests
    {
        static readonly string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixture-" + Guid.NewGuid().ToString("N"));
        static readonly byte[] seed = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        static readonly Encoding latin = Encoding.GetEncoding(28591);
        static readonly Dictionary<string, byte[]> served = new Dictionary<string, byte[]>(), hook = new Dictionary<string, byte[]>();
        static int passed;
        [ThreadStatic] static bool running;  // whether the game runs, for the test that asks
        static readonly string Built = Release.Bundled.Split('-')[0];  // the Kerosene that's built in, without -alpha

        static void Is(bool ok, string name)
        {
            if (!ok)
                throw new Exception("Failed: " + name);
            lock (served) passed++;
        }

        sealed class Pc
        {
            public readonly string At;
            public readonly Discovery Found;
            public readonly Bridge Bridge;
            public Dictionary<string, object>[] Emulators;
            readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 1 << 26 };

            public Pc(string name, params string[] programs)
            {
                At = Path.Combine(root, name);
                foreach (string p in programs)
                    Put(@"Games\" + p, "x");
                Found = new Discovery(Path.Combine(At, "la")) { Roaming = Path.Combine(At, "ra"), Places = new[] { Path.Combine(At, "Games") }, Env = k => null };
                Bridge = new Bridge(Found);
                Take(Ask("scan"));
                Is(Emulators.Length == programs.Length, name + ": the emulators are found");
            }
            // The same PC, with the app opened again.
            public Pc(Pc before)
            {
                At = before.At;
                Found = before.Found;
                Bridge = new Bridge(Found);
                Take(Ask("scan"));
            }
            public string Hub()
            {
                return new Finds(Found.Home).Hub;
            }
            public string Put(string path, string text)
            {
                string p = Path.Combine(At, path);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllText(p, text);
                return p;
            }
            public void Take(Dictionary<string, object> answer)
            {
                Emulators = ((object[])answer["emulators"]).Cast<Dictionary<string, object>>().OrderBy(e => (int)e["id"]).ToArray();  // the order it finds them in changes
            }
            public Dictionary<string, object> Json(object answer)
            {
                return (Dictionary<string, object>)json.DeserializeObject(json.Serialize(answer));
            }
            // Through JSON both ways, as between the page and the window.
            public Dictionary<string, object> Ask(string what, string more = "{}")
            {
                var m = (Dictionary<string, object>)json.DeserializeObject(more);
                return json.DeserializeObject(json.Serialize(Bridge.Answer(what, m, ""))) as Dictionary<string, object>;
            }
            public string Refused(string what, string more = "{}")
            {
                try
                {
                    Ask(what, more);
                }
                catch (Exception e)
                {
                    return e.Message;
                }
                return null;
            }
            public Dictionary<string, object> Review(string mode, string more = "", string on = "0")
            {
                return Ask("review", "{\"mode\":\"" + mode + "\",\"targets\":[" + on + "]" + more + "}");
            }
            public Dictionary<string, object> Commit(Dictionary<string, object> review)
            {
                var a = Ask("commit", "{\"plan\":" + review["plan"] + "}");
                Take(a);
                Is(!Bridge.Busy, "it's idle again");
                return a;
            }
            public void Do(string mode, string more = "", string on = "0")
            {
                var a = Commit(Review(mode, more, on));
                Is((bool)a["done"], mode + " works: " + a["error"]);
            }
            public string Mods(int i = 0)
            {
                return (string)Emulators[i]["mods"];
            }
            public string State(int i = 0)
            {
                return (string)Emulators[i]["state"];
            }
            // Every file but the app's own backups and notes.
            public string Snap()
            {
                return String.Join("\n", Directory.EnumerateFiles(At, "*", SearchOption.AllDirectories)
                                             .Where(f => !f.StartsWith(Found.Home, StringComparison.OrdinalIgnoreCase)).OrderBy(f => f).Select(f => f + "|" + Files.Digest(f)));
            }
            // As if an older Kerosene had been installed.
            public void Age(int i = 0)
            {
                string asi = Path.Combine(Mods(i), "Kerosene.asi");
                File.WriteAllBytes(asi, latin.GetBytes(latin.GetString(File.ReadAllBytes(asi)).Replace("KEROSENE-VERSION:" + Built, "KEROSENE-VERSION:0.14.5")));
                Take(Ask("scan"));
                Is(State(i) == "update", "an older copy is offered the update");
            }
        }
        static object[] L(object l)
        {
            return (object[])l;
        }

        static void Whole()
        {
            var pc = new Pc("whole", @"LARP\bin\larp-fixture.exe", @"Vodka\vodka.exe");
            string clean = pc.Snap();
            var r = pc.Review("install", "", "0,1");
            Is(L(r["changes"]).Length > 100 && pc.Snap() == clean, "a review writes nothing");
            Is(L(new JavaScriptSerializer { MaxJsonLength = 1 << 26 }.DeserializeObject(new JavaScriptSerializer { MaxJsonLength = 1 << 26 }.Serialize(pc.Bridge.Answer("licences", null, "")))).Cast<Dictionary<string, object>>().Select(x => (string)x["name"] + ((string)x["text"]).Contains("opyright")).SequenceEqual(
               "Kerosene ViceHook Third_parties SDL3 ViceHook_notice Fonts WebView2 Icons".Split(' ').Select(n => n.Replace('_', ' ') + true)), "every licence it carries can be read");
            Is(pc.Refused("commit", "{\"plan\":" + ((int)r["plan"] + 1) + "}") != null && pc.Refused("commit") != null && pc.Snap() == clean, "only the plan that was shown can be done");
            var seen = new List<int>();
            pc.Bridge.Progress = (p, f) => seen.Add(p);
            var a = pc.Commit(r);
            Is((bool)a["done"] && pc.State(0) == "ready" && pc.State(1) == "ready", "Kerosene installs on two emulators at once");
            Is(seen.Count > 20 && seen.SequenceEqual(seen.OrderBy(x => x)) && seen.Last() == 100, "progress only goes up, to 100");
            Is(L(r["changes"]).Cast<Dictionary<string, object>>().All(c => File.Exists((string)c["path"])), "every file it listed is there");
            string done = pc.Snap();
            Is(pc.Refused("commit", "{\"plan\":" + r["plan"] + "}") != null && pc.Snap() == done, "a plan is done once");
            File.AppendAllText(Path.Combine(pc.Mods(), "ViceHook.dll"), "broken");
            string own = Path.Combine(pc.Mods(), @"Kerosene\settings.ini"), was = File.Exists(own) ? File.ReadAllText(own) : "";
            File.WriteAllText(own, was + "my_own=7\r\n");
            Is(L(List(pc, "backups", "{}")).Length == 0, "a first install replaces nothing, so there's no backup to show");
            pc.Do("repair");
            var kept = L(List(pc, "backups", "{}")).Cast<Dictionary<string, object>>().ToArray();
            Is(kept.Length == 1 && (int)kept[0]["files"] > 0 && L(kept[0]["names"]).Length == 1, "a repair keeps what it replaced, and says for which emulator");
            Is(HookRelease.VersionOf(Path.Combine(pc.Mods(), "ViceHook.dll")) != null && pc.Snap().Contains(Files.Digest(own)) && File.ReadAllText(own).Contains("my_own=7"), "repairing keeps the player's settings");
            pc.Age(1);
            Is(pc.State(0) == "ready", "the other one stays as it is");
            pc.Do("update", "", "1");
            Is(pc.State(1) == "ready" && pc.Snap().Split('\n').Where(l => l.Contains(@"\Vodka\")).SequenceEqual(done.Split('\n').Where(l => l.Contains(@"\Vodka\"))), "updating gives the same files as a fresh install");
            pc.Do("remove", "", "0,1");
            kept = L(List(pc, "backups", "{}")).Cast<Dictionary<string, object>>().ToArray();
            Is(L(kept[0]["names"]).Length == 2 && (string)kept[0]["version"] != "" && kept.Select(k => (string)k["when"]).SequenceEqual(kept.Select(k => (string)k["when"]).OrderByDescending(w => w, StringComparer.Ordinal)), "newest first, with the version of Kerosene that was there");
            Is(pc.State(0) == "none" && pc.State(1) == "none" && !File.Exists(Path.Combine(pc.Mods(0), "ViceHook.dll")) && File.ReadAllText(own).Contains("my_own=7"), "uninstalling leaves the settings");
        }

        static void Cancelled()
        {
            var pc = new Pc("cancelled", @"Vodka\vodka.exe");
            pc.Do("install");
            pc.Age();
            foreach (int when in new[] { 5, 60 })
            {
                string before = pc.Snap();
                pc.Bridge.Progress = (p, f) =>
                {
                    Is(pc.Bridge.Busy, "it says it's busy while it writes");
                    if (p >= when)
                        pc.Ask("cancel");
                };
                // Something to undo in both halves.
                File.AppendAllText(Path.Combine(pc.Mods(), "ViceHook.dll"), "old");
                before = pc.Snap();
                var a = pc.Commit(pc.Review("update"));
                Is(!(bool)a["done"] && (bool)a["cancelled"] && L(a["stuck"]).Length == 0 && pc.Snap() == before && pc.State() == "update", "cancelling at " + when + "% puts every file back");
            }
            pc.Bridge.Progress = (p, f) => {};
            pc.Ask("cancel");
            pc.Do("update");
            Is(pc.State() == "ready", "a cancel with nothing running stops nothing later");
        }

        static void InUse()
        {
            var pc = new Pc("inuse", @"Vodka\vodka.exe");
            var r = pc.Review("install");
            string last = (string)((Dictionary<string, object>)L(r["changes"]).Last())["path"], before = pc.Snap();
            FileStream held = null;
            pc.Bridge.Progress = (p, f) =>
            {
                if (p > 40 && held == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(last));
                    held = new FileStream(last, FileMode.Create, FileAccess.Write, FileShare.None);
                }
            };
            var a = pc.Commit(r);
            held.Dispose();
            File.Delete(last);
            Is(!(bool)a["done"] && !(bool)a["cancelled"] && ((string)a["error"]).Length > 0 && !((string)a["error"]).Contains("rolled back") && pc.Snap() == before, "a file in the way undoes all of it");

            pc.Bridge.Progress = (p, f) => {};
            pc.Do("install");
            pc.Age();
            r = pc.Review("update");
            File.AppendAllText(Path.Combine(pc.Mods(), "Kerosene.asi"), "changed");
            before = pc.Snap();
            a = pc.Commit(r);
            Is(!(bool)a["done"] && pc.Snap() == before, "a file that changed since the review stops it");

            using (File.Open(Path.Combine(pc.Mods(), "Kerosene.asi"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is((pc.Refused("review", "{\"mode\":\"update\",\"targets\":[0]}") ?? "").Contains("Close the game"), "an open game is noticed first");
        }

        static void Stuck()
        {
            var pc = new Pc("stuck", @"Vodka\vodka.exe");
            pc.Do("install");
            pc.Age();
            File.AppendAllText(Path.Combine(pc.Mods(), "ViceHook.dll"), "old");
            string asi = Path.Combine(pc.Mods(), "Kerosene.asi");
            pc.Bridge.Progress = (p, f) =>
            {
                if (f != "Verified Kerosene.asi")
                    return;
                File.AppendAllText(asi, "someone else");
                pc.Ask("cancel");
            };
            var a = pc.Commit(pc.Review("update"));
            Is(!(bool)a["done"] && L(a["stuck"]).Length == 1 && Files.CI.Equals((string)L(a["stuck"])[0], asi) && (bool)a["backup"], "a file that can't go back is named");
        }

        static void Mods()
        {
            var pc = new Pc("mods", @"Vodka\vodka.exe");
            Is(L(Raw(pc, "catalog")).Length == 4, "the Workshop's list loads, without what was taken off");
            pc.Do("install", ",\"items\":[\"test-theme\"]");
            Is(L(pc.Emulators[0]["items"]).Cast<Dictionary<string, object>>().Any(i => (string)i["ws"] == "test-theme"), "a theme goes in with Kerosene");
            string before = pc.Snap();
            pc.Do("addons", ",\"items\":[\"test-addon\"]");
            Is(File.Exists(Path.Combine(pc.Mods(), "TestAddon.asi")), "an addon is added");
            string mine = Path.Combine(pc.Mods(), "Mine.asi");
            File.WriteAllText(mine, "my own");
            pc.Do("addons", ",\"remove\":[\"test-addon\"]");
            Is(!File.Exists(Path.Combine(pc.Mods(), "TestAddon.asi")) && File.Exists(mine) && L(pc.Emulators[0]["items"]).Cast<Dictionary<string, object>>().Any(i => (string)i["ws"] == "test-theme"),
               "and removed again, with the other mods left alone");
            Is(pc.Refused("review", "{\"mode\":\"addons\",\"targets\":[0]}") != null && pc.Refused("review", "{\"mode\":\"addons\",\"targets\":[0],\"items\":[\"nothing\"]}") != null, "nothing, or something unknown, isn't added");
        }
        static object Raw(Pc pc, string ask)
        {
            var j = new JavaScriptSerializer { MaxJsonLength = 1 << 26 };
            return j.DeserializeObject(j.Serialize(pc.Bridge.Answer(ask, new Dictionary<string, object>(), "")));
        }

        static void Hook()
        {
            var pc = new Pc("hook", @"Vodka\vodka.exe");
            pc.Do("install");
            string before = Files.Digest(Path.Combine(pc.Mods(), "Kerosene.asi"));
            Is(pc.Refused("hookupdate", "{\"target\":0}") != null, "ViceHook is checked before it's changed");
            Is((string)pc.Ask("hook", "{\"target\":0}")["state"] == "Older", "a newer ViceHook is noticed");
            var a = pc.Ask("hookupdate", "{\"target\":0}");
            pc.Take(a);
            Is((bool)a["done"] && (string)pc.Emulators[0]["hook"] == "9.9.9" && Files.Digest(Path.Combine(pc.Mods(), "Kerosene.asi")) == before, "ViceHook updates on its own");
            pc.Do("remove");
            Is(!File.Exists(Path.Combine(pc.Mods(), "ViceHook.dll")), "and still goes with Kerosene");
        }

        static void Asking()
        {
            var pc = new Pc("asking", @"Vodka\vodka.exe");
            foreach (string bad in new[] { "{\"mode\":\"2\",\"targets\":[0]}", "{\"mode\":\"install, update\",\"targets\":[0]}", "{\"mode\":\"install\",\"targets\":[9]}",
                                           "{\"mode\":\"install\",\"targets\":[\"C:\\\\\"]}", "{\"mode\":\"install\"}", "{\"mode\":\"install\",\"targets\":[]}" })
                Is(pc.Refused("review", bad) != null, "refused: " + bad);
            Is(pc.Refused("commit", "{\"plan\":0}") != null && pc.Refused("open", "{\"link\":\"https://example.com\"}") != null && pc.Refused("format") != null, "nothing outside the list");
            var r = pc.Review("install");
            Is(pc.Refused("review", "{\"mode\":\"repair\",\"targets\":[0]}") != null && pc.Refused("commit", "{\"plan\":" + r["plan"] + "}") != null, "a refused review takes the one before with it");
        }

        // A signed Workshop list, and a newer ViceHook release, served from memory.
        static void Serve()
        {
            Func<string, byte[], object> file = (path, b) =>
            {
                served["files/" + Files.Hash(b)] = b;
                return new Dictionary<string, object> { { "path", path }, { "sha256", Files.Hash(b) }, { "size", b.Length } };
            };
            var pe = new byte[128];
            pe[0] = 77; pe[1] = 90; pe[60] = 64; pe[64] = 80; pe[65] = 69; pe[68] = 0x64; pe[69] = 0x86; pe[87] = 32;
            Func<string, string, object, object> item = (id, type, f) => new Dictionary<string, object> {
                { "id", id }, { "type", type }, { "name", id }, { "author", "Tests" }, { "summary", "x" }, { "version", "1.0.0" }, { "downloads", 1 }, { "files", new[] { f } } };
            var cam = (Dictionary<string, object>)item("test-cam", "addon", file("TestCam.asi", pe));
            cam["requires"] = new[] { "kerosene >= 0.15.0-alpha", "test-addon >= 1.0", "?other" };
            cam["featured"] = true;
            cam["page"] = "https://kerosene.gg/workshop/test-cam";
            var pack = (Dictionary<string, object>)item("test-pack", "theme", null);
            pack["files"] = new[] { file("day.ini", Files.Utf8.GetBytes("name = Day\r\n")), file("dusk.ini", Files.Utf8.GetBytes("accent = ff0000\r\n")) };
            var list = Files.Utf8.GetBytes(new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
                { "kerosene_workshop", 1 }, { "sequence", 5 }, { "base", Workshop.Base }, { "revoked", new[] { new { id = "test-gone", version = "*", reason = "It crashed the game." } } },
                { "items", new[] { cam, pack, item("test-gone", "theme", file("a.ini", Files.Utf8.GetBytes("name = A\r\n"))), item("test-theme", "theme", file("a.ini", Files.Utf8.GetBytes("name = A\r\n"))), item("test-addon", "addon", file("TestAddon.asi", pe)) } } }));
            served["index.json"] = list;
            served["index.json.sig"] = Files.Utf8.GetBytes(BitConverter.ToString(Ed25519.Sign(list, seed)).Replace("-", "").ToLowerInvariant());
            Workshop.Keys.Add(Ed25519.PublicKey(seed));
            Workshop.Get = (rel, max, why) => served[rel];

            var package = new Release().Payload("larp");
            string assets = "";
            foreach (var z in new[] { Tuple.Create("ViceHook-9.9.9-windows-x64.zip", "bin/ViceHook.dll", package.Data["ViceHook.dll"]),
                                      Tuple.Create("ViceHook-loader-9.9.9-x64.zip", "xinput1_4.dll", package.Loader) })
            {
                var dll = (byte[])z.Item3.Clone();
                int at = latin.GetString(dll).IndexOf("\u00BD\u0004\u00EF\u00FE\0\0\u0001\0", StringComparison.Ordinal);
                if (at > 0)
                    foreach (int part in new[] { 8, 10, 14 })
                    {
                        dll[at + part] = 9;
                        dll[at + part + 1] = 0;
                    }
                using (var ms = new MemoryStream())
                {
                    using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                        using (var s = zip.CreateEntry(z.Item2).Open()) s.Write(dll, 0, dll.Length);
                    hook[z.Item1] = ms.ToArray();
                }
                hook[z.Item1 + ".sha256"] = Files.Utf8.GetBytes(Files.Hash(hook[z.Item1]) + "  " + z.Item1 + "\n");
                assets += (assets == "" ? "" : ",") + "{\"name\":\"" + z.Item1 + "\",\"digest\":\"sha256:" + Files.Hash(hook[z.Item1]) + "\"}";
            }
            hook["latest"] = Files.Utf8.GetBytes("{\"tag_name\":\"v9.9.9\",\"assets\":[" + assets + "]}");
            Release.Fetch = (address, max) => address.Contains("ACDevkit/Kerosene-Installer/") ? FetchApp(address, max) : address.Contains("0x000NULL/vicerpf") ? FetchVicerpf(address) : address.EndsWith("Kerosene/releases/latest") ? Files.Utf8.GetBytes("{\"tag_name\":\"v" + Release.Bundled + "\",\"assets\":[]}") : hook[address.Split('/').Last()];
        }

        // With names of tests: only those. "all" is the same as none.
        static int Main(string[] args)
        {
            Target.Running = name => running;
            Quicker();
            Directory.CreateDirectory(root);
            try
            {
                Serve();
                var all = new Action[] { Whole, Cancelled, InUse, Stuck, Play, Kinds, Finding, Homes, Mods, Hook, Asking, Points, Switching, GoingBack, Choosing, Bringing, Dropping, Others, Renewing, Staying, Shopping, Launching };
                var after = new Action[] { Rebuilding, FetchingVicerpf };  // they start many programs, and Play counts on the time one takes
                Func<Action, bool> asked = t => args.Length == 0 || args[0] == "all" || args.Contains(t.Method.Name);
                var wrong = new List<string>();
                Action<Action> run = test =>
                {
                    try
                    {
                        test();
                    }
                    catch (Exception e)
                    {
                        lock (wrong) wrong.Add(test.Method.Name + ": " + e);
                    }
                };
                foreach (var some in new[] { all, after })
                    Parallel.ForEach(some.Where(asked).ToArray(), new ParallelOptions { MaxDegreeOfParallelism = 4 }, run);
                wrong.ForEach(Console.WriteLine);
                Console.WriteLine((wrong.Count > 0 ? wrong.Count + " failed, " : "") + "Passed " + passed + " bridge checks");
                return wrong.Count;
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
