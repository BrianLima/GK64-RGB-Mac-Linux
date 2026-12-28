using Eto.Drawing;

namespace Gk64Rgb.App
{
    /// The colors of the Windows app's style, for the window's own controls in dark and light appearance.
    /// They are read each time something is drawn, so a change of appearance takes effect at the next paint.
    static class Theme
    {
        /// The system's text is light in dark appearance and dark in light appearance, on macOS and on Linux themes alike.
        public static bool Dark { get { return Luminance(SystemColors.ControlText) > 0.5; } }

        /// Background of a control: mostly see-through, so it sits on whatever is behind it like the Windows app's.
        public static Color Fill { get { return Dark ? Color.FromArgb(255, 255, 255, 0x0F) : Color.FromArgb(255, 255, 255, 0xB3); } }
        public static Color Hover { get { return Dark ? Color.FromArgb(255, 255, 255, 0x18) : Color.FromArgb(0xF9, 0xF9, 0xF9, 0x80); } }
        public static Color Pressed { get { return Dark ? Color.FromArgb(255, 255, 255, 0x08) : Color.FromArgb(0xF9, 0xF9, 0xF9, 0x4D); } }
        /// The 1 pixel outline of a control.
        public static Color Stroke { get { return Dark ? Color.FromArgb(255, 255, 255, 0x18) : Color.FromArgb(0, 0, 0, 0x1F); } }
        /// Panels that group controls, a shade lighter than the window in dark appearance.
        public static Color Card { get { return Dark ? Color.FromArgb(255, 255, 255, 0x0D) : Color.FromArgb(255, 255, 255, 0xB3); } }
        public static Color CardStroke { get { return Dark ? Color.FromArgb(0, 0, 0, 0x19) : Color.FromArgb(0, 0, 0, 0x0F); } }
        /// Text, as the system's labels have it, so drawn text matches the native text around it.
        public static Color Text { get { return SystemColors.ControlText; } }
        public static Color Muted { get { return Dark ? Color.FromArgb(255, 255, 255, 0xC5) : Color.FromArgb(0, 0, 0, 0x9E); } }

        /// The user's accent color, for what is selected.
        public static Color Accent
        {
            get
            {
                Color c = SystemColors.Highlight;
                return c.A < 0.5f ? Color.FromArgb(0x0A, 0x84, 0xFF) : new Color(c, 1); // a theme with no accent gets the macOS blue
            }
        }

        /// Black or white, whichever reads better on the accent: macOS accents mostly want white, light ones such as yellow want black.
        public static Color OnAccent { get { return Luminance(Accent) > 0.6 ? Colors.Black : Colors.White; } }

        /// The same color with its opacity multiplied, for disabled controls.
        public static Color Faded(Color c, float opacity) { return new Color(c, c.A * opacity); }

        static double Luminance(Color c) { return 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B; }
    }
}
