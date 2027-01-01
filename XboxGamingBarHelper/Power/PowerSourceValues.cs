using System;

namespace XboxGamingBarHelper.Power
{
    /// <summary>
    /// What one profile wants on mains (AC) and on battery (DC). Null = keep the current value.
    /// Immutable after parsing, so a charger change never sees half of an update.
    /// </summary>
    internal sealed class PowerSourceValues
    {
        internal static readonly PowerSourceValues None = new PowerSourceValues(key => null, key => null);

        internal readonly int? AcTdp, DcTdp, AcCpuEpp, DcCpuEpp, AcOsPowerMode, DcOsPowerMode;
        internal readonly int? AcFpsLimit, DcFpsLimit; // 0 = no limit
        internal readonly int? AcAutoTdpFps, DcAutoTdpFps;
        internal readonly bool? AcTdpBoost, DcTdpBoost, AcCpuBoost, DcCpuBoost, AcAutoTdp, DcAutoTdp;

        internal PowerSourceValues(Func<string, int?> number, Func<string, bool?> flag)
        {
            AcTdp = number("AcTdp"); DcTdp = number("DcTdp");
            AcTdpBoost = flag("AcTdpBoost"); DcTdpBoost = flag("DcTdpBoost");
            AcCpuBoost = flag("AcCpuBoost"); DcCpuBoost = flag("DcCpuBoost");
            AcCpuEpp = number("AcCpuEpp"); DcCpuEpp = number("DcCpuEpp");
            AcOsPowerMode = number("AcOsPowerMode"); DcOsPowerMode = number("DcOsPowerMode");
            AcFpsLimit = number("AcFpsLimit"); DcFpsLimit = number("DcFpsLimit");
            AcAutoTdp = flag("AcAutoTdp"); DcAutoTdp = flag("DcAutoTdp");
            AcAutoTdpFps = number("AcAutoTdpFps"); DcAutoTdpFps = number("DcAutoTdpFps");
        }

        public override string ToString() =>
            $"AC: tdp={AcTdp}W boost={AcTdpBoost} cpuBoost={AcCpuBoost} epp={AcCpuEpp} osMode={AcOsPowerMode} fpsLimit={AcFpsLimit} autoTdp={AcAutoTdp}; " +
            $"DC: tdp={DcTdp}W boost={DcTdpBoost} cpuBoost={DcCpuBoost} epp={DcCpuEpp} osMode={DcOsPowerMode} fpsLimit={DcFpsLimit} autoTdp={DcAutoTdp}";
    }

    /// <summary>
    /// The widget's last message. It may be asleep when a game starts or ends, so it sends the
    /// global values and the game's together, and the helper picks by the profile it has active.
    /// </summary>
    internal sealed class PowerSourceSet
    {
        internal static readonly PowerSourceSet Empty = new PowerSourceSet(null, null, null);

        private readonly PowerSourceValues global, game;
        private readonly string gameName;

        internal PowerSourceSet(PowerSourceValues global, string gameName, PowerSourceValues game)
        {
            this.global = global;
            this.gameName = gameName;
            this.game = game;
        }

        /// <param name="activeGame">Name of the active game profile, null for the global one.</param>
        internal PowerSourceValues For(string activeGame)
        {
            if (activeGame == null) return global ?? PowerSourceValues.None;
            return string.Equals(activeGame, gameName, StringComparison.OrdinalIgnoreCase) && game != null
                ? game : PowerSourceValues.None;
        }

        public override string ToString() => $"global [{global}], game '{gameName}' [{game}]";
    }
}
