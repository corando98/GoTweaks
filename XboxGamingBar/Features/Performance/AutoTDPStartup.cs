namespace XboxGamingBar
{
    internal static class AutoTDPStartup
    {
        public static bool ShouldRestoreCustomMode(bool isInitialSync, bool modeSelectionChanged,
            bool? legionGoDetected, bool? autoTDPEnabled)
        {
            return isInitialSync && !modeSelectionChanged && legionGoDetected != true && autoTDPEnabled == true;
        }
    }
}
