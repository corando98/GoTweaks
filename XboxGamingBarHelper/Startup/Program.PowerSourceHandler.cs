using NLog;
using System;
using XboxGamingBarHelper.Power;
using XboxGamingBarHelper.Settings;

namespace XboxGamingBarHelper
{
    /// <summary>
    /// Helper-side AC/DC transition handling. The widget is UWP and stops receiving
    /// PowerManager.PowerSourceChanged callbacks while Game Bar is dismissed, so any
    /// AC↔DC transition that happens between Game Bar sessions used to be dropped
    /// (issue #72). The helper caches the active profile's per-state values, subscribes
    /// to SystemManager.PowerSourceChanged, and does the same work the widget would
    /// have done — independent of widget lifecycle.
    /// </summary>
    internal partial class Program
    {
        // Replaced as a whole by each PowerSourceProfileValues message from the widget.
        private static PowerSourceSet powerSourceSet = PowerSourceSet.Empty;

        // Only charger notifications are deduplicated. Restores and new snapshots
        // may change the desired values even when the charger has not moved.
        private static bool? _lastIsOnAC;

        /// <summary>
        /// Keeps the widget's per-state values, so a charger change works while it sleeps.
        /// </summary>
        internal static void ApplyPowerSourceProfileValues(string configJson)
        {
            try
            {
                lock (powerSourceLock)
                {
                    if (profileManager?.DesktopActive == true) return;
                    powerSourceSet = PowerSourceSettings.SaveValues(configJson);
                    Logger.Info($"Applied PowerSourceProfileValues: {powerSourceSet}");
                    if (powerSourceStarted) ApplyPowerSource(refresh: true);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"ApplyPowerSourceProfileValues: {ex.Message}");
            }
        }

        private static readonly object powerSourceLock = new object();
        private static bool powerSourceStarted;

        // The first global restore finishes startup. Earlier pipe messages only update the cache.
        internal static void ReapplyCurrentPowerSource()
        {
            lock (powerSourceLock)
            {
                if (!powerSourceStarted)
                {
                    systemManager.PowerSourceChanged += SystemManager_PowerSourceChanged;
                    powerSourceStarted = true;
                }
                ApplyPowerSource(refresh: true);
            }
        }

        private static void SystemManager_PowerSourceChanged(object sender, global::Windows.System.Power.PowerSupplyStatus newStatus)
        {
            lock (powerSourceLock)
            {
                ApplyPowerSource(refresh: false);
            }
        }

