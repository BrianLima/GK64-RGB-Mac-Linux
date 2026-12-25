using System;
using System.Threading;

namespace Gk64Rgb
{
    /// Short waits. The Windows app has its own version, because Windows rounds Thread.Sleep up to 15 ms steps; macOS and Linux do not.
    public sealed class Pause : IDisposable
    {
        public void Wait(int ms) { Thread.Sleep(ms); }
        public void Dispose() { }
    }
}
