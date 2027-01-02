using System.Collections.Generic;
using System.Threading.Tasks;
using XboxGamingBar.Data;
using Xunit;

namespace GoTweaks.Tests
{
    public class HelperSyncTests
    {
        [Theory]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, true)]
        public void ReconnectOnlySavesUnownedPower(bool enabled, bool restoring, bool save)
        {
            Assert.Equal(save, HelperSync.CanSaveLivePower(enabled, restoring));
        }

        [Theory]
        [InlineData(true, false, false, false)]
        [InlineData(true, true, true, false)]
        [InlineData(false, true, true, false)]
        [InlineData(false, true, false, true)]
        [InlineData(false, false, true, true)]
        public void ProfileModeRespectsDesktopAndSyncedLegionMode(bool desktop, bool background, bool legion, bool load)
        {
            Assert.Equal(load, HelperSync.LoadProfileMode(desktop, background, legion));
        }

        [Theory]
        [InlineData(false, false, "Global")]
        [InlineData(false, true, "Global")]
        [InlineData(true, false, "DC")]
        [InlineData(true, true, "AC")]
        public void DesktopRestoresNonPowerSettingsFromCurrentGlobal(bool split, bool onAC, string name)
        {
            Assert.Equal(name, HelperSync.GlobalProfileName(split, onAC));
        }

        private static Task<BatchSyncResult> Run(int connectedChecks, params BatchSyncResult[] answers)
        {
            var queue = new Queue<BatchSyncResult>(answers);
            return HelperSync.WaitForValues(() => connectedChecks-- > 0, () => Task.FromResult(queue.Dequeue()), 0, (r, n) => { });
        }

        [Fact]
        public async Task KeepsWaitingForASlowHelper()
        {
            // The old limit was 30 attempts; giving up saved 4 W over the user's profile.
            var answers = new List<BatchSyncResult>();
            for (int i = 0; i < 200; i++) answers.Add(i % 7 == 0 ? BatchSyncResult.NoAnswer : BatchSyncResult.NotReady);
            answers.Add(BatchSyncResult.Success);
            Assert.Equal(BatchSyncResult.Success, await Run(1000, answers.ToArray()));
        }

        [Fact]
        public async Task ReportsNoValuesWhenTheConnectionDrops() =>
            Assert.Equal(BatchSyncResult.NoAnswer, await Run(2, BatchSyncResult.NotReady, BatchSyncResult.NotReady));

        [Fact]
        public async Task UnreadableAnswerIsNotRetried() =>
            Assert.Equal(BatchSyncResult.Failed, await Run(10, BatchSyncResult.Failed));
    }
}
