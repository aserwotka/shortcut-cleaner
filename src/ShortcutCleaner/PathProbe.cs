using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ShortcutCleaner
{
    /// <summary>
    /// Tells "the file is gone" apart from "the file cannot be reached right now".
    /// File.Exists returns false for both, so it is not enough here.
    /// </summary>
    internal static class PathProbe
    {
        private const int ErrorFileNotFound = 2;
        private const int ErrorPathNotFound = 3;
        private const int ErrorAccessDenied = 5;
        private const int ErrorSharingViolation = 32;
        private const int ErrorInvalidName = 123;
        private const int ErrorBadPathName = 161;

        public static CheckResult Check(string path)
        {
            path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));

            if (NativeMethods.GetFileAttributes(path) != NativeMethods.InvalidFileAttributes)
            {
                return CheckResult.Working;
            }

            switch (Marshal.GetLastWin32Error())
            {
                case ErrorAccessDenied:
                case ErrorSharingViolation:
                    // Something is there, we are just not allowed to look at it.
                    return CheckResult.Working;

                case ErrorFileNotFound:
                case ErrorPathNotFound:
                case ErrorInvalidName:
                case ErrorBadPathName:
                    return CheckDrive(path);

                default:
                    return CheckResult.Uncertain(Reason.DriveUnavailable);
            }
        }

        public static bool Exists(string path)
        {
            return Check(path).Verdict == Verdict.Working;
        }

        public static bool IsFileSystemPath(string text)
        {
            return text.StartsWith(@"\\", StringComparison.Ordinal)
                || (text.Length >= 3 && char.IsLetter(text[0]) && text[1] == ':' && (text[2] == '\\' || text[2] == '/'));
        }

        private static CheckResult CheckDrive(string path)
        {
            if (path.Length < 2 || path[1] != ':')
            {
                return CheckResult.Broken(Reason.TargetMissing);
            }

            switch (new DriveInfo(path.Substring(0, 1)).DriveType)
            {
                case DriveType.NoRootDirectory:
                    return CheckResult.Uncertain(Reason.DriveUnavailable);

                case DriveType.Removable:
                case DriveType.CDRom:
                    // A different disk or USB stick may be in the drive right now.
                    return CheckResult.Uncertain(Reason.RemovableDrive);

                default:
                    return CheckResult.Broken(Reason.TargetMissing);
            }
        }
    }
}
