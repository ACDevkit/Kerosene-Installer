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
        internal const string AppId = "ACDevkit.KeroseneInstaller", FileName = "Kerosene-Installer.exe",
                              Title = "Kerosene Installer";
        const string Windows = @"Software\Microsoft\Windows\CurrentVersion\";

        internal readonly string Folder, Shortcut, Uninstall, AppPath, Source;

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
            Folder = Path.Combine(programs, Title);
            Shortcut = Path.Combine(startMenu, Title + ".lnk");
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

        // A newer download that is opened brings the app on this PC up to date. It never goes back to an older one.
        internal bool Refresh()
        {
            if (!Installed)
                return false;
            if (Running)
            {
                // It has updated itself: Installed apps still shows the version before.
                using (var key = Registry.CurrentUser.OpenSubKey(Uninstall))
                    if (key == null || key.GetValue("DisplayVersion") as string == Wizard.SetupVersion)
                        return false;
                Register();
                return true;
            }
            Version there, here = new Version(Wizard.SetupVersion);
            if (!Version.TryParse(FileVersionInfo.GetVersionInfo(Exe).ProductVersion, out there) || there > here ||
                (there == here && Files.Digest(Exe) == Files.Hash(File.ReadAllBytes(Source))))
                return false;
            Copy();
            Register();
            return true;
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
                    File.Replace(fresh, Exe, null);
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
                key.SetValue("DisplayName", Title);
                key.SetValue("DisplayVersion", Wizard.SetupVersion);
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
                link.SetDescription("Install and update Kerosene, its addons and themes");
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
