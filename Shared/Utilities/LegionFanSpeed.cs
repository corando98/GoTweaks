namespace Shared.Utilities
{
    /// <summary>
    /// What the Legion Go 2 fan can do when GoTweaks drives it directly. Measured: a target of 1470 RPM
    /// or less leaves it standing still, from 1540 RPM it follows exactly.
    /// </summary>
    public static class LegionFanSpeed
    {
        public const int MaxRpm = 7000;       // 100 % on the curve
        public const int MinPercent = 22;     // the lowest point the fan can follow
        public const int OffBelowPercent = 11;

        /// <summary>
        /// The register value for a curve point. 1 means off, as 0 would give the fan back to the firmware.
        /// Points the fan can't follow run it at its lowest speed, and close to zero it is off.
        /// </summary>
        public static int TargetRpm(int percent)
        {
            if (percent < OffBelowPercent) return 1;
            return (percent < MinPercent ? MinPercent : percent > 100 ? 100 : percent) * MaxRpm / 100;
        }
    }
}
