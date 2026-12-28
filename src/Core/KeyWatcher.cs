using System;
using System.Collections.Generic;
using System.Threading;
using HidSharp;

namespace Gk64Rgb
{
    /// Reports key presses from the GK64 only, for ripple and reactive, by reading its keyboard interfaces alongside the system.
    /// They are opened shared, so typing is not affected. Presses are used for animation and never stored.
    public sealed class KeyWatcher : IDisposable
    {
        const int PollMs = 1500, ReadTimeoutMs = 1000;
        readonly KeyPresses presses = new KeyPresses();
        readonly Dictionary<string, HidStream> open = new Dictionary<string, HidStream>();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        volatile string problem;

        /// Raised on a background thread once for each fresh press of a key on the GK64, not while it is held.
        public event Action<Key> Pressed;

        /// Null while presses can be read (or no keyboard is plugged in), otherwise what the user can do about it.
        public string Problem { get { return problem; } }

        public KeyWatcher()
        {
            new Thread(Watch) { IsBackground = true, Name = "Key presses" }.Start();
        }

        /// Opens keyboard interfaces as they appear, so unplugging and plugging back in needs nothing from the user.
        void Watch()
        {
            do
            {
                try { OpenNew(); }
                catch (Exception) { } // the device list can fail while the keyboard is half plugged in; next round will do
            } while (!stop.WaitOne(PollMs));
        }

        void OpenNew()
        {
            string failed = null;
            foreach (HidDevice d in DeviceList.Local.GetHidDevices(0x1EA7, 0x0907))
            {
                string path = d.DevicePath;
                lock (open) if (open.ContainsKey(path)) continue;
                if (!IsKeys(d)) continue;
                HidStream s;
                // Whatever the system throws here, the user's fix is the same, and the next round tries again.
                try { s = d.Open(); }
                catch (Exception) { failed = Hint; continue; }
                s.ReadTimeout = ReadTimeoutMs;
                lock (open)
                {
                    if (stop.WaitOne(0)) { s.Dispose(); return; }
                    open[path] = s;
                }
                new Thread(() => Read(path, s)) { IsBackground = true, Name = "Key presses" }.Start();
            }
            problem = failed;
        }

        /// The boot keyboard and the interface with the all-keys report; not the 64-byte control one, which the lighting uses.
        static bool IsKeys(HidDevice d)
        {
            try { int n = d.GetMaxInputReportLength(); return n == KeyPresses.BootLength || n == KeyPresses.AllKeysLength; }
            catch (Exception) { return false; }
        }

        static string Hint
        {
            get
            {
                return OperatingSystem.IsMacOS() ? "Allow GK64 RGB in System Settings > Privacy & Security > Input Monitoring to light keys as you press them."
                    : OperatingSystem.IsLinux() ? "Install the udev rule described in the README, then plug the keyboard in again, to light keys as you press them."
                    : "Key presses cannot be read on this system, so keys will not light as you press them.";
            }
        }

        void Read(string path, HidStream s)
        {
            try
            {
                while (!stop.WaitOne(0))
                {
                    byte[] report;
                    // A short timeout rather than none, so the thread notices Dispose even if closing does not wake the read.
                    try { report = s.Read(); }
                    catch (TimeoutException) { continue; }
                    lock (presses)
                        foreach (Key k in presses.Feed(report)) Raise(k);
                }
            }
            catch (Exception) { } // unplugged or closed; Watch opens it again when it is back
            finally
            {
                lock (presses) presses.Clear(); // a keyboard that comes back starts with nothing held
                lock (open) open.Remove(path);
                s.Dispose();
            }
        }

        void Raise(Key k)
        {
            Action<Key> handler = Pressed;
            if (handler == null) return;
            try { handler(k); }
            catch (Exception) { } // a failing listener must not stop presses from being read
        }

        public void Dispose()
        {
            stop.Set();
            lock (open)
                foreach (HidStream s in open.Values) s.Dispose();
        }
    }

    /// Turns the GK64's keyboard input reports into fresh presses. The keyboard has a boot report (8 modifier bits and
    /// 6 key slots) and an all-keys report (a bit per key) and may describe the same key in both, so a key counts as held
    /// while either report says so and is pressed only once.
    public sealed class KeyPresses
    {
        /// Input report sizes as HidSharp reads them, report number included.
        public const int BootLength = 9, AllKeysLength = 31;
        const int AllKeysId = 4;
        readonly HashSet<int> boot = new HashSet<int>(), allKeys = new HashSet<int>();

        /// Keys newly pressed according to this report: none for held keys, auto-repeat, releases or reports about other things.
        public List<Key> Feed(byte[] report)
        {
            List<Key> pressed = new List<Key>();
            bool fromBoot;
            List<int> held = Held(report, out fromBoot);
            if (held == null) return pressed;
            HashSet<int> mine = fromBoot ? boot : allKeys, other = fromBoot ? allKeys : boot;
            foreach (int usage in held)
            {
                if (mine.Contains(usage) || other.Contains(usage)) continue;
                Key k = Layout.FromUsage(usage);
                if (k != null) pressed.Add(k);
            }
            mine.Clear();
            mine.UnionWith(held);
            return pressed;
        }

        /// Forgets every held key, for when the keyboard goes away.
        public void Clear() { boot.Clear(); allKeys.Clear(); }

        /// HID keyboard usages an input report says are held. Reports start with their report number, 0 on the boot interface,
        /// which has none. Null for reports about something else (media keys, mouse) and for the boot report's "too many keys"
        /// error, which says nothing about which keys are down.
        public static List<int> Held(byte[] report, out bool fromBoot)
        {
            fromBoot = false;
            if (report == null || report.Length < BootLength) return null;
            List<int> held = new List<int>();
            if (report[0] == 0)
            {
                fromBoot = true;
                for (int bit = 0; bit < 8; bit++)
                    if ((report[1] & (1 << bit)) != 0) held.Add(0xE0 + bit); // modifiers are usages E0 to E7
                for (int i = 3; i < BootLength; i++)
                {
                    if (report[i] >= 1 && report[i] <= 3) return null; // rollover and other errors fill every slot
                    if (report[i] != 0) held.Add(report[i]);
                }
                return held;
            }
            if (report[0] != AllKeysId || report.Length < AllKeysLength) return null;
            // Byte 1 is padding, then bit n is usage n. Usages 0 to 3 are not keys.
            for (int usage = 4; usage < (AllKeysLength - 2) * 8; usage++)
                if ((report[2 + usage / 8] & (1 << (usage % 8))) != 0) held.Add(usage);
            return held;
        }
    }
}
