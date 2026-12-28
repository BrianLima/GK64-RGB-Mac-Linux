using System;
using System.Collections.Generic;
using System.IO;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The app's window: connection status, the keyboard as it is lit, and the profile being edited.
    sealed class MainForm : Form
    {
        /// The Windows app's order. Its built-in effects are started from a guide page that is not here yet.
        static readonly EffectKind[] EffectOrder =
        {
            EffectKind.Solid, EffectKind.Breathing, EffectKind.Cycle, EffectKind.Rainbow, EffectKind.Wave, EffectKind.Twinkle, EffectKind.Rain,
            EffectKind.Fire, EffectKind.Ripple, EffectKind.Reactive, EffectKind.SoundBars, EffectKind.SoundPulse, EffectKind.KeyboardMic, EffectKind.Controller, EffectKind.PerKey
        };
        const int EffectColumns = 5;

        readonly string file = AppSettings.DefaultPath;
        readonly AppSettings settings;
        readonly Engine engine;

        readonly KeyboardView keyboard = new KeyboardView();
        readonly Drawable dot = new Drawable { Size = new Size(10, 10) };
        Color dotColour = Color.Parse("#A2A8B3");
        readonly Label status = new Label { VerticalAlignment = VerticalAlignment.Center };
        readonly Label mode = new Label { VerticalAlignment = VerticalAlignment.Center };
        readonly CheckBox lightingOn = new CheckBox { Text = "Live lighting" };
        readonly ListBox profiles = new ListBox { Width = 180 };
        readonly Dictionary<EffectKind, ToggleButton> effects = new Dictionary<EffectKind, ToggleButton>();
        readonly Slider brightness = new Slider { MinValue = 0, MaxValue = 100 };
        readonly Slider speed = new Slider { MinValue = 1, MaxValue = 100 };
        readonly Label brightnessValue = new Label(), speedValue = new Label();
        readonly Label note = new Label { Wrap = WrapMode.Word, TextColor = SystemColors.DisabledText };

        readonly UITimer preview = new UITimer { Interval = 1 / 30.0 };
        readonly UITimer save = new UITimer { Interval = 0.5 };
        EngineState state = EngineState.Searching;
        bool syncing; // true while the window itself sets its controls, so their change events are not taken as the user's

        public MainForm()
        {
            Title = "GK64 RGB";
            MinimumSize = new Size(760, 560);
            ClientSize = new Size(980, 680);

            settings = AppSettings.Load(file);
            engine = new Engine(settings.Current, settings.LightingOn, settings.ExitLayer);
            engine.StateChanged += (s, d) => Application.Instance.AsyncInvoke(() => ShowState(s, d));

            Content = new TableLayout
            {
                Padding = 16,
                Spacing = new Size(12, 12),
                Rows =
                {
                    StatusBar(),
                    new TableRow(keyboard) { ScaleHeight = true },
                    new TableLayout { Spacing = new Size(12, 0), Rows = { new TableRow(ProfilePanel(), new TableCell(EffectPanel(), true)) } }
                }
            };
            Menu = new MenuBar { QuitItem = new Command((s, e) => Close()) { MenuText = "Quit GK64 RGB", Shortcut = Application.Instance.CommonModifier | Keys.Q } };

            preview.Elapsed += (s, e) => keyboard.Show(engine.CurrentFrame);
            save.Elapsed += (s, e) => SaveNow();
            ShowProfiles();
            ShowProfile();
            ShowState(EngineState.Searching, "");
            engine.Start();
            preview.Start();
        }

        // ---- layout --------------------------------------------------------------------------

        Control StatusBar()
        {
            dot.Paint += (s, e) => { e.Graphics.AntiAlias = true; e.Graphics.FillEllipse(dotColour, 1, 1, 8, 8); };
            lightingOn.Checked = settings.LightingOn;
            lightingOn.CheckedChanged += (s, e) =>
            {
                if (syncing) return;
                settings.LightingOn = engine.On = lightingOn.Checked == true;
                QueueSave();
            };
            return new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows = { new TableRow(new TableCell(dot), new TableCell(status, true), new TableCell(mode), new TableCell(lightingOn)) }
            };
        }

        Control ProfilePanel()
        {
            profiles.SelectedIndexChanged += (s, e) =>
            {
                if (syncing || profiles.SelectedIndex < 0) return;
                settings.Active = profiles.SelectedIndex;
                engine.SetProfile(settings.Current);
                ShowProfile();
                QueueSave();
            };
            return new GroupBox { Text = "Profiles", Padding = 8, Content = profiles };
        }

        Control EffectPanel()
        {
            TableLayout grid = new TableLayout { Spacing = new Size(6, 6) };
            TableRow row = null;
            for (int i = 0; i < EffectOrder.Length; i++)
            {
                EffectKind kind = EffectOrder[i];
                ToggleButton b = new ToggleButton { Text = Mode.EffectNames[(int)kind] };
                b.CheckedChanged += (s, e) => { if (!syncing) ChooseEffect(kind); };
                effects[kind] = b;
                if (i % EffectColumns == 0) grid.Rows.Add(row = new TableRow());
                row.Cells.Add(new TableCell(b, true));
            }

            brightness.ValueChanged += (s, e) => ChangeLevel(l => l.Brightness = brightness.Value);
            speed.ValueChanged += (s, e) => ChangeLevel(l => l.Speed = speed.Value);
            return new GroupBox
            {
                Text = "Effect",
                Padding = 12,
                Content = new TableLayout
                {
                    Spacing = new Size(12, 10),
                    Rows =
                    {
                        grid,
                        new TableLayout
                        {
                            Spacing = new Size(16, 4),
                            Rows =
                            {
                                new TableRow(Titled("Brightness", brightnessValue), Titled("Speed", speedValue)),
                                new TableRow(new TableCell(brightness, true), new TableCell(speed, true))
                            }
                        },
                        note,
                        null
                    }
                }
            };
        }

        static Control Titled(string title, Label value)
        {
            return new TableLayout { Rows = { new TableRow(new TableCell(new Label { Text = title }, true), value) } };
        }

        // ---- showing ----------------------------------------------------------------------

        void ShowProfiles()
        {
            syncing = true;
            profiles.Items.Clear();
            foreach (Profile p in settings.Profiles) profiles.Items.Add(p.Name);
            profiles.SelectedIndex = settings.Active;
            syncing = false;
        }

        void ShowProfile()
        {
            Profile p = settings.Current;
            syncing = true;
            foreach (KeyValuePair<EffectKind, ToggleButton> e in effects) e.Value.Checked = e.Key == p.Effect;
            brightness.Value = p.Brightness;
            speed.Value = p.Speed;
            speed.Enabled = Effects.UsesSpeed(p.Effect);
            syncing = false;
            ShowLevels();
            note.Text = Effects.UsesSound(p.Effect) ? "This version cannot hear the computer's sound yet, so it shows what the profile shows when nothing is playing."
                : Effects.UsesKeyPresses(p.Effect) ? "This version cannot see key presses yet, so only the background shows."
                : p.Effect == EffectKind.Controller ? "This version does not read game controllers yet."
                : "";
            ShowMode();
        }

        void ShowLevels()
        {
            brightnessValue.Text = brightness.Value + "%";
            speedValue.Text = speed.Enabled ? speed.Value.ToString() : "";
        }

        void ShowMode() { mode.Text = Mode.Describe(state, engine.Layer, settings.Current.Effect); }

        /// The Windows app's wording, so that both read the same.
        void ShowState(EngineState s, string detail)
        {
            state = s;
            ShowMode();
            string colour = "#E0A030";
            switch (s)
            {
                case EngineState.Running: status.Text = "GK64 connected"; colour = "#3DD68C"; break;
                case EngineState.Off: status.Text = "Live lighting is off. The keyboard is using its own saved lighting."; colour = "#A2A8B3"; break;
                case EngineState.LayerSwitched: status.Text = "You switched layers on the keyboard, so live lighting stopped. Turn it on here or switch back to the live layer to resume."; break;
                case EngineState.Unsupported: status.Text = "This keyboard is a different version (" + detail + ") that the app doesn't support."; break;
                case EngineState.Failed: status.Text = "Reconnecting. If this continues, close other keyboard lighting apps. (" + detail + ")"; break;
                default: status.Text = "Keyboard not found. Connect it with the USB cable."; break;
            }
            status.ToolTip = status.Text;
            dotColour = Color.Parse(colour);
            dot.Invalidate();
            // Layer shortcuts on the keyboard pause and resume live lighting for now only; the saved preference stays as it is.
            if (s != EngineState.LayerSwitched && s != EngineState.Running) return;
            syncing = true; lightingOn.Checked = engine.On; syncing = false;
        }

        // ---- changing ---------------------------------------------------------------------

        void ChooseEffect(EffectKind kind)
        {
            if (settings.Current.Effect != kind) settings.Current.SwitchEffect(kind);
            engine.SetProfile(settings.Current);
            ShowProfile(); // also puts the button back on if the selected one was clicked again
            QueueSave();
        }

        void ChangeLevel(Action<Levels> change)
        {
            if (syncing) return;
            settings.Current.ChangeLevels(settings.Current.Effect, change);
            engine.SetProfile(settings.Current);
            ShowLevels();
            QueueSave();
        }

        void QueueSave() { save.Stop(); save.Start(); }

        void SaveNow()
        {
            save.Stop();
            try { settings.Save(file); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { status.Text = "Could not save the settings: " + e.Message; }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (engine.Saving) { e.Cancel = true; return; } // stopping halfway would leave a layer incomplete
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            preview.Stop();
            SaveNow();
            engine.Dispose(); // hands the keyboard back to its own lighting
            base.OnClosed(e);
            Application.Instance.Quit();
        }
    }
}
