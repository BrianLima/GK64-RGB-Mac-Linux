using System;
using System.IO;
using System.Linq;
using Gk64Rgb;

/// fixtures/windows-settings.json was written by the Windows app itself.
public static class WindowsProfileTests
{
    static AppSettings Load() { return AppSettings.Load(Path.Combine(AppContext.BaseDirectory, "fixtures", "windows-settings.json")); }

    public static void WindowsSettingsAreReadCompletely()
    {
        AppSettings s = Load();
        Check.Equal("Rainbow|Ripple|Calm|Caf\u00e9 & bars|Painted|Mic", string.Join("|", s.Profiles.Select(x => x.Name)));
        Check.True(s.Active == 3 && !s.LightingOn && !s.CloseToTray && s.ExitLayer == 4, "app settings");
        Profile p = s.Current;
        Check.Equal(EffectKind.SoundBars, p.Effect); Check.Equal(42, p.Speed); Check.Equal(80, p.Brightness);
        Check.True(p.AutoSensitivity && p.AverageSeconds == 25, "automatic sensitivity");
        Check.Equal("#00FF40 #FF0040", p.Color + " " + p.Peak);
        Check.Equal(EffectKind.Rainbow, p.BarsColours); Check.Equal(EffectKind.Fire, p.Quiet); Check.Equal(null, p.PulseQuiet);
        Check.Equal(Direction.Up, p.RainbowDirection); Check.Equal(Palette.Aurora, p.RainbowPalette);
        Check.Equal(35, p.Levels["2"].Speed, "rainbow keeps its own speed");
        Check.Equal("#FF0050 #00FF00", s.Profiles[4].Keys["W"] + " " + s.Profiles[4].Keys["Esc"]);
        Check.Equal(4, s.Profiles[5].MicSensitivity);
        Check.Equal("Painted", s.SavedOn(4).Name, "copy of layer 3");
        Check.True(p.BarSensitivity(0) == 90 && p.BarSensitivity(1) == 42 && p.BehindButtons == EffectKind.Fire, "separate sensitivities and controller background");
        ControllerMap guitar = s.Controllers["VID_1430&PID_2883"];
        Check.True(guitar.Kind == ControllerKind.Guitar && guitar.Buttons.Count == 5 && guitar.Buttons[4].TransitionMs == 150 && guitar.Buttons[1].Color == "#FF0000", "controller buttons");
    }

    public static void SavingKeepsTheSameFields()
    {
        string f = Path.Combine(Path.GetTempPath(), "gk64-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Load().Save(f);
            string Names(string file) { using (var d = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file))) return Shape(d.RootElement); }
            Check.Equal(Names(Path.Combine(AppContext.BaseDirectory, "fixtures", "windows-settings.json")), Names(f));
        }
        finally { File.Delete(f); }
    }

    /// Every name and value, in a fixed order.
    static string Shape(System.Text.Json.JsonElement e)
    {
        if (e.ValueKind == System.Text.Json.JsonValueKind.Object) return "{" + string.Join(",", e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + ":" + Shape(p.Value))) + "}";
        if (e.ValueKind == System.Text.Json.JsonValueKind.Array) return "[" + string.Join(",", e.EnumerateArray().Select(Shape)) + "]";
        return e.ToString();
    }

    public static void ReportsAlwaysCarryTheReportNumber()
    {
        byte[] with = new byte[65], without = new byte[64];
        with[1] = 0x0C; without[0] = 0x0C; with[64] = 7; without[63] = 7;
        Check.True(HidPort.WithId(with).SequenceEqual(with) && HidPort.WithId(without).SequenceEqual(with), "same report either way");
    }
}
