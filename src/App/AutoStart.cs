using System;
using System.IO;
using System.Security;

namespace Gk64Rgb.App
{
    /// Starting with the computer, in the background (--tray): a launch agent on macOS, an autostart entry on Linux.
    static class AutoStart
    {
        const string Label = "io.github.brianlima.gk64-rgb";

        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }

        static string FilePath
        {
            get
            {
                return OperatingSystem.IsMacOS() ? Path.Combine(Home, "Library", "LaunchAgents", Label + ".plist")
                    : Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(Home, ".config"), "autostart", "gk64-rgb.desktop");
            }
        }

        public static bool Enabled
        {
            get { return File.Exists(FilePath); }
            set
            {
                if (!value) { File.Delete(FilePath); return; }
                // The app as it is now, so moving it later needs this switched off and on again, as on Windows.
                string app = Environment.ProcessPath;
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, OperatingSystem.IsMacOS() ? Plist(app) : Desktop(app));
            }
        }

        static string Plist(string app)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
                "<plist version=\"1.0\"><dict>\n" +
                "  <key>Label</key><string>" + Label + "</string>\n" +
                "  <key>ProgramArguments</key><array><string>" + SecurityElement.Escape(app) + "</string><string>--tray</string></array>\n" +
                "  <key>RunAtLoad</key><true/>\n" +
                "  <key>ProcessType</key><string>Interactive</string>\n" +
                "</dict></plist>\n";
        }

        static string Desktop(string app)
        {
            return "[Desktop Entry]\nType=Application\nName=GK64 RGB\nComment=Lighting for the GK64 keyboard\n" +
                "Exec=\"" + app.Replace("\"", "\\\"") + "\" --tray\nX-GNOME-Autostart-enabled=true\n";
        }
    }
}
