using Shared.Data;
using Shared.Enums;
using XboxGamingBarHelper.Core;

namespace XboxGamingBarHelper.Power
{
    internal class CPUEPPProperty : HelperProperty<int, PowerManager>, IHardwareApplyResult
    {
        public bool LastApplySucceeded { get; private set; } = true;
        public string LastApplyFailureReason { get; private set; }

        // Track whether the user has explicitly changed this value
        // On fresh install, we read from system but don't write back unless user changes it
        private bool _hasUserModified = false;
        private int _initialValue;

        public CPUEPPProperty(int inValue, PowerManager inManager) : base(inValue, null, Function.CPUEPP, inManager)
        {
            _initialValue = inValue;
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);

            // Only apply to system if user has explicitly changed the value
            // This prevents overwriting system settings on first startup/sync
            if (!_hasUserModified)
            {
                // Check if the value actually changed from the initial system value
                if (Value != _initialValue)
                {
                    _hasUserModified = true;
                }
                else
                {
                    // Value is same as initial - this is just a sync, don't write to system.
                    // Nothing was attempted, so there is nothing to report as failed.
                    Logger.Debug($"CPU EPP: Skipping system write - value unchanged from initial ({Value})");
                    LastApplySucceeded = true;
                    LastApplyFailureReason = null;
                    return;
                }
            }

            // EPP 0 is the UNSET default of GameProfile.cpuEPP (a non-nullable int
            // with no "not configured" sentinel), NOT a value the user chose - the
            // slider defaults to 80 and normal use never lands on 0. Writing it
            // clobbered the power plan to 0% on AC/DC or power-mode transitions for
            // users who never touched the EPP slider (field-confirmed, M T
            // 2026-08-06). The _hasUserModified heuristic above can't tell a real
            // slider drag from a programmatic handoff SetValue(0), so gate on the
            // value itself: GoTweaks only manages EPP the user actually set.
            if (Value <= 0)
            {
                Logger.Info($"CPU EPP: value is {Value} (unset) - not writing power-plan EPP; GoTweaks only manages an EPP the user has set");
                LastApplySucceeded = true;
                LastApplyFailureReason = null;
                return;
            }

            bool dcOk = PowerManager.SetEppValue(false, (uint)Value);
            bool acOk = PowerManager.SetEppValue(true, (uint)Value);
            LastApplySucceeded = dcOk && acOk;
            LastApplyFailureReason = LastApplySucceeded ? null : "CPU EPP could not be applied.";
        }
    }
}
