using System;
using System.Collections.Generic;
using System.IO;

namespace ShortcutCleaner
{
    /// <summary>Enumerates shortcut files, skipping folders that cannot or should not be entered.</summary>
    internal sealed class FolderScanner
    {
        private const uint TagMountPoint = 0xA0000003;
        private const uint TagSymbolicLink = 0xA000000C;

        /// <summary>Number of folders that could not be read.</summary>
        public int SkippedFolders { get; private set; }

        public IEnumerable<string> FindShortcuts(string root, bool includeSubfolders)
        {
            var pending = new Stack<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                string folder = pending.Pop();
                string[] files;
                string[] subfolders;

                try
                {
                    files = Directory.GetFiles(folder);
                    subfolders = includeSubfolders ? Directory.GetDirectories(folder) : new string[0];
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    SkippedFolders++;
                    continue;
                }

                foreach (string file in files)
                {
                    if (ShortcutChecker.IsShortcut(file))
                    {
                        yield return file;
                    }
                }

                foreach (string subfolder in subfolders)
                {
                    if (ShouldEnter(subfolder))
                    {
                        pending.Push(subfolder);
                    }
                }
            }
        }

        private static bool ShouldEnter(string folder)
        {
            string name = Path.GetFileName(folder);
            if (name.Equals("$Recycle.Bin", StringComparison.OrdinalIgnoreCase)
                || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            uint attributes = NativeMethods.GetFileAttributes(folder);
            if (attributes == NativeMethods.InvalidFileAttributes || (attributes & (uint)FileAttributes.ReparsePoint) == 0)
            {
                return true;
            }

            // Junctions and symbolic links can form loops. Other reparse points, such as OneDrive folders, are fine.
            IntPtr handle = NativeMethods.FindFirstFile(folder, out NativeMethods.FindData data);
            if (handle == new IntPtr(-1))
            {
                return false;
            }

            NativeMethods.FindClose(handle);
            return data.ReparseTag != TagMountPoint && data.ReparseTag != TagSymbolicLink;
        }
    }
}
