using Shared.Data;
using Shared.Utilities;
using System;
using System.ComponentModel;
using XboxGamingBarHelper.Profile;

namespace XboxGamingBarHelper
{
    internal partial class Program
    {
        private static readonly DesktopProfile desktop = new DesktopProfile();
        internal static bool DesktopEnabled => settingsManager?.DesktopProfileEnabled.Value == true;

        private static void DesktopOptionChanged(object sender, PropertyChangedEventArgs e)
        {
            bool active = DesktopProfile.UseDesktop(DesktopEnabled, systemManager.ScannedIdle, systemManager.RunningGame.IsValid());
            if (active != profileManager.DesktopActive) SwitchDesktop(active);
        }

        internal static bool HoldOrSelectDesktop(RunningGame previous, RunningGame current)
        {
            if (desktop.HoldGame(previous.IsValid(), current.IsValid(), DateTime.UtcNow)) return true;

            // Restore Global before RunningGame notifies default profiles. On exit let
            // the normal game handler restore Desktop after the default has cleared.
            if (current.IsValid())
            {
                if (previous.GameId != current.GameId)
                {
                    defaultGameProfileManager?.LeaveGame();
                    if (profileManager.DesktopActive || !profileManager.CurrentProfile.IsGlobalProfile)
                        SwitchDesktop(false, enteringGame: true);
                }
            }
            else if (!profileManager.DesktopActive)
            {
                if (previous.IsValid())
                {
                    lock (powerSourceLock)
                    {
                        settingsManager.DesktopProfileActive.SetValueNow(true);
                        defaultGameProfileManager?.LeaveGame();
                        profileManager.DesktopActive = true;
                    }
                }
                else SwitchDesktop(true);
            }
            return false;
        }

        // Keep the widget read-only through the game and default-profile notifications.
        internal static void FinishGameSelection()
        {
            if (!profileManager.DesktopActive && settingsManager.DesktopProfileActive.Value)
                settingsManager.DesktopProfileActive.SetValueNow(false);
        }

        private static void SwitchDesktop(bool active, bool enteringGame = false)
        {
            lock (powerSourceLock)
            {
                bool applying = isApplyingProfile;
                try
                {
                    isApplyingProfile = true;
                    if (active) settingsManager.DesktopProfileActive.SetValueNow(true);
                    profileManager.DesktopActive = active;
                    RestoreGlobalProfileSettings();
                    if (!active && !enteringGame) settingsManager.DesktopProfileActive.SetValueNow(false);
                }
                finally { isApplyingProfile = applying; }
            }
        }

        // Older global.xml files have no saved mode. Remember the actual
        // startup modes so an unset preference cannot inherit a Desktop edit.
        private static int? initialLegionMode;
        private static int? initialOsMode;

        private static void RestoreBasePower()
        {
            var profile = profileManager.GlobalProfile;
            if (legionManager?.LegionGoDetected.Value == true)
            {
                int mode = legionManager.LegionPerformanceMode.Value;
                if (mode > 0) initialLegionMode ??= mode;
                if (!profile.LegionPerformanceMode.HasValue && initialLegionMode.HasValue)
                    legionManager.LegionPerformanceMode.SetValueNow(initialLegionMode.Value);
            }
            initialOsMode ??= powerManager.OSPowerMode.Value;
            int osMode = int.TryParse(profile.OSPowerMode, out int saved) ? saved : initialOsMode.Value;
            if (osMode >= 0 && osMode <= 2) powerManager.OSPowerMode.SetValueNow(osMode);
            rtssManager.FPSLimit.SetValueNow(profile.FPSLimit);
        }

        private static void DesktopPowerChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!DesktopEnabled || isApplyingProfile || DefaultOwnsPower || !profileManager.CurrentProfile.IsGlobalProfile) return;
            var profile = profileManager.CurrentProfile.Value;
            if (sender == rtssManager.FPSLimit) profile.FPSLimit = rtssManager.FPSLimit.Value;
            else profile.OSPowerMode = powerManager.OSPowerMode.Value.ToString();
            profileManager.CurrentProfile.SetValueSilent(profile);
        }

        private static void SaveDesktopController()
        {
            GameProfile.FlushAllPendingWrites();
            var path = ProfileManager.GetGlobalProfilePath();
            var global = XmlHelper.FromXMLFile<GameProfile>(path);
            if (!global.IsGlobalProfile) return;
            DesktopProfile.WithPower(profileManager.CurrentProfile.Value, global, path).Save();
        }

        internal static bool DefaultOwnsPower =>
            DesktopEnabled && defaultGameProfileManager?.ProfileEnabled.Value == true;
    }
}
