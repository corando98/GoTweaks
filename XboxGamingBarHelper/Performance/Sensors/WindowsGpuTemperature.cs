using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace XboxGamingBarHelper.Performance.Sensors
{
    /// <summary>
    /// The GPU temperature that Windows itself knows, the one Task Manager shows. It comes from
    /// the graphics driver and needs no admin rights. On the Legion Go 2 it matches the AMD
    /// driver's own graphics sensor to within a degree, while LibreHardwareMonitor has no GPU
    /// core temperature for this chip.
    /// </summary>
    internal static class WindowsGpuTemperature
    {
        private const int QueryAdapterPerfData = 62; // KMTQAITYPE_ADAPTERPERFDATA
        private const int MaxMisses = 10;
        private const int RetryMs = 60000;
        private static int misses;
        private static int lastTry;

        /// <summary>Degrees Celsius, or -1 when Windows has no value.</summary>
        public static float Read()
        {
            // Some drivers never report one: then ask once a minute, as a driver reset ends again.
            int now = Environment.TickCount;
            if (misses >= MaxMisses && unchecked(now - lastTry) < RetryMs) return -1;
            lastTry = now;
            float value = -1;
            try { value = Pick(ReadAll()); }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException) { misses = MaxMisses; }
            if (value > 0) misses = 0; else if (misses < MaxMisses) misses++;
            return value;
        }

        /// <summary>
        /// Values arrive in tenths of a degree, one per adapter. Virtual displays repeat the value of
        /// the GPU that draws for them, software adapters report 0: the hottest real one counts.
        /// </summary>
        internal static float Pick(IEnumerable<uint> tenths)
        {
            float best = -1;
            foreach (uint t in tenths)
            {
                float c = t / 10f;
                if (c > 5 && c < 125 && c > best) best = c;
            }
            return best;
        }

        private static List<uint> ReadAll()
        {
            var result = new List<uint>();
            var list = new EnumAdapters();
            if (D3DKMTEnumAdapters2(ref list) != 0 || list.Count == 0) return result;

            int size = Marshal.SizeOf(typeof(AdapterInfo));
            list.Adapters = Marshal.AllocHGlobal(size * (int)list.Count);
            try
            {
                if (D3DKMTEnumAdapters2(ref list) != 0) return result;
                for (int i = 0; i < list.Count; i++)
                {
                    var adapter = (AdapterInfo)Marshal.PtrToStructure(list.Adapters + i * size, typeof(AdapterInfo));
                    try
                    {
                        var data = new PerfData();
                        var query = new QueryInfo
                        {
                            Adapter = adapter.Handle,
                            Type = QueryAdapterPerfData,
                            Size = (uint)Marshal.SizeOf(typeof(PerfData))
                        };
                        IntPtr buffer = Marshal.AllocHGlobal((int)query.Size);
                        try
                        {
                            Marshal.StructureToPtr(data, buffer, false);
                            query.Data = buffer;
                            if (D3DKMTQueryAdapterInfo(ref query) == 0)
                                result.Add(((PerfData)Marshal.PtrToStructure(buffer, typeof(PerfData))).Temperature);
                        }
                        finally { Marshal.FreeHGlobal(buffer); }
                    }
                    finally
                    {
                        // Listing the adapters opened them.
                        var close = new CloseAdapter { Adapter = adapter.Handle };
                        D3DKMTCloseAdapter(ref close);
                    }
                }
            }
            finally { Marshal.FreeHGlobal(list.Adapters); }
            return result;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct EnumAdapters { public uint Count; public IntPtr Adapters; }

        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterInfo { public uint Handle; public uint LuidLow; public int LuidHigh; public uint Sources; public int PrecisePresent; }

        [StructLayout(LayoutKind.Sequential)]
        private struct QueryInfo { public uint Adapter; public int Type; public IntPtr Data; public uint Size; }

        [StructLayout(LayoutKind.Sequential)]
        private struct CloseAdapter { public uint Adapter; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PerfData
        {
            public uint PhysicalAdapterIndex;
            public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOC, MemoryBandwidth, PcieBandwidth;
            public uint FanRpm, Power, Temperature;
            public byte PowerStateOverride;
        }

        [DllImport("gdi32.dll")] private static extern int D3DKMTEnumAdapters2(ref EnumAdapters list);
        [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(ref QueryInfo query);
        [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref CloseAdapter adapter);
    }
}
