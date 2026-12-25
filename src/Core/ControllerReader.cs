using System;
using System.Collections.Generic;

namespace Gk64Rgb
{
    /// Game controllers. Not connected on any system yet, so the controller effect shows only what is behind the buttons.
    public sealed class ControllerReader : IDisposable
    {
        public ControllerState Current { get { return null; } }
        public ControllerState[] All { get { return new ControllerState[0]; } }
        public int Presses { get { return 0; } }
        public Dictionary<string, double> Take() { return new Dictionary<string, double>(); }
        public void Dispose() { }
    }
}
