using System;
using System.IO;
using System.Reflection;
using System.Threading;

[assembly:AssemblyProduct("Kerosene Installer")]
[assembly:AssemblyVersion("99.0.1.0")]
[assembly:AssemblyInformationalVersion("99.0.1")]

// Stands in for a newer installer in the self-update tests: it answers as the real one does (SelfUpdate.Arrived), or fails
// the way stub.txt beside it says. It never opens a window.
static class Stub
{
    static int Main(string[] args)
    {
        string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "stub.txt");
        string mode = File.Exists(file) ? File.ReadAllText(file) : "";
        if (mode == "quit")
            return 1;
        if (mode != "hang" && args.Length == 2)
            using (var waiting = EventWaitHandle.OpenExisting(@"Local\KeroseneInstaller-Updated-" + args[1])) waiting.Set();
        if (mode == "hang" || args.Length == 2 && args[0] == "--sleep")
            Thread.Sleep(600000);  // until the test ends it, however slow the machine is
        return 0;
    }
}
