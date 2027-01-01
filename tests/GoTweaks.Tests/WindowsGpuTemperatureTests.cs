using XboxGamingBarHelper.Performance.Sensors;
using Xunit;

namespace GoTweaks.Tests
{
    public class WindowsGpuTemperatureTests
    {
        [Fact]
        public void VirtualDisplaysRepeatTheRealGpu() =>
            Assert.Equal(69f, WindowsGpuTemperature.Pick(new uint[] { 690, 690, 690 }));

        [Fact]
        public void SoftwareAdaptersAndNonsenseAreIgnored() =>
            Assert.Equal(64.5f, WindowsGpuTemperature.Pick(new uint[] { 0, 645, 65535 }));

        [Fact]
        public void NoValueIsMissing()
        {
            Assert.Equal(-1f, WindowsGpuTemperature.Pick(new uint[0]));
            Assert.Equal(-1f, WindowsGpuTemperature.Pick(new uint[] { 0 }));
        }
    }
}
