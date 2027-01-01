using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Which copy of the game is changed, and whether OpenGorky is too.
    internal sealed class GameBar : TableLayoutPanel
    {
        private const string Other = "Other folder...";

        public event Action<string> GameChosen;         // the folder
        public event Action<string> OpenGorkyChosen;    // OpenGorky.exe, or null for none

        private readonly ComboBox game = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left | AnchorStyles.Right };
        private readonly CheckBox open = new CheckBox { Text = "I play with OpenGorky", AutoSize = true, AutoCheck = false, Anchor = AnchorStyles.Left, Margin = new Padding(14, 3, 3, 3) };
        private readonly Button change = new Button { Text = "Change...", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly ToolTip tips = new ToolTip();
        private readonly List<string> folders = new List<string>();
        private string current, exe;

        public GameBar()
        {
            Dock = DockStyle.Top;
            AutoSize = true;
            ColumnCount = 4;
            RowCount = 1;
            Padding = new Padding(4, 4, 0, 4);
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Controls.Add(new Label { Text = "Game", AutoSize = true, Anchor = AnchorStyles.Left, Font = Zoom.Font(9f, FontStyle.Bold) }, 0, 0);
            Controls.Add(game, 1, 0);
            Controls.Add(open, 2, 0);
            Controls.Add(change, 3, 0);
            MinimumSize = new Size(0, 42);     // the same with and without the button
            tips.SetToolTip(change, "Select another OpenGorky.exe.");

            game.SelectionChangeCommitted += (s, e) => Choose(game.SelectedIndex);
            game.MouseWheel += (s, e) => ((HandledMouseEventArgs)e).Handled = true;     // would switch to another game by accident
            open.Click += (s, e) =>
            {
                if (exe == null) BrowseOpenGorky();
                else Tell(OpenGorkyChosen, null);
            };
            change.Click += (s, e) => BrowseOpenGorky();
        }

        // dir: the game that is open, or null
        public void ShowGame(string dir)
        {
            current = dir == null ? null : Path.GetFullPath(dir).TrimEnd('\\');
            exe = dir == null ? null : GameFolders.OpenGorky(dir);
            folders.Clear();
            folders.AddRange(GameFolders.Find());
            if (current != null && Index < 0) folders.Add(current);
            game.Items.Clear();
            foreach (string folder in folders)
            {
                string store = GameFolders.Store(folder);
                game.Items.Add((store == "" ? "" : store + ": ") + folder);
            }
            game.Items.Add(Other);
            game.SelectedIndex = Index;
            tips.SetToolTip(game, current ?? "Choose the folder that contains gorky17.exe.");
            open.Enabled = current != null;
            open.Checked = change.Visible = exe != null;
            tips.SetToolTip(open, exe ?? "Puts the settings in OpenGorky.exe too.");
        }

        private int Index
        {
            get { return current == null ? -1 : folders.FindIndex(f => f.Equals(current, StringComparison.OrdinalIgnoreCase)); }
        }

        private void Choose(int index)
        {
            if (index == Index) return;
            if (index < folders.Count)
            {
                Tell(GameChosen, folders[index]);
                return;
            }
            string dir = null;
            using (var dialog = new FolderBrowserDialog { Description = "Select the Gorky 17 folder" })
                if (dialog.ShowDialog(FindForm()) == DialogResult.OK) dir = dialog.SelectedPath;
            string beside = dir == null ? null : Path.Combine(dir, OpenGorkyExe.FileName);
            if (dir == null) game.SelectedIndex = Index;
            else if (Patcher.IsGameDir(dir)) Tell(GameChosen, dir);
            else if (current != null && File.Exists(beside))    // they meant OpenGorky, which has no game files of its own
            {
                game.SelectedIndex = Index;
                Tell(OpenGorkyChosen, beside);
            }
            else
            {
                game.SelectedIndex = Index;
                MessageBox.Show(FindForm(), "There is no gorky17.exe in this folder.", FindForm().Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BrowseOpenGorky()
        {
            using (var dialog = new OpenFileDialog { Title = "Select OpenGorky.exe", Filter = "OpenGorky|" + OpenGorkyExe.FileName + "|Programs|*.exe" })
            {
                string likely = exe != null && File.Exists(exe) ? exe : GameFolders.FindOpenGorky(current);
                if (likely != null)
                {
                    dialog.InitialDirectory = Path.GetDirectoryName(likely);
                    dialog.FileName = Path.GetFileName(likely);
                }
                if (dialog.ShowDialog(FindForm()) == DialogResult.OK) Tell(OpenGorkyChosen, dialog.FileName);
            }
        }

        private static void Tell(Action<string> listener, string value)
        {
            if (listener != null) listener(value);
        }
    }
}
