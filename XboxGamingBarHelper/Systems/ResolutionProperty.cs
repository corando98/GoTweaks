using Shared.Data;
using Shared.Enums;
using XboxGamingBarHelper.Core;
using XboxGamingBarHelper.Windows;

namespace XboxGamingBarHelper.Systems
{
    internal class ResolutionProperty : HelperProperty<string, SystemManager>, IHardwareApplyResult
    {
        public bool LastApplySucceeded { get; private set; } = true;
        public string LastApplyFailureReason { get; private set; }

        public ResolutionProperty(string inValue, SystemManager inManager) : base(inValue, null, Function.Resolution, inManager)
        {
        }

        // Per thread, so a request that arrives meanwhile is still applied.
        [System.ThreadStatic] private static bool isSampledUpdate;

        /// <summary>Report the resolution the display already has, without setting it again.</summary>
        public void SetSampledValue(string current)
        {
            isSampledUpdate = true;
            try { SetValue(current); }
            finally { isSampledUpdate = false; }
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            if (isSampledUpdate) return;

            LastApplySucceeded = User32.SetResolutionTo(Value);
            LastApplyFailureReason = LastApplySucceeded ? null : $"Resolution {Value} could not be applied.";
        }
    }
}
