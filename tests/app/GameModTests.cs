using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // Mods that change the game's own files, with a made-up vicerpf (tests/VicerpfStub.cs) in place of the real one.
    static partial class BridgeTests
    {
        // GitHub's two releases, by the last part of the address, with the repository before it.
        static readonly Dictionary<string, byte[]> rpf = new Dictionary<string, byte[]>();
        static readonly List<string> tried = new List<string>();
        static volatile bool away;  // GitHub can't be reached
        static volatile Action<string> asking = address => {};
        static readonly object oneFetch = new object();

        static byte[] FetchVicerpf(string address)
        {
            lock (tried) tried.Add(address);
            asking(address);
            if (away)
                throw new WebException("The remote name could not be resolved");
            var parts = address.Split('/');
            byte[] b;
            lock (rpf) b = rpf[parts[Array.IndexOf(parts, "0x000NULL") + 1] + "/" + parts.Last()];
            return Files.Read(new MemoryStream(b), b.Length, Release.Heard, b.Length);
        }

        static void Publish(string tag, string loader)
        {
            var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                foreach (var f in new Dictionary<string, byte[]> { { "vicerpf.exe", File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VicerpfStub.exe")) },
                                                                   { "LICENSE", Files.Utf8.GetBytes("MIT") }, { "THIRD_PARTY_NOTICES.md", Files.Utf8.GetBytes("others") } })
                    using (var s = zip.CreateEntry("vicerpf-v" + tag + "-windows-x64/" + f.Key).Open()) s.Write(f.Value, 0, f.Value.Length);
                // Something of a size, so there's a download to follow.
                using (var s = zip.CreateEntry("more", CompressionLevel.NoCompression).Open()) s.Write(new byte[2 << 20], 0, 2 << 20);
            }
            string name = "vicerpf-v" + tag + "-windows-x64.zip";
            byte[] tool = ms.ToArray(), dll = Files.Utf8.GetBytes("MZ made-up mod loader " + loader);
            Func<string, string, byte[], byte[]> meta = (v, file, b) =>
                Files.Utf8.GetBytes("{\"tag_name\":\"v" + v + "\",\"assets\":[{\"name\":\"" + file + "\",\"digest\":\"sha256:" + Files.Hash(b) + "\",\"size\":" + b.Length + "}]}");
            lock (rpf)
            {
                rpf["vicerpf/latest"] = meta(tag, name, tool);
                rpf["vicerpf/" + name] = tool;
                rpf["vicerpf/SHA256SUMS"] = Files.Utf8.GetBytes(new string('0', 64) + "  other.zip\n" + Files.Hash(tool) + "  " + name + "\n");
                rpf["vicerpf-modloader/latest"] = meta(loader, "vicerpf_mods.dll", dll);
                rpf["vicerpf-modloader/vicerpf_mods.dll"] = dll;
                rpf["vicerpf-modloader/vicerpf_mods.dll.sha256"] = Files.Utf8.GetBytes(Files.Hash(dll) + "  vicerpf_mods.dll\n");
            }
        }

        // A VODKA whose launcher names the game's folder.
        static Pc WithGame(string name)
        {
            var pc = new Pc(name, @"Vodka\vodka.exe");
            File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestStub.exe"), Path.Combine(pc.At, @"Games\Vodka\vodka-launcher.exe"));
            pc.Put(@"The Game\game_scarlett_master.exe", "x");
            pc.Put(@"ra\app.skuza.vodka\launcher-config.json", new JavaScriptSerializer().Serialize(new { paths = new { gameDir = Path.Combine(pc.At, "The Game") } }));
            pc.Take(pc.Ask("scan"));
            Is(pc.Emulators.Length == 1, name + ": it's one emulator");
            return pc;
        }

        static string ModZip(Pc pc, string name, string version = "1.0", string file = null)
        {
            return Zipped(Path.Combine(pc.At, @"downloads\" + (file ?? name + " " + version + ".zip")), "vicerpf-mod.json", "{\"name\":\"" + name + "\",\"version\":\"" + version + "\",\"author\":\"Test\"}",
                          "common.rpf/data/version.txt", "x");
        }

        static Dictionary<string, object> Dropped(Pc pc, params string[] paths)
        {
            var j = new JavaScriptSerializer();
            return (Dictionary<string, object>)j.DeserializeObject(j.Serialize(pc.Bridge.Bring(new Dictionary<string, object>(), paths)));
        }

        static void Rebuilding()
        {
            lock (oneFetch)
            {
                Publish("0.18.0", "0.2.10");
                var pc = WithGame("game mods");
                string id = pc.Emulators[0]["id"].ToString(), on = "{\"target\":" + id + "}", mods = pc.Mods(), loader = Path.Combine(mods, "vicerpf_mods.dll"), archive = Path.Combine(mods, @"rpf\common.rpf"),
                       own = Path.Combine(pc.Found.Home, "vicerpf");
                Func<string, string, string> ask = (task, more) => "{\"mode\":\"game\",\"targets\":[" + id + "],\"task\":\"" + task + "\"" + more + "}";
                Func<string, string> named = name => ",\"name\":\"" + name + "\"";
                Func<string, string> bring = path => ",\"own\":\"" + ((Dictionary<string, object>)Dropped(pc, path)["game"])["id"] + "\"";
                Func<string, Dictionary<string, object>> add = path => pc.Ask("review", ask("add", bring(path)));
                Func<string> list = () => String.Join(", ", L(pc.Ask("gamemods", on)["mods"]).Cast<Dictionary<string, object>>().Select(m => m["name"] + " " + m["version"] + ((bool)m["off"] ? " off" : "")));
                Func<object, string> lines = l => String.Join("\n", L(l).Select(x => x as string ?? ((Dictionary<string, object>)x)["what"] + " " + ((Dictionary<string, object>)x)["path"]));
                Func<string> calls = () =>
                {
                    using (var r = new StreamReader(new FileStream(Path.Combine(own, "calls.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) return r.ReadToEnd();
                };
                // The mods folder without what vicerpf keeps for itself.
                Func<string> state = () => String.Join("\n", Directory.EnumerateFiles(mods, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "|" + Files.Digest(f)));
                Action<Dictionary<string, object>> works = r =>
                {
                    var a = pc.Commit(r);
                    Is((bool)a["done"], r["name"] + " goes well: " + a["error"]);
                };

                // Before anything.
                string first = ModZip(pc, "First mod");
                var said = pc.Ask("gamemods", on);
                Is((bool)said["works"] && said["here"] == null && !(bool)said["used"] && (string)said["game"] == Path.Combine(pc.At, "The Game") && L(said["mods"]).Length == 0 && !Directory.Exists(own),
                   "the page is told that vicerpf isn't here, and nothing is downloaded");
                Is(pc.Refused("review", ask("add", bring(first))).Contains("Install Kerosene on VODKA first."), "Kerosene comes first");
                pc.Do("install", "", id);
                Is(pc.Refused("review", ask("add", bring(first))) == "Get vicerpf first.", "it's only downloaded when the player says so");
                Is((string)pc.Ask("gameget", on)["here"] == "0.18.0" && File.Exists(Path.Combine(own, @"0.18.0\LICENSE")) && File.Exists(Path.Combine(own, @"0.18.0\THIRD_PARTY_NOTICES.md")),
                   "and comes with its licence and notices");
                Is(!File.Exists(loader), "getting it puts nothing in the emulator");

                // Adding one.
                string before = pc.Snap();
                var look = add(first);
                Is(pc.Snap() == before && !Directory.Exists(Path.Combine(mods, "vicerpf")), "looking a mod over writes nothing");
                Is((string)look["name"] == "First mod" && (string)look["version"] == "1.0" && !(bool)look["listed"] && lines(look["changes"]) == "Add " + loader && lines(look["notes"]).Contains("rebuilds the game archives") &&
                       lines(look["notes"]).Contains(Path.Combine(pc.At, "The Game")) && L(look["warnings"]).Length == 0,
                   "the review names what it knows: " + lines(look["changes"]) + lines(look["notes"]));
                // All that the page's bar gets. With only 0 and 100 the player sees nothing happen.
                var seen = new List<string>();
                pc.Bridge.Progress = (p, f) => seen.Add(p + " " + f);
                Action<string, string> hears = (what, all) =>
                {
                    Is(String.Join(",", seen) == all, what + " tells the page each step: " + String.Join(",", seen));
                    seen.Clear();
                };
                var done = pc.Commit(look);
                Is((bool)done["done"] && L(done["said"]).Length == 0 && File.ReadAllText(archive) == "built from First mod|1.0" && Files.Utf8.GetString(File.ReadAllBytes(loader)).EndsWith("0.2.10"), "it's added, with the mod loader: " + done["error"]);
                hears("adding one", "-1 check,-1 loader,-1 build,-1 finish,100 ");
                Is(list() == "First mod 1.0" && (string)pc.Ask("gamemods", on)["loader"] == "", "and it's listed");
                Is(pc.Refused("commit", "{\"plan\":" + look["plan"] + "}") != null, "a review counts once");

                works(pc.Ask("review", ask("off", named("First mod"))));
                hears("switching it off", "-1 check,-1 build,-1 finish,100 ");
                works(pc.Ask("review", ask("on", named("First mod"))));
                hears("switching it on", "-1 check,-1 build,-1 finish,100 ");
                works(pc.Ask("review", ask("rebuild", "")));
                hears("a rebuild", "-1 check,-1 build,-1 finish,100 ");
                works(add(ModZip(pc, "Counts")));
                hears("a mod that vicerpf counts for", "-1 check,-1 build,40 common.rpf,91 common.rpf,-1 finish,100 ");
                works(pc.Ask("review", ask("remove", named("Counts"))));
                hears("removing it", "-1 check,-1 build,-1 finish,100 ");

                // Its update, another one, and what they say.
                look = add(ModZip(pc, "First mod", "1.1"));
                Is(lines(look["notes"]).Contains("This takes the place of First mod 1.0") && L(look["changes"]).Length == 0, "an update says what it replaces");
                works(look);
                works(add(ModZip(pc, "Second mod", "2.0")));
                said = pc.Ask("gamemods", on);
                Is(list() == "First mod 1.1, Second mod 2.0" && lines(said["conflicts"]) == "First mod and Second mod change the same file, version.txt. Second mod’s whole file replaces what the mods before it did.",
                   "mods that meet say who wins: " + lines(said["conflicts"]));

                // Changed by something else after the review.
                string kept = Path.Combine(mods, @"vicerpf\mods.txt"), theirs = File.ReadAllText(kept), extra = Path.Combine(mods, @"rpf\mine.rpf");
                look = pc.Ask("review", ask("remove", named("First mod")));
                File.WriteAllText(kept, theirs.Replace("First mod|1.1", "First mod|2.0"));
                before = state();
                done = pc.Commit(look);
                Is(!(bool)done["done"] && ((string)done["error"]).Contains("changed since you looked this over") && L(done["stuck"]).Length == 0 && state() == before, "another version than the one in the review isn't removed: " + done["error"]);
                File.WriteAllText(kept, theirs);
                look = add(ModZip(pc, "Third mod"));
                File.WriteAllText(extra, "my own");
                before = state();
                done = pc.Commit(look);
                Is(!(bool)done["done"] && ((string)done["error"]).Contains("changed since you looked this over") && state() == before, "nor is a mod added when the archives changed: " + done["error"]);
                File.Delete(extra);

                // A folder the app can't look into: nobody can tell then whether something changed.
                var shut = Directory.CreateDirectory(Path.Combine(mods, @"rpf\shut"));
                var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ListDirectory, AccessControlType.Deny);
                Action<bool> close = denied =>
                {
                    var rights = shut.GetAccessControl();
                    if (denied)
                        rights.AddAccessRule(rule);
                    else
                        rights.RemoveAccessRule(rule);
                    shut.SetAccessControl(rights);
                };
                before = state();
                look = pc.Ask("review", ask("remove", named("First mod")));
                string refused;
                close(true);
                try
                {
                    done = pc.Commit(look);
                    refused = pc.Refused("review", ask("remove", named("First mod")));
                }
                finally
                {
                    close(false);
                }
                Is((refused ?? "").Contains("couldn’t read every file"), "no review without knowing what's there: " + refused);
                Is(!(bool)done["done"] && ((string)done["error"]).Contains("couldn’t read every file") && L(done["stuck"]).Length == 0 && state() == before, "and no change either: " + done["error"]);
                shut.Delete();

                look = add(ModZip(pc, "Old build"));
                Is(lines(look["warnings"]) == "It’s made for version 1.0.1.0 of the game, and yours is 1.0.2.1. It may not work.", "a mod for another version of the game warns: " + lines(look["warnings"]));
                works(look);
                Is(calls().Contains("|--force|--|"), "and goes in once the player agreed");
                look = add(ModZip(pc, "Warns"));
                Is(lines(look["warnings"]) == "Levels.rpf\\x.txt: not in a folder named as an archive or texture store of the game, so it is left out.", "vicerpf's warnings are shown: " + lines(look["warnings"]));
                done = pc.Commit(look);
                Is((bool)done["done"] && L(done["said"]).Length == 1 && !lines(done["said"]).Contains("rebuilt, not written"), "again at the end, without the notes for modders: " + lines(done["said"]));
                look = add(ModZip(pc, "Lists"));
                Is((bool)look["listed"] && lines(look["changes"]) == "Remove " + mods + @"\loose\old.ymt" + "\nReplace " + mods + @"\rpf\common.rpf" + "\nReplace " + mods + @"\rpf\levels.rpf" + "\nAdd " + mods + @"\rpf\levels.rpf.kept" +
                   "\nAdd " + mods + @"\vicerpf\packages\lists\vicerpf-mod.json", "a vicerpf that lists what it writes has that in the review: " + lines(look["changes"]));
                Is(lines(look["notes"]).Contains(@"The rpf\levels.rpf that’s there now isn’t vicerpf’s. It’s kept as rpf\levels.rpf.kept."), "and says where the player's own archive goes: " + lines(look["notes"]));
                foreach (string how in new[] { "Lists nothing", "Lists oddly" })
                {
                    look = add(ModZip(pc, how));
                    Is(!(bool)look["listed"] && L(look["changes"]).Length == 0 && lines(look["notes"]).Contains("rebuilds the game archives"), how + ", so the review goes without: " + lines(look["changes"]));
                }

                // A name can't become an option, and every command names the folder.
                string odd = ModZip(pc, "--force", "1", "-- odd 'name' & co.zip");
                works(add(odd));
                Is(list().EndsWith("--force 1") && calls().Contains("|--|" + Path.Combine(pc.At, "The Game") + "|" + odd + "\n") && calls().Split('\n').Where(c => c != "").All(c => c.Contains("|--mods|" + mods + "|")),
                   "names and paths stay names and paths");
                works(pc.Ask("review", ask("remove", named("--force"))));
                Is(calls().Contains("mod|uninstall|--mods|" + mods + "|--json|--|" + Path.Combine(pc.At, "The Game") + "|--force\n"), "also when it's removed");

                // On and off.
                look = pc.Ask("review", ask("off", named("Second mod")));
                works(look);
                Is(list() == "First mod 1.1, Second mod 2.0 off, Old build 1.0, Warns 1.0", "one is turned off: " + list());
                Is(pc.Refused("review", ask("off", named("Second mod"))).Contains("is off already"), "once");
                works(pc.Ask("review", ask("on", named("Second mod"))));
                Is(!list().Contains("off"), "and on again");
                Is(pc.Refused("review", ask("off", named("second mod"))).Contains("isn’t there any more"), "a mod that isn't on the list is refused");
                Is(pc.Refused("review", ask("all", "")) == "Unknown task." && pc.Refused("review", ask("add", ",\"own\":\"game:99\"")).Contains("isn’t on the list"), "so is anything the page can't ask");

                // What isn't a mod, or can't go in.
                before = pc.Snap();
                var other = Dropped(pc, Zipped(Path.Combine(pc.At, @"downloads\page.zip"), "readme.html", "x"));
                Is(other["game"] == null && L(other["refused"]).Length == 1, "a ZIP without a mod in it is refused like any other file");
                Is(pc.Refused("review", ask("add", bring(ModZip(pc, "Needs mod")))) == null, "a mod that has what it needs is taken");
                works(pc.Ask("review", ask("off", named("First mod"))));
                works(pc.Ask("review", ask("remove", named("First mod"))));
                string why = pc.Refused("review", ask("add", bring(ModZip(pc, "Needs mod"))));
                Is(why == "Needs mod requires First mod, which is not installed: install First mod first (look for it on the page of Needs mod).", "and one that hasn't is told what's missing: " + why);
                works(add(first));
                string changed = ModZip(pc, "Changed");
                look = add(changed);
                File.AppendAllText(changed, "x");
                before = state();
                done = pc.Commit(look);
                Is(!(bool)done["done"] && ((string)done["error"]).Contains("changed since you looked it over") && state() == before, "a mod that changed after the review isn't added");

                // vicerpf can read a big mod for a while. It stops when the page is left or asks for another review.
                string big = bring(ModZip(pc, "Big"));
                before = state();
                Func<int, string> turn = n => ",\"turn\":" + n;
                Func<int, Task<string>> reading = n =>
                {
                    int was = calls().Length;
                    var one = Task.Run(() => pc.Refused("review", ask("add", big + turn(n))));
                    for (int i = 0; i < 1500 && !calls().Substring(was).Contains("Big 1.0.zip"); i++)
                        Thread.Sleep(20);
                    Is(!one.IsCompleted && calls().Substring(was).Contains("mod|check|"), "a big mod is being read");
                    return one;
                };
                var left = reading(0);
                pc.Ask("leavereview");
                Is(left.Wait(20000) && left.Result != null && list().Contains("First mod 1.0") && state() == before, "a review nobody waits for stops, and the page gets its next answer");
                left = reading(0);
                look = pc.Ask("review", ask("off", named("First mod")));
                Is(left.Wait(20000) && left.Result != null && (string)look["name"] == "First mod", "another review takes its place");
                pc.Ask("leavereview");
                works(look);
                works(pc.Ask("review", ask("on", named("First mod"))));

                // The page's requests can get here in another order, so it says which review it left.
                left = reading(3);
                pc.Ask("leavereview", "{\"turn\":1}");
                Is(!left.Wait(500), "leaving the review before doesn't stop this one");
                Is(pc.Refused("review", ask("off", named("First mod") + turn(2))) != null && !left.Wait(500), "nor does an older review that gets here last");
                pc.Ask("leavereview", "{\"turn\":3}");
                Is(left.Wait(20000) && left.Result != null, "leaving this one does");
                pc.Ask("leavereview", "{\"turn\":4}");
                int asked = calls().Length;
                Is(pc.Refused("review", ask("add", big + turn(4))) != null && calls().Length == asked, "a review that was left before it got here isn't begun");
                look = pc.Ask("review", ask("off", named("First mod") + turn(5)));
                Is((string)look["name"] == "First mod", "and the next one is answered");
                pc.Bridge.LeaveReview();
                look = pc.Ask("review", ask("off", named("First mod") + turn(1)));
                Is((string)look["name"] == "First mod", "a page that starts again counts from the start");

                // Failures put everything back, also the mod loader.
                File.WriteAllText(loader, "MZ an older one");
                Is((string)pc.Ask("gamemods", on)["loader"] == "other", "a mod loader that isn't this one's is noticed");
                before = state();
                foreach (var bad in new[] { Tuple.Create("Held", "Another program has one of the files open."), Tuple.Create("Silent", "didn’t say why"), Tuple.Create("Breaks", "didn’t say why"), Tuple.Create("Full", "the disk is full") })
                {
                    done = pc.Commit(add(ModZip(pc, bad.Item1)));
                    Is(!(bool)done["done"] && !(bool)done["cancelled"] && ((string)done["error"]).Contains(bad.Item2) && L(done["stuck"]).Length == 0 && state() == before, bad.Item1 + " leaves everything as it was: " + done["error"]);
                }
                look = add(ModZip(pc, "Slow"));
                pc.Bridge.Progress = (p, f) =>
                {
                    if (p == 20)
                    {
                        Is(File.ReadAllText(archive) == "half" && File.ReadAllText(loader) != "MZ an older one", "it's halfway");
                        pc.Ask("cancel");
                    }
                };
                done = pc.Commit(look);
                Is(!(bool)done["done"] && (bool)done["cancelled"] && state() == before, "stopping halfway puts it all back: " + done["error"]);

                // An archive of the player's own that changes meanwhile isn't the mod.
                File.WriteAllText(extra, "my own");
                look = add(ModZip(pc, "Slow"));
                pc.Bridge.Progress = (p, f) =>
                {
                    if (p != 20)
                        return;
                    File.WriteAllText(extra, "my own, saved again");
                    pc.Ask("cancel");
                };
                done = pc.Commit(look);
                Is(!(bool)done["done"] && (bool)done["cancelled"] && L(done["said"]).Length == 0 && !list().Contains("Slow"), "a mod that was stopped isn't in because another file changed: " + lines(done["said"]) + done["error"]);
                File.Delete(extra);
                Is(state() == before, "and it's all back");

                // Another program has the mod loader open meanwhile, so the old one can't go back. That one is in the backup.
                look = add(ModZip(pc, "Slow"));
                FileStream open = null;
                pc.Bridge.Progress = (p, f) =>
                {
                    if (p != 20)
                        return;
                    open = File.Open(loader, FileMode.Open, FileAccess.Read, FileShare.Read);
                    pc.Ask("cancel");
                };
                done = pc.Commit(look);
                open.Dispose();
                Is(!(bool)done["done"] && lines(done["stuck"]) == loader && (bool)done["backup"], "a mod loader that couldn't be put back is named, with its backup: " + lines(done["stuck"]));
                File.WriteAllText(loader, "MZ an older one");
                Is(state() == before, "and nothing else is left");
                pc.Bridge.Progress = (p, f) => {};

                string part = Path.Combine(mods, @"vicerpf\packages\Litters~new");
                done = pc.Commit(add(ModZip(pc, "Litters")));
                Is(!(bool)done["done"] && (string)done["error"] == "The disk is full." && L(done["stuck"]).Length == 0 && Directory.Exists(part), "nor is it done when a folder couldn't be deleted: " + done["error"] + lines(done["said"]));
                Directory.Delete(part, true);
                Is(state() == before, "and the rest is as it was");

                // Stopped or failed when everything was written already: then it's done, and that's what the page hears.
                Action<string> says = s => File.WriteAllText(Path.Combine(own, "says.txt"), s);
                Action<int> stopAt = percent => pc.Bridge.Progress = (p, f) =>
                {
                    if (p == percent)
                        pc.Ask("cancel");
                };
                string had = list();
                look = add(ModZip(pc, "Late"));
                stopAt(99);
                says("late");
                done = pc.Commit(look);
                Is((bool)done["done"] && !(bool)done["cancelled"] && lines(done["said"]) == "It was done before it could be stopped." && L(done["stuck"]).Length == 0 && list() == had + ", Late 1.0" &&
                       File.ReadAllText(loader).EndsWith("0.2.10"), "a mod that's in before it could be stopped is in: " + lines(done["said"]) + done["error"]);
                says("");
                look = add(ModZip(pc, "Late"));
                says("late");
                done = pc.Commit(look);
                Is((bool)done["done"] && lines(done["said"]) == "It was done before it could be stopped.", "also when the list is the same as before: " + lines(done["said"]) + done["error"]);
                says("");
                look = pc.Ask("review", ask("off", named("Late")));
                says("late fails");
                done = pc.Commit(look);
                Is((bool)done["done"] && lines(done["said"]) == "It’s done, but something went wrong at the end: Old archives can’t be deleted." && list().EndsWith("Late 1.0 off"), "nor does a late failure undo it: " + lines(done["said"]) + done["error"]);
                says("");
                look = pc.Ask("review", ask("remove", named("Late")));
                says("late");
                done = pc.Commit(look);
                Is((bool)done["done"] && list() == had, "the same goes for removing one: " + done["error"]);
                says("");
                look = pc.Ask("review", ask("rebuild", ""));
                says("late textures");
                done = pc.Commit(look);
                Is((bool)done["done"] && lines(done["said"]) == "It was done before it could be stopped.", "and for a rebuild that only writes textures: " + lines(done["said"]) + done["error"]);
                says("");
                Directory.Delete(Path.Combine(mods, @"rpf\data"), true);
                pc.Bridge.Progress = (p, f) => {};

                // When it isn't sure that it's back, it says so, and nothing more is added on top. The mod loader stays with it.
                File.WriteAllText(loader, "MZ an older one");
                Func<string, string> without = s => String.Join("\n", s.Split('\n').Where(f => !f.StartsWith(loader + "|")));
                look = add(ModZip(pc, "Breaks"));
                says("unfinished");
                done = pc.Commit(look);
                Is(!(bool)done["done"] && lines(done["stuck"]) == Path.Combine(mods, "rpf") && File.ReadAllText(loader).EndsWith("0.2.10") && !(bool)done["backup"], "a mods folder that may be halfway is named: " + lines(done["stuck"]));
                said = pc.Ask("gamemods", on);
                Is(((string)said["unfinished"]).EndsWith("is only known with the game folder.") && L(said["mods"]).Length > 0, "the page says so too: " + said["unfinished"]);
                Is(pc.Refused("review", ask("add", bring(first))).Contains("An earlier change isn’t finished."), "nothing goes on top of it");
                says("held");
                Is(L(pc.Ask("gamemods", on)["mods"]).Length > 0 && without(state()) == without(before), "the next look puts it back, also when the game's files are open");
                says("fails");
                Is(pc.Refused("gamemods", on) == "Mods.json can’t be read.", "a list that can't be read is an error, not an empty list");
                says("hangs");
                Vicerpf.Patience = 1500;
                Is(pc.Refused("gamemods", on).Contains("took too long") && pc.Refused("review", ask("add", bring(first))).Contains("took too long"), "a list that never comes is given up");
                Vicerpf.Patience = 120000;
                says("leftovers");
                Is((int)pc.Ask("gamemods", on)["leftovers"] == 1, "old files that the game still had open are counted");

                // After an update of the game.
                File.WriteAllText(loader, "MZ an older one");
                says("updated");
                said = pc.Ask("gamemods", on);
                Is((string)said["outdated"] == "They were built for version 1.0.2.1 of the game, and it’s now 1.0.3.0.", "mods for the game before its update are pointed out");
                done = pc.Commit(pc.Ask("review", ask("rebuild", "")));
                said = pc.Ask("gamemods", on);
                Is((bool)done["done"] && lines(done["said"]) == "Made for another game version, check them: First mod (made for 1.0.2.1)." && said["outdated"] == null && (string)said["loader"] == "", "and built again, with the right mod loader: " + lines(done["said"]));
                Is(Directory.GetFiles(Path.Combine(pc.Found.Home, "Backups"), "*.bak", SearchOption.AllDirectories).Any(f => File.ReadAllText(f) == "MZ an older one") && !(bool)done["backup"], "the other mod loader is backed up, and the page doesn't offer it as one of the mods");

                // Taking things away works without GitHub. With the last mod, the mod loader goes.
                away = true;
                look = add(ModZip(pc, "First mod", "1.2"));
                Is(lines(look["notes"]).Contains("GitHub can’t be reached"), "adding works too, and says which vicerpf it uses");
                lock (tried) tried.Clear();
                foreach (string name in list().Split(',').Select(n => n.Trim()).Select(n => n.Substring(0, n.LastIndexOf(' '))).ToArray())
                {
                    Is(File.Exists(loader), "the mod loader stays while there are mods");
                    works(pc.Ask("review", ask("remove", named(name))));
                }
                lock (tried) Is(tried.Count == 0, "removing doesn't go online");
                away = false;
                Is(list() == "" && !File.Exists(loader) && !File.Exists(archive), "the last one takes the mod loader along");
                Is(pc.Refused("review", ask("rebuild", "")) == "There are no game mods to rebuild.", "then there is nothing to rebuild");
                says("leftovers");
                works(pc.Ask("review", ask("rebuild", "")));
                Is((int)pc.Ask("gamemods", on)["leftovers"] == 0 && !File.Exists(loader), "but an old archive can be cleaned up, without a mod loader");

                // The mod loader stays as long as something may need it, and goes when it's from an earlier download too.
                works(add(first));
                look = pc.Ask("review", ask("remove", named("First mod")));
                Is(lines(look["changes"]) == "Remove " + loader, "removing the last one names the mod loader");
                says("unfinished");
                done = pc.Commit(look);
                Is(!(bool)done["done"] && lines(done["stuck"]) == Path.Combine(mods, "rpf") && File.Exists(loader), "it's back when the removal isn't sure");
                says("");
                string mine = pc.Put(Path.Combine(mods, @"rpf\mine.rpf").Substring(pc.At.Length + 1), "my own");
                look = pc.Ask("review", ask("remove", named("First mod")));
                done = pc.Commit(look);
                Is((bool)done["done"] && list() == "" && File.Exists(loader) && lines(done["said"]).StartsWith("The mod loader stays, for the files of your own"), "and when the player has archives of their own: " + lines(done["said"]) + done["error"]);
                works(add(first));
                look = pc.Ask("review", ask("remove", named("First mod")));
                says("loader");
                done = pc.Commit(look);
                says("");
                Is((bool)done["done"] && list() == "" && (bool)done["backup"] && lines(done["said"]).StartsWith("The mod loader couldn’t be put back") && lines(done["said"]).Contains("00000.bak"),
                   "a mod loader that can't come back isn't said to stay: " + lines(done["said"]) + done["error"]);
                string saved = Directory.GetFiles(Path.Combine(pc.Found.Home, "Backups"), "00000.bak", SearchOption.AllDirectories).OrderBy(File.GetCreationTimeUtc).Last();
                File.Copy(saved, loader, true);
                Is(File.ReadAllText(loader).EndsWith("0.2.10"), "and the backup has it under that name");
                says("leftovers");
                Is(L(pc.Ask("review", ask("rebuild", ""))["changes"]).Length == 0, "cleaning up leaves it then too");
                File.Delete(mine);
                look = pc.Ask("review", ask("rebuild", ""));
                Is(lines(look["changes"]) == "Remove " + loader, "and takes it along when nothing needs it");
                works(look);
                works(add(first));
                mine = pc.Put(Path.Combine(mods, @"rpf\data\ttdb\ui\ttdb_ui.ttpf").Substring(pc.At.Length + 1), "my own");
                done = pc.Commit(pc.Ask("review", ask("remove", named("First mod"))));
                Is((bool)done["done"] && File.Exists(loader) && L(done["said"]).Length == 1, "it stays for textures of their own too: " + lines(done["said"]) + done["error"]);
                File.Delete(mine);
                works(add(first));
                byte[] same = File.ReadAllBytes(loader);
                mine = pc.Put(Path.Combine(mods, @"rpf\left.rpf").Substring(pc.At.Length + 1), "vicerpf's old one");
                look = pc.Ask("review", ask("remove", named("First mod")));
                says("leftovers");
                done = pc.Commit(look);
                Is((bool)done["done"] && !File.Exists(loader) && L(done["said"]).Length == 0, "but not for an archive vicerpf couldn't remove: " + lines(done["said"]) + done["error"]);
                File.WriteAllBytes(loader, same);
                look = pc.Ask("review", ask("rebuild", ""));
                Is(lines(look["changes"]) == "Remove " + loader, "and cleaning that up takes it along: " + lines(look["changes"]));
                works(look);
                File.Delete(mine);
                works(add(first));
                Publish("0.18.0", "0.2.11");
                pc.Ask("gameget", on);
                Is((string)pc.Ask("gamemods", on)["loader"] == "other", "an older one is noticed after a newer one came");
                works(pc.Ask("review", ask("remove", named("First mod"))));
                Is(!File.Exists(loader), "but it's still this app's own, so it goes with the last mod");
                Publish("0.18.0", "0.2.12");
                look = add(first);
                Is(lines(look["notes"]).Contains("The mod loader was updated to 0.2.12 first."), "the review says when a newer mod loader came: " + lines(look["notes"]));
                lock (rpf) rpf["vicerpf/latest"] = Files.Utf8.GetBytes("<html>Sign in to this network</html>");
                look = add(first);
                Is(lines(look["notes"]).Contains("The newest vicerpf couldn’t be checked or saved, so this uses the vicerpf 0.18.0 that’s on this PC."), "an answer that isn't a release doesn't stop it: " + lines(look["notes"]));
                Publish("0.18.0", "0.2.10");

                works(add(first));
                File.WriteAllText(loader, "MZ someone's own");
                File.WriteAllBytes(Path.Combine(own, "loaders.txt"), new byte[] { 0xB4, 10 });  // not UTF-8
                look = pc.Ask("review", ask("remove", named("First mod")));
                works(look);
                Is(File.Exists(loader) && lines(look["notes"]).Contains("vicerpf_mods.dll stays"), "one that this app didn't put there stays");
                File.Delete(loader);

                // Kerosene and game mods leave each other alone.
                works(add(first));
                before = String.Join("\n", state().Split('\n').Where(f => f.Contains(@"\rpf\") || f.Contains("vicerpf")));
                pc.Do("remove", "", id);
                Is(String.Join("\n", state().Split('\n').Where(f => f.Contains(@"\rpf\") || f.Contains("vicerpf"))) == before && list() == "First mod 1.0", "removing Kerosene leaves them");
                works(pc.Ask("review", ask("off", named("First mod"))));
                works(pc.Ask("review", ask("remove", named("First mod"))));
                Is(list() == "", "and they can still be turned off and removed");

                // Going back to an earlier Kerosene doesn't take the mod loader from the game mods that came since.
                pc.Do("install", "", id);
                pc.Age();
                pc.Do("update", "", id);
                var made = BackedUp(pc)[0];
                works(add(first));
                File.WriteAllText(loader, "MZ an older one");
                int backups = BackedUp(pc).Length;
                works(pc.Ask("review", ask("rebuild", "")));
                Is(BackedUp(pc).Length == backups, "a mod loader that was replaced is no backup of Kerosene");
                look = pc.Review("back", Id(made), id);
                Is(!lines(look["changes"]).Contains(loader) && (bool)pc.Commit(look)["done"] && File.ReadAllText(loader).EndsWith("0.2.10") && list() == "First mod 1.0", "it stays when Kerosene goes back: " + lines(look["changes"]));

                // While the game runs.
                look = add(first);
                before = state();
                running = true;
                why = pc.Refused("review", ask("add", bring(first)));
                Is(why != null && why.Contains("Close"), "no mod is looked over while the game runs: " + why);
                running = false;
                look = add(first);
                running = true;
                done = pc.Commit(look);
                running = false;
                Is(!(bool)done["done"] && ((string)done["error"]).Contains("Close") && state() == before, "nor added when it was started since: " + done["error"]);

                // A folder the app can't use, as on a network drive.
                string launcher = Path.Combine(pc.At, @"ra\app.skuza.vodka\launcher-config.json"), set = File.ReadAllText(launcher);
                File.WriteAllText(launcher, new JavaScriptSerializer().Serialize(new { paths = new { gameDir = @"\\?\" + Path.Combine(pc.At, "The Game") } }));
                said = pc.Ask("gamemods", on);
                Is((bool)said["works"] && said["game"] == null, "a game folder the app can't use counts as none, and the page still opens");
                File.WriteAllText(launcher, set);

                // Without the game's folder.
                Directory.Delete(Path.Combine(pc.At, "The Game"), true);
                said = pc.Ask("gamemods", on);
                Is(said["game"] == null && pc.Refused("review", ask("add", bring(first))).Contains("Set the game’s folder in VODKA"), "a game folder that isn't there is said");

                // Then the player can choose it.
                var it = new Dictionary<string, object> { { "target", Int32.Parse(id) } };
                Func<string, string> choose = folder =>
                {
                    try
                    {
                        pc.Bridge.ChooseGame(it, folder);
                        return null;
                    }
                    catch (InvalidDataException e)
                    {
                        return e.Message;
                    }
                };
                string moved = Path.Combine(pc.At, "Moved Größe 日本");
                why = choose(pc.At);
                Is(why == "The game isn’t in that folder. Choose the one with game_scarlett_master.exe in it." && pc.Ask("gamemods", on)["game"] == null, "a folder without the game in it is refused: " + why);
                pc.Put(@"Moved Größe 日本\game_scarlett_master.exe", "x");
                Is(choose(moved) == null, "the right one is taken");
                said = pc.Ask("gamemods", on);
                Is((string)said["game"] == moved && (bool)said["chosen"], "and remembered");
                look = add(first);
                Is(lines(look["notes"]).Contains(moved), "the review names it");
                works(look);
                pc.Put(@"The Game\game_scarlett_master.exe", "x");
                said = pc.Ask("gamemods", on);
                Is((string)said["game"] == Path.Combine(pc.At, "The Game") && !(bool)said["chosen"], "the emulator's own setting comes first");
                Directory.Delete(Path.Combine(pc.At, "The Game"), true);
                Directory.Delete(moved, true);
                Is(pc.Ask("gamemods", on)["game"] == null, "a chosen one that's gone is asked again");
                File.WriteAllText(Path.Combine(own, "game-folders.txt"), "\t\n" + mods + "\t\"<|>\0\nx");
                Is(pc.Ask("gamemods", on)["game"] == null, "so is a damaged one");
                File.WriteAllBytes(Path.Combine(own, "game-folders.txt"), new byte[] { 0xB4, 9, 0xB4, 10 });
                Is(pc.Ask("gamemods", on)["game"] == null, "also one that isn't UTF-8");
                pc.Put(@"Moved Größe 日本\game_scarlett_master.exe", "x");
                Is(choose(moved) == null && (string)pc.Ask("gamemods", on)["game"] == moved, "and choosing again mends it");
            }
        }

        static void FetchingVicerpf()
        {
            lock (oneFetch)
            {
                // More than one mod, and a mod among other files.
                var pc = WithGame("vicerpf");
                string on = "{\"target\":" + pc.Emulators[0]["id"] + "}";
                string addon = Zipped(Path.Combine(pc.At, @"downloads\Lib.zip"), "mods/lib.asi", AddonFile("io.x.lib", "The Library", "2.0.1"));
                var mixed = Dropped(pc, ModZip(pc, "A"), addon, ModZip(pc, "B"));
                Is(L(mixed["added"]).Length == 1 && (string)((Dictionary<string, object>)mixed["game"])["name"] == "A" && L(mixed["refused"]).Length == 1 &&
                       ((string)((Dictionary<string, object>)L(mixed["refused"])[0])["why"]).Contains("one at a time. Add this one after A."), "addons stay with the page's list, and game mods go one at a time");
                string folder = Path.GetDirectoryName(pc.Put(@"downloads\folder\inner\vicerpf-mod.json", "{\"name\":\"In a folder\",\"version\":\"3\"}"));
                var game = (Dictionary<string, object>)Dropped(pc, Path.GetDirectoryName(folder))["game"];
                Is((string)game["name"] == "In a folder" && (string)game["from"] == "folder" && !new JavaScriptSerializer().Serialize(game).Contains("downloads"), "an unpacked one works, and the page isn't told where it is");
                game = (Dictionary<string, object>)Dropped(pc, Zipped(Path.Combine(pc.At, @"downloads\odd.zip"), "vicerpf-mod.json", "not JSON"))["game"];
                Is((string)game["name"] == "odd", "one with a broken list goes by its file, until vicerpf says what's wrong");

                pc.Put(@"downloads\long list\vicerpf-mod.json", "{\"name\":\"Long list\",\"version\":\"3\",\"notes\":\"" + new string('x', 3 << 20) + "\"}");
                game = (Dictionary<string, object>)Dropped(pc, Path.Combine(pc.At, @"downloads\long list"))["game"];
                Is((string)game["name"] == "Long list", "a long list is read, as from a ZIP");

                // Bigger than what the app takes for an addon.
                string big = ModZip(pc, "Big");
                using (var s = new FileStream(Path.Combine(pc.At, @"downloads\big.zip"), FileMode.Create))
                using (var zip = new ZipArchive(s, ZipArchiveMode.Create))
                {
                    using (var e = zip.CreateEntry("common.rpf/big.bin", CompressionLevel.NoCompression).Open())
                        for (int i = 0; i < 100; i++)
                            e.Write(new byte[1 << 20], 0, 1 << 20);
                    using (var e = zip.CreateEntry("vicerpf-mod.json").Open())
                    {
                        var b = Files.Utf8.GetBytes("{\"name\":\"Big\",\"version\":\"1\"}");
                        e.Write(b, 0, b.Length);
                    }
                }
                Is((string)((Dictionary<string, object>)Dropped(pc, Path.Combine(pc.At, @"downloads\big.zip"))["game"])["name"] == "Big", "a mod can be bigger than an addon");

                // Downloads.
                string own = Path.Combine(pc.Found.Home, "vicerpf");
                away = true;
                Is(pc.Refused("gameget", on).StartsWith("vicerpf couldn’t be downloaded. Check your connection."), "offline, the first time says so");
                away = false;
                Action<string, string, Action> refuses = (what, says, spoil) =>
                {
                    Publish("0.18.0", "0.2.10");
                    lock (rpf) spoil();
                    string why = pc.Refused("gameget", on);
                    Is(why != null && why.Contains(says) && pc.Ask("gamemods", on)["here"] == null && (!Directory.Exists(own) || Directory.GetDirectories(own).Length == 0), what + ": " + why);
                };
                Func<string, string, string, byte[]> with = (key, from, to) => Files.Utf8.GetBytes(Files.Utf8.GetString(rpf[key]).Replace(from, to));
                const string file = "vicerpf-v0.18.0-windows-x64.zip";
                refuses("a download that isn't what was published", "doesn’t match its checksum", () => rpf["vicerpf/" + file] = rpf["vicerpf/" + file].Concat(new byte[] { 0 }).ToArray());
                refuses("a mod loader that isn't", "doesn’t match its checksum", () => rpf["vicerpf-modloader/vicerpf_mods.dll"] = Files.Utf8.GetBytes("other"));
                refuses("checksums that disagree", "checksums disagree", () => rpf["vicerpf/SHA256SUMS"] = with("vicerpf/SHA256SUMS", Files.Hash(rpf["vicerpf/" + file]), new string('a', 64)));
                refuses("a release in another form", "Unknown vicerpf release", () => rpf["vicerpf/latest"] = with("vicerpf/latest", "v0.18.0", "v0.18.0-beta"));
                refuses("one that's too old for the app", "needs vicerpf 0.18.0", () => Publish("0.17.0", "0.2.8"));

                Publish("0.18.0", "0.2.10");
                var heard = new List<int>();
                pc.Bridge.Fetched = p => heard.Add(p);
                Is((string)pc.Ask("gameget", on)["here"] == "0.18.0", "the right one is taken");
                Is(heard.SequenceEqual(heard.Distinct().OrderBy(p => p)) && heard.Last() == 100 && heard.Count(p => p > 0 && p < 100) > 20, "the page is told how much of it is here: " + String.Join(",", heard));
                heard.Clear();
                lock (tried) tried.Clear();
                pc.Ask("gameget", on);
                Is(heard.Count == 0, "and nothing when nothing is downloaded");
                lock (tried) Is(!tried.Any(a => a.EndsWith(".zip") || a.EndsWith(".dll")), "and not downloaded again");
                Publish("0.18.0", "0.2.11");
                pc.Ask("gameget", on);
                Is(File.ReadAllText(Path.Combine(own, @"0.18.0\vicerpf_mods.dll")).EndsWith("0.2.11"), "a newer mod loader comes on its own");
                Publish("0.19.0", "0.2.11");
                Is((string)pc.Ask("gameget", on)["here"] == "0.19.0" && Directory.GetDirectories(own).Length == 1, "a newer vicerpf takes the older one's place");
                away = true;
                Is((string)pc.Ask("gameget", on)["here"] == "0.19.0", "offline, the one that's here does");
                away = false;

                // A review that's left doesn't wait for the newest vicerpf: not for the rest of a download, nor for what's asked next.
                Publish("0.20.0", "0.2.11");
                string review = "{\"mode\":\"game\",\"targets\":[" + pc.Emulators[0]["id"] + "],\"task\":\"rebuild\",\"turn\":", through = "There are no game mods to rebuild.";
                heard.Clear();
                lock (tried) tried.Clear();
                pc.Bridge.Fetched = p =>
                {
                    heard.Add(p);
                    if (p >= 30)
                        pc.Ask("leavereview", "{\"turn\":1}");
                };
                Is(pc.Refused("review", review + "1}") != through && heard.Last() < 50 && (string)pc.Ask("gamemods", on)["here"] == "0.19.0", "a download stops when its review is left: " + String.Join(",", heard));
                lock (tried) Is(tried.Last().EndsWith(".zip"), "and nothing more is asked for: " + tried.Last());
                heard.Clear();
                lock (tried) tried.Clear();
                asking = address => pc.Ask("leavereview", "{\"turn\":2}");
                Is(pc.Refused("review", review + "2}") != through && heard.Count == 0, "it also stops between two requests");
                lock (tried) Is(tried.Count == 1, "after the one it's at: " + tried.Count);
                asking = address => {};
                Is(pc.Refused("review", review + "3}") == through && heard.Last() == 100 && (string)pc.Ask("gamemods", on)["here"] == "0.20.0", "the next review gets it: " + String.Join(",", heard));
                away = true;
                Is((string)pc.Ask("gameget", on)["here"] == "0.20.0", "and offline that one does");
                away = false;
                Directory.Move(Path.Combine(own, "0.20.0"), Path.Combine(own, "0.17.0"));
                Is(pc.Ask("gamemods", on)["here"] == null, "one that's too old counts as none");

                // Where they work.
                Is(Vicerpf.Quote(@"D:\") == @"""D:\\""" && Vicerpf.Quote(@"a ""b\""") == @"""a \""b\\\""""" && Vicerpf.Quote("") == "\"\"", "words are quoted the way Windows splits them");
                var others = new Pc("no game mods", @"LARP\bin\larp-fixture.exe");
                Is(!(bool)others.Ask("gamemods", "{\"target\":0}")["works"], "a LARP that loads no mods isn't offered them");
                Is(others.Refused("gameget", "{\"target\":0}") != null && others.Refused("review", "{\"mode\":\"game\",\"targets\":[0],\"task\":\"rebuild\"}").Contains("doesn’t add game mods on"), "nor takes them when it's tried");
            }
        }
    }
}
