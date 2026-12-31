using XboxGamingBar;
using Xunit;

namespace GoTweaks.Tests
{
    public class AutoTDPStartupTests
    {
        [Theory]
        [InlineData(true, false, false, true, true)]
        [InlineData(true, false, null, true, true)]
        [InlineData(true, false, true, true, false)]
        [InlineData(true, false, false, false, false)]
        [InlineData(true, false, false, null, false)]
        [InlineData(false, false, false, true, false)]
        [InlineData(true, true, false, true, false)]
        public void RestoresCustomOnlyForInitialGenericAutoTDP(
            bool initialSync, bool modeSelectionChanged, bool? legion, bool? enabled, bool expected)
        {
            Assert.Equal(expected, AutoTDPStartup.ShouldRestoreCustomMode(
                initialSync, modeSelectionChanged, legion, enabled));
        }
    }
}
