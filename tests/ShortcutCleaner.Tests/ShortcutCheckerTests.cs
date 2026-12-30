using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Xunit;

namespace ShortcutCleaner.Tests
{
    public class ShortcutCheckerTests
    {
        private static ShortcutInfo Check(string file)
        {
            ShortcutInfo info = null;
            ExceptionDispatchInfo error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    info = new ShortcutChecker().Check(file);
                }
                catch (Exception ex)
                {
                    error = ExceptionDispatchInfo.Capture(ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            error?.Throw();
            return info;
        }

        private static string UnusedDrive()
        {
            var used = DriveInfo.GetDrives().Select(d => d.Name[0]).ToList();
            return Enumerable.Range('G', 20).Select(c => (char)c).First(c => !used.Contains(c)) + @":\";
        }

        [Fact]
        public void LinkToExistingFileOrFolderIsWorking()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.Write("zażółć gęślą.txt", "x");
                Assert.Equal(Verdict.Working, Check(temp.CreateLink("file.lnk", file)).Result.Verdict);
                Assert.Equal(Verdict.Working, Check(temp.CreateLink("folder.lnk", temp.Root)).Result.Verdict);
            }
        }

        [Fact]
        public void LinkToDeletedFileIsBroken()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.Write("a.txt", "x");
                string link = temp.CreateLink("a.lnk", file);
                File.Delete(file);

                ShortcutInfo info = Check(link);
                Assert.Equal(Verdict.Broken, info.Result.Verdict);
                Assert.Equal(Reason.TargetMissing, info.Result.Reason);
                Assert.Equal(file, info.Target);
            }
        }

        [Fact]
        public void LinkToMissingDriveIsUncertain()
        {
            using (var temp = new TempFolder())
            {
                ShortcutInfo info = Check(temp.CreateLink("a.lnk", UnusedDrive() + "app.exe"));
                Assert.Equal(Verdict.Uncertain, info.Result.Verdict);
                Assert.Equal(Reason.DriveUnavailable, info.Result.Reason);
            }
        }

        [Fact]
        public void LinkToMissingStoreAppIsBroken()
        {
            using (var temp = new TempFolder())
            {
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                string link = temp.CreateLink("a.lnk", explorer, @"shell:AppsFolder\Contoso.Missing_abcdefgh12345!App");
                Assert.Equal(Reason.StoreAppMissing, Check(link).Result.Reason);
            }
        }

        [Theory]
        [InlineData("a.lnk")]
        [InlineData("a.url")]
        public void FileFullOfZerosIsDamaged(string name)
        {
            using (var temp = new TempFolder())
            {
                Assert.Equal(Reason.Damaged, Check(temp.Write(name, new string('\0', 200))).Result.Reason);
            }
        }

        [Fact]
        public void UrlFilesAreChecked()
        {
            using (var temp = new TempFolder())
            {
                Verdict CheckUrl(string url) => Check(temp.Write("a.url", "[InternetShortcut]\r\nURL=" + url)).Result.Verdict;

                Assert.Equal(Verdict.Working, CheckUrl("https://example.com/"));
                Assert.Equal(Verdict.Working, CheckUrl(new Uri(temp.Root).AbsoluteUri));
                Assert.Equal(Verdict.Broken, CheckUrl(new Uri(temp.Root).AbsoluteUri + "/missing.txt"));
                Assert.Equal(Verdict.Broken, CheckUrl("no-such-protocol-7f3a://x"));
            }
        }

        [Fact]
        public void UrlParserAcceptsSpacesAndAnyCase()
        {
            Assert.Equal("https://a.b/?c=d", ShortcutChecker.ParseUrlFile(new[] { "[InternetShortcut]", "url = https://a.b/?c=d" }));
            Assert.Equal("", ShortcutChecker.ParseUrlFile(new[] { "[InternetShortcut]", "[Other]", "URL=x" }));
            Assert.Null(ShortcutChecker.ParseUrlFile(new[] { "URL=x" }));
        }

        [Fact]
        public void ScannerHonoursSubfolderOption()
        {
            using (var temp = new TempFolder())
            {
                temp.Write("a.url", "");
                temp.Write("a.txt", "");
                temp.Write(@"sub\deeper\b.LNK", "");
                temp.Write(@"$Recycle.Bin\c.lnk", "");

                Assert.Single(new FolderScanner().FindShortcuts(temp.Root, false));
                Assert.Equal(2, new FolderScanner().FindShortcuts(temp.Root, true).Count());
            }
        }

        [Fact]
        public void EveryReasonHasBothTranslations()
        {
            foreach (Reason reason in Enum.GetValues(typeof(Reason)).Cast<Reason>().Where(r => r != Reason.None))
            {
                Assert.Contains(reason.ToString(), Strings.All.Keys);
            }

            Assert.All(Strings.All, entry => Assert.Equal(2, entry.Value.Count(text => text.Length > 0)));
        }
    }
}
