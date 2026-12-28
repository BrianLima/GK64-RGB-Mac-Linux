using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Gk64Rgb
{
    // macOS: a Core Audio process tap (macOS 14.2 or later) of everything every process plays, made the input of a
    // private aggregate device so that an IOProc can read it. Needs the user's permission to record system audio, without which the tap gives only silence.
    public sealed partial class SoundCapture
    {
        const string CoreAudio = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
        const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string Foundation = "/System/Library/Frameworks/Foundation.framework/Foundation";
        const string ObjC = "/usr/lib/libobjc.A.dylib";

        /// Taps being read, by the number handed to Core Audio. The IOProc looks its tap up here rather than holding a
        /// pointer, so a late call after cleanup finds nothing instead of freed memory.
        static readonly ConcurrentDictionary<long, MacTap> taps = new ConcurrentDictionary<long, MacTap>();
        static long lastTap;
        static readonly IOProc onAudio = OnAudio; // kept here so the collector never frees what Core Audio calls

        void ListenMac()
        {
            uint output = DefaultOutput();
            if (output == 0) return; // no output device at all
            uint tap = 0, aggregate = 0;
            IntPtr proc = IntPtr.Zero;
            bool started = false;
            long key = Interlocked.Increment(ref lastTap);
            try
            {
                tap = CreateTap();
                string tapUid = StringProperty(tap, Selector("tuid"));
                if (tapUid == null) throw new InvalidOperationException("tap has no UID");
                aggregate = CreateAggregate(tapUid);
                double rate = DoubleProperty(aggregate, Selector("nsrt"));
                MacTap state = new MacTap { Analyzer = Analyzer, Rate = rate > 0 ? (int)Math.Round(rate) : 48000, Heard = Environment.TickCount64 };
                taps[key] = state;
                Check(AudioDeviceCreateIOProcID(aggregate, onAudio, new IntPtr(key), out proc), "IOProc");
                if (stopping) return; // setting up can take seconds on a busy computer
                Check(AudioDeviceStart(aggregate, proc), "start");
                started = true;
                device = StringProperty(output, Selector("lnam")) ?? "default output";
                for (int tick = 1; !stopping; tick++)
                {
                    Thread.Sleep(50);
                    if (tick % 20 != 0) continue;
                    // Rebuilt on a new default output so the name follows it, and when nothing arrives at all, as when the audio server restarts.
                    if (DefaultOutput() != output) return;
                    if (Environment.TickCount64 - Volatile.Read(ref state.Heard) > 3000) return;
                }
            }
            finally
            {
                if (started) AudioDeviceStop(aggregate, proc);
                if (proc != IntPtr.Zero) AudioDeviceDestroyIOProcID(aggregate, proc);
                if (aggregate != 0) AudioHardwareDestroyAggregateDevice(aggregate);
                if (tap != 0) AudioHardwareDestroyProcessTap(tap);
                MacTap gone;
                taps.TryRemove(key, out gone);
            }
        }

        /// What one tap needs while Core Audio calls it, on its own real-time thread.
        sealed class MacTap
        {
            public SoundAnalyzer Analyzer;
            public int Rate;
            public long Heard;
            public float[] Samples = new float[0], Mono = new float[0];
        }

        static int OnAudio(uint device, IntPtr now, IntPtr input, IntPtr inputTime, IntPtr output, IntPtr outputTime, IntPtr client)
        {
            try
            {
                MacTap t;
                if (input == IntPtr.Zero || !taps.TryGetValue(client.ToInt64(), out t)) return 0;
                // AudioBufferList: a count, then (after padding) buffers of channel count, byte size and data pointer.
                int buffers = Marshal.ReadInt32(input), channels = 0, frames = int.MaxValue;
                for (int b = 0; b < buffers; b++)
                {
                    IntPtr at = input + 8 + 16 * b;
                    int c = Marshal.ReadInt32(at), bytes = Marshal.ReadInt32(at, 4);
                    if (c < 1) continue;
                    channels += c;
                    frames = Math.Min(frames, bytes / (4 * c));
                }
                if (channels == 0 || frames == int.MaxValue) return 0;
                if (t.Mono.Length < frames) t.Mono = new float[frames];
                Array.Clear(t.Mono, 0, frames);
                for (int b = 0; b < buffers; b++)
                {
                    IntPtr at = input + 8 + 16 * b;
                    int c = Marshal.ReadInt32(at);
                    IntPtr data = Marshal.ReadIntPtr(at, 8);
                    if (c < 1 || data == IntPtr.Zero) continue;
                    if (t.Samples.Length < frames * c) t.Samples = new float[frames * c];
                    Marshal.Copy(data, t.Samples, 0, frames * c); // the HAL hands IOProcs 32-bit floats
                    SoundMix.AddToMono(t.Samples, frames, c, 1f / channels, t.Mono);
                }
                t.Analyzer.Add(t.Mono, frames, t.Rate);
                Volatile.Write(ref t.Heard, Environment.TickCount64);
            }
            catch (Exception) { } // nothing may escape into Core Audio's thread
            return 0;
        }

        /// A stereo tap of every process, private to this app.
        static uint CreateTap()
        {
            NativeLibrary.Load(Foundation); // CATapDescription is an Objective-C class and needs Foundation loaded
            NativeLibrary.Load(CoreAudio);
            IntPtr type = objc_getClass("CATapDescription");
            if (type == IntPtr.Zero) throw new PlatformNotSupportedException("process taps need macOS 14.2");
            IntPtr pool = objc_autoreleasePoolPush();
            IntPtr none = CFArrayCreate(IntPtr.Zero, IntPtr.Zero, 0, Export(CoreFoundation, "kCFTypeArrayCallBacks"));
            IntPtr description = IntPtr.Zero;
            try
            {
                description = Send(Send(type, "alloc"), "initStereoGlobalTapButExcludeProcesses:", none);
                if (description == IntPtr.Zero) throw new InvalidOperationException("tap description");
                SendBool(description, "setPrivate:", true);
                uint tap;
                Check(AudioHardwareCreateProcessTap(description, out tap), "tap");
                return tap;
            }
            finally
            {
                if (description != IntPtr.Zero) Send(description, "release");
                CFRelease(none);
                objc_autoreleasePoolPop(pool);
            }
        }

        /// A private aggregate device with the tap as its only input, so no microphone is opened.
        static uint CreateAggregate(string tapUid)
        {
            List<IntPtr> made = new List<IntPtr>(); // released together once the dictionaries hold their own references
            Func<IntPtr, IntPtr> keep = cf => { made.Add(cf); return cf; };
            IntPtr keys = Export(CoreFoundation, "kCFTypeDictionaryKeyCallBacks"), values = Export(CoreFoundation, "kCFTypeDictionaryValueCallBacks");
            IntPtr description = keep(CFDictionaryCreateMutable(IntPtr.Zero, 0, keys, values));
            IntPtr subTap = keep(CFDictionaryCreateMutable(IntPtr.Zero, 0, keys, values));
            IntPtr tapList = keep(CFArrayCreateMutable(IntPtr.Zero, 0, Export(CoreFoundation, "kCFTypeArrayCallBacks")));
            Action<IntPtr, string, IntPtr> set = (dictionary, key, value) => CFDictionarySetValue(dictionary, keep(CFString(key)), keep(value));
            try
            {
                set(description, "name", CFString("GK64 RGB sound"));
                set(description, "uid", CFString("GK64RGB-" + Guid.NewGuid()));
                set(description, "private", CFNumber(1));
                set(description, "stacked", CFNumber(0));
                set(subTap, "uid", CFString(tapUid));
                set(subTap, "drift", CFNumber(1));
                CFArrayAppendValue(tapList, subTap);
                CFDictionarySetValue(description, keep(CFString("taps")), tapList);
                uint aggregate;
                Check(AudioHardwareCreateAggregateDevice(description, out aggregate), "aggregate device");
                return aggregate;
            }
            finally { foreach (IntPtr cf in made) CFRelease(cf); }
        }

        static uint DefaultOutput()
        {
            Address a = new Address { Selector = Selector("dOut"), Scope = Selector("glob") };
            uint size = 4, id;
            return AudioObjectGetPropertyData(1, ref a, 0, IntPtr.Zero, ref size, out id) == 0 ? id : 0;
        }

        static string StringProperty(uint id, uint selector)
        {
            Address a = new Address { Selector = selector, Scope = Selector("glob") };
            uint size = (uint)IntPtr.Size;
            IntPtr s;
            if (AudioObjectGetPropertyData(id, ref a, 0, IntPtr.Zero, ref size, out s) != 0 || s == IntPtr.Zero) return null;
            try { return CFStringToString(s); } finally { CFRelease(s); }
        }

        static double DoubleProperty(uint id, uint selector)
        {
            Address a = new Address { Selector = selector, Scope = Selector("glob") };
            uint size = 8;
            double d;
            return AudioObjectGetPropertyData(id, ref a, 0, IntPtr.Zero, ref size, out d) == 0 ? d : 0;
        }

        static void Check(int status, string what) { if (status != 0) throw new InvalidOperationException(what + " failed: " + status); }

        /// Core Audio's four-character codes, such as 'dOut'.
        public static uint Selector(string code) { return (uint)(code[0] << 24 | code[1] << 16 | code[2] << 8 | code[3]); }

        static IntPtr Export(string library, string name) { return NativeLibrary.GetExport(NativeLibrary.Load(library), name); }

        static IntPtr CFString(string s) { return CFStringCreateWithCString(IntPtr.Zero, s, 0x08000100); }
        static IntPtr CFNumber(int n) { return CFNumberCreate(IntPtr.Zero, 3, ref n); }

        static string CFStringToString(IntPtr s)
        {
            long size = CFStringGetMaximumSizeForEncoding(CFStringGetLength(s), 0x08000100) + 1;
            byte[] bytes = new byte[size];
            if (!CFStringGetCString(s, bytes, size, 0x08000100)) return null;
            int end = Array.IndexOf(bytes, (byte)0);
            return System.Text.Encoding.UTF8.GetString(bytes, 0, end < 0 ? bytes.Length : end);
        }

        static IntPtr Send(IntPtr target, string selector) { return objc_msgSend(target, sel_registerName(selector)); }
        static IntPtr Send(IntPtr target, string selector, IntPtr argument) { return objc_msgSend(target, sel_registerName(selector), argument); }
        static void SendBool(IntPtr target, string selector, bool argument) { objc_msgSend_bool(target, sel_registerName(selector), argument); }

        [StructLayout(LayoutKind.Sequential)] struct Address { public uint Selector, Scope, Element; }
        delegate int IOProc(uint device, IntPtr now, IntPtr input, IntPtr inputTime, IntPtr output, IntPtr outputTime, IntPtr client);

        [DllImport(CoreAudio)] static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, out uint data);
        [DllImport(CoreAudio)] static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, out IntPtr data);
        [DllImport(CoreAudio)] static extern int AudioObjectGetPropertyData(uint id, ref Address address, uint qualifierSize, IntPtr qualifier, ref uint size, out double data);
        [DllImport(CoreAudio)] static extern int AudioHardwareCreateProcessTap(IntPtr description, out uint tap);
        [DllImport(CoreAudio)] static extern int AudioHardwareDestroyProcessTap(uint tap);
        [DllImport(CoreAudio)] static extern int AudioHardwareCreateAggregateDevice(IntPtr description, out uint device);
        [DllImport(CoreAudio)] static extern int AudioHardwareDestroyAggregateDevice(uint device);
        [DllImport(CoreAudio)] static extern int AudioDeviceCreateIOProcID(uint device, IOProc proc, IntPtr client, out IntPtr procId);
        [DllImport(CoreAudio)] static extern int AudioDeviceDestroyIOProcID(uint device, IntPtr procId);
        [DllImport(CoreAudio)] static extern int AudioDeviceStart(uint device, IntPtr procId);
        [DllImport(CoreAudio)] static extern int AudioDeviceStop(uint device, IntPtr procId);

        [DllImport(CoreFoundation)] static extern void CFRelease(IntPtr cf);
        [DllImport(CoreFoundation)] static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string s, uint encoding);
        [DllImport(CoreFoundation)] static extern long CFStringGetLength(IntPtr s);
        [DllImport(CoreFoundation)] static extern long CFStringGetMaximumSizeForEncoding(long length, uint encoding);
        [DllImport(CoreFoundation)] [return: MarshalAs(UnmanagedType.I1)] static extern bool CFStringGetCString(IntPtr s, byte[] buffer, long size, uint encoding);
        [DllImport(CoreFoundation)] static extern IntPtr CFNumberCreate(IntPtr allocator, long type, ref int value);
        [DllImport(CoreFoundation)] static extern IntPtr CFArrayCreate(IntPtr allocator, IntPtr values, long count, IntPtr callbacks);
        [DllImport(CoreFoundation)] static extern IntPtr CFArrayCreateMutable(IntPtr allocator, long capacity, IntPtr callbacks);
        [DllImport(CoreFoundation)] static extern void CFArrayAppendValue(IntPtr array, IntPtr value);
        [DllImport(CoreFoundation)] static extern IntPtr CFDictionaryCreateMutable(IntPtr allocator, long capacity, IntPtr keyCallbacks, IntPtr valueCallbacks);
        [DllImport(CoreFoundation)] static extern void CFDictionarySetValue(IntPtr dictionary, IntPtr key, IntPtr value);

        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC)] static extern IntPtr objc_msgSend(IntPtr target, IntPtr selector);
        [DllImport(ObjC)] static extern IntPtr objc_msgSend(IntPtr target, IntPtr selector, IntPtr argument);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void objc_msgSend_bool(IntPtr target, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool argument);
        [DllImport(ObjC)] static extern IntPtr objc_autoreleasePoolPush();
        [DllImport(ObjC)] static extern void objc_autoreleasePoolPop(IntPtr pool);
    }
}
