using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace KeroseneSetup
{
    // The app itself: its update from a made-up release onto a made-up copy, and its place in a made-up Start menu and a
    // registry key of the test's own. tests\Stub.cs stands in for the new version. No window opens.
    static partial class BridgeTests
    {
        static readonly Dictionary<string, byte[]> app = new Dictionary<string, byte[]>();
        static Action<string> asked = address => {};

        static void ServeApp(byte[] exe, string sum = null)
        {
            string hash = sum ?? Files.Hash(exe);
            lock (app)
            {
                app["latest"] = Files.Utf8.GetBytes("{\"tag_name\":\"v99.0.1\",\"assets\":[{\"name\":\"Kerosene-Installer.exe\",\"digest\":\"sha256:" + hash + "\"}]}");
                app["Kerosene-Installer-99.0.1-SHA256SUMS.txt"] = Files.Utf8.GetBytes(hash + "  Kerosene-Installer.exe\n");
                app["Kerosene-Installer.exe"] = exe;
            }
        }

        static byte[] FetchApp(string address, int max)
        {
            string name = address.Split('/').Last();
            byte[] b;
            lock (app) b = app[name];
            if (name != "Kerosene-Installer.exe")
                return b;
            // As a download comes in, in pieces.
            using (var s = new MemoryStream(b)) return Files.Read(s, max, (got, all) => { asked(address); if (Release.Heard != null) Release.Heard(got, all); }, b.Length);
        }

        static void Renewing()
        {
            var stub = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestStub.exe"));
            var pc = new Pc("renew", @"Vodka\vodka.exe");
            string folder = Path.Combine(pc.At, "Downloads"), exe = Path.Combine(folder, "Kerosene-Installer (1).exe");
            Directory.CreateDirectory(folder);
            var old = stub.Concat(new byte[] { 1 }).ToArray();
            Action<string> reset = mode =>
            {
                foreach (string f in Directory.GetFiles(folder))
                    for (int i = 0;; i++)
                        try { File.Delete(f); break; }
                        catch (UnauthorizedAccessException) { if (i > 100) throw; Thread.Sleep(100); }  // the made-up new version is still closing
                File.WriteAllBytes(exe, old);
                if (mode != null)
                    File.WriteAllText(Path.Combine(folder, "stub.txt"), mode);
            };
            Func<bool> untouched = () => Files.Digest(exe) == Files.Hash(old) && !File.Exists(exe + ".old") && !File.Exists(exe + ".new") && !pc.Bridge.Busy && !pc.Bridge.Renewing;
            reset(null);
            pc.Bridge.Desk = new Desktop(Path.Combine(pc.At, "p"), Path.Combine(pc.At, "s"), @"Software\KeroseneInstallerTests\none\", exe);
            Is(pc.Refused("appupdate").Contains("Check for updates first") && untouched(), "GitHub is asked first");

            // Something of a size, so there's a download to follow and to stop.
            var big = stub.Concat(new byte[3 << 20]).ToArray();
            ServeApp(big);
            Is((string)pc.Ask("check")["newApp"] == "99.0.1", "a newer app is found");
            var heard = new List<int>();
            pc.Bridge.Fetched = p => heard.Add(p);
            asked = a => { if (heard.Count == 5) { Is(pc.Bridge.Renewing && pc.Bridge.Busy, "it's busy meanwhile"); pc.Bridge.Answer("cancel", null, ""); } };
            Is(!(bool)pc.Ask("appupdate")["done"] && heard.Count == 5 && untouched(), "a stopped download changes nothing, after " + heard.Count);
            asked = a => {};
            heard.Clear();
            Is((bool)pc.Ask("appupdate")["done"], "the update works");
            Is(heard.SequenceEqual(heard.Distinct().OrderBy(p => p)) && heard.Last() == 100 && heard.Count > 20, "each percent is told once: " + heard.Count);
            Is(Files.Digest(exe) == Files.Hash(big) && Files.Digest(exe + ".old") == Files.Hash(old), "the new version is in its place, the one before beside it");
            SelfUpdate.CleanUp(exe);
            Is(Directory.GetFiles(folder).Length == 1, "and that one goes once it has closed");

            // A program that's closing: Windows denies its file for a moment.
            string closing = Path.Combine(folder, "closing.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), closing);
            using (Process.Start(new ProcessStartInfo(closing, "/c ping -n 2 127.0.0.1 >nul") { UseShellExecute = false, CreateNoWindow = true }))
            {
                bool denied = false;
                try { File.Delete(closing); } catch (UnauthorizedAccessException) { denied = true; }
                Batch.Patiently(() => File.Delete(closing), true);
                Is(denied && !File.Exists(closing), "the file of a program that's closing goes once it can");
            }

            // What can go wrong, with this version still there after each.
            reset(null);
            ServeApp(big, new string('1', 64));
            pc.Ask("check");
            Is(pc.Refused("appupdate").Contains("checksum") && untouched(), "a changed download is refused");
            ServeApp(new Release().Payload("larp").Data["ViceHook.dll"]);
            pc.Ask("check");
            Is(pc.Refused("appupdate").Contains("isn't Kerosene Installer 99.0.1") && untouched(), "another program is refused");
            ServeApp(big);
            pc.Ask("check");
            reset("quit");
            string said = pc.Refused("appupdate");
            Is(said.Contains("didn't start") && untouched(), "one that doesn't start is taken back: " + said + " " + String.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName)));
            reset(null);
            File.WriteAllText(exe + ".old", "mine");
            Is(pc.Refused("appupdate").Contains("Move this file away") && Files.Text(exe + ".old") == "mine" && Files.Digest(exe) == Files.Hash(old), "a file in the way stays");
        }

        static void Staying()
        {
            var pc = new Pc("start", @"Vodka\vodka.exe");
            string key = @"Software\KeroseneInstallerTests\" + Guid.NewGuid().ToString("N") + @"\", source = Path.Combine(pc.At, @"Downloads\Kerosene-Installer (1).exe");
            string programs = Path.Combine(pc.At, "Programs"), menu = Path.Combine(pc.At, "Start");
            Directory.CreateDirectory(Path.GetDirectoryName(source));
            File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, source);  // this test, which calls itself this version
            var desk = pc.Bridge.Desk = new Desktop(programs, menu, key, source);
            Func<string, string> entry = name =>
            {
                using (var k = Registry.CurrentUser.OpenSubKey(desk.Uninstall)) return k == null ? null : (string)k.GetValue(name);
            };
            try
            {
                Is((string)pc.Ask("start")["state"] == "no" && !Directory.Exists(programs) && !Directory.Exists(menu), "asking adds nothing");
                var a = pc.Ask("startmenu");
                Is((string)a["state"] == "here" && (string)a["version"] == App.SetupVersion && !(bool)a["running"], "it's added");
                Is(Files.Digest(desk.Exe) == Files.Digest(source) && Directory.GetFiles(menu).Select(Path.GetFileName).SequenceEqual(new[] { "Kerosene Installer.lnk" }), "one shortcut, with the app's name");
                Is(entry("DisplayName") == "Kerosene Installer" && entry("UninstallString") == "\"" + desk.Exe + "\" --uninstall", "and Installed apps has it");

                // Another build of the same version, tried out: nothing by itself, and only when asked.
                using (var more = File.Open(source, FileMode.Append)) more.WriteByte(0);
                Is(!desk.Refresh() && (string)pc.Ask("start")["state"] == "other", "a build that isn't signed waits to be asked");
                Is((string)pc.Ask("startmenu")["state"] == "here" && Files.Digest(desk.Exe) == Files.Digest(source), "and then takes its place");

                // 1.5.0 was there, and updated itself to this one.
                using (var k = Registry.CurrentUser.OpenSubKey(desk.Uninstall, true)) { k.SetValue("DisplayVersion", "1.5.0"); }
                var self = new Desktop(programs, menu, key, desk.Exe);
                Is(self.Refresh() && !self.Refresh() && File.Exists(desk.Shortcut) && entry("DisplayName") == "Kerosene Installer" && entry("DisplayVersion") == App.SetupVersion, "after an update from 1.5.0, Installed apps shows this version and the shortcut stays");
                File.Delete(desk.Shortcut);
                using (var k = Registry.CurrentUser.OpenSubKey(desk.Uninstall, true)) k.SetValue("DisplayVersion", "1.5.0");
                Is(self.Refresh() && Directory.GetFiles(menu).Length == 0, "a shortcut the player deleted stays away");
                Is((string)pc.Ask("start")["state"] == "no" && (string)pc.Ask("startmenu")["state"] == "here" && File.Exists(desk.Shortcut), "and can be put back");
                Directory.CreateDirectory(Path.Combine(menu, "Games"));
                File.Move(desk.Shortcut, Path.Combine(menu, @"Games\Kerosene Installer.lnk"));
                Is((string)pc.Ask("start")["state"] == "here", "one in a folder of the player's own counts");
                Directory.Delete(Path.Combine(menu, "Games"), true);
                Registry.CurrentUser.DeleteSubKeyTree(desk.Uninstall);
                Is(self.Refresh() && entry("DisplayName") == "Kerosene Installer", "a missing entry in Installed apps comes back");

                // A newer one is there.
                File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestStub.exe"), desk.Exe, true);
                string newer = Files.Digest(desk.Exe);
                a = pc.Ask("start");
                Is((string)a["state"] == "newer" && (string)a["version"] == "99.0.1" && pc.Refused("startmenu") != null && Files.Digest(desk.Exe) == newer, "a newer one is never replaced");

                using (var after = desk.Remove()) Is(after.WaitForExit(20000), "uninstalling finishes");
                Is(!Directory.Exists(desk.Folder) && Directory.GetFiles(menu).Length == 0 && entry("DisplayName") == null, "and takes the shortcut and the entry with it");
                Is((string)pc.Ask("start")["state"] == "no", "and it can be added again");
                pc.Bridge.Desk = new Desktop(programs, source, key, source);  // a Start menu that can't be written
                Is(pc.Refused("startmenu") != null && (string)pc.Ask("start")["state"] == "no" && entry("DisplayName") == null, "a failed add leaves nothing");
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(key.TrimEnd('\\'), false);
            }
        }
    }
}
