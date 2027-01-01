using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Statistics and starting inventory of one character at a time.
    internal sealed class AlliesTab : TrainerTab
    {
        private readonly PartyBar party = new PartyBar { Dock = DockStyle.Top };
        private readonly Label note = new Label();
        private readonly NumericUpDown[] stats = new NumericUpDown[AllyFeature.StatList.Length];
        private readonly Label[] originals = new Label[AllyFeature.StatList.Length];
        private readonly Label[] names = new Label[AllyFeature.StatList.Length];
        private readonly TableLayoutPanel gear = Later.Hold(new TableLayoutPanel());
        private readonly ItemTiles bag = new ItemTiles(true) { EmptyText = "Nothing. Pick something below." }, shelf = new ItemTiles(false) { Grouped = true };
        private readonly RadioButton[] shelves = new RadioButton[ItemType.Shelves.Length];
        private readonly Button copy = new Button { AutoSize = true };
        private readonly Button skills = new Button { AutoSize = true, Text = "Weapon skills..." };
        private readonly ToolTip tips = new ToolTip();

        private List<Ally> allies = new List<Ally>();
        private List<ItemType> items = new List<ItemType>(), skilled = new List<ItemType>();
        private Profile edits = new Profile();     // only the Stats, Items and Skills dictionaries are used
        private Sprites pictures;
        private GameData game;
        private Dictionary<string, int> values = new Dictionary<string, int>();     // of weapons and items, from the other tabs
        private bool loading;

        public AlliesTab() : base("Allies")
        {
            party.Chosen += ShowAlly;

            var statPanel = Later.Hold(new TableLayoutPanel { Dock = DockStyle.Left, AutoSize = true, ColumnCount = 3, Padding = new Padding(0, 8, 8, 0) });
            statPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));     // same width for every ally
            var title = Heading("Statistics");
            title.Margin = new Padding(3, 5, 3, 5);
            statPanel.Controls.Add(title, 0, 0);
            statPanel.SetColumnSpan(title, 3);
            for (int i = 0; i < stats.Length; i++)
            {
                StatInfo info = AllyFeature.StatList[i];
                stats[i] = new NumericUpDown { Minimum = 0, Maximum = 9999, Width = 56 };
                originals[i] = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Faint };
                int index = i;
                stats[i].ValueChanged += (s, e) => StatChanged(index);
                names[i] = new Label { Text = info.Label, AutoSize = true, Anchor = AnchorStyles.Left };
                statPanel.Controls.Add(names[i], 0, i + 1);
                statPanel.Controls.Add(stats[i], 1, i + 1);
                statPanel.Controls.Add(originals[i], 2, i + 1);
            }
            var under = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty });
            under.Controls.Add(Button("Original", ResetStats, "Put these statistics back."));
            skills.Click += (s, e) => EditSkills();
            tips.SetToolTip(skills, "How well this hero handles each weapon at the start.");
            under.Controls.Add(skills);
            statPanel.Controls.Add(under, 0, stats.Length + 1);
            statPanel.SetColumnSpan(under, 3);
            note.AutoSize = true;
            note.MaximumSize = new Size(220, 0);
            note.Margin = new Padding(3, 8, 3, 3);
            statPanel.Controls.Add(note, 0, stats.Length + 2);
            statPanel.SetColumnSpan(note, 3);

            var top = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) });
            Label carries = Heading("Bag");
            carries.Anchor = AnchorStyles.Left;
            top.Controls.Add(carries);
            top.Controls.Add(Button("Original", ResetItems, "Put this bag back."));
            top.Controls.Add(Button("Empty", EmptyBag, "Start with nothing."));
            copy.Click += (s, e) => CopyBag();
            tips.SetToolTip(copy, "Sullivan, Ovitz and Trantigne all start with these items.");
            top.Controls.Add(copy);

            var choice = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty });
            Label add = Heading("Add");
            add.Anchor = AnchorStyles.Left;
            choice.Controls.Add(add);
            for (int i = 0; i < shelves.Length; i++)
            {
                shelves[i] = new RadioButton { Text = ItemType.Shelves[i], Appearance = Appearance.Button, AutoSize = true, Checked = i == 0 };
                shelves[i].CheckedChanged += (s, e) => { if (((RadioButton)s).Checked) ShowShelf(); };
                choice.Controls.Add(shelves[i]);
            }

            bag.Dock = shelf.Dock = DockStyle.Fill;
            bag.Margin = shelf.Margin = new Padding(3);
            tips.SetToolTip(shelves[0], "A gun comes with some ammunition.");
            foreach (ItemTiles tiles in new[] { bag, shelf })
            {
                tiles.Step += StepItem;
                tiles.CountTyped += SetItem;
                tiles.Note = Describe;
            }

            gear.Dock = DockStyle.Fill;
            gear.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            gear.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            gear.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
            gear.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            gear.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
            gear.Controls.Add(top, 0, 0);
            gear.Controls.Add(bag, 0, 1);
            gear.Controls.Add(choice, 0, 2);
            gear.Controls.Add(shelf, 0, 3);

            // docking order: last added is docked first
            Controls.Add(gear);
            Controls.Add(statPanel);
            Controls.Add(party);
        }

        private static Label Heading(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Zoom.Font(9f, FontStyle.Bold) };
        }

        private Button Button(string text, Action action, string tip)
        {
            var button = new Button { Text = text, AutoSize = true };
            button.Click += (s, e) => action();
            tips.SetToolTip(button, tip);
            return button;
        }

        private Ally Selected
        {
            get { return party.Selected < 0 || party.Selected >= allies.Count ? null : allies[party.Selected]; }
        }

        public override void LoadData(GameData data, Profile profile)
        {
            bag.EndEdit(false);
            edits = new Profile();
            allies = AllyFeature.Allies(data);
            // Older profiles may hold settings for characters no longer listed.
            foreach (var p in profile.Stats)
                if (allies.Exists(a => a.Stats.ContainsKey(p.Key.Split('|')[1]) && Owns(a, p.Key))) edits.Stats[p.Key] = p.Value;
            foreach (var p in profile.Items)
                if (allies.Exists(a => Owns(a, p.Key))) edits.Items[p.Key] = p.Value;
            foreach (var p in profile.Skills)
                if (allies.Exists(a => a.HasInventory && Owns(a, p.Key))) edits.Skills[p.Key] = p.Value;
            items = AllyFeature.Grouped(AllyFeature.Catalogue(data));
            skilled = AllyFeature.Skilled(data, items);
            game = data;
            values = profile.Values;
            pictures = data.Pictures;
            List<Ally> things = allies.FindAll(a => Portrait(a) == null);       // such as the monitors
            if (things.Count < allies.Count)
            {
                allies.RemoveAll(things.Contains);
                allies.AddRange(things);
            }

            int last = party.Selected;
            party.Clear(Texture);
            foreach (Ally a in allies) party.Add(a.Name, Portrait(a));
            ShowShelf();
            party.Selected = last >= 0 && last < allies.Count ? last : allies.Count > 0 ? 0 : -1;
        }

        // The other tabs may have changed what weapons and items do.
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && game != null && Current != null) values = Current().Values;
        }

        private Bitmap Portrait(Ally ally) { return pictures.Icon(ally.Id.Substring(0, ally.Id.Length - 4), 0); }

        // The empty bag of the game's inventory
        private Bitmap Texture { get { return pictures.Get("inventory.spr", 9); } }

        private static bool Owns(Ally ally, string key)
        {
            return key.Split('|')[0].Equals(ally.Id, StringComparison.OrdinalIgnoreCase);
        }

        public override void LookLike(TrainerTab old)
        {
            var other = (AlliesTab)old;
            for (int i = 0; i < shelves.Length; i++) if (other.shelves[i].Checked) shelves[i].Checked = true;
            if (other.party.Selected < allies.Count) party.Selected = other.party.Selected;
        }

        public override void Store(Profile profile)
        {
            bag.EndEdit(true);
            foreach (var p in edits.Stats) profile.Stats[p.Key] = p.Value;
            foreach (var p in edits.Items) profile.Items[p.Key] = p.Value;
            foreach (var p in edits.Skills) profile.Skills[p.Key] = p.Value;
        }

        private void ShowAlly()
        {
            Ally ally = Selected;
            if (ally == null) return;
            loading = true;
            for (int i = 0; i < stats.Length; i++)
            {
                StatInfo info = AllyFeature.StatList[i];
                int original, value;
                bool has = ally.Stats.TryGetValue(info.Key, out original);
                if (!edits.Stats.TryGetValue(Profile.Key(ally.Id, info.Key), out value)) value = original;
                // widen the limits if the game itself goes beyond them
                stats[i].Minimum = 0;
                stats[i].Maximum = Math.Max(info.Max, Math.Max(original, value));
                stats[i].Value = Math.Max(0, value);
                stats[i].Minimum = has ? Math.Min(info.Min, original) : 0;
                stats[i].Enabled = has;
                names[i].Visible = stats[i].Visible = originals[i].Visible = has;
                originals[i].Text = "was " + original;
            }
            loading = false;

            gear.Visible = skills.Visible = ally.HasInventory;
            copy.Visible = ally.Starter;
            copy.Text = "Copy to the other two";
            note.Text = ally.Starter ? "Needs a new game. Choose the bags before you randomise the loot, as it follows them."
                : "Apply before they first appear.";
            ShowBag();
        }

        private void ShowBag()
        {
            Ally ally = Selected;
            bag.Clear(Texture);
            if (ally != null)
                foreach (ItemType item in items)
                {
                    int count = Count(ally, item);
                    if (count > 0) bag.Add(item, Picture(item), count, Most(ally, item));
                }
            bag.Ready();
        }

        private void ShowShelf()
        {
            if (pictures == null) return;
            int shown = Array.FindIndex(shelves, s => s.Checked);
            shelf.Clear(Texture);
            foreach (ItemType item in items)
                if (item.Obtainable && item.Shelf == shown && item.Picture != "") shelf.Add(item, Picture(item), 0, 0);
            shelf.Ready();
        }

        private string Describe(ItemType item) { return ItemNotes.Of(game, item.Script, values); }

        private Bitmap Picture(ItemType item) { return pictures.Icon(item.Picture, 0); }

        private static int Original(Ally ally, ItemType item)
        {
            int count;
            ally.Items.TryGetValue(item.Class, out count);
            return count;
        }

        private int Count(Ally ally, ItemType item)
        {
            int count;
            return edits.Items.TryGetValue(Profile.Key(ally.Id, item.Class), out count) ? count : Original(ally, item);
        }

        // An item already owned more often stays allowed.
        private static int Most(Ally ally, ItemType item) { return Math.Max(item.Max, Original(ally, item)); }

        private void Set(Ally ally, ItemType item, int count)
        {
            count = Math.Max(0, Math.Min(Most(ally, item), count));
            Record(edits.Items, Profile.Key(ally.Id, item.Class), count, Original(ally, item));
        }

        private void StepItem(ItemType item, int steps) { SetItem(item, Selected == null ? 0 : Count(Selected, item) + steps * item.Step); }

        // A gun brings some ammunition along, and takes it away again when it goes.
        private void SetItem(ItemType item, int count)
        {
            Ally ally = Selected;
            if (ally == null) return;
            bool had = Count(ally, item) > 0;
            Set(ally, item, count);
            ItemType ammo = item.Ammo == null ? null : items.Find(i => i.Class.Equals(item.Ammo, StringComparison.OrdinalIgnoreCase));
            if (ammo != null && count <= 0) Set(ally, ammo, 0);
            else if (ammo != null && !had && Count(ally, ammo) == 0) Set(ally, ammo, ammo.Supply);
            ShowBag();
        }

        private void StatChanged(int i)
        {
            Ally ally = Selected;
            if (loading || ally == null || !stats[i].Enabled) return;
            string key = AllyFeature.StatList[i].Key;
            Record(edits.Stats, Profile.Key(ally.Id, key), (int)stats[i].Value, ally.Stats[key]);
        }

        private static void Record(Dictionary<string, int> target, string key, int value, int original)
        {
            if (value == original) target.Remove(key);
            else target[key] = value;
        }

        private void EditSkills()
        {
            Ally ally = Selected;
            if (ally == null) return;
            var original = new Dictionary<string, int>();
            var levels = new Dictionary<string, int>();
            foreach (ItemType weapon in skilled)
            {
                int level;
                if (!ally.Skills.TryGetValue(weapon.Skill, out level)) level = 1;
                original[weapon.Skill] = level;
                if (edits.Skills.TryGetValue(Profile.Key(ally.Id, weapon.Skill), out level)) levels[weapon.Skill] = level;
                else levels[weapon.Skill] = original[weapon.Skill];
            }
            using (var window = new SkillsWindow(ally.Name, skilled, Picture, Texture, original, levels, Describe))
            {
                if (window.ShowDialog(this) != DialogResult.OK) return;
                foreach (ItemType weapon in skilled)
                    Record(edits.Skills, Profile.Key(ally.Id, weapon.Skill), window.Levels[weapon.Skill], original[weapon.Skill]);
            }
        }

        private void ResetStats()
        {
            if (Selected == null) return;
            foreach (StatInfo info in AllyFeature.StatList) edits.Stats.Remove(Profile.Key(Selected.Id, info.Key));
            ShowAlly();
        }

        private void ResetItems()
        {
            if (Selected == null) return;
            foreach (ItemType item in items) edits.Items.Remove(Profile.Key(Selected.Id, item.Class));
            ShowBag();
        }

        private void EmptyBag()
        {
            if (Selected == null) return;
            foreach (ItemType item in items) Set(Selected, item, 0);
            ShowBag();
        }

        private void CopyBag()
        {
            if (Selected == null) return;
            foreach (Ally other in allies)
                if (other.Starter && other != Selected)
                    foreach (ItemType item in items) Set(other, item, Count(Selected, item));
        }
    }
}
