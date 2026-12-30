using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;

namespace KeroseneSetup
{
    // Kerosene Installer as an app of its own on this PC, when the player asks for it: a copy in the folder Windows keeps
    // per-user programs in, a Start menu shortcut (what Windows Search finds) and an entry in Settings > Apps > Installed
    // apps. All of it belongs to the player's account, so there's no administrator prompt. The downloaded EXE works
    // without any of this.
    sealed class Desktop
    {
        // These never change: copies already out there go by them.
        internal const string AppId = "ACDevkit.KeroseneInstaller", FileName = "Kerosene-Installer.exe";
        const string Windows = @"Software\Microsoft\Windows\CurrentVersion\";

        internal readonly string Folder, Shortcut, Uninstall, AppPath, Source;
        internal Func<string, string> Publisher = Signature.Publisher;

        // While the app looks after its place in Windows as it opens, and the version it replaced there, if any.
        internal static volatile bool Settling;
        internal static volatile string Replaced;

        internal string Exe
        {
            get {
                return Path.Combine(Folder, FileName);
            }
        }

        internal bool Installed
        {
            get {
                return File.Exists(Exe);
            }
        }

        // Whether Windows Search can find it: the shortcut is there, also in a folder the player made for it.
        internal bool Linked
        {
            get {
                string menu = Path.GetDirectoryName(Shortcut);
                if (File.Exists(Shortcut))
                    return true;
                try
                {
                    return Directory.Exists(menu) && Directory.GetFiles(menu, Path.GetFileName(Shortcut), SearchOption.AllDirectories).Length > 0;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        // There once the player was asked whether to keep the app. 1.5.0 wrote "no" into the same file, for an app that only
        // installed: this one asks once more. Uninstalling forgets the answer, so a new download asks again.
        internal static string Answer(string home)
        {
            return Path.Combine(home, "start-menu.txt");
        }

        internal static bool Asked(string home)
        {
            Version when;
            return File.Exists(Answer(home)) && Version.TryParse(File.ReadAllText(Answer(home)).Trim(), out when) && when.Major >= 2;
        }

        // Whether the app that's running is the one on this PC, not a download.
        internal bool Running
        {
            get {
                return Files.CI.Equals(Path.GetFullPath(Source), Path.GetFullPath(Exe));
            }
        }

        internal Desktop()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                   Environment.GetFolderPath(Environment.SpecialFolder.Programs), Windows,
                   Assembly.GetExecutingAssembly().Location)
        {
        }

        internal Desktop(string programs, string startMenu, string registry, string source)
        {
            Folder = Path.Combine(programs, App.AppName);
            Shortcut = Path.Combine(startMenu, App.AppName + ".lnk");
            Uninstall = registry + @"Uninstall\KeroseneInstaller";
            AppPath = registry + @"App Paths\" + FileName;
            Source = source;
        }

        internal void Add()
        {
            bool had = Installed;
            try
            {
                Copy();
                Link();
                Register();
            }
            catch (Exception)
            {
                // All of it or none of it. A copy that was here before stays.
                if (!had)
                    try
                    {
                        Forget();
                        File.Delete(Exe);
                        Directory.Delete(Folder);
                    }
                    catch (Exception)
                    {
                    }
                throw;
            }
        }

        // The version in the Start menu, and whether it's this very app.
        internal string There
        {
            get {
                return Installed ? FileVersionInfo.GetVersionInfo(Exe).ProductVersion ?? "" : null;
            }
        }

        internal bool Same
        {
            get {
                return Installed && (Running || There == App.SetupVersion && new FileInfo(Exe).Length == new FileInfo(Source).Length &&
                                                    Files.Digest(Exe) == Files.Digest(Source));
            }
        }

        // A newer download that is opened brings the app on this PC up to date. It never goes back to an older one. Only a
        // signed release does this by itself: a build someone tries out waits to be asked. A shortcut that was deleted stays
        // away, and one that's there is written again, so it opens this version and says what it does.
        internal bool Refresh()
        {
            if (!Installed)
                return false;
            if (Running)
            {
                // It has updated itself: Installed apps still shows the version before.
                using (var key = Registry.CurrentUser.OpenSubKey(Uninstall))
                    if (key != null && key.GetValue("DisplayVersion") as string == App.SetupVersion)
                        return false;
                Register();
                Relink();
                return true;
            }
            string publisher = Publisher(Source);
            if (publisher == null || !SelfUpdate.SamePublisher(Publisher(Exe), publisher))
                return false;
            Version there, here = new Version(App.SetupVersion);
            string was = There;
            // One without a version is broken.
            if (Version.TryParse(was, out there) && (there > here || there == here && Files.Digest(Exe) == Files.Digest(Source)))
                return false;
            Copy();
            Register();
            Relink();
            Replaced = was;
            return true;
        }

        void Relink()
        {
            if (File.Exists(Shortcut))
                Link();
        }

        void Copy()
        {
            Files.NoLinks(Folder);
            Directory.CreateDirectory(Folder);
            Files.NoLinks(Exe);
            if (Running)
                return;
            string fresh = Exe + ".new";
            Files.NoLinks(fresh);
            try
            {
                File.Copy(Source, fresh, true);
                Files.Require(Files.Digest(fresh) == Files.Hash(File.ReadAllBytes(Source)), "The copy doesn't match this app. Try again.");
                if (File.Exists(Exe))
                    Batch.Patiently(() => File.Replace(fresh, Exe, null), true);
                else
                    File.Move(fresh, Exe);
            }
            finally
            {
                if (File.Exists(fresh))
                    File.Delete(fresh);
            }
        }

        void Register()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(Uninstall))
            {
                key.SetValue("DisplayName", App.AppName);
                key.SetValue("DisplayVersion", App.SetupVersion);
                key.SetValue("Publisher", "ACDevkit and contributors");
                key.SetValue("DisplayIcon", Exe + ",0");
                key.SetValue("InstallLocation", Folder);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                key.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                key.SetValue("URLInfoAbout", SelfUpdate.Project);
                key.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            // So Win+R finds it by its file name.
            using (var key = Registry.CurrentUser.CreateSubKey(AppPath)) key.SetValue("", Exe);
        }

        // Windows' own traces of the app: the shortcut and both registry entries.
        internal void Forget()
        {
            if (File.Exists(Shortcut))
                File.Delete(Shortcut);
            Registry.CurrentUser.DeleteSubKeyTree(Uninstall, false);
            Registry.CurrentUser.DeleteSubKeyTree(AppPath, false);
        }

        // From Installed apps. A running program can't delete itself, so a hidden command does it once this one has
        // closed. It names the one file, and only an empty folder goes with it.
        internal Process Remove()
        {
            Forget();
            foreach (string left in new[] { ".old", ".new" })  // from an update just before
                try
                {
                    File.Delete(Exe + left);
                }
                catch (Exception)
                {
                }
            var after = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                                             "/d /c \"(for /l %i in (1,1,30) do if exist \"%KI_EXE%\" (del /f /q \"%KI_EXE%\" 2>nul & " +
                                                 "if exist \"%KI_EXE%\" ping -n 2 127.0.0.1 >nul)) & rmdir \"%KI_DIR%\" 2>nul\"") {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory
            };
            after.EnvironmentVariables["KI_EXE"] = Exe;
            after.EnvironmentVariables["KI_DIR"] = Folder;
            return Process.Start(after);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SetCurrentProcessExplicitAppUserModelID(string id);

        // The same name as the shortcut's, so the window and a pinned shortcut are one button on the taskbar.
        internal static void Identify()
        {
            try
            {
                SetCurrentProcessExplicitAppUserModelID(AppId);
            }
            catch (Exception)
            {
            }
        }

        void Link()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Shortcut));
            var link = (IShellLinkW) new ShellLink();
            try
            {
                link.SetPath(Exe);
                link.SetWorkingDirectory(Folder);
                link.SetIconLocation(Exe, 0);
                link.SetDescription(App.AppAbout);
                var key = new PropertyKey { Id = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Number = 5 };
                var value = new PropVariant { Type = 31, Text = Marshal.StringToCoTaskMemUni(AppId) };
                try
                {
                    var store = (IPropertyStore)link;
                    store.SetValue(ref key, ref value);
                    store.Commit();
                }
                finally
                {
                    Marshal.FreeCoTaskMem(value.Text);
                }
                ((IPersistFile)link).Save(Shortcut, true);
            }
            finally
            {
                Marshal.FinalReleaseComObject(link);
            }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink
        {
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct PropertyKey
        {
            public Guid Id;
            public uint Number;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropVariant
        {
            public ushort Type, Reserved1, Reserved2, Reserved3;
            public IntPtr Text, Rest;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath(IntPtr file, int max, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription(IntPtr text, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr folder, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments(IntPtr arguments, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation(IntPtr file, int max, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }
    }
}
