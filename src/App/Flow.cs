using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// Controls side by side at their natural width, wrapping onto new lines like the Windows app's WrapPanel; Eto has none.
    sealed class Flow : Panel
    {
        readonly PixelLayout layout = new PixelLayout();
        readonly List<Control> items = new List<Control>();
        readonly int gap;
        int laidOutFor = -1;

        public Flow(int gap = 6)
        {
            this.gap = gap;
            Content = layout;
            SizeChanged += (s, e) => Arrange();
        }

        /// Replaces what the flow shows; hidden controls take no room.
        public void Show(IEnumerable<Control> controls)
        {
            foreach (Control c in items) layout.Remove(c);
            items.Clear();
            foreach (Control c in controls) { if (c.Parent != null) c.Detach(); items.Add(c); layout.Add(c, 0, 0); }
            laidOutFor = -1;
            Arrange();
        }

        void Arrange()
        {
            int width = Width;
            if (width <= 0 || width == laidOutFor) return;
            laidOutFor = width;
            int x = 0, y = 0, line = 0;
            foreach (Control c in items)
            {
                if (!c.Visible) continue;
                Size size = Size.Ceiling(c.GetPreferredSize(new SizeF(width, float.PositiveInfinity)));
                if (x > 0 && x + size.Width > width) { x = 0; y += line + gap; line = 0; }
                layout.Move(c, x, y);
                c.Size = size;
                x += size.Width + gap;
                line = System.Math.Max(line, size.Height);
            }
            // Tells the surrounding layout how tall the wrapped lines are.
            int height = y + line;
            if (Height != height) { MinimumSize = new Size(0, height); Height = height; }
        }
    }
}
