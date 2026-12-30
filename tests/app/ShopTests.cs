using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KeroseneSetup
{
    // What 1.5.0's guide promises and the other tests don't cover: choices made along with an install, what the Workshop
    // brings along, and the emulators of a launcher.
    static partial class BridgeTests
    {
        static Dictionary<string, object>[] Maps(object l)
        {
            return L(l).Cast<Dictionary<string, object>>().ToArray();
        }

        static void Shopping()
        {
            var pc = new Pc("shopping", @"Vodka\vodka.exe", @"LARP\bin\larp-fixture.exe");
            int v = Array.FindIndex(pc.Emulators, e => ((string)e["mods"]).Contains("Vodka")), o = 1 - v;
            string ini = Path.Combine(pc.Mods(v), @"Kerosene\settings.ini");
            Func<Dictionary<string, object>, string> along = x => String.Join(",", Maps(x["along"]).Select(a => a["id"] + " for " + a["need"]));
            Func<string, string, bool> set = (file, line) => Files.Text(file).Replace("\r", "").Split('\n').Contains(line);

            // Two of Kerosene's settings, chosen along with it.
            var r = pc.Review("install", "", v.ToString());
            var menu = (Dictionary<string, object>)r["menu"];
            Is((bool)menu["update_check"] && !(bool)menu["workshop"], "a fresh install starts with update checks on and the Workshop off");
            string before = pc.Snap();
            r = pc.Review("install", ",\"menu\":{\"update_check\":false,\"workshop\":true},\"items\":[\"test-pack\"],\"wear\":\"ws:test-pack/dusk.ini\"", v.ToString());
            Is(pc.Snap() == before && Maps(r["looks"]).Select(l => l["key"] + "|" + l["name"]).SequenceEqual(new[] { "ws:test-pack/day.ini|Day", "ws:test-pack/dusk.ini|dusk" }) && (string)r["wear"] == "ws:test-pack/dusk.ini", "a theme pack's looks can be chosen in the review");
            Is((bool)pc.Commit(r)["done"] && set(ini, "update_check=0") && set(ini, "workshop_consent=1") && set(ini, "workshop_enabled=1") && set(ini, "theme_file=ws:test-pack/dusk.ini") && set(ini, "holiday_2026=1"), "they're written with it: " + Files.Text(ini));
            Is(!Files.Text(ini).Contains("workshop_auto_addons"), "what wasn't asked about isn't written");
            Is(Maps(pc.Emulators[v]["items"]).Single(i => (string)i["ws"] == "test-pack")["worn"].Equals(true), "and Kerosene starts in it");

            // Emulators that are set differently.
            string other = Path.Combine(pc.Mods(o), @"Kerosene\settings.ini");
            pc.Do("remove", "", v.ToString());
            r = pc.Review("install", "", v + "," + o);
            menu = (Dictionary<string, object>)r["menu"];
            Is(menu["update_check"] == null && menu["workshop"] == null, "different settings are said to be different");
            pc.Commit(r);
            Is(set(ini, "update_check=0") && !set(other, "update_check=0"), "and each keeps its own");
            Is(pc.Review("repair", "", v.ToString())["menu"] == null, "only an install asks");

            // What an addon needs comes along, only where it's missing.
            r = pc.Review("addons", ",\"items\":[\"test-cam\"]", v + "," + o);
            Is(along(r) == "test-addon for test-cam" && L(r["notes"]).Length == 0, "a needed addon comes along: " + along(r));
            pc.Commit(r);
            Is(new[] { v, o }.All(i => File.Exists(Path.Combine(pc.Mods(i), "TestAddon.asi")) && File.Exists(Path.Combine(pc.Mods(i), "TestCam.asi"))), "on both");
            pc.Do("addons", ",\"remove\":[\"test-cam\"]", v.ToString());
            Is(along(pc.Review("addons", ",\"items\":[\"test-cam\"]", v.ToString())) == "", "one that's there already doesn't");
            pc.Do("addons", ",\"remove\":[\"test-addon\"]", v.ToString());
            File.WriteAllBytes(Path.Combine(pc.Mods(v), "TestAddon.asi"), AddonFile("io.t", "T", "1"));
            r = pc.Review("addons", ",\"items\":[\"test-cam\"]", v.ToString());
            Is(along(r) == "" && L(r["warnings"]).Length == 0, "nor one that was put there by hand");
            File.Delete(Path.Combine(pc.Mods(v), "TestAddon.asi"));
            string from = Path.Combine(root, "shopping files", "TestAddon.asi");
            Directory.CreateDirectory(Path.GetDirectoryName(from));
            File.WriteAllBytes(from, AddonFile("test-addon", "Mine", "3"));
            var brought = pc.Json(pc.Bridge.Bring(new Dictionary<string, object>(), new[] { from }));
            var mine = Maps(brought["added"]).Single();
            Is((string)mine["sha"] == Files.Digest(from), "an addon's own file comes with its SHA-256");
            Is(along(pc.Review("addons", ",\"items\":[\"test-cam\"],\"own\":[\"" + mine["id"] + "\"]", v.ToString())) == "", "nor one that's on the list as the player's own file");

            // The player's own theme, to start in at once.
            string mint = Path.Combine(root, "shopping files", "mint.ini");
            File.WriteAllText(mint, "name = Mint\n");
            string id = (string)Maps(pc.Json(pc.Bridge.Bring(new Dictionary<string, object>(), new[] { mint }))["added"]).Single()["id"];
            r = pc.Review("addons", ",\"own\":[\"" + id + "\"],\"wear\":\"mint.ini\"", o.ToString());
            Is((string)r["wear"] == "mint.ini" && (bool)pc.Commit(r)["done"] && set(other, "theme_file=mint.ini"), "Kerosene can start in one's own theme");
            Is(pc.Review("addons", ",\"items\":[\"test-theme\"],\"wear\":\"..\\\\..\\\\evil.ini\"", o.ToString())["wear"] == null, "only in one that's on the list");

            // The Workshop's list: what fits which Kerosene, its page, and what was taken off.
            pc.Age(v);
            var cam = Maps(Raw(pc, "catalog")).Single(i => (string)i["id"] == "test-cam");
            var at = (Dictionary<string, object>)cam["at"];
            Is(cam["no"] == null && at[Release.Bundled] == null && ((string)at["0.14.5-alpha"]).Contains("0.15.0"), "an item says for each version whether it fits");
            Is((bool)cam["featured"] && (bool)cam["page"] && pc.Refused("open", "{\"link\":\"item\",\"id\":\"test-theme\"}") == "It has no page." && pc.Refused("open", "{\"link\":\"item\",\"id\":\"https://example.com\"}") != null, "and whether it has a page");
            Is(Maps(Raw(pc, "pulled")).Length == 0, "nothing here was taken off");
            string list = Path.Combine(pc.Mods(o), @"Kerosene\workshop\installed.json");
            File.WriteAllText(list, File.ReadAllText(list).Replace("\"items\":{", "\"items\":{\"test-gone\":{\"type\":\"theme\",\"version\":\"1.0.0\",\"name\":\"Gone\",\"files\":[]},"));
            pc.Take(pc.Ask("scan"));
            var gone = Maps(Raw(pc, "pulled"));
            Is(gone.Length == 1 && (string)gone[0]["id"] == "test-gone" && (string)gone[0]["why"] == "It crashed the game.", "a mod that was taken off is named, with why");

            // Folders beside the app.
            pc.Bridge.Beside = Path.Combine(pc.At, "beside");
            Is((int)Raw(pc, "near") == 0, "nothing beside the app");
            pc.Put(@"beside\Addons\notes.txt", "x");
            File.Copy(from, pc.Put(@"beside\Addons\near.asi", ""), true);
            pc.Put(@"beside\Themes\sea.ini", "name = Sea\n");
            Is((int)Raw(pc, "near") == 2 && Maps(((Dictionary<string, object>)Raw(pc, "nearby"))["added"]).Select(x => (string)x["name"]).OrderBy(n => n).SequenceEqual(new[] { "Mine", "Sea" }), "what's beside the app can be added");

            // Asked once whether to keep the app.
            Is(!(bool)pc.Ask("start")["asked"], "not asked yet");
            Directory.CreateDirectory(pc.Found.Home);
            File.WriteAllText(Path.Combine(pc.Found.Home, "start-menu.txt"), "no\r\n");
            Is(!(bool)pc.Ask("start")["asked"], "a no to 1.5.0 was about another app");
            pc.Ask("startlater");
            Is((bool)pc.Ask("start")["asked"] && File.Exists(Path.Combine(pc.Found.Home, "start-menu.txt")), "and once is enough");
        }

        static void Launching()
        {
            // The Americas Launcher, added by its folder. It starts the release, and there's a build of the same one.
            var pc = new Pc("launching");
            string al = Path.GetDirectoryName(pc.Put(@"AL\AmericasLauncher.exe", "x")), data = @"AL\LauncherData\AmericasLauncher\", build = data + @"sources\vodka\target\release";
            pc.Put(@"la\vodka\vodka.exe", "x");
            pc.Put(@"la\vodka\.al-release.txt", "tag=v0.5\r\nexe=vodka.exe\r\nactive=1\r\n");
            pc.Put(build + @"\vodka.exe", "x");
            pc.Put(build + @"\deps\vodka.exe", "x");
            pc.Put(@"AL\LauncherData\CNF-Larp\bin\larp.exe", "x");
            var added = pc.Json(new { l = pc.Bridge.Add(al) });
            Func<IEnumerable<Dictionary<string, object>>, string> say = l => String.Join("\n", l.Select(e => e["name"] + "|" + ((string)e["mods"]).Substring(pc.At.Length + 1) + "|" + e["spare"]).OrderBy(x => x));
            string all = say(Maps(added["l"]));
            Is(Maps(added["l"]).Length == 3 && all.Contains(build + @"\mods|True") && all.Contains(@"la\vodka\mods|False") && all.Contains("LARP|"), "its folder adds every emulator, and the one it doesn't start says so: " + all);
            pc.Take(pc.Ask("scan"));
            Is(say(pc.Emulators.Where(e => ((string)e["mods"]).Contains("sources"))).EndsWith("|True"), "also after a search: " + say(pc.Emulators));
            var again = new Pc("deps");
            again.Put(@"src\vodka\target\release\vodka.exe", "x");
            string deps = Path.GetDirectoryName(again.Put(@"src\vodka\target\release\deps\vodka.exe", "x"));
            var one = Maps(again.Json(new { l = again.Bridge.Add(deps) })["l"]);
            Is(one.Length == 1 && ((string)one[0]["mods"]).EndsWith(@"\target\release\mods"), "the compiler's copy means the folder above it");

            // Darner's Kerosene from 1.0.0, in a folder its newer versions don't look in.
            pc = new Pc("moved");
            string home = Path.Combine(pc.At, @"Games\Picked");
            pc.Put(@"la\darner\folders.txt", "DARNER_HOME=" + home + "\n");
            Directory.CreateDirectory(home);
            new Plan(pc.Found.Home, new Release(), Mode.Install, new[] { new Target("Darner", home, null, null, "F6") }, new List<Addon>(), null).Batch.Commit((p, f) => {}, System.Threading.CancellationToken.None);
            pc.Take(pc.Ask("scan"));
            var darner = pc.Emulators.Single(e => (string)e["name"] == "Darner");
            Is((string)darner["state"] == "update" && (bool)darner["moved"], "a copy in the older folder is said to be there");
            pc.Do("update", "", darner["id"].ToString());
            darner = pc.Emulators.Single(e => (string)e["name"] == "Darner");
            Is((string)darner["state"] == "ready" && !(bool)darner["moved"], "and moves over");

            // A copy that doesn't say its version.
            pc = new Pc("unknown", @"Vodka\vodka.exe");
            pc.Do("install");
            string asi = Path.Combine(pc.Mods(), "Kerosene.asi");
            File.WriteAllBytes(asi, latin.GetBytes(latin.GetString(File.ReadAllBytes(asi)).Replace("KEROSENE-VERSION:", "KEROSENE-VERSION?")));
            foreach (string f in new[] { @"Kerosene\version.txt" }.Select(f => Path.Combine(pc.Mods(), f)).Where(File.Exists))
                File.Delete(f);
            pc.Take(pc.Ask("scan"));
            Is(pc.State() == "unknown", "a copy without a version: " + pc.State());
            var r = pc.Review("install");
            Is(L(r["warnings"]).Length > 0 && (bool)pc.Commit(r)["done"] && pc.State() == "ready", "can be installed over, after a warning: " + String.Join("\n", L(r["warnings"])));
        }
    }
}
