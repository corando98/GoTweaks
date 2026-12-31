using System;

namespace XboxGamingBarHelper.Settings
{
    internal static class UsbipVersions
    {
        internal static readonly Version Recommended = new Version(0, 9, 8, 0);

        /// <summary>
        /// Versions whose driver can crash Windows, going by the usbip-win2 release notes: a
        /// paged-memory bug fixed in 0.9.7.7, and memory corruption that only 0.9.7.8 has.
        /// </summary>
        internal static bool CanCrashWindows(Version v)
        {
            return v != null && (v < new Version(0, 9, 7, 7) || v == new Version(0, 9, 7, 8));
        }
    }
}
