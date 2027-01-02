using Shared.Data;

namespace XboxGamingBarHelper.DefaultGameProfiles
{
    internal static class DefaultGameProfileRules
    {
        // Null leaves the per-game profile in control. Otherwise default to off on either supply.
        public static bool? AutoEnable(bool perGameActive, bool? preference)
        {
            if (perGameActive) return null;
            return preference ?? false;
        }

        public static void PublishEnabled(GenericProperty<bool> property, bool enabled)
        {
            property.SetValueSilent(enabled);
            property.SyncToRemote();
        }

        public static bool KeepSnapshot(bool applied, bool nextEnabled) => applied && nextEnabled;

        // Devices without Legion modes also need their original wattage back.
        public static bool RestoreWattage(int? mode) => !mode.HasValue || mode.Value == 255;

        public static bool ControlsTdp(bool applied, DefaultGameProfile? profile)
        {
            return applied && profile?.IsValid() == true;
        }
    }
}
