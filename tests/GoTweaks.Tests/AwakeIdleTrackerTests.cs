using XboxGamingBarHelper.Power;
using Xunit;

namespace GoTweaks.Tests
{
    public class AwakeIdleTrackerTests
    {
        private const uint Poll = 5000;
        private const uint TenMinutes = 600000;

        [Fact]
        public void CountsIdleTimeWhileAwake()
        {
            var tracker = new AwakeIdleTracker(0);
            uint idle = 0;
            for (uint now = Poll; now <= TenMinutes; now += Poll) idle = tracker.Clamp(now, now);
            Assert.Equal(TenMinutes, idle);
        }

        [Fact]
        public void RecentInputWins()
        {
            var tracker = new AwakeIdleTracker(0);
            tracker.Clamp(Poll, Poll);
            Assert.Equal(42u, tracker.Clamp(2 * Poll, 42));
        }

        // Field log 2026-12-31: "Idle for 3951773299ms (limit 600000ms, DC), hibernating" 11 s after wake.
        [Fact]
        public void FirstPollAfterSleepIsNotIdle_EvenBeforeResumeEvent()
        {
            var tracker = new AwakeIdleTracker(0);
            tracker.Clamp(Poll, Poll);
            Assert.Equal(0u, tracker.Clamp(3951773299, 3951773299));
        }

        [Fact]
        public void ResetRacingAheadOfSampledTickDoesNotDisableTheClamp()
        {
            var tracker = new AwakeIdleTracker(0);
            uint sampled = 1000000;
            tracker.Reset(sampled + 15); // resume handler ran after the timer sampled its tick
            Assert.Equal(0u, tracker.Clamp(sampled, 3951773299));
        }

        [Fact]
        public void SurvivesTickCountWrap()
        {
            uint start = uint.MaxValue - 7000;
            var tracker = new AwakeIdleTracker(start);
            Assert.Equal(Poll, tracker.Clamp(unchecked(start + Poll), uint.MaxValue));
            Assert.Equal(2 * Poll, tracker.Clamp(unchecked(start + 2 * Poll), uint.MaxValue));
        }

        [Fact]
        public void IdleCountsAgainAfterWake()
        {
            var tracker = new AwakeIdleTracker(0);
            uint wake = 90000000;
            tracker.Clamp(wake, wake);
            uint idle = 0;
            for (uint t = Poll; t <= TenMinutes; t += Poll) idle = tracker.Clamp(wake + t, wake + t);
            Assert.Equal(TenMinutes, idle);
        }
    }
}
