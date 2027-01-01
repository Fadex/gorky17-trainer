using System;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // A table to look at, whose cells may show pictures. Without pictures in the user's copy of the game it is plain text.
    internal sealed class PictureGrid : DataGridView
    {
        private readonly float scale;
        private bool pictures, fitting;

        public PictureGrid()
        {
            scale = Zoom.Scale();
            Dock = DockStyle.Fill;
            ReadOnly = true;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            DoubleBuffered = true;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            BackgroundColor = Theme.Paper;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        }

        public void Column(string header, int weight)
        {
            Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        // Empties the table. Its rows are then added as text, with SetPictures for the cells that have some.
        public void Begin(bool withPictures)
        {
            pictures = withPictures;
            AutoSizeRowsMode = pictures ? DataGridViewAutoSizeRowsMode.None : DataGridViewAutoSizeRowsMode.AllCells;
            Rows.Clear();
        }

        public void SetPictures(int row, int column, PictureStrip strip) { Rows[row].Cells[column].Tag = strip; }

        public void Finish() { FitRowsSoon(); }

        protected override void OnColumnWidthChanged(DataGridViewColumnEventArgs e)
        {
            base.OnColumnWidthChanged(e);
            FitRowsSoon();
        }

        // The grid allows no new row heights while it is still setting the width of its columns.
        private void FitRowsSoon()
        {
            if (fitting || !pictures || !IsHandleCreated) return;
            fitting = true;
            BeginInvoke((Action)(() =>
            {
                fitting = false;
                if (pictures) FitRows();
            }));
        }

        private void FitRows()
        {
            foreach (DataGridViewRow row in Rows)
            {
                int height = 0;
                foreach (DataGridViewCell cell in row.Cells)
                {
                    if (!cell.OwningColumn.Visible) continue;
                    int width = cell.OwningColumn.Width;
                    var strip = cell.Tag as PictureStrip;
                    height = Math.Max(height, strip != null ? strip.Height(width, Font, scale)
                        : TextRenderer.MeasureText(Convert.ToString(cell.Value), Font, new Size(Math.Max(1, width - 8), 0), TextFormatFlags.WordBreak).Height + 6);
                }
                if (row.Height != height) row.Height = height;
            }
            ClearSelection();
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            var strip = !pictures || e.RowIndex < 0 || e.ColumnIndex < 0 ? null : Rows[e.RowIndex].Cells[e.ColumnIndex].Tag as PictureStrip;
            if (strip == null) return;
            e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            strip.Paint(e.Graphics, e.CellBounds, Font, selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor,
                selected ? e.CellStyle.SelectionBackColor : e.CellStyle.BackColor, scale);
            e.Handled = true;
        }
    }
}
