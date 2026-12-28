using System.Collections.Generic;
using System.Linq;

namespace Gk64Rgb
{
    public sealed class Key
    {
        public string Id, Label;
        public int Led;             // position in the keyboard's 132-light frame
        public int Scan;            // set-1 scan code, 0 when the key never reaches Windows
        public bool Extended;       // scan code carries the E0 prefix
        public int Usage;           // USB HID keyboard usage (page 7), what macOS and Linux see; 0 when the key never reports one
        public double X, Y, Width;  // drawing units, 50 per key cap
        public double CentreX { get { return X + Width / 2; } }
        public double CentreY { get { return Y + Layout.KeyHeight / 2; } }
    }

    /// The GK64 RGB (model 655491084) key map.
    public static class Layout
    {
        public const uint ModelId = 655491084;
        public const double KeyHeight = 50, Width = 806, Height = 274;
        const int E0 = 0x100;

        // id, label, light, scan code, HID usage, x, width
        static readonly object[][][] Rows =
        {
            new[] { K("Esc","Esc",22,0x01,0x29,0,50), K("1","1",23,0x02,0x1E,54,50), K("2","2",24,0x03,0x1F,108,50), K("3","3",25,0x04,0x20,162,50),
                K("4","4",26,0x05,0x21,216,50), K("5","5",27,0x06,0x22,270,50), K("6","6",28,0x07,0x23,324,50), K("7","7",29,0x08,0x24,378,50),
                K("8","8",30,0x09,0x25,432,50), K("9","9",31,0x0A,0x26,486,50), K("0","0",32,0x0B,0x27,540,50), K("Minus","-",33,0x0C,0x2D,594,50),
                K("Equals","=",34,0x0D,0x2E,648,50), K("Backspace","Back",36,0x0E,0x2A,702,104) },
            new[] { K("Tab","Tab",44,0x0F,0x2B,0,80), K("Q","Q",45,0x10,0x14,84,50), K("W","W",46,0x11,0x1A,138,50), K("E","E",47,0x12,0x08,192,50),
                K("R","R",48,0x13,0x15,246,50), K("T","T",49,0x14,0x17,300,50), K("Y","Y",50,0x15,0x1C,354,50), K("U","U",51,0x16,0x18,408,50),
                K("I","I",52,0x17,0x0C,462,50), K("O","O",53,0x18,0x12,516,50), K("P","P",54,0x19,0x13,570,50), K("LBracket","[",55,0x1A,0x2F,624,50),
                K("RBracket","]",56,0x1B,0x30,678,50), K("Backslash","\\",58,0x2B,0x31,732,74) },
            new[] { K("Caps","Caps",66,0x3A,0x39,0,92), K("A","A",67,0x1E,0x04,96,50), K("S","S",68,0x1F,0x16,150,50), K("D","D",69,0x20,0x07,204,50),
                K("F","F",70,0x21,0x09,258,50), K("G","G",71,0x22,0x0A,312,50), K("H","H",72,0x23,0x0B,366,50), K("J","J",73,0x24,0x0D,420,50),
                K("K","K",74,0x25,0x0E,474,50), K("L","L",75,0x26,0x0F,528,50), K("Semicolon",";",76,0x27,0x33,582,50), K("Quote","'",77,0x28,0x34,636,50),
                K("Enter","Enter",79,0x1C,0x28,690,116) },
            new[] { K("LShift","Shift",88,0x2A,0xE1,0,118), K("Z","Z",90,0x2C,0x1D,122,50), K("X","X",91,0x2D,0x1B,176,50), K("C","C",92,0x2E,0x06,230,50),
                K("V","V",93,0x2F,0x19,284,50), K("B","B",94,0x30,0x05,338,50), K("N","N",95,0x31,0x11,392,50), K("M","M",96,0x32,0x10,446,50),
                K("Comma",",",97,0x33,0x36,500,46), K("Period",".",98,0x34,0x37,550,46), K("Slash","/",99,0x35,0x38,600,44), K("RShift","Shift",100,0x36,0xE5,648,50),
                K("Up","\u2191",101,E0|0x48,0x52,702,50), K("Delete","Del",102,E0|0x53,0x4C,756,50) },
            new[] { K("LCtrl","Ctrl",110,0x1D,0xE0,0,64), K("LWin","Win",111,E0|0x5B,0xE3,68,64), K("LAlt","Alt",112,0x38,0xE2,136,64), K("Space","",116,0x39,0x2C,204,332),
                K("Fn","Fn",120,0,0,540,50), K("RCtrl","Ctrl",121,E0|0x1D,0xE4,594,50), K("Left","\u2190",122,E0|0x4B,0x50,648,50),
                K("Down","\u2193",123,E0|0x50,0x51,702,50), K("Right","\u2192",124,E0|0x4D,0x4F,756,50) }
        };

        public static readonly List<Key> Keys = Build();
        static readonly Dictionary<string, Key> ids = Keys.ToDictionary(k => k.Id);
        static readonly Dictionary<int, Key> scans = Keys.Where(k => k.Scan != 0).ToDictionary(k => k.Scan | (k.Extended ? E0 : 0));
        static readonly Dictionary<int, Key> usages = Keys.Where(k => k.Usage != 0).ToDictionary(k => k.Usage);

        static object[] K(string id, string label, int led, int scan, int usage, double x, double width) { return new object[] { id, label, led, scan, usage, x, width }; }

        static List<Key> Build()
        {
            List<Key> keys = new List<Key>();
            for (int row = 0; row < Rows.Length; row++)
                foreach (object[] k in Rows[row])
                    keys.Add(new Key
                    {
                        Id = (string)k[0], Label = (string)k[1], Led = (int)k[2], Scan = (int)k[3] & 0xFF, Extended = ((int)k[3] & E0) != 0,
                        Usage = (int)k[4], X = (double)k[5], Y = row * 56, Width = (double)k[6]
                    });
            return keys;
        }

        public static Key ById(string id) { Key k; return id != null && ids.TryGetValue(id, out k) ? k : null; }
        public static Key FromScanCode(int scan, bool extended) { Key k; return scans.TryGetValue(scan | (extended ? E0 : 0), out k) ? k : null; }
        /// The key behind a HID keyboard usage (page 7), or null for usages this board has no key for, such as F1 behind Fn.
        public static Key FromUsage(int usage) { Key k; return usages.TryGetValue(usage, out k) ? k : null; }
    }
}
