using Shared.Data;
using Shared.Utilities;
using System;
using System.IO;

namespace XboxGamingBarHelper.Profile
{
    internal sealed class DesktopProfile
    {
        private DateTime? missingSince;

        internal static bool UseDesktop(bool enabled, bool scanned, bool playing)
            => enabled && scanned && !playing;

        // Called only for completed scans. A launcher may replace its process.
        internal bool HoldGame(bool previous, bool current, DateTime now)
        {
            if (current || !previous)
            {
                missingSince = null;
                return false;
            }
            missingSince ??= now;
            return now - missingSince.Value < TimeSpan.FromSeconds(3);
        }

        internal static GameProfile Load(GameProfile global, string folder)
        {
            var path = Path.Combine(folder, "desktop.xml");
            var saved = XmlHelper.FromXMLFile<GameProfile>(path);
            if (saved.GameId != global.GameId || !saved.IsGlobalProfile || saved.TDP <= 0)
            {
                saved = global;
                XmlHelper.ToXMLFile(saved, path);
            }

            // Always take controller, lighting, display and overlay from global.
            return WithPower(global, saved, path);
        }

        internal static GameProfile WithPower(GameProfile target, GameProfile source, string path)
        {
            // Setters save immediately. Detach both destinations until the copy is complete.
            target.Path = null;
            target.Cache = null;
            target.TDP = source.TDP;
            target.TDPBoostEnabled = source.TDPBoostEnabled;
            target.TDPBoostSPPT = source.TDPBoostSPPT;
            target.TDPBoostFPPT = source.TDPBoostFPPT;
            target.LegionPerformanceMode = source.LegionPerformanceMode;
            target.CPUBoost = source.CPUBoost;
            target.CPUEPP = source.CPUEPP;
            target.AutoTDPEnabled = source.AutoTDPEnabled;
            target.AutoTDPTargetFPS = source.AutoTDPTargetFPS;
            target.AutoTDPMinTDP = source.AutoTDPMinTDP;
            target.AutoTDPMaxTDP = source.AutoTDPMaxTDP;
            target.AutoTDPControllerType = source.AutoTDPControllerType;
            target.AutoTDPUseMLMode = source.AutoTDPUseMLMode;
            target.AutoTDPPauseWhenUnfocused = source.AutoTDPPauseWhenUnfocused;
            target.FPSLimit = source.FPSLimit;
            target.OSPowerMode = source.OSPowerMode;
            target.Path = path;
            return target;
        }
    }
}
