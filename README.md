# GK64 RGB for macOS and Linux

Sister project of [GK64 RGB for Windows](https://github.com/BrianLima/GK64-RGB), for the lighting of a GK64 keyboard (USB `1EA7:0907`, model 655491084). It reads and writes the same profiles.

**Early version.** It has been tested with a keyboard on a Mac (Apple M1), not yet on a Linux computer.

**Download** the latest version from [Releases](https://github.com/BrianLima/GK64-RGB-Mac-Linux/releases): one file for Apple Silicon Macs, one for Intel Macs, one for Linux. Each has the app and the command line tool.

**The app** has the Windows app's window: a live picture of the keyboard, profiles, every effect with its settings, the color picker and palettes, painting keys one by one, sound effects that follow what the computer plays, ripple and reactive following the keys you press, saving lighting to the keyboard's own layers, the built-in effects and hotkeys page, a menu bar icon, and starting with the computer. Game controllers work in the Windows app only.

**The command line tool** checks the connection and plays profiles. It never writes to the keyboard's memory.

    gk64-rgb check                        test the connection with a few seconds of light
    gk64-rgb list settings.json           list the profiles in a settings file
    gk64-rgb play settings.json Rainbow   light the keyboard with a profile until Ctrl+C

Both read and write the same settings file as the Windows app, which keeps it in `%AppData%\GK64-RGB\settings.json`; copy that file over. Without a file name the tool looks in `~/Library/Application Support/GK64-RGB` (macOS) or `~/.config/GK64-RGB` (Linux).

**If the keyboard stops answering:** the GK64 can go silent when it loses its connection at the wrong moment, for example when you move a USB hub to another computer. It still types, but no lighting app can reach it. If the app has used the keyboard on that USB port before, it restarts it after about 7 seconds, at most twice; nothing stored on the keyboard changes. If that does not help, pull the cable out of the keyboard itself for a few seconds. Moving only the hub is not enough when the hub has its own power. The restart has been tested with a keyboard on Windows only.

## macOS

Neither the app nor the tool is signed by a registered developer. If macOS blocks one, run `xattr -dr com.apple.quarantine "GK64 RGB.app"` (or `gk64-rgb`). If the keyboard cannot be opened, allow the app (or your terminal, for the tool) in *System Settings > Privacy & Security > Input Monitoring*. The same permission lets ripple and reactive see which keys of the GK64 you press; nothing is recorded. Sound effects listen to what the computer plays through a Core Audio tap (macOS 14.2 or later), which needs *Screen & System Audio Recording* permission.

## Linux

Opening the keyboard needs a rule, once:

    sudo cp 70-gk64-rgb.rules /etc/udev/rules.d/
    sudo udevadm control --reload

Then plug the keyboard in again. Sound effects listen to the default output through PulseAudio or PipeWire (`libpulse-simple.so.0`, often in the `libpulse0` package).

## Building

With the .NET 10 SDK: `dotnet run --project tests` runs the tests, `dotnet build src/App` builds the app (on a Mac as `src/App/bin/Debug/net10.0/GK64 RGB.app`), `dotnet run --project src/Cli -- check` runs the tool. The app uses [Eto.Forms](https://github.com/picoe/Eto): its own Cocoa controls on macOS, GTK 3 on Linux. GitHub Actions tests every push on macOS, Linux and Windows and builds the downloads.

Most of `src/Core` and `tests` is copied from the Windows project; `HidPort.cs`, `KeyboardOpener.cs`, `KeyWatcher.cs`, `SoundCapture.cs`, `ControllerReader.cs` and the reading and writing in `Settings.cs` are different here.

## License

GPL v3, see [LICENSE](LICENSE). Uses [HidSharp](https://software.seekye.com/hidsharp) (Apache 2.0) and [Eto.Forms](https://github.com/picoe/Eto) (BSD 3-Clause).
