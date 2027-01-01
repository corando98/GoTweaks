using Shared.Data;
using Xunit;

namespace GoTweaks.Tests
{
    public class ScrollWheelRemapTests
    {
        [Theory]
        [InlineData(-1, false, 0)]
        [InlineData(0, false, 0)]
        [InlineData(1, true, 0)]
        [InlineData(2, true, 1)]
        [InlineData(3, true, 2)]
        [InlineData(4, true, 3)]
        [InlineData(5, false, 0)]
        public void MovementAlwaysTargetsUnifiedScroll(int selection, bool enabled, int action)
        {
            Assert.Equal(("Scroll", enabled, action), ScrollWheelRemap.FromSelection(selection, false));
        }

        [Fact]
        public void DisablingClickLeavesMovementAlone()
        {
            Assert.Equal(("Click", false, 0), ScrollWheelRemap.FromSelection(0, true));
        }
    }
}
