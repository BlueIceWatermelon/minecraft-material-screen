using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MaterialScreen
{
    /// <summary>Uses the modern Windows Explorer folder picker through IFileOpenDialog.</summary>
    internal static class FolderPicker
    {
        private const uint FosPickFolders = 0x00000020;
        private const uint FosForceFileSystem = 0x00000040;
        private const uint FosNoChangeDir = 0x00000008;
        private const uint FosPathMustExist = 0x00000800;

        public static string PickFolder(Window owner, string initialFolder)
        {
            IFileDialog dialog = (IFileDialog)new FileOpenDialogCom();
            try
            {
                uint options;
                dialog.GetOptions(out options);
                dialog.SetOptions(options | FosPickFolders | FosForceFileSystem | FosNoChangeDir | FosPathMustExist);
                dialog.SetTitle("选择材料列表所在文件夹");
                dialog.SetOkButtonLabel("选择此文件夹");

                if (!string.IsNullOrWhiteSpace(initialFolder) && System.IO.Directory.Exists(initialFolder))
                {
                    IShellItem item = null;
                    try
                    {
                        Guid iid = typeof(IShellItem).GUID;
                        if (SHCreateItemFromParsingName(initialFolder, IntPtr.Zero, ref iid, out item) == 0 && item != null)
                        {
                            dialog.SetFolder(item);
                        }
                    }
                    catch
                    {
                        // Starting in the remembered folder is only a convenience.
                    }
                    finally
                    {
                        if (item != null)
                        {
                            Marshal.ReleaseComObject(item);
                        }
                    }
                }

                IntPtr ownerHandle = IntPtr.Zero;
                if (owner != null)
                {
                    ownerHandle = new WindowInteropHelper(owner).Handle;
                }

                int result = dialog.Show(ownerHandle);
                if (result != 0)
                {
                    return null;
                }

                IShellItem chosen = null;
                try
                {
                    dialog.GetResult(out chosen);
                    if (chosen == null)
                    {
                        return null;
                    }

                    string path;
                    chosen.GetDisplayName(SigdnFileSysPath, out path);
                    return string.IsNullOrWhiteSpace(path) ? null : path;
                }
                finally
                {
                    if (chosen != null)
                    {
                        Marshal.ReleaseComObject(chosen);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }

        private const uint SigdnFileSysPath = 0x80058000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

        [ComImport]
        [Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        private class FileOpenDialogCom
        {
        }

        [ComImport]
        [Guid("42F85136-DB7E-439C-85F1-E4075D135FC8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig]
            int Show(IntPtr hwndParent);

            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);

            void SetFileTypeIndex(uint iFileType);

            void GetFileTypeIndex(out uint piFileType);

            void Advise(IntPtr pfde, out uint pdwCookie);

            void Unadvise(uint dwCookie);

            void SetOptions(uint fos);

            void GetOptions(out uint pfos);

            void SetDefaultFolder(IShellItem psi);

            void SetFolder(IShellItem psi);

            void GetFolder(out IShellItem ppsi);

            void GetCurrentSelection(out IShellItem ppsi);

            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);

            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);

            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);

            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);

            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);

            void GetResult(out IShellItem ppsi);

            void AddPlace(IShellItem psi, uint fdap);

            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);

            void Close(int hr);

            void SetClientGuid(ref Guid guid);

            void ClearClientData();

            void SetFilter([MarshalAs(UnmanagedType.Interface)] object pFilter);
        }

        [ComImport]
        [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);

            void GetParent(out IShellItem ppsi);

            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);

            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);

            void Compare(IShellItem psi, uint hint, out int piOrder);
        }
    }
}
