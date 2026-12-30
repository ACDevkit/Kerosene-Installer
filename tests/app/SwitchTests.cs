using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KeroseneSetup
{
    // Addons switched off and on, on made-up installs with made-up addon programs.
    static partial class BridgeTests
    {
        static void Switching()
        {
            var pc = new Pc("switches", @"Vodka\vodka.exe");
            pc.Do("install");
            string mods = pc.Mods(), ini = Path.Combine(mods, @"Kerosene\settings.ini");
            Action<string, byte[]> put = (name, b) => File.WriteAllBytes(Path.Combine(mods, name), b);
            put("lib.asi", AddonFile("io.x.lib", "The Library", "2.0.1"));
            put("cam.asi", AddonFile("io.x.cam", "Cam", "1.0", "io.x.lib >= 1.2", "? io.x.voice", "! io.x.old", "kerosene >= 0.13.5"));
            put("old.asi", AddonFile(null, null, null));
            put("plugin.asi", AddonFile(null, null, null, false));
            put("odd.asi", AddonFile("../up", "Odd", "1"));
            put("text.asi", Encoding.ASCII.GetBytes("MZ" + new string('x', 90)));
            Func<string, string, bool, string> ask = (file, more, on) => "{\"target\":0" + (file == null ? "" : ",\"file\":\"" + file + "\"") + more + ",\"on\":" + (on ? "true" : "false") + "}";
            Action<string, bool> flip = (file, on) => pc.Emulators = L(List(pc, "switch", ask(file, "", on))).Cast<Dictionary<string, object>>().ToArray();
            Func<string, Dictionary<string, object>> one = file => L(pc.Emulators[0]["items"]).Cast<Dictionary<string, object>>().Single(i => i.ContainsKey("file") && (string)i["file"] == file);
            pc.Take(pc.Ask("scan"));
            Is((string)one("lib.asi")["name"] == "The Library" && (string)one("lib.asi")["version"] == "2.0.1" && (string)one("lib.asi")["sw"] == "yes", "an addon says its own name");
            Is(L(one("cam.asi")["needs"]).Cast<string>().SequenceEqual(new[] { "io.x.lib" }), "and what it can't do without");
            Is((string)one("old.asi")["sw"] == "once" && (string)one("odd.asi")["sw"] == "once" && (string)one("plugin.asi")["sw"] == "no" && (string)one("text.asi")["sw"] == "no", "no switch without an id");

            // Kerosene's own settings, as its menu saves them, with an addon that isn't here now.
            const string Rest = "# Kerosene settings\nmenu_key=115\naddons_enabled=1\naddon_disabled=\ntheme_file=neon_glass.ini\nnote=\u00e4\n";
            File.WriteAllText(ini, Rest, new UTF8Encoding(false));
            string before = pc.Snap();
            flip("lib.asi", false);
            Is((bool)one("lib.asi")["off"] && !(bool)one("cam.asi")["off"], "one is off, the other stays on");
            string text = File.ReadAllText(ini);
            Is(text.Contains("\naddon_disabled=io.x.lib\n") && text.Replace("addon_disabled=io.x.lib\n", "") == Rest.Replace("addon_disabled=\n", ""), "only that line of the settings changed");
            Is(Rested(pc.Snap(), ini) == Rested(before, ini), "and no other file");
            flip("cam.asi", false);
            Is(Switches.Off(File.ReadAllText(ini)).SequenceEqual(new[] { "io.x.lib", "io.x.cam" }), "two are off");
            string twice = File.ReadAllText(ini);
            flip("cam.asi", false);
            Is(File.ReadAllText(ini) == twice, "off twice is off once");
            flip("lib.asi", true);
            flip("cam.asi", true);
            Is(Switches.Off(File.ReadAllText(ini)).Count == 0 && !(bool)one("lib.asi")["off"], "and on again");
            File.WriteAllText(ini, "addon_disabled = io.gone, io.x.lib ,io.x.lib\r\nmenu_key=1\r\n");
            flip("lib.asi", true);
            Is(File.ReadAllText(ini) == "menu_key=1\r\naddon_disabled=io.gone\r\n", "an addon that isn't here keeps its place on the list");

            // The switch for all of them.
            File.WriteAllText(ini, "addons_enabled=0\naddon_disabled=io.x.cam\n");
            pc.Take(pc.Ask("scan"));
            Is((bool)pc.Emulators[0]["stopped"], "all of them can be off");
            flip(null, true);
            Is(!(bool)pc.Emulators[0]["stopped"] && (bool)one("cam.asi")["off"], "and on, but for the one that was off");
            File.Delete(ini);
            flip("cam.asi", false);
            Is(File.ReadAllText(ini).Trim() == "addon_disabled=io.x.cam", "it works before the first start too");

            // One without a manifest, once a game ran with it. The log can be open.
            using (var log = new FileStream(Path.Combine(mods, "ViceHook.log"), FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                var line = Encoding.UTF8.GetBytes("12:00 Kerosene: addon io.x.old 0.9 (OLD.asi): loaded, 1 page(s)\r\naddon io.x.other 1 (cam.asi): loaded\r\n");
                log.Write(line, 0, line.Length);
                log.Flush();
                flip("old.asi", false);
            }
            Is((bool)one("old.asi")["off"] && Switches.Off(File.ReadAllText(ini)).Contains("io.x.old"), "the log knows an old one's id");
            Is((string)one("cam.asi")["id"] == "io.x.cam", "but a file's own word comes first");

            // What it refuses, with every file as it was.
            before = pc.Snap();
            foreach (string bad in new[] { "plugin.asi", "Kerosene.asi", "gone.asi", @"..\\Mods\\lib.asi", "ViceHook.dll" })
                Is(pc.Refused("switch", ask(bad, "", false)) != null, "refused: " + bad);
            Is(pc.Refused("switch", "{\"target\":0,\"file\":\"lib.asi\"}") != null && pc.Refused("switch", "{\"target\":0,\"file\":\"lib.asi\",\"on\":\"no\"}") != null, "on or off, nothing else");
            using (File.Open(Path.Combine(mods, "Kerosene.asi"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is((pc.Refused("switch", ask("lib.asi", "", false)) ?? "").Contains("Close the game"), "the game has to be closed");
            File.SetAttributes(ini, FileAttributes.ReadOnly);
            Is((pc.Refused("switch", ask("lib.asi", "", false)) ?? "").Contains("read-only"), "read-only settings are said");
            File.SetAttributes(ini, FileAttributes.Normal);
            Is(pc.Snap() == before, "and nothing changed");
        }

        static object List(Pc pc, string what, string more)
        {
            var j = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 1 << 26 };
            return j.DeserializeObject(j.Serialize(pc.Bridge.Answer(what, (Dictionary<string, object>)j.DeserializeObject(more), "")));
        }

        static string Rested(string snap, string but)
        {
            return String.Join("\n", snap.Split('\n').Where(l => !l.StartsWith(but + "|", StringComparison.OrdinalIgnoreCase)));
        }

        // The least of a 64-bit program with Kerosene's exports: one section, at the same place in the file and in memory plus 0x1000.
        static byte[] AddonFile(string id, string name, string version, params object[] needs)
        {
            bool addon = !needs.Contains(false);
            var b = new byte[0x3000];
            Action<int, int> i32 = (at, v) => BitConverter.GetBytes(v).CopyTo(b, at);
            Action<int, int> i16 = (at, v) => BitConverter.GetBytes((ushort)v).CopyTo(b, at);
            Action<int, string> word = (at, s) => Encoding.UTF8.GetBytes(s).CopyTo(b, at);
            word(0, "MZ"); i32(60, 64); i32(64, 0x4550); i16(68, 0x8664); i16(70, 1); i16(84, 240); i16(86, 0x2022); i16(88, 0x20b);
            i32(88 + 112, 0x1400);
            int s0 = 88 + 240;
            word(s0, ".rdata"); i32(s0 + 8, 0x2c00); i32(s0 + 12, 0x1400); i32(s0 + 16, 0x2c00); i32(s0 + 20, 0x400);
            var names = addon ? new List<string> { "kerosene_addon_info", "kerosene_addon_init" } : new List<string> { "vicehook_plugin" };
            var lines = needs.OfType<string>().ToArray();
            if (id != null) names.Add("kerosene_addon_manifest");
            if (lines.Length > 0) names.Add("kerosene_addon_requires");
            i32(0x400 + 24, names.Count); i32(0x400 + 28, 0x1500); i32(0x400 + 32, 0x1600); i32(0x400 + 36, 0x1700);
            for (int i = 0; i < names.Count; i++)
            {
                i32(0x500 + 4 * i, names[i].EndsWith("manifest") ? 0x1a00 : names[i].EndsWith("requires") ? 0x1c00 : 0x1b80);
                i32(0x600 + 4 * i, 0x1800 + 64 * i);
                i16(0x700 + 2 * i, i);
                word(0x800 + 64 * i, names[i]);
            }
            if (id != null)
            {
                i32(0xa00, 0x314D414B); i32(0xa04, 212); i32(0xa08, 1);
                word(0xa10, id); word(0xa00 + 81, name); word(0xa00 + 178, version);
            }
            for (int i = 0; i < lines.Length; i++)
                word(0xc00 + 128 * i, lines[i]);
            return b;
        }
    }
}
