# GK64 RGB for macOS and Linux

Sister project of [GK64 RGB for Windows](https://github.com/BrianLima/GK64-RGB), for the lighting of a GK64 keyboard (USB `1EA7:0907`, model 655491084). It reads and writes the same profiles.

**Early version:** a command line tool that checks the connection and plays profiles. It has been tested with a keyboard on Windows and on a Mac (Apple M1), not yet on a Linux computer. There is no window yet, and game controllers are not read. It never writes to the keyboard's memory.

    gk64-rgb check                        test the connection with a few seconds of light
    gk64-rgb list settings.json           list the profiles in a settings file
    gk64-rgb play settings.json Rainbow   light the keyboard with a profile until Ctrl+C

The Windows app keeps its settings in `%AppData%\GK64-RGB\settings.json`; copy that file over. Without a file name the tool looks in `~/Library/Application Support/GK64-RGB` (macOS) or `~/.config/GK64-RGB` (Linux).

## macOS

The tool is not signed by a registered developer. If macOS blocks it, run `xattr -d com.apple.quarantine gk64-rgb`. If the keyboard cannot be opened, allow your terminal in *System Settings > Privacy & Security > Input Monitoring*. The same permission lets ripple and reactive see which keys of the GK64 you press; nothing is recorded. Sound effects listen to what the computer plays through a Core Audio tap (macOS 14.2 or later), which needs *Screen & System Audio Recording* permission.

## Linux

Opening the keyboard needs a rule, once:

    sudo cp 70-gk64-rgb.rules /etc/udev/rules.d/
    sudo udevadm control --reload

Then plug the keyboard in again. Sound effects listen to the default output through PulseAudio or PipeWire (`libpulse-simple.so.0`, often in the `libpulse0` package).

## Building

With the .NET 10 SDK: `dotnet run --project tests` runs the tests, `dotnet run --project src/Cli -- check` runs the tool. GitHub Actions tests every push on macOS, Linux and Windows and builds the downloads.

Most of `src/Core` and `tests` is copied from the Windows project; `HidPort.cs`, `KeyWatcher.cs`, `SoundCapture.cs`, `ControllerReader.cs` and the reading and writing in `Settings.cs` are different here.

## License

GPL v3, see [LICENSE](LICENSE). Uses [HidSharp](https://software.seekye.com/hidsharp) (Apache 2.0).
