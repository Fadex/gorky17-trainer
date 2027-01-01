namespace Gorky17Trainer
{
    internal sealed class WeaponsTab : TrainerTab
    {
        private readonly OverrideGrid grid;

        public WeaponsTab() : base("Weapons")
        {
            var columns = new GridColumn[WeaponFeature.StatList.Length];
            for (int i = 0; i < columns.Length; i++)
            {
                WeaponStat s = WeaponFeature.StatList[i];
                columns[i] = new GridColumn { Key = s.Key, Header = s.Label, CanAdd = s.CanAdd, Min = s.Min, Max = s.Max, Width = 66 };
            }
            grid = new OverrideGrid(columns) { PictureRoom = new System.Drawing.Size(64, 32), NameWidth = 145 };
            Controls.Add(grid.WithToolbar("Yellow = changed. Recharge 3 = every third turn."));
        }

        public override void LoadData(GameData data, Profile profile)
        {
            grid.Picture = (e, room) => ItemNotes.Picture(data, e.Script, room);
            grid.Note = e => ItemNotes.Wrap(data.Texts.Of(e.Script));
            grid.Load(WeaponFeature.Weapons(data), profile.Values);
        }

        public override void Store(Profile profile)
        {
            grid.Store(profile.Values);
        }
    }
}
