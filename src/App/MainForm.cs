using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// The app's window, laid out and behaving like the Windows app's: connection status, the keyboard as it is lit,
    /// and the profile, effect and color cards, with pages for settings, saving to the keyboard and the keyboard's own shortcuts.
    sealed class MainForm : Form
    {
        /// The Windows app's order. Built-in effects are started from the guide page and listed only while in use;
        /// controllers are not supported here, so a profile set to them on Windows shows that effect the same way.
        static readonly EffectKind[] EffectOrder =
        {
            EffectKind.Solid, EffectKind.Breathing, EffectKind.Cycle, EffectKind.Rainbow, EffectKind.Wave, EffectKind.Twinkle, EffectKind.Rain,
            EffectKind.Fire, EffectKind.Ripple, EffectKind.Reactive, EffectKind.SoundBars, EffectKind.SoundPulse, EffectKind.KeyboardMic, EffectKind.Controller, EffectKind.PerKey,
            EffectKind.BuiltInSingleKey, EffectKind.BuiltInAurora, EffectKind.BuiltInRipple
        };
        static readonly EffectKind[] BuiltInOrder = { EffectKind.BuiltInSingleKey, EffectKind.BuiltInAurora, EffectKind.BuiltInRipple, EffectKind.KeyboardMic };

        readonly string file;
        readonly AppSettings settings;
        readonly Engine engine;
        public bool Exiting;
        public event Action ProfilesChanged, ModeChanged;

        // header
        readonly Button back = new Button { Text = "\u2190", Width = 36, ToolTip = "Back" };
        readonly Drawable dot = new Drawable { Size = new Size(10, 10) };
        Color dotColour = Color.Parse("#A2A8B3");
        readonly Label status = new Label { VerticalAlignment = VerticalAlignment.Center };
        readonly Label mode = new Label { VerticalAlignment = VerticalAlignment.Center, Font = SystemFonts.Bold() };
        readonly CheckBox lightingOn = new CheckBox { Text = "Live lighting" };
        readonly Button openGuide = new Button { Text = "\u2328\uFE0E", Width = 36, ToolTip = "Built-in effects and hotkeys" };
        readonly Button openSettings = new Button { Text = "\u2699\uFE0E", Width = 36, ToolTip = "Settings" };
        readonly Panel page = new Panel();
        string shownPage;
        Control mainPage, settingsPage, keyboardPage, guidePage;

        // keyboard and profiles
        readonly KeyboardView keyboard = new KeyboardView();
        readonly ListBox profiles = new ListBox();
        readonly TextBox profileName = new TextBox();
        readonly Button duplicate = new Button { Text = "Duplicate" }, delete = new Button { Text = "Delete" }, openKeyboard = new Button { Text = "Save to keyboard" };

        // effect card
        readonly Dictionary<EffectKind, ChipButton> effects = new Dictionary<EffectKind, ChipButton>();
        readonly Flow effectGrid = new Flow();
        string effectsShown;
        readonly Slider brightness = new Slider { MinValue = 0, MaxValue = 100 }, second = new Slider();
        readonly Label brightnessValue = Muted(""), secondLabel = new Label(), secondValue = Muted("");
        readonly Slider[] ranges = new Slider[3];
        readonly Label[] rangeValues = new Label[3];
        Stack effectBody, secondColumn, colourBody;
        Control speedPanel, rangePanel, paintPanel, paintHint, directionPanel, autoPanel, sourcePanel, quietPanel;
        readonly Dictionary<Direction, ChipButton> directions = new Dictionary<Direction, ChipButton>();
        readonly CheckBox autoSensitivity = new CheckBox { Text = "Automatic sensitivity" };
        readonly EffectChoice colourChoices = new EffectChoice("Own colors", ColourLayer.Choices), quietChoices = new EffectChoice("Nothing", QuietFallback.Choices);
        readonly Label limitation = Note("");

        // color card
        readonly Label colourHeading = Heading("Color");
        readonly ChipButton targetMain = new ChipButton("Main"), targetBack = new ChipButton("Background");
        Control targetPanel, palettePanel;
        readonly Dictionary<Palette, ChipButton> palettes = new Dictionary<Palette, ChipButton>();
        readonly ColourPicker picker = new ColourPicker();
        readonly Label noColour = Note("");

        // pages
        readonly CheckBox autoStart = new CheckBox { Text = "Start with the computer" }, closeToTray = new CheckBox { Text = "Keep running in the menu bar when closed" };
        readonly Dictionary<int, ChipButton> exitLayers = new Dictionary<int, ChipButton>();
        readonly Label saveWhat = new Label { Font = SystemFonts.Bold() }, saveNote = Note(""), saveStatus = new Label { Wrap = WrapMode.Word };
        readonly ProgressBar saveProgress = new ProgressBar { MinValue = 0, MaxValue = 1000, Visible = false };
        sealed class SaveRow { public int Layer; public Label Holds; public Button Save, Edit; }
        readonly List<SaveRow> saveRows = new List<SaveRow>();

        readonly UITimer preview = new UITimer { Interval = 0.04 };
        readonly UITimer save = new UITimer { Interval = 0.4 };
        EngineState state = EngineState.Searching;
        int ticks;
        bool syncing; // true while the window itself sets its controls, so their change events are not taken as the user's

        readonly KeyWatcher keys;

        /// keys may be null, and then key presses are not shown.
        public MainForm(AppSettings settings, string file, Engine engine, KeyWatcher keys = null)
        {
            this.settings = settings; this.file = file; this.engine = engine; this.keys = keys;
            Title = "GK64 RGB";
            MinimumSize = new Size(940, 700);
            ClientSize = new Size(1040, 790);

            mainPage = MainPage();
            settingsPage = SettingsPage();
            keyboardPage = KeyboardPage();
            guidePage = GuidePage();
            Content = new TableLayout
            {
                Padding = new Padding(20, 14, 20, 18),
                Spacing = new Size(0, 12),
                Rows = { Header(), new TableRow(page) { ScaleHeight = true } }
            };

            engine.StateChanged += (s, d) => Application.Instance.AsyncInvoke(() => ShowState(s, d));
            preview.Elapsed += (s, e) =>
            {
                keyboard.Show(engine.CurrentFrame);
                if (++ticks % 25 == 0) ShowLimitation(); // a missing permission may be granted while the app runs
            };
            save.Elapsed += (s, e) => SaveNow();
            Shown += (s, e) => preview.Start();
            ShowPage(null);
            RefreshProfiles();
            ShowState(EngineState.Searching, "");
        }

        // ---- small builders ---------------------------------------------------------------

        static Label Heading(string text) { return new Label { Text = text, Font = SystemFonts.Bold() }; }
        static Label Muted(string text) { return new Label { Text = text, TextColor = SystemColors.DisabledText }; }
        static Label Note(string text) { return new Label { Text = text, Wrap = WrapMode.Word, TextColor = SystemColors.DisabledText }; }
        static Label PageTitle(string text) { return new Label { Text = text, Font = SystemFonts.Bold(22) }; }

        ChipButton NewChip(string text, Action chosen) { return Chosen(new ChipButton(text), chosen); }

        /// SyncControls then marks the chip that matches the profile, as the Windows radio buttons do.
        ChipButton Chosen(ChipButton c, Action chosen)
        {
            c.Click += (s, e) => { if (syncing) return; chosen(); SyncControls(); };
            return c;
        }

        static Control Row(params Control[] items)
        {
            StackLayout s = new StackLayout { Orientation = Orientation.Horizontal, Spacing = 6, VerticalContentAlignment = VerticalAlignment.Center };
            foreach (Control c in items) s.Items.Add(c);
            return s;
        }

        static Control Column(int spacing, params Control[] items)
        {
            StackLayout s = new StackLayout { Spacing = spacing, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            foreach (Control c in items) s.Items.Add(c);
            return s;
        }

        /// A label with its value at the right, above a slider.
        static Control Titled(Control title, Label value, Slider slider)
        {
            return new TableLayout { Spacing = new Size(0, 4), Rows = { new TableLayout { Rows = { new TableRow(new TableCell(title, true), value) } }, slider } };
        }

        /// A setting row of the Windows settings page: title and note at the left, the control at the right.
        static Control SettingCard(string title, string note, Control control)
        {
            Control text = note == null ? (Control)new Label { Text = title } : Column(2, new Label { Text = title }, Note(note));
            return new Card(new TableLayout { Spacing = new Size(16, 0), Rows = { new TableRow(new TableCell(text, true), control) } }, 14, 4);
        }

        // ---- header and pages -------------------------------------------------------------

        Control Header()
        {
            back.Click += (s, e) => ShowPage(null);
            openGuide.Click += (s, e) => ShowPage("guide");
            openSettings.Click += (s, e) => ShowPage("settings");
            dot.Paint += (s, e) => { e.Graphics.AntiAlias = true; e.Graphics.FillEllipse(dotColour, 1, 1, 8, 8); };
            lightingOn.Checked = settings.LightingOn;
            lightingOn.CheckedChanged += (s, e) =>
            {
                if (syncing) return;
                settings.LightingOn = engine.On = lightingOn.Checked == true;
                QueueSave();
                if (ProfilesChanged != null) ProfilesChanged();
            };
            return new TableLayout
            {
                Spacing = new Size(8, 0),
                Rows = { new TableRow(back, dot, new TableCell(status, true), Muted("Mode"), mode, new Label { Width = 12 }, lightingOn, new Label { Width = 4 }, openGuide, openSettings) }
            };
        }

        /// Shows a page in place of the main controls, or the main controls again for null.
        public void ShowPage(string name)
        {
            back.Visible = name != null;
            openGuide.Enabled = name != "guide" && !engine.Saving;
            openSettings.Enabled = name != "settings" && !engine.Saving;
            if (name != shownPage || page.Content == null)
            {
                shownPage = name;
                page.Content = name == "settings" ? settingsPage : name == "keyboard" ? keyboardPage : name == "guide" ? guidePage : mainPage;
                Scrollable scroll = page.Content as Scrollable;
                if (scroll != null) Application.Instance.AsyncInvoke(() => scroll.ScrollPosition = new Point(0, 0)); // once laid out
                SyncControls();
            }
            RefreshSaveRows();
        }

        Control MainPage()
        {
            keyboard.Painted += (k, erase) =>
            {
                if (erase) settings.Current.Keys.Remove(k.Id); else settings.Current.Keys[k.Id] = settings.Current.Color;
                Changed();
            };
            return new TableLayout
            {
                Spacing = new Size(0, 14),
                Rows =
                {
                    new TableRow(keyboard) { ScaleHeight = true },
                    new TableLayout { Spacing = new Size(14, 0), Rows = { new TableRow(new TableCell(ProfilesCard()), new TableCell(EffectCard(), true), new TableCell(ColourCard())) } }
                }
            };
        }

        // ---- profiles card ----------------------------------------------------------------

        Control ProfilesCard()
        {
            profiles.SelectedIndexChanged += (s, e) => { if (!syncing && profiles.SelectedIndex >= 0) SelectProfile(profiles.SelectedIndex); };
            profileName.LostFocus += (s, e) => Rename(profileName.Text);
            profileName.KeyDown += (s, e) => { if (e.Key == Keys.Enter) { Rename(profileName.Text); e.Handled = true; } };
            duplicate.Click += (s, e) =>
            {
                Profile p = settings.Current.Clone();
                p.Name += " copy";
                settings.Profiles.Insert(settings.Active + 1, p);
                SelectProfile(settings.Active + 1);
                profileName.Focus(); profileName.SelectAll();
            };
            delete.Click += (s, e) =>
            {
                if (settings.Profiles.Count < 2) return;
                if (!Ask("Delete profile?", "This deletes \u201C" + settings.Current.Name + "\u201D from the app.")) return;
                settings.Profiles.RemoveAt(settings.Active);
                SelectProfile(Math.Min(settings.Active, settings.Profiles.Count - 1));
            };
            openKeyboard.Click += (s, e) => { saveStatus.Text = ""; ShowPage("keyboard"); };
            return new Card(new TableLayout
            {
                Width = 230,
                Spacing = new Size(6, 8),
                Rows =
                {
                    Heading("Profiles"),
                    new TableRow(profiles) { ScaleHeight = true },
                    profileName,
                    new TableLayout { Spacing = new Size(6, 0), Rows = { new TableRow(new TableCell(duplicate, true), new TableCell(delete, true)) } },
                    openKeyboard
                }
            });
        }

        public void SelectProfile(int index)
        {
            settings.Active = index;
            Changed();
            RefreshProfiles();
            RefreshSaveRows();
        }

        void Rename(string name)
        {
            name = name.Trim();
            if (name.Length == 0 || name == settings.Current.Name) { profileName.Text = settings.Current.Name; return; }
            settings.Current.Name = name;
            QueueSave();
            syncing = true;
            profiles.Items[settings.Active].Text = name;
            profiles.Invalidate();
            syncing = false;
            if (ProfilesChanged != null) ProfilesChanged();
        }

        void RefreshProfiles()
        {
            syncing = true;
            profiles.Items.Clear();
            foreach (Profile p in settings.Profiles) profiles.Items.Add(p.Name);
            profiles.SelectedIndex = settings.Active;
            syncing = false;
            SyncControls();
            if (ProfilesChanged != null) ProfilesChanged();
        }

        // ---- effect card ------------------------------------------------------------------

        Control EffectCard()
        {
            foreach (EffectKind each in EffectOrder)
            {
                EffectKind kind = each;
                effects[kind] = NewChip(Mode.EffectNames[(int)kind], () => { if (settings.Current.Effect != kind) { settings.Current.SwitchEffect(kind); Changed(); } });
            }
            foreach (Direction each in Enum.GetValues(typeof(Direction)))
            {
                Direction d = each;
                directions[d] = NewChip(d.ToString(), () => { settings.Current.RainbowDirection = d; Changed(); });
            }

            brightness.ValueChanged += (s, e) => { if (!syncing) { settings.Current.Brightness = brightness.Value; Changed(); ShowValues(); } };
            second.ValueChanged += (s, e) =>
            {
                if (syncing) return;
                if (Averaging) settings.Current.AverageSeconds = second.Value;
                else if (KeyboardMic) settings.Current.MicSensitivity = second.Value - 1;
                else settings.Current.Speed = second.Value;
                Changed(); ShowValues();
            };
            autoSensitivity.CheckedChanged += (s, e) => { if (!syncing) { settings.Current.AutoSensitivity = autoSensitivity.Checked == true; Changed(); SyncControls(); } };
            colourChoices.Chosen += v => { settings.Current.ColoursNow = v; Changed(); SyncControls(); };
            quietChoices.Chosen += v => { settings.Current.QuietNow = v; Changed(); SyncControls(); };
            colourChoices.Syncing = quietChoices.Syncing = () => syncing;

            string[] thirds = { "Low", "Mid", "High" };
            TableRow rangeTitles = new TableRow(), rangeSliders = new TableRow();
            for (int i = 0; i < 3; i++)
            {
                int third = i;
                ranges[i] = new Slider { MinValue = 1, MaxValue = 100 };
                rangeValues[i] = Muted("");
                ranges[i].ValueChanged += (s, e) => { if (!syncing) { settings.Current.SetBarSensitivity(third, ranges[third].Value); Changed(); ShowValues(); } };
                rangeTitles.Cells.Add(new TableCell(new TableLayout { Rows = { new TableRow(new TableCell(new Label { Text = thirds[i] }, true), rangeValues[i]) } }, true));
                rangeSliders.Cells.Add(new TableCell(ranges[i], true));
            }
            rangePanel = new TableLayout { Spacing = new Size(14, 4), Rows = { rangeTitles, rangeSliders } };
            speedPanel = Titled(secondLabel, secondValue, second);

            Button fillAll = new Button { Text = "Fill all" }, clearAll = new Button { Text = "Clear all" };
            fillAll.Click += (s, e) => { foreach (Key k in Layout.Keys) settings.Current.Keys[k.Id] = settings.Current.Color; Changed(); };
            clearAll.Click += (s, e) => { settings.Current.Keys.Clear(); Changed(); };
            paintPanel = Row(fillAll, clearAll);
            paintHint = Note("Drag across the keyboard to paint, right-click to erase.");
            directionPanel = Column(6, new Label { Text = "Direction" }, Row(directions.Values.Cast<Control>().ToArray()));
            autoPanel = autoSensitivity;
            sourcePanel = LabelledChoice("Colors from", colourChoices.Box);
            quietPanel = LabelledChoice("When nothing is playing, show", quietChoices.Box);

            secondColumn = new Stack(0, speedPanel, rangePanel, paintPanel);
            effectBody = new Stack(12,
                Heading("Effect"),
                effectGrid,
                new TableLayout { Spacing = new Size(20, 0), Rows = { new TableRow(new TableCell(Titled(new Label { Text = "Brightness" }, brightnessValue, brightness), true), new TableCell(secondColumn, true)) } },
                paintHint, directionPanel, autoPanel, sourcePanel, quietPanel, limitation);
            return new Card(effectBody);
        }

        static Control LabelledChoice(string title, DropDown box)
        {
            box.Width = 170;
            return new TableLayout { Rows = { new TableRow(new TableCell(new Label { Text = title, VerticalAlignment = VerticalAlignment.Center }, true), box) } };
        }

        /// Lays the effect chips out again when the set shown changes: built-in effects appear only while selected.
        void ShowEffects(Profile p)
        {
            List<EffectKind> shown = EffectOrder.Where(e => (Effects.BuiltIn(e) == 0 && e != EffectKind.Controller) || e == EffectKind.KeyboardMic || e == p.Effect).ToList();
            string key = string.Join(",", shown);
            if (key == effectsShown) return;
            effectsShown = key;
            effectGrid.Show(shown.Select(e => (Control)effects[e]));
        }

        // ---- color card -------------------------------------------------------------------

        Control ColourCard()
        {
            targetMain.Click += (s, e) => { targetMain.Checked = true; targetBack.Checked = false; SyncControls(); };
            targetBack.Click += (s, e) => { targetBack.Checked = true; targetMain.Checked = false; SyncControls(); };
            targetPanel = Row(targetMain, targetBack);
            syncing = true; targetMain.Checked = true; syncing = false;

            TableLayout grid = new TableLayout { Spacing = new Size(8, 8) };
            TableRow row = null;
            int i = 0;
            foreach (Palette each in Enum.GetValues(typeof(Palette)))
            {
                Palette choice = each;
                palettes[choice] = Chosen(new PaletteChip(choice), () => { settings.Current.RainbowPalette = choice; Changed(); });
                if (i++ % 2 == 0) grid.Rows.Add(row = new TableRow());
                row.Cells.Add(new TableCell(palettes[choice], true));
            }
            palettePanel = grid;

            picker.ValueChanged += c =>
            {
                string hex = Colour.ToHex(c);
                if (!EditingSecond) settings.Current.Color = hex;
                else if (ColourSource == EffectKind.SoundBars) settings.Current.Peak = hex;
                else settings.Current.Background = hex;
                Changed();
            };
            colourBody = new Stack(10, new TableLayout { Rows = { new TableRow(new TableCell(colourHeading, true), targetPanel) } }, palettePanel, picker, noColour);
            return new Card(new TableLayout
            {
                Width = 300,
                Spacing = new Size(0, 10),
                Rows = { colourBody, null }
            });
        }

        EffectKind ColourSource { get { return settings.Current.ColoursNow ?? settings.Current.Effect; } }
        bool EditingSecond { get { return Effects.SecondColour(ColourSource) != null && targetBack.Checked; } }
        bool ByRange { get { return settings.Current.Effect == EffectKind.SoundBars && !settings.Current.AutoSensitivity; } }
        bool KeyboardMic { get { return settings.Current.Effect == EffectKind.KeyboardMic; } }
        /// With automatic sensitivity the second slider sets the averaging time instead.
        bool Averaging { get { return Effects.UsesSound(settings.Current.Effect) && settings.Current.AutoSensitivity; } }

        // ---- syncing the controls with the profile ----------------------------------------

        void ShowValues()
        {
            Profile p = settings.Current;
            secondValue.Text = Averaging ? p.AverageSeconds + " s" : KeyboardMic ? (p.MicSensitivity + 1).ToString() : p.Speed.ToString();
            for (int i = 0; i < 3; i++) rangeValues[i].Text = p.BarSensitivity(i).ToString();
            brightnessValue.Text = p.Brightness + "%";
        }

        void SyncControls()
        {
            if (speedPanel == null) return; // still building
            bool was = syncing;
            syncing = true;
            Profile p = settings.Current;
            ShowEffects(p);
            foreach (KeyValuePair<EffectKind, ChipButton> e in effects) e.Value.Checked = e.Key == p.Effect;
            second.MinValue = Averaging ? Profile.MinAverageSeconds : 1;
            second.MaxValue = Averaging ? Profile.MaxAverageSeconds : KeyboardMic ? Protocol.MicSensitivityMax + 1 : 100;
            second.Value = Averaging ? p.AverageSeconds : KeyboardMic ? p.MicSensitivity + 1 : p.Speed;
            secondLabel.Text = Averaging ? "Average over" : Effects.UsesSound(p.Effect) || KeyboardMic ? "Sensitivity" : "Speed";
            autoSensitivity.Checked = p.AutoSensitivity;
            brightness.Value = p.Brightness;
            profileName.Text = p.Name;
            delete.Enabled = settings.Profiles.Count > 1;
            speedPanel.Visible = Effects.UsesSpeed(p.Effect) && !ByRange && p.Effect != EffectKind.Controller;
            rangePanel.Visible = ByRange;
            for (int i = 0; i < 3; i++) ranges[i].Value = p.BarSensitivity(i);
            directionPanel.Visible = p.Effect == EffectKind.Rainbow;
            sourcePanel.Visible = quietPanel.Visible = autoPanel.Visible = Effects.UsesSound(p.Effect);
            palettePanel.Visible = ColourSource == EffectKind.Rainbow;
            colourHeading.Text = ColourSource == EffectKind.Rainbow ? "Colors" : "Color";
            foreach (KeyValuePair<Palette, ChipButton> e in palettes) e.Value.Checked = e.Key == p.RainbowPalette;
            foreach (KeyValuePair<Direction, ChipButton> e in directions) e.Value.Checked = e.Key == p.RainbowDirection;
            quietChoices.Show(p.QuietNow); colourChoices.Show(p.ColoursNow);
            string whyNot = SavedLighting.WhyNot(p.Effect);
            openKeyboard.Enabled = whyNot == null;
            openKeyboard.ToolTip = whyNot;
            paintPanel.Visible = paintHint.Visible = p.Effect == EffectKind.PerKey;
            keyboard.Painting = p.Effect == EffectKind.PerKey && shownPage == null;
            bool painted = p.ColoursNow == EffectKind.PerKey, pick = Effects.UsesColour(ColourSource) && !painted;
            picker.Visible = pick;
            noColour.Visible = !pick && ColourSource != EffectKind.Rainbow;
            noColour.Text = painted ? "This uses the keys you painted. To change them, select the Per-key effect."
                : KeyboardMic ? "The keyboard listens with its own microphone, under the space bar, and lights itself: the louder the sound, the further the light reaches. The colors are fixed, and the picture shows only those.\n\nIt also works without this app: on the Standard layer, press Fn + \\ until it appears."
                : Effects.BuiltIn(p.Effect) != 0 ? "The keyboard draws this effect by itself, so the app can only set its brightness, and the picture above stays dark.\n\nIt also works without this app: on the Standard layer, press Fn + \\ until it appears."
                : p.Effect == EffectKind.Controller ? "Game controllers work in the Windows app only. Pick another effect for this profile."
                : Mode.EffectNames[(int)ColourSource] + " uses its own colors, so there is nothing to pick.";
            string secondColour = Effects.SecondColour(ColourSource);
            targetPanel.Visible = secondColour != null;
            targetMain.Text = ColourSource == EffectKind.SoundBars ? "Base" : "Main";
            if (secondColour != null) targetBack.Text = secondColour;
            ShowLimitation();
            effectBody.Refresh(); secondColumn.Refresh(); colourBody.Refresh();
            ShowValues();
            picker.Value = Colour.Parse(!EditingSecond ? p.Color : ColourSource == EffectKind.SoundBars ? p.Peak : p.Background);
            ShowMode();
            syncing = was;
        }

        /// What keeps the selected effect from working fully on this computer, if anything.
        void ShowLimitation()
        {
            Profile p = settings.Current;
            string text = Effects.UsesKeyPresses(p.Effect) ? (keys == null ? "Key presses are not being read, so only the background shows." : keys.Problem ?? "") : "";
            if (text == limitation.Text && limitation.Visible == (text != "")) return;
            limitation.Text = text;
            limitation.Visible = text != "";
            if (effectBody != null) effectBody.Refresh();
        }

        // ---- settings page ----------------------------------------------------------------

        Control SettingsPage()
        {
            autoStart.Checked = AutoStart.Enabled;
            autoStart.CheckedChanged += (s, e) =>
            {
                try { AutoStart.Enabled = autoStart.Checked == true; }
                catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { status.Text = "Could not change starting with the computer: " + x.Message; }
            };
            closeToTray.Checked = settings.CloseToTray;
            closeToTray.CheckedChanged += (s, e) => { settings.CloseToTray = closeToTray.Checked == true; QueueSave(); };
            string[] names = { "Standard", "1", "2", "3" };
            List<Control> layerChips = new List<Control>();
            for (int i = 0; i < names.Length; i++)
            {
                int layer = i + 1;
                ChipButton c = NewChip(names[i], () => { settings.ExitLayer = layer; engine.ExitLayer = layer; QueueSave(); });
                c.ToolTip = i == 0 ? "The keyboard's standard layer" : "Saved layer " + i;
                exitLayers[layer] = c;
                layerChips.Add(c);
            }
            return PageOf("Settings",
                SettingCard("Start with the computer", "Opens in the menu bar when you log in, so your lighting is always on.", WithoutText(autoStart)),
                SettingCard("Keep running in the menu bar when closed", "To stop the app, click its menu bar icon and choose Quit.", WithoutText(closeToTray)),
                SettingCard("When stopped, return to", "The keyboard's own saved lighting to show when live lighting is off or the app is closed.", Row(layerChips.ToArray())));
        }

        /// The checkbox alone, its words being the card's title.
        static CheckBox WithoutText(CheckBox box) { box.ToolTip = box.Text; box.Text = ""; return box; }

        static Control PageOf(string title, params Control[] cards)
        {
            StackLayout s = new StackLayout { Spacing = 6, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Padding(0, 6, 0, 0) };
            s.Items.Add(PageTitle(title));
            s.Items.Add(new Label { Height = 6 });
            foreach (Control c in cards) s.Items.Add(c);
            // Content as wide as the window, never wider, with the column centred at up to 800 points as on Windows.
            TableLayout content = new TableLayout { Rows = { new TableRow(new TableCell(null, true), new TableCell(new Panel { Width = 800, Content = s }), new TableCell(null, true)), null } };
            Scrollable scroll = new Scrollable { Border = BorderType.None, ExpandContentWidth = false, ExpandContentHeight = false, Content = content };
            // The visible width shrinks when a scroll bar appears, and the content must follow it so it never scrolls sideways.
            scroll.SizeChanged += (o, e) => { int w = (int)scroll.VisibleRect.Width; if (w > 0 && content.Width != w) content.Width = w; };
            return scroll;
        }

        // ---- save to keyboard page --------------------------------------------------------

        Control KeyboardPage()
        {
            List<Control> cards = new List<Control>
            {
                Note("Saved lighting works without this app, even on another computer. The keyboard's lighting can't be read back, so Edit copy opens the copy this app kept when it saved."),
                new Label { Height = 6 }, saveWhat, saveNote, new Label { Height = 4 }
            };
            for (int layer = Protocol.FirstOnboardLayer; layer <= Protocol.LastOnboardLayer; layer++)
            {
                SaveRow row = new SaveRow { Layer = layer, Holds = Muted(""), Save = new Button { Text = "Save here" }, Edit = new Button { Text = "Edit copy" } };
                row.Save.Click += (s, e) => SaveTo(row.Layer);
                row.Edit.Click += (s, e) => EditCopy(row.Layer);
                saveRows.Add(row);
                cards.Add(new Card(new TableLayout
                {
                    Spacing = new Size(8, 0),
                    Rows = { new TableRow(new Label { Text = "Layer " + (layer - 1), Width = 70, VerticalAlignment = VerticalAlignment.Center }, new TableCell(row.Holds, true), row.Edit, row.Save) }
                }, 12, 4));
            }
            cards.Add(new Label { Height = 6 });
            cards.Add(saveProgress);
            cards.Add(saveStatus);
            return PageOf("Save to keyboard", cards.ToArray());
        }

        void RefreshSaveRows()
        {
            Profile p = settings.Current;
            bool can = SavedLighting.CanSave(p.Effect), busy = engine.Saving;
            saveWhat.Text = "\u201C" + p.Name + "\u201D with the " + Mode.EffectNames[(int)p.Effect] + " effect";
            saveNote.Text = !can ? SavedLighting.WhyNot(p.Effect) + " Pick another effect to save this profile."
                : Effects.UsesSpeed(p.Effect) ? "Choose a layer. The keyboard plays animations at about 10 steps per second, so they look less smooth than live." : "Choose a layer.";
            foreach (SaveRow row in saveRows)
            {
                Profile saved = settings.SavedOn(row.Layer);
                row.Holds.Text = saved == null ? "Nothing saved from this app" : saved.Name + " (" + Mode.EffectNames[(int)saved.Effect] + ")";
                row.Save.Enabled = can && !busy;
                row.Edit.Enabled = saved != null && !busy;
            }
            back.Enabled = !busy;
        }

        void SaveTo(int layer)
        {
            Profile p = settings.Current.Clone();
            string name = "layer " + (layer - 1);
            if (!Ask("Replace the lighting on " + name + "?", "Your keyboard's " + name + " will be replaced with \u201C" + p.Name + "\u201D. This is permanent: what is there now can't be recovered.\n\nYour key mappings and macros don't change.", "Replace")) return;
            saveProgress.Value = 0; saveProgress.Visible = true;
            saveStatus.Text = "Saving to " + name + ". Keep the keyboard plugged in.";
            double shown = 0;
            engine.SaveToLayer(layer, p,
                x => { if (x - shown < 0.01 && x < 1) return; shown = x; Application.Instance.AsyncInvoke(() => saveProgress.Value = (int)(x * 1000)); },
                (error, touched) => Application.Instance.AsyncInvoke(() =>
                {
                    saveProgress.Visible = false;
                    if (error == null) settings.RememberSaved(layer, p); else if (touched) settings.ForgetSaved(layer);
                    SaveNow();
                    saveStatus.Text = error != null ? "Not saved. " + error + (touched ? " The lighting on " + name + " may be incomplete, so save to it again." : "")
                        : "Saved to " + name + "." + (engine.On ? " To see it, turn off Live lighting and switch the keyboard to that layer." : " The keyboard is showing it now.");
                    ShowPage(shownPage);
                }));
            ShowPage("keyboard");
        }

        void EditCopy(int layer)
        {
            Profile p = settings.SavedOn(layer).Clone();
            p.Name += " (layer " + (layer - 1) + ")";
            settings.Profiles.Insert(settings.Active + 1, p);
            SelectProfile(settings.Active + 1);
            ShowPage(null);
        }

        // ---- guide page -------------------------------------------------------------------

        Control GuidePage()
        {
            List<Control> starts = new List<Control>();
            foreach (EffectKind each in BuiltInOrder)
            {
                EffectKind kind = each;
                Button start = new Button { Text = KeyboardGuide.NameOf(kind), ToolTip = "Start " + KeyboardGuide.NameOf(kind) };
                start.Click += (s, e) =>
                {
                    settings.Current.SwitchEffect(kind); Changed();
                    lightingOn.Checked = true;
                    ShowPage(null);
                };
                starts.Add(start);
            }
            List<Control> cards = new List<Control>
            {
                new Card(Column(6, Heading("Start a built-in effect from here"), Note("The keyboard draws these itself. Starting one selects it for the current profile and turns live lighting on."), Row(starts.ToArray())), 16, 4)
            };
            foreach (KeyboardGuide.Group g in KeyboardGuide.Groups)
            {
                TableLayout rows = new TableLayout { Spacing = new Size(12, 6) };
                foreach (KeyboardGuide.Shortcut s in g.Shortcuts)
                    rows.Rows.Add(new TableRow(new Label { Text = s.Keys, Width = 190, Font = SystemFonts.Bold() }, new TableCell(new Label { Text = s.Does, Wrap = WrapMode.Word }, true)));
                cards.Add(new Card(g.Note == null ? Column(8, Heading(g.Title), rows) : Column(8, Heading(g.Title), Note(g.Note), rows), 16, 4));
            }
            return PageOf("Built-in effects and hotkeys", cards.ToArray());
        }

        // ---- status -----------------------------------------------------------------------

        public string ModeText { get { return Mode.Describe(state, engine.Layer, settings.Current.Effect); } }

        void ShowMode()
        {
            mode.Text = ModeText;
            if (ModeChanged != null) ModeChanged();
        }

        /// The Windows app's wording, so that both read the same.
        void ShowState(EngineState s, string detail)
        {
            state = s;
            ShowMode();
            string known = engine.KnownKeyboard;
            if (known != null && known != settings.KnownKeyboard) { settings.KnownKeyboard = known; QueueSave(); }
            string colour = "#E0A030";
            switch (s)
            {
                case EngineState.Running: status.Text = detail == "" ? "GK64 connected" : detail == "?" ? "GK64 connected. No sound output found." : "GK64 connected, listening to " + detail; colour = "#3DD68C"; break;
                case EngineState.Off: status.Text = "Live lighting is off. The keyboard is using its own saved lighting."; colour = "#A2A8B3"; break;
                case EngineState.LayerSwitched: status.Text = "You switched layers on the keyboard, so live lighting stopped. Turn it on here or switch back to the live layer to resume."; break;
                case EngineState.Unsupported: status.Text = "This keyboard is a different version (" + detail + ") that the app doesn't support."; break;
                case EngineState.Restarting: status.Text = "The keyboard stopped answering. Restarting it..."; break;
                case EngineState.Stuck: status.Text = "The keyboard isn't answering. Unplug its own cable for a few seconds."; break;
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

        public void ToggleLighting() { lightingOn.Checked = !engine.On; }

        // ---- changes and closing ----------------------------------------------------------

        bool Ask(string title, string text, string ok = null)
        {
            // Eto's message box has no custom button names, so the question itself says what OK does.
            return MessageBox.Show(this, text, title, MessageBoxButtons.OKCancel, MessageBoxType.Question, MessageBoxDefaultButton.Cancel) == DialogResult.Ok;
        }

        void Changed() { engine.SetProfile(settings.Current); QueueSave(); ShowMode(); }
        void QueueSave() { save.Stop(); save.Start(); }

        public void SaveNow()
        {
            save.Stop();
            try { settings.Save(file); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { status.Text = "Could not save your settings: " + e.Message; }
        }

        /// Hides to the menu bar instead of closing, unless quitting or the setting is off.
        public event Action HiddenToTray;

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (engine.Saving) { Exiting = false; e.Cancel = true; return; } // stopping halfway would leave a layer incomplete
            if (!Exiting && settings.CloseToTray) { e.Cancel = true; Visible = false; preview.Stop(); if (HiddenToTray != null) HiddenToTray(); return; }
            base.OnClosing(e);
        }

        public void Reveal()
        {
            Show();
            preview.Start();
            BringToFront();
            Focus();
        }

        /// A dropdown of effects, with an entry for none of them at the top.
        sealed class EffectChoice
        {
            public readonly DropDown Box = new DropDown();
            readonly EffectKind[] kinds;
            public event Action<EffectKind?> Chosen;
            public Func<bool> Syncing = () => false;

            public EffectChoice(string none, EffectKind[] kinds)
            {
                this.kinds = kinds;
                Box.Items.Add(none);
                foreach (EffectKind k in kinds) Box.Items.Add(Mode.EffectNames[(int)k]);
                Box.SelectedIndexChanged += (s, e) =>
                {
                    if (Syncing() || Box.SelectedIndex < 0) return;
                    if (Chosen != null) Chosen(Box.SelectedIndex == 0 ? (EffectKind?)null : kinds[Box.SelectedIndex - 1]);
                };
            }

            public void Show(EffectKind? value) { Box.SelectedIndex = value == null ? 0 : Array.IndexOf(kinds, value.Value) + 1; }
        }
    }
}
