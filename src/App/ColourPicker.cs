using System;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The Windows app's color card: a saturation and brightness square for the current hue, a hue strip beside it,
    /// the color with its hex code below, and a row of ready-made colors.
    sealed class ColourPicker : Panel
    {
        /// The Windows app's ready-made colors, in its order.
        static readonly string[] SwatchColours = { "#FF0000", "#FF6A00", "#FFD500", "#00FF40", "#00E5FF", "#0050FF", "#8A00FF", "#FF0090", "#FFFFFF" };

        /// Raised as the user changes the color, many times a second while dragging, so the keyboard follows live.
        /// Not raised when Value is set from code.
        public event Action<Rgb> ValueChanged;

        // Hue is kept apart from the color: black and greys have no hue, and dragging through them must not lose it.
        double hue, sat = 1, val = 1;
        Rgb value = new Rgb(255, 0, 0);
        bool syncing; // true while the picker writes the hex box itself, so that is not taken as typing

        readonly Drawable square = new Drawable { MinimumSize = new Size(160, 120), Cursor = Cursors.Crosshair };
        readonly Drawable strip = new Drawable { Size = new Size(20, -1), MinimumSize = new Size(20, 120), Cursor = Cursors.Pointer };
        readonly Drawable current = new Drawable { Size = new Size(34, -1), MinimumSize = new Size(34, 22) };
        readonly TextBox hex = new TextBox { MaxLength = 7, PlaceholderText = "#RRGGBB" };

        public ColourPicker()
        {
            square.Paint += (s, e) => DrawSquare(e.Graphics);
            strip.Paint += (s, e) => DrawStrip(e.Graphics);
            current.Paint += (s, e) => DrawSwatch(e.Graphics, current, value, Theme.Stroke);
            DragArea(square, (x, y) => { sat = x; val = 1 - y; Picked(Colour.FromHsv(hue, sat, val)); });
            DragArea(strip, (x, y) => { hue = Math.Min(y, 0.9999); Picked(Colour.FromHsv(hue, sat, val)); });
            hex.TextChanged += (s, e) =>
            {
                Rgb c;
                if (syncing || !Colour.TryParse(hex.Text, out c)) return; // anything else waits for more typing
                Take(c);
                Picked(c, false);
            };
            // Leaving the box or pressing Return puts back the code of the color shown, also after something invalid.
            hex.LostFocus += (s, e) => ShowHex();
            hex.KeyDown += (s, e) => { if (e.Key == Keys.Enter) { ShowHex(); e.Handled = true; } };

            TableRow swatchRow = new TableRow();
            foreach (string s in SwatchColours) swatchRow.Cells.Add(Swatch(Colour.Parse(s)));
            swatchRow.Cells.Add(null); // the rest of the width stays empty

            Content = new TableLayout
            {
                Spacing = new Size(0, 10),
                Rows =
                {
                    new TableRow(new TableLayout { Spacing = new Size(10, 0), Rows = { new TableRow(new TableCell(square, true), strip) } }) { ScaleHeight = true },
                    new TableLayout { Spacing = new Size(8, 0), Rows = { new TableRow(current, new TableCell(hex, true)) } },
                    new TableLayout(swatchRow) { Spacing = new Size(5, 0) }
                }
            };
            ShowHex();
        }

        /// The color shown. Setting it raises no event, so the window can show a profile's color without it echoing back.
        public Rgb Value
        {
            get { return value; }
            set { Take(value); this.value = value; ShowColour(); }
        }

        // ---- changing ---------------------------------------------------------------------

        /// Moves the square and strip to a color from elsewhere. A grey keeps the hue, black keeps hue and saturation.
        void Take(Rgb c)
        {
            double h, s, v;
            Colour.ToHsv(c, out h, out s, out v);
            if (v > 0)
            {
                if (s > 0) hue = h;
                sat = s;
            }
            val = v;
        }

        void Picked(Rgb c, bool showHex = true)
        {
            bool changed = c.R != value.R || c.G != value.G || c.B != value.B;
            value = c;
            if (showHex) ShowColour(); else Redraw();
            if (changed && ValueChanged != null) ValueChanged(c);
        }

        void ShowColour() { Redraw(); ShowHex(); }

        void Redraw() { square.Invalidate(); strip.Invalidate(); current.Invalidate(); }

        void ShowHex()
        {
            syncing = true;
            hex.Text = Colour.ToHex(value);
            syncing = false;
        }

        // ---- drawing ----------------------------------------------------------------------

        void DrawSquare(Graphics g)
        {
            g.AntiAlias = true;
            float w = square.Width, h = square.Height;
            using (IGraphicsPath shape = GraphicsPath.GetRoundRect(new RectangleF(0, 0, w, h), 4))
            {
                g.SetClip(shape);
                // The hue at full strength, washed to white towards the left and darkened to black towards the bottom.
                g.FillRectangle(ToColor(Colour.FromHsv(hue, 1, 1)), 0, 0, w, h);
                using (LinearGradientBrush white = new LinearGradientBrush(Colors.White, new Color(1, 1, 1, 0), new PointF(0, 0), new PointF(w, 0)))
                    g.FillRectangle(white, 0, 0, w, h);
                using (LinearGradientBrush black = new LinearGradientBrush(new Color(0, 0, 0, 0), Colors.Black, new PointF(0, 0), new PointF(0, h)))
                    g.FillRectangle(black, 0, 0, w, h);
                g.ResetClip();
            }
            float x = (float)(sat * w), y = (float)((1 - val) * h);
            using (Pen pen = new Pen(Colors.White, 2)) g.DrawEllipse(pen, x - 6, y - 6, 12, 12); // a 14 pixel ring, as in Windows
        }

        static readonly Color[] HueStops = { Colors.Red, Colors.Yellow, Colors.Lime, Colors.Cyan, Colors.Blue, Colors.Magenta, Colors.Red };

        void DrawStrip(Graphics g)
        {
            g.AntiAlias = true;
            float w = strip.Width, h = strip.Height;
            using (IGraphicsPath shape = GraphicsPath.GetRoundRect(new RectangleF(0, 0, w, h), 4))
            {
                g.SetClip(shape);
                float step = h / 6;
                for (int i = 0; i < 6; i++)
                    using (LinearGradientBrush b = new LinearGradientBrush(HueStops[i], HueStops[i + 1], new PointF(0, i * step), new PointF(0, (i + 1) * step)))
                        g.FillRectangle(b, 0, i * step, w, step + (i < 5 ? 1 : 0));
                g.ResetClip();
            }
            // A white bar with a dark edge marks the hue, readable on every color of the strip.
            float y = (float)(hue * h) - 2;
            g.AntiAlias = false;
            g.FillRectangle(Colors.White, 0, y, w, 4);
            using (Pen pen = new Pen(Colors.Black, 1)) g.DrawRectangle(pen, 0.5f, y + 0.5f, w - 1, 3);
        }

        static void DrawSwatch(Graphics g, Drawable on, Rgb c, Color edge)
        {
            g.AntiAlias = true;
            using (IGraphicsPath shape = GraphicsPath.GetRoundRect(new RectangleF(0.5f, 0.5f, on.Width - 1, on.Height - 1), 4))
            {
                g.FillPath(ToColor(c), shape);
                using (Pen pen = new Pen(edge, 1)) g.DrawPath(pen, shape);
            }
        }

        /// A ready-made color: a 24 pixel square that picks its color when clicked.
        Control Swatch(Rgb c)
        {
            Drawable d = new Drawable { Size = new Size(24, 24), Cursor = Cursors.Pointer, ToolTip = Colour.ToHex(c) };
            Color edge = Color.FromArgb(0x80, 0x80, 0x80, 0x40); // the Windows app's grey edge, visible around white on light and black on dark
            d.Paint += (s, e) => DrawSwatch(e.Graphics, d, c, edge);
            d.MouseUp += (s, e) =>
            {
                if (e.Buttons != MouseButtons.Primary || !new RectangleF(0, 0, d.Width, d.Height).Contains(e.Location)) return;
                Take(c);
                Picked(c);
            };
            return d;
        }

        /// Reports where the pointer is, as fractions of the area, from the press until the release, also outside the area.
        /// macOS and GTK keep sending the pointer to the control that was pressed; Eto's CaptureMouse is not used because
        /// on macOS it kept taking later clicks meant for other controls.
        static void DragArea(Drawable area, Action<double, double> moved)
        {
            bool dragging = false;
            Action<PointF> report = p => moved(Clamp01(p.X / Math.Max(1, area.Width)), Clamp01(p.Y / Math.Max(1, area.Height)));
            area.MouseDown += (s, e) =>
            {
                if (e.Buttons != MouseButtons.Primary) return;
                dragging = true;
                report(e.Location);
                e.Handled = true;
            };
            area.MouseMove += (s, e) => { if (dragging) report(e.Location); };
            area.MouseUp += (s, e) =>
            {
                if (!dragging) return;
                dragging = false;
                e.Handled = true;
            };
        }

        static double Clamp01(double x) { return Math.Max(0, Math.Min(1, x)); }

        static Color ToColor(Rgb c) { return Color.FromArgb(c.R, c.G, c.B); }

        protected override void OnThemeChanged(EventArgs e) { Redraw(); base.OnThemeChanged(e); }
    }
}
