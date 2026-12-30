using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace ShortcutCleaner
{
    /// <summary>
    /// Moves files to the Recycle Bin with the Windows shell, which also asks for administrator
    /// rights (once per batch) when some of the files need them. Call from an STA thread.
    /// </summary>
    internal static class ShortcutRemover
    {
        private const uint Silent = 0x4;
        private const uint NoConfirmation = 0x10;
        private const uint AllowUndo = 0x40;
        private const uint NoErrorUi = 0x400;
        private const uint ShowElevationPrompt = 0x40000;
        private const uint RecycleOnDelete = 0x80000;

        /// <summary>Removes the files and returns those that are still there afterwards.</summary>
        public static List<string> Remove(IReadOnlyCollection<string> files, IntPtr owner, Action<int> progress)
        {
            object instance = new FileOperation();
            try
            {
                var operation = (IFileOperation)instance;
                operation.SetOperationFlags(
                    Silent | NoConfirmation | AllowUndo | NoErrorUi | ShowElevationPrompt | RecycleOnDelete);
                operation.SetOwnerWindow(owner);

                Guid iid = typeof(IShellItem).GUID;
                int queued = 0;
                foreach (string file in files)
                {
                    if (NativeMethods.SHCreateItemFromParsingName(file, IntPtr.Zero, ref iid, out IShellItem item) >= 0)
                    {
                        operation.DeleteItem(item, IntPtr.Zero);
                        queued++;
                    }
                }

                if (queued > 0)
                {
                    operation.Advise(new Sink(progress), out uint cookie);
                    operation.PerformOperations();
                    operation.Unadvise(cookie);
                }
            }
            finally
            {
                Marshal.FinalReleaseComObject(instance);
            }

            // The file system has the final say, whatever the shell reported.
            return files.Where(File.Exists).ToList();
        }

        private sealed class Sink : IFileOperationProgressSink
        {
            private readonly Action<int> _progress;
            private int _done;

            public Sink(Action<int> progress)
            {
                _progress = progress;
            }

            public int PostDeleteItem(uint flags, IntPtr item, int result, IntPtr created)
            {
                _progress(++_done);
                return 0;
            }

            public int StartOperations() => 0;

            public int FinishOperations(int result) => 0;

            public int PreRenameItem(uint flags, IntPtr item, IntPtr name) => 0;

            public int PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr created) => 0;

            public int PreMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr name) => 0;

            public int PostMoveItem(uint flags, IntPtr item, IntPtr destination, IntPtr name, int result, IntPtr created) => 0;

            public int PreCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr name) => 0;

            public int PostCopyItem(uint flags, IntPtr item, IntPtr destination, IntPtr name, int result, IntPtr created) => 0;

            public int PreDeleteItem(uint flags, IntPtr item) => 0;

            public int PreNewItem(uint flags, IntPtr destination, IntPtr name) => 0;

            public int PostNewItem(
                uint flags, IntPtr destination, IntPtr name, IntPtr template, uint attributes, int result, IntPtr created) => 0;

            public int UpdateProgress(uint total, uint done) => 0;

            public int ResetTimer() => 0;

            public int PauseTimer() => 0;

            public int ResumeTimer() => 0;
        }
    }
}
