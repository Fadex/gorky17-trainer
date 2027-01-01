using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Gorky17Trainer
{
    // The colors, and the dark look when Windows uses dark apps. .NET Framework has none of its own: Windows draws the parts
    // it can (scroll bars, lists, title bar), the rest is painted here over the normal controls. In light mode nothing is touched.
    internal static class Theme
    {
        public static bool Dark = WantsDark();

        public static Color Back { get { return Dark ? Color.FromArgb(32, 32, 32) : SystemColors.Control; } }      // of fixed cells
        public static Color Paper { get { return Dark ? Color.FromArgb(40, 40, 40) : SystemColors.Window; } }      // of pages and tables
        public static Color Ink { get { return Dark ? Color.FromArgb(232, 232, 232) : SystemColors.ControlText; } }
        public static Color Faint { get { return Dark ? Color.FromArgb(160, 160, 160) : SystemColors.GrayText; } }
        public static Color Unused { get { return Dark ? Color.FromArgb(24, 24, 24) : SystemColors.ControlDark; } }
        public static Color Good { get { return Dark ? Color.FromArgb(126, 200, 126) : Color.DarkGreen; } }
        public static Color Edited { get { return Dark ? Color.FromArgb(104, 84, 22) : Color.FromArgb(255, 236, 170); } }
        public static Color Swapped { get { return Dark ? Color.FromArgb(66, 60, 36) : Color.LightYellow; } }

        // The same color in the row that was clicked
        public static Color Lit(Color c)
        {
            Color to = Dark ? Accent : SystemColors.Highlight;
            const float Part = 0.15f;
            return Color.FromArgb((int)(c.R + (to.R - c.R) * Part), (int)(c.G + (to.G - c.G) * Part), (int)(c.B + (to.B - c.B) * Part));
        }

        private static readonly Color Line = Color.FromArgb(92, 92, 92), Box = Color.FromArgb(56, 56, 56), Hover = Color.FromArgb(72, 72, 72),
            Pressed = Color.FromArgb(48, 48, 48), Accent = Color.FromArgb(96, 176, 240), Off = Color.FromArgb(118, 118, 118);

        private static bool WantsDark()
        {
            if (SystemInformation.HighContrast) return false;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key != null && 0.Equals(key.GetValue("AppsUseLightTheme"));
        }

        // Before the first window
        public static void Start()
        {
            if (!Dark) return;
            try { SetPreferredAppMode(2); }             // dark file dialogs; only Windows 10 1903 and later have it
            catch (EntryPointNotFoundException) { }
            Application.Idle += (s, e) => EnumThreadWindows(GetCurrentThreadId(), DarkenTip, IntPtr.Zero);
        }

        // The window itself
        public static void Use(Form form)
        {
            if (!Dark) return;
            form.BackColor = Back;
            form.ForeColor = Ink;
            WhenCreated(form, () =>
            {
                int yes = 1;
                if (DwmSetWindowAttribute(form.Handle, 20, ref yes, 4) != 0) DwmSetWindowAttribute(form.Handle, 19, ref yes, 4);    // 19: before 2004
            });
        }

        // What is in it, once it has its size
        public static void Fill(Control content)
        {
            if (!Dark) return;
            content.BackColor = Back;
            content.ForeColor = Ink;
            Inside(content);
        }

        private static void Inside(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is NumericUpDown) Number((NumericUpDown)c);
                else if (c is DataGridView) Table((DataGridView)c);
                else
                {
                    if (c is TabPage)
                    {
                        ((TabPage)c).UseVisualStyleBackColor = false;
                        c.BackColor = Paper;
                    }
                    else if (c is Button || c is RadioButton) Push((ButtonBase)c);
                    else if (c is CheckBox)
                    {
                        c.Padding = new Padding(0, 0, (int)(34 * (Zoom.Factor - 1)), 0);      // for the bigger box
                        c.Paint += (s, e) => PaintCheck((CheckBox)s, e.Graphics);
                    }
                    else if (c is GroupBox) c.Paint += (s, e) => PaintGroup((GroupBox)s, e.Graphics);
                    else if (c is TrackBar) c.BackColor = c.Parent is GameBar ? Back : Paper;
                    else if (c is TextBox || c is ComboBox)
                    {
                        c.BackColor = Box;
                        c.ForeColor = Ink;
                        if (c is TextBox) Frame((TextBox)c);
                        else
                        {
                            var box = (ComboBox)c;
                            Native(c, "DarkMode_CFD");
                            WhenCreated(c, () => DarkenList(box));
                        }
                    }
                    else if (c is ScrollableControl) Native(c, "DarkMode_Explorer");
                    Inside(c);
                }
            }
        }

        private static void WhenCreated(Control c, Action action)
        {
            c.HandleCreated += (s, e) => action();
            if (c.IsHandleCreated) action();
        }

        private static void Native(Control c, string theme)
        {
            WhenCreated(c, () => SetWindowTheme(c.Handle, theme, null));
        }

        private static void DarkenList(ComboBox box)
        {
            var info = new ComboInfo();
            info.Size = Marshal.SizeOf(info);
            if (GetComboBoxInfo(box.Handle, ref info)) SetWindowTheme(info.List, "DarkMode_Explorer", null);
        }

        private static bool DarkenTip(IntPtr window, IntPtr unused)
        {
            var name = new StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            if (name.ToString().IndexOf("tooltips_class32", StringComparison.OrdinalIgnoreCase) >= 0 && Tips.Add(window))
                SetWindowTheme(window, "DarkMode_Explorer", null);
            return true;
        }

        private static readonly HashSet<IntPtr> Tips = new HashSet<IntPtr>();

        // Buttons, and radio buttons that look like one
        private static void Push(ButtonBase button)
        {
            button.Paint += (s, e) =>
            {
                var b = (ButtonBase)s;
                var radio = b as RadioButton;
                bool over = b.Enabled && b.ClientRectangle.Contains(b.PointToClient(Control.MousePosition));
                bool down = over && (Control.MouseButtons & MouseButtons.Left) != 0 && b.Capture;
                Rectangle r = b.ClientRectangle;
                e.Graphics.Clear(Behind(b));
                r.Inflate(-1, -1);
                using (var fill = new SolidBrush(down || (radio != null && radio.Checked) ? (over && !down ? Hover : Color.FromArgb(88, 88, 88)) : over ? Hover : Box))
                    e.Graphics.FillRectangle(fill, r);
                using (var line = new Pen(b.Focused || (radio != null && radio.Checked) ? Accent : Line)) e.Graphics.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height - 1);
                TextRenderer.DrawText(e.Graphics, b.Text, b.Font, r, b.Enabled ? Ink : Off, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }

        private static void PaintCheck(CheckBox box, Graphics g)
        {
            g.Clear(Behind(box));
            int size = (int)Math.Round(13 * Zoom.Scale(g));
            var mark = new Rectangle(0, (box.Height - size) / 2, size, size);
            PaintMark(g, mark, box.Checked, box.Enabled, box.Focused || (box.Enabled && box.ClientRectangle.Contains(box.PointToClient(Control.MousePosition))));
            var text = new Rectangle(size + 3, 0, box.Width - size - 3, box.Height);
            TextRenderer.DrawText(g, box.Text, box.Font, text, box.Enabled ? Ink : Off, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        // The square of a check box, also for the cells of a table
        public static void PaintMark(Graphics g, Rectangle r, bool on, bool enabled, bool lit)
        {
            using (var fill = new SolidBrush(on && enabled ? Accent : Box)) g.FillRectangle(fill, r);
            using (var line = new Pen(lit || (on && enabled) ? Accent : Color.FromArgb(140, 140, 140))) g.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height - 1);
            if (!on) return;
            var before = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var pen = new Pen(enabled ? Color.Black : Off, r.Width / 7f))
                g.DrawLines(pen, new[]
                {
                    new PointF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.48f), new PointF(r.X + r.Width * 0.41f, r.Y + r.Height * 0.69f),
                    new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.27f)
                });
            g.SmoothingMode = before;
        }

        // The end of a drop-down list
        public static void PaintArrow(Graphics g, Rectangle r, Color back)
        {
            using (var fill = new SolidBrush(back)) g.FillRectangle(fill, r);
            float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, w = r.Width / 5f;
            using (var pen = new Pen(Ink, r.Width / 14f)) g.DrawLines(pen, new[] { new PointF(x - w, y - w / 2), new PointF(x, y + w / 2), new PointF(x + w, y - w / 2) });
        }

        private static void PaintGroup(GroupBox box, Graphics g)
        {
            g.Clear(Behind(box));
            Size text = TextRenderer.MeasureText(g, box.Text, box.Font);
            int top = text.Height / 2;
            using (var line = new Pen(Line)) g.DrawRectangle(line, 0, top, box.Width - 1, box.Height - top - 1);
            TextRenderer.DrawText(g, box.Text, box.Font, new Point(7, 0), Ink, Behind(box));
        }

        private static Color Behind(Control c) { return c.Parent == null ? Back : c.Parent.BackColor; }

        // Its own frame would be white, so its parent draws one.
        private static void Frame(TextBox box)
        {
            box.BorderStyle = BorderStyle.None;
            Padding room = box.Margin;
            box.Margin = new Padding(room.Left + 4, room.Top + 4, room.Right + 4, room.Bottom + 4);
            box.Width -= 8;
            box.Parent.Paint += (s, e) =>
            {
                Rectangle r = Rectangle.Inflate(box.Bounds, 4, 4);
                using (var fill = new SolidBrush(Box)) e.Graphics.FillRectangle(fill, r);
                using (var line = new Pen(box.Focused ? Accent : Line)) e.Graphics.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height - 1);
            };
            box.Enter += (s, e) => box.Parent.Invalidate();
            box.Leave += (s, e) => box.Parent.Invalidate();
        }

        private static void Number(NumericUpDown box)
        {
            box.BackColor = Box;
            box.ForeColor = Ink;
            box.Paint += (s, e) =>
            {
                using (var fill = new Pen(Box)) e.Graphics.DrawRectangle(fill, 1, 1, box.Width - 3, box.Height - 3);
                using (var line = new Pen(box.ContainsFocus ? Accent : Line)) e.Graphics.DrawRectangle(line, 0, 0, box.Width - 1, box.Height - 1);
            };
            box.Enter += (s, e) => box.Invalidate();
            box.Leave += (s, e) => box.Invalidate();
            box.Controls[0].Paint += (s, e) =>          // the two arrows
            {
                var c = (Control)s;
                e.Graphics.Clear(Box);
                Point mouse = c.PointToClient(Control.MousePosition);
                int half = c.Height / 2;
                for (int i = 0; i < 2; i++)
                {
                    var r = new Rectangle(0, i * half, c.Width, half);
                    if (box.Enabled && r.Contains(mouse)) using (var fill = new SolidBrush(Hover)) e.Graphics.FillRectangle(fill, r);
                    float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, w = c.Width / 5f, h = (i == 0 ? -1 : 1) * w / 2;
                    using (var fill = new SolidBrush(box.Enabled ? Ink : Off))
                        e.Graphics.FillPolygon(fill, new[] { new PointF(x - w, y - h), new PointF(x + w, y - h), new PointF(x, y + h) });
                }
            };
        }

        private static void Table(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = false;
            grid.BackgroundColor = Paper;
            grid.GridColor = Color.FromArgb(70, 70, 70);
            grid.BorderStyle = BorderStyle.None;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.DefaultCellStyle.BackColor = Paper;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(38, 79, 120);
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            DataGridViewCellStyle header = grid.ColumnHeadersDefaultCellStyle;
            header.BackColor = header.SelectionBackColor = Box;
            header.ForeColor = header.SelectionForeColor = Ink;
            foreach (Control bar in grid.Controls) if (bar is ScrollBar) Native(bar, "DarkMode_Explorer");
            grid.EditingControlShowing += (s, e) =>
            {
                var box = e.Control as ComboBox;
                if (box == null) return;
                box.FlatStyle = FlatStyle.Standard;
                box.BackColor = Box;
                box.ForeColor = Ink;
                SetWindowTheme(box.Handle, "DarkMode_CFD", null);
                DarkenList(box);
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboInfo
        {
            public int Size, Left, Top, Right, Bottom, ButtonLeft, ButtonTop, ButtonRight, ButtonBottom, State;
            public IntPtr Combo, Item, List;
        }

        private delegate bool WindowCallback(IntPtr window, IntPtr value);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string app, string id);
        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        private static extern int SetPreferredAppMode(int mode);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("user32.dll")]
        private static extern bool GetComboBoxInfo(IntPtr window, ref ComboInfo info);
        [DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(int thread, WindowCallback callback, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
        [DllImport("kernel32.dll")]
        private static extern int GetCurrentThreadId();
    }

    // A slider whose track is not white in the dark.
    internal sealed class Slider : TrackBar
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Notice
        {
            public IntPtr From, Id;
            public int Code;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CustomDraw
        {
            public Notice Notice;
            public int Stage;
            public IntPtr Target;
            public int Left, Top, Right, Bottom;
            public IntPtr Item;
        }

        protected override void WndProc(ref Message m)
        {
            if (Theme.Dark && m.Msg == 0x204E)          // WM_NOTIFY, sent back by the parent
            {
                var draw = (CustomDraw)Marshal.PtrToStructure(m.LParam, typeof(CustomDraw));
                if (draw.Notice.Code == -12 && draw.Stage == 1)            // NM_CUSTOMDRAW: ask for the parts
                {
                    m.Result = (IntPtr)0x20;
                    return;
                }
                if (draw.Notice.Code == -12 && draw.Stage == 0x10001 && (int)draw.Item == 3)       // the track
                {
                    using (Graphics g = Graphics.FromHdc(draw.Target))
                    using (var fill = new SolidBrush(Color.FromArgb(110, 110, 110)))
                        g.FillRectangle(fill, draw.Left, draw.Top, draw.Right - draw.Left, draw.Bottom - draw.Top);
                    m.Result = (IntPtr)4;       // done
                    return;
                }
            }
            base.WndProc(ref m);
        }
    }

    // Tabs that can be dark, which the ones of Windows cannot.
    internal sealed class Tabs : TabControl
    {
        private int hover = -1;
        private IntPtr font;

        public Tabs()
        {
            if (Theme.Dark) SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (Theme.Dark) TellFont();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (Theme.Dark && IsHandleCreated) TellFont();
        }

        // Windows measures the tabs, but a control that paints itself does not pass its font on.
        private void TellFont()
        {
            IntPtr old = font;
            font = Font.ToHfont();
            SendMessage(Handle, 0x30, font, (IntPtr)1);
            SendMessage(Handle, 0x1D, IntPtr.Zero, IntPtr.Zero);
            if (old != IntPtr.Zero) DeleteObject(old);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int over = -1;
            for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(e.Location)) over = i;
            if (over == hover) return;
            hover = over;
            if (Theme.Dark) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            if (Theme.Dark) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Theme.Dark)
            {
                Graphics g = e.Graphics;
                g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
                Rectangle page = DisplayRectangle;
                page.Inflate(3, 3);
                using (var line = new Pen(Color.FromArgb(80, 80, 80)))
                using (var paper = new SolidBrush(Theme.Paper))
                using (var lit = new SolidBrush(Color.FromArgb(56, 56, 56)))
                using (var mark = new SolidBrush(Color.FromArgb(96, 176, 240)))
                {
                    g.FillRectangle(paper, page);
                    g.DrawRectangle(line, page.X, page.Y, page.Width - 1, page.Height - 1);
                    for (int i = 0; i < TabCount; i++)
                    {
                        Rectangle r = GetTabRect(i);
                        bool on = i == SelectedIndex;
                        if (on)
                        {
                            r = new Rectangle(r.X, r.Y, r.Width, page.Y - r.Y + 1);
                            g.FillRectangle(paper, r);
                            g.DrawLines(line, new[] { new Point(r.X, r.Bottom - 1), new Point(r.X, r.Y), new Point(r.Right - 1, r.Y), new Point(r.Right - 1, r.Bottom - 1) });
                            g.FillRectangle(mark, r.X, r.Y, r.Width, 2);
                        }
                        else if (i == hover) g.FillRectangle(lit, r);
                        TextRenderer.DrawText(g, TabPages[i].Text, Font, r, !Enabled ? Theme.Faint : on ? Theme.Ink : Color.FromArgb(200, 200, 200),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
            }
            base.OnPaint(e);
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    }
}
