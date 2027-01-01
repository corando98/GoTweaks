using Shared.Data;
using Shared.Enums;
using XboxGamingBarHelper.Core;
using XboxGamingBarHelper.Windows;

namespace XboxGamingBarHelper.Systems
{
    internal class RefreshRateProperty : HelperProperty<int, SystemManager>, IHardwareApplyResult
    {
        public bool LastApplySucceeded { get; private set; } = true;
        public string LastApplyFailureReason { get; private set; }

        // True while the value change is a SAMPLE of what the display is already
        // doing (startup read, display-change re-read, the 1Hz DRR tracker) rather
        // than a request to change it. Samples must sync to the widget but must
        // NOT re-apply a fixed mode to hardware: on Dynamic-Refresh-Rate panels,
        // ChangeDisplaySettings(fixed rate) disables Dynamic mode.
        // Per thread, so a request that arrives meanwhile is still applied.
        [System.ThreadStatic] private static bool isSampledUpdate;

        public RefreshRateProperty(int inValue, SystemManager inManager) : base(inValue, null, Function.RefreshRate, inManager)
        {
        }

        /// <summary>Report an observed rate without touching the hardware.</summary>
        public void SetSampledValue(int rate)
        {
            isSampledUpdate = true;
            try { SetValue(rate); }
            finally { isSampledUpdate = false; }
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            if (isSampledUpdate) return;

            LastApplySucceeded = User32.SetRefreshRateTo(Value);
            LastApplyFailureReason = LastApplySucceeded ? null : $"Refresh rate {Value}Hz could not be applied.";
        }
    }
}
