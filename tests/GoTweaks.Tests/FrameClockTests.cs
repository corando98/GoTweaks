using System;
using XboxGamingBarHelper.AutoTDP;
using Xunit;

namespace GoTweaks.Tests
{
    public class FrameClockTests
    {
        private static readonly DateTime Start = new DateTime(2026, 12, 31, 21, 0, 0);

        /// <summary>Measured on a Legion Go 2 with RTSS: the test game drew, paused at 9 s, went on at 17 s.</summary>
        [Fact]
        public void FollowsTheMeasuredValues()
        {
            var measured = new (double At, double Difference, bool Stale)[]
            {
                (3.1, 5930.02, false), (4.6, 5931.05, false), (6.1, 5933.08, false), (7.6, 5934.11, false),
                (9.1, 5936.15, false), (10.6, 5936.15, false), (12.2, 5936.14, true), (13.7, 5936.14, true),
                (15.2, 5936.14, true), (16.7, 5936.14, true), (18.2, 5944.89, false), (19.7, 5946.92, false),
            };
            var clock = new FrameClock();
            foreach (var m in measured)
                Assert.Equal(m.Stale, clock.IsStale(7, TimeSpan.FromSeconds(m.Difference), Start.AddSeconds(m.At)));
        }

        [Fact]
        public void AGameThatDrawsIsNeverStale()
        {
            var clock = new FrameClock();
            for (int i = 0; i < 40; i++) // four samples a second, RTSS renews its value once a second
                Assert.False(clock.IsStale(7, TimeSpan.FromSeconds(i / 4), Start.AddMilliseconds(250 * i)));
        }

        [Fact]
        public void AnotherGameStartsFresh()
        {
            var clock = new FrameClock();
            clock.IsStale(7, TimeSpan.Zero, Start);
            Assert.False(clock.IsStale(8, TimeSpan.Zero, Start.AddSeconds(30)));
        }
    }
}
