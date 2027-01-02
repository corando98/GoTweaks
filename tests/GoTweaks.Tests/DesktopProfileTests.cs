using Shared.Data;
using Shared.Utilities;
using System;
using System.IO;
using Windows.System.Power;
using XboxGamingBarHelper;
using XboxGamingBarHelper.Profile;
using XboxGamingBarHelper.Settings;
using Xunit;

namespace XboxGamingBarHelper
{
    internal partial class Program
    {
        internal static void SetDesktop(bool active) => profileManager.DesktopActive = active;
    }
}

namespace GoTweaks.Tests
{
    public partial class PowerSourceSettingsTests
    {
        [Fact]
        public void DesktopIgnoresChargerAndPreservesBothCachedSplits()
        {
            Program.ResetPower();
            Program.ApplyPowerSourceProfileValues(Both);
            Program.SetDesktop(true);
            try
            {
                Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.Adequate;
                Program.RestorePower();
                Program.ApplyPowerSourceProfileValues("{}");
                Program.systemManager.Notify(PowerSupplyStatus.Adequate);
                Assert.Null(Program.performanceManager.LastWrite);
                Assert.Equal(20, PowerSourceSettings.LoadValues().For("Hollow Knight").AcTdp);
            }
            finally { Program.SetDesktop(false); }
            Program.RestorePower();
            Assert.Equal(28, Program.performanceManager.LastWrite);
        }
    }

    public class DesktopProfileTests
    {
        [Theory]
        [InlineData(false, true, false, false)]
        [InlineData(true, false, false, false)]
        [InlineData(true, true, true, false)]
        [InlineData(false, true, true, false)]
        [InlineData(true, true, false, true)]
        public void OnlyConfirmedIdleUsesDesktop(bool enabled, bool scanned, bool playing, bool expected)
        {
            Assert.Equal(expected, DesktopProfile.UseDesktop(enabled, scanned, playing));
        }

        [Fact]
        public void RestartRestartsTheGracePeriodButStartupIdleDoesNotWait()
        {
            var state = new DesktopProfile();
            var now = DateTime.UtcNow;
            Assert.False(state.HoldGame(false, false, now));
            Assert.False(state.HoldGame(false, true, now));
            Assert.True(state.HoldGame(true, false, now));
            Assert.False(state.HoldGame(true, true, now.AddSeconds(2)));
            Assert.True(state.HoldGame(true, false, now.AddSeconds(4)));
            Assert.False(state.HoldGame(true, false, now.AddSeconds(7)));
        }

        [Fact]
        public void DesktopSeedsRecoversAndOnlyOverridesPower()
        {
            var folder = Directory.CreateTempSubdirectory().FullName;
            try
            {
                string path = Path.Combine(folder, "global.xml");
                var global = new GameProfile("global", "global", true, 25, true, 80, false, path, null);
                global.Save();
                var desk = DesktopProfile.Load(global, folder);
                Assert.Equal(25, XmlHelper.FromXMLFile<GameProfile>(desk.Path).TDP);
                desk.TDP = 12;
                desk.AutoTDPEnabled = true;
                desk.FPSLimit = 48;
                desk.OSPowerMode = "0";
                global.LegionLightMode = 3;
                global.LegionVibration = 2;
                global.TDP = 27;
                GameProfile.FlushAllPendingWrites();
                var loaded = DesktopProfile.Load(global, folder);
                Assert.Equal(12, loaded.TDP);
                Assert.True(loaded.AutoTDPEnabled);
                Assert.Equal(48, loaded.FPSLimit);
                Assert.Equal("0", loaded.OSPowerMode);
                Assert.Equal(3, loaded.LegionLightMode);
                Assert.Equal(2, loaded.LegionVibration);
                Assert.Equal(27, XmlHelper.FromXMLFile<GameProfile>(path).TDP);
                File.WriteAllText(desk.Path, "<broken");
                Assert.Equal(27, DesktopProfile.Load(global, folder).TDP);
                Assert.Equal(27, XmlHelper.FromXMLFile<GameProfile>(desk.Path).TDP);
            }
            finally
            {
                GameProfile.FlushAllPendingWrites();
                Directory.Delete(folder, true);
            }
        }
    }
}
