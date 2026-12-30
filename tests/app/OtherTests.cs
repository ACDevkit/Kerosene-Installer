using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // Uninstalling a Kerosene that the app didn't put there, or that was changed since, and getting it back.
    static partial class BridgeTests
    {
        static void Others()
        {
            foreach (string how in new[] { "by hand", "custom", "updated in the game", "two copies" })
            {
                var pc = new Pc("other-" + how.Replace(' ', '-'), @"LARP\bin\larp-fixture.exe", @"Vodka\vodka.exe");
                pc.Do("install", "", "0,1");
                string mods = pc.Mods(), second = pc.Mods(1), home = Path.Combine(mods, "Kerosene");
                Action<string, string> text = (name, s) =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(mods, name)));
                    File.WriteAllText(Path.Combine(mods, name), s);
                };
                string theme = Directory.EnumerateFiles(Path.Combine(home, "themes"), "*.ini").First();
                File.AppendAllText(Path.Combine(home, "settings.ini"), "accent=7\r\n");
                File.AppendAllText(theme, "\r\nmine = 1\r\n");
                text(@"Kerosene\state.ini", "mine");
                text(@"Kerosene\themes\Own.ini", "name = Own");
                text("cam.asi", "someone's addon");
                text(@"mods\save.txt", "mine");
                if (how == "by hand" || how == "custom")
                    foreach (string r in Directory.GetFiles(Path.Combine(pc.Found.Home, "Receipts")))
                        File.Delete(r);
                if (how != "by hand")
                {
                    text("Kerosene.asi", "KEROSENE-VERSION:9.9.9:made by someone");
                    text(@"Kerosene\locales\en-US.ini", "another build's");
                }
                if (how == "two copies")
                {
                    text("Old menu.asi", "KEROSENE-VERSION:0.13.1-alpha:");
                    text(@"mods\Kerosene.asi", "KEROSENE-VERSION:0.13.1-alpha:");
                }
                pc.Take(pc.Ask("scan"));
                string before = pc.Snap(), hook = Files.Digest(Path.Combine(mods, "ViceHook.dll"));
                var r1 = pc.Review("remove");
                string notes = String.Join("\n", L(r1["notes"]).Cast<string>());
                Is(L(r1["warnings"]).Length == 0 && pc.Snap() == before, how + ": it can be uninstalled, with nothing to tick");
                Is(notes.Contains("wasn't put in by this app") && notes.Contains("stay: " + Path.GetFileName(theme)) && !notes.Contains("yourself") && !notes.Contains("manually"), how + ": and it says what it is: " + notes);
                Is((bool)pc.Commit(r1)["done"] && !Directory.EnumerateFiles(mods, "*.asi", SearchOption.AllDirectories).Any(f => !f.EndsWith("cam.asi")), how + ": Kerosene is gone, second copies too");
                var left = Directory.EnumerateFiles(home, "*", SearchOption.AllDirectories).Select(f => f.Substring(home.Length + 1)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
                Is(left.SequenceEqual(new[] { "settings.ini", "state.ini", @"themes\" + Path.GetFileName(theme), @"themes\Own.ini" }.OrderBy(f => f, StringComparer.Ordinal)), how + ": only the player's own files stay: " + String.Join(", ", left));
                Is(File.Exists(Path.Combine(mods, "cam.asi")) && File.Exists(Path.Combine(mods, @"mods\save.txt")) && Files.Digest(Path.Combine(mods, "ViceHook.dll")) == hook && File.Exists(Path.Combine(second, "Kerosene.asi")), how + ": other mods, their loader and other emulators stay");
                pc.Take(pc.Ask("scan"));
                pc.Do("back", Id(BackedUp(pc)[0]));
                Is(pc.Snap() == before, how + ": restoring brings all of it back" + Differ(before, pc.Snap()));
                if (how != "two copies")
                    continue;
                // An install takes them out too, once that's agreed to.
                text("Kerosene.asi", "KEROSENE-VERSION:0.13.1-alpha:");
                pc.Take(pc.Ask("scan"));
                r1 = pc.Review("update");
                Is(L(r1["warnings"]).Cast<string>().Count(w => w.Contains("second copy")) == 2 && (bool)pc.Commit(r1)["done"] && !File.Exists(Path.Combine(mods, "Old menu.asi")) && !File.Exists(Path.Combine(mods, @"mods\Kerosene.asi")), "a second copy no longer stops an update");
            }
        }
    }
}
