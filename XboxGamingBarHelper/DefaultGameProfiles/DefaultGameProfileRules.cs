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

        public static bool ControlsTdp(bool applied, DefaultGameProfile? profile)
        {
            return applied && profile?.IsValid() == true;
        }
    }
}
