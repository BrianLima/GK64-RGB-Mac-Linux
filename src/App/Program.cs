using System;
using Eto.Forms;

namespace Gk64Rgb.App
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            new Application(OperatingSystem.IsMacOS() ? Eto.Platforms.Mac64 : Eto.Platforms.Gtk).Run(new MainForm());
        }
    }
}
