using NLog;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace XboxGamingBarHelper.Labs
{
    /// <summary>
    /// "Is Steam, or a game running under Steam, the app in front?" Used to decide whether a
    /// held Guide press should carry the physical controller's buttons along, so Steam's
    /// Guide-button shortcuts (Guide+R1 screenshot, recording, etc.) work.
    /// </summary>
    internal static class SteamForeground
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        public static bool IsSteamRunning()
        {
            var processes = Process.GetProcessesByName("steam");
            bool running = processes.Length > 0;
            foreach (var p in processes) p.Dispose();
            return running;
        }

        /// <summary>
        /// True when Steam is running and the foreground window is Steam itself (desktop
        /// client, Big Picture, Steam overlay UI) or a process with Steam's in-game overlay
        /// loaded (a game launched through Steam). Protected processes whose modules can't be
        /// read (anti-cheat) count as Steam games, since that's the common case.
        /// </summary>
        public static bool IsSteamOrSteamGameInFront(out string reason)
        {
            reason = "";
            try
            {
                if (!IsSteamRunning())
                {
                    reason = "Steam not running";
                    return false;
                }

                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero)
                {
                    reason = "no foreground window";
                    return false;
                }
                GetWindowThreadProcessId(hwnd, out uint pid);

                using (var process = Process.GetProcessById((int)pid))
                {
                    string name = process.ProcessName;
                    if (name.Equals("steam", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("steamwebhelper", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("gameoverlayui", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("gameoverlayui64", StringComparison.OrdinalIgnoreCase))
                    {
                        reason = $"Steam in front ({name})";
                        return true;
                    }

                    try
                    {
                        foreach (ProcessModule module in process.Modules)
                        {
                            string file = module.ModuleName;
                            if (file.Equals("GameOverlayRenderer64.dll", StringComparison.OrdinalIgnoreCase) ||
                                file.Equals("GameOverlayRenderer.dll", StringComparison.OrdinalIgnoreCase))
                            {
                                reason = $"Steam game in front ({name})";
                                return true;
                            }
                        }
                        reason = $"{name} is not a Steam game";
                        return false;
                    }
                    catch (Exception ex)
                    {
                        reason = $"{name} (modules unreadable: {ex.GetType().Name}) — assuming Steam game";
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug($"SteamForeground check failed: {ex.Message}");
                reason = "check failed";
                return false;
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    }
}
