using System;
using System.Drawing;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // A percentage slider with a rounding choice.
    internal sealed class PercentPanel : TableLayoutPanel
    {
        private const int Min = -90, Max = 500;

        private readonly Slider slider = new Slider();
        private readonly NumericUpDown number = new NumericUpDown();
        private readonly ComboBox rounding = new ComboBox();

        public event Action Changed;

        public PercentPanel(string title)
        {
            Later.Hold(this);
            AutoSize = true;
            ColumnCount = 5;
            RowCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Controls.Add(new Label
            {
                Text = title, AutoSize = true, MinimumSize = new Size(105, 0), Anchor = AnchorStyles.Left, Font = Zoom.Font(9f, FontStyle.Bold)
            }, 0, 0);

            slider.Minimum = Min;
            slider.Maximum = Max;
            slider.TickStyle = TickStyle.None;
            slider.AutoSize = false;
            slider.Height = 26;
            slider.BackColor = Theme.Paper;
            slider.SmallChange = 5;
            slider.LargeChange = 25;
            slider.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(slider, 1, 0);

            number.Minimum = Min;
            number.Maximum = Max;
            number.Increment = 5;
            number.Width = 70;
            var percent = Later.Hold(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left });
            percent.Controls.Add(number);
            percent.Controls.Add(new Label { Text = "%", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
            Controls.Add(percent, 2, 0);

            Controls.Add(new Label { Text = "Round to", AutoSize = true, Anchor = AnchorStyles.Left }, 3, 0);
            rounding.DropDownStyle = ComboBoxStyle.DropDownList;
            rounding.Items.AddRange(new object[] { 1, 5, 10 });
            rounding.SelectedItem = 1;
            rounding.Width = 50;
            rounding.Anchor = AnchorStyles.Left;
            Controls.Add(rounding, 4, 0);

            slider.ValueChanged += (s, e) => number.Value = slider.Value;
            number.ValueChanged += (s, e) => { slider.Value = (int)number.Value; Notify(); };
            rounding.SelectedIndexChanged += (s, e) => Notify();
        }

        public int Percent { get { return (int)number.Value; } }
        public int Step { get { return (int)rounding.SelectedItem; } }

        public void SetValue(int percent, int step)
        {
            rounding.SelectedItem = step == 5 || step == 10 ? step : 1;
            number.Value = Math.Max(Min, Math.Min(Max, percent));
        }

        // A second panel for the same setting. Each follows the other.
        public PercentPanel Twin(string title)
        {
            var twin = new PercentPanel(title) { Dock = DockStyle.Top };
            twin.SetValue(Percent, Step);
            Changed += () => twin.SetValue(Percent, Step);
            twin.Changed += () => SetValue(twin.Percent, twin.Step);
            return twin;
        }

        private void Notify()
        {
            if (Changed != null) Changed();
        }
    }
}
