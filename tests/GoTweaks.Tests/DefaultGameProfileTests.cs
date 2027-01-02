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

        [Theory]
        [InlineData(null, true)]
        [InlineData(255, true)]
        [InlineData(2, false)]
        public void RestoreOnlyWritesManualWattage(int? mode, bool expected)
        {
            Assert.Equal(expected, DefaultGameProfileRules.RestoreWattage(mode));
        }

        [Theory]
        [InlineData(false, true, false)]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, false, false)]
        public void OnlyConsecutiveDefaultsShareTheOriginalSnapshot(bool applied, bool next, bool keep)
        {
            Assert.Equal(keep, DefaultGameProfileRules.KeepSnapshot(applied, next));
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
