using Shared.Data;
using Shared.Enums;
using System.ComponentModel;
using Windows.Storage;
using Windows.System.Power;
using Windows.UI.Core;
using XboxGamingBar.Data;

namespace XboxGamingBar
{
    public sealed partial class GamingWidget
    {
        private WidgetToggleProperty desktopProfileEnabled;
        private WidgetProperty<bool> desktopProfileActive;
        private bool desktopWaiting;
        private bool desktopDisplayed;
        internal bool DesktopEnabled => desktopProfileEnabled?.Value == true;
        internal bool DesktopActive => desktopWaiting || desktopDisplayed || desktopProfileActive?.Value == true;

        private void InitializeDesktopProfile()
        {
            // Don't push local power settings during construction before BatchGet.
            var settings = ApplicationData.Current.LocalSettings;
            desktopWaiting = settings.Values.TryGetValue("DesktopProfileEnabled", out var saved) && saved is bool on && on;
            desktopProfileEnabled = new WidgetToggleProperty(desktopWaiting, Function.DesktopProfileEnabled, DesktopProfileToggle, this);
            desktopProfileActive = new WidgetProperty<bool>(false, null, Function.DesktopProfileActive);
            desktopProfileEnabled.PropertyChanged += (s, e) =>
            {
                settings.Values["DesktopProfileEnabled"] = DesktopEnabled;
                if (DesktopEnabled && !desktopProfileEnabled.SuppressRemoteSync) FlushPendingPowerEdits();
            };
            desktopProfileActive.PropertyChanged += (s, e) =>
            {
                if (desktopProfileActive.Value) desktopDisplayed = true;
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, FinishDesktopSync);
            };
        }

        private void SubscribeDesktopPower()
        {
            foreach (var property in new IProperty[] { tdp, tdpBoostEnabled, tdpBoostSPPT, tdpBoostFPPT,
                autoTDPMinTDP, autoTDPMaxTDP, autoTDPPauseWhenUnfocused, fpsLimit })
                property.PropertyChanged += DesktopPowerChanged;
        }

        private void FlushPendingPowerEdits()
        {
            if (settingsSaveDebounceTimer?.IsEnabled == true)
            {
                settingsSaveDebounceTimer.Stop();
                SaveCurrentSettingsToProfile(currentProfileName);
            }
            if (autoTDPTargetFPSDebounceTimer?.IsEnabled == true) AutoTDPTargetFPSDebounceTimer_Tick(null, null);
            if (autoTDPMinDebounceTimer?.IsEnabled == true) AutoTDPMinDebounceTimer_Tick(null, null);
            if (autoTDPMaxDebounceTimer?.IsEnabled == true) AutoTDPMaxDebounceTimer_Tick(null, null);
            if (fpsLimitDebounceTimer?.IsEnabled == true) FPSLimitDebounceTimer_Tick(null, null);
            tdp.FlushPowerEdit();
            cpuEPP.FlushPowerEdit();
        }

        private void FinishDesktopSync()
        {
            if (isUnloading) return;
            desktopWaiting = false;
            desktopDisplayed = desktopProfileActive.Value;
            if (desktopDisplayed)
            {
                profileSwitchEpoch++;
                bool leavingGame = currentProfileName.StartsWith("Game_");
                currentProfileName = "";
                // An empty BatchGet game is normally ignored. Active Desktop is
                // explicit confirmation of an exit missed during suspension.
                if (runningGame.Value.IsValid())
                {
                    runningGame.SuppressRemoteSync = true;
                    try { runningGame.SetValueNow(new RunningGame()); }
                    finally { runningGame.SuppressRemoteSync = false; }
                }
                if (leavingGame)
                {
                    string global = HelperSync.GlobalProfileName(GetGlobalPowerSourceProfileEnabled(),
                        PowerManager.PowerSupplyStatus != PowerSupplyStatus.NotPresent);
                    LoadProfileSettings(global, isExplicitSwitch: true, desktopRestore: true);
                }
                ShowDesktopPower();
            }
            UpdateActiveProfileIndicator();
        }

        private void DesktopPowerChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!DesktopActive) return;
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (DesktopActive && !isUnloading) ShowDesktopPower();
            });
        }

        private void ShowDesktopPower()
        {
            bool syncing = isApplyingHelperUpdate;
            isApplyingHelperUpdate = true;
            try
            {
                bool custom = legionGoDetected?.Value != true || legionPerformanceMode?.Value == 255;
                TDPBoostToggle.IsOn = custom && tdpBoostEnabled.Value;
                tdp.IsUpdatingUI = true;
                cpuEPP.IsUpdatingUI = true;
                savedCustomTDP = tdp.Value;
                TDPSlider.Value = tdp.Value;
                CPUEPPSlider.Value = cpuEPP.Value;
                CPUBoostToggle.IsOn = cpuBoost.Value;
                OSPowerModeComboBox.SelectedIndex = ClampComboIndex(OSPowerModeComboBox, osPowerMode.Value);
                if (osPowerMode.Value >= 0 && osPowerMode.Value < OSPowerModeNames.Length)
                    OSPowerModeValue.Text = OSPowerModeNames[osPowerMode.Value];
                TDPBoostSPPTSlider.Value = tdpBoostSPPT.Value;
                TDPBoostFPPTSlider.Value = tdpBoostFPPT.Value;
                TDPBoostSPPTValue.Text = $"+{tdpBoostSPPT.Value}W";
                TDPBoostFPPTValue.Text = $"+{tdpBoostFPPT.Value}W";
                UpdateTDPBoostCardActiveText();
                AutoTDPToggle.IsOn = custom && autoTDPEnabled.Value;
                AutoTDPTargetFPSSlider.Value = autoTDPTargetFPS.Value;
                AutoTDPTargetFPSValue.Text = $"{autoTDPTargetFPS.Value} FPS";
                AutoTDPMinSlider.Value = autoTDPMinTDP.Value;
                AutoTDPMaxSlider.Value = autoTDPMaxTDP.Value;
                AutoTDPMinValue.Text = $"{autoTDPMinTDP.Value}W";
                AutoTDPMaxValue.Text = $"{autoTDPMaxTDP.Value}W";
                AutoTDPPauseWhenUnfocusedCheckBox.IsChecked = autoTDPPauseWhenUnfocused.Value;
                AutoTDPControllerModeComboBox.SelectedIndex = ClampComboIndex(AutoTDPControllerModeComboBox, autoTDPControllerType.Value);
                UpdateAutoTDPLimitsDisplay();
                UpdateAutoTDPFocusNavigation();
                FPSLimitToggle.IsOn = fpsLimit.Value > 0;
                if (fpsLimit.Value > 0) FPSLimitSlider.Value = fpsLimit.Value;
                targetTDPLimit = tdp.Value;
            }
            finally
            {
                tdp.IsUpdatingUI = false;
                cpuEPP.IsUpdatingUI = false;
                isApplyingHelperUpdate = syncing;
            }
        }
    }
}
