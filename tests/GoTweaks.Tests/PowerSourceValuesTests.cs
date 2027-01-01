using XboxGamingBarHelper.Power;
using Xunit;

namespace GoTweaks.Tests
{
    public class PowerSourceValuesTests
    {
        private static PowerSourceValues Tdp(int ac, int dc) => new PowerSourceValues(
            key => key == "AcTdp" ? ac : key == "DcTdp" ? dc : (int?)null, key => null);

        private static readonly PowerSourceSet Both = new PowerSourceSet(Tdp(28, 15), "Hollow Knight", Tdp(20, 12));

        [Theory]
        [InlineData(null, 28, 15)]              // global profile, also after the game has ended
        [InlineData("Hollow Knight", 20, 12)]
        [InlineData("hollow knight", 20, 12)]
        [InlineData("Another Game", null, null)] // neither global values nor another game's
        public void OnlyTheActiveProfilesValuesAreUsed(string activeGame, int? ac, int? dc)
        {
            Assert.Equal(ac, Both.For(activeGame).AcTdp);
            Assert.Equal(dc, Both.For(activeGame).DcTdp);
        }

        [Fact]
        public void WithoutASplitNothingIsOverridden()
        {
            var onlyGlobal = new PowerSourceSet(Tdp(28, 15), "Hollow Knight", null);
            Assert.Null(onlyGlobal.For("Hollow Knight").AcTdp);
            Assert.Null(PowerSourceSet.Empty.For(null).AcTdp);
            Assert.Null(PowerSourceSet.Empty.For("Hollow Knight").DcTdp);
        }
    }
}
