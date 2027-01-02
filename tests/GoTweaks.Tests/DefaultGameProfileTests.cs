using Shared.Data;
using XboxGamingBarHelper.DefaultGameProfiles;
using Xunit;

namespace GoTweaks.Tests
{
    public class DefaultGameProfileTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [InlineData(null)]
        public void ChargerChangeLeavesActivePerGameProfileAlone(bool? preference)
        {
            Assert.Null(DefaultGameProfileRules.AutoEnable(true, preference));
            Assert.Equal(preference ?? false, DefaultGameProfileRules.AutoEnable(false, preference));
        }

        [Fact]
        public void OnlyAnAppliedFixedWattagePausesAutoTdp()
        {
            var profile = new DefaultGameProfile { TDP = 17 };
            Assert.False(DefaultGameProfileRules.ControlsTdp(false, profile));
            Assert.True(DefaultGameProfileRules.ControlsTdp(true, profile));
            Assert.False(DefaultGameProfileRules.ControlsTdp(false, null));
            Assert.False(DefaultGameProfileRules.ControlsTdp(true, new DefaultGameProfile { FrameCap = 60 }));
        }
    }
}
