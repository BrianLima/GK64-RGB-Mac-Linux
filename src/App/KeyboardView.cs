using System;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The keyboard as the engine is lighting it, drawn like the Windows app: each key glows in its light's color around a dark cap.
    /// While Painting, dragging across it reports keys to paint, or to erase with the other mouse button.
    sealed class KeyboardView : Drawable
    {
        static readonly Color Cap = Color.FromArgb(0x1A, 0x1C, 0x21);
        const float Margin = 4;

        Rgb[] frame = new Rgb[Protocol.LedCount];
        bool painting, dragging, erasing;
        Key lastPainted;

        /// A key was dragged over while painting; true when erasing.
        public event Action<Key, bool> Painted;

        public KeyboardView()
        {
            MinimumSize = new Size(480, 165);
            Paint += (s, e) => Draw(e.Graphics);
            MouseDown += (s, e) =>
            {
                if (!painting) return;
                dragging = true; erasing = e.Buttons == MouseButtons.Alternate; lastPainted = null;
                PaintAt(e.Location);
                e.Handled = true;
            };
            MouseMove += (s, e) => { if (dragging) PaintAt(e.Location); };
            MouseUp += (s, e) => { dragging = false; };
        }

        public bool Painting
        {
            get { return painting; }
            set { painting = value; Cursor = value ? Cursors.Crosshair : Cursors.Default; if (!value) dragging = false; }
        }

        /// Shows a new frame from the engine; redraws only when something changed.
        public void Show(Rgb[] colours)
        {
            if (colours == null || colours.Length != Protocol.LedCount) return;
            bool same = true;
            for (int i = 0; i < colours.Length && same; i++) same = colours[i].Equals(frame[i]);
            if (same) return;
            frame = colours;
            Invalidate();
        }

        // The drawing keeps the keyboard's proportions and is centred in whatever space the window gives it.
        float Scale { get { return Math.Max(0.01f, Math.Min((Width - 2 * Margin) / (float)Layout.Width, (Height - 2 * Margin) / (float)Layout.Height)); } }
        float Left { get { return (Width - (float)Layout.Width * Scale) / 2; } }
        float Top { get { return (Height - (float)Layout.Height * Scale) / 2; } }

        void PaintAt(PointF p)
        {
            double x = (p.X - Left) / Scale, y = (p.Y - Top) / Scale;
            foreach (Key k in Layout.Keys)
            {
                if (x < k.X || x > k.X + k.Width || y < k.Y || y > k.Y + Layout.KeyHeight) continue;
                if (k == lastPainted) return; // still on the same key
                lastPainted = k;
                if (Painted != null) Painted(k, erasing);
                return;
            }
        }

        void Draw(Graphics g)
        {
            g.AntiAlias = true;
            float scale = Scale, left = Left, top = Top;
            using (Font big = new Font(SystemFont.Default, Math.Max(7f, 15f * scale)))
            using (Font small = new Font(SystemFont.Default, Math.Max(6f, 11.5f * scale)))
            {
                foreach (Key k in Layout.Keys)
                {
                    Rgb c = frame[k.Led];
                    // Unlit keys stay visible as dark grey; legends are lifted so they remain readable.
                    Color glow = ToEto(Lift(c, 0x2C)), legend = ToEto(Colour.Mix(Lift(c, 0x8C), new Rgb(255, 255, 255), 0.35));
                    float x = left + (float)k.X * scale, y = top + (float)k.Y * scale, w = (float)k.Width * scale, h = (float)Layout.KeyHeight * scale;
                    using (IGraphicsPath outer = GraphicsPath.GetRoundRect(new RectangleF(x, y, w, h), 8 * scale)) g.FillPath(glow, outer);
                    RectangleF cap = new RectangleF(x + 4 * scale, y + 3 * scale, w - 8 * scale, h - 9 * scale);
                    using (IGraphicsPath inner = GraphicsPath.GetRoundRect(cap, 5 * scale)) g.FillPath(Cap, inner);
                    if (string.IsNullOrEmpty(k.Label)) continue;
                    Font font = k.Label.Length > 1 ? small : big;
                    SizeF size = g.MeasureString(font, k.Label);
                    g.DrawText(font, legend, cap.X + (cap.Width - size.Width) / 2, cap.Y + (cap.Height - size.Height) / 2, k.Label);
                }
            }
        }

        static Rgb Lift(Rgb c, int floor)
        {
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            if (max >= floor) return c;
            byte add = (byte)(floor - max);
            return new Rgb((byte)(c.R + add), (byte)(c.G + add), (byte)(c.B + add));
        }

        public static Color ToEto(Rgb c) { return Color.FromArgb(c.R, c.G, c.B); }
    }
}
