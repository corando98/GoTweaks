using XboxGamingBarHelper.Labs;
using Xunit;

namespace GoTweaks.Tests
{
    public class LegionSensorDemandTests
    {
        [Theory]
        [InlineData(false, -32767)]
        [InlineData(true, 384)]
        public void ReadsSignedImuAtOffset(bool bigEndian, int expected)
        {
            var report = new byte[] { 0, 1, 128, 0 };
            Assert.Equal(expected, GyroAxis.ReadImu(report, 1, bigEndian));
        }

        [Fact]
        public void CalibrationOverlapsForwardingWithoutKeepingWakeupsEnabled()
        {
            var demand = new LegionSensorDemand();
            Assert.Null(demand.Current);
            var calibration = demand.Subscribe(false);
            var session = demand.Current;
            Assert.NotNull(session);
            Assert.False(demand.Forwarding);

            var first = demand.Subscribe(true);
            var second = demand.Subscribe(true);
            first.Dispose();
            first.Dispose();
            Assert.True(demand.Forwarding);
            second.Dispose();
            Assert.False(demand.Forwarding);
            Assert.Same(session, demand.Current);
            calibration.Dispose();
            Assert.Null(demand.Current);
        }

        [Fact]
        public void FirstFrameRequiresOneCompleteReportAfterSubscription()
        {
            var demand = new LegionSensorDemand();
            using var calibration = demand.Subscribe(false);
            using (demand.Subscribe(true))
            {
                lock (demand)
                {
                    demand.ReportPublished(true, true, false);
                    demand.ReportPublished(true, false, true);
                    demand.ReportPublished(false, true, true);
                    Assert.False(demand.WaitForFirstReport(0));
                    demand.ReportPublished(true, true, true);
                }
                Assert.True(demand.WaitForFirstReport(0));
            }

            using var restarted = demand.Subscribe(true);
            Assert.False(demand.WaitForFirstReport());
        }

        [Fact]
        public void RestartBetweenReportsDoesNotFilterFirstMotionAgainstOldHistory()
        {
            var demand = new LegionSensorDemand();
            var subscription = demand.Subscribe(true);
            var old = demand.Current;
            old.LeftX.Filter(10);
            old.LeftX.Filter(12);
            Assert.Equal(11, old.LeftX.Filter(267));
            subscription.Dispose();

            using var next = demand.Subscribe(true);
            Assert.NotSame(old, demand.Current);
            Assert.Equal(267, demand.Current.LeftX.Filter(267));
            Assert.Equal(-300, demand.Current.RightX.Filter(-300));
            Assert.Equal(400, demand.Current.LeftY.Filter(400));
            Assert.Equal(-400, demand.Current.RightY.Filter(-400));
            Assert.Equal(500, demand.Current.LeftZ.Filter(500));
            Assert.Equal(-500, demand.Current.RightZ.Filter(-500));
        }
    }
}
