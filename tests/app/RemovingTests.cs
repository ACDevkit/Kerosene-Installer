using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // Removing the player's own addons and themes, from made-up installs, and getting them back.
    static partial class BridgeTests
    {
        static void Dropping()
        {
            var pc = new Pc("drop", @"LARP\bin\larp-fixture.exe", @"Vodka\vodka.exe");
            pc.Do("install", ",\"items\":[\"test-addon\",\"test-theme\"]", "0,1");
            string mods = pc.Mods(), ini = Path.Combine(mods, @"Kerosene\settings.ini"), other = pc.Mods(1) + "\\";
            Func<string, byte[], string> put = (name, b) =>
            {
                string at = Path.Combine(mods, name);
                Directory.CreateDirectory(Path.GetDirectoryName(at));
                File.WriteAllBytes(at, b);
                return at;
            };
            Func<string, string, string> text = (name, s) => put(name, Files.Utf8.GetBytes(s));
            Func<string, bool> has = f => File.Exists(Path.Combine(mods, f)) || Directory.Exists(Path.Combine(mods, f));
            var j = new JavaScriptSerializer();
            Func<string, bool, string[], string> drop = (shop, data, own) => ",\"remove\":[" + shop + "],\"data\":" + (data ? "true" : "false") + ",\"drop\":" + j.Serialize(own);
            Func<Dictionary<string, object>, string> notes = r => String.Join("\n", L(r["notes"]).Cast<string>());
            Func<Dictionary<string, object>, string[]> gone = r => L(r["changes"]).Cast<Dictionary<string, object>>().Where(c => (string)c["what"] == "Remove").Select(c => ((string)c["path"]).Substring(mods.Length + 1)).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            Func<Dictionary<string, object>, int> saved = r => r["saved"] == null ? 0 : (int)((Dictionary<string, object>)r["saved"])["files"];
            Func<string, string> refused = more => pc.Refused("review", "{\"mode\":\"addons\",\"targets\":[0]" + more + "}") ?? "";

            put("cam.asi", AddonFile("io.x.cam", "Cam", "1.0"));
            text(@"cam\shots.json", "{}");
            text(@"Kerosene\addons\io.x.cam\values.ini", "a=1");
            text(@"Kerosene\addons\io.x.cam\deep\one.txt", "1");
            put("trick.asi", AddonFile("io.x.trick", "Trick", "1", "io.x.cam >= 1"));
            text("plugin.asi", "not an addon of Kerosene's");
            text(@"Kerosene\themes\mint.ini", "name = Mint\nlogo_image = mint.png\nbanner_image = both.png\nbackground_image = ..\\version.txt\n");
            text(@"Kerosene\themes\lime.ini", "name = Lime\nbanner_image = both.png\n");
            text(@"Kerosene\themes\mint.png", "m");
            text(@"Kerosene\themes\both.png", "b");
            text(@"Kerosene\themes\Night\theme.ini", "name = Night\n");
            text(@"Kerosene\themes\Night\two.ini", "name = Night two\n");
            text(@"Kerosene\themes\Night\art\bg.png", "p");
            File.WriteAllText(ini, "menu_x=0.02\naccent=5\ntheme_file=dir:Night/theme.ini\nholiday_2026=1\naddon_disabled=io.x.cam\n");
            pc.Take(pc.Ask("scan"));
            string before = pc.Snap();

            // One addon. What it saved stays, and what needs it is said.
            var a = pc.Review("addons", drop("", false, new[] { "addon:cam.asi" }));
            Is(gone(a).SequenceEqual(new[] { "cam.asi" }) && L(a["changes"]).Length == 1 && saved(a) == 3 && pc.Snap() == before, "the review shows the one file, and what's saved: " + j.Serialize(a));
            Is(notes(a) == "Trick needs io.x.cam, which goes. It won’t start without it.", "an addon that needs it: " + notes(a));
            Is((bool)pc.Commit(a)["done"] && !has("cam.asi") && has(@"cam\shots.json") && has(@"Kerosene\addons\io.x.cam\values.ini") && File.ReadAllText(ini).Contains("theme_file=dir:Night/theme.ini"), "it's gone, and nothing else is");
            pc.Do("back", Id(BackedUp(pc)[0]));
            Is(pc.Snap() == before, "restoring puts it back" + Differ(before, pc.Snap()));

            // With what it saved.
            a = pc.Review("addons", drop("", true, new[] { "addon:cam.asi", "addon:trick.asi", "addon:plugin.asi" }));
            Is(gone(a).Length == 6 && notes(a) == "" && saved(a) == 3, "three addons and their data: " + String.Join(",", gone(a)));
            Is((bool)pc.Commit(a)["done"] && !has("cam") && !has(@"Kerosene\addons\io.x.cam") && has("Kerosene") && has("TestAddon.asi"), "no empty folders are left");
            pc.Do("back", Id(BackedUp(pc)[0]));
            Is(pc.Snap() == before, "and all of it comes back" + Differ(before, pc.Snap()));

            // Themes, the one it starts in among them, along with the Workshop's.
            a = pc.Review("addons", drop("\"test-addon\",\"test-theme\"", false, new[] { "theme:mint.ini", "theme:dir:Night/theme.ini", "addon:cam.asi" }));
            Is(notes(a).Contains("Vice Violet") && gone(a).Contains(@"Kerosene\themes\mint.png") && !gone(a).Contains(@"Kerosene\themes\both.png") && !gone(a).Contains(@"Kerosene\version.txt") && gone(a).Contains(@"Kerosene\themes\Night\art\bg.png"), "a theme takes its own pictures only: " + String.Join(",", gone(a)));
            Is((bool)pc.Commit(a)["done"] && !has(@"Kerosene\themes\Night") && !has("TestAddon.asi") && !has("cam.asi") && has(@"Kerosene\themes\lime.ini") && has(@"Kerosene\themes\both.png"), "own ones and the Workshop's go together");
            string set = File.ReadAllText(ini);
            Is(Switches.Wearing(set) == "own:0" && set.Contains("menu_x=0.02") && set.Contains("addon_disabled=io.x.cam"), "it starts in a look it has: " + set);
            Is(L(pc.Emulators[0]["items"]).Cast<Dictionary<string, object>>().Where(i => !i.ContainsKey("kit") || !true.Equals(i["kit"])).Select(i => (string)i["name"]).OrderBy(n => n).SequenceEqual(new[] { "Lime", "plugin", "Trick" }), "the list is right after: " + j.Serialize(pc.Emulators[0]["items"]));
            pc.Do("back", Id(BackedUp(pc)[0]));
            Is(Sorted(pc.Snap(), ini) == Sorted(before, ini), "and they come back" + Differ(Sorted(before, ini), Sorted(pc.Snap(), ini)));
            File.WriteAllText(ini, "accent=2\ntheme_file=ws:test-theme/theme.ini\nholiday_2026=1\n");
            Is(notes(pc.Review("addons", drop("\"test-theme\"", false, new string[0]))).Contains("Vice Violet"), "also when the Workshop's theme is the one it starts in");

            // Refused, with every file as it was.
            before = pc.Snap();
            foreach (string bad in new[] { "addon:Kerosene.asi", "addon:TestAddon.asi", "addon:gone.asi", @"addon:..\x.asi", "addon:", "theme:gone.ini", "theme:ws:test-theme/theme.ini", @"theme:..\settings.ini", "theme:own:1", "cam.asi" })
                Is(refused(drop("", true, new[] { bad })).Contains("there any more"), "refused: " + bad + " " + refused(drop("", true, new[] { bad })));
            string kit = L(pc.Emulators[0]["items"]).Cast<Dictionary<string, object>>().Where(i => (string)i["type"] == "theme" && i.ContainsKey("kit") && true.Equals(i["kit"])).SelectMany(i => L(i["looks"])).Cast<Dictionary<string, object>>().Select(l => (string)l["key"]).FirstOrDefault(k => !k.StartsWith("own:"));
            Is(kit == null || refused(drop("", false, new[] { "theme:" + kit })) != "", "Kerosene's own themes stay");
            Is(refused(drop("", false, new[] { "addon:cam.asi" }) + ",\"items\":[\"test-addon\"]").Contains("one at a time"), "not while adding");
            Is((pc.Refused("review", "{\"mode\":\"addons\",\"targets\":[0,1]" + drop("", false, new[] { "addon:cam.asi" }) + "}") ?? "").Contains("Choose one"), "from one emulator at a time");
            using (File.Open(Path.Combine(mods, "Kerosene.asi"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is(refused(drop("", false, new[] { "addon:cam.asi" })) != "", "the game has to be closed");

            // Changed after the review, or in use: all or nothing.
            a = pc.Review("addons", drop("", true, new[] { "addon:cam.asi", "addon:trick.asi" }));
            text(@"cam\shots.json", "{1}");
            Is(!(bool)pc.Commit(a)["done"] && has("cam.asi") && has("trick.asi"), "a file that changed since stops it");
            text(@"cam\shots.json", "{}");
            a = pc.Review("addons", drop("", true, new[] { "addon:cam.asi", "addon:trick.asi" }));
            using (File.Open(Path.Combine(mods, "trick.asi"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is(!(bool)pc.Commit(a)["done"], "one that's in use stops it");
            Is(pc.Snap() == before, "and nothing changed" + Differ(before, pc.Snap()));

            // A folder that leads elsewhere is never followed.
            string far = Path.Combine(pc.At, "far");
            Directory.CreateDirectory(far);
            File.WriteAllText(Path.Combine(far, "mine.txt"), "x");
            string link = Path.Combine(mods, @"cam\link");
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + far + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) p.WaitForExit();
            Is(Directory.Exists(link) && refused(drop("", true, new[] { "addon:cam.asi" })) != "" && File.Exists(Path.Combine(far, "mine.txt")), "nor through a link");
            Directory.Delete(link);
            Is(String.Join("\n", pc.Snap().Split('\n').Where(l => l.StartsWith(other))) == String.Join("\n", before.Split('\n').Where(l => l.StartsWith(other))), "the other emulator isn't touched");
        }
    }
}
