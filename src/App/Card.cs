using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The Windows app's cards: a rounded panel a shade apart from the window, with a faint outline.
    /// The shade is a translucent layer, so it suits both the light and the dark appearance.
    sealed class Card : Drawable
    {
        readonly float radius;

        public Card(Control content, int padding = 16, float radius = 8)
        {
            this.radius = radius;
            Padding = padding;
            Content = content;
            Paint += (s, e) =>
            {
                e.Graphics.AntiAlias = true;
                RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
                using (IGraphicsPath shape = GraphicsPath.GetRoundRect(r, radius))
                {
                    e.Graphics.FillPath(Theme.Dark ? Color.FromArgb(255, 255, 255, 14) : Color.FromArgb(0, 0, 0, 8), shape);
                    using (Pen pen = new Pen(Theme.Dark ? Color.FromArgb(255, 255, 255, 20) : Color.FromArgb(0, 0, 0, 22), 1)) e.Graphics.DrawPath(pen, shape);
                }
            };
        }
    }
}
