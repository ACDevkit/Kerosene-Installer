using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KeroseneSetup
{
    // The theme Kerosene starts in and its menu's switches, on made-up installs.
    static partial class BridgeTests
    {
        static void Choosing()
        {
            var pc = new Pc("options", @"Vodka\vodka.exe");
            pc.Do("install", ",\"items\":[\"test-theme\"]");
            string mods = pc.Mods(), ini = Path.Combine(mods, @"Kerosene\settings.ini"), themes = Path.Combine(mods, @"Kerosene\themes");
            pc.Put(@"Games\Vodka\mods\Kerosene\workshop\themes\test-theme\b.ini", "name = B side\r\n");
            pc.Put(@"Games\Vodka\mods\Kerosene\themes\mine.ini", "accent = 1\n");
            pc.Put(@"Games\Vodka\mods\Kerosene\themes\big one\theme.ini", "name = Big One\n");
            Action<string, string> ask = (what, more) => pc.Emulators = L(List(pc, what, "{\"target\":0," + more + "}")).Cast<Dictionary<string, object>>().ToArray();
            Action<string> wear = key => ask("wear", "\"look\":\"" + key + "\"");
            Action<string, bool> set = (name, on) => ask("option", "\"name\":\"" + name + "\",\"on\":" + (on ? "true" : "false"));
            Func<Dictionary<string, object>[]> list = () => L(pc.Emulators[0]["items"]).Cast<Dictionary<string, object>>().Where(i => (string)i["type"] == "theme").ToArray();
            Func<string> worn = () => String.Join(",", list().SelectMany(i => L(i["looks"])).Cast<Dictionary<string, object>>().Where(l => (bool)l["worn"]).Select(l => l["key"] + "=" + l["name"]));
            Func<string, bool> menu = k => (bool)((Dictionary<string, object>)pc.Emulators[0]["menu"])[k];
            Func<string, string> value = k => Switches.Value(File.ReadAllText(ini), k);

            // Never started: Kerosene starts in its holiday look once, whatever the file says.
            File.Delete(ini);
            var first = pc.Ask("scan");
            var news = (Dictionary<string, object>)first["news"];
            Is((string)news["version"] == Release.Bundled && L(news["items"]).Length > 0, "the page gets the news of the release that's built in");
            pc.Take(first);
            Is(worn() == "own:5=Christmas (Limited)", "a new Kerosene starts in its own look: " + worn());
            Is(list().Count(i => i["ws"] != null) == 1 && L(list().Single(i => (string)i["ws"] == "test-theme")["looks"]).Length == 2 && list().Any(i => (string)i["name"] == "mine") && list().Any(i => (string)i["name"] == "Big One"), "every theme is listed, with its looks");
            wear("mine.ini");
            Is(value("theme_file") == "mine.ini" && value("holiday_2026") == "1" && worn() == "mine.ini=mine", "a theme is chosen before the first start");

            // As Kerosene saves it.
            const string Rest = "# Kerosene settings\nmenu_x=0.02\naccent=5\ntheme_file=\nholiday_2026=1\ntheme_animations=1\nupdate_check=1\nworkshop_consent=0\nworkshop_enabled=1\nworkshop_check_start=1\nworkshop_auto_themes=1\nworkshop_auto_addons=0\nnote=\u00e4\n";
            File.WriteAllText(ini, Rest, new UTF8Encoding(false));
            pc.Take(pc.Ask("scan"));
            Is(worn() == "own:5=Christmas (Limited)" && !menu("workshop") && menu("update_check") && menu("has_workshop"), "its settings are read");
            string before = pc.Snap();
            Func<string, string, bool> only = (key, now) => // every other line as it was, in the same order
                File.ReadAllLines(ini).Where(l => !key.Split(',').Contains(l.Split('=')[0])).SequenceEqual(Rest.TrimEnd('\n').Split('\n').Where(l => !key.Split(',').Contains(l.Split('=')[0]))) && key.Split(',').Select(k => value(k)).SequenceEqual(now.Split(','));
            wear("ws:test-theme/b.ini");
            Is(only("theme_file,holiday_2026", "ws:test-theme/b.ini,1") && worn() == "ws:test-theme/b.ini=B side", "one of a theme's two looks");
            wear("dir:big one/theme.ini");
            Is(worn() == "dir:big one/theme.ini=Big One", "a theme in a folder of its own");
            wear("own:2");
            Is(only("theme_file,holiday_2026,accent", ",1,2") && worn() == "own:2=Ocean Cyan", "and one of Kerosene's own again");
            string same = File.ReadAllText(ini);
            wear("own:2");
            Is(File.ReadAllText(ini) == same, "the same one again writes nothing");
            File.WriteAllText(ini, "theme_file=gone.ini\nholiday_2026=1\n");
            pc.Take(pc.Ask("scan"));
            Is(worn() == "", "a theme that's gone isn't worn");
            File.WriteAllText(ini, "accent=9\ntheme_file=\nholiday_2026=1\n");
            pc.Take(pc.Ask("scan"));
            Is(worn() == "own:0=Vice Violet", "and Kerosene falls back to its first");

            // The switches.
            File.WriteAllText(ini, Rest, new UTF8Encoding(false));
            set("workshop", true);
            Is(only("workshop_consent", "1") && menu("workshop"), "the Workshop is switched on");
            set("workshop", false);
            Is(only("workshop_consent,workshop_enabled", "1,0") && !menu("workshop"), "and off, as Kerosene's own switch does it");
            set("workshop", true);
            Is(only("workshop_consent,workshop_enabled", "1,1") && menu("workshop"), "and on again");
            File.WriteAllText(ini, Rest, new UTF8Encoding(false));
            foreach (var k in new[] { new[] { "update_check", "update_check", "0" }, new[] { "check_start", "workshop_check_start", "0" }, new[] { "themes", "workshop_auto_themes", "0" }, new[] { "addons", "workshop_auto_addons", "1" } })
            {
                File.WriteAllText(ini, Rest, new UTF8Encoding(false));
                set(k[0], k[2] == "1");
                Is(only(k[1], k[2]) && menu(k[0]) == (k[2] == "1"), k[0] + " is changed, and nothing else");
                set(k[0], k[2] != "1");
            }
            Is(Rested(pc.Snap(), ini) == Rested(before, ini), "no other file was touched");
            string asi = Path.Combine(mods, "Kerosene.asi");
            var had = File.ReadAllBytes(asi);
            File.WriteAllBytes(asi, latin.GetBytes(latin.GetString(had).Replace("KEROSENE-VERSION:" + Built, "KEROSENE-VERSION:0.12.0")));
            pc.Take(pc.Ask("scan"));
            Is(!menu("has_workshop") && pc.Refused("option", "{\"target\":0,\"name\":\"workshop\",\"on\":true}") != null, "an old Kerosene has no Workshop to switch");
            File.WriteAllBytes(asi, had);
            pc.Take(pc.Ask("scan"));

            // What it refuses, with every file as it was.
            before = pc.Snap();
            foreach (string bad in new[] { "gone.ini", "", "own:6", "own:x", "neon\\nmenu_x=9", @"..\\settings.ini", "ws:test-theme/c.ini" })
                Is(pc.Refused("wear", "{\"target\":0,\"look\":\"" + bad + "\"}") != null, "refused: " + bad);
            Is(pc.Refused("wear", "{\"target\":0}") != null && pc.Refused("option", "{\"target\":0,\"name\":\"menu_x\",\"on\":true}") != null && pc.Refused("option", "{\"target\":0,\"name\":\"themes\",\"on\":1}") != null, "only what's on the list");
            using (File.Open(asi, FileMode.Open, FileAccess.Read, FileShare.Read))
                Is((pc.Refused("wear", "{\"target\":0,\"look\":\"mine.ini\"}") ?? "").Contains("Close the game") && (pc.Refused("option", "{\"target\":0,\"name\":\"themes\",\"on\":false}") ?? "").Contains("Close the game"), "the game has to be closed");
            Is(pc.Snap() == before, "and nothing changed");
        }
    }
}
