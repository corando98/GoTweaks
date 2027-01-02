using System;
using System.Threading.Tasks;

namespace XboxGamingBar.Data
{
    internal enum BatchSyncResult
    {
        Success,
        NotReady,   // the helper answered, but is still starting
        NoAnswer,   // the request timed out
        Failed      // the helper answered with something we can't read
    }

    /// <summary>
    /// Waits until the helper has real values. It must never give up while connected: the
    /// widget would then treat its own placeholders (4 W, Balanced) as the helper's values
    /// and save them over the user's profile.
    /// </summary>
    internal static class HelperSync
    {
        public static bool LoadProfileMode(bool desktop, bool backgroundSync, bool legion) =>
            !desktop && !(backgroundSync && legion);

        public static string GlobalProfileName(bool split, bool onAC) =>
            split ? (onAC ? "AC" : "DC") : "Global";

        public static bool CanSaveLivePower(bool defaultEnabled, bool restoring) =>
            !defaultEnabled && !restoring;

        public static async Task<BatchSyncResult> WaitForValues(
            Func<bool> isConnected, Func<Task<BatchSyncResult>> attempt, int retryDelayMs, Action<BatchSyncResult, int> onRetry)
        {
            for (int count = 1; isConnected(); count++)
            {
                var result = await attempt();
                if (result == BatchSyncResult.Success || result == BatchSyncResult.Failed) return result;
                onRetry(result, count);
                await Task.Delay(retryDelayMs);
            }
            return BatchSyncResult.NoAnswer;
        }
    }
}
