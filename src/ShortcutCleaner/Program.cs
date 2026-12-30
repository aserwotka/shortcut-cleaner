using System;
using System.Windows.Forms;

namespace ShortcutCleaner
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Do not let Windows show "insert a disk" dialogs while checking targets.
            NativeMethods.SetErrorMode(NativeMethods.SemFailCriticalErrors);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Strings.Load();
            Application.Run(new MainForm());
        }
    }
}
