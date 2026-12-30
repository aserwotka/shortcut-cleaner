using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ShortcutCleaner
{
    internal static class NativeMethods
    {
        public const uint InvalidFileAttributes = 0xFFFFFFFF;
        public const uint SemFailCriticalErrors = 0x0001;
        public const uint ShgfiIcon = 0x100;
        public const uint ShgfiSmallIcon = 0x1;
        public const uint SigdnDesktopAbsoluteParsing = 0x80028000;
        public const uint SlgpRawPath = 0x4;
        public const uint SldfHasDarwinId = 0x1000;
        public const int InstallStateDefault = 5;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetFileAttributes(string path);

        [DllImport("kernel32.dll")]
        public static extern uint SetErrorMode(uint mode);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindFirstFile(string path, out FindData data);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool FindClose(IntPtr handle);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShFileInfo info, uint size, uint flags);

        [DllImport("shell32.dll")]
        public static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdn, out IntPtr name);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHCreateItemFromParsingName(
            string path, IntPtr bindContext, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr icon);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr window, string appName, string idList);

        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        public static extern uint MsiGetShortcutTarget(
            string path, StringBuilder product, StringBuilder feature, StringBuilder component);

        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        public static extern int MsiQueryProductState(string product);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        public struct FindData
        {
            public uint Attributes;
            public long CreationTime;
            public long LastAccessTime;
            public long LastWriteTime;
            public uint SizeHigh;
            public uint SizeLow;
            public uint ReparseTag;
            public uint Reserved;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Name;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string AlternateName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ShFileInfo
        {
            public IntPtr Icon;
            public int IconIndex;
            public uint Attributes;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string DisplayName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string TypeName;
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    internal class ShellLink
    {
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        [PreserveSig]
        int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, IntPtr findData, uint flags);

        [PreserveSig]
        int GetIDList(out IntPtr pidl);

        void SetIDList(IntPtr pidl);

        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);

        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);

        [PreserveSig]
        int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);

        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);

        void GetHotkey(out short hotkey);

        void SetHotkey(short hotkey);

        void GetShowCmd(out int command);

        void SetShowCmd(int command);

        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);

        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);

        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);

        void Resolve(IntPtr window, uint flags);

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    [ComImport, Guid("45E2B4AE-B1C3-11D0-B92F-00A0C90312E1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkDataList
    {
        void AddDataBlock(IntPtr block);

        void CopyDataBlock(uint signature, out IntPtr block);

        void RemoveDataBlock(uint signature);

        void GetFlags(out uint flags);

        void SetFlags(uint flags);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem
    {
        void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid iid, out IntPtr result);

        void GetParent(out IShellItem parent);

        void GetDisplayName(uint sigdn, out IntPtr name);

        void GetAttributes(uint mask, out uint attributes);

        void Compare(IShellItem other, uint hint, out int order);
    }

    [ComImport, Guid("3AD05575-8857-4850-9277-11B85BDB8E09")]
    internal class FileOperation
    {
    }

    [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFileOperation
    {
        void Advise(IFileOperationProgressSink sink, out uint cookie);

        void Unadvise(uint cookie);

        void SetOperationFlags(uint flags);

        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);

        void SetProgressDialog(IntPtr dialog);

        void SetProperties(IntPtr properties);

        void SetOwnerWindow(IntPtr window);

        void ApplyPropertiesToItem(IShellItem item);

        void ApplyPropertiesToItems(IntPtr items);

        void RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);

        void RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string name);

        void MoveItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);

        void MoveItems(IntPtr items, IShellItem destination);

        void CopyItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);

        void CopyItems(IntPtr items, IShellItem destination);

        void DeleteItem(IShellItem item, IntPtr sink);

        void DeleteItems(IntPtr items);

        void NewItem(
            IShellItem destination,
            uint attributes,
            [MarshalAs(UnmanagedType.LPWStr)] string name,
            [MarshalAs(UnmanagedType.LPWStr)] string template,
            IntPtr sink);

        [PreserveSig]
        int PerformOperations();

        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }

    [ComImport, Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFileOperationProgressSink
    {
        [PreserveSig]
        int StartOperations();

        [PreserveSig]
        int FinishOperations(int result);

        [PreserveSig]
        int PreRenameItem(uint flags, IntPtr item, IntPtr name);

        [PreserveSig]
        int PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr created);

        [PreserveSig]
        int PreMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr name);

        [PreserveSig]
        int PostMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr name, int result, IntPtr created);

        [PreserveSig]
        int PreCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr name);

        [PreserveSig]
        int PostCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr name, int result, IntPtr created);

        [PreserveSig]
        int PreDeleteItem(uint flags, IntPtr item);

        [PreserveSig]
        int PostDeleteItem(uint flags, IntPtr item, int result, IntPtr created);

        [PreserveSig]
        int PreNewItem(uint flags, IntPtr destination, IntPtr name);

        [PreserveSig]
        int PostNewItem(uint flags, IntPtr destination, IntPtr name, IntPtr template, uint attributes, int result, IntPtr created);

        [PreserveSig]
        int UpdateProgress(uint total, uint done);

        [PreserveSig]
        int ResetTimer();

        [PreserveSig]
        int PauseTimer();

        [PreserveSig]
        int ResumeTimer();
    }
}
