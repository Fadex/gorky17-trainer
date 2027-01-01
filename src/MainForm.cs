using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal sealed class MainForm : Form
    {
        // The size the pages are made for
        private static readonly Size Page = new Size(1060, 724);

        // All of this is built again when the window gets another size.
        private Panel body;
        private SetupTab setup;
        private GameBar game;
        private ToolTip tips;
        private Tabs tabs;
        private Label status;
        private Button apply, restore, load, save;
        private TrainerTab[] pages;

        private int seed;           // of the last new run, 0 = none
        private bool sizing;        // the player is dragging its edge

        private Patcher patcher;
        private GameData data;

        public MainForm(string gameDir)
        {
            Font = new Font("Segoe UI", 9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            int room = Screen.PrimaryScreen.WorkingArea.Height;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) room = (int)(room * 96 / g.DpiY) - 42;      // without the title bar
            ClientSize = new Size(Page.Width, Math.Max(640, Math.Min(Page.Height, room)));
            MinimumSize = new Size(780, 670);
            StartPosition = FormStartPosition.CenterScreen;
            Theme.Use(this);
            Build();
            Later.HoldAll(body);
            Controls.Add(body);
            Open(gameDir);
            Later.Release();
        }

        private void Build()
        {
            body = Later.Hold(new Panel { Dock = DockStyle.Fill, Size = Page, Font = Zoom.Font(9f) });
            tips = new ToolTip();
            tabs = new Tabs();
            status = new Label();
            apply = new Button();
            restore = new Button();
            load = new Button();
            save = new Button();
            setup = new SetupTab();

            var bottom = Later.Hold(new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 46, ColumnCount = 5, Padding = new Padding(6) });
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            bottom.Controls.Add(status, 0, 0);
            status.AutoEllipsis = true;
            load.Text = "Load...";
            load.AutoSize = true;
            load.Click += (s, e) => LoadProfile();
            tips.SetToolTip(load, "Load all settings from a file.");
            bottom.Controls.Add(load, 1, 0);
            save.Text = "Save...";
            save.AutoSize = true;
            save.Click += (s, e) => SaveProfile();
            tips.SetToolTip(save, "Save all settings to a file.");
            bottom.Controls.Add(save, 2, 0);
            restore.Text = "Restore original";
            restore.AutoSize = true;
            restore.Click += (s, e) => Run(() => patcher.Restore());
            tips.SetToolTip(restore, "Put the original game files back.");
            bottom.Controls.Add(restore, 3, 0);
            apply.Text = "Apply";
            apply.Font = Zoom.Font(9f, FontStyle.Bold);
            tips.SetToolTip(apply, "Put these settings in the game.");
            apply.AutoSize = true;
            apply.Click += (s, e) => Run(() => { patcher.Apply(Collect()); TellAboutOpenGorky(); });
            bottom.Controls.Add(apply, 4, 0);

            game = setup.Game;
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
            tabs.Selecting += (s, e) => FillRest();

            body.Controls.Add(tabs);
            body.Controls.Add(bottom);
            Smooth(body);
            game.GameChosen += Open;
            game.OpenGorkyChosen += UseOpenGorky;
            Later.Release();        // scaling needs everything in its place
            if (Zoom.Factor != 1) body.Scale(new SizeF(Zoom.Factor, Zoom.Factor));
            Theme.Fill(body);
        }

        // Draws everything in memory first. Single strokes on the screen take far longer.
        private static void Smooth(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Panel || c is GroupBox || c is Label || c is UpDownBase || c.Parent is UpDownBase && !(c is TextBox)) Buffered.SetValue(c, true, null);
                Smooth(c);
            }
        }

        private static readonly PropertyInfo Buffered = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

        protected override void OnResizeBegin(EventArgs e)
        {
            sizing = true;
            base.OnResizeBegin(e);
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            sizing = false;
            Fit();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (!sizing) Fit();
        }

        // Everything as big as the window allows
        private void Fit()
        {
            if (body == null || !IsHandleCreated || WindowState == FormWindowState.Minimized) return;
            float factor = Zoom.For(ClientSize, Page);
            if (factor == Zoom.Factor) return;
            Profile profile = data == null || patcher == null ? null : Collect();
            Panel old = body;
            TrainerTab[] before = pages;
            int page = tabs.SelectedIndex;
            string text = status.Text, tip = tips.GetToolTip(status);

            Cursor = Cursors.WaitCursor;
            Zoom.Factor = factor;
            try
            {
                Build();
                Later.HoldAll(body);
                body.Visible = false;
                Controls.Add(body);
                if (profile != null) Show(profile);
                tabs.SelectedIndex = page;
                ShowGame();
                for (int i = 0; i < pages.Length; i++) if (profile != null) pages[i].LookLike(before[i]);
                status.Text = text;
                tips.SetToolTip(status, tip);
            }
            finally
            {
                Later.Release();
                body.Visible = true;
                if (body != old)
                {
                    Controls.Remove(old);
                    old.Dispose();
                }
                Cursor = Cursors.Default;
            }
        }

        private Profile Collect()
        {
            FillRest();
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
            else status.Text = "Choose the game on the Setup tab.";
            ShowGame();
            if (patcher == null) tabs.SelectedTab = setup;
        }

        private void ShowGame()
        {
            game.ShowGame(patcher == null ? null : patcher.GameDir);
            load.Enabled = save.Enabled = apply.Enabled = restore.Enabled = setup.Ready = patcher != null;
            foreach (TrainerTab page in pages) if (page != setup) page.Enabled = patcher != null;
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
            unfilled = null;
            seed = profile.Seed;
            if (shown) foreach (TrainerTab page in pages) page.LoadData(data, profile);
            else
            {
                // At the start the window appears first. The tabs behind this one follow at once.
                setup.LoadData(data, profile);
                unfilled = profile;
            }
        }

        private bool shown;
        private Profile unfilled;       // what the other tabs still have to show

        private void FillRest()
        {
            if (unfilled == null) return;
            Profile profile = unfilled;
            unfilled = null;
            foreach (TrainerTab page in pages) if (page != setup) page.LoadData(data, profile);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            shown = true;
            var soon = new System.Windows.Forms.Timer { Interval = 1 };     // comes after everything was drawn
            soon.Tick += (s, a) =>
            {
                soon.Dispose();
                try { FillRest(); }
                catch (Exception ex)
                {
                    patcher = null;
                    status.Text = "Could not read the game data: " + ex.Message;
                    ShowGame();
                }
            };
            soon.Start();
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
            finally
            {
                Cursor = Cursors.Default;
                game.ShowGame(patcher.GameDir);
            }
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
