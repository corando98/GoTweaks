using System;
using Shared.Enums;

namespace XboxGamingBar.Data
{
    /// <summary>
    /// Read-only diagnostics string for the Legion Go S (firmware version, MCU id,
    /// touchpad/IMU manufacturer), pushed by the helper after a Go S connects.
    /// </summary>
    internal class GoSDeviceInfoWidgetProperty : WidgetProperty<string>
    {
        private Action<string> infoCallback;

        public GoSDeviceInfoWidgetProperty() : base("", null, Function.GoS_DeviceInfo)
        {
        }

        public void SetInfoCallback(Action<string> callback)
        {
            infoCallback = callback;
            if (!string.IsNullOrEmpty(Value))
            {
                callback?.Invoke(Value);
            }
        }

        protected override void NotifyPropertyChanged(string propertyName = "")
        {
            base.NotifyPropertyChanged(propertyName);
            infoCallback?.Invoke(Value);
        }
    }
}
