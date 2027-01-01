using Shared.Utilities;
using Xunit;

namespace GoTweaks.Tests
{
    public class LegionFanSpeedTests
    {
        [Theory]
        [InlineData(0, 1)]
        [InlineData(10, 1)]
        [InlineData(11, 1540)]
        [InlineData(21, 1540)]
        [InlineData(22, 1540)]
        [InlineData(23, 1610)]
        [InlineData(50, 3500)]
        [InlineData(100, 7000)]
        [InlineData(120, 7000)]
        public void FanNeverGetsASpeedItCannotRun(int percent, int rpm) =>
            Assert.Equal(rpm, LegionFanSpeed.TargetRpm(percent));
    }
}
