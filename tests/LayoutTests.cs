using System.Linq;
using Gk64Rgb;

public static class LayoutTests
{
    public static void HasSixtyFourKeysWithDistinctNamesAndLights()
    {
        Check.Equal(64, Layout.Keys.Count);
        Check.Equal(64, Layout.Keys.Select(k => k.Id).Distinct().Count());
        Check.Equal(64, Layout.Keys.Select(k => k.Led).Distinct().Count());
        Check.True(Layout.Keys.All(k => k.Led >= 0 && k.Led < Protocol.LedCount), "light index in range");
    }

    public static void KeysDoNotOverlap()
    {
        foreach (Key a in Layout.Keys)
            foreach (Key b in Layout.Keys)
                if (a != b && a.Y == b.Y)
                    Check.True(a.X + a.Width <= b.X || b.X + b.Width <= a.X, a.Id + " overlaps " + b.Id);
    }

    public static void ScanCodesDistinguishExtendedKeys()
    {
        Check.Equal("RCtrl", Layout.FromScanCode(0x1D, true).Id);
        Check.Equal("LCtrl", Layout.FromScanCode(0x1D, false).Id);
        Check.Equal("Up", Layout.FromScanCode(0x48, true).Id);
        Check.Equal("A", Layout.FromScanCode(0x1E, false).Id);
        Check.Equal(null, Layout.FromScanCode(0x2A, true), "fake shift sent before arrows");
    }

    public static void EveryKeyExceptFnHasAScanCode()
    {
        Check.Equal("Fn", string.Join(",", Layout.Keys.Where(k => k.Scan == 0).Select(k => k.Id)));
    }

    public static void EveryKeyExceptFnHasItsOwnHidUsage()
    {
        Check.Equal("Fn", string.Join(",", Layout.Keys.Where(k => k.Usage == 0).Select(k => k.Id)));
        Check.Equal(63, Layout.Keys.Where(k => k.Usage != 0).Select(k => k.Usage).Distinct().Count());
        Check.Equal("A", Layout.FromUsage(0x04).Id);
        Check.Equal("Esc", Layout.FromUsage(0x29).Id);
        Check.Equal("RCtrl", Layout.FromUsage(0xE4).Id);
        Check.Equal("Delete", Layout.FromUsage(0x4C).Id);
        Check.Equal(null, Layout.FromUsage(0x3A), "F1");
        Check.Equal(null, Layout.FromUsage(0), "no usage");
    }
}
