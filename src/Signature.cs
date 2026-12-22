using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace KeroseneSetup
{
    // Who signed a program, when Windows trusts the signature and the file is unchanged since.
    static class Signature
    {
        // The publisher's name, or null for a file that's unsigned, changed or not trusted. Stays on this PC: Windows isn't
        // asked to look up whether the certificate has been revoked.
        public static string Publisher(string path)
        {
            var file = new FileInfo { Size = (uint)Marshal.SizeOf(typeof(FileInfo)), Path = path };
            IntPtr info = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FileInfo)));
            try
            {
                Marshal.StructureToPtr(file, info, false);
                var data = new TrustData { Size = (uint)Marshal.SizeOf(typeof(TrustData)), Ui = 2, Union = 1, File = info,
                                           Flags = 0x1000 };  // no window, a file, and only what's cached here
                var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
                if (WinVerifyTrust(new IntPtr(-1), ref action, ref data) != 0)
                    return null;
                using (var signer = new X509Certificate2(X509Certificate.CreateFromSignedFile(path)))
                    return signer.GetNameInfo(X509NameType.SimpleName, false);
            }
            finally
            {
                Marshal.DestroyStructure(info, typeof(FileInfo));
                Marshal.FreeHGlobal(info);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FileInfo
        {
            public uint Size;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string Path;
            public IntPtr Handle, Subject;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TrustData
        {
            public uint Size;
            public IntPtr Policy, Sip;
            public uint Ui, Revocation, Union;
            public IntPtr File;
            public uint State;
            public IntPtr StateData, Url;
            public uint Flags, Context;
            public IntPtr Settings;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
    }
}
