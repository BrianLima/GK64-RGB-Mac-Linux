using System;

namespace Gk64Rgb
{
    /// Sound playing on the computer. Not connected on any system yet, so sound effects behave as if nothing were playing.
    public sealed class SoundCapture : IDisposable
    {
        public readonly SoundAnalyzer Analyzer = new SoundAnalyzer();
        public string Device { get { return null; } }
        public void Dispose() { }
    }
}
