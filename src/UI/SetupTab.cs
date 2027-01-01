using System;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Everything needed for a normal game on one page. The other tabs show and fine-tune the details.
    internal sealed class SetupTab : TrainerTab
    {
        // The player moved the difficulty slider. This page has set itself already.
        public event Action LevelChosen;

        private readonly Slider level = new Slider
        {
            Maximum = Difficulty.All.Length - 1, LargeChange = 1, TickStyle = TickStyle.BottomRight,
            AutoSize = false, Height = 34, BackColor = Theme.Paper
        };
        private readonly Label levelName = new Label
        {
            AutoSize = true, MinimumSize = new Size(80, 0), Anchor = AnchorStyles.Left, Font = Zoom.Font(9f, FontStyle.Bold)
        };
        private readonly Label levelHint = new Label
        {
            Text = "Then press New run.", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Faint
        };
        private readonly Button unlock = new Button { Text = "Unlock", AutoSize = true, Anchor = AnchorStyles.Left, Visible = false };
        private bool choosing;

        public readonly PercentPanel Health = new PercentPanel("Enemy health");
        public readonly PercentPanel Damage = new PercentPanel("Enemy damage");
        private readonly CheckBox shortStun = Check("Stunned enemies lose 1 turn, not 2", "Your own characters are stunned as long as before.");
        private readonly CheckBox shortFreeze = Check("Frozen enemies lose 1 turn, not 2", "Your own characters are frozen as long as before.");

        private readonly NumericUpDown share = Number(100, 10, Difficulty.Swapped);
        private readonly NumericUpDown strength = Number(100, 5, new BattleRandomizer().Strength);
        private readonly NumericUpDown arrivals = Number(100, 5, new BattleRandomizer().Arrivals);
        private readonly CheckBox bosses = Check("Also in boss and soldier fights", "As often and as strong as Reinforcements says.");
        private readonly CheckBox throwables = Check("Include grenades and knives", "Also adds extra throwing knives.");
        private readonly CheckBox vests = Check("Include armor", "The same armor in other chests. Good armor may come earlier.");
        private readonly CheckBox places = Check("Include fixed places",
            "Guns that do not lie in a chest: across the plank in the port, behind the boards in the factory and in the car trunk in the garage.");
        private readonly CheckBox healing = Check("Boost healing items", "About a third more healing in the chests: better or extra items.");
        private readonly CheckBox scarce = Check("Scarce ammo", "About a quarter fewer bullets, and a little more vodka and gasoline.");
        private readonly NumericUpDown distraction = Number(100, 1, new ImmunityRandomizer().DistractionChance);
        private readonly NumericUpDown lose = Number(100, 1, new ImmunityRandomizer().LoseChance);
        private readonly NumericUpDown extra = Number(3, 1, new ImmunityRandomizer().Extra);
        private readonly NumericUpDown armor = Number(100, 5, new ImmunityRandomizer().ArmorChance);

        private readonly Label monsterState = State(), lootState = State(), immunityState = State();
        private readonly TextBox seed = new TextBox { Width = 60, MaxLength = 5, Margin = new Padding(3, 9, 3, 3) };
        private static readonly ToolTip Tips = new ToolTip();

        public readonly GameBar Game = new GameBar();
        private readonly Banner banner = new Banner();
        private readonly TableLayoutPanel page = Later.Hold(new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true });

        private GameData data;

        public SetupTab() : base("Setup")
        {
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var checks = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false });
            shortFreeze.Margin = new Padding(24, 3, 3, 3);
            checks.Controls.Add(shortStun);
            checks.Controls.Add(shortFreeze);
            Health.Dock = Damage.Dock = DockStyle.Fill;
            page.Controls.Add(Group("Difficulty", LevelRow(), Health, Damage, checks));

            throwables.Checked = vests.Checked = places.Checked = true;
            var parts = Later.Hold(new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, Margin = Padding.Empty });
            for (int i = 0; i < 3; i++) parts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            parts.Controls.Add(Group("Monsters",
                Rows(Row("Swapped", share, "%", "How many of the ordinary monsters may change. Bosses never do."),
                    Row("Strength", strength, "0-100", "0 = weaker, 30 = like the original, 100 = much stronger."),
                    Row("Reinforcements", arrivals, "0-100",
                        "0 = none, 30 = small groups in 5 of 10 battles, 50 = bigger, stronger ones in 8 of 10, 100 = in all, often two groups.")),
                bosses, Buttons(RollMonsters, BattleRandomizer.Clear), monsterState));
            parts.Controls.Add(Group("Loot", throwables, vests, places, healing, scarce, Buttons(RollLoot, LootRandomizer.Clear), lootState));
            parts.Controls.Add(Group("Immunities and armor",
                Rows(Row("Immune to distraction", distraction, "%", "Of all monsters. Human soldiers always are, unless this is 0."),
                    Row("Immunities lost", lose, "%", "The chance for each original immunity."),
                    Row("Extra immunities", extra, "each", "Per monster, on average."),
                    Row("Armor changed", armor, "%", "One class up or down.")),
                Buttons(RollImmunities, ImmunityRandomizer.Clear), immunityState));
            page.Controls.Add(parts);

            var run = new Button { Text = "New run", AutoSize = true, Font = Zoom.Font(11f, FontStyle.Bold), Padding = new Padding(12, 2, 12, 2) };
            run.Click += (s, e) => Run(new Random().Next(1, 100000));
            Tips.SetToolTip(run, "Randomises monsters, loot, immunities and armor together.");
            var use = new Button { Text = "Use seed", AutoSize = true, Enabled = false, Margin = new Padding(3, 8, 3, 3) };
            use.Click += (s, e) => Run(int.Parse(seed.Text));
            Tips.SetToolTip(use, "The same seed and options give the same run.");
            int number;
            seed.TextChanged += (s, e) => use.Enabled = int.TryParse(seed.Text, out number) && number > 0;
            var bar = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(3, 8, 3, 3) });
            bar.Controls.Add(run);
            bar.Controls.Add(new Label { Text = "Seed", AutoSize = true, Margin = new Padding(18, 13, 0, 3) });
            bar.Controls.Add(seed);
            bar.Controls.Add(use);
            page.Controls.Add(bar);
            page.Controls.Add(new Label { Height = 0, Margin = Padding.Empty });     // takes the space that is left
            Controls.Add(page);
            Controls.Add(Game);
            Controls.Add(banner);

            Health.Changed += ShowLevel;
            Damage.Changed += ShowLevel;
            foreach (CheckBox box in new[] { shortStun, shortFreeze, bosses, healing }) box.CheckedChanged += (s, e) => ShowLevel();
            foreach (NumericUpDown box in new[] { share, strength, arrivals, distraction, lose, extra, armor }) box.ValueChanged += (s, e) => ShowLevel();
            Choose(Difficulty.Usual);
            level.Scroll += (s, e) => Choose(level.Value);      // by the player only
        }

        // Without a game there is only one to choose.
        public bool Ready { set { page.Enabled = value; } }

        // The banner gets the room that is left. In a small window there is none.
        protected override void OnLayout(LayoutEventArgs e)
        {
            if (page != null && IsHandleCreated)
            {
                float scale = Font.Height / 15f;
                int room = DisplayRectangle.Height - Game.Height - page.GetPreferredSize(new Size(DisplayRectangle.Width, 0)).Height;
                banner.Height = Math.Max(1, Math.Min((int)(110 * scale), room));
                banner.Visible = room >= 40 * scale;
            }
            base.OnLayout(e);
        }

        private Control LevelRow()
        {
            var row = Later.Hold(new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 });
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            level.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Tips.SetToolTip(level, "Sets the values below.");
            row.Controls.Add(new Label
            {
                Text = "Preset", AutoSize = true, MinimumSize = new Size(105, 0), Anchor = AnchorStyles.Left, Font = Zoom.Font(9f, FontStyle.Bold)
            }, 0, 0);
            row.Controls.Add(level, 1, 0);
            row.Controls.Add(levelName, 2, 0);
            // As wide for both, so the slider keeps its size
            var side = Later.Hold(new Panel { Size = new Size(125, 30), Anchor = AnchorStyles.Left, Margin = Padding.Empty });
            levelHint.Location = new Point(3, 8);
            unlock.Location = new Point(3, 1);
            side.Controls.Add(levelHint);
            side.Controls.Add(unlock);
            row.Controls.Add(side, 3, 0);
            Tips.SetToolTip(unlock, "Moving the slider replaces your own values.");
            unlock.Click += (s, e) => { Lock(false); level.Focus(); };
            level.Leave += (s, e) => ShowLevel();       // not moved after all
            return row;
        }

        private void Choose(int index)
        {
            Difficulty d = Difficulty.All[index];
            choosing = true;
            Health.SetValue(d.Percent, Difficulty.Rounding);
            Damage.SetValue(d.Percent, Difficulty.Rounding);
            shortStun.Checked = d.ShortStun;
            shortFreeze.Checked = d.ShortFreeze;
            share.Value = Difficulty.Swapped;
            strength.Value = d.Strength;
            arrivals.Value = d.Reinforcements;
            bosses.Checked = d.Bosses;
            healing.Checked = d.Healing;
            distraction.Value = d.Distraction;
            lose.Value = d.Lose;
            extra.Value = d.Extra;
            armor.Value = d.Armor;
            choosing = false;
            ShowLevel();
            if (LevelChosen != null) LevelChosen();
        }

        private bool Matches(Difficulty d)
        {
            return Health.Percent == d.Percent && Damage.Percent == d.Percent && Health.Step == Difficulty.Rounding && Damage.Step == Difficulty.Rounding
                && shortStun.Checked == d.ShortStun && shortFreeze.Checked == d.ShortFreeze
                && share.Value == Difficulty.Swapped && strength.Value == d.Strength && arrivals.Value == d.Reinforcements
                && bosses.Checked == d.Bosses && healing.Checked == d.Healing
                && distraction.Value == d.Distraction && lose.Value == d.Lose && extra.Value == d.Extra && armor.Value == d.Armor;
        }

        // Other values than those of a step show as "Custom", next to the closest one.
        private void ShowLevel()
        {
            if (choosing) return;
            int found = Array.FindIndex(Difficulty.All, Matches);
            level.Value = found >= 0 ? found : Difficulty.Nearest(Health.Percent);
            levelName.Text = found >= 0 ? Difficulty.All[found].Name : "Custom";
            Lock(found < 0);
        }

        // The slider would overwrite the player's own values, so it does not move by accident while there are any.
        private void Lock(bool locked)
        {
            level.Enabled = !locked;
            unlock.Visible = locked;
            levelHint.Visible = !locked;
        }

        // The options for the next run, as they are stored in a profile
        private Control[] Options
        {
            // The box for fixed places counts three times: it used to be three, and older files still have them.
            get
            {
                return new Control[]
                {
                    share, strength, arrivals, bosses, healing, distraction, lose, extra, armor, throwables, places, places, vests, places, scarce
                };
            }
        }

        private void SetOptions(int[] values)
        {
            Control[] options = Options;
            scarce.Checked = false;     // older files do not have it
            for (int i = 0; i < Math.Min(options.Length, values.Length); i++)
            {
                var box = options[i] as CheckBox;
                var number = options[i] as NumericUpDown;
                if (box != null) box.Checked = values[i] != 0;
                else number.Value = Math.Max(number.Minimum, Math.Min(number.Maximum, values[i]));
            }
        }

        private void Run(int number)
        {
            Change(profile =>
            {
                RollMonsters(profile, new Random(number));
                RollLoot(profile, new Random(number));      // after the monsters: it has bullets for all of them
                RollImmunities(profile, new Random(number));
                profile.Seed = number;
            });
        }

        public void RollMonsters(Profile profile, Random random)
        {
            new BattleRandomizer
            {
                Share = (int)share.Value,
                Strength = (int)strength.Value,
                Arrivals = (int)arrivals.Value,
                Bosses = bosses.Checked
            }.Run(data, profile, random);
        }

        public void RollLoot(Profile profile, Random random)
        {
            new LootRandomizer
            {
                Throwables = throwables.Checked,
                Armor = vests.Checked,
                FixedPlaces = places.Checked,
                Healing = healing.Checked,
                ScarceAmmo = scarce.Checked
            }.Run(data, profile, random);
        }

        private void RollImmunities(Profile profile, Random random)
        {
            new ImmunityRandomizer
            {
                DistractionChance = (int)distraction.Value,
                LoseChance = (int)lose.Value,
                Extra = (int)extra.Value,
                ArmorChance = (int)armor.Value
            }.Run(data, profile, random);
        }

        public override void LoadData(GameData gameData, Profile profile)
        {
            data = gameData;
            banner.Use(data.Pictures);
            choosing = true;
            Health.SetValue(profile.HealthPercent, profile.HealthStep);
            Damage.SetValue(profile.DamagePercent, profile.DamageStep);
            shortStun.Checked = profile.ShortStun;
            shortFreeze.Checked = profile.ShortFreeze;
            if (profile.Options != null) SetOptions(profile.Options);
            choosing = false;
            ShowLevel();
            seed.Text = profile.Seed == 0 ? "" : profile.Seed.ToString();

            Show(monsterState, profile.Monsters.Count + profile.Arrivals.Count + profile.Reinforcements.Count > 0);
            Show(lootState, profile.Loot.Count + profile.ExtraLoot.Count + profile.MoreLoot.Count > 0);
            Show(immunityState, Array.Exists(Immunities.Table, m => profile.Values.ContainsKey(Profile.Key(m.File, "armor"))
                || Array.Exists(Immunities.Keys, k => profile.Values.ContainsKey(Profile.Key(m.File, k)))));
        }

        public override void LookLike(TrainerTab old) { seed.Text = ((SetupTab)old).seed.Text; }

        public override void Store(Profile profile)
        {
            profile.HealthPercent = Health.Percent;
            profile.HealthStep = Health.Step;
            profile.DamagePercent = Damage.Percent;
            profile.DamageStep = Damage.Step;
            profile.ShortStun = shortStun.Checked;
            profile.ShortFreeze = shortFreeze.Checked;
            profile.Options = Array.ConvertAll(Options, c =>
            {
                var box = c as CheckBox;
                return box != null ? (box.Checked ? 1 : 0) : (int)((NumericUpDown)c).Value;
            });
        }

        private static void Show(Label state, bool changed)
        {
            state.Text = changed ? "Now: changed" : "Now: original";
            state.ForeColor = changed ? Theme.Good : Theme.Faint;
        }

        private static Label State()
        {
            return new Label { AutoSize = true, Margin = new Padding(3, 4, 3, 3) };
        }

        private static CheckBox Check(string text, string tip)
        {
            var box = new CheckBox { Text = text, AutoSize = true };
            Tips.SetToolTip(box, tip);
            return box;
        }

        private static NumericUpDown Number(int max, int step, int value)
        {
            return new NumericUpDown { Minimum = 0, Maximum = max, Increment = step, Value = value, Width = 50 };
        }

        private static GroupBox Group(string title, params Control[] content)
        {
            var inner = Later.Hold(new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 });
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (Control c in content) inner.Controls.Add(c);
            inner.Controls.Add(new Label { Height = 0, Margin = Padding.Empty });   // so the last row does not stretch the others
            var box = Later.Hold(new GroupBox { Text = title, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(6) });
            box.Controls.Add(inner);
            return box;
        }

        private static TableLayoutPanel Rows(params Control[][] rows)
        {
            var table = Later.Hold(new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Margin = Padding.Empty });
            foreach (Control[] row in rows) table.Controls.AddRange(row);
            return table;
        }

        private static Control[] Row(string label, Control editor, string unit, string tip)
        {
            var row = new[]
            {
                new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, editor,
                new Label { Text = unit, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Faint }
            };
            foreach (Control c in row) Tips.SetToolTip(c, tip);
            return row;
        }
    }
}
