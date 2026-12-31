using System.Collections.Generic;
using System.Threading.Tasks;
using XboxGamingBar.Data;
using Xunit;

namespace GoTweaks.Tests
{
    public class HelperSyncTests
    {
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
