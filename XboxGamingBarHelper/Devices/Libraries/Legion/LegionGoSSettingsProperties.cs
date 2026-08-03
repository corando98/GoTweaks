using Shared.Enums;
using XboxGamingBarHelper.Core;
using XboxGamingBarHelper.Settings;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    // Legion Go S device settings (documented protocol, hid-lenovo-go-s.c).
    // All persisted to helper LocalSettings (device-global, not per-game) and
    // re-applied on every Go S connect by LegionManager.ApplyGoSDeviceSettings.
    // Writes only fire on user action or reconnect-reapply — never at device
    // arrival (the Go S MCU locks when written during enumeration).

    internal class GoSPollRateProperty : HelperProperty<int, LegionManager>
    {
        private const string Key = "GoS_PollRate";
        public GoSPollRateProperty(LegionManager inManager)
            : base(LocalSettingsHelper.TryGetValue<int>(Key, out var v) ? v : 3, null, Function.GoS_PollRate, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSPollRate(Value);
        }
    }

    internal class GoSDpadModeProperty : HelperProperty<int, LegionManager>
    {
        private const string Key = "GoS_DpadMode";
        public GoSDpadModeProperty(LegionManager inManager)
            : base(LocalSettingsHelper.TryGetValue<int>(Key, out var v) ? v : 0, null, Function.GoS_DpadMode, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSDpadMode(Value);
        }
    }

    internal class GoSTouchpadVibrationProperty : HelperProperty<bool, LegionManager>
    {
        private const string Key = "GoS_TouchpadVibration";
        public GoSTouchpadVibrationProperty(LegionManager inManager)
            : base(!LocalSettingsHelper.TryGetValue<bool>(Key, out var v) || v, null, Function.GoS_TouchpadVibration, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSTouchpadVibration(Value);
        }
    }

    internal class GoSTouchpadEnabledProperty : HelperProperty<bool, LegionManager>
    {
        private const string Key = "GoS_TouchpadEnabled";
        public GoSTouchpadEnabledProperty(LegionManager inManager)
            : base(!LocalSettingsHelper.TryGetValue<bool>(Key, out var v) || v, null, Function.GoS_TouchpadEnabled, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSTouchpadEnabled(Value);
        }
    }

    internal class GoSTouchpadModeProperty : HelperProperty<int, LegionManager>
    {
        private const string Key = "GoS_TouchpadMode";
        public GoSTouchpadModeProperty(LegionManager inManager)
            : base(LocalSettingsHelper.TryGetValue<int>(Key, out var v) ? v : 0, null, Function.GoS_TouchpadMode, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSTouchpadMode(Value);
        }
    }

    internal class GoSMouseWheelStepProperty : HelperProperty<int, LegionManager>
    {
        private const string Key = "GoS_MouseWheelStep";
        public GoSMouseWheelStepProperty(LegionManager inManager)
            : base(LocalSettingsHelper.TryGetValue<int>(Key, out var v) ? v : 1, null, Function.GoS_MouseWheelStep, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSMouseWheelStep(Value);
        }
    }

    internal class GoSImuEnabledProperty : HelperProperty<bool, LegionManager>
    {
        private const string Key = "GoS_ImuEnabled";
        public GoSImuEnabledProperty(LegionManager inManager)
            : base(!LocalSettingsHelper.TryGetValue<bool>(Key, out var v) || v, null, Function.GoS_ImuEnabled, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSImuEnabled(Value);
        }
    }

    internal class GoSImuBypassProperty : HelperProperty<bool, LegionManager>
    {
        private const string Key = "GoS_ImuBypass";
        public GoSImuBypassProperty(LegionManager inManager)
            : base(LocalSettingsHelper.TryGetValue<bool>(Key, out var v) && v, null, Function.GoS_ImuBypass, inManager)
        {
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            LocalSettingsHelper.SetValue(Key, Value);
            Manager?.ApplyGoSImuBypass(Value);
        }
    }

    /// <summary>Read-only diagnostics string; filled by LegionManager at Go S connect.</summary>
    internal class GoSDeviceInfoProperty : HelperProperty<string, LegionManager>
    {
        public GoSDeviceInfoProperty(LegionManager inManager)
            : base("", null, Function.GoS_DeviceInfo, inManager)
        {
        }
    }
}
