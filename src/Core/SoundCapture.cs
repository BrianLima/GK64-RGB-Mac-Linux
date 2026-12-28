using System;
using System.Threading;

namespace Gk64Rgb
{
    /// Listens to whatever the computer plays: Core Audio process taps on macOS, the default monitor through PulseAudio
    /// (or PipeWire) on Linux. Silent on Windows, whose own app has its own capture. Audio goes straight to the analyzer and is never stored.
    public sealed partial class SoundCapture : IDisposable
    {
        public readonly SoundAnalyzer Analyzer = new SoundAnalyzer();
        readonly Thread thread;
        volatile bool stopping;
        volatile string device;

        /// Name of the output being listened to, or null while there is none.
        public string Device { get { return device; } }

        public SoundCapture()
        {
            if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsLinux()) return;
            thread = new Thread(Loop) { IsBackground = true, Name = "Sound" };
            thread.Start();
        }

        public void Dispose() { stopping = true; if (thread != null) thread.Join(1000); }

        void Loop()
        {
            while (!stopping)
            {
                // No output, no permission or a missing library are all reported in many ways: try again shortly.
                try { if (OperatingSystem.IsMacOS()) ListenMac(); else ListenLinux(); }
                catch (Exception) { }
                device = null;
                Wait(500);
            }
        }

        /// Sleeps in short steps so that stopping is never held up for long.
        void Wait(int ms)
        {
            for (int i = 0; i < ms / 50 && !stopping; i++) Thread.Sleep(50);
        }
    }

    /// Conversions from the sample layouts audio systems deliver to the mono the analyzer takes.
    public static class SoundMix
    {
        /// Adds interleaved samples to mono, each channel weighted, so channels spread over several buffers can be summed into one.
        public static void AddToMono(float[] samples, int frames, int channels, float weight, float[] mono)
        {
            if (channels < 1) return;
            for (int f = 0, i = 0; f < frames; f++)
            {
                float sum = 0;
                for (int c = 0; c < channels; c++) sum += samples[i++];
                mono[f] += sum * weight;
            }
        }

        /// Turns little-endian 32-bit float bytes of interleaved channels into mono. Returns the number of whole frames.
        public static int BytesToMono(byte[] bytes, int count, int channels, float[] samples, float[] mono)
        {
            if (channels < 1) return 0;
            int frames = Math.Min(count / (4 * channels), mono.Length);
            int n = frames * channels;
            Buffer.BlockCopy(bytes, 0, samples, 0, n * 4); // every processor .NET runs on is little-endian
            Array.Clear(mono, 0, frames);
            AddToMono(samples, frames, channels, 1f / channels, mono);
            return frames;
        }
    }
}
