using System;

namespace Gk64Rgb
{
    /// What is being done about a keyboard that is plugged in but does not answer.
    public enum Silence { None, Restarting, Stuck }

    /// Opens keyboards, and restarts one that has gone silent. The GK64 sends an answer only once the PC has collected the previous one.
    /// If it loses the PC in between, for example when a USB hub moves to another computer, it goes on typing but never answers again
    /// until it restarts or loses power.
    public sealed class KeyboardOpener
    {
        /// Far longer than a keyboard needs to start up or to clear a layer, which must not be interrupted.
        public const double SilentSeconds = 6;
        public const int MostRestarts = 2;
        const int FewestTries = 3;
        const double LongestGap = 5; // tries further apart, such as before and after the PC slept, do not count together

        readonly Func<string, Keyboard> open;
        readonly Action<string> restart;
        readonly Func<double> seconds;
        string last;
        double since, lastTry;
        int tries, restarts;

        /// Where the GK64 that answered last is plugged in (see HidPort.Place), or null. Only this one is ever restarted, because other devices share its USB id.
        public string Known { get { return known; } }
        volatile string known;

        public Silence Silence { get; private set; }

        /// known comes from an earlier run of the app. The rest is for tests.
        public KeyboardOpener(string known = null, Func<string, Keyboard> open = null, Action<string> restart = null, Func<double> seconds = null)
        {
            this.known = known;
            this.open = open ?? (path => new Keyboard(path));
            this.restart = restart ?? (path => { using (HidPort p = HidPort.Open(path)) p.Write(Protocol.Restart()); });
            this.seconds = seconds ?? (() => DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond); // a Stopwatch stands still while a Mac sleeps
        }

        /// Throws SilentException when nothing answers. Call again every few seconds; it decides when a restart is due.
        public Keyboard Open(string path)
        {
            Keyboard k;
            try { k = open(path); }
            catch (SilentException) { Unanswered(path); throw; }
            if (k.ModelId == Layout.ModelId) { known = HidPort.Place(path); tries = restarts = 0; Silence = Silence.None; }
            return k;
        }

        void Unanswered(string path)
        {
            double now = seconds();
            string place = HidPort.Place(path);
            if (place != last || now < lastTry || now - lastTry > LongestGap) tries = 0;
            if (tries == 0) since = now;
            last = place; lastTry = now; tries++;
            if (tries < FewestTries || now - since < SilentSeconds) return;
            if (place != known || restarts == MostRestarts) { Silence = Silence.Stuck; return; }
            restarts++; tries = 0; Silence = Silence.Restarting;
            try { restart(path); }
            catch (Exception e) { if (!Keyboard.IsLinkError(e)) throw; } // unplugged just now; the next tries will tell
        }
    }
}
