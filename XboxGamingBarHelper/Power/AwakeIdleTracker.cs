namespace XboxGamingBarHelper.Power
{
    /// <summary>
    /// Limits an OS-reported idle time to the time the device has actually been awake.
    /// GetLastInputInfo keeps counting through sleep and a power-button wake is not input,
    /// so right after waking the raw value looks like hours of idling.
    ///
    /// Detects sleep itself from the gap between polls instead of relying on the resume
    /// event, which arrives seconds after the first post-wake timer tick. All tick values
    /// are Environment.TickCount cast to uint; the arithmetic is wrap-safe.
    /// </summary>
    internal sealed class AwakeIdleTracker
    {
        private readonly object sync = new object();
        private readonly uint maxPollGapMs;
        private uint baselineTick;
        private uint lastPollTick;

        /// <param name="nowTick">Current tick; idle time is counted from here.</param>
        /// <param name="maxPollGapMs">A longer gap between polls means the device slept.</param>
        public AwakeIdleTracker(uint nowTick, uint maxPollGapMs = 30000)
        {
            this.maxPollGapMs = maxPollGapMs;
            Reset(nowTick);
        }

        /// <summary>Restarts the count, e.g. when a resume event arrives.</summary>
        public void Reset(uint nowTick)
        {
            lock (sync)
            {
                baselineTick = nowTick;
                lastPollTick = nowTick;
            }
        }

        /// <summary>Call once per poll. Returns the idle time to compare with the timeout.</summary>
        public uint Clamp(uint nowTick, uint reportedIdleMs)
        {
            lock (sync)
            {
                // Also true when Reset ran after the caller sampled nowTick: the subtraction
                // wraps to a huge gap, which must restart the count, not disable the clamp.
                if (unchecked(nowTick - lastPollTick) > maxPollGapMs)
                {
                    baselineTick = nowTick;
                }
                lastPollTick = nowTick;

                uint awakeMs = unchecked(nowTick - baselineTick);
                return reportedIdleMs < awakeMs ? reportedIdleMs : awakeMs;
            }
        }
    }
}
