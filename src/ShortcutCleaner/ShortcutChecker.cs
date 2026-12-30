using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace ShortcutCleaner
{
    /// <summary>A shortcut that needs the user's attention.</summary>
    internal sealed class ShortcutInfo
    {
        public string FilePath { get; set; }

        public string Target { get; set; }

        public CheckResult Result { get; set; }
    }

    /// <summary>Reads .lnk and .url files and checks what they point to. Call from an STA thread.</summary>
    internal sealed class ShortcutChecker
    {
        private const string AppsFolderId = "::{4234d49b-0245-4df3-b780-3893943456e1}\\";
        private const string AppsFolderAlias = "shell:AppsFolder\\";

        private readonly LinkChecker _links = new LinkChecker(new GameLibraries());

        public ShortcutInfo Check(string file)
        {
            string target = "";
            CheckResult result;

            try
            {
                result = IsUrlFile(file) ? CheckUrlFile(file, out target) : CheckLnkFile(file, out target);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is COMException)
            {
                result = CheckResult.Uncertain(Reason.Unreadable);
            }

            return new ShortcutInfo { FilePath = file, Target = target, Result = result };
        }

        public static bool IsShortcut(string file)
        {
            return IsUrlFile(file) || string.Equals(Path.GetExtension(file), ".lnk", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUrlFile(string file)
        {
            return string.Equals(Path.GetExtension(file), ".url", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Returns the URL, an empty string if there is none, or null if this is not an internet shortcut.</summary>
        internal static string ParseUrlFile(string[] lines)
        {
            bool inSection = false;
            bool sectionFound = false;

            foreach (string line in lines.Select(l => l.Trim()))
            {
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    inSection = line.Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
                    sectionFound |= inSection;
                    continue;
                }

                int equals = line.IndexOf('=');
                if (inSection && equals > 0 && line.Substring(0, equals).Trim().Equals("URL", StringComparison.OrdinalIgnoreCase))
                {
                    return line.Substring(equals + 1).Trim().Trim('"');
                }
            }

            return sectionFound ? "" : null;
        }

        private CheckResult CheckUrlFile(string file, out string target)
        {
            string url = ParseUrlFile(File.ReadAllLines(file, Encoding.Default));
            target = url ?? "";

            if (url == null)
            {
                return CheckResult.Broken(Reason.Damaged);
            }

            return url.Length == 0 ? CheckResult.Uncertain(Reason.NoTarget) : _links.CheckUrl(url);
        }

        private CheckResult CheckLnkFile(string file, out string target)
        {
            target = "";
            if (!HasLnkHeader(file))
            {
                return CheckResult.Broken(Reason.Damaged);
            }

            object link = new ShellLink();
            try
            {
                ((IPersistFile)link).Load(file, 0);
                return CheckLoadedLink(file, (IShellLinkW)link, out target);
            }
            finally
            {
                Marshal.FinalReleaseComObject(link);
            }
        }

        private CheckResult CheckLoadedLink(string file, IShellLinkW link, out string target)
        {
            string path = GetPath(link, NativeMethods.SlgpRawPath);
            string resolvedPath = GetPath(link, 0);

            var buffer = new StringBuilder(32768);
            string arguments = link.GetArguments(buffer, buffer.Capacity) >= 0 ? buffer.ToString() : "";
            target = (path + " " + arguments).Trim();

            ((IShellLinkDataList)link).GetFlags(out uint flags);
            if ((flags & NativeMethods.SldfHasDarwinId) != 0)
            {
                return CheckInstallerShortcut(file);
            }

            if (path.Length == 0)
            {
                string shellName = GetShellName(link);
                target = shellName;
                return CheckShellName(shellName);
            }

            CheckResult result = PathProbe.Check(path);
            if (result.Verdict != Verdict.Working && resolvedPath.Length > 0 && PathProbe.Exists(resolvedPath))
            {
                result = CheckResult.Working;
            }

            if (result.Verdict != Verdict.Working)
            {
                return result;
            }

            int appsFolder = arguments.IndexOf(AppsFolderAlias, StringComparison.OrdinalIgnoreCase);
            if (appsFolder >= 0 && Path.GetFileName(path).Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
            {
                return CheckStoreApp(arguments.Substring(appsFolder + AppsFolderAlias.Length).Trim().Trim('"'));
            }

            // The launcher itself exists, but the game it is told to start may not.
            return _links.CheckLauncherArguments(path, arguments);
        }

        /// <summary>Shortcuts without a file path: Control Panel, Store apps and other shell objects.</summary>
        private CheckResult CheckShellName(string name)
        {
            if (name.Length == 0)
            {
                return CheckResult.Uncertain(Reason.NoTarget);
            }

            if (PathProbe.IsFileSystemPath(name))
            {
                return PathProbe.Check(name);
            }

            if (name.StartsWith(AppsFolderId, StringComparison.OrdinalIgnoreCase))
            {
                return CheckStoreApp(name.Substring(AppsFolderId.Length));
            }

            return name.IndexOf("://", StringComparison.Ordinal) > 0 ? _links.CheckUrl(name) : CheckResult.Working;
        }

        internal static CheckResult CheckStoreApp(string appId)
        {
            Guid iid = typeof(IShellItem).GUID;
            int result = NativeMethods.SHCreateItemFromParsingName(AppsFolderAlias + appId, IntPtr.Zero, ref iid, out IShellItem item);
            if (item != null)
            {
                Marshal.ReleaseComObject(item);
            }

            return result >= 0 ? CheckResult.Working : CheckResult.Broken(Reason.StoreAppMissing);
        }

        private static CheckResult CheckInstallerShortcut(string file)
        {
            var product = new StringBuilder(39);
            var feature = new StringBuilder(39);
            var component = new StringBuilder(39);

            if (NativeMethods.MsiGetShortcutTarget(file, product, feature, component) != 0)
            {
                return CheckResult.Uncertain(Reason.NoTarget);
            }

            return NativeMethods.MsiQueryProductState(product.ToString()) == NativeMethods.InstallStateDefault
                ? CheckResult.Working
                : CheckResult.Broken(Reason.ProductNotInstalled);
        }

        private static bool HasLnkHeader(string file)
        {
            using (FileStream stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                return stream.ReadByte() == 0x4C && stream.ReadByte() == 0 && stream.ReadByte() == 0 && stream.ReadByte() == 0;
            }
        }

        private static string GetPath(IShellLinkW link, uint flags)
        {
            var buffer = new StringBuilder(1024);
            return link.GetPath(buffer, buffer.Capacity, IntPtr.Zero, flags) == 0 ? buffer.ToString() : "";
        }

        private static string GetShellName(IShellLinkW link)
        {
            if (link.GetIDList(out IntPtr pidl) != 0 || pidl == IntPtr.Zero)
            {
                return "";
            }

            try
            {
                if (NativeMethods.SHGetNameFromIDList(pidl, NativeMethods.SigdnDesktopAbsoluteParsing, out IntPtr name) != 0)
                {
                    return "";
                }

                string text = Marshal.PtrToStringUni(name);
                Marshal.FreeCoTaskMem(name);
                return text ?? "";
            }
            finally
            {
                Marshal.FreeCoTaskMem(pidl);
            }
        }
    }
}
