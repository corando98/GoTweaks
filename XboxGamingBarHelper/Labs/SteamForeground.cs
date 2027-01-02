using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace XboxGamingBarHelper.Labs
{
    internal static class SteamForeground
    {
        private static readonly object cacheLock = new object();
        private static uint cachedPid;
        private static int cachedAt;
        private static bool cachedResult;

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);

        public static bool IsSteam(IntPtr window)
        {
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint pid) == 0 || pid == 0)
                return false;

            lock (cacheLock)
            {
                int now = Environment.TickCount;
                if (pid == cachedPid && unchecked((uint)(now - cachedAt)) < 2000)
                    return cachedResult;

                cachedResult = ReadProcesses().IsSteamOrChild(pid);
                cachedPid = pid;
                cachedAt = now;
                return cachedResult;
            }
        }

        // Toolhelp exposes names and parent IDs even for protected games. No process
        // handles, module scans or assumption that access denied means Steam.
        private static SteamProcessTree ReadProcesses()
        {
            var tree = new SteamProcessTree();
            using (var snapshot = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0))
            {
                var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
                if (!snapshot.IsInvalid && Process32FirstW(snapshot, ref entry))
                {
                    do { tree.Add(entry.Pid, entry.Parent, entry.Name); }
                    while (Process32NextW(snapshot, ref entry));
                }
            }
            return tree;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            public uint Size, Usage, Pid;
            public UIntPtr Heap;
            public uint Module, Threads, Parent;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Name;
        }

        [DllImport("kernel32.dll")]
        private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern bool Process32FirstW(SafeFileHandle snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern bool Process32NextW(SafeFileHandle snapshot, ref ProcessEntry entry);
    }
}
