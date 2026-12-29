using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Gk64Rgb;

/// A keyboard that is plugged in but no longer answers.
public static class SilenceTests
{
    /// The app's tries to connect every two seconds, in pretend time.
    sealed class World
    {
        public double Now;
        public bool Silent = true, RestartHelps = true;
        public uint Model = Layout.ModelId;
        public Exception Instead;
        public readonly List<string> Restarted = new List<string>();
        public readonly KeyboardOpener Opener;

        public World(string known)
        {
            Opener = new KeyboardOpener(known, path =>
            {
                if (Instead != null) throw Instead;
                if (Silent) throw new SilentException("Keyboard did not answer command 01");
                return new Keyboard(new FakeKeyboard { Model = Model });
            }, path => { Restarted.Add(Now + " " + path); if (RestartHelps) Silent = false; }, () => Now);
        }

        public bool Try(string path = "gk64")
        {
            try { Opener.Open(path).Dispose(); return true; }
            catch (IOException) { return false; }
            finally { Now += 2; }
        }

        public string Restarts { get { return string.Join(", ", Restarted); } }
    }

    static World KnownKeyboard() { return new World("gk64"); }

    public static void ASilentKeyboardIsRestartedAfterSixSeconds()
    {
        World w = KnownKeyboard();
        for (int i = 0; i < 3; i++) { Check.True(!w.Try(), "connected too soon"); Check.Equal("", w.Restarts); Check.Equal(Silence.None, w.Opener.Silence); }
        Check.True(!w.Try(), "this try restarts it"); Check.Equal("6 gk64", w.Restarts); Check.Equal(Silence.Restarting, w.Opener.Silence);
        Check.True(w.Try(), "connects after the restart"); Check.Equal(Silence.None, w.Opener.Silence);
    }

    public static void AfterTwoRestartsThatDidNotHelpItStops()
    {
        World w = KnownKeyboard(); w.RestartHelps = false;
        for (int i = 0; i < 9; i++) { w.Try(); Check.Equal(i < 3 ? Silence.None : Silence.Restarting, w.Opener.Silence, "try " + i); }
        for (int i = 0; i < 30; i++) w.Try();
        Check.Equal("6 gk64, 14 gk64", w.Restarts); Check.Equal(Silence.Stuck, w.Opener.Silence);
        w.Silent = false; Check.True(w.Try(), "still connects once the cable was pulled"); Check.Equal(Silence.None, w.Opener.Silence);
        w.Silent = true; w.RestartHelps = true; for (int i = 0; i < 4; i++) w.Try();
        Check.Equal(3, w.Restarted.Count, "restarts, now that it had answered in between");
    }

    public static void AKeyboardThatNeverAnsweredAsAGk64IsNeverRestarted()
    {
        foreach (string known in new[] { null, "another" })
        {
            World w = new World(known);
            for (int i = 0; i < 20; i++) w.Try();
            Check.Equal("", w.Restarts); Check.Equal(Silence.Stuck, w.Opener.Silence); Check.Equal(known, w.Opener.Known);
        }
        World other = new World(null) { Silent = false, Model = 1 };
        Check.True(other.Try(), "opens"); Check.Equal(null, other.Opener.Known, "another model");
        other.Silent = true; for (int i = 0; i < 20; i++) other.Try();
        Check.Equal("", other.Restarts);
    }

    public static void AKeyboardIsKnownOnceItAnsweredAsAGk64()
    {
        World w = new World(null) { Silent = false };
        w.Try(); Check.Equal("gk64", w.Opener.Known);
        w.Silent = true; for (int i = 0; i < 4; i++) w.Try();
        Check.Equal(1, w.Restarted.Count);
    }

    public static void TriesFarApartDoNotCountTogether()
    {
        World w = KnownKeyboard();
        w.Try(); w.Try(); w.Now += 3600; // the PC slept
        for (int i = 0; i < 3; i++) w.Try();
        Check.Equal("", w.Restarts);
        w.Try(); Check.Equal(1, w.Restarted.Count);
    }

    const string LinuxPort = "/sys/devices/pci0000:00/0000:00:14.0/usb1/1-4/1-4.2/1-4.2:1.1";

    /// Linux numbers a keyboard anew each time it connects.
    public static void ALinuxKeyboardIsRecognizedAfterReconnecting()
    {
        World w = new World(null) { Silent = false };
        w.Try(LinuxPort + "/0003:1EA7:0907.0005/hidraw/hidraw3"); Check.Equal(LinuxPort, w.Opener.Known);
        w.Silent = true; w.RestartHelps = false;
        for (int i = 0; i < 4; i++) w.Try(LinuxPort + "/0003:1EA7:0907.001A/hidraw/hidraw12");
        Check.Equal("8 " + LinuxPort + "/0003:1EA7:0907.001A/hidraw/hidraw12", w.Restarts, "restarted under its present name");
        w = new World(LinuxPort);
        for (int i = 0; i < 4; i++) w.Try(LinuxPort.Replace("1-4.2", "1-3") + "/0003:1EA7:0907.001A/hidraw/hidraw12");
        Check.Equal("", w.Restarts, "another port");
    }

    public static void OtherPathsAreKeptWhole()
    {
        foreach (string p in new[] { "IOService:/AppleARMPE/arm-io@10F00000/usb-drd1/GK64@01120000/IOUSBHostInterface@1/AppleUserUSBHostHIDDevice", @"\\?\hid#vid_1ea7&pid_0907&mi_01#b&1&0&0000#{x}" }) Check.Equal(p, HidPort.Place(p));
    }

