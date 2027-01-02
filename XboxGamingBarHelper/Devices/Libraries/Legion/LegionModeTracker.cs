using System;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    internal sealed class LegionModeTracker
    {
        private int? candidate;
        private TimeSpan? lastOwnChange;

        public void RecordOwnChange(TimeSpan now)
        {
            candidate = null;
            lastOwnChange = now;
        }

        public bool ShouldAdopt(int current, int? observed, bool pending, TimeSpan now)
        {
            if (pending || (lastOwnChange.HasValue && now - lastOwnChange.Value <= TimeSpan.FromSeconds(5))
                || observed == current || (observed != 1 && observed != 2 && observed != 3 && observed != 255))
            {
                candidate = null;
                return false;
            }

            bool confirmed = candidate == observed;
            candidate = confirmed ? (int?)null : observed;
            return confirmed;
        }
    }
}
