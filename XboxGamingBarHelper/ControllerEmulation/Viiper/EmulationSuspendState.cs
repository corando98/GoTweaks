using System.Threading;

namespace XboxGamingBarHelper.ControllerEmulation.Viiper
{
    internal sealed class EmulationSuspendState
    {
        private int suspended;

        public bool Suspended => Volatile.Read(ref suspended) != 0;

        // Only a transition back to awake needs a reconciliation.
        public bool SetSuspended(bool sleeping)
        {
            int previous = Interlocked.Exchange(ref suspended, sleeping ? 1 : 0);
            return !sleeping && previous != 0;
        }
    }
}