        // Called under powerSourceLock. Read the monitor's latest observation even for
        // queued notifications, which can arrive out of order.
        private static void ApplyPowerSource(bool refresh)
        {
            if (profileManager?.DesktopActive == true) return;
            var newStatus = systemManager.CurrentPowerSupplyStatus;
            if (!newStatus.HasValue || (refresh && powerSourceSet == PowerSourceSet.Empty)) return;

            // Match the widget's interpretation (GamingWidget.PowerSourceEvents.cs:70 and
            // GamingWidget.xaml.cs:2742, :2777): "Inadequate" means a charger is connected
            // but can't keep up with current load — common with the Legion Go's stock
            // USB-C charger under heavy draw. Treat that as AC, not battery, so we match
            // what the user expects when they have something physically plugged in.
            // Only NotPresent (truly unplugged) means DC.
            bool isOnAC = newStatus != global::Windows.System.Power.PowerSupplyStatus.NotPresent;

            // Short-circuit when isOnAC didn't actually change. SystemManager fires
            // PowerSourceChanged on every PowerSupplyStatus transition (Adequate ↔
            // Inadequate ↔ NotPresent), but our work below — power plan switch and
            // TDP reapply — only depends on the AC/DC boolean. On a flaky charger
            // (Inadequate ↔ Adequate flapping) we'd otherwise re-push TDP dozens of
            // times in a few minutes for no behavioral change.
            if (!refresh && _lastIsOnAC == isOnAC)
            {
                Logger.Debug($"Helper-side AC/DC handler: status {newStatus} but isOnAC unchanged ({isOnAC}); skipping plan/TDP work");
                return;
            }
            _lastIsOnAC = isOnAC;

            try
            {
                if (performanceManager == null)
                {
                    return;
                }

                bool dgpActive = defaultGameProfileManager != null && defaultGameProfileManager.ProfileEnabled.Value;
                if (dgpActive)
                {
                    Logger.Debug("Helper-side AC/DC handler: skipping AC/DC apply - DGP is active");
                    return;
                }

                var activeProfile = profileManager?.CurrentProfile;
                bool gameProfileActive = activeProfile != null && !activeProfile.IsGlobalProfile && activeProfile.Use;
                PowerSourceSet set = powerSourceSet;
                // A setting that is not saved per game follows the global profile, in a game too.
                // Its new value is saved there as well (RouteProfileSave).
                PowerSourceValues For(bool savedPerGame) =>
                    set.For(gameProfileActive && savedPerGame ? activeProfile.GameId.Name ?? "" : null);

                // Resolve AutoTDP before deciding whether to apply static wattage.
                // Ordering rules (see RestoreGlobalProfileSettings):
                //  - disable AutoTDP and clear IsAutoTDPActive BEFORE the TDP apply
                //    below, or TDPProperty.NotifyPropertyChanged skips the hardware
                //    write;
                //  - ForceSetValue so the widget's toggle gets the pipe push even if
                //    a stale widget-side value matches.
                bool? perStateAutoTdp = isOnAC ? For(ProfileSaveFlagsState.AutoTDP).AcAutoTdp : For(ProfileSaveFlagsState.AutoTDP).DcAutoTdp;
                if (perStateAutoTdp.HasValue && autoTDPManager != null)
                {
                    int? perStateAutoTdpFps = isOnAC ? For(ProfileSaveFlagsState.AutoTDP).AcAutoTdpFps : For(ProfileSaveFlagsState.AutoTDP).DcAutoTdpFps;
                    if (perStateAutoTdp.Value && perStateAutoTdpFps.HasValue && perStateAutoTdpFps.Value > 0
                        && autoTDPManager.TargetFPS != null
                        && perStateAutoTdpFps.Value != autoTDPManager.TargetFPS.Value)
                    {
                        Logger.Info($"Helper-side AC/DC handler: applying AutoTDP target FPS {perStateAutoTdpFps.Value} from per-state {(isOnAC ? "AC" : "DC")} profile");
                        autoTDPManager.TargetFPS.SetValueNow(perStateAutoTdpFps.Value);
                    }

                    if (autoTDPManager.Enabled != null && perStateAutoTdp.Value != autoTDPManager.Enabled.Value)
                    {
                        Logger.Info($"Helper-side AC/DC handler: applying AutoTDP={perStateAutoTdp.Value} from per-state {(isOnAC ? "AC" : "DC")} profile");
                        autoTDPManager.Enabled.ForceSetValue(perStateAutoTdp.Value);
                    }

                    if (!perStateAutoTdp.Value && performanceManager.IsAutoTDPActive)
                    {
                        // Only the AutoTDP tick clears this; do it now so the TDP
                        // apply below isn't skipped.
                        performanceManager.IsAutoTDPActive = false;
                    }
                }

                // AutoTDP owns only wattage and boost. Legion presets own those too.
                if (performanceManager.IsInCustomMode && !performanceManager.IsAutoTDPActive)
                {
                    int? perStateTdp = isOnAC ? For(ProfileSaveFlagsState.TDP).AcTdp : For(ProfileSaveFlagsState.TDP).DcTdp;
                    // Only real charger changes on Legion Custom need the legacy cached reapply.
                    bool reapplyCached = !refresh && legionManager?.LegionGoDetected?.Value == true;
                    int targetTdp = perStateTdp ?? (reapplyCached ? performanceManager.TDP.Value : 0);
                    if (targetTdp > 0)
                    {
                        string source = perStateTdp.HasValue ? $"per-state {(isOnAC ? "AC" : "DC")} profile" : "current cached value";
                        Logger.Info($"Helper-side AC/DC handler: applying TDP {targetTdp}W from {source}");
                        // Update the helper's TDP property so the widget's slider stays
                        // in sync (the property change pipes back to the widget). Use
                        // SetValue rather than just calling SetTDP so the widget UI
                        // reflects the new value.
                        if (perStateTdp.HasValue && perStateTdp.Value != performanceManager.TDP.Value)
                        {
                            performanceManager.TDP.SetValueNow(targetTdp);
                        }
                        performanceManager.SetTDP(targetTdp);
                    }

                    // Apply per-state TDP Boost too. SetValue triggers the property's
                    // PropertyChanged handler which calls SetTDP again — that's fine, the
                    // debounce in PerformanceManager.SetTDP coalesces the calls.
                    bool? perStateBoost = isOnAC ? For(ProfileSaveFlagsState.TDP).AcTdpBoost : For(ProfileSaveFlagsState.TDP).DcTdpBoost;
                    if (perStateBoost.HasValue && performanceManager.TDPBoostEnabled != null)
                    {
                        if (perStateBoost.Value != performanceManager.TDPBoostEnabled.Value)
                        {
                            Logger.Info($"Helper-side AC/DC handler: applying TDPBoost={perStateBoost.Value} from per-state {(isOnAC ? "AC" : "DC")} profile");
                            performanceManager.TDPBoostEnabled.SetValueNow(perStateBoost.Value);
                        }
                    }
                }

                // Extended fields (build 2080+): CPUBoost / CPUEPP / OSPowerMode /
                // FPSLimit. Apply unconditionally — these settings aren't
                // managed by Legion preset modes, so they're safe to reapply anytime the
                // cached value differs from current. Skip silently when the cache has no
                // override (legacy widget that didn't pipe extended fields, or first
                // transition before widget had a chance to reconnect). null-coalescing on
                // each SetValue mirrors the TDP block above.
                string state = isOnAC ? "AC" : "DC";

                bool? perStateCpuBoost = isOnAC ? For(ProfileSaveFlagsState.CPUBoost).AcCpuBoost : For(ProfileSaveFlagsState.CPUBoost).DcCpuBoost;
                if (perStateCpuBoost.HasValue && powerManager?.CPUBoost != null
                    && perStateCpuBoost.Value != powerManager.CPUBoost.Value)
                {
                    Logger.Info($"Helper-side AC/DC handler: applying CPUBoost={perStateCpuBoost.Value} from per-state {state} profile");
                    powerManager.CPUBoost.SetValueNow(perStateCpuBoost.Value);
                }

                int? perStateCpuEpp = isOnAC ? For(ProfileSaveFlagsState.CPUEPP).AcCpuEpp : For(ProfileSaveFlagsState.CPUEPP).DcCpuEpp;
                if (perStateCpuEpp.HasValue && powerManager?.CPUEPP != null
                    && perStateCpuEpp.Value != powerManager.CPUEPP.Value)
                {
                    Logger.Info($"Helper-side AC/DC handler: applying CPUEPP={perStateCpuEpp.Value} from per-state {state} profile");
                    powerManager.CPUEPP.SetValueNow(perStateCpuEpp.Value);
                }

                int? perStateOsMode = isOnAC ? For(ProfileSaveFlagsState.OSPowerMode).AcOsPowerMode : For(ProfileSaveFlagsState.OSPowerMode).DcOsPowerMode;
                if (perStateOsMode.HasValue && powerManager?.OSPowerMode != null
                    && perStateOsMode.Value != powerManager.OSPowerMode.Value)
                {
                    Logger.Info($"Helper-side AC/DC handler: applying OSPowerMode={perStateOsMode.Value} from per-state {state} profile");
                    powerManager.OSPowerMode.SetValueNow(perStateOsMode.Value);
                }

                int? perStateFpsLimit = isOnAC ? For(ProfileSaveFlagsState.FPSLimit).AcFpsLimit : For(ProfileSaveFlagsState.FPSLimit).DcFpsLimit;
                if (perStateFpsLimit.HasValue && rtssManager?.FPSLimit != null
                    && perStateFpsLimit.Value != rtssManager.FPSLimit.Value)
                {
                    Logger.Info($"Helper-side AC/DC handler: applying FPSLimit={perStateFpsLimit.Value} from per-state {state} profile");
                    rtssManager.FPSLimit.SetValueNow(perStateFpsLimit.Value);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn($"Helper-side AC/DC handler: reapply TDP threw: {ex.Message}");
            }
        }
    }
}
