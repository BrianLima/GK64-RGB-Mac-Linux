using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Gk64Rgb
{
    // Linux: PulseAudio's simple API recording the monitor of the default output, which PipeWire also offers through
    // pipewire-pulse. Without libpulse-simple the device stays null and it keeps trying quietly.
    public sealed partial class SoundCapture
    {
        const string PulseSimple = "libpulse-simple.so.0";
        const int PulseRate = 48000, PulseChannels = 2;
        const int ChunkFrames = PulseRate / 50; // 20 ms per read, so stopping is never held up for long

        void ListenLinux()
        {
            SampleSpec spec = new SampleSpec { Format = 5, Rate = PulseRate, Channels = PulseChannels }; // 32-bit float, little-endian
            int chunk = ChunkFrames * PulseChannels * 4;
            // Small fragments keep the bars close to the music; the rest is left to the server.
            BufferAttr attr = new BufferAttr { MaxLength = uint.MaxValue, TLength = uint.MaxValue, PreBuf = uint.MaxValue, MinReq = uint.MaxValue, FragSize = (uint)chunk };
            int error;
            IntPtr pulse = pa_simple_new(null, "GK64 RGB", 2, "@DEFAULT_MONITOR@", "Sound effects", ref spec, IntPtr.Zero, ref attr, out error);
            if (pulse == IntPtr.Zero) return;
            try
            {
                string sink = DefaultSink();
                device = SinkDescription(sink) ?? "default output";
                byte[] bytes = new byte[chunk];
                float[] samples = new float[ChunkFrames * PulseChannels], mono = new float[ChunkFrames];
                long checkedAt = Environment.TickCount64;
                while (!stopping)
                {
                    if (pa_simple_read(pulse, bytes, (UIntPtr)chunk, out error) < 0) return;
                    int frames = SoundMix.BytesToMono(bytes, chunk, PulseChannels, samples, mono);
                    Analyzer.Add(mono, frames, PulseRate);
                    // Reconnected on a new default output, which an already open monitor does not always follow.
                    if (sink != null && Environment.TickCount64 - checkedAt > 5000)
                    {
                        checkedAt = Environment.TickCount64;
                        string now = DefaultSink();
                        if (now != null && now != sink) return;
                    }
                }
            }
            finally { pa_simple_free(pulse); }
        }

        /// Name of the default output from pactl, or null without it.
        static string DefaultSink() { return PulseText.DefaultSink(Run("info")); }

        static string SinkDescription(string sink) { return sink == null ? null : PulseText.Description(Run("list sinks"), sink); }

        /// Runs pactl in English so its output can be read, or gives null if it is missing or slow.
        static string Run(string arguments)
        {
            try
            {
                ProcessStartInfo start = new ProcessStartInfo("pactl", arguments) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                start.Environment["LC_ALL"] = "C";
                using (Process p = Process.Start(start))
                {
                    System.Threading.Tasks.Task<string> text = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(1000)) { try { p.Kill(); } catch (Exception) { } return null; }
                    return p.ExitCode == 0 ? text.Result : null;
                }
            }
            catch (Exception) { return null; }
        }

        [StructLayout(LayoutKind.Sequential)] struct SampleSpec { public int Format; public uint Rate; public byte Channels; }
        [StructLayout(LayoutKind.Sequential)] struct BufferAttr { public uint MaxLength, TLength, PreBuf, MinReq, FragSize; }

        [DllImport(PulseSimple)] static extern IntPtr pa_simple_new(string server, string name, int direction, string device, string stream, ref SampleSpec spec, IntPtr map, ref BufferAttr attr, out int error);
        [DllImport(PulseSimple)] static extern int pa_simple_read(IntPtr pulse, byte[] data, UIntPtr bytes, out int error);
        [DllImport(PulseSimple)] static extern void pa_simple_free(IntPtr pulse);
    }

    /// Reads what pactl prints, run with LC_ALL=C.
    public static class PulseText
    {
        /// The "Default Sink:" line of pactl info.
        public static string DefaultSink(string info)
        {
            if (info == null) return null;
            foreach (string line in info.Split('\n'))
            {
                string l = line.Trim();
                if (l.StartsWith("Default Sink:")) { string name = l.Substring(13).Trim(); return name.Length > 0 ? name : null; }
            }
            return null;
        }

        /// The description of the named sink in pactl list sinks.
        public static string Description(string sinks, string name)
        {
            if (sinks == null || name == null) return null;
            bool inside = false;
            foreach (string line in sinks.Split('\n'))
            {
                string l = line.Trim();
                if (l.StartsWith("Sink #")) inside = false;
                else if (l.StartsWith("Name:")) inside = l.Substring(5).Trim() == name;
                else if (inside && l.StartsWith("Description:")) { string d = l.Substring(12).Trim(); return d.Length > 0 ? d : null; }
            }
            return null;
        }
    }
}
