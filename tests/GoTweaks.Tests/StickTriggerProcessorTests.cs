using Shared.Data;
using Xunit;

namespace GoTweaks.Tests
{
    public class StickTriggerProcessorTests
    {
        [Theory]
        [InlineData(DeadzoneShape.ScaledRadial)]
        [InlineData(DeadzoneShape.Radial)]
        [InlineData(DeadzoneShape.Axial)]
        public void ZeroDeadzonePreservesCenterAndFullDeflectionWithinOneCount(DeadzoneShape shape)
        {
            var config = StickConfig.Default;
            config.Shape = shape;
            StickTriggerProcessor.TransformStick(0, 0, config, out var x, out var y);
            Assert.Equal(0, x);
            Assert.Equal(0, y);
            StickTriggerProcessor.TransformStick(short.MinValue, short.MaxValue, config, out x, out y);
            Assert.InRange((int)x, short.MinValue, short.MinValue + 1);
            Assert.InRange((int)y, short.MaxValue - 1, short.MaxValue);
        }

        [Fact]
        public void DefaultStickPassthroughPreservesSmallestNonzeroInputs()
        {
            StickTriggerProcessor.TransformStick(1, -1, StickConfig.Default, out var x, out var y);
            Assert.Equal(1, x);
            Assert.Equal(-1, y);
        }

        [Fact]
        public void DefaultStickPreservesEveryCount()
        {
            for (int i = short.MinValue; i <= short.MaxValue; i++)
            {
                StickTriggerProcessor.TransformStick((short)i, (short)~i, StickConfig.Default, out var x, out var y);
                Assert.Equal((short)i, x);
                Assert.Equal((short)~i, y);
            }
        }

        [Fact]
        public void AxialDeadzoneSuppressesOneAxisBeforeAntiDeadzone()
        {
            var config = StickConfig.Default;
            config.Shape = DeadzoneShape.Axial;
            config.DeadzoneX = config.DeadzoneY = 0.25f;
            config.AntiDeadzoneX = config.AntiDeadzoneY = 0.5f;
            StickTriggerProcessor.TransformStick(8192, -8193, config, out var x, out var y);
            Assert.Equal(0, x);
            Assert.InRange((int)y, -16385, -16383);
        }

        [Fact]
        public void ZeroDeadzoneAndFullRangePassThroughEveryTriggerValue()
        {
            for (int raw = 0; raw <= byte.MaxValue; raw++)
                Assert.Equal((byte)raw, StickTriggerProcessor.TransformTrigger((byte)raw, TriggerConfig.Default));
        }

        [Fact]
        public void InvertedTriggerRangeStillAppliesInputThresholdAndOutputCapIndependently()
        {
            var config = new TriggerConfig { DeadzoneStart = 0.8f, RangeMax = 0.2f };
            Assert.Equal(0, StickTriggerProcessor.TransformTrigger(204, config));
            Assert.InRange((int)StickTriggerProcessor.TransformTrigger(230, config), 25, 26);
            Assert.Equal(51, StickTriggerProcessor.TransformTrigger(255, config));
        }
    }
}
