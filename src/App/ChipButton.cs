using System;
using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The Windows app's choice button, used for effects, directions and colour targets: a rounded box that fills
    /// with the accent color when chosen. Drawn by hand because native toggle buttons look different on each system.
    class ChipButton : Drawable
    {
        // The Windows style's padding (10,4,10,5) plus its 1 pixel outline, and its corner.
        protected const float PadX = 11, PadTop = 5, PadBottom = 6, Corner = 4;

        string text = "";
        bool chosen, hovering, pressing, focusRing;

        /// Raised when the chip is clicked or activated with Space or Return. Choosing it is up to the caller (see ChipGroup).
        public event EventHandler<EventArgs> Click;

        public ChipButton() : base(false)
        {
            CanFocus = true;
            Font = SystemFonts.Default();
            UpdateSize();
        }

        public ChipButton(string text) : this() { Text = text; }

        public string Text
        {
            get { return text; }
            set { text = value ?? ""; UpdateSize(); Invalidate(); }
        }

        /// Shown as chosen. Setting it raises no event, so the window can show its settings without them echoing back.
        public bool Checked
        {
            get { return chosen; }
            set { if (chosen == value) return; chosen = value; Invalidate(); }
        }

        public Font Font { get; set; }

        /// The size of what is inside the padding. A chip with other content overrides this and DrawContent.
        protected virtual SizeF ContentSize() { return Font.MeasureString(text); }

        protected virtual void DrawContent(Graphics g, RectangleF inside, Color colour)
        {
            SizeF size = Font.MeasureString(text);
            g.DrawText(Font, colour, inside.X + (inside.Width - size.Width) / 2, inside.Y + (inside.Height - size.Height) / 2, text);
        }

        /// The chip asks for its content's size; a layout can still stretch it.
        protected void UpdateSize()
        {
            SizeF s = ContentSize();
            MinimumSize = new Size((int)Math.Ceiling(s.Width + 2 * PadX), (int)Math.Ceiling(s.Height + PadTop + PadBottom));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.AntiAlias = true;
            float opacity = Enabled ? 1 : 0.4f; // the Windows app's disabled look
            Color accent = Theme.Accent, back, edge, fore;
            if (chosen)
            {
                // Like the Windows accent button: slightly see-through while the pointer is on it or it is held.
                float a = pressing ? 0.8f : hovering ? 0.9f : 1;
                back = edge = Theme.Faded(accent, a);
                fore = Theme.OnAccent;
            }
            else
            {
                back = pressing ? Theme.Pressed : hovering ? Theme.Hover : Theme.Fill;
                edge = Theme.Stroke;
                fore = pressing ? Theme.Muted : Theme.Text;
            }
            back = Theme.Faded(back, opacity); edge = Theme.Faded(edge, opacity); fore = Theme.Faded(fore, opacity);

            // Half a pixel in, so the 1 pixel outline lands on whole pixels.
            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (IGraphicsPath shape = GraphicsPath.GetRoundRect(box, Corner))
            {
                g.FillPath(back, shape);
                using (Pen pen = new Pen(edge, 1)) g.DrawPath(pen, shape);
            }
            DrawContent(g, new RectangleF(PadX, PadTop, Width - 2 * PadX, Height - PadTop - PadBottom), fore);

            // Keyboard focus only, as in Windows: an outline in the text colour, inside the chip since it cannot draw outside.
            if (focusRing && HasFocus && Enabled)
                using (IGraphicsPath ring = GraphicsPath.GetRoundRect(new RectangleF(1, 1, Width - 2, Height - 2), Corner))
                using (Pen pen = new Pen(chosen ? fore : Theme.Text, 2))
                    g.DrawPath(pen, ring);
        }

        // ---- pointer and keyboard ------------------------------------------------------------

        protected override void OnMouseEnter(MouseEventArgs e) { hovering = true; Invalidate(); base.OnMouseEnter(e); }

        protected override void OnMouseLeave(MouseEventArgs e) { hovering = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Buttons != MouseButtons.Primary) return;
            pressing = true;
            focusRing = false; // focus taken by a click shows no outline
            if (CanFocus && !HasFocus) Focus();
            Invalidate();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressing) return;
            // While held, the chip looks pressed only with the pointer on it, as a button does.
            bool inside = new RectangleF(0, 0, Width, Height).Contains(e.Location);
            if (inside != hovering) { hovering = inside; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!pressing) return;
            pressing = false;
            bool inside = new RectangleF(0, 0, Width, Height).Contains(e.Location);
            hovering = inside;
            Invalidate();
            if (inside && Enabled) OnClick();
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            focusRing = !pressing; // reached with Tab rather than a click
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || !Enabled || e.Modifiers != Keys.None) return;
            // The character as well as the key, since Eto on macOS does not always name the Return key.
            if (e.Key == Keys.Space || e.Key == Keys.Enter || e.KeyChar == ' ' || e.KeyChar == '\r')
            {
                focusRing = true;
                OnClick();
                e.Handled = true;
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) hovering = pressing = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnThemeChanged(EventArgs e) { Invalidate(); base.OnThemeChanged(e); }

        protected virtual void OnClick() { if (Click != null) Click(this, EventArgs.Empty); }
    }

    /// A chip for a palette of colours: a strip of the palette above its name, like the Windows app's Colors card.
    class PaletteChip : ChipButton
    {
        // The Windows tile: a 104 by 28 strip with rounded corners, 4 above it and 6 between it and the name.
        const float StripWidth = 104, StripHeight = 28, StripTop = 4, StripGap = 6, StripCorner = 3;
        const int Steps = 24;

        readonly Func<double, Rgb> colourAt;

        /// colourAt gives the palette's colour at each position from 0 to 1.
        public PaletteChip(string text, Func<double, Rgb> colourAt)
        {
            this.colourAt = colourAt;
            Text = text;
        }

        public PaletteChip(Palette palette) : this(palette.ToString(), t => Palettes.At(palette, t)) { }

        protected override SizeF ContentSize()
        {
            SizeF label = Font.MeasureString(Text);
            return new SizeF(Math.Max(StripWidth, label.Width), StripTop + StripHeight + StripGap + label.Height);
        }

        protected override void DrawContent(Graphics g, RectangleF inside, Color colour)
        {
            if (colourAt == null) return;
            SizeF label = Font.MeasureString(Text);
            float width = Math.Min(StripWidth, inside.Width);
            float top = inside.Y + (inside.Height - (StripTop + StripHeight + StripGap + label.Height)) / 2 + StripTop;
            RectangleF strip = new RectangleF(inside.X + (inside.Width - width) / 2, top, width, StripHeight);
            DrawStrip(g, strip, colourAt, Enabled ? 1 : 0.4f);
            g.DrawText(Font, colour, inside.X + (inside.Width - label.Width) / 2, strip.Bottom + StripGap, Text);
        }

        /// Blends between 25 samples of the palette, as the Windows app's gradient does.
        static void DrawStrip(Graphics g, RectangleF strip, Func<double, Rgb> colourAt, float opacity)
        {
            using (IGraphicsPath shape = GraphicsPath.GetRoundRect(strip, StripCorner))
            {
                g.SetClip(shape);
                float step = strip.Width / Steps;
                for (int i = 0; i < Steps; i++)
                {
                    Color a = Theme.Faded(ToColor(colourAt(i / (double)Steps)), opacity), b = Theme.Faded(ToColor(colourAt((i + 1) / (double)Steps)), opacity);
                    float x = strip.X + i * step;
                    // Each piece overlaps the next by a pixel, so no seams show between them.
                    using (LinearGradientBrush brush = new LinearGradientBrush(a, b, new PointF(x, 0), new PointF(x + step, 0)))
                        g.FillRectangle(brush, x, strip.Y, step + (i < Steps - 1 ? 1 : 0), strip.Height);
                }
            }
            g.ResetClip();
        }

        static Color ToColor(Rgb c) { return Color.FromArgb(c.R, c.G, c.B); }
    }

    /// Keeps exactly one of a set of chips chosen, like a group of radio buttons.
    sealed class ChipGroup
    {
        readonly List<ChipButton> chips = new List<ChipButton>();

        /// Raised when a click chooses a different chip; not when Selected is set from code.
        public event Action<ChipButton> Changed;

        public IReadOnlyList<ChipButton> Chips { get { return chips; } }

        public ChipGroup(params ChipButton[] chips) { foreach (ChipButton c in chips) Add(c); }

        public ChipButton Add(ChipButton chip)
        {
            chips.Add(chip);
            chip.Click += (s, e) =>
            {
                if (chip.Checked) return; // clicking the chosen one again changes nothing
                Selected = chip;
                if (Changed != null) Changed(chip);
            };
            return chip;
        }

        /// The chosen chip, or null for none. Setting it raises no event.
        public ChipButton Selected
        {
            get { return chips.Find(c => c.Checked); }
            set { foreach (ChipButton c in chips) c.Checked = c == value; }
        }

        public int SelectedIndex
        {
            get { return chips.FindIndex(c => c.Checked); }
            set { Selected = value >= 0 && value < chips.Count ? chips[value] : null; }
        }
    }
}
