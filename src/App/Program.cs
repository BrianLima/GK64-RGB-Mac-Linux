using System;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    static class Program
    {
        static AppSettings settings;
        static MainForm window;
        static TrayIndicator tray;

        [STAThread]
        static void Main(string[] args)
        {
            Application app = new Application(OperatingSystem.IsMacOS() ? Eto.Platforms.Mac64 : Eto.Platforms.Gtk);
            string path = AppSettings.DefaultPath;
            settings = AppSettings.Load(path);
            using (Engine engine = new Engine(settings.Current, settings.LightingOn, settings.ExitLayer, true, null, new KeyboardOpener(settings.KnownKeyboard)))
            using (KeyWatcher keys = new KeyWatcher())
            {
                // Presses are used for animation only and never stored, as on Windows.
                keys.Pressed += k => { if (Effects.UsesKeyPresses(settings.Current.Effect)) engine.KeyPressed(k); };
                window = new MainForm(settings, path, engine, keys);
                window.Menu = new MenuBar { QuitItem = new Command((s, e) => Quit()) { MenuText = "Quit GK64 RGB", Shortcut = Application.Instance.CommonModifier | Keys.Q } };
                tray = new TrayIndicator { Title = "GK64 RGB", Image = TrayImage() };
                tray.Activated += (s, e) => window.Reveal();
                BuildMenu();
                window.ProfilesChanged += BuildMenu;
                window.ModeChanged += () => tray.Title = "GK64 RGB - " + window.ModeText;
                window.Closed += (s, e) => { window.SaveNow(); tray.Hide(); app.Quit(); };
                app.Terminating += (s, e) =>
                {
                    if (engine.Saving) { e.Cancel = true; return; } // stopping halfway would leave a layer incomplete
                    window.SaveNow();
                };
                engine.Start();
                tray.Show();
                // Started with the computer: stay in the menu bar until asked for the window.
                if (Array.IndexOf(args, "--tray") >= 0) { app.MainForm = window; app.Run(); }
                else app.Run(window);
                window.SaveNow();
            } // the engine hands the keyboard back to its own lighting here
        }

        static void Quit() { window.Exiting = true; window.Close(); }

        static bool building;

        static void BuildMenu()
        {
            // Setting a tick raises the item's events on macOS, and choosing a profile builds the menu again.
            if (building) return;
            building = true;
            try
            {
                ContextMenu menu = new ContextMenu();
                menu.Items.Add(new ButtonMenuItem((s, e) => window.Reveal()) { Text = "Open GK64 RGB" });
                menu.Items.AddSeparator();
                for (int i = 0; i < settings.Profiles.Count; i++)
                {
                    int index = i;
                    menu.Items.Add(Ticked(settings.Profiles[i].Name, i == settings.Active, () => window.SelectProfile(index)));
                }
                menu.Items.AddSeparator();
                menu.Items.Add(Ticked("Live lighting", settings.LightingOn, () => window.ToggleLighting()));
                menu.Items.Add(new ButtonMenuItem((s, e) => Quit()) { Text = "Quit" });
                tray.Menu = menu;
            }
            finally { building = false; }
        }

        /// A menu item with a tick that acts only when clicked, not when the tick is set here.
        static CheckMenuItem Ticked(string text, bool ticked, Action clicked)
        {
            CheckMenuItem item = new CheckMenuItem { Text = text, Checked = ticked };
            item.Click += (s, e) => { if (!building) Application.Instance.AsyncInvoke(clicked); };
            return item;
        }

        /// A small keyboard in rainbow colors for the menu bar.
        static Bitmap TrayImage()
        {
            Bitmap b = new Bitmap(36, 36, PixelFormat.Format32bppRgba);
            using (Graphics g = new Graphics(b))
            {
                g.AntiAlias = true;
                string[] colours = { "#FF2D55", "#FF9500", "#FFD60A", "#30D158", "#0A84FF", "#BF5AF2" };
                using (IGraphicsPath outline = GraphicsPath.GetRoundRect(new RectangleF(2, 8, 32, 20), 4)) g.DrawPath(new Pen(Colors.White, 2.5f), outline);
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 6; col++)
                        g.FillRectangle(Color.Parse(colours[col]), 6 + col * 4.4f, 12 + row * 4.4f, 3, 3);
            }
            return b;
        }
    }
}
