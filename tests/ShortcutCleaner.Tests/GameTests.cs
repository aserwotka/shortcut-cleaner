using System;
using System.IO;
using System.Linq;
using Xunit;

namespace ShortcutCleaner.Tests
{
    public class GameTests
    {
        private static string Vdf(params string[] libraries)
        {
            return "\"libraryfolders\"\n{\n" + string.Concat(libraries.Select((l, i) =>
                "\t\"" + i + "\"\n\t{\n\t\t\"path\"\t\t\"" + l.Replace(@"\", @"\\") + "\"\n\t}\n")) + "}";
        }

        private static void InstallSteamGame(TempFolder temp, string library, int id, string folder)
        {
            temp.Write($@"{library}\steamapps\appmanifest_{id}.acf", $"\"AppState\"\n{{\n\t\"installdir\"\t\t\"{folder}\"\n}}");
            temp.Write($@"{library}\steamapps\common\{folder}\game.exe", "");
        }

        [Fact]
        public void SteamGamesAreFoundInAllLibraries()
        {
            using (var temp = new TempFolder())
            {
                InstallSteamGame(temp, "steam", 10, "First");
                InstallSteamGame(temp, "library2", 20, "Second");
                temp.Write(@"steam\steamapps\libraryfolders.vdf", Vdf(Path.Combine(temp.Root, "steam"), Path.Combine(temp.Root, "library2")));
                var links = new LinkChecker(new GameLibraries(Path.Combine(temp.Root, "steam"), temp.Root));

                Assert.Equal(Verdict.Working, links.CheckGameUrl("steam://rungameid/10").Verdict);
                Assert.Equal(Verdict.Working, links.CheckLauncherArguments(@"C:\Steam\steam.exe", "-silent -applaunch 20").Verdict);
                Assert.Equal(Verdict.Broken, links.CheckGameUrl("steam://rungameid/30").Verdict);
                Assert.Equal(Verdict.Working, links.CheckGameUrl("steam://open/friends").Verdict);
            }
        }

        [Fact]
        public void SteamGameIsUncertainWhenLibraryOrFilesAreMissing()
        {
            using (var temp = new TempFolder())
            {
                var used = DriveInfo.GetDrives().Select(d => d.Name[0]).ToList();
                char drive = Enumerable.Range('G', 20).Select(c => (char)c).First(c => !used.Contains(c));
                InstallSteamGame(temp, "steam", 10, "First");
                Directory.Delete(Path.Combine(temp.Root, @"steam\steamapps\common\First"), true);
                temp.Write(@"steam\steamapps\libraryfolders.vdf", Vdf(drive + @":\Games"));
                var games = new GameLibraries(Path.Combine(temp.Root, "steam"), temp.Root);

                Assert.Equal(Reason.GameFilesMissing, games.CheckSteam("10").Reason);
                Assert.Equal(Reason.DriveUnavailable, games.CheckSteam("30").Reason);
                Assert.Equal(Verdict.Uncertain, games.CheckSteam("30").Verdict);
            }
        }

        [Fact]
        public void NonSteamGameIsLookedUpInUserShortcuts()
        {
            using (var temp = new TempFolder())
            {
                const uint appId = 0x91A2B3C4;
                byte[] data = new byte[] { 2 }
                    .Concat(System.Text.Encoding.ASCII.GetBytes("appid\0"))
                    .Concat(BitConverter.GetBytes(appId)).ToArray();
                File.WriteAllBytes(temp.Write(@"steam\userdata\1\config\shortcuts.vdf", ""), data);
                var games = new GameLibraries(Path.Combine(temp.Root, "steam"), temp.Root);

                Assert.Equal(Verdict.Working, games.CheckSteam((((ulong)appId << 32) | 0x02000000).ToString()).Verdict);
                Assert.Equal(Verdict.Uncertain, games.CheckSteam((((ulong)(appId + 1) << 32) | 0x02000000).ToString()).Verdict);
            }
        }

        [Fact]
        public void MissingSteamMeansBroken()
        {
            Assert.Equal(Reason.LauncherMissing, new GameLibraries(null, "").CheckSteam("10").Reason);
        }

        [Fact]
        public void EpicGamesAreReadFromManifests()
        {
            using (var temp = new TempFolder())
            {
                string folder = temp.Root.Replace(@"\", @"\\");
                temp.Write(@"Epic\EpicGamesLauncher\Data\Manifests\1.item", $"{{\"AppName\":\"Fortnite\",\"InstallLocation\":\"{folder}\"}}");
                temp.Write(@"Epic\EpicGamesLauncher\Data\Manifests\2.item", $"{{\"AppName\":\"Gone\",\"InstallLocation\":\"{folder}\\\\gone\"}}");
                temp.Write(@"Epic\EpicGamesLauncher\Data\Manifests\3.item", "not json");
                var links = new LinkChecker(new GameLibraries(null, temp.Root));

                Assert.Equal(Verdict.Working, links.CheckGameUrl("com.epicgames.launcher://apps/Fortnite?action=launch&silent=true").Verdict);
                Assert.Equal(Verdict.Working, links.CheckGameUrl("com.epicgames.launcher://apps/fn%3Aabc%3AFortnite?action=launch").Verdict);
                Assert.Equal(Verdict.Broken, links.CheckGameUrl("com.epicgames.launcher://apps/Gone?action=launch").Verdict);
                Assert.Equal(Verdict.Broken, links.CheckGameUrl("com.epicgames.launcher://apps/Other?action=launch").Verdict);
            }
        }

        [Fact]
        public void GogGameNeedsItsInfoFile()
        {
            using (var temp = new TempFolder())
            {
                // The id is not registered on this machine, so only the folder counts.
                temp.Write(@"game\goggame-999999999999.info", "");
                temp.Write(@"leftovers\save.dat", "");
                var links = new LinkChecker(new GameLibraries(null, temp.Root));
                Verdict CheckGog(string folder) => links.CheckLauncherArguments(
                    @"C:\GOG\GalaxyClient.exe",
                    $"/command=runGame /gameId=999999999999 /path=\"{Path.Combine(temp.Root, folder)}\"").Verdict;

                Assert.Equal(Verdict.Working, CheckGog("game"));
                Assert.Equal(Verdict.Broken, CheckGog("leftovers"));
                Assert.Equal(Verdict.Working, links.CheckLauncherArguments(@"C:\GOG\GalaxyClient.exe", "").Verdict);
            }
        }

        [Fact]
        public void RiotGamesAreReadFromMetadata()
        {
            using (var temp = new TempFolder())
            {
                void Register(string name, string folder) => temp.Write(
                    $@"Riot Games\Metadata\{name}.live\{name}.live.product_settings.yaml",
                    $"product_install_full_path: \"{folder.Replace('\\', '/')}\"\n");
                Register("league_of_legends", temp.Root);
                Register("teamfighttactics", Path.Combine(temp.Root, "none"));
                Register("valorant", Path.Combine(temp.Root, "none"));
                var games = new GameLibraries(null, temp.Root);

                Assert.Equal(Verdict.Working, games.CheckRiot("league_of_legends", "live").Verdict);
                Assert.Equal(Verdict.Working, games.CheckRiot("teamfighttactics", "live").Verdict);
                Assert.Equal(Verdict.Broken, games.CheckRiot("valorant", "live").Verdict);
                Assert.Equal(Verdict.Uncertain, games.CheckRiot("bacon", "live").Verdict);
            }
        }

        [Fact]
        public void UnverifiableLaunchersAreUncertain()
        {
            var links = new LinkChecker(new GameLibraries(null, ""));

            Assert.Equal(Verdict.Broken, links.CheckGameUrl("uplay://launch/999999999/0").Verdict);
            Assert.Equal(Verdict.Uncertain, links.CheckGameUrl("origin2://game/launch?offerIds=NoSuchOffer-1,NoSuchOffer-2").Verdict);
            Assert.Equal(Verdict.Uncertain, links.CheckGameUrl("battlenet://WTCG").Verdict);
        }

        [Theory]
        [InlineData("\"C:\\A B\\x.exe\" -- \"%1\"", @"C:\A B\x.exe")]
        [InlineData(@"C:\Program Files\EA\EALauncher.exe ""%1""", @"C:\Program Files\EA\EALauncher.exe")]
        [InlineData("rundll32.exe url.dll,Open %l", null)]
        [InlineData(null, null)]
        public void ProgramIsExtractedFromCommand(string command, string expected)
        {
            Assert.Equal(expected, LinkChecker.ExtractProgram(command));
        }
    }
}
