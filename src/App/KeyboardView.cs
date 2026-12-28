using System;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The keyboard as the engine is lighting it: each key outlined in its light's color.
    sealed class KeyboardView : Drawable
    {
        static readonly Color Face = Color.FromArgb(0x1A, 0x1C, 0x21), Unlit = Color.FromArgb(0x3A, 0x3D, 0x45), Back = Color.FromArgb(0x12, 0x13, 0x17);
        const float Margin = 12;

        Rgb[] frame = new Rgb[Protocol.LedCount];

        public KeyboardView()
        {
            MinimumSize = new Size(480, 170);
            Paint += (s, e) => Draw(e.Graphics);
        }

        /// Shows a new frame from the engine.
        public void Show(Rgb[] colours)
        {
            if (colours == null || colours.Length != Protocol.LedCount) return;
            frame = colours;
            Invalidate();
        }

        void Draw(Graphics g)
        {
            g.AntiAlias = true;
            g.Clear(Back);
            // The drawing keeps the keyboard's proportions and is centred in whatever space the window gives it.
            float scale = Math.Min((Width - 2 * Margin) / (float)Layout.Width, (Height - 2 * Margin) / (float)Layout.Height);
            if (scale <= 0) return;
            float left = (Width - (float)Layout.Width * scale) / 2, top = (Height - (float)Layout.Height * scale) / 2;
            float stroke = Math.Max(1.5f, 3.5f * scale), gap = 2 * scale;
            using (Font font = new Font(SystemFont.Default, Math.Max(7f, 15f * scale)))
            {
                foreach (Key k in Layout.Keys)
                {
                    Rgb c = frame[k.Led];
                    Color light = Math.Max(c.R, Math.Max(c.G, c.B)) < 24 ? Unlit : Color.FromArgb(c.R, c.G, c.B);
                    RectangleF cap = new RectangleF(left + (float)k.X * scale + gap, top + (float)k.Y * scale + gap,
                        (float)k.Width * scale - 2 * gap, (float)Layout.KeyHeight * scale - 2 * gap);
                    using (IGraphicsPath shape = GraphicsPath.GetRoundRect(cap, 6 * scale))
                    {
                        g.FillPath(Face, shape);
                        using (Pen pen = new Pen(light, stroke)) g.DrawPath(pen, shape);
                    }
                    if (string.IsNullOrEmpty(k.Label)) continue;
                    SizeF size = g.MeasureString(font, k.Label);
                    g.DrawText(font, light, cap.X + (cap.Width - size.Width) / 2, cap.Y + (cap.Height - size.Height) / 2, k.Label);
                }
            }
        }
    }
}
