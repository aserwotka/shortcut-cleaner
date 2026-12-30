using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace ShortcutCleaner
{
    internal sealed class AboutForm : Form
    {
        private const string RepositoryUrl = "https://github.com/aserwotka/shortcut-cleaner";

        public AboutForm(Icon icon)
        {
            Text = Strings.Get("AboutTitle");
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var picture = new PictureBox
            {
                Image = icon.ToBitmap(),
                SizeMode = PictureBoxSizeMode.AutoSize,
                Margin = new Padding(3, 3, 12, 3)
            };
            var text = new Label
            {
                AutoSize = true,
                Text = Strings.Get("About", new Version(Application.ProductVersion).ToString(3))
            };
            var link = new LinkLabel
            {
                AutoSize = true,
                Text = Strings.Get("AboutLink"),
                Margin = new Padding(3, 12, 3, 16)
            };
            link.LinkClicked += (s, e) => OpenRepository();
            new ToolTip().SetToolTip(link, RepositoryUrl);
            var button = new Button
            {
                Text = "OK",
                AutoSize = true,
                DialogResult = DialogResult.OK,
                Anchor = AnchorStyles.Right,
                UseVisualStyleBackColor = true
            };

            var layout = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Padding = new Padding(12)
            };
            layout.Controls.Add(picture, 0, 0);
            layout.Controls.Add(text, 1, 0);
            layout.Controls.Add(link, 1, 1);
            layout.Controls.Add(button, 1, 2);
            Controls.Add(layout);

            AcceptButton = button;
            CancelButton = button;
            ActiveControl = button;
        }

        private void OpenRepository()
        {
            try
            {
                Process.Start(RepositoryUrl)?.Dispose();
            }
            catch (Win32Exception ex)
            {
                // No default browser, or it could not be started.
                MessageBox.Show(this, RepositoryUrl + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
