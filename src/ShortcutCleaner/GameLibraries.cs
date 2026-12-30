using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ShortcutCleaner
{
    /// <summary>Looks up installed games in the local data of each launcher. Results are cached per instance.</summary>
    internal sealed class GameLibraries
    {
        private readonly string _steamPath;
        private readonly string _programData;
        private List<string> _steamLibraries;
        private Dictionary<string, string> _epicGames;
        private List<string> _eaManifests;

        public GameLibraries()
            : this(FindSteam(), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData))
        {
        }

        internal GameLibraries(string steamPath, string programData)
        {
            _steamPath = steamPath;
            _programData = programData;
        }

        public CheckResult CheckSteam(string gameId)
        {
            if (_steamPath == null)
            {
                return CheckResult.Broken(Reason.LauncherMissing, "Steam");
            }

            if (!ulong.TryParse(gameId, out ulong id) || id > uint.MaxValue)
            {
                return IsNonSteamGame(id) ? CheckResult.Working : CheckResult.Uncertain(Reason.GameUnverifiable, "Steam");
            }

            _steamLibraries = _steamLibraries ?? ReadSteamLibraries();
            bool libraryUnavailable = false;

            foreach (string library in _steamLibraries)
            {
                string apps = Path.Combine(library, "steamapps");
                string manifest = Path.Combine(apps, "appmanifest_" + id + ".acf");
                CheckResult result = PathProbe.Check(manifest);
                if (result.Verdict == Verdict.Working)
                {
                    string folder = ReadVdfValues(manifest, "installdir").FirstOrDefault();
                    return folder == null || PathProbe.Exists(Path.Combine(apps, "common", folder))
                        ? CheckResult.Working
                        : CheckResult.Uncertain(Reason.GameFilesMissing, "Steam");
                }

                libraryUnavailable |= result.Verdict == Verdict.Uncertain;
            }

            return libraryUnavailable
                ? CheckResult.Uncertain(Reason.DriveUnavailable)
                : CheckResult.Broken(Reason.GameNotInstalled, "Steam");
        }

        public CheckResult CheckUbisoft(string gameId)
        {
            string folder = ReadMachineValue(@"SOFTWARE\Ubisoft\Launcher\Installs\" + gameId, "InstallDir");
            return CheckGameFolder(folder, "Ubisoft Connect");
        }

        public CheckResult CheckGog(string gameId, string folder)
        {
            string registered = ReadMachineValue(@"SOFTWARE\GOG.com\Games\" + gameId, "path");
            if (registered != null)
            {
                return CheckGameFolder(registered, "GOG");
            }

            // An uninstalled game may leave its folder behind (saves, configs), so look for the game's info file.
            return folder.Length == 0
                ? CheckResult.Broken(Reason.GameNotInstalled, "GOG")
                : CheckGameFolder(Path.Combine(folder, "goggame-" + gameId + ".info"), "GOG");
        }

        public CheckResult CheckEpic(string appName)
        {
            _epicGames = _epicGames ?? ReadEpicManifests();
            _epicGames.TryGetValue(appName, out string folder);
            return CheckGameFolder(folder, "Epic Games");
        }

        public CheckResult CheckRiot(string product, string patchline)
        {
            string folder = ReadRiotFolder(product, patchline);
            if (folder != null && PathProbe.Exists(folder))
            {
                return CheckResult.Working;
            }

            // Teamfight Tactics runs from the League of Legends folder.
            if (product.Equals("teamfighttactics", StringComparison.OrdinalIgnoreCase))
            {
                folder = ReadRiotFolder("league_of_legends", patchline);
            }

            return folder == null
                ? CheckResult.Uncertain(Reason.GameUnverifiable, "Riot Games")
                : CheckGameFolder(folder, "Riot Games");
        }

        /// <summary>EA keeps no reliable list of installed offers, so a game can be confirmed but never ruled out.</summary>
        public CheckResult CheckEa(string[] offerIds)
        {
            _eaManifests = _eaManifests ?? ReadEaManifests();
            return offerIds.Any(id => _eaManifests.Any(m => m.IndexOf(">" + id.Trim() + "<", StringComparison.OrdinalIgnoreCase) >= 0))
                ? CheckResult.Working
                : CheckResult.Uncertain(Reason.GameUnverifiable, "EA");
        }

        private static CheckResult CheckGameFolder(string folder, string launcher)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return CheckResult.Broken(Reason.GameNotInstalled, launcher);
            }

            CheckResult result = PathProbe.Check(folder);
            return result.Verdict == Verdict.Broken ? CheckResult.Broken(Reason.GameNotInstalled, launcher) : result;
        }

        private static string FindSteam()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                string path = key?.GetValue("SteamPath") as string ?? ReadMachineValue(@"SOFTWARE\Valve\Steam", "InstallPath");
                return string.IsNullOrEmpty(path) ? null : path.Replace('/', '\\');
            }
        }

        private List<string> ReadSteamLibraries()
        {
            string file = Path.Combine(_steamPath, "steamapps", "libraryfolders.vdf");
            return new[] { _steamPath }
                .Concat(ReadVdfValues(file, "path"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static IEnumerable<string> ReadVdfValues(string file, string key)
        {
            string pattern = "\"" + Regex.Escape(key) + "\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"";
            return Regex.Matches(ReadText(file), pattern, RegexOptions.IgnoreCase)
                .Cast<Match>()
                .Select(m => Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1"))
                .ToList();
        }

        /// <summary>Non-Steam games have 64-bit ids: the shortcut's own id followed by a fixed 0x02000000.</summary>
        private bool IsNonSteamGame(ulong id)
        {
            string users = Path.Combine(_steamPath, "userdata");
            if ((id & 0xFFFFFFFF) != 0x02000000 || !Directory.Exists(users))
            {
                return false;
            }

            // Binary VDF: type 2 (int32), key name, zero, little-endian value.
            string needle = "\u0002appid\0" + Latin1.GetString(BitConverter.GetBytes((uint)(id >> 32)));
            return Directory.GetDirectories(users)
                .Select(user => Path.Combine(user, "config", "shortcuts.vdf"))
                .Any(file => ReadText(file, Latin1).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private Dictionary<string, string> ReadEpicManifests()
        {
            var games = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var json = new JavaScriptSerializer();
            string folder = Path.Combine(_programData, @"Epic\EpicGamesLauncher\Data\Manifests");

            foreach (string file in GetFiles(folder, "*.item"))
            {
                try
                {
                    var item = json.Deserialize<Dictionary<string, object>>(ReadText(file));
                    if (item != null
                        && item.TryGetValue("AppName", out object name) && name is string
                        && item.TryGetValue("InstallLocation", out object location))
                    {
                        games[(string)name] = location as string;
                    }
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                {
                    // Not valid JSON; ignore this manifest.
                }
            }

            return games;
        }

        private string ReadRiotFolder(string product, string patchline)
        {
            string name = product + "." + patchline;
            string file = Path.Combine(_programData, @"Riot Games\Metadata", name, name + ".product_settings.yaml");
            Match match = Regex.Match(ReadText(file), "^product_install_full_path:\\s*\"([^\"]+)\"", RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static List<string> ReadEaManifests()
        {
            var manifests = new List<string>();
            foreach (string vendor in new[] { @"SOFTWARE\EA Games", @"SOFTWARE\Electronic Arts", @"SOFTWARE\Origin Games" })
            {
                foreach (RegistryView view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (RegistryKey key = root.OpenSubKey(vendor))
                    {
                        foreach (string game in key?.GetSubKeyNames() ?? new string[0])
                        {
                            string folder = ReadMachineValue(vendor + "\\" + game, "Install Dir");
                            if (!string.IsNullOrEmpty(folder))
                            {
                                manifests.Add(ReadText(Path.Combine(folder, "__Installer", "installerdata.xml")));
                            }
                        }
                    }
                }
            }

            return manifests;
        }

        private static string ReadMachineValue(string path, string name)
        {
            foreach (RegistryView view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey key = root.OpenSubKey(path))
                {
                    if (key?.GetValue(name) is string value)
                    {
                        return value;
                    }
                }
            }

            return null;
        }

        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        private static string ReadText(string file, Encoding encoding = null)
        {
            try
            {
                return File.Exists(file) ? File.ReadAllText(file, encoding ?? Encoding.UTF8) : "";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "";
            }
        }

        private static string[] GetFiles(string folder, string pattern)
        {
            return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern) : new string[0];
        }
    }
}
