using System;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace KeroseneSetup
{
    // The Windows folder picker (the Explorer-style one) instead of the Windows Forms tree. Falls back to the tree.
    static class Picker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        class FileOpenDialog
        {
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem item);
            void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem item, uint hint, out int order);
        }

        // IModalWindow and IFileDialog, in vtable order, as far as GetResult.
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr specs);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr sink, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
        }

        const uint PickFolders = 0x20, FileSystem = 0x40, NoChangeDir = 0x8, PathMustExist = 0x800;
        const uint FileSystemPath = 0x80058000;

        public static string Folder(IntPtr owner, string title, string button)
        {
            IFileDialog dialog = null;
            try
            {
                dialog = (IFileDialog) new FileOpenDialog();
                dialog.SetOptions(PickFolders | FileSystem | NoChangeDir | PathMustExist);
                dialog.SetTitle(title);
                dialog.SetOkButtonLabel(button);
                if (dialog.Show(owner) != 0)
                    return null;
                IShellItem item;
                dialog.GetResult(out item);
                string path;
                item.GetDisplayName(FileSystemPath, out path);
                Marshal.ReleaseComObject(item);
                return path;
            }
            catch (COMException)
            {
                using (var f = new Forms.FolderBrowserDialog { Description = title, ShowNewFolderButton = false })
                    return f.ShowDialog() == Forms.DialogResult.OK ? f.SelectedPath : null;
            }
            finally
            {
                if (dialog != null)
                    Marshal.ReleaseComObject(dialog);
            }
        }
    }
}
