using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HidSharp;

namespace Gk64Rgb
{
    /// Finds the keyboard's control interface and exchanges reports with it, on macOS, Linux and Windows.
    public sealed class HidPort : IPort
    {
        readonly HidStream stream;

        HidPort(HidStream s) { stream = s; }

        /// Paths of GK6X control interfaces: the one with 64 bytes of data both ways. The others are the keys and media controls.
        public static List<string> Find()
        {
            return DeviceList.Local.GetHidDevices(0x1EA7, 0x0907).Where(IsControl).Select(d => d.DevicePath).ToList();
        }

        /// The part of a path that stays the same when the keyboard reconnects to the same port. Linux adds numbers that count up
        /// each time (.../1-4:1.1/0003:1EA7:0907.0005/hidraw/hidraw3); macOS and Windows paths only name the port.
        public static string Place(string path) { return Regex.Replace(path, "/[0-9A-F]{4}:[0-9A-F]{4}:[0-9A-F]{4}\\.[0-9A-F]+/hidraw/hidraw[0-9]+$", ""); }

        static bool IsControl(HidDevice d)
        {
            try { return d.GetMaxInputReportLength() >= Protocol.ReportSize - 1 && d.GetMaxOutputReportLength() >= Protocol.ReportSize - 1; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException) { return false; }
        }

        public static HidPort Open(string path)
        {
            HidDevice device = DeviceList.Local.GetHidDevices(0x1EA7, 0x0907).FirstOrDefault(d => d.DevicePath == path);
            if (device == null) throw new IOException("The keyboard was unplugged");
            HidStream s;
            try { s = device.Open(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new IOException("Could not open the keyboard. " + Hint + " (" + e.Message + ")", e); }
            s.ReadTimeout = System.Threading.Timeout.Infinite;
            s.WriteTimeout = 1000;
            return new HidPort(s);
        }

        static string Hint
        {
            get
            {
                return OperatingSystem.IsMacOS() ? "Allow this app in System Settings > Privacy & Security > Input Monitoring, then start it again."
                    : OperatingSystem.IsLinux() ? "Install the udev rule described in the README, then plug the keyboard in again."
                    : "Another program may be using it.";
            }
        }

        public void Write(byte[] report)
        {
            try { stream.Write(report); }
            catch (TimeoutException e) { throw new IOException("Keyboard write timed out", e); }
        }

        /// Blocks until a report arrives; throws once the port is closed or unplugged.
        public byte[] Read() { return WithId(stream.Read()); }

        /// Reports are 65 bytes with the report number, always 0 here, in front. Adds it if a system left it out.
        public static byte[] WithId(byte[] r)
        {
            byte[] whole = new byte[Protocol.ReportSize];
            int from = r.Length < Protocol.ReportSize ? Protocol.ReportSize - r.Length : 0;
            Array.Copy(r, 0, whole, from == 1 ? 1 : 0, Math.Min(r.Length, whole.Length));
            return whole;
        }

        public void Dispose() { stream.Dispose(); }
    }
}