    /// The clock counts through sleep, so it is the computer's, which can also be set back.
    public static void SettingTheClockBackStartsTheCountAgain()
    {
        World w = KnownKeyboard(); w.Now = 7200; w.Try(); w.Try(); w.Now = 3600;
        for (int i = 0; i < 3; i++) w.Try();
        Check.Equal("", w.Restarts);
        w.Try(); Check.Equal("3606 gk64", w.Restarts);
    }

    public static void OtherTroubleNeverRestartsIt()
    {
        World w = KnownKeyboard(); w.Instead = new IOException("Could not open the keyboard (error 32)");
        for (int i = 0; i < 20; i++) w.Try();
        Check.Equal("", w.Restarts); Check.Equal(Silence.None, w.Opener.Silence);
    }

    public static void ARestartThatCannotBeSentIsNoCrash()
    {
        foreach (Exception e in new Exception[] { new IOException("gone"), new UnauthorizedAccessException(), new ObjectDisposedException("port"), new OperationCanceledException() })
        {
            double now = 0; Exception each = e;
            KeyboardOpener o = new KeyboardOpener("gk64", path => { throw new SilentException("quiet"); }, path => { throw each; }, () => now);
            for (int i = 0; i < 20; i++, now += 2)
                try { o.Open("gk64"); } catch (SilentException) { } // anything else ends the test
            Check.Equal(Silence.Stuck, o.Silence);
        }
    }

    public static void OnlyAKeyboardThatSaysNothingAtAllCountsAsSilent()
    {
        FakeKeyboard mute = new FakeKeyboard { OnWrite = r => false };
        // Answers the first question only: something is there, perhaps busy with another program.
        FakeKeyboard busy = new FakeKeyboard { OnWrite = r => r[2] == Protocol.InfoBuffers };
        Check.Equal("silent, heard", string.Join(", ", new[] { mute, busy }.Select(f =>
        {
            try { new Keyboard(f); return "connected"; }
            catch (SilentException) { return "silent"; }
            catch (IOException) { return "heard"; }
        })));
    }

    public static void AmongSeveralASilentOneIsStillReportedAsSilent()
    {
        uint other;
        try { Keyboard.FirstOf(new[] { "a" }, p => { throw new SilentException("quiet"); }, out other); Check.True(false, "nothing was thrown"); }
        catch (SilentException) { }
    }

    /// Codes 2 and 3 of the same command put the keyboard into its firmware update modes.
    public static void TheRestartIsThePlainOne()
    {
        byte[] r = Protocol.Restart();
        Check.Equal("00-03-01-00-00-00-00-F1-B7-00", BitConverter.ToString(r, 0, 10)); // as tested on a real GK64
        Check.True(Protocol.IsValid(r) && r.Skip(9).All(b => b == 0), "valid and without data");
    }

    public static void TheEngineRecoversAndSaysWhatIsGoingOn()
    {
        Func<string, List<string>, World> start = (known, said) =>
        {
            World w = new World(known); Stopwatch clock = Stopwatch.StartNew(); double at = 0;
            Engine e = new Engine(new Profile { Effect = EffectKind.Solid }, true, 1, true, () => { w.Now = at; at += 2; return w.Opener.Open("gk64"); }, w.Opener);
            e.StateChanged += (s, d) => { lock (said) said.Add(s.ToString()); };
            e.Start(); engines.Add(e);
            return w;
        };
        List<string> known1 = new List<string>(), unknown = new List<string>();
        World a = start("gk64", known1), b = start(null, unknown);
        try
        {
            // The engine tries every two seconds: the fourth try restarts, the fifth connects.
            Stopwatch wait = Stopwatch.StartNew();
            while (wait.ElapsedMilliseconds < 12000) { lock (known1) if (known1.Contains("Running")) break; Thread.Sleep(20); }
            lock (known1) Check.Equal("Failed Restarting Running", string.Join(" ", known1));
            lock (unknown) Check.Equal("Failed Stuck", string.Join(" ", unknown));
            Check.Equal(1, a.Restarted.Count); Check.Equal(0, b.Restarted.Count);
            Check.Equal("gk64", engines[0].KnownKeyboard); Check.Equal(null, engines[1].KnownKeyboard);
        }
        finally { foreach (Engine e in engines) e.Dispose(); engines.Clear(); }
    }
    static readonly List<Engine> engines = new List<Engine>();

    public static void TheKnownKeyboardIsRemembered()
    {
        string dir = Path.Combine(Path.GetTempPath(), "gk64-test-" + Guid.NewGuid().ToString("N")), f = Path.Combine(dir, "settings.json");
        try
        {
            AppSettings s = AppSettings.Load(f); Check.Equal(null, s.KnownKeyboard);
            s.KnownKeyboard = @"\\?\hid#vid_1ea7&pid_0907&mi_01#b&1&0&0000#{x}"; s.Save(f);
            Check.Equal(s.KnownKeyboard, AppSettings.Load(f).KnownKeyboard);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    public static void ASilentKeyboardIsNotConnected()
    {
        Check.Equal("Not connected", Mode.Describe(EngineState.Restarting, 5, EffectKind.Solid));
        Check.Equal("Not connected", Mode.Describe(EngineState.Stuck, 5, EffectKind.Solid));
    }
}
