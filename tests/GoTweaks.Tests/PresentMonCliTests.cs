using XboxGamingBarHelper.PresentMon;
using Xunit;

namespace GoTweaks.Tests
{
    public class PresentMonCliTests
    {
        [Fact]
        public void UsesPidUnlessCapturingLosslessScaling()
        {
            Assert.EndsWith(" --process_id 42", PresentMonCli.BuildArguments("session", 42, "My Game.exe", null));
            Assert.EndsWith(" --process_name \"My Game.exe\" --process_name \"Lossless Scaling.exe\"",
                PresentMonCli.BuildArguments("session", 42, "My Game.exe", "Lossless Scaling.exe"));
        }

        [Fact]
        public void BasicTrackingDropsTheOptionsThatNeedDisplayEvents()
        {
            string full = PresentMonCli.BuildArguments("session", 42, "Game.exe", null);
            string basic = PresentMonCli.BuildArguments("session", 42, "Game.exe", null, basicTracking: true);
            Assert.Contains("--track_frame_type", full);
            Assert.DoesNotContain("--no_track_display", full);
            Assert.DoesNotContain("--track_frame_type", basic);
            Assert.Contains("--no_track_display --no_track_gpu", basic);
        }

        [Fact]
        public void ExtractsOnlyGoTweaksSessionsFromLogman()
        {
            const string output = "PresentMon    Trace  Running\r\n" +
                "  GoTweaks_PMon_42_123    Trace  Running\r\n" +
                "GoTweaks_PMon_42_1234\tTrace\tRunning\r\n";
            Assert.Equal(new[] { "GoTweaks_PMon_42_123", "GoTweaks_PMon_42_1234" },
                PresentMonCli.ParseSessionNames(output));
        }
    }
}
