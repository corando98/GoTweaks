using System;
using System.Threading;

namespace XboxGamingBarHelper.Services
{
    /// <summary>
    /// Marks an unelevated process as a launcher. Launchers share the helper's executable
    /// name and have no pipe, and one can wait minutes on a UAC prompt, so the next launcher
    /// took it for a stuck helper. Only ever used to ignore a process, never to trust one.
    /// </summary>
    internal static class LauncherMarker
    {
        private static Mutex marker; // kept until the process ends

        private static string Name(int pid) => "Local\\GoTweaks_Launcher_" + pid;

        internal static void Set(int pid)
        {
            try { marker = new Mutex(false, Name(pid)); }
            catch (Exception) { /* without a marker the old behaviour applies */ }
        }

        internal static bool IsLauncher(int pid)
        {
            try
            {
                using (Mutex.OpenExisting(Name(pid))) return true;
            }
            catch (Exception) { return false; }
        }
    }
}
