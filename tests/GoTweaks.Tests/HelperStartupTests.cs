using XboxGamingBar;
using XboxGamingBarHelper.Services;
using Xunit;

namespace GoTweaks.Tests
{
    public class HelperStartupTests
    {
        private const string Package = "0.3.2556.0";
        private const string Assembly = "1.0.0.0";
        private const string Legacy = @"C:\Users\Jordi\AppData\Local\GoTweaks\Helper\XboxGamingBarHelper.exe";
        private const string Deployed = @"C:\Users\Jordi\AppData\Local\Packages\PlayandBuildCustom.10365195AA1EC_8edemd50ez3gg\LocalCache\GoTweaks\Helper\XboxGamingBarHelper.exe";
        private const string Packaged = @"C:\Program Files\WindowsApps\PlayandBuildCustom.10365195AA1EC_0.3.2556.0_x64__8edemd50ez3gg\XboxGamingBarHelper\XboxGamingBarHelper.exe";

        [Fact]
        public void OnlyAMarkedProcessCountsAsLauncher()
        {
            Assert.False(LauncherMarker.IsLauncher(4000001));
            LauncherMarker.Set(4000001);
            Assert.True(LauncherMarker.IsLauncher(4000001));
            Assert.False(LauncherMarker.IsLauncher(4000002));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(Assembly)]
        public void Issue97_ConfiguredTaskWithMissingOrWrongStamp(string stamp)
        {
            Assert.True(HelperStartupRules.DeploymentNeeded(true, stamp, Package));
            Assert.Null(HelperStartupRules.DeploymentVersion(null, true, stamp, Package));
            Assert.Equal(Package, HelperStartupRules.DeploymentVersion(Package, true, stamp, null));
            Assert.False(HelperStartupRules.DeploymentSucceeded(true, 0, stamp, Package));
            // Successful bootstrap repair reuses the existing task without UAC.
            Assert.False(HelperStartupRules.NeedsSetup(
                HelperStartupRules.DeploymentNeeded(true, Package, Package), true, false));
        }

        [Fact]
        public void Issue108_OldTaskAndAssemblyStampWithNoLocalCacheExe()
        {
            Assert.True(HelperStartupRules.DeploymentNeeded(true, Assembly, Package));
            Assert.True(HelperStartupRules.DeploymentNeeded(false, null, Package));
            bool configured = HelperStartupRules.TaskPathMatches(Legacy, Deployed);
            Assert.False(configured);
            Assert.True(HelperStartupRules.NeedsSetup(false, configured, false));
            Assert.True(HelperStartupRules.TaskPathMatches(Deployed.ToUpperInvariant(), Deployed));
        }

        [Fact]
        public void IdentitylessSetupCanOnlyVerifyExistingBootstrapStamp()
        {
            Assert.Null(HelperStartupRules.DeploymentVersion(null, false, Package, Package));
            Assert.Null(HelperStartupRules.DeploymentVersion(null, true, Assembly, null));
            Assert.Equal(Package, HelperStartupRules.DeploymentVersion(null, true, Package, Package));
            Assert.True(HelperStartupRules.DeploymentNeeded(true, Assembly, null));
            Assert.False(HelperStartupRules.DeploymentSucceeded(true, 0, null, null));
        }

        [Fact]
        public void MissingRequiredFileOrAnyCopyOrStampFailurePreventsSuccess()
        {
            Assert.True(HelperStartupRules.DeploymentNeeded(false, Package, Package));
            Assert.False(HelperStartupRules.DeploymentSucceeded(false, 0, Package, Package));
            Assert.False(HelperStartupRules.DeploymentSucceeded(true, 1, Package, Package));
            Assert.False(HelperStartupRules.DeploymentSucceeded(true, 0, null, Package));
            Assert.True(HelperStartupRules.DeploymentSucceeded(true, 0, Package, Package));
        }

        [Fact]
        public void WedgedPeerRequiresSetupEvenWithCurrentTaskAndDeployment()
        {
            Assert.True(HelperStartupRules.NeedsSetup(false, true, true));
            Assert.True(HelperStartupRules.NeedsSetup(true, true, false));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SetupAndTaskFallbackShareGuardsAndPreferCurrentDeployment(bool ready)
        {
            Assert.Equal(SetupLaunch.Wait, HelperStartupRules.ChooseSetupLaunch(true, false, ready));
            Assert.Equal(SetupLaunch.Wait, HelperStartupRules.ChooseSetupLaunch(false, true, ready));
            Assert.Equal(ready ? SetupLaunch.Deployed : SetupLaunch.Packaged,
                HelperStartupRules.ChooseSetupLaunch(false, false, ready));
        }

        [Theory]
        [InlineData(Deployed, true, false, true)]
        [InlineData(Packaged, true, false, true)]
        [InlineData(Legacy, true, false, true)]
        [InlineData(Deployed, true, true, false)]
        [InlineData(Deployed, false, false, false)]
        [InlineData(null, true, false, false)]
        [InlineData(@"C:\Other\XboxGamingBarHelper.exe", true, false, false)]
        public void TakeoverRequiresUnresponsiveKnownImageInSession(string image, bool sameSession, bool healthy, bool expected)
        {
            Assert.Equal(expected, HelperStartupRules.CanReplace(image, Deployed, Packaged, Legacy, sameSession, healthy));
        }

        [Fact]
        public void MissingOrEmptyHeartbeatBacksOffAndStopsLaunching()
        {
            var retry = new HelperRelaunch();
            foreach (int ticks in new[] { 5, 10, 20, 40 })
            {
                for (int i = 1; i < ticks; i++) Assert.False(retry.ShouldLaunch(false));
                Assert.True(retry.ShouldLaunch(false));
            }
            for (int i = 0; i < 200; i++) Assert.False(retry.ShouldLaunch(false));
            Assert.False(retry.ShouldLaunch(true));
        }

        [Fact]
        public void FreshHeartbeatInterruptsWait()
        {
            var retry = new HelperRelaunch();
            for (int i = 0; i < 4; i++) Assert.False(retry.ShouldLaunch(false));
            Assert.False(retry.ShouldLaunch(true));
            Assert.False(retry.ShouldLaunch(false));
        }

        [Fact]
        public void NeverRelaunchesAfterSetupFailure()
        {
            var relaunch = new HelperRelaunch(canLaunch: false);
            for (int tick = 0; tick < 500; tick++) Assert.False(relaunch.ShouldLaunch(false));
        }
    }
}
