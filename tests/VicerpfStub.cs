using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Stands in for vicerpf.exe, which needs the game's own files: it answers with the words, exit codes and JSON of vicerpf
// 0.18.0, and keeps a made-up mods folder. A mod's name in the tests says how adding it goes. It never reads a game.
static class VicerpfStub
{
    static readonly JavaScriptSerializer json = new JavaScriptSerializer();

    static int Fail(string code, string error, int exit = 1)
    {
        Console.WriteLine(json.Serialize(new { code, error }));
        Console.Error.WriteLine("error: " + error);
        return exit;
    }

    // Says how far it is and goes on until it's stopped. When nobody does, the test fails instead of hanging.
    static void Wait(int percent, int parts)
    {
        Console.WriteLine(json.Serialize(new { part = 1, parts, percent, progress = "common.rpf" }));
        Thread.Sleep(60000);
        Environment.Exit(101);
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        // The installer leaves it nobody to ask. From a UTF-8 console .NET still sends the mark such a text begins with.
        var asked = new MemoryStream();
        Console.OpenStandardInput().CopyTo(asked);
        if (asked.Length > 0 && !asked.ToArray().SequenceEqual(Encoding.UTF8.GetPreamble()) || args.Length < 2 || args[0] != "mod" || !args.Contains("--json"))
        {
            Console.Error.WriteLine("error: unexpected argument");
            return 2;
        }
        string own = Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));  // beside the version's folder
        File.AppendAllText(Path.Combine(own, "calls.txt"), String.Join("|", args) + "\n");
        int end = Array.IndexOf(args, "--");
        var words = end < 0 ? args : args.Take(end).ToArray();
        var rest = end < 0 ? new string[0] : args.Skip(end + 1).ToArray();
        string mods = args[Array.IndexOf(args, "--mods") + 1], state = Path.Combine(mods, @"vicerpf\mods.txt"),
               archive = Path.Combine(mods, @"rpf\common.rpf"), old = Path.Combine(mods, @"vicerpf\common.rpf.old");
        // What a test wants to hear from "list": "fails", "updated" "held" or "hangs". With "unfinished", a change stops halfway and
        // can't be undone. With "late" it isn't over once everything is written, and with "late fails" it fails then. "late
        // textures" is "late" for mods that only change a texture store. With "leftovers" it couldn't remove rpf\left.rpf.
        // With "loader" another program puts a mod loader there while a mod is removed.
        string says = Path.Combine(own, "says.txt"), wanted = File.Exists(says) ? File.ReadAllText(says) : "";
        bool list = args[1] == "list";
        if (list && wanted == "fails")
            return Fail("failed", "mods.json can't be read");
        if (list && wanted == "hangs")
            Wait(0, 1);
        if (list && wanted == "held" && words.Contains("--game"))
            return Fail("in_use", "common.rpf is open in another program (os error 32)", 3);
        if (list && wanted == "unfinished" && File.Exists(old))
            Console.Error.WriteLine("note: " + Path.GetDirectoryName(archive) + " is a link, and where it may lead is only known with the game folder (--game); the list is as it was before that change");
        // Every command first undoes one that was stopped.
        else if (File.Exists(old))
        {
            if (new FileInfo(old).Length > 0)
                File.Copy(old, archive, true);
            else
                File.Delete(archive);
            File.Delete(old);
            Console.Error.WriteLine("put back the archives of a mod command that did not finish");
        }

        // A line is name|version, and |off after it when it's off.
        var have = File.Exists(state) ? File.ReadAllLines(state).ToList() : new List<string>();
        Func<string, int> find = name => have.FindIndex(m => m.Split('|')[0] == name);
        Func<List<string>> on = () => have.Where(m => !m.EndsWith("|off")).ToList();
        Action save = () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(state));
            Directory.CreateDirectory(Path.GetDirectoryName(archive));
            File.WriteAllLines(state, have);
            if (wanted == "late textures")
            {
                string store = Path.Combine(mods, @"rpf\data\ttdb\ui\ttdb_ui.ttpf");
                Directory.CreateDirectory(Path.GetDirectoryName(store));
                File.WriteAllText(store, Guid.NewGuid().ToString());
                Wait(99, 1);
            }
            if (on().Count == 0)
                File.Delete(archive);
            else
                File.WriteAllText(archive, "built from " + String.Join(", ", on()));
            if (!File.Exists(Path.Combine(mods, "vicerpf_mods.dll")))
                Console.Error.WriteLine("warning: the mod loader (vicerpf_mods.dll) is not in " + mods + ": without it the game does not use your mods. `vicerpf mod loader --mods \"" + mods +
                                        "\"` downloads it (it asks first) and checks it.");
            Console.WriteLine(json.Serialize(new { archive = "common.rpf", files = 1, signed = false, written = archive }));
            if (wanted == "late")
                Wait(99, 1);
            if (wanted == "late fails")
                Environment.Exit(Fail("failed", "old archives can't be deleted"));
        };
        Func<string, string> package = name => Path.Combine(mods, @"vicerpf\packages", name);
        Action half = () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(state));
            Directory.CreateDirectory(Path.GetDirectoryName(archive));
            if (File.Exists(archive))
                File.Copy(archive, old);
            else
                File.WriteAllText(old, "");
            File.WriteAllText(archive, "half");
        };
        Action clash = () =>
        {
            var names = on().Select(m => m.Split('|')[0]).ToArray();
            if (names.Length > 1)
                Console.WriteLine(json.Serialize(new { conflict = "common.rpf/data/version.txt", mods = names, outcome = names.Last() + "'s whole file replaces what the mods before it did", wins = names.Last() }));
        };
        if (list)
        {
            if (wanted == "updated" && words.Contains("--game"))
                Console.Error.WriteLine("warning: the mods were built from game version 1.0.2.1, the game is now 1.0.3.0: run `vicerpf mod redeploy` (the game would otherwise get old archives)");
            int n = 0;
            foreach (var m in have.Select(m => m.Split('|')))
                Console.WriteLine(m.Length > 2 ? json.Serialize(new { build = "1.0.2.1", files = 1, name = m[0], off = true, version = m[1] })
                                               : json.Serialize(new { build = "1.0.2.1", files = 1, name = m[0], order = ++n, version = m[1] }));
            bool loader = File.Exists(Path.Combine(mods, "vicerpf_mods.dll"));
            Console.WriteLine(json.Serialize(new { loader, loader_offered = "0.2.10", loader_version = loader ? "0.2.10" : null }));
            clash();
            if (wanted == "leftovers")
                Console.WriteLine("{\"leftovers\":[\"left.rpf\"],\"note\":\"the game had them open\"}");
            return 0;
        }
        if (!File.Exists(Path.Combine(rest[0], "game_scarlett_master.exe")))
            return Fail("failed", "game_scarlett_master.exe or eboot.bin not found in " + rest[0]);
        if (args[1] == "redeploy")
        {
            save();
            File.Delete(says);
            Console.WriteLine(json.Serialize(new { done = "rebuilt", mods = have.Count, text = "rebuilt the archives of " + have.Count + " mods" }));
            Console.Error.WriteLine("warning: made for another game version, check them: First mod (made for 1.0.2.1)");
            return 0;
        }
        if (args[1] == "uninstall" || args[1] == "on" || args[1] == "off")
        {
            int at = find(rest[1]);
            if (at < 0)
                return Fail("not_installed", rest[1] + " is not installed");
            if (wanted == "unfinished")
            {
                half();
                return 101;
            }
            var m = have[at].Split('|');
            if (args[1] == "uninstall")
            {
                have.RemoveAt(at);
                if (Directory.Exists(package(m[0])))
                    Directory.Delete(package(m[0]), true);
                if (wanted == "loader")
                    File.WriteAllText(Path.Combine(mods, "vicerpf_mods.dll"), "MZ from another program");
            }
            else
                have[at] = m[0] + "|" + m[1] + (args[1] == "off" ? "|off" : "");
            save();
            clash();
            string did = args[1] == "uninstall" ? "uninstalled" : args[1];
            Console.WriteLine(json.Serialize(new { done = did, name = rest[1], text = did == "uninstalled" ? "uninstalled " + rest[1] : rest[1] + " is " + did }));
            return 0;
        }

        // check and install
        bool check = args[1] == "check";
        string before = check ? "checking " + rest[1] + ": " : "";
        Dictionary<string, object> about;
        try
        {
            string text;
            if (Directory.Exists(rest[1]))
                text = File.ReadAllText(Path.Combine(rest[1], "vicerpf-mod.json"));
            else
                using (var zip = new ZipArchive(File.OpenRead(rest[1])))
                {
                    var entry = zip.Entries.FirstOrDefault(e => e.Name == "vicerpf-mod.json");
                    if (entry == null)
                        return Fail("no_mod", before + "there is no mod for vicerpf in this zip (no vicerpf-mod.json): check on the mod's page that this is the right file, and which tool it is for");
                    using (var r = new StreamReader(entry.Open())) text = r.ReadToEnd();
                }
            about = json.Deserialize<Dictionary<string, object>>(text);
        }
        catch (InvalidDataException)
        {
            const string damaged = "this zip is damaged, or its download stopped early: download it again";
            if (!check)
                return Fail("failed", damaged);
            Console.WriteLine(json.Serialize(new { author = (string)null, errors = new[] { damaged + " (common.rpf/data/version.txt does not unpack)" }, files = 0, name = (string)null, version = (string)null,
                                                   warnings = new string[0] }));
            return 1;
        }
        string title = (string)about["name"], version = (string)about["version"];
        if (check && title == "Big")
            Wait(0, 1);
        if (check)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            if (title == "Needs mod" && find("First mod") < 0)
                errors.Add(title + " can't be installed in " + mods + ": " + title + " requires First mod, which is not installed: install First mod first (look for it on the page of " + title + ")");
            if (title == "Old build")
                warnings.Add("the manifest says game version \"1.0.1.0\", the game is 1.0.2.1");
            if (title == "Warns")
                warnings.Add("levels.rpf\\x.txt: not in a folder named as an archive or texture store of " + rest[0] + ", so it is left out");
            if (!File.Exists(Path.Combine(mods, "vicerpf_mods.dll")))
                warnings.Add("the mod loader (vicerpf_mods.dll) is not in " + mods + ": without it the game does not use your mods. `vicerpf mod loader --mods \"" + mods + "\"` downloads it (it asks first) and checks it.");
            var said = new Dictionary<string, object> { { "author", "Test" }, { "errors", errors }, { "files", 1 }, { "name", title }, { "version", version }, { "warnings", warnings } };
            Func<string, string, string, object> write = (path, change, from) => from == null ? (object)new { path, change } : new { path, change, from };
            if (title.StartsWith("Lists"))
            {
                said["writes"] = title == "Lists nothing" ? null : new[] { write("loose/old.ymt", "removed", null), write("rpf/common.rpf", "replaced", null), write("rpf/levels.rpf", "new", null),
                                 write("rpf/levels.rpf.kept", "moved", "rpf/levels.rpf"), write("vicerpf/packages/lists/vicerpf-mod.json", title == "Lists oddly" ? "melted" : "new", null) };
                said["writes_unknown"] = title == "Lists nothing" ? "an earlier mod command was stopped half way" : null;
            }
            Console.WriteLine(json.Serialize(said));
            return errors.Count > 0 ? 1 : 0;
        }
        if (title == "Old build" && !words.Contains("--force"))
            return Fail("wrong_build", "Old build is for game version \"1.0.1.0\", this game is 1.0.2.1: look for a newer version of the mod, or install it anyway (--force on the command line)");
        if (title == "Held")
            return Fail("in_use", archive + " is open in another program: close whatever has it open and run this again (os error 32)", 3);
        if (title == "Silent")
            return 101;
        if (title == "Litters")
        {
            string part = Path.Combine(mods, @"vicerpf\packages\Litters~new");
            Directory.CreateDirectory(part);
            File.WriteAllText(Path.Combine(part, "part"), "a virus scan has it open");
            return Fail("failed", "the disk is full");
        }
        if (title == "Slow" || title == "Breaks" || title == "Full")
        {
            half();
            if (title == "Breaks")
                return 101;
            if (title == "Full")
                return Fail("failed", "writing common.rpf (the disk is full: a rebuilt archive needs as much free space as the original, 28.5 GB for audio.rpf)");
            Wait(40, 2);
        }
        // Like the real one, it only counts while it writes an archive for longer. So most changes have no number at all.
        foreach (int percent in title == "Counts" ? new[] { 40, 91 } : new int[0])
            Console.WriteLine(json.Serialize(new { part = 1, parts = 1, percent, progress = "common.rpf" }));
        int was = find(title);
        if (was < 0)
            have.Add(title + "|" + version);
        else
            have[was] = title + "|" + version;
        Directory.CreateDirectory(package(title));
        File.WriteAllText(Path.Combine(package(title), "vicerpf-mod.json"), version);  // written anew, also for the same version
        save();
        clash();
        Console.Error.WriteLine("note: common.rpf: entry b25191f9e85dfda4 is 341 bytes, the new contents 140: so common.rpf is rebuilt, not written in place, and needs the mod loader's signature switch");
        if (title == "Warns")
            Console.Error.WriteLine("warning: levels.rpf\\x.txt: not in a folder named as an archive or texture store of " + rest[0] + ", so it is left out");
        Console.WriteLine(json.Serialize(new { done = "installed", name = title, of = have.Count, order = find(title) + 1, text = "installed " + title + " (" + (find(title) + 1) + " of " + have.Count + " in load order)",
                                               version }));
        return 0;
    }
}
