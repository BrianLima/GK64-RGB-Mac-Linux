using System.Collections.Generic;
using System.Linq;
using Gk64Rgb;

public static class KeyPressTests
{
    // Reports as HidSharp reads them: report number first, 0 for the boot interface.
    static byte[] Boot(byte modifiers, params int[] usages)
    {
        byte[] r = new byte[KeyPresses.BootLength];
        r[1] = modifiers;
        for (int i = 0; i < usages.Length; i++) r[3 + i] = (byte)usages[i];
        return r;
    }

    static byte[] AllKeys(params int[] usages)
    {
        byte[] r = new byte[KeyPresses.AllKeysLength];
        r[0] = 4;
        foreach (int u in usages) r[2 + u / 8] |= (byte)(1 << (u % 8));
        return r;
    }

    static string Ids(List<Key> keys) { return string.Join(",", keys.Select(k => k.Id)); }

    public static void NewPressIsReported()
    {
        KeyPresses p = new KeyPresses();
        Check.Equal("A", Ids(p.Feed(Boot(0, 0x04))));
        Check.Equal("Up", Ids(new KeyPresses().Feed(AllKeys(0x52))), "all-keys report");
    }

    public static void HeldKeyIsNotRepeated()
    {
        KeyPresses p = new KeyPresses();
        p.Feed(Boot(0, 0x04));
        Check.Equal("", Ids(p.Feed(Boot(0, 0x04))), "auto-repeat sends the same report again");
        Check.Equal("B", Ids(p.Feed(Boot(0, 0x04, 0x05))), "only the newly added key");
        Check.Equal("", Ids(p.Feed(Boot(0, 0x05))), "letting go of A");
    }

    public static void ReleaseThenPressAgainCounts()
    {
        KeyPresses p = new KeyPresses();
        p.Feed(AllKeys(0x2C));
        p.Feed(AllKeys());
        Check.Equal("Space", Ids(p.Feed(AllKeys(0x2C))));
    }

    public static void ModifierKeysAreKeys()
    {
        KeyPresses p = new KeyPresses();
        Check.Equal("LShift", Ids(p.Feed(Boot(0x02))));
        Check.Equal("LCtrl,LWin", Ids(p.Feed(Boot(0x02 | 0x01 | 0x08))));
        Check.Equal("RCtrl", Ids(new KeyPresses().Feed(AllKeys(0xE4))), "all-keys report has modifiers at the end");
        Check.Equal("RShift", Ids(new KeyPresses().Feed(AllKeys(0xE5))));
    }

    public static void KeyInBothReportsCountsOnce()
    {
        KeyPresses p = new KeyPresses();
        Check.Equal("A", Ids(p.Feed(Boot(0, 0x04))));
        Check.Equal("", Ids(p.Feed(AllKeys(0x04))), "same key from the other report");
        Check.Equal("", Ids(p.Feed(Boot(0))), "still held according to the all-keys report");
        Check.Equal("", Ids(p.Feed(Boot(0, 0x04))), "boot report catching up again");
        p.Feed(Boot(0));
        p.Feed(AllKeys());
        Check.Equal("A", Ids(p.Feed(AllKeys(0x04))), "released in both, then pressed");
    }

    public static void RolloverErrorKeepsWhatWasHeld()
    {
        KeyPresses p = new KeyPresses();
        p.Feed(Boot(0, 0x04));
        Check.Equal("", Ids(p.Feed(Boot(0, 1, 1, 1, 1, 1, 1))));
        Check.Equal("", Ids(p.Feed(Boot(0, 0x04))), "A was held all along");
    }

    public static void OtherReportsAndUnknownKeysAreIgnored()
    {
        KeyPresses p = new KeyPresses();
        byte[] media = new byte[KeyPresses.AllKeysLength];
        media[0] = 2;
        media[1] = 0xFF;
        Check.Equal("", Ids(p.Feed(media)), "media keys");
        Check.Equal("", Ids(p.Feed(Boot(0, 0x3A))), "F1 has no key of its own");
        Check.Equal("", Ids(p.Feed(new byte[3])), "short report");
        bool boot;
        Check.Equal(null, KeyPresses.Held(media, out boot));
    }

    public static void ClearForgetsHeldKeys()
    {
        KeyPresses p = new KeyPresses();
        p.Feed(Boot(0, 0x04));
        p.Clear();
        Check.Equal("A", Ids(p.Feed(Boot(0, 0x04))));
    }
}
