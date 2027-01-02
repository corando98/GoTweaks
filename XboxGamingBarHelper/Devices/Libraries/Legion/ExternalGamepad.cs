using Microsoft.Win32.SafeHandles;
using Nefarius.Utilities.DeviceManagement.PnP;
using NLog;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    internal static class ExternalGamepad
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        internal static bool IsConnected()
        {
            foreach (var iface in new[] { DeviceInterfaceIds.XUsbDevice, DeviceInterfaceIds.HidDevice })
            {
                for (int i = 0; i < 512; i++)
                {
                    if (!Devcon.FindByInterfaceGuid(iface, out string path, out string id, i, true)) break;
                    try
                    {
                        if (iface != DeviceInterfaceIds.XUsbDevice && !IsHidGameController(path)) continue;
                        if (AutoOffRules.IsPhysicalPad(Ancestors(path))) return true;
                    }
                    catch (Exception ex) { Logger.Debug($"Cannot identify gamepad {id}: {ex.Message}"); }
                }
            }
            return false;
        }

        private static IEnumerable<string> Ancestors(string path)
        {
            IPnPDevice device = PnPDevice.GetDeviceByInterfaceId(path);
            for (int depth = 0; device != null && depth < 16; depth++)
            {
                yield return device.InstanceId;
                device = device.Parent;
            }
        }

        private const ushort HID_USAGE_PAGE_GENERIC = 0x01;
        private const ushort HID_USAGE_JOYSTICK = 0x04;
        private const ushort HID_USAGE_GAMEPAD = 0x05;

        private static bool IsHidGameController(string path)
        {
            // Zero access rights: enough for the preparsed data, works on devices other
            // processes hold open exclusively.
            using (SafeFileHandle handle = CreateFile(path, 0, 3 /*FILE_SHARE_READ|WRITE*/, IntPtr.Zero, 3 /*OPEN_EXISTING*/, 0, IntPtr.Zero))
            {
                if (handle.IsInvalid) return false;
                if (!HidD_GetPreparsedData(handle, out IntPtr preparsed)) return false;
                try
                {
                    if (HidP_GetCaps(preparsed, out HIDP_CAPS caps) != HIDP_STATUS_SUCCESS) return false;
                    return caps.UsagePage == HID_USAGE_PAGE_GENERIC &&
                           (caps.Usage == HID_USAGE_JOYSTICK || caps.Usage == HID_USAGE_GAMEPAD);
                }
                finally
                {
                    HidD_FreePreparsedData(preparsed);
                }
            }
        }

        private const int HIDP_STATUS_SUCCESS = 0x00110000;

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode,
            IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetPreparsedData(SafeFileHandle hidDeviceObject, out IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);
    }
}
