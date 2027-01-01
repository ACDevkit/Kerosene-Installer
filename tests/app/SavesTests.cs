using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace KeroseneSetup
{
    // Backups of made-up saves, with ViceHook's copies as its own code writes them. The PC's real saves aren't touched.
    static partial class BridgeTests
    {
        const string User = @"0009000000000001\00000000-0000-0000-0000-00007952987a\";

        static void Points()
        {
            string runs = null;
            Saves.Runs = names => runs != null && names.Contains(runs) ? runs : null;
            var pc = new Pc("points");
            Is(((object[])Listed(pc)).Length == 0, "without saves there's nothing to go back to");
            string data = @"ra\app.skuza.vodka\data\7952987A\", saves = Path.Combine(pc.At, data + "saves"), hooks = @"la\ViceHook\save-backups\0a1b2c3d\";
            Action<string, string> save = (name, text) =>
            {
                pc.Put(data + @"saves\" + User + name + @"\v1\0", text);
                pc.Put(data + @"saves\" + User + name + @"\v1\manifest", "m" + text);
            };
            save("SARC0000~aa", "first");
            save("SARC0015~bb", "auto");
            save("Player~cc", "me");
            pc.Put(data + @"storage\x", "not a save");
            var one = Slot(pc);
            Is((string)one["name"] == "VODKA" && (bool)one["there"] && L(one["points"]).Length == 0, "saves without a copy are shown");

            // ViceHook's own, with one from before a restore, and folders that aren't whole copies.
            string old = Hook(pc, hooks + "20261220-101112", saves, "vodka.exe");
            save("SARC0000~aa", "second");
            save("SARC0001~dd", "new slot");
            Hook(pc, hooks + @"before-restore\20261221-101112", saves, "vodka.exe");
            Hook(pc, hooks + "my favourite", saves, "vodka.exe");
            Hook(pc, hooks + "20261222-101112.partial", saves, "vodka.exe");
            pc.Put(hooks + @"20261222-101113\backup.json", "{");
            string evil = Hook(pc, hooks + "20261222-101114", saves, "vodka.exe");
            File.WriteAllText(evil + @"\backup.json", File.ReadAllText(evil + @"\backup.json").Replace(@"saves\\0009", @"saves\\..\\..\\0009"));
            one = Slot(pc);
            var points = L(one["points"]).Cast<Dictionary<string, object>>().ToList();
            Is(points.Count == 2 && (string)points[0]["kind"] == "before" && (string)points[1]["kind"] == "auto" && (int)points[1]["saves"] == 2 && (int)points[0]["saves"] == 3,
               "only whole copies are listed, the newest first");
            string slot = (string)one["key"], theirs = All(Path.Combine(pc.At, hooks)), storage = All(Path.Combine(pc.At, data + "storage"));

            // One's own.
            string second = All(saves);
            Func<string, string> with = id => "{\"slot\":\"" + slot + "\",\"id\":\"" + id + "\"}";
            Is(pc.Ask("savecopy", with(""))["made"] != null, "a backup is made");
            Is(All(saves) == second, "and the saves stay as they are");
            Is(pc.Ask("savecopy", with(""))["made"] == null, "the same again isn't made twice");
            var mine = L(Slot(pc)["points"]).Cast<Dictionary<string, object>>().First();
            string mineId = (string)mine["id"], store = Path.Combine(pc.Found.Home, "Progress backups", slot);
            Is((string)mine["kind"] == "mine" && All(Path.Combine(store, mineId.Substring(2), "saves")) == second, "it holds every file");

            // Going back, and undoing it. A version the game never finished comes back too.
            pc.Put(data + @"saves\" + User + @"SARC0001~dd\v2.new\0", "half");
            string now = All(saves);
            var did = pc.Ask("restore", with("h-20261220-101112"));
            Is(All(saves) == All(old + @"\saves"), "the saves are the copy's");
            Is(Tidy(pc, data), "nothing is left beside them");
            Is(pc.Ask("restore", with("h-20261220-101112"))["before"] == null, "the same point again changes nothing");
            string undo = "k-" + did["before"];
            Is((string)L(Slot(pc)["points"]).Cast<Dictionary<string, object>>().First(p => (string)p["id"] == undo)["kind"] == "before", "what was there is a restore point");
            pc.Ask("restore", with(undo));
            Is(All(saves) == now, "going back can be undone, to the last file");

            // When it has to stay away.
            string whole = pc.Snap();
            foreach (string ask in new[] { "restore", "savecopy" })
            {
                runs = "victory";
                Is((pc.Refused(ask, with(mineId)) ?? "").Contains("victory is running"), ask + " waits for the game to close");
                runs = null;
                ulong hash = 14695981039346656037;
                foreach (char c in saves.ToLowerInvariant())
                    hash = unchecked((hash ^ c) * 1099511628211);
                using (new Mutex(false, @"Global\ViceHook-saves-" + hash.ToString("x16")))
                    Is((pc.Refused(ask, with(mineId)) ?? "").Contains("using these saves"), ask + " sees a game by ViceHook's own sign");
                string queue = Path.Combine(pc.At, data + "vicehook-restore-20261223-101112");
                Directory.CreateDirectory(queue);
                Is((pc.Refused(ask, with(mineId)) ?? "").Contains("still putting back"), ask + " leaves a restore of ViceHook's alone");
                Directory.Delete(queue);
            }
            string bad = Path.Combine(store, mineId.Substring(2), "saves", User + @"SARC0000~aa\v1\0"), good = File.ReadAllText(bad);
            File.WriteAllText(bad, "sEcond");
            Is((pc.Refused("restore", with(mineId)) ?? "").Contains("damaged"), "a damaged point isn't used");
            File.WriteAllText(bad, good);
            Is(pc.Refused("restore", with("k-20200101-000000")) != null && pc.Refused("restore", "{\"slot\":\"..\",\"id\":\"x\"}") != null, "an unknown point is refused");
            using (new FileStream(Path.Combine(saves, User + @"SARC0000~aa\v1\0"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Is((pc.Refused("restore", with(mineId)) ?? "").Contains("Another program"), "a save that's in use stops it");
            Is(pc.Snap() == whole && Tidy(pc, data), "and none of these changed a file");

            // The power goes at every step. The next start of the app has whole saves again: the old or the new, never a mix.
            string target = All(Path.Combine(store, mineId.Substring(2), "saves"));
            foreach (string at in new[] { "copied", "staged", "aside", "swapped" })
            {
                pc.Bridge.saves.Step = what =>
                {
                    if (what != at)
                        return;
                    runs = "vodka";  // so that nothing gets tidied up
                    throw new InvalidOperationException("cut");
                };
                string was = All(saves);
                Is(pc.Refused("restore", with(mineId)) == "cut", "cut off: " + at);
                Is(Directory.Exists(saves) == (at != "aside"), "as it's left: " + at);
                pc.Bridge.saves.Step = what => {};
                runs = null;
                pc.Ask("scan");
                Is(All(saves) == (at == "swapped" ? target : was), "whole again: " + at);
                Is(Tidy(pc, data) && !Directory.GetDirectories(store, "*.partial").Any(), "tidy again: " + at);
            }

            // Longer than the 260 letters many programs stop at.
            string deep = User + "SARC0002~" + new string('e', 100) + @"\" + new string('v', 120);
            string far = @"\\?\" + Path.Combine(saves, deep);
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mkdir \"" + far + "\" & echo long>\"" + far + "\\0\"") { UseShellExecute = false, CreateNoWindow = true }))
                p.WaitForExit();
            var made = pc.Ask("savecopy", with(""));
            Is(made["made"] != null && (int)((Dictionary<string, object>)L(((Dictionary<string, object>)L(made["list"])[0])["points"])[0])["saves"] == 4, "long names are copied");
            pc.Ask("restore", with(mineId));
            Is(All(saves) == target && Tidy(pc, data), "and long names don't stop a restore");
            pc.Ask("restore", with("k-" + made["made"]));
            Is(Slot(pc) != null && pc.Ask("savecopy", with(""))["made"] == null, "they come back too");
            pc.Ask("restore", with(mineId));

            // A link is never followed.
            string elsewhere = Path.GetDirectoryName(pc.Put(@"Elsewhere\keep.txt", "mine")), link = Path.Combine(saves, "link");
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + elsewhere + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                p.WaitForExit();
            Is((pc.Refused("savecopy", with("")) ?? "").Contains("link") && (pc.Refused("restore", with("h-20261220-101112")) ?? "").Contains("link"), "a link stops both");
            Directory.Delete(link);
            Is(File.Exists(elsewhere + @"\keep.txt") && All(saves) == target, "and what it leads to stays");

            // Deleting: only the app's own, and only what it put there.
            Is((pc.Refused("savedrop", with("h-20261220-101112")) ?? "").Contains("Automatic backups"), "ViceHook's copies can't be deleted here");
            string extra = Path.Combine(store, mineId.Substring(2), "mine.txt");
            File.WriteAllText(extra, "x");
            Is((pc.Refused("savedrop", with(mineId)) ?? "").Contains("something else") && File.Exists(bad), "a folder with something else in it stays whole");
            File.Delete(extra);
            pc.Bridge.Answer("savedrop", new Dictionary<string, object> { { "slot", slot }, { "id", mineId } }, "");
            Is(!Directory.Exists(Path.Combine(store, mineId.Substring(2))) && All(saves) == target, "a backup is deleted, the saves stay");

            // The save folder itself is gone: the point brings it back.
            Directory.Delete(saves, true);
            Is(!(bool)Slot(pc)["there"] && (string)pc.Ask("restore", with("h-20261220-101112"))["before"] == "" && All(saves) == All(old + @"\saves"), "saves that are gone come back");
            foreach (Dictionary<string, object> p in L(Slot(pc)["points"]))
                if (((string)p["id"]).StartsWith("k-"))
                    pc.Bridge.Answer("savedrop", new Dictionary<string, object> { { "slot", slot }, { "id", p["id"] } }, "");
            Is(Directory.GetFileSystemEntries(store).Length == 0, "every point of the app's can be deleted, long names too");
            Is(All(Path.Combine(pc.At, hooks)) == theirs && All(Path.Combine(pc.At, data + "storage")) == storage, "ViceHook's copies and the folder beside the saves were never changed");

            // EngineHook keeps its saves in its own folder. CNF 2.0 has another kind, which the app leaves alone.
            pc = new Pc("points-hooked", "h\\enginehook.exe", "n\\bin\\cnf.exe");
            string inside = Path.Combine(pc.At, @"Games\h\data\saves\7952987A\saves");
            pc.Put(@"Games\h\data\saves\7952987A\saves\" + User + @"SARC0000~aa\v1\0", "first");
            pc.Put(@"la\cnf\GameSave\1\0", "x");
            one = Slot(pc);
            Is((string)one["name"] == "EngineHook" && (bool)one["there"], "EngineHook's saves are shown, and CNF 2.0's aren't");
            string key = "{\"slot\":\"" + one["key"] + "\",\"id\":\"", first = All(inside);
            string kept = (string)pc.Ask("savecopy", key + "\"}")["made"];
            pc.Put(@"Games\h\data\saves\7952987A\saves\" + User + @"SARC0000~aa\v2\0", "second");
            runs = "enginehook";
            Is((pc.Refused("restore", key + "k-" + kept + "\"}") ?? "").Contains("enginehook is running"), "EngineHook's game has to be closed first");
            runs = null;
            pc.Ask("restore", key + "k-" + kept + "\"}");
            Is(All(inside) == first, "EngineHook's saves go back to a backup");
        }

        static object Listed(Pc pc)
        {
            return pc.Ask("scan") == null ? null : new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(pc.Bridge.Answer("saves", new Dictionary<string, object>(), "")));
        }

        static Dictionary<string, object> Slot(Pc pc)
        {
            return (Dictionary<string, object>)((object[])Listed(pc)).Single();
        }

        static bool Tidy(Pc pc, string data)
        {
            return Directory.GetFileSystemEntries(Path.Combine(pc.At, data)).Select(Path.GetFileName).OrderBy(n => n).SequenceEqual(new[] { "saves", "storage" }) &&
                   !File.Exists(Path.Combine(pc.Found.Home, @"Progress backups\restoring.txt"));
        }

        static string All(string at)
        {
            return String.Join("\n", Directory.EnumerateFiles(at, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f.Substring(at.Length) + "|" + File.ReadAllText(f)));
        }

        // As savebackup.cpp's recordText writes it.
        static string Hook(Pc pc, string to, string saves, string runner)
        {
            string at = Path.Combine(pc.At, to), lines = "";
            foreach (string f in Directory.GetFiles(saves, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                string rel = @"saves\" + f.Substring(saves.Length + 1), copy = Path.Combine(at, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(f, copy);
                lines += (lines == "" ? "" : ",") + "\n    {\"path\": \"" + rel.Replace(@"\", @"\\") + "\", \"size\": " + new FileInfo(f).Length + ", \"sha256\": \"" + Files.Digest(f) + "\"}";
            }
            File.WriteAllText(at + @"\backup.json", "{\n  \"made_by\": \"ViceHook save backup\",\n  \"version\": 1,\n  \"name\": \"" + Path.GetFileName(at) + "\",\n  \"source\": \"" +
                                                        saves.Replace(@"\", @"\\") + "\",\n  \"runner\": \"" + runner + "\",\n  \"files\": [" + lines + "\n  ]\n}\n");
            return at;
        }
    }
}
