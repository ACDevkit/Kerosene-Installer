using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace KeroseneSetup
{
    // A support log for each session, from Setup 0.1.5 (mokkamokacaffe/Kerosene-Setup, MIT). It holds event codes
    // only: never a path, a URL, a name or an exception's message, so it can be shared without giving anything away.
    // %LOCALAPPDATA%\Kerosene\Setup\Logs, one UTF-8 file per session, UTC times, at most 64 KB. Never uploaded.
    // The backup index is separate: it needs exact paths to put files back.
    internal static class SetupLog
    {
        const int Limit = 64 * 1024;
        static readonly object Gate = new object();
        static FileStream output;
        static string path;
        static bool full;

        internal static string LogPath
        {
            get {
                lock (Gate) return path;
            }
        }

        static void Disable()
        {
            var previous = output;
            output = null;
            path = null;
            full = false;
            // Losing the log must never interrupt the installer or a rollback.
            try
            {
                if (previous != null)
                    previous.Dispose();
            }
            catch (Exception)
            {
            }
        }

        internal static void Start(string directory)
        {
            lock (Gate)
            {
                Disable();
                if (String.IsNullOrWhiteSpace(directory))
                    return;
                try
                {
                    var dir = Files.Full(directory);
                    Files.NoLinks(dir);
                    Directory.CreateDirectory(dir);
                    var name = "setup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
                               Guid.NewGuid().ToString("N").Substring(0, 12) + ".log";
                    var file = Files.Under(dir, name);
                    Files.NoLinks(file);
                    // One handle for the whole session, on a new file: never appended to an existing one.
                    output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                    path = file;
                    Append("setup.start version=" + Wizard.SetupVersion + " kerosene=" + Release.Bundled +
                           " windows=" + Environment.OSVersion.Version);
                }
                catch (Exception)
                {
                    Disable();
                }
            }
        }

        // Codes are plain words and numbers. Anything else is written as "redacted".
        static string Code(string value, int max)
        {
            if (value == null || value.Length > max || String.IsNullOrWhiteSpace(value))
                return "redacted";
            foreach (char c in value)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || " ._-=+,:;".IndexOf(c) >= 0))
                    return "redacted";
            return value;
        }

        // Called under Gate. Leaves room for one last line saying why the log ends.
        static void Append(string code)
        {
            string stamp = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z' ", CultureInfo.InvariantCulture);
            if (output.Position + stamp.Length + code.Length + 2 > Limit - 48)
            {
                code = "log.limit";
                full = true;
            }
            byte[] line = Encoding.ASCII.GetBytes(stamp + code + "\r\n");
            output.Write(line, 0, line.Length);
            output.Flush();
        }

        internal static void Write(string code)
        {
            lock (Gate)
            {
                if (output == null || full)
                    return;
                try
                {
                    Append(Code(code, 240));
                }
                catch (Exception)
                {
                    Disable();
                }
            }
        }

        internal static void Failure(string stage, Exception ex)
        {
            lock (Gate)
            {
                if (output == null || full)
                    return;
                try
                {
                    string code = "failure stage=" + Code(stage, 40);
                    for (int i = 0; ex != null && i < 3; ++i, ex = ex.InnerException)
                        code += (i == 0 ? " type=" : " cause=") + Code(ex.GetType().Name, 36) + " hr=0x" +
                                ex.HResult.ToString("X8", CultureInfo.InvariantCulture);
                    Append(code);
                }
                catch (Exception)
                {
                    Disable();
                }
            }
        }

        // The session so far, read while the installer keeps writing it.
        internal static string Snapshot()
        {
            string p = LogPath;
            if (String.IsNullOrEmpty(p))
                return null;
            try
            {
                using (var file = File.Open(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(file))
                    return reader.ReadToEnd();
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
