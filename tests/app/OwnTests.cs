using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // The player's own addons and themes, from made-up files into made-up installs.
    static partial class BridgeTests
    {
        static string Zipped(string at, params object[] pairs)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(at));
            using (var zip = new ZipArchive(File.Create(at), ZipArchiveMode.Create))
                for (int i = 0; i < pairs.Length; i += 2)
                    using (var s = zip.CreateEntry((string)pairs[i]).Open())
                    {
                        var b = pairs[i + 1] as byte[] ?? Encoding.UTF8.GetBytes((string)pairs[i + 1]);
                        s.Write(b, 0, b.Length);
                    }
            return at;
        }

        static void Bringing()
        {
            var pc = new Pc("own", @"Vodka\vodka.exe", @"LARP\bin\larp-fixture.exe");
            int v = Array.FindIndex(pc.Emulators, e => ((string)e["mods"]).Contains("Vodka")), o = 1 - v;
            pc.Do("install", ",\"items\":[\"test-addon\"]", v.ToString());
            string mods = pc.Mods(v), ini = Path.Combine(mods, @"Kerosene\settings.ini"), from = Path.Combine(root, "own files");
            var j = new JavaScriptSerializer();
            var list = new List<string>();  // what the page has on its list
            Func<string[], Dictionary<string, object>> bring = paths =>
            {
                var a = (Dictionary<string, object>)j.DeserializeObject(j.Serialize(pc.Bridge.Bring(new Dictionary<string, object> { { "keep", list.ToArray() } }, paths)));
                list = list.Union(L(a["added"]).Select(x => (string)((Dictionary<string, object>)x)["id"])).ToList();
                return a;
            };
            Func<Dictionary<string, object>, string> why = a => String.Join("\n", L(a["refused"]).Select(x => (string)((Dictionary<string, object>)x)["why"]));
            Func<Dictionary<string, object>, Dictionary<string, object>[]> added = a => L(a["added"]).Cast<Dictionary<string, object>>().ToArray();
            Func<string> mine = () => ",\"own\":" + j.Serialize(list);
            Func<string, byte[], string> file = (name, b) =>
            {
                string at = Path.Combine(from, name);
                Directory.CreateDirectory(Path.GetDirectoryName(at));
                File.WriteAllBytes(at, b);
                return at;
            };
            Func<string, bool> has = f => File.Exists(Path.Combine(mods, f));
            Func<Dictionary<string, object>, string, string> says = (x, k) => String.Join("\n", L(x[k]).Cast<string>());

            Action<string, string> ask = (what, more) => pc.Emulators = L(List(pc, what, more)).Cast<Dictionary<string, object>>().OrderBy(e => (int)e["id"]).ToArray();

            // One of each kind.
            string cam = Path.GetDirectoryName(file(@"Cam pack\cam.asi", AddonFile("io.x.cam", "Cam", "1.0", "io.x.lib >= 1.2")));
            file(@"Cam pack\cam\shots.json", Encoding.UTF8.GetBytes("{}"));
            string lib = Zipped(Path.Combine(from, "Library-2.0.1.zip"), "Library/mods/lib.asi", AddonFile("io.x.lib", "The Library", "2.0.1"), "Library/README.md", "hello");
            string night = Zipped(Path.Combine(from, "Night-1.0.0.zip"), "Kerosene/themes/Night/theme.ini", "name = Night Drive\n", "Kerosene/themes/Night/bg.png", "p");
            string flat = file("mint.ini", Encoding.UTF8.GetBytes("name = Mint\n"));
            string before = pc.Snap();
            var all = bring(new[] { cam, lib, night, flat });
            Is(why(all) == "" && added(all).Select(x => x["name"] + "|" + x["type"] + "|" + x["version"] + "|" + x["from"] + "|" + x["files"]).SequenceEqual(new[] {
                   "Cam|addon|1.0|Cam pack|2", "The Library|addon|2.0.1|Library-2.0.1.zip|1", "Night Drive|theme||Night-1.0.0.zip|2", "Mint|theme||mint.ini|1" }), "a folder, ZIPs and a theme file are read: " + j.Serialize(all));
            Is(!j.Serialize(all).Contains("own files"), "the page isn't told where they are");
            Is(pc.Snap() == before, "and nothing is written");
            string again = list[0];
            File.WriteAllBytes(Path.Combine(cam, "cam.asi"), AddonFile("io.x.cam", "Cam", "1.1", "io.x.lib >= 1.2"));
            Is((string)added(bring(new[] { cam }))[0]["id"] == again && list.Count == 4, "the same one again takes its place");
            Directory.Delete(cam, true);  // what was checked is what's written, also when the files are gone

            var r = pc.Review("addons", mine(), v.ToString());
            Is(L(r["changes"]).Length == 6 && pc.Snap() == before && says(r, "notes") == "" && says(r, "warnings") == "", "the review shows six files: " + j.Serialize(r));
            Is((bool)pc.Commit(r)["done"], "they're installed");
            Is(has("cam.asi") && has(@"cam\shots.json") && has("lib.asi") && !has("README.md") && has(@"Kerosene\themes\Night\theme.ini") && has(@"Kerosene\themes\Night\bg.png") && has(@"Kerosene\themes\mint.ini"), "each where Kerosene looks for it");
            Is(Switches.Of(Path.Combine(mods, "cam.asi")).Version == "1.1", "as it was read last");
            Func<string, Dictionary<string, object>> item = name => L(pc.Emulators[v]["items"]).Cast<Dictionary<string, object>>().Single(i => (string)i["name"] == name);
            Is(item("Cam")["ws"] == null && (string)item("Cam")["sw"] == "yes" && item("Night Drive")["ws"] == null && !(bool)item("Night Drive")["kit"], "and on the list of mods");
            ask("wear", "{\"target\":" + v + ",\"look\":\"dir:Night/theme.ini\"}");
            Is((bool)item("Night Drive")["worn"], "Kerosene can start in it");

            // A newer one over it, with the old one kept.
            list.Clear();
            string old = Files.Digest(Path.Combine(mods, "cam.asi"));
            string newer = file("cam.asi", AddonFile("io.x.cam", "Cam", "2.0"));
            Is(why(bring(new[] { newer })) == "", "a single .asi is read");
            ask("switch", "{\"target\":" + v + ",\"file\":\"cam.asi\",\"on\":false}");
            r = pc.Review("addons", mine(), v.ToString());
            Is(says(r, "warnings").Contains("cam.asi") && says(r, "notes").Contains("switched off") && L(r["changes"]).Length == 1, "replacing one is said first");
            Is((bool)pc.Commit(r)["done"] && Switches.Of(Path.Combine(mods, "cam.asi")).Version == "2.0" && has(@"cam\shots.json"), "it's replaced, its data stays");
            Is(Directory.EnumerateFiles(pc.Found.Home, "*", SearchOption.AllDirectories).Any(f => Files.Digest(f) == old), "and the old one is in the backup");

            // With Kerosene itself, on another emulator, and with something from the Workshop.
            r = pc.Review("install", mine() + ",\"items\":[\"test-theme\"]", o.ToString());
            Is((bool)pc.Commit(r)["done"] && File.Exists(Path.Combine(pc.Mods(o), "cam.asi")) && pc.State(o) == "ready", "they go in along with Kerosene");

            // What an addon needs.
            list.Clear();
            bring(new[] { file("trick.asi", AddonFile("io.x.trick", "Trick", "1", "io.x.lib", "io.x.cam", "io.x.none >= 2")) });
            Is(says(pc.Review("addons", mine(), v.ToString()), "notes") == "Trick needs io.x.none, which isn’t in VODKA. It starts once that’s installed.", "what's missing is said: " + says(pc.Review("addons", mine(), v.ToString()), "notes"));

            // Refused when it's read. The good one of them is taken.
            before = pc.Snap();
            list.Clear();
            var bad = bring(new[] { file("setup.exe", new byte[200]), file("notes.txt", new byte[3]), Zipped(Path.Combine(from, "up.zip"), "../up.ini", "name = x"), Zipped(Path.Combine(from, "run.zip"), "a.asi", AddonFile("a", "A", "1"), "install.bat", "x"),
                                    file("broken.zip", new byte[90]), file("Kerosene.asi", AddonFile("k", "K", "1")), file("xinput1_4.asi", AddonFile("k", "K", "1")), file("text.asi", new byte[300]), Path.Combine(from, "gone.zip"), Path.GetPathRoot(root), flat });
            Is(L(bad["refused"]).Length == 10 && added(bad).Single()["name"].Equals("Mint"), "ten are refused, one is taken: " + why(bad));
            Is(L(bad["refused"]).Cast<Dictionary<string, object>>().All(x => (string)x["name"] != "" && (string)x["why"] != ""), "each with its name and why");
            list.Clear();
            bad = bring(new[] { lib, file(@"other\lib.asi", AddonFile("io.y", "Y", "1")) });
            Is(why(bad).Contains("lib.asi is on your list already") && list.Count == 1, "the same file from two places");

            // Refused in the review, because Kerosene would run only one of them.
            Func<string, string> refused = more => pc.Refused("review", "{\"mode\":\"addons\",\"targets\":[" + v + "]" + more + "}") ?? "";
            list.Clear();
            bring(new[] { file("camera new.asi", AddonFile("io.x.cam", "Cam", "3.0")) });
            Is(refused(mine()).Contains("already in VODKA as cam.asi") && refused(mine()).Contains("Move the old file"), "an addon that's there under another name: " + refused(mine()));
            bring(new[] { file("cam3.asi", AddonFile("io.x.cam", "Cam", "3.0")) });
            Is(refused(mine()).Contains("under two file names"), "and twice on the list");
            list.Clear();
            bring(new[] { file("TestAddon.asi", AddonFile("io.t", "T", "1")) });
            Is(refused(mine()).Contains("The Workshop looks after TestAddon.asi"), "one the Workshop looks after stays the Workshop's");
            Is((pc.Refused("review", "{\"mode\":\"addons\",\"targets\":[" + o + "],\"items\":[\"test-addon\"]" + mine() + "}") ?? "").Contains("from the Workshop. Take one of them off"), "nor both at once");
            Is(refused("") != "" && refused(",\"own\":[\"own:999\"]").Contains("Add it again") && refused(",\"own\":[\"C:\\\\x.asi\"]").Contains("Add it again"), "only what's on the list");
            var kept = list.ToList();
            list.Clear();
            bring(new[] { flat });
            Is(refused(",\"own\":" + j.Serialize(kept)).Contains("Add it again"), "what the page let go of is gone");
            Is(pc.Snap() == before, "and nothing changed");

            // The game is open.
            r = pc.Review("addons", mine() , o.ToString());
            using (File.Open(Path.Combine(pc.Mods(o), "Kerosene.asi"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is(!(bool)pc.Commit(r)["done"] && !File.Exists(Path.Combine(pc.Mods(o), @"Kerosene\themes\mint.ini")), "the game has to be closed");
            var many = Enumerable.Range(0, 33).Select(i => flat).ToArray();
            try
            {
                bring(many);
                Is(false, "33 at once");
            }
            catch (InvalidDataException)
            {
            }
        }
    }
}
