using System.Collections.Generic;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    // While the window is being built, nothing is placed until all is there. Otherwise every added control, every font and every
    // changed text moves the whole page again.
    internal static class Later
    {
        private static readonly List<Control> Held = new List<Control>();

        public static T Hold<T>(T control) where T : Control
        {
            if (Held.Contains(control)) return control;
            control.SuspendLayout();
            Held.Add(control);
            return control;
        }

        public static void HoldAll(Control parent)
        {
            Hold(parent);
            foreach (Control c in parent.Controls) if (c.HasChildren) HoldAll(c);
        }

        // From the inside out
        public static void Release()
        {
            var held = new List<Control>(Held);
            Held.Clear();
            held.Sort((a, b) => Depth(b).CompareTo(Depth(a)));
            foreach (Control c in held) c.ResumeLayout(true);
        }

        private static int Depth(Control c)
        {
            int depth = 0;
            for (; c != null; c = c.Parent) depth++;
            return depth;
        }
    }
}
