using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // Going back to a backup of Kerosene's files, on made-up installs.
    static partial class BridgeTests
    {
        static Dictionary<string, object>[] BackedUp(Pc pc)
        {
            return L(List(pc, "backups", "{}")).Cast<Dictionary<string, object>>().ToArray();
        }

        static string Id(Dictionary<string, object> backup)
        {
            return ",\"backup\":\"" + backup["id"] + "\"";
        }

        // The Workshop's list in the menu isn't put back: an older one would be refused there.
        static string Sorted(string snap, string but = null)
        {
            return String.Join("\n", snap.Split('\n').Where(l => !l.Contains(@"\workshop\cache\") && (but == null || !l.StartsWith(but + "|", StringComparison.OrdinalIgnoreCase))));
        }

        // The files that aren't the same, for a test that fails.
        static string Differ(string a, string b)
        {
            var x = a.Split('\n');
            var y = b.Split('\n');
            return " " + String.Join(" ", x.Except(y).Select(l => "-" + l).Concat(y.Except(x).Select(l => "+" + l)).Take(6));
        }

        static void GoingBack()
        {
            var pc = new Pc("back", @"LARP\bin\larp-fixture.exe", @"Vodka\vodka.exe");
            pc.Do("install", "", "0,1");
            string mods = pc.Mods(), ini = Path.Combine(mods, @"Kerosene\settings.ini"), other = pc.Mods(1) + "\\";
            pc.Age();
            string old = pc.Snap();
            pc.Do("update");
            string updated = pc.Snap();
            var made = BackedUp(pc)[0];
            Is((string)made["version"] == "0.14.5-alpha" && L(made["on"]).Length == 1 && (string)L(made["on"])[0] == (string)pc.Emulators[0]["uid"], "the update's backup is Kerosene 0.14.5, for one emulator");
            var r = pc.Review("back", Id(made));
            Is(pc.Snap() == updated && L(r["changes"]).Length > 0 && ((string)L(r["notes"])[0]).Contains("from Kerosene " + Built + " to 0.14.5"), "the review says what it goes back to, and writes nothing");
            Is((bool)pc.Commit(r)["done"] && pc.Snap() == old && pc.State() == "update", "going back gives every file as it was" + Differ(old, pc.Snap()));
            var undo = BackedUp(pc)[0];
            Is((string)undo["id"] != (string)made["id"] && (string)undo["version"] == Release.Bundled, "what was there before is a backup too");
            pc.Do("back", Id(undo));
            Is(pc.Snap() == updated, "so going back can be undone");
            Is(L(pc.Review("back", Id(undo))["changes"]).Length == 0, "nothing to do when it's the same already");

            // More changes since, on this one and on the other.
            pc.Do("addons", ",\"items\":[\"test-addon\"]");
            pc.Do("addons", ",\"items\":[\"test-theme\"]", "1");
            pc.Do("repair", "", "0,1");
            pc.Do("addons", ",\"remove\":[\"test-addon\"]");
            pc.Do("addons", ",\"items\":[\"test-theme\"]");
            string later = pc.Snap();
            Func<string, bool, string> part = (snap, its) => String.Join("\n", Sorted(snap).Split('\n').Where(l => !l.Contains(@"\installs.txt|") && l.StartsWith(other, StringComparison.OrdinalIgnoreCase) == its));
            pc.Do("back", Id(made));
            Is(part(pc.Snap(), false) == part(old, false), "going back past several changes gives every file as it was");
            Is(part(pc.Snap(), true) == part(later, true), "and the other emulator isn't touched");
            pc.Do("back", Id(BackedUp(pc)[0]));
            Is(Sorted(pc.Snap()) == Sorted(later), "and that can be undone in one go");

            // What the player changed since stays theirs.
            string own = Path.Combine(mods, "Mine.asi");
            File.WriteAllText(own, "my own");
            File.AppendAllText(ini, "my_own=7\r\n");
            string set = File.ReadAllText(ini);
            r = pc.Review("back", Id(made));
            Is(L(r["notes"]).Cast<string>().Any(n => n.Contains("settings stay")) && L(r["changes"]).Cast<Dictionary<string, object>>().All(c => !Files.CI.Equals((string)c["path"], ini)), "changed settings are left out, and that's said");
            Is((bool)pc.Commit(r)["done"] && File.ReadAllText(ini) == set && File.ReadAllText(own) == "my own" && pc.State() == "update", "the player's settings and own addons stay");

            // Workshop mods the player changed in the game: record and files stay together.
            pc.Do("addons", ",\"items\":[\"test-addon\"]");
            string record = Path.Combine(mods, @"Kerosene\workshop\installed.json"), asi = Path.Combine(mods, "TestAddon.asi");
            File.AppendAllText(record, "\n");
            string had = File.ReadAllText(record);
            r = pc.Review("back", Id(made));
            Is(L(r["notes"]).Cast<string>().Any(n => n.Contains("Workshop mods")), "Workshop mods changed in the game are said to stay");
            pc.Commit(r);
            Is(File.ReadAllText(record) == had && File.Exists(asi), "and they do, with their files");

            // One backup for two emulators, going back on one.
            pc.Do("update");
            pc.Age(0);
            pc.Age(1);
            string both = pc.Snap();
            Func<string> lines = () => String.Join("\n", File.ReadAllLines(Path.Combine(pc.At, @"la\Kerosene\installs.txt")).OrderBy(l => l));  // the one file they share
            string shared = lines();
            pc.Do("update", "", "0,1");
            string two = pc.Snap();
            var pair = BackedUp(pc)[0];
            Is(L(pair["on"]).Length == 2 && L(pair["names"]).Length == 2, "an update of two is one backup");
            pc.Do("back", Id(pair), "1");
            Is(part(pc.Snap(), true) == part(both, true) && part(pc.Snap(), false) == part(two, false), "only the one that was ticked goes back" + Differ(part(two, false), part(pc.Snap(), false)) + Differ(part(both, true), part(pc.Snap(), true)));
            Is(lines() == shared && shared.Split('\n').Length == 2, "and the list they share has both");
            pc.Do("back", Id(pair), "0,1");
            Is(Sorted(pc.Snap()) == Sorted(both), "or both of them");

            // Uninstalled, and back again.
            pc.Do("update");
            string whole = pc.Snap();
            pc.Do("remove");
            Is(pc.State() == "none", "Kerosene is gone");
            r = pc.Review("back", Id(BackedUp(pc)[0]));
            Is(((string)L(r["notes"])[0]).Contains("gets Kerosene " + Built + " back") && (bool)pc.Commit(r)["done"] && Sorted(pc.Snap()) == Sorted(whole), "going back undoes an uninstall");

            // What it refuses, with every file as it was.
            string before = pc.Snap();
            Func<string, string> no = id => pc.Refused("review", "{\"mode\":\"back\",\"targets\":[0],\"backup\":\"" + id + "\"}");
            foreach (string id in new[] { "", "20200101-000000-00000000", @"..\\Backups", (string)made["id"] + @"\\." })
                Is((no(id) ?? "").Contains("isn’t there"), "refused: " + id);
            Is(pc.Refused("review", "{\"mode\":\"back\",\"targets\":[1]" + Id(made) + "}") != null, "not for an emulator that isn't in it");
            Is(pc.Refused("review", "{\"mode\":\"back\",\"targets\":[]" + Id(made) + "}") != null, "not without an emulator");
            using (File.Open(Path.Combine(mods, "Kerosene.asi"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is((no((string)made["id"]) ?? "").Contains("Close the game"), "the game has to be closed");
            r = pc.Review("back", Id(made));
            var menu = File.ReadAllBytes(Path.Combine(mods, "Kerosene.asi"));
            File.AppendAllText(Path.Combine(mods, "Kerosene.asi"), "x");
            string altered = pc.Snap();
            Is(L(r["changes"]).Length > 0 && !(bool)pc.Commit(r)["done"] && pc.Snap() == altered, "a file that changed after the review stops it");
            File.WriteAllBytes(Path.Combine(mods, "Kerosene.asi"), menu);
            string at = Path.Combine(pc.Found.Home, "Backups", (string)undo["id"]);
            string line = File.ReadAllLines(Path.Combine(at, "files.txt")).First(l => l.EndsWith(mods + @"\Kerosene.asi", StringComparison.OrdinalIgnoreCase));
            File.AppendAllText(Path.Combine(at, line.Substring(0, 9)), "x");
            before = pc.Snap();
            Is((no((string)undo["id"]) ?? "").Contains("damaged") && pc.Snap() == before, "a damaged backup isn't used");

            // Something left over from before the first install: Kerosene wasn't there, so there's nothing to go back to.
            var first = new Pc("back-first", @"Vodka\vodka.exe");
            first.Put(@"Games\Vodka\mods\Kerosene\version.txt", "left over");
            first.Do("install");
            var l0 = BackedUp(first);
            Is(l0.Length == 1 && L(l0[0]["on"]).Length == 0 && L(l0[0]["names"]).Length == 1, "the first install's backup has no way back");
            Is((first.Refused("review", "{\"mode\":\"back\",\"targets\":[0]" + Id(l0[0]) + "}") ?? "").Contains("Uninstall it instead"), "and says to uninstall");
        }
    }
}
