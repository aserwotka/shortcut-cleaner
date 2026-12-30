using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ShortcutCleaner
{
    /// <summary>Checks URLs and launcher command lines, including those that start games.</summary>
    internal sealed class LinkChecker
    {
        private readonly GameLibraries _games;

        public LinkChecker(GameLibraries games)
        {
            _games = games;
        }

        public CheckResult CheckUrl(string url)
        {
            if (PathProbe.IsFileSystemPath(url))
            {
                return PathProbe.Check(url);
            }

            Match match = Regex.Match(url, @"^([a-z][a-z0-9+.\-]+):", RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                // Something like "www.example.com".
                return CheckResult.Working;
            }

            string scheme = match.Groups[1].Value.ToLowerInvariant();
            switch (scheme)
            {
                case "http":
                case "https":
                case "ftp":
                case "mailto":
                case "about":
                case "javascript":
                case "shell":
                    return CheckResult.Working;

                case "file":
                    return Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
                        ? PathProbe.Check(uri.LocalPath)
                        : CheckResult.Uncertain(Reason.NoTarget);
            }

            CheckResult handler = CheckHandler(scheme);
            return handler.Verdict == Verdict.Working ? CheckGameUrl(url) : handler;
        }

        public CheckResult CheckLauncherArguments(string executable, string arguments)
        {
            switch (Path.GetFileName(executable).ToLowerInvariant())
            {
                case "galaxyclient.exe":
                    Match gog = Regex.Match(arguments, @"/gameId=(\d+)", RegexOptions.IgnoreCase);
                    Match folder = Regex.Match(arguments, "/path=(?:\"([^\"]+)\"|(\\S+))", RegexOptions.IgnoreCase);
                    return gog.Success
                        ? _games.CheckGog(gog.Groups[1].Value, folder.Groups[1].Value + folder.Groups[2].Value)
                        : CheckResult.Working;

                case "steam.exe":
                    Match steam = Regex.Match(arguments, @"-applaunch\s+(\d+)", RegexOptions.IgnoreCase);
                    if (steam.Success)
                    {
                        return _games.CheckSteam(steam.Groups[1].Value);
                    }

                    break;

                case "riotclientservices.exe":
                    Match product = Regex.Match(arguments, @"--launch-product=([\w\-]+)", RegexOptions.IgnoreCase);
                    Match patchline = Regex.Match(arguments, @"--launch-patchline=([\w\-]+)", RegexOptions.IgnoreCase);
                    return product.Success
                        ? _games.CheckRiot(product.Groups[1].Value, patchline.Success ? patchline.Groups[1].Value : "live")
                        : CheckResult.Working;

                case "battle.net.exe":
                case "battle.net launcher.exe":
                    return Regex.IsMatch(arguments, @"--(exec|game)=", RegexOptions.IgnoreCase)
                        ? CheckResult.Uncertain(Reason.GameUnverifiable, "Battle.net")
                        : CheckResult.Working;
            }

            Match url = Regex.Match(
                arguments, @"(?:steam|uplay|com\.epicgames\.launcher|origin2?|link2ea|battlenet)://[^\s""]+", RegexOptions.IgnoreCase);
            return url.Success ? CheckGameUrl(url.Value) : CheckResult.Working;
        }

        internal CheckResult CheckGameUrl(string url)
        {
            Match match = Regex.Match(url, @"^steam://(?:rungameid|run|launch)/(\d+)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return _games.CheckSteam(match.Groups[1].Value);
            }

            match = Regex.Match(url, @"^uplay://(?:launch|open/game)/(\d+)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return _games.CheckUbisoft(match.Groups[1].Value);
            }

            match = Regex.Match(url, @"^com\.epicgames\.launcher://apps/([^?/]+)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                // Either "AppName" or "namespace:catalogItemId:AppName", percent-encoded.
                string[] parts = Uri.UnescapeDataString(match.Groups[1].Value).Split(':');
                return _games.CheckEpic(parts[parts.Length - 1]);
            }

            match = Regex.Match(url, @"^(?:origin2?|link2ea)://.*?(?:launchgame/|offerIds=)([^?&/]+)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return _games.CheckEa(Uri.UnescapeDataString(match.Groups[1].Value).Split(','));
            }

            return Regex.IsMatch(url, @"^battlenet://\w+", RegexOptions.IgnoreCase)
                ? CheckResult.Uncertain(Reason.GameUnverifiable, "Battle.net")
                : CheckResult.Working;
        }

        /// <summary>Checks that a program is registered for the protocol and that the program still exists.</summary>
        private static CheckResult CheckHandler(string scheme)
        {
            using (RegistryKey key = Registry.ClassesRoot.OpenSubKey(scheme))
            {
                if (key == null)
                {
                    return CheckResult.Broken(Reason.NoHandler, scheme);
                }

                using (RegistryKey commandKey = key.OpenSubKey(@"shell\open\command"))
                {
                    string program = ExtractProgram(commandKey?.GetValue(null) as string);
                    if (program == null)
                    {
                        // Store apps register protocols without a command line.
                        return CheckResult.Working;
                    }

                    CheckResult result = PathProbe.Check(program);
                    return result.Verdict == Verdict.Broken ? CheckResult.Broken(Reason.LauncherMissing, scheme) : result;
                }
            }
        }

        internal static string ExtractProgram(string command)
        {
            Match match = Regex.Match(command ?? "", "^\\s*(?:\"([^\"]+)\"|(.+?\\.exe)(?=\\s|$))", RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return null;
            }

            string program = Environment.ExpandEnvironmentVariables(match.Groups[1].Value + match.Groups[2].Value);
            return PathProbe.IsFileSystemPath(program) ? program : null;
        }
    }
}
