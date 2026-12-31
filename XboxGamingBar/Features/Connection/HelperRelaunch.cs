namespace XboxGamingBar
{
    // One tick every three seconds. Keep watching for a late heartbeat after the cap.
    internal sealed class HelperRelaunch
    {
        private const int MaxAttempts = 4;
        private int attempts;
        private int ticks;

        internal HelperRelaunch(bool canLaunch = true)
        {
            if (!canLaunch) attempts = MaxAttempts;
        }

        internal bool ShouldLaunch(bool heartbeatChanged)
        {
            if (heartbeatChanged)
            {
                ticks = 0;
                return false;
            }
            if (attempts >= MaxAttempts || ++ticks < (5 << attempts)) return false;
            ticks = 0;
            attempts++;
            return true;
        }
    }
}
