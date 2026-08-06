using System;
using System.Threading.Tasks;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    internal partial class LegionManager
    {
        // --- Legion Go S device settings + remote diagnostics ---
        //
        // Settings are persisted helper-side (LocalSettings) and re-applied on every
        // Go S connect. Every apply and a full config readback are logged at Info so
        // a plain log export answers "what did we send, what does the firmware
        // actually hold" — we have no Go S hardware on hand, so the logs ARE the
        // debugger for this device.

        public GoSPollRateProperty GoSPollRate;
        public GoSDpadModeProperty GoSDpadMode;
        public GoSTouchpadEnabledProperty GoSTouchpadEnabled;
        public GoSTouchpadVibrationProperty GoSTouchpadVibration;
        public GoSTouchpadModeProperty GoSTouchpadMode;
        public GoSMouseWheelStepProperty GoSMouseWheelStep;
        public GoSImuEnabledProperty GoSImuEnabled;
        public GoSImuBypassProperty GoSImuBypass;
        public GoSDeviceInfoProperty GoSDeviceInfo;

        /// <summary>Called from the LegionManager constructor.</summary>
        private void InitGoSSettingsProperties()
        {
            GoSPollRate = new GoSPollRateProperty(this);
            GoSDpadMode = new GoSDpadModeProperty(this);
            GoSTouchpadEnabled = new GoSTouchpadEnabledProperty(this);
            GoSTouchpadVibration = new GoSTouchpadVibrationProperty(this);
            GoSTouchpadMode = new GoSTouchpadModeProperty(this);
            GoSMouseWheelStep = new GoSMouseWheelStepProperty(this);
            GoSImuEnabled = new GoSImuEnabledProperty(this);
            GoSImuBypass = new GoSImuBypassProperty(this);
            GoSDeviceInfo = new GoSDeviceInfoProperty(this);
        }

        /// <summary>
        /// One-shot rumble pulse to validate the Go S RumbleData report (0x04).
        /// Full strength for ~400ms, then off. Fire-and-forget on a worker so the
        /// pipe handler returns immediately.
        /// </summary>
        public void TestGoSRumble()
        {
            if (!isGoSControllerConnected || goSController == null)
            {
                Logger.Warn("Go S test rumble skipped: controller not connected");
                return;
            }
            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    bool ok = goSController.SetRumble(0xFF, 0xFF);
                    Logger.Info($"Go S test rumble: start ok={ok}");
                    await System.Threading.Tasks.Task.Delay(400);
                    goSController.SetRumble(0x00, 0x00);
                }
                catch (Exception ex) { Logger.Warn($"Go S test rumble threw: {ex.Message}"); }
            });
        }

        internal void ApplyGoSPollRate(int index)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetPollRate(index);
            Logger.Info($"Go S poll rate -> index {index} ({(index >= 0 && index <= 3 ? new[] { "125", "250", "500", "1000" }[Math.Max(0, Math.Min(3, index))] : "?")}Hz), ok={ok}");
        }

        internal void ApplyGoSDpadMode(int index)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetDpadMode(index);
            Logger.Info($"Go S d-pad mode -> {(index == 1 ? "4-way" : "8-way")}, ok={ok}");
        }

        internal void ApplyGoSTouchpadEnabled(bool enabled)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetTouchpadEnabled(enabled);
            Logger.Info($"Go S touchpad enabled -> {enabled}, ok={ok}");
        }

        internal void ApplyGoSTouchpadVibration(bool enabled)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetTouchpadVibration(enabled);
            Logger.Info($"Go S touchpad vibration -> {enabled}, ok={ok}");
        }

        internal void ApplyGoSTouchpadMode(int index)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetTouchpadWindowsMode(index == 1);
            Logger.Info($"Go S touchpad mode -> {(index == 1 ? "absolute" : "relative")}, ok={ok}");
        }

        internal void ApplyGoSMouseWheelStep(int step)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetMouseWheelStep(step);
            Logger.Info($"Go S mouse wheel step -> {step}, ok={ok}");
        }

        internal void ApplyGoSImuEnabled(bool enabled)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetImuEnabled(enabled);
            Logger.Info($"Go S IMU enabled -> {enabled}, ok={ok}");
        }

        internal void ApplyGoSImuBypass(bool enabled)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            bool ok = goSController.SetImuBypass(enabled);
            Logger.Info($"Go S IMU bypass -> {enabled}, ok={ok}");
        }

        /// <summary>
        /// One-shot, 3s after a Go S connects (never at enumeration — the Go S MCU
        /// locks when written during probe): logs device identity + full config
        /// readback, re-applies the persisted settings, then reads back again so
        /// the log shows applied-vs-actual for every value.
        /// </summary>
        internal void ApplyGoSDeviceSettingsOnConnect()
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(3000);
                if (!isGoSControllerConnected || goSController == null) return;
                try
                {
                    string info = goSController.BuildDeviceInfoString();
                    if (!string.IsNullOrEmpty(info))
                    {
                        Logger.Info($"Go S device info: {info}");
                        try { GoSDeviceInfo?.ForceSetValue(info); } catch { }
                    }

                    LogGoSConfigReadback("pre-apply");

                    ApplyGoSPollRate(GoSPollRate?.Value ?? 3);
                    ApplyGoSDpadMode(GoSDpadMode?.Value ?? 0);
                    ApplyGoSTouchpadEnabled(GoSTouchpadEnabled?.Value ?? true);
                    ApplyGoSTouchpadVibration(GoSTouchpadVibration?.Value ?? true);
                    ApplyGoSTouchpadMode(GoSTouchpadMode?.Value ?? 0);
                    ApplyGoSMouseWheelStep(GoSMouseWheelStep?.Value ?? 1);
                    ApplyGoSImuEnabled(GoSImuEnabled?.Value ?? true);
                    ApplyGoSImuBypass(GoSImuBypass?.Value ?? false);

                    LogGoSConfigReadback("post-apply");
                }
                catch (Exception ex)
                {
                    Logger.Warn($"Go S connect-time settings apply failed: {ex.Message}");
                }
            });
        }

        /// <summary>
        /// Reads every documented GET_GAMEPAD_CFG feature index and logs one line.
        /// This single line in a field log export replaces a whole back-and-forth
        /// of "can you check whether X actually applied".
        /// </summary>
        private void LogGoSConfigReadback(string stage)
        {
            if (!isGoSControllerConnected || goSController == null) return;
            var entries = new (byte index, string name)[]
            {
                (0x01, "mode"), (0x04, "sleep"), (0x05, "imuBypass"), (0x06, "rgbEnable"),
                (0x07, "imu"), (0x08, "touchpad"), (0x0A, "osMode"), (0x10, "pollRate"),
                (0x11, "dpad"), (0x12, "wheelStep"),
            };
            var parts = new System.Collections.Generic.List<string>();
            foreach (var (index, name) in entries)
            {
                parts.Add(goSController.TryGetGamepadCfg(index, out byte value)
                    ? $"{name}={value}"
                    : $"{name}=?");
            }
            Logger.Info($"Go S config readback ({stage}): {string.Join(" ", parts)}");
        }
    }
}
