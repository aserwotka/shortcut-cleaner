using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ShortcutCleaner
{
    internal sealed class MainForm : Form
    {
        private readonly MenuItem _fileMenu = new MenuItem();
        private readonly MenuItem _exitItem = new MenuItem();
        private readonly MenuItem _languageMenu = new MenuItem();
        private readonly MenuItem _polishItem = new MenuItem("Polski") { RadioCheck = true };
        private readonly MenuItem _englishItem = new MenuItem("English") { RadioCheck = true };
        private readonly MenuItem _helpMenu = new MenuItem();
        private readonly MenuItem _aboutItem = new MenuItem();

        private readonly Label _folderLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly ComboBox _folderBox = new ComboBox { Anchor = AnchorStyles.Left | AnchorStyles.Right };
        private readonly Button _browseButton = CreateButton();
        private readonly CheckBox _subfoldersBox = new CheckBox { AutoSize = true, Checked = true, Anchor = AnchorStyles.Left };
        private readonly Button _scanButton = CreateButton();
        private readonly ListView _list = new ListView();
        private readonly ImageList _icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit };
        private readonly CheckBox _selectAllBox = new CheckBox { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Button _deleteButton = CreateButton();
        private readonly ProgressBar _progress = new ProgressBar { Dock = DockStyle.Fill, Visible = false };
        private readonly Label _status = new Label { AutoSize = true, Anchor = AnchorStyles.Left };

        private Func<string> _statusText = () => Strings.Get("Ready");
        private bool _scanning;
        private bool _deleting;
        private bool _updatingChecks;
        private volatile bool _cancelRequested;

        public MainForm()
        {
            Text = "Shortcut Cleaner";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            Icon = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Scaled(860), Scaled(480));
            MinimumSize = new Size(Scaled(520), Scaled(340));

            BuildMenu();
            BuildList();
            BuildLayout();
            FillFolders();
            ApplyLanguage();
            UpdateControls();

            _browseButton.Click += (s, e) => Browse();
            _scanButton.Click += (s, e) => StartOrCancelScan();
            _deleteButton.Click += (s, e) => DeleteSelected();
            _selectAllBox.Click += (s, e) => CheckAll(_selectAllBox.Checked);
            _list.ItemChecked += (s, e) => UpdateSelection();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Closing halfway through a deletion would hide its result.
            e.Cancel = _deleting && e.CloseReason == CloseReason.UserClosing;
            _cancelRequested = true;
            base.OnFormClosing(e);
        }

        /// <summary>Scales a size designed for the standard 9 pt font at 96 DPI to the font in use.</summary>
        private int Scaled(int value)
        {
            return value * Font.Height / 16;
        }

        private static Button CreateButton()
        {
            return new Button
            {
                AutoSize = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Padding = new Padding(8, 1, 8, 1),
                UseVisualStyleBackColor = true
            };
        }

        private void BuildMenu()
        {
            _exitItem.Click += (s, e) => Close();
            _polishItem.Click += (s, e) => SetLanguage(Language.Polish);
            _englishItem.Click += (s, e) => SetLanguage(Language.English);
            _aboutItem.Click += (s, e) => ShowAbout();

            _fileMenu.MenuItems.Add(_exitItem);
            _languageMenu.MenuItems.AddRange(new[] { _polishItem, _englishItem });
            _helpMenu.MenuItems.Add(_aboutItem);
            Menu = new MainMenu(new[] { _fileMenu, _languageMenu, _helpMenu });
        }

        private void ShowAbout()
        {
            using (var about = new AboutForm(Icon))
            {
                about.ShowDialog(this);
            }
        }

        private void BuildList()
        {
            _icons.ImageSize = SystemInformation.SmallIconSize;
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.CheckBoxes = true;
            _list.FullRowSelect = true;
            _list.ShowItemToolTips = true;
            _list.SmallImageList = _icons;
            _list.Columns.Add("", Scaled(210));
            _list.Columns.Add("", Scaled(290));
            _list.Columns.Add("", Scaled(325));
            _list.HandleCreated += (s, e) => NativeMethods.SetWindowTheme(_list.Handle, "explorer", null);
        }

        private void BuildLayout()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 5,
                Padding = new Padding(Scaled(8))
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Scaled(26)));

            layout.Controls.Add(_folderLabel, 0, 0);
            layout.Controls.Add(_folderBox, 1, 0);
            layout.Controls.Add(_browseButton, 2, 0);
            layout.Controls.Add(_subfoldersBox, 1, 1);
            layout.Controls.Add(_scanButton, 2, 1);
            layout.Controls.Add(_list, 0, 2);
            layout.SetColumnSpan(_list, 3);
            layout.Controls.Add(_selectAllBox, 0, 3);
            layout.SetColumnSpan(_selectAllBox, 2);
            layout.Controls.Add(_deleteButton, 2, 3);

            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Scaled(240)));
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            footer.Controls.Add(_status, 0, 0);
            footer.Controls.Add(_progress, 1, 0);
            layout.Controls.Add(footer, 0, 4);
            layout.SetColumnSpan(footer, 3);

            Controls.Add(layout);
            AcceptButton = _scanButton;
        }

        private void FillFolders()
        {
            // The desktop and the Start menu each consist of a personal and a shared folder.
            foreach (Environment.SpecialFolder folder in new[]
            {
                Environment.SpecialFolder.DesktopDirectory,
                Environment.SpecialFolder.CommonDesktopDirectory,
                Environment.SpecialFolder.StartMenu,
                Environment.SpecialFolder.CommonStartMenu
            })
            {
                string path = Environment.GetFolderPath(folder);
                if (path.Length > 0)
                {
                    _folderBox.Items.Add(path);
                }
            }

            if (_folderBox.Items.Count > 0)
            {
                _folderBox.SelectedIndex = 0;
            }
        }

        private void SetLanguage(Language language)
        {
            Strings.Current = language;
            Strings.Save();
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            _fileMenu.Text = Strings.Get("MenuFile");
            _exitItem.Text = Strings.Get("MenuExit");
            _languageMenu.Text = Strings.Get("MenuLanguage");
            _polishItem.Checked = Strings.Current == Language.Polish;
            _englishItem.Checked = Strings.Current == Language.English;
            _helpMenu.Text = Strings.Get("MenuHelp");
            _aboutItem.Text = Strings.Get("MenuAbout");
            _folderLabel.Text = Strings.Get("Folder");
            _browseButton.Text = Strings.Get("Browse");
            _subfoldersBox.Text = Strings.Get("Subfolders");
            _scanButton.Text = Strings.Get(_scanning ? "Cancel" : "Scan");
            _selectAllBox.Text = Strings.Get("SelectAll");
            _deleteButton.Text = Strings.Get("Delete");
            _list.Columns[0].Text = Strings.Get("ColumnName");
            _list.Columns[1].Text = Strings.Get("ColumnTarget");
            _list.Columns[2].Text = Strings.Get("ColumnStatus");
            foreach (ListViewItem item in _list.Items)
            {
                item.SubItems[2].Text = Strings.Describe(((ShortcutInfo)item.Tag).Result);
            }

            _status.Text = _statusText();
        }

        private void SetStatus(Func<string> text)
        {
            _statusText = text;
            _status.Text = text();
        }

        private void UpdateControls()
        {
            bool idle = !_scanning && !_deleting;
            _folderBox.Enabled = _browseButton.Enabled = _subfoldersBox.Enabled = idle;
            _scanButton.Enabled = !_deleting;
            _scanButton.Text = Strings.Get(_scanning ? "Cancel" : "Scan");
            _list.Enabled = !_deleting;
            _progress.Visible = !idle;
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            if (_updatingChecks)
            {
                return;
            }

            bool idle = !_scanning && !_deleting;
            int count = _list.CheckedItems.Count;
            _selectAllBox.Enabled = idle && _list.Items.Count > 0;
            _selectAllBox.Checked = count > 0 && count == _list.Items.Count;
            _deleteButton.Enabled = idle && count > 0;
        }

        private void CheckAll(bool value)
        {
            _updatingChecks = true;
            _list.BeginUpdate();
            foreach (ListViewItem item in _list.Items)
            {
                item.Checked = value;
            }

            _list.EndUpdate();
            _updatingChecks = false;
            UpdateSelection();
        }

        private void Browse()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = Strings.Get("BrowseHint");
                dialog.ShowNewFolderButton = false;
                dialog.SelectedPath = _folderBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _folderBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void StartOrCancelScan()
        {
            if (_scanning)
            {
                _cancelRequested = true;
                return;
            }

            string folder = Environment.ExpandEnvironmentVariables(_folderBox.Text.Trim().Trim('"'));
            if (!Path.IsPathRooted(folder) || !Directory.Exists(folder))
            {
                MessageBox.Show(this, Strings.Get("FolderMissing"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ClearList();
            _cancelRequested = false;
            _scanning = true;
            _progress.Style = ProgressBarStyle.Marquee;
            SetStatus(() => Strings.Get("Scanning", 0));
            UpdateControls();

            bool includeSubfolders = _subfoldersBox.Checked;
            RunInBackground(() => Scan(folder, includeSubfolders));
        }

        /// <summary>Runs on a background thread.</summary>
        private void Scan(string folder, bool includeSubfolders)
        {
            var scanner = new FolderScanner();
            var checker = new ShortcutChecker();
            var sinceUpdate = Stopwatch.StartNew();
            int count = 0;
            Exception error = null;

            try
            {
                foreach (string file in scanner.FindShortcuts(folder, includeSubfolders))
                {
                    if (_cancelRequested)
                    {
                        break;
                    }

                    ShortcutInfo info = checker.Check(file);
                    count++;
                    if (info.Result.Verdict != Verdict.Working)
                    {
                        Bitmap icon = LoadIcon(file);
                        Post(() => AddItem(info, icon));
                    }

                    if (sinceUpdate.ElapsedMilliseconds > 100)
                    {
                        int current = count;
                        Post(() => SetStatus(() => Strings.Get("Scanning", current)));
                        sinceUpdate.Restart();
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }

            bool cancelled = _cancelRequested;
            Post(() => FinishScan(count, scanner.SkippedFolders, cancelled, error));
        }

        private void FinishScan(int count, int skipped, bool cancelled, Exception error)
        {
            int broken = _list.Items.Cast<ListViewItem>().Count(i => ((ShortcutInfo)i.Tag).Result.Verdict == Verdict.Broken);
            int uncertain = _list.Items.Count - broken;

            _scanning = false;
            UpdateControls();
            SetStatus(() =>
                (cancelled ? Strings.Get("Cancelled") + " " : "")
                + (broken + uncertain == 0 ? Strings.Get("NothingFound", count) : Strings.Get("Found", count, broken, uncertain))
                + (skipped > 0 ? " " + Strings.Get("Skipped", skipped) : ""));

            if (error != null)
            {
                MessageBox.Show(this, Strings.Get("ScanFailed", error.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AddItem(ShortcutInfo info, Bitmap icon)
        {
            if (icon != null)
            {
                _icons.Images.Add(info.FilePath, icon);
                icon.Dispose();
            }

            _list.Items.Add(new ListViewItem(new[]
            {
                Path.GetFileNameWithoutExtension(info.FilePath),
                info.Target,
                Strings.Describe(info.Result)
            })
            {
                Tag = info,
                Checked = true,
                ImageKey = info.FilePath,
                ToolTipText = info.FilePath
            });
        }

        private void ClearList()
        {
            _list.Items.Clear();
            _icons.Images.Clear();
        }

        private void DeleteSelected()
        {
            List<ShortcutInfo> selected = _list.CheckedItems.Cast<ListViewItem>().Select(i => (ShortcutInfo)i.Tag).ToList();
            int uncertain = selected.Count(i => i.Result.Verdict == Verdict.Uncertain);

            string message = Strings.Get("Confirm", selected.Count)
                + (uncertain > 0 ? "\n\n" + Strings.Get("ConfirmUncertain", uncertain) : "")
                + "\n\n" + Strings.Get("ConfirmRecycle");
            if (MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
                != DialogResult.Yes)
            {
                return;
            }

            List<string> files = selected.Select(i => i.FilePath).ToList();
            _deleting = true;
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 0;
            _progress.Maximum = files.Count;
            SetStatus(() => Strings.Get("Deleting", 0, files.Count));
            UpdateControls();

            IntPtr owner = Handle;
            RunInBackground(() => Delete(files, owner));
        }

        /// <summary>Runs on a background thread.</summary>
        private void Delete(List<string> files, IntPtr owner)
        {
            List<string> failed;
            try
            {
                failed = ShortcutRemover.Remove(files, owner, done => Post(() => ShowDeleteProgress(done, files.Count)));
            }
            catch (Exception ex) when (ex is COMException || ex is IOException || ex is UnauthorizedAccessException)
            {
                failed = files.Where(File.Exists).ToList();
            }

            Post(() => FinishDelete(failed));
        }

        private void ShowDeleteProgress(int done, int total)
        {
            _progress.Value = Math.Min(done, _progress.Maximum);
            SetStatus(() => Strings.Get("Deleting", done, total));
        }

        private void FinishDelete(List<string> failed)
        {
            _deleting = false;
            if (failed.Count == 0)
            {
                ClearList();
                SetStatus(() => Strings.Get("Done"));
                UpdateControls();
                return;
            }

            var keep = new HashSet<string>(failed);
            foreach (ListViewItem item in _list.Items.Cast<ListViewItem>().ToList())
            {
                if (!keep.Contains(((ShortcutInfo)item.Tag).FilePath))
                {
                    item.Remove();
                }
            }

            SetStatus(() => Strings.Get("DeleteFailed", failed.Count));
            UpdateControls();
            MessageBox.Show(this, Strings.Get("DeleteFailed", failed.Count), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static void RunInBackground(ThreadStart work)
        {
            // The shell's COM objects need a single-threaded apartment, so the thread pool is not an option.
            var thread = new Thread(work) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        private void Post(Action action)
        {
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window was closed in the meantime.
            }
        }

        private static Bitmap LoadIcon(string file)
        {
            var info = new NativeMethods.ShFileInfo();
            NativeMethods.SHGetFileInfo(
                file, 0, ref info, (uint)Marshal.SizeOf(info), NativeMethods.ShgfiIcon | NativeMethods.ShgfiSmallIcon);
            if (info.Icon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                using (Icon icon = Icon.FromHandle(info.Icon))
                {
                    return icon.ToBitmap();
                }
            }
            finally
            {
                NativeMethods.DestroyIcon(info.Icon);
            }
        }
    }
}
