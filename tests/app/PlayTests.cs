using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;

namespace KeroseneSetup
{
    // Play, with small programs in a throwaway folder that do what the real ones do from outside: the launcher prepares and
    // then runs the game, and the game has a "window" once it was seen without one, so a slow PC can't miss that. They end by themselves and show nothing.
    static partial class BridgeTests
    {
        const string StandIn = @"
using System; using System.Diagnostics; using System.IO; using System.Threading;
class create_desktop_shortcut
{
    static int Main(string[] a)
    {
        string at = AppDomain.CurrentDomain.BaseDirectory, me = Process.GetCurrentProcess().ProcessName, mode = File.Exists(at + ""mode.txt"") ? File.ReadAllText(at + ""mode.txt"") : """";
        File.WriteAllText(at + me + "".args"", String.Join(""|"", a));
        if (me == ""vodka-launcher"")
        {
            if (mode == ""idle"") Thread.Sleep(3500);
            if (mode != """") return 0;
            Run(at + ""vodka.exe"", ""prepare-shaders""); Thread.Sleep(100); Run(at + ""vodka.exe"", ""run"");
            return 0;
        }
        if (me == ""vodka-continued-launcher"")
        {
            string to = File.ReadAllText(at + ""native.txt""); Thread.Sleep(300); Directory.CreateDirectory(to);
            File.Copy(at + me + "".exe"", to + ""larp.exe"", true); Run(to + ""larp.exe"", ""run"");
            return 0;
        }
        if (a.Length == 0) { Thread.Sleep(6000); return 0; }
        if (a[0] != ""run"" && a[0] != ""play"") { Thread.Sleep(500); return 0; }
        string seen = Environment.GetEnvironmentVariable(""KI_SEEN"");
        Thread.Sleep(300); for (int i = 0; i < 40 && seen != null && !File.Exists(seen); i++) Thread.Sleep(50);
        File.WriteAllText(at + ""window-"" + Process.GetCurrentProcess().Id, """"); Thread.Sleep(1700);
        return 0;
    }
    static void Run(string exe, string how) { using (var p = Process.Start(new ProcessStartInfo(exe, how) { UseShellExecute = false })) p.WaitForExit(); }
}";
        internal const string Launch = @"param([switch]$Intro, [switch]$SeriesS)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $PSScriptRoot
if (Test-Path (Join-Path $here 'broken.txt')) { throw 'options.ini: frame_rate is 30, 40 or 60, not 75' }
Write-Host 'starting'
$p = Start-Process -FilePath (Join-Path $PSScriptRoot 'larp.exe') -ArgumentList @('run', $SeriesS) -NoNewWindow -PassThru
$null = $p.Handle
$p.WaitForExit()
exit $p.ExitCode
";

        static void Quicker()
        {
            Session.Step = 40;
            Session.Gap = 500;
            Session.Patience = 1200;
            Session.Shows = id => Directory.EnumerateFiles(Path.Combine(root, "play"), "window-" + id, SearchOption.AllDirectories).Any();
        }

        static void Play()
        {
            var pc = new Pc("play", @"Vodka\vodka.exe", @"LARP\bin\larp.exe");
            string v = Path.Combine(pc.At, @"Games\Vodka"), l = Path.Combine(pc.At, @"Games\LARP");
            Is(pc.Emulators.All(e => (string)e["play"] == ""), "without a start file or launcher there is only the folder");
            string source = pc.Put("standin.cs", StandIn), exe = Path.Combine(pc.At, "standin.exe");
            using (var c = Process.Start(new ProcessStartInfo(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe"),
                                                              "/nologo /target:winexe /out:\"" + exe + "\" \"" + source + "\"") { UseShellExecute = false, CreateNoWindow = true }))
                c.WaitForExit();
            foreach (string to in new[] { Path.Combine(v, "vodka.exe"), Path.Combine(v, "vodka-launcher.exe"), Path.Combine(l, @"bin\larp.exe") })
                File.Copy(exe, to, true);
            pc.Put(@"Games\LARP\bin\launch.ps1", Launch);
            pc.Put(@"Games\LARP\configure.cmd", "x");
            pc.Take(pc.Ask("scan"));
            Func<string, int> at = name => (int)pc.Emulators.Single(e => (string)e["name"] == name)["id"];
            int vodka = at("VODKA"), larp = at("LARP");
            Is(pc.Emulators.All(e => (string)e["play"] == "play"), "VODKA and LARP start from here");

            var news = new List<Dictionary<string, object>>();
            var json = new JavaScriptSerializer();
            string seen = pc.Put("seen.txt", "");
            File.Delete(seen);
            Environment.SetEnvironmentVariable("KI_SEEN", seen);
            pc.Bridge.Playing = s =>
            {
                var said = (Dictionary<string, object>)json.DeserializeObject(json.Serialize(s));
                if ((string)said["stage"] == "preparing")
                    File.WriteAllText(seen, "");
                lock (news) news.Add(said);
            };
            Func<string, string> until = last =>
            {
                for (int i = 0; i < 400; i++)
                {
                    lock (news)
                        if (news.Count > 0 && last.Split('|').Contains((string)news.Last()["stage"]))
                            break;
                    Thread.Sleep(25);
                }
                lock (news) return String.Join(" ", news.Select(n => n["stage"]));
            };
            Func<int, string, string> play = (id, more) =>
            {
                lock (news) news.Clear();
                File.Delete(seen);
                return pc.Refused("play", "{\"target\":" + id + more + "}");
            };

            // VODKA: its launcher prepares, then runs the game.
            Is(play(vodka, "") == null, "VODKA starts");
            Is(pc.Refused("play", "{\"target\":" + larp + "}") != null, "one game at a time");
            string how = until("playing|ended|failed");
            Is(how == "preparing playing", "preparing isn't playing yet: " + how);
            Is((string)pc.Ask("game")["stage"] == "playing", "a page that opens again is told");
            how = until("ended|failed");
            Is(how == "preparing playing ended", "it's noticed when the game closes: " + how);
            Is(File.ReadAllText(Path.Combine(v, "vodka-launcher.args")) == "--play", "the launcher is asked the way its own shortcut asks");
            var time = (Dictionary<string, object>)news.Last()["played"];
            Is((int)time["last"] >= 1 && (int)time["last"] <= 10 && (int)time["total"] == (int)time["last"], "the time played is counted: " + time["last"]);
            Is(pc.Ask("game") == null, "no game runs now");

            // Its launcher has nothing to start, or closes again.
            pc.Put(@"Games\Vodka\mode.txt", "idle");
            Is(play(vodka, "") == null && until("waiting|failed|playing") == "waiting", "a launcher that waits for the player is said");
            pc.Ask("leave");
            Is(until("ended") == "waiting ended", "waiting can be stopped");
            pc.Put(@"Games\Vodka\mode.txt", "quit");
            for (int i = 0; i < 200 && Session.Find(new[] { Path.Combine(v, "vodka-launcher.exe") }) != null; i++)
                Thread.Sleep(25);
            Is(play(vodka, "") == null && until("failed|playing") == "failed" && ((string)news.Last()["text"]).Contains("closed without starting"), "a launcher that closes is said");

            // Settings of its launcher that would start something without Kerosene.
            string other = pc.Put(@"Other\vodka.exe", "x");
            pc.Put(@"ra\app.skuza.vodka\launcher-config.json", json.Serialize(new { paths = new { larpExe = other } }));
            Is((play(vodka, "") ?? "").Contains(other), "a launcher that would start another copy is said");
            pc.Put(@"ra\app.skuza.vodka\launcher-config.json", "{}");
            pc.Do("install", "", vodka.ToString());
            pc.Put(@"ra\app.skuza.vodka\launcher-config.json", json.Serialize(new { paths = new { larpExe = "" }, launch = new { disableNativeMods = true } }));
            Is((play(vodka, "") ?? "").Contains("Native mods are turned off"), "mods turned off in the launcher are said");

            // LARP: its own start file.
            Is((play(larp, "") ?? "").Contains("pick the game’s folder"), "LARP without a game folder is said");
            pc.Put(@"Title\game_scarlett_master.exe", "x");
            pc.Put(@"Games\LARP\game-dir.txt", "\uFEFF" + Path.Combine(pc.At, "Title") + "\r\n");
            Is(play(larp, "") == null, "LARP starts");
            how = until("ended|failed");
            Is(how == "preparing playing ended", "LARP is watched the same way: " + how);
            Is(File.ReadAllText(Path.Combine(l, @"bin\larp.args")) == "run|False", "as Series X");
            how = play(larp, ",\"small\":true") ?? until("ended|failed");
            Is(how.EndsWith("ended") && File.ReadAllText(Path.Combine(l, @"bin\larp.args")) == "run|True", "or as Series S: " + how);
            time = (Dictionary<string, object>)news.Last()["played"];
            Is((int)time["total"] > (int)time["last"], "time adds up over sessions");
            pc.Take(pc.Ask("scan"));
            Is(((Dictionary<string, object>)pc.Emulators.Single(e => (int)e["id"] == at("LARP"))["played"])["when"].Equals(time["when"]), "and is kept");
            pc.Put(@"Games\LARP\broken.txt", "");
            Is(play(larp, "") == null && until("failed|playing|ended") == "failed", "a start file that stops is said");
            string why = (string)news.Last()["text"];
            Is(why.Contains("frame_rate is 30, 40 or 60") && !why.Contains("CategoryInfo") && !why.Contains("launch.ps1:"), "with its own words: " + why);

            // Started by hand.
            lock (news) news.Clear();
            using (Process.Start(new ProcessStartInfo(Path.Combine(v, "vodka.exe"), "run") { UseShellExecute = false }))
                Thread.Sleep(500);
            Is(pc.Ask("game") != null && until("ended|failed").EndsWith("playing ended"), "a game started by hand is found and watched");

            // Vodka Continued's native version: the game runs from a folder that its first start makes.
            pc.Put(@"ra\app.skuza.vodka\launcher-config.json", "{}");
            pc.Put(@"Games\VC\vodka-continued.exe", "x");
            pc.Put(@"Games\VC\native.txt", Path.Combine(pc.At, @"ra\app.skuza.vodka\cache\native\0018f5\"));
            File.Copy(exe, Path.Combine(pc.At, @"Games\VC\vodka-continued-launcher.exe"), true);
            pc.Take(pc.Ask("scan"));
            Is(play(at("Vodka Continued"), "") == null, "Vodka Continued starts");
            how = until("ended|failed");
            Is(how == "preparing playing ended", "its native version is watched too: " + how);

            // EngineHook's own window is the same program as its game, and may stay open.
            string hooked = pc.Put(@"Games\E h\enginehook.exe", "");
            File.Copy(exe, hooked, true);
            pc.Put(@"Games\E h\game\game_scarlett_master.exe", "x");
            pc.Take(pc.Ask("scan"));
            lock (news) news.Clear();
            using (var window = Process.Start(new ProcessStartInfo(hooked) { UseShellExecute = false }))
            {
                Thread.Sleep(300);
                Is(pc.Ask("game") == null && !Target.Playing(hooked), "EngineHook's own window isn't the game");
                Is(play(at("EngineHook"), "") == null, "EngineHook starts");
                how = until("ended|failed");
                Is(how.EndsWith("playing ended") && File.ReadAllText(Path.Combine(pc.At, @"Games\E h\enginehook.args")).StartsWith("play|--|-skipToIIS"), "and its game is watched: " + how);
                window.WaitForExit();
            }
        }
    }
}
