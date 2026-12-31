using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal sealed class MainForm : Form
    {
        private readonly Button folder = new Button();
        private readonly ToolTip tips = new ToolTip();
        private readonly TabControl tabs = new TabControl();
        private readonly Label status = new Label();
        private readonly Button apply = new Button();
        private readonly Button restore = new Button();
        private readonly Button load = new Button();
        private readonly Button save = new Button();

        private int seed;           // of the last new run, 0 = none

        // New pages are added here.
        private readonly TrainerTab[] pages;

        private Patcher patcher;
        private GameData data;

        public MainForm(string gameDir)
        {
            Font = new Font("Segoe UI", 9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(960, 680);
            MinimumSize = new Size(780, 636);
            StartPosition = FormStartPosition.CenterScreen;

            var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 46, ColumnCount = 6, Padding = new Padding(6) };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 5; i++) bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            bottom.Controls.Add(status, 0, 0);
            status.AutoEllipsis = true;
            folder.Text = "Game folder...";
            folder.AutoSize = true;
            folder.Click += (s, e) => ChooseFolder();
            bottom.Controls.Add(folder, 1, 0);
            load.Text = "Load...";
            load.AutoSize = true;
            load.Click += (s, e) => LoadProfile();
            tips.SetToolTip(load, "Load all settings from a file.");
            bottom.Controls.Add(load, 2, 0);
            save.Text = "Save...";
            save.AutoSize = true;
            save.Click += (s, e) => SaveProfile();
            tips.SetToolTip(save, "Save all settings to a file.");
            bottom.Controls.Add(save, 3, 0);
            restore.Text = "Restore original";
            restore.AutoSize = true;
            restore.Click += (s, e) => Run(() => patcher.Restore());
            tips.SetToolTip(restore, "Put the original game files back.");
            bottom.Controls.Add(restore, 4, 0);
            apply.Text = "Apply";
            apply.Font = new Font(Font, FontStyle.Bold);
            tips.SetToolTip(apply, "Put these settings in the game.");
            apply.AutoSize = true;
            apply.Click += (s, e) => Run(() => { patcher.Apply(Collect()); TellAboutOpenGorky(); });
            bottom.Controls.Add(apply, 5, 0);

            var setup = new SetupTab();
            var items = new ItemsTab();
            setup.LevelChosen += items.FixGasAntidotes;     // every difficulty includes it
            pages = new TrainerTab[]
            {
                setup, new EnemiesTab(setup.Health, setup.Damage), new AlliesTab(), new WeaponsTab(), items,
                new LootTab(setup), new BattlesTab(setup)
            };
            foreach (TrainerTab page in pages)
            {
                page.Edit += EditProfile;
                page.Current = Collect;
            }
            tabs.Dock = DockStyle.Fill;
            tabs.TabPages.AddRange(pages);

            Controls.Add(tabs);
            Controls.Add(bottom);
            Open(gameDir);
        }

        private Profile Collect()
        {
            var profile = new Profile();
            foreach (TrainerTab page in pages) page.Store(profile);
            profile.Seed = seed;
            return profile;
        }

        // For tabs whose buttons change settings shown on other tabs.
        private void EditProfile(Action<Profile> change)
        {
            try
            {
                Profile profile = Collect();
                profile.Seed = 0;       // a single part randomised again is no longer that run
                change(profile);
                Show(profile);
                status.Text = seed == 0 ? "Changed. Press Apply." : "Run " + seed + " is ready. Press Apply, then start a new game.";
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void Open(string dir)
        {
            patcher = null;
            tips.SetToolTip(folder, dir ?? "");
            ShowTitle();
            if (Patcher.IsGameDir(dir))
            {
                try
                {
                    patcher = new Patcher(dir);
                    ShowTitle();
                    Reload();
                }
                catch (Exception ex)
                {
                    patcher = null;
                    status.Text = "Could not read the game data: " + ex.Message;
                }
            }
            else status.Text = "Choose the folder that contains gorky17.exe.";
            load.Enabled = save.Enabled = apply.Enabled = restore.Enabled = tabs.Enabled = patcher != null;
        }

        private void Reload()
        {
            data = patcher.LoadData();
            Profile profile = patcher.AppliedProfile();
            Show(profile.IsOriginal ? Profile.Suggested() : profile);
            status.Text = profile.IsOriginal ? "The game is unchanged. Press Apply to use these settings." : "These settings are in the game.";
            string note = patcher.OpenGorkyNote();
            if (note != "") status.Text = note;
            tips.SetToolTip(status, status.Text);       // it may be too long for a small window
        }

        private void Show(Profile profile)
        {
            foreach (TrainerTab page in pages) page.LoadData(data, profile);
            seed = profile.Seed;
        }

        private static string ProfileFolder()
        {
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private const string ProfileFilter = "Trainer profiles (*.g17profile)|*.g17profile|All files (*.*)|*.*";

        private void SaveProfile()
        {
            try
            {
                string name = seed == 0 ? "settings" : "run-" + seed;
                using (var dialog = new SaveFileDialog
                {
                    Filter = ProfileFilter, InitialDirectory = ProfileFolder(), DefaultExt = Profile.Extension, FileName = name + Profile.Extension
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    Collect().Save(dialog.FileName);
                    status.Text = "Profile saved: " + Path.GetFileName(dialog.FileName);
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void LoadProfile()
        {
            try
            {
                using (var dialog = new OpenFileDialog { Filter = ProfileFilter, InitialDirectory = ProfileFolder() })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    Show(Profile.Load(dialog.FileName));
                    status.Text = "Loaded " + Path.GetFileName(dialog.FileName) + ". Press Apply.";
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        // The copies of the game, and OpenGorky
        private void ChooseFolder()
        {
            var menu = new ContextMenuStrip();
            foreach (string dir in GameFolders.Find())
            {
                string game = dir, store = GameFolders.Store(dir);
                var item = new ToolStripMenuItem((store == "" ? "" : store + ": ") + dir.Replace("&", "&&"), null, (s, e) => Open(game));
                item.Checked = patcher != null && string.Equals(Path.GetFullPath(patcher.GameDir).TrimEnd('\\'), dir, StringComparison.OrdinalIgnoreCase);
                menu.Items.Add(item);
            }
            menu.Items.Add("Other folder...", null, (s, e) => Browse());
            if (patcher != null)
            {
                menu.Items.Add(new ToolStripSeparator());
                string exe = GameFolders.OpenGorky(patcher.GameDir);
                if (exe == null) menu.Items.Add("Use with OpenGorky...", null, (s, e) => BrowseOpenGorky());
                else
                {
                    menu.Items.Add(new ToolStripMenuItem("OpenGorky: " + exe.Replace("&", "&&"), null, (s, e) => BrowseOpenGorky()) { Checked = true });
                    menu.Items.Add("Stop using OpenGorky", null, (s, e) => UseOpenGorky(null));
                }
            }
            menu.Show(folder, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        private void BrowseOpenGorky()
        {
            using (var dialog = new OpenFileDialog { Title = "Select OpenGorky.exe", Filter = "OpenGorky|" + OpenGorkyExe.FileName + "|Programs|*.exe" })
                if (dialog.ShowDialog(this) == DialogResult.OK) UseOpenGorky(dialog.FileName);
        }

        // Leaves the settings on the tabs as they are
        private void UseOpenGorky(string exe)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                patcher.SetOpenGorky(exe);
                data = patcher.LoadData();
                ShowTitle();
                status.Text = exe == null ? "OpenGorky is no longer changed." : "Apply now changes OpenGorky too.";
                TellAboutOpenGorky();
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Windows denied write access to the game or OpenGorky folder. Run the trainer as administrator.", Text);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { Cursor = Cursors.Default; }
        }

        private void TellAboutOpenGorky()
        {
            string note = patcher.OpenGorkyNote();
            if (note != "") MessageBox.Show(this, "The settings are in the game.\n\n" + note, Text);
        }

        private void ShowTitle()
        {
            Text = "Gorky 17 Trainer " + GetType().Assembly.GetName().Version.ToString(2);
            if (patcher == null) return;
            string store = GameFolders.Store(patcher.GameDir);
            if (store != "") Text += " - " + store;
            if (GameFolders.OpenGorky(patcher.GameDir) != null) Text += " + OpenGorky";
        }

        private void Browse()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Select the Gorky 17 folder" })
                if (dialog.ShowDialog(this) == DialogResult.OK) Open(dialog.SelectedPath);
        }

        private void Run(Action action)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                action();
                Reload();
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Windows denied write access to the game folder. Run the trainer as administrator.", Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
        }
    }
}
