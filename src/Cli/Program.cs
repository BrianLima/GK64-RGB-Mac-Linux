using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Gk64Rgb;

/// Command line tool: checks the connection and plays profiles. It never writes to the keyboard's memory.
static class Program
{
    static int Main(string[] args)
    {
        try
        {
            string command = args.Length == 0 ? "help" : args[0];
            if (command == "check") return CheckKeyboard();
            if (command == "list") return List(FileArgument(args));
            if (command == "play") return Play(FileArgument(args), args.Length > 2 ? args[2] : null);
            Console.WriteLine("gk64-rgb check                       test the connection with a few seconds of light\n" +
                "gk64-rgb list <settings.json>        list the profiles in a settings file\n" +
                "gk64-rgb play <settings.json> [name] light the keyboard with a profile until Ctrl+C\n\n" +
                "The Windows app keeps its settings in %AppData%\\GK64-RGB\\settings.json. Without a file, this computer's own is used:\n" + AppSettings.DefaultPath);
            return command == "help" ? 0 : 2;
        }
        catch (SilentException) { Console.WriteLine("FAILED: The keyboard isn't answering. Unplug its own cable for a few seconds."); return 1; }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Console.WriteLine("FAILED: " + e.Message); return 1; }
    }

    static AppSettings FileArgument(string[] args)
    {
        string file = args.Length > 1 ? args[1] : AppSettings.DefaultPath;
        if (!File.Exists(file)) throw new FileNotFoundException("There is no settings file at " + file);
        return AppSettings.Load(file);
    }

    static int List(AppSettings s)
    {
        for (int i = 0; i < s.Profiles.Count; i++) Console.WriteLine((i == s.Active ? "* " : "  ") + s.Profiles[i].Name + " (" + Mode.EffectNames[(int)s.Profiles[i].Effect] + ")");
        return 0;
    }

    static int CheckKeyboard()
    {
        Console.WriteLine(RuntimeInformation.OSDescription + ", " + RuntimeInformation.ProcessArchitecture);
        Responsive.Raise();
        var paths = HidPort.Find();
        Console.WriteLine("Control interfaces found: " + paths.Count);
        if (paths.Count == 0) { Console.WriteLine("FAILED: no GK64 found. Is it connected by cable?"); return 1; }
        using (Keyboard k = new Keyboard(paths[0]))
        {
            Console.WriteLine("Model " + k.ModelId + (k.ModelId == Layout.ModelId ? " (GK64)" : " (not supported)") + ", firmware " + k.FirmwareVersion);
            if (k.ModelId != Layout.ModelId) return 1;
            k.EnterLive();
            Profile p = new Profile { Effect = EffectKind.Rainbow };
            Stopwatch w = Stopwatch.StartNew();
            int n = 0;
            for (; w.ElapsedMilliseconds < 5000; n++) k.Show(Effects.Render(p, w.Elapsed.TotalSeconds / 2, new Press[0]));
            Console.WriteLine("Rainbow: " + (n / w.Elapsed.TotalSeconds).ToString("0") + " updates per second (20 or more looks smooth)");
            for (int t = 0; t < 2000; t += 40) { k.ShowBuiltIn(Protocol.EffectMic, 20, 4); Thread.Sleep(40); }
            Console.WriteLine("Keyboard mic effect: " + (k.LastEffect[0] == Protocol.EffectMic ? "accepted" : "refused"));
        }
        Console.WriteLine("Everything works. The keyboard is back on its Standard layer.");
        return 0;
    }

    static int Play(AppSettings s, string name)
    {
        Profile p = name == null ? s.Current : s.Profiles.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        if (p == null) { Console.WriteLine("FAILED: there is no profile called " + name); return 1; }
        if (Effects.UsesSound(p.Effect)) Console.WriteLine("Note: this version cannot hear the computer's sound yet, so it shows what the profile shows when nothing is playing.");
        if (Effects.UsesKeyPresses(p.Effect)) Console.WriteLine("Note: this version cannot see key presses yet, so only the background shows.");
        using (ManualResetEventSlim stop = new ManualResetEventSlim())
        using (Engine e = new Engine(p, true, s.ExitLayer, true, null, new KeyboardOpener(s.KnownKeyboard)))
        {
            Console.CancelKeyPress += (o, a) => { a.Cancel = true; stop.Set(); };
            using (PosixSignalRegistration.Create(PosixSignal.SIGTERM, c => { c.Cancel = true; stop.Set(); }))
            {
                e.StateChanged += (state, detail) => Console.WriteLine(state == EngineState.Stuck ? "The keyboard isn't answering. Unplug its own cable for a few seconds."
                    : state == EngineState.Restarting ? "The keyboard stopped answering. Restarting it..."
                    : state + (string.IsNullOrEmpty(detail) ? "" : ": " + detail));
                Console.WriteLine("Playing " + p.Name + " (" + Mode.EffectNames[(int)p.Effect] + "). Press Ctrl+C to stop.");
                e.Start();
                stop.Wait();
            }
        }
        return 0;
    }
}
