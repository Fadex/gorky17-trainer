using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // Everything in the window gets bigger with the window. The pages are written in sizes for a factor of 1 and built anew
    // for another one (see MainForm), so nothing wears off by rounding.
    internal static class Zoom
    {
        private const float Largest = 3;

        public static float Factor = 1;

        // The factor with which a page of this size fits
        public static float For(Size window, Size page)
        {
            float fit = Math.Min((float)window.Width / page.Width, (float)window.Height / page.Height);
            return Math.Max(1, Math.Min(Largest, (float)Math.Floor(fit * 20 + 0.01) / 20));
        }

        public static Font Font(float size, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", size * Factor, style); }

        // For what a control draws or places itself
        public static float Scale(Graphics g) { return g.DpiX / 96 * Factor; }

        // Asks the screen: asking the control would create its window too early, which takes long.
        public static float Scale() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Scale(g); }

        // The little windows for the mouse. They have no size setting of their own.
        private static readonly Dictionary<IntPtr, float> Tips = new Dictionary<IntPtr, float>();
        private static readonly Dictionary<float, IntPtr> TipFonts = new Dictionary<float, IntPtr>();

        public static void Start()
        {
            Application.Idle += (s, e) => EnumThreadWindows(GetCurrentThreadId(), ScaleTip, IntPtr.Zero);
        }

        private static bool ScaleTip(IntPtr window, IntPtr unused)
        {
            float now;
            if (!Tips.TryGetValue(window, out now)) now = 1;
            if (now == Factor) return true;
            var name = new StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            if (name.ToString().IndexOf("tooltips_class32", StringComparison.OrdinalIgnoreCase) < 0) return true;
            IntPtr font;
            if (!TipFonts.TryGetValue(Factor, out font))
                using (Font f = Font(9)) TipFonts[Factor] = font = f.ToHfont();
            SendMessage(window, 0x30, font, (IntPtr)1);     // WM_SETFONT
            Tips[window] = Factor;
            return true;
        }

        private delegate bool WindowCallback(IntPtr window, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(int thread, WindowCallback callback, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")]
        private static extern int GetCurrentThreadId();
    }
}
