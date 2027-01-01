using System.Collections.Generic;

namespace Gorky17Trainer
{
    internal sealed class WeaponsTab : TrainerTab
    {
        private readonly OverrideGrid grid;
        private GameData data;

        public WeaponsTab() : base("Weapons")
        {
            var columns = new List<GridColumn>
            {
                new GridColumn { Header = "Ammunition", Kind = CellKind.Text, Width = 132, Image = (e, room) => WeaponInfo.SupplyPicture(data, e, room),
                    Words = e => WeaponInfo.Supply(data, e), Tip = e => WeaponInfo.SupplyNote(data, e) },
                new GridColumn { Header = "Type", Kind = CellKind.Text, Width = 92, Marks = WeaponInfo.KindIcon, Words = WeaponInfo.KindName, Tip = WeaponInfo.KindNote },
                Stat(WeaponFeature.Damage),
                new GridColumn { Header = "Effects", Kind = CellKind.Marks, Width = 68, Marks = WeaponInfo.Icons, Words = WeaponInfo.Words, Tip = WeaponInfo.Note },
                new GridColumn { Header = "Can miss", Kind = CellKind.Marks, Width = 46, Marks = WeaponInfo.MissIcon, Words = WeaponInfo.MissWord, Tip = WeaponInfo.MissNote },
                new GridColumn { Header = "Ignites", Kind = CellKind.Marks, Width = 54, Marks = WeaponInfo.IgniteIcon, Words = WeaponInfo.IgniteWord, Tip = WeaponInfo.IgniteNote },
                Stat(WeaponFeature.Recharge)
            };
            foreach (WeaponStat s in WeaponFeature.StatList)
                if (!columns.Exists(c => c.Key == s.Key)) columns.Add(Stat(s.Key));
            grid = new OverrideGrid(columns.ToArray()) { PictureRoom = new System.Drawing.Size(64, 32), NameWidth = 145 };
            Controls.Add(grid.WithToolbar("Yellow = changed. Recharge 3 = every third turn."));
        }

        private static GridColumn Stat(string key)
        {
            WeaponStat s = System.Array.Find(WeaponFeature.StatList, x => x.Key == key);
            return new GridColumn { Key = key, Header = s.Label, CanAdd = s.CanAdd, Min = s.Min, Max = s.Max, Width = 64,
                Icons = key == WeaponFeature.Recharge ? new[] { Pictogram.Recharging } : null };
        }

        public override void LoadData(GameData data, Profile profile)
        {
            this.data = data;
            grid.UseIcons(data.Pictures);
            grid.Picture = (e, room) => ItemNotes.Picture(data, e.Script, room);
            grid.Note = e => ItemNotes.Wrap(data.Texts.Of(e.Script));
            grid.Load(WeaponFeature.Weapons(data), profile.Values);
        }

        public override void LookLike(TrainerTab old) { ScrollLike(grid, ((WeaponsTab)old).grid); }

        public override void Store(Profile profile)
        {
            grid.Store(profile.Values);
        }
    }
}
