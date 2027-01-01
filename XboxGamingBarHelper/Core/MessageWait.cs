using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace XboxGamingBarHelper.Core
{
    internal static class MessageWait
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint MsgWaitForMultipleObjectsEx(uint count, ref IntPtr handle,
            uint timeout, uint wakeMask, uint flags);

        // The owner keeps the wake event open until its pump exits.
        internal static void Wait(WaitHandle wake, uint timeout = uint.MaxValue)
        {
            const uint QS_ALLINPUT = 0x04FF;
            const uint MWMO_INPUTAVAILABLE = 0x0004;
            IntPtr handle = wake.SafeWaitHandle.DangerousGetHandle();
            uint result = MsgWaitForMultipleObjectsEx(1, ref handle, timeout, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
            GC.KeepAlive(wake);
            if (result == uint.MaxValue) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }
}
