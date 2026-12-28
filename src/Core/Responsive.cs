using System;
using System.Runtime.InteropServices;

namespace Gk64Rgb
{
    /// Every exchange with the keyboard passes through four threads: the caller, HidSharp's writer and reader, and the
    /// Keyboard's reader. macOS can be slow to wake ordinary threads, and the waits add up over the 8 or more exchanges
    /// of a frame. Thread priorities do nothing on macOS and Linux; on macOS the quality of service class does.
    public static class Responsive
    {
        [DllImport("libSystem.dylib")]
        static extern int pthread_set_qos_class_self_np(uint qos, int relativePriority);

        const uint UserInteractive = 0x21;

        /// Raises the calling thread. Threads it starts afterwards inherit this, so call it before opening the keyboard.
        public static void Raise()
        {
            if (!OperatingSystem.IsMacOS()) return;
            try { pthread_set_qos_class_self_np(UserInteractive, 0); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { }
        }
    }
}
