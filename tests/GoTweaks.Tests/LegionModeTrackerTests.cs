using System;
using XboxGamingBarHelper.Devices.Libraries.Legion;
using Xunit;

namespace GoTweaks.Tests
{
    public class LegionModeTrackerTests
    {
        private readonly LegionModeTracker tracker = new LegionModeTracker();

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(255)]
        public void RequiresTwoMatchingReadsAndConsumesConfirmation(int mode)
        {
            int current = mode == 2 ? 1 : 2;
            Assert.False(tracker.ShouldAdopt(current, mode, false, TimeSpan.Zero));
            Assert.True(tracker.ShouldAdopt(current, mode, false, TimeSpan.FromSeconds(10)));
            Assert.False(tracker.ShouldAdopt(mode, mode, false, TimeSpan.FromSeconds(20)));
            Assert.False(tracker.ShouldAdopt(mode, mode, false, TimeSpan.FromSeconds(30)));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        [InlineData(4)]
        [InlineData(2)]
        [InlineData(3)]
        public void FailedUnknownCurrentOrDifferentReadBreaksStreak(int? interruption)
        {
            Assert.False(tracker.ShouldAdopt(2, 1, false, TimeSpan.Zero));
            Assert.False(tracker.ShouldAdopt(2, interruption, false, TimeSpan.FromSeconds(2)));
            Assert.False(tracker.ShouldAdopt(2, 1, false, TimeSpan.FromSeconds(4)));
            Assert.True(tracker.ShouldAdopt(2, 1, false, TimeSpan.FromSeconds(6)));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        [InlineData(4)]
        [InlineData(256)]
        public void RepeatedInvalidReadsAreNeverAdopted(int? mode)
        {
            Assert.False(tracker.ShouldAdopt(2, mode, false, TimeSpan.Zero));
            Assert.False(tracker.ShouldAdopt(2, mode, false, TimeSpan.FromSeconds(10)));
        }

        [Fact]
        public void PendingAndCooldownReadsDoNotCount()
        {
            Assert.False(tracker.ShouldAdopt(2, 3, false, TimeSpan.Zero));
            Assert.False(tracker.ShouldAdopt(2, 3, true, TimeSpan.FromSeconds(2)));
            Assert.False(tracker.ShouldAdopt(2, 3, false, TimeSpan.FromSeconds(4)));
            tracker.RecordOwnChange(TimeSpan.FromSeconds(5));
            Assert.False(tracker.ShouldAdopt(2, 3, false, TimeSpan.FromSeconds(10)));
            Assert.False(tracker.ShouldAdopt(2, 3, false, TimeSpan.FromSeconds(11)));
            Assert.True(tracker.ShouldAdopt(2, 3, false, TimeSpan.FromSeconds(13)));
        }

        [Fact]
        public void OwnChangeBetweenIdlePollsDiscardsFirstRead()
        {
            Assert.False(tracker.ShouldAdopt(2, 3, false, TimeSpan.Zero));
            tracker.RecordOwnChange(TimeSpan.FromSeconds(1));
            Assert.False(tracker.ShouldAdopt(2, 3, false, TimeSpan.FromSeconds(10)));
        }
    }
}
