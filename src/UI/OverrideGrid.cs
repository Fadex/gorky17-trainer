using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal enum CellKind { Original, Number, Flag, Choice, Marks, Text }

    internal sealed class GridColumn
    {
        public string Key, Header;
        public CellKind Kind = CellKind.Number;
        public string[] Choices;            // for Choice: value = position in this list
        public Func<int, int> Baseline;     // value used without an override (default: the original)
        public bool CanAdd = true;          // editable even if the script does not set it
        public string Missing, MissingNote; // shown if it cannot be set, and for the mouse over that
        public int Width = 70;
        public int Min = 0, Max = 9999;
        public int[] Icons;                 // see Pictogram: one for the header of a Flag, one per choice for a Choice, one before a Number; -1 = none
        public bool Part;                   // belongs to a part of the row's entity, such as one of an enemy's attacks
        public Func<Entity, int[]> Marks;   // for Marks: the icons, and the same in words. For Text: one icon before the words, if any
        public Func<Entity, Size, Bitmap> Image;    // for Text: a picture before the words instead
        public bool Fill;                   // takes the rest of the room
        public Func<Entity, string> Words, Tip;
    }

    // One row per enemy/attack/weapon, one column per value. Edited cells are stored as
    // overrides and highlighted; emptying a number cell goes back to the default.
    internal sealed class OverrideGrid : DataGridView
    {
        // An entity has as many lines as it has parts, at least one. Its own values are on the first.
        private sealed class Line
        {
            public Entity Main, Part;
            public int Top, Count;      // the first line of the same entity, and how many it has
        }

        private readonly List<Line> lines = new List<Line>();
        private GridColumn[] columns;
        private readonly Dictionary<string, int> overrides = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool filling;

        public Func<Entity, string> Note;       // for the mouse over a name
        public Func<Entity, Size, Bitmap> Picture;      // left of the name
        public Size PictureRoom = new Size(40, 36);     // its height is that of the rows
        public int NameWidth = 120, PlainRow = 22, NextLine = 25;      // next to a picture; without pictures; further parts
        private Sprites sprites;                // for the icons, null without
        private const int IconSize = 16, ImageWidth = 34;
        private readonly float scale;
        private int nameWidth = 140;

        public OverrideGrid(params GridColumn[] definitions)
        {
            columns = definitions;
            scale = Zoom.Scale();
            DoubleBuffered = true;      // ten times faster: otherwise every cell goes to the screen in several steps
            Dock = DockStyle.Fill;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            BackgroundColor = Theme.Paper;
            EditMode = DataGridViewEditMode.EditOnEnter;
            SelectionMode = DataGridViewSelectionMode.CellSelect;
            ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            VerticalScrollBar.VisibleChanged += (s, e) => { if (Visible) Spread(); };

            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", Width = Px(140), ReadOnly = true, Frozen = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (GridColumn c in columns)
            {
                DataGridViewColumn column;
                if (c.Kind == CellKind.Flag) column = new DataGridViewCheckBoxColumn();
                else if (c.Kind == CellKind.Choice)
                {
                    var combo = new DataGridViewComboBoxColumn { FlatStyle = FlatStyle.Flat, CellTemplate = new TallListCell { FlatStyle = FlatStyle.Flat } };
                    combo.Items.AddRange(c.Choices);
                    column = combo;
                }
                else column = new DataGridViewTextBoxColumn { CellTemplate = new TallTextCell() };
                column.SortMode = DataGridViewColumnSortMode.NotSortable;
                column.HeaderText = c.Header;
                column.Width = Px(c.Width);
                column.ReadOnly = c.Kind == CellKind.Original || c.Kind == CellKind.Marks || c.Kind == CellKind.Text;
                column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                if (c.Kind == CellKind.Text)
                {
                    column.HeaderCell.Style.Alignment = column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                    column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                }
                else if (c.Kind != CellKind.Choice) column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                if (c.Fill)
                {
                    column.MinimumWidth = Px(c.Width);
                    column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                }
                Columns.Add(column);
            }
        }

        // Leaves room for the icons, if the user's copy of the game has them. To be called before Load.
        public void UseIcons(Sprites pictures)
        {
            sprites = pictures.Get(EnemyFeature.Icons, 2) == null ? null : pictures;
            for (int i = 0; i < columns.Length; i++)
            {
                GridColumn c = columns[i];
                DataGridViewCellStyle cells = Columns[i + 1].DefaultCellStyle, header = Columns[i + 1].HeaderCell.Style;
                bool used = sprites != null && c.Icons != null;
                if (c.Kind == CellKind.Text && c.Marks != null) cells.Padding = new Padding(sprites != null ? Px(IconSize + 8) : 0, 0, 0, 0);
                if (c.Image != null) cells.Padding = new Padding(sprites != null ? Px(ImageWidth + 6) : 0, 0, 0, 0);
                if (c.Kind == CellKind.Choice) cells.Padding = new Padding(used ? Px(IconSize + 4) : 0, 0, 0, 0);
                if (c.Kind != CellKind.Flag) continue;
                header.Padding = new Padding(0, used ? Px(IconSize + 2) : 0, 0, 0);
            }
        }

        // The columns share all the room there is.
        private void Spread()
        {
            if (columns == null || Columns.Count <= columns.Length) return;
            int all = Px(nameWidth);
            foreach (GridColumn c in columns) all += Px(c.Width);
            int room = ClientSize.Width - 3 - (!Visible || VerticalScrollBar.Visible ? VerticalScrollBar.Width : 0);
            float wider = Array.Exists(columns, c => c.Fill) ? 1 : Math.Max(1, (float)room / all);
            for (int i = 0; i < Columns.Count; i++)
            {
                int width = (int)(Px(i == 0 ? nameWidth : columns[i - 1].Width) * wider);
                if (i > 0 && columns[i - 1].Fill) continue;
                if (Columns[i].Width != width) Columns[i].Width = width;
            }
        }

        // What its columns need more than there is
        public bool TooNarrow { get { return Columns.GetColumnsWidth(DataGridViewElementStates.Visible) > ClientSize.Width - 2; } }

        // All rows this high, in pixels
        public void SetRows(int height)
        {
            foreach (DataGridViewRow row in Rows) if (row.Height != height) row.Height = height;
        }

        // A table that was filled before it had its window selects its first cell by itself.
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            BeginInvoke((Action)(() => { if (!ContainsFocus) CurrentCell = null; }));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Spread();
        }

        private int Px(int n) { return (int)Math.Round(n * scale); }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            if (e.Handled || e.ColumnIndex < 0) return;
            if (e.RowIndex >= 0 && e.RowIndex < lines.Count && lit.Contains(lines[e.RowIndex].Top)) e.CellStyle.BackColor = Theme.Lit(e.CellStyle.BackColor);
            Bitmap picture = null;
            Rectangle r = e.CellBounds, room = Rectangle.Empty;
            GridColumn c = e.ColumnIndex == 0 ? null : columns[e.ColumnIndex - 1];
            int size = Px(IconSize);
            if (Merged(e.RowIndex, c))
            {
                PaintMerged(e, c);
                return;
            }
            if (c != null && c.Kind == CellKind.Marks)
            {
                if (e.RowIndex < 0 || sprites == null || Of(e.RowIndex, c) == null) return;
                e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
                int[] marks = c.Marks(Of(e.RowIndex, c));
                int x = r.X + (r.Width - marks.Length * size - (marks.Length - 1) * Px(3)) / 2;
                foreach (int number in marks)
                {
                    Bitmap icon = Pictogram.Get(sprites, number);
                    if (icon != null) e.Graphics.DrawImage(icon, x, r.Y + (r.Height - size) / 2, size, size);
                    x += size + Px(3);
                }
                e.Handled = true;
                return;
            }
            if (c == null)
            {
                if (e.RowIndex >= 0 && Picture != null)
                {
                    room = new Rectangle(r.X + Px(2), r.Y + 1, Px(PictureRoom.Width), r.Height - 3);
                    picture = Picture(lines[e.RowIndex].Main, room.Size);
                }
            }
            else if (sprites != null && c.Image != null)
            {
                room = new Rectangle(r.X + Px(3), r.Y + 1, Px(ImageWidth), r.Height - 3);
                if (e.RowIndex >= 0) picture = c.Image(Of(e.RowIndex, c), room.Size);
            }
            else if (sprites != null && c.Kind == CellKind.Text && c.Marks != null)
            {
                int[] marks = e.RowIndex < 0 ? new int[0] : c.Marks(Of(e.RowIndex, c));
                if (marks.Length > 0) picture = Pictogram.Get(sprites, marks[0]);
                room = new Rectangle(r.X + Px(5), r.Y, size, r.Height);
            }
            else if (sprites != null && c.Icons != null)
            {
                int frame = -1;
                if (e.RowIndex < 0)
                {
                    if (c.Kind == CellKind.Flag) frame = c.Icons[0];
                    room = new Rectangle(r.X, r.Y + Px(3), r.Width, size);
                }
                else if (c.Kind == CellKind.Choice)
                {
                    int i = Array.IndexOf(c.Choices, Convert.ToString(e.FormattedValue));
                    if (i >= 0 && i < c.Icons.Length) frame = c.Icons[i];
                    room = new Rectangle(r.X + Px(3), r.Y, size, r.Height);
                }
                else if (c.Kind == CellKind.Number && Convert.ToString(e.FormattedValue) != "")
                {
                    frame = c.Icons[0];
                    room = new Rectangle(r.X + r.Width / 2 - Px(10) - size, r.Y, size, r.Height);
                }
                if (frame >= 0) picture = Pictogram.Get(sprites, frame);
            }
            bool mark = c != null && c.Kind == CellKind.Flag && e.RowIndex >= 0 && e.FormattedValue is bool;
            bool list = c != null && c.Kind == CellKind.Choice && e.RowIndex >= 0;
            if (picture == null && !mark && !list) return;
            e.Paint(e.CellBounds, mark ? DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground : DataGridViewPaintParts.All);
            if (mark)
            {
                var before = e.Graphics.Save();
                e.Graphics.SetClip(r, System.Drawing.Drawing2D.CombineMode.Intersect);
                // Nothing to tick if it cannot be set
                if (Rows[e.RowIndex].Cells[e.ColumnIndex].Value is bool)
                    PaintMark(e.Graphics, MarkIn(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1)), (bool)e.FormattedValue);
                e.Graphics.Restore(before);
            }
            if (list) Theme.PaintArrow(e.Graphics, new Rectangle(r.Right - Px(20), r.Y, Px(20) - 1, r.Height - 1),
                (e.State & DataGridViewElementStates.Selected) != 0 ? e.CellStyle.SelectionBackColor : e.CellStyle.BackColor);
            e.Handled = true;
            if (picture == null) return;
            int w = Math.Min(picture.Width, room.Width), h = Math.Min(picture.Height, room.Height);
            if (c != null && (c.Image == null || picture.Width <= IconSize + 5)) w = h = size;
            e.Graphics.DrawImage(picture, room.X + (room.Width - w) / 2, room.Y + (room.Height - h) / 2, w, h);
        }

        // A cell of an entity with several lines that goes over all of them. c: null for the name
        private bool Merged(int row, GridColumn c) { return row >= 0 && row < lines.Count && lines[row].Count > 1 && (c == null || !c.Part); }

        private bool Merged(int row, int column) { return column >= 0 && Merged(row, column == 0 ? null : columns[column - 1]); }

        // From the top of the first line to this one, and the height of all
        private void Span(int row, out int above, out int height)
        {
            above = height = 0;
            for (int r = lines[row].Top; r < lines[row].Top + lines[row].Count; r++)
            {
                if (r < row) above += Rows[r].Height;
                height += Rows[r].Height;
            }
        }

        // Every line draws its piece of the whole.
        private void PaintMerged(DataGridViewCellPaintingEventArgs e, GridColumn c)
        {
            int top = lines[e.RowIndex].Top, above, height;
            Span(e.RowIndex, out above, out height);
            Rectangle r = e.CellBounds, all = new Rectangle(r.X, r.Y - above, r.Width - 1, height - 1);
            bool last = e.RowIndex == top + lines[e.RowIndex].Count - 1, selected = false;
            for (int i = top; i < top + lines[top].Count; i++) selected |= Rows[i].Cells[e.ColumnIndex].Selected;
            Color back = selected ? e.CellStyle.SelectionBackColor : e.CellStyle.BackColor, ink = selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
            DataGridViewCell cell = Rows[top].Cells[e.ColumnIndex];
            string text = Convert.ToString(cell.Value);
            int size = Px(IconSize);
            e.Paint(e.CellBounds, DataGridViewPaintParts.Border);

            var before = e.Graphics.Save();
            e.Graphics.SetClip(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - (last ? 1 : 0)), System.Drawing.Drawing2D.CombineMode.Intersect);
            using (var fill = new SolidBrush(back)) e.Graphics.FillRectangle(fill, r);
            if (c != null && c.Kind == CellKind.Flag && cell.Value is bool)
                PaintMark(e.Graphics, MarkIn(all), (bool)cell.Value);
            else
            {
                bool left = c == null || c.Kind == CellKind.Choice;
                int room = left ? cell.InheritedStyle.Padding.Left + 1 : 0;
                TextRenderer.DrawText(e.Graphics, text, e.CellStyle.Font, new Rectangle(all.X + room, all.Y, all.Width - room, all.Height), ink,
                    (left ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
            }
            if (c == null && Picture != null)
            {
                var place = new Rectangle(all.X + Px(2), all.Y, Px(PictureRoom.Width), all.Height);
                Bitmap picture = Picture(lines[top].Main, new Size(place.Width, Px(PictureRoom.Height) - 3));
                if (picture != null) e.Graphics.DrawImage(picture, place.X + (place.Width - picture.Width) / 2, place.Y + (place.Height - picture.Height) / 2, picture.Width, picture.Height);
            }
            if (c != null && c.Kind == CellKind.Choice)
            {
                int i = Array.IndexOf(c.Choices, text);
                Bitmap icon = sprites == null || c.Icons == null || i < 0 || i >= c.Icons.Length ? null : Pictogram.Get(sprites, c.Icons[i]);
                if (icon != null) e.Graphics.DrawImage(icon, all.X + Px(3), all.Y + (all.Height - size) / 2, size, size);
                Theme.PaintArrow(e.Graphics, new Rectangle(all.Right + 1 - Px(20), all.Y, Px(20) - 1, all.Height), back);
            }
            e.Graphics.Restore(before);
            e.Handled = true;
        }

        // The box of Windows comes in one size only.
        private static void PaintMark(Graphics g, Rectangle box, bool on)
        {
            if (Theme.Dark)
            {
                Theme.PaintMark(g, box, on, true, false);
                return;
            }
            var state = on ? System.Windows.Forms.VisualStyles.CheckBoxState.CheckedNormal : System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal;
            Size own = CheckBoxRenderer.GetGlyphSize(g, state);
            if (own.Width >= box.Width)
            {
                CheckBoxRenderer.DrawCheckBox(g, new Point(box.X + (box.Width - own.Width) / 2, box.Y + (box.Height - own.Height) / 2), state);
                return;
            }
            using (var picture = new Bitmap(own.Width, own.Height))
            {
                using (Graphics p = Graphics.FromImage(picture)) CheckBoxRenderer.DrawCheckBox(p, Point.Empty, state);
                var before = g.InterpolationMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(picture, box);
                g.InterpolationMode = before;
            }
        }

        private Rectangle MarkIn(Rectangle cell)
        {
            int side = Px(13);
            return new Rectangle(cell.X + (cell.Width - side) / 2, cell.Y + (cell.Height - side) / 2, side, side);
        }

        // The first lines of all that is selected: their rows are a little lighter, so they are easier to read across.
        private HashSet<int> lit = new HashSet<int>();

        protected override void OnSelectionChanged(EventArgs e)
        {
            base.OnSelectionChanged(e);
            var now = new HashSet<int>();
            foreach (DataGridViewCell cell in SelectedCells) if (cell.RowIndex < lines.Count) now.Add(lines[cell.RowIndex].Top);
            if (now.SetEquals(lit)) return;
            var changed = new HashSet<int>(now);
            changed.SymmetricExceptWith(lit);
            lit = now;
            for (int r = 0; r < lines.Count && r < Rows.Count; r++) if (changed.Contains(lines[r].Top)) InvalidateRow(r);
        }

        protected override void OnCellStateChanged(DataGridViewCellStateChangedEventArgs e)
        {
            base.OnCellStateChanged(e);
            int row = e.Cell.RowIndex;
            if (!Merged(row, e.Cell.ColumnIndex)) return;
            for (int r = lines[row].Top; r < lines[row].Top + lines[row].Count && r < Rows.Count; r++) InvalidateCell(e.Cell.ColumnIndex, r);
        }

        // A click on any line is one on the whole cell.
        protected override void OnCellMouseUp(DataGridViewCellMouseEventArgs e)
        {
            base.OnCellMouseUp(e);
            if (e.Button != MouseButtons.Left || e.ColumnIndex < 1 || e.RowIndex < 0) return;
            bool flag = columns[e.ColumnIndex - 1].Kind == CellKind.Flag;
            if (!flag && !Merged(e.RowIndex, e.ColumnIndex)) return;
            int above, height;
            Span(e.RowIndex, out above, out height);
            if (flag)
            {
                Rectangle box = MarkIn(new Rectangle(0, 0, Columns[e.ColumnIndex].Width - 1, height - 1));
                box.Inflate(Px(4), Px(4));
                if (box.Contains(e.X, e.Y + above)) Toggle(e.RowIndex, e.ColumnIndex);
            }
            else if (e.RowIndex != lines[e.RowIndex].Top && SelectedCells.Count <= 1) CurrentCell = Rows[lines[e.RowIndex].Top].Cells[e.ColumnIndex];
        }

        private void Toggle(int row, int column)
        {
            DataGridViewCell cell = Rows[lines[row].Top].Cells[column];
            if (!(cell.Value is bool)) return;
            cell.Value = !(bool)cell.Value;
            Record(cell.RowIndex, column);
        }

        protected override bool ProcessDataGridViewKey(KeyEventArgs e)
        {
            if (CurrentCell == null || e.Modifiers != Keys.None) return base.ProcessDataGridViewKey(e);
            int row = CurrentCell.RowIndex, column = CurrentCell.ColumnIndex;
            if (e.KeyCode == Keys.Space && column > 0 && columns[column - 1].Kind == CellKind.Flag)
            {
                Toggle(row, column);
                return true;
            }
            // Past the lines that are the same cell
            if (e.KeyCode == Keys.Down && Merged(row, column)) CurrentCell = Rows[lines[row].Top + lines[row].Count - 1].Cells[column];
            return base.ProcessDataGridViewKey(e);
        }

        // Cells that are edited in the middle of all their lines
        private static void Stretch(DataGridViewCell cell, ref Rectangle bounds, ref Rectangle clip)
        {
            var grid = cell.DataGridView as OverrideGrid;
            if (grid == null || !grid.Merged(cell.RowIndex, cell.ColumnIndex)) return;
            int above, height;
            grid.Span(cell.RowIndex, out above, out height);
            clip.Height += height - bounds.Height;
            bounds.Height = height;
        }

        private sealed class TallTextCell : DataGridViewTextBoxCell
        {
            public override void PositionEditingControl(bool setLocation, bool setSize, Rectangle cellBounds, Rectangle cellClip, DataGridViewCellStyle cellStyle,
                bool singleVerticalBorderAdded, bool singleHorizontalBorderAdded, bool isFirstDisplayedColumn, bool isFirstDisplayedRow)
            {
                Stretch(this, ref cellBounds, ref cellClip);
                base.PositionEditingControl(setLocation, setSize, cellBounds, cellClip, cellStyle, singleVerticalBorderAdded, singleHorizontalBorderAdded, isFirstDisplayedColumn, isFirstDisplayedRow);
            }
        }

        private sealed class TallListCell : DataGridViewComboBoxCell
        {
            public override void PositionEditingControl(bool setLocation, bool setSize, Rectangle cellBounds, Rectangle cellClip, DataGridViewCellStyle cellStyle,
                bool singleVerticalBorderAdded, bool singleHorizontalBorderAdded, bool isFirstDisplayedColumn, bool isFirstDisplayedRow)
            {
                Stretch(this, ref cellBounds, ref cellClip);
                base.PositionEditingControl(setLocation, setSize, cellBounds, cellClip, cellStyle, singleVerticalBorderAdded, singleHorizontalBorderAdded, isFirstDisplayedColumn, isFirstDisplayedRow);
                Control list = DataGridView.EditingControl;
                if (list != null && list.Parent != null) list.Top = Math.Max(0, (list.Parent.Height - list.Height) / 2);
            }
        }

        // parts: of an entity, or null if the grid has no columns for them
        public void Load(List<Entity> rows, Dictionary<string, int> saved, Func<Entity, List<Entity>> parts = null)
        {
            bool pictures = Picture != null && rows.Exists(e => Picture(e, PictureRoom) != null);
            if (Picture != null)
            {
                RowTemplate.Height = Px(pictures ? PictureRoom.Height : PlainRow);
                Columns[0].DefaultCellStyle.Padding = new Padding(pictures ? Px(PictureRoom.Width + 4) : 0, 0, 0, 0);
                nameWidth = pictures ? PictureRoom.Width + NameWidth : 140;
                Spread();
            }
            CancelEdit();
            lines.Clear();
            foreach (Entity e in rows)
            {
                int top = lines.Count;
                List<Entity> own = parts == null ? null : parts(e);
                int count = own == null ? 1 : Math.Max(1, own.Count);
                for (int i = 0; i < count; i++) lines.Add(new Line { Main = e, Part = own == null || own.Count == 0 ? null : own[i], Top = top, Count = count });
            }
            overrides.Clear();
            for (int r = 0; r < lines.Count; r++)
                foreach (GridColumn c in columns)
                {
                    Entity e = Of(r, c);
                    if (e == null || c.Key == null) continue;
                    int value;
                    string key = Profile.Key(e.File, c.Key);
                    if (c.Kind != CellKind.Original && saved.TryGetValue(key, out value)) overrides[key] = value;
                }
            CurrentCell = null;
            Rows.Clear();
            for (int r = 0; r < lines.Count; r++)
            {
                Rows.Add();
                if (lines[r].Count > 1) Rows[r].Height = Px(NextLine);
                if (lines[r].Top == r) continue;
                for (int c = 0; c < columns.Length; c++)
                {
                    if (columns[c].Part) continue;
                    // Nothing to tick or choose there. Not null, which in a column of check boxes means "no".
                    Rows[r].Cells[c + 1] = new DataGridViewTextBoxCell { Value = "" };
                }
            }
            Fill();
        }

        // What a cell is about; null for the empty ones
        private Entity Of(int row, GridColumn c)
        {
            Line line = lines[row];
            return c.Part ? line.Part : line.Top == row ? line.Main : null;
        }

        public void Store(Dictionary<string, int> target)
        {
            if (IsCurrentCellInEditMode && IsCurrentCellDirty)
            {
                // A table that edits on entering a cell stays in it, and does not report the end of the edit.
                if (!EndEdit()) CancelEdit();
                Record(CurrentCell.RowIndex, CurrentCell.ColumnIndex);
            }
            foreach (var p in overrides) target[p.Key] = p.Value;
        }

        // Only what follows a slider
        public void Follow()
        {
            filling = true;
            for (int c = 0; c < columns.Length; c++)
                if (columns[c].Baseline != null)
                    for (int r = 0; r < lines.Count; r++) FillCell(r, c);
            filling = false;
        }

        // Redraws all cells.
        public void Fill()
        {
            filling = true;
            for (int r = 0; r < lines.Count; r++)
            {
                Rows[r].Cells[0].Value = lines[r].Top == r ? lines[r].Main.Name : "";
                Rows[r].Cells[0].Style.BackColor = Theme.Back;
                if (Note != null) Rows[r].Cells[0].ToolTipText = Note(lines[r].Main);
                if (lines[r].Top != r) InvalidateCell(0, r);
                for (int c = 0; c < columns.Length; c++) FillCell(r, c);
            }
            filling = false;
        }

        private void FillCell(int row, int index)
        {
            GridColumn c = columns[index];
            Entity e = Of(row, c);
            DataGridViewCell cell = Rows[row].Cells[index + 1];
            if (e == null)
            {
                cell.ReadOnly = true;
                DataGridViewCell top = Rows[lines[row].Top].Cells[index + 1];
                cell.Style.BackColor = c.Part ? Theme.Unused : top.Style.BackColor;
                cell.ToolTipText = c.Part ? "" : top.ToolTipText;
                InvalidateCell(cell);       // it shows a piece of what the first one holds
                return;
            }
            if (c.Kind == CellKind.Marks || c.Kind == CellKind.Text)
            {
                cell.Value = c.Words(e);
                cell.ToolTipText = c.Tip == null ? "" : c.Tip(e);
                cell.Style.BackColor = Theme.Back;
                return;
            }
            int original, value;
            bool defined = e.Values.TryGetValue(c.Key, out original);

            if (!defined && !c.CanAdd)
            {
                cell.Value = c.Missing;
                cell.ToolTipText = c.MissingNote;
                cell.ReadOnly = true;
                cell.Style.BackColor = Theme.Unused;
                return;
            }
            bool overridden = overrides.TryGetValue(Profile.Key(e.File, c.Key), out value);
            if (!overridden) value = c.Baseline == null ? original : c.Baseline(original);

            if (c.Kind == CellKind.Flag)
            {
                cell.Value = value != 0;
                cell.ReadOnly = true;       // ticked by Toggle, as its box may be bigger and elsewhere than the cell expects
            }
            else if (c.Kind == CellKind.Choice)
            {
                var combo = (DataGridViewComboBoxCell)cell;
                string text = value >= 0 && value < c.Choices.Length ? c.Choices[value] : value.ToString(CultureInfo.InvariantCulture);
                if (!combo.Items.Contains(text)) combo.Items.Add(text);
                cell.Value = text;
            }
            else cell.Value = value.ToString(CultureInfo.InvariantCulture);

            if (c.Kind == CellKind.Original) cell.Style.BackColor = Theme.Back;
            else
            {
                cell.Style.BackColor = overridden ? Theme.Edited : Theme.Paper;
                cell.ToolTipText = "Original: " + (c.Kind == CellKind.Flag ? (original != 0 ? "yes" : "no")
                    : c.Kind == CellKind.Choice && original < c.Choices.Length ? c.Choices[original] : original.ToString());
            }
        }

        private void Record(int row, int column)
        {
            if (filling || row < 0 || column < 1) return;
            GridColumn c = columns[column - 1];
            Entity e = Of(row, c);
            if (e == null || c.Kind == CellKind.Original || c.Kind == CellKind.Marks || c.Kind == CellKind.Text || (Rows[row].Cells[column].ReadOnly && c.Kind != CellKind.Flag)) return;

            int original;
            e.Values.TryGetValue(c.Key, out original);
            int baseline = c.Baseline == null ? original : c.Baseline(original);
            string key = Profile.Key(e.File, c.Key);
            object cell = Rows[row].Cells[column].Value;

            int value = baseline;
            if (c.Kind == CellKind.Flag) value = Convert.ToBoolean(cell) ? 1 : 0;
            else if (c.Kind == CellKind.Choice)
            {
                int i = Array.IndexOf(c.Choices, Convert.ToString(cell));
                if (i >= 0) value = i;
            }
            else
            {
                int typed;
                if (int.TryParse(Convert.ToString(cell), out typed)) value = typed;
            }

            if (value == baseline) overrides.Remove(key);
            else overrides[key] = value;
            Refill(e, column - 1);
        }

        // Every cell that shows this value: two enemies may share an attack, and a changed cell may go on below.
        private void Refill(Entity e, int column)
        {
            filling = true;
            for (int r = 0; r < lines.Count; r++)
            {
                GridColumn c = columns[column];
                if ((c.Part ? lines[r].Part : lines[r].Main) == e) FillCell(r, column);
            }
            filling = false;
        }

        protected override void OnCellValidating(DataGridViewCellValidatingEventArgs e)
        {
            base.OnCellValidating(e);
            if (filling || e.ColumnIndex < 1 || e.RowIndex < 0) return;
            GridColumn c = columns[e.ColumnIndex - 1];
            if (c.Kind != CellKind.Number || Rows[e.RowIndex].Cells[e.ColumnIndex].ReadOnly) return;
            string text = Convert.ToString(e.FormattedValue).Trim();
            if (text.Length == 0) return;   // back to default
            int value, original;
            Of(e.RowIndex, c).Values.TryGetValue(c.Key, out original);
            if (!int.TryParse(text, out value) || value < Math.Min(c.Min, original) || value > Math.Max(c.Max, original))
            {
                e.Cancel = true;
                MessageBox.Show(FindForm(), "Enter a number from " + c.Min + " to " + c.Max + ", or leave empty for the default.", c.Header);
            }
        }

        protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
        {
            base.OnCellEndEdit(e);
            Record(e.RowIndex, e.ColumnIndex);
        }

        // check boxes and drop-downs take effect immediately
        protected override void OnCurrentCellDirtyStateChanged(EventArgs e)
        {
            base.OnCurrentCellDirtyStateChanged(e);
            if (IsCurrentCellDirty && (CurrentCell is DataGridViewCheckBoxCell || CurrentCell is DataGridViewComboBoxCell))
            {
                CommitEdit(DataGridViewDataErrorContexts.Commit);
                Record(CurrentCell.RowIndex, CurrentCell.ColumnIndex);
            }
        }

        // The same as typing a value.
        public void SetValue(string file, string key, int value)
        {
            int column = Array.FindIndex(columns, c => c.Key == key && !c.Part);
            Line line = lines.Find(l => l.Main.File.Equals(file, StringComparison.OrdinalIgnoreCase));
            if (line == null || column < 0) return;
            int original;
            line.Main.Values.TryGetValue(key, out original);
            if (value == original) overrides.Remove(Profile.Key(line.Main.File, key));
            else overrides[Profile.Key(line.Main.File, key)] = value;
            Refill(line.Main, column);
        }

        public void ResetSelected()
        {
            var rows = new HashSet<int>();
            foreach (DataGridViewCell cell in SelectedCells) rows.Add(lines[cell.RowIndex].Top);
            CancelEdit();
            CurrentCell = null;
            for (int r = 0; r < lines.Count; r++)
                foreach (GridColumn c in columns)
                    if (c.Key != null && rows.Contains(lines[r].Top) && Of(r, c) != null) overrides.Remove(Profile.Key(Of(r, c).File, c.Key));
            Fill();
        }

        public void ResetAll()
        {
            CancelEdit();
            CurrentCell = null;
            overrides.Clear();
            Fill();
        }

        // Puts reset buttons under the grid.
        public Control WithToolbar(string hint)
        {
            var panel = Later.Hold(new Panel { Dock = DockStyle.Fill });
            var bar = Later.Hold(new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false });
            var selected = new Button { Text = "Reset selected", AutoSize = true };
            selected.Click += (s, e) => ResetSelected();
            var all = new Button { Text = "Reset all", AutoSize = true };
            all.Click += (s, e) => ResetAll();
            bar.Controls.Add(selected);
            bar.Controls.Add(all);
            bar.Controls.Add(new Label { Text = hint, AutoSize = true, Margin = new Padding(8, 8, 0, 0), ForeColor = Theme.Faint });
            panel.Controls.Add(this);
            panel.Controls.Add(bar);
            return panel;
        }
    }
}
