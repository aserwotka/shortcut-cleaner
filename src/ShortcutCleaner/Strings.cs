using System.Collections.Generic;
using Microsoft.Win32;

namespace ShortcutCleaner
{
    internal enum Language
    {
        Polish,
        English
    }

    /// <summary>User interface texts. Each entry holds the Polish and the English version.</summary>
    internal static class Strings
    {
        private const string SettingsKey = @"Software\Shortcut Cleaner";
        private const string LanguageValue = "Language";

        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            ["MenuFile"] = new[] { "&Plik", "&File" },
            ["MenuExit"] = new[] { "Za&kończ", "E&xit" },
            ["MenuLanguage"] = new[] { "&Język", "&Language" },
            ["MenuHelp"] = new[] { "Pomo&c", "&Help" },
            ["MenuAbout"] = new[] { "&O programie...", "&About..." },
            ["About"] = new[]
            {
                "Shortcut Cleaner {0}\n\nZnajduje i usuwa skróty, które prowadzą donikąd.",
                "Shortcut Cleaner {0}\n\nFinds and removes shortcuts that lead nowhere."
            },
            ["AboutTitle"] = new[] { "O programie", "About" },
            ["AboutLink"] = new[] { "Strona projektu na GitHubie", "Project page on GitHub" },
            ["Folder"] = new[] { "&Folder:", "&Folder:" },
            ["Browse"] = new[] { "P&rzeglądaj...", "&Browse..." },
            ["BrowseHint"] = new[] { "Wybierz folder do przeskanowania:", "Choose a folder to scan:" },
            ["Subfolders"] = new[] { "Uwzględnij &podfoldery", "Include &subfolders" },
            ["Scan"] = new[] { "&Skanuj", "S&can" },
            ["Cancel"] = new[] { "&Anuluj", "C&ancel" },
            ["ColumnName"] = new[] { "Nazwa", "Name" },
            ["ColumnTarget"] = new[] { "Wskazuje na", "Points to" },
            ["ColumnStatus"] = new[] { "Stan", "Status" },
            ["SelectAll"] = new[] { "&Zaznacz wszystkie", "Select a&ll" },
            ["Delete"] = new[] { "&Usuń zaznaczone", "&Delete selected" },
            ["FolderMissing"] = new[] { "Podany folder nie istnieje.", "This folder does not exist." },
            ["Ready"] = new[] { "Wybierz folder i kliknij Skanuj.", "Choose a folder and click Scan." },
            ["Scanning"] = new[] { "Skanowanie... Sprawdzone skróty: {0}", "Scanning... Shortcuts checked: {0}" },
            ["NothingFound"] = new[]
            {
                "Brak nieaktualnych skrótów. Sprawdzone: {0}.",
                "No dead shortcuts found. Checked: {0}."
            },
            ["Found"] = new[]
            {
                "Sprawdzone: {0}. Nieaktualne: {1}, niepewne: {2}.",
                "Checked: {0}. Dead: {1}, uncertain: {2}."
            },
            ["Cancelled"] = new[] { "Przerwano.", "Cancelled." },
            ["Skipped"] = new[] { "Foldery bez dostępu: {0}.", "Folders without access: {0}." },
            ["ScanFailed"] = new[] { "Skanowanie nie powiodło się:\n{0}", "The scan failed:\n{0}" },
            ["Confirm"] = new[]
            {
                "Ta operacja usunie wybrane skróty z dysku (liczba skrótów: {0}).",
                "This will remove the selected shortcuts from the disk (number of shortcuts: {0})."
            },
            ["ConfirmUncertain"] = new[]
            {
                "Uwaga: stan części z nich jest niepewny (liczba: {0}). Mogą nadal działać, np. po podłączeniu dysku.",
                "Warning: the status of some of them is uncertain (number: {0}). They may still work, e.g. once a drive is connected."
            },
            ["ConfirmRecycle"] = new[]
            {
                "Skróty trafią do Kosza, o ile dany dysk go obsługuje.\n\nCzy kontynuować?",
                "The shortcuts will go to the Recycle Bin if the drive supports it.\n\nDo you want to continue?"
            },
            ["Deleting"] = new[] { "Usuwanie... {0} z {1}", "Deleting... {0} of {1}" },
            ["Done"] = new[] { "Gotowe", "Done" },
            ["DeleteFailed"] = new[]
            {
                "Nie udało się usunąć niektórych skrótów (liczba: {0}). Pozostały na liście.",
                "Some shortcuts could not be deleted (number: {0}). They are still on the list."
            },
            ["Broken"] = new[] { "Nieaktualny: {0}", "Dead: {0}" },
            ["Uncertain"] = new[] { "Niepewny: {0}", "Uncertain: {0}" },
            [nameof(Reason.TargetMissing)] = new[] { "plik lub folder nie istnieje", "file or folder does not exist" },
            [nameof(Reason.GameNotInstalled)] = new[] { "gra nie jest zainstalowana ({0})", "game is not installed ({0})" },
            [nameof(Reason.GameFilesMissing)] = new[] { "brak plików gry ({0})", "game files are missing ({0})" },
            [nameof(Reason.GameUnverifiable)] = new[] { "nie można potwierdzić instalacji ({0})", "installation cannot be confirmed ({0})" },
            [nameof(Reason.LauncherMissing)] = new[] { "program uruchamiający nie istnieje ({0})", "launcher does not exist ({0})" },
            [nameof(Reason.NoHandler)] = new[] { "żaden program nie obsługuje adresu {0}:", "no program handles {0}: links" },
            [nameof(Reason.StoreAppMissing)] = new[] { "aplikacja nie jest zainstalowana", "app is not installed" },
            [nameof(Reason.ProductNotInstalled)] = new[] { "program nie jest zainstalowany", "program is not installed" },
            [nameof(Reason.DriveUnavailable)] = new[] { "dysk lub sieć są niedostępne", "drive or network is unavailable" },
            [nameof(Reason.RemovableDrive)] = new[] { "brak na dysku wymiennym", "not found on the removable drive" },
            [nameof(Reason.Damaged)] = new[] { "plik skrótu jest uszkodzony", "shortcut file is damaged" },
            [nameof(Reason.NoTarget)] = new[] { "nie można ustalić celu", "target cannot be determined" },
            [nameof(Reason.Unreadable)] = new[] { "nie można odczytać skrótu", "shortcut cannot be read" }
        };

        public static Language Current { get; set; } = Language.Polish;

        internal static IReadOnlyDictionary<string, string[]> All => Texts;

        public static string Get(string key, params object[] args)
        {
            string text = Texts[key][(int)Current];
            return args.Length == 0 ? text : string.Format(text, args);
        }

        public static string Describe(CheckResult result)
        {
            string reason = Get(result.Reason.ToString(), result.Detail ?? "");
            return Get(result.Verdict == Verdict.Broken ? "Broken" : "Uncertain", reason);
        }

        public static void Load()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKey))
            {
                Current = key?.GetValue(LanguageValue) as string == "en" ? Language.English : Language.Polish;
            }
        }

        public static void Save()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                key.SetValue(LanguageValue, Current == Language.English ? "en" : "pl");
            }
        }
    }
}
