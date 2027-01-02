using System;
using System.Collections.Generic;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    internal static class AutoOffRules
    {
        internal static bool AttachedOnly(bool leftDocked, bool leftConnected, bool rightDocked, bool rightConnected)
        {
            return (leftDocked || rightDocked) && (!leftConnected || leftDocked) && (!rightConnected || rightDocked);
        }

        internal static bool ShouldHide(bool dockedOption, bool undockedOption, bool? externalDisplay,
            bool attachedOnly, bool otherPad)
        {
            return attachedOnly && otherPad && externalDisplay.HasValue &&
                (externalDisplay.Value ? dockedOption : undockedOption);
        }

        // Emulated USB devices share real VID/PIDs. Require a physical bus upstream
        // of the transport and reject incomplete chains and software roots.
        internal static bool IsPhysicalPad(IEnumerable<string> ancestors)
        {
            bool transport = false;
            foreach (string node in ancestors)
            {
                if (string.IsNullOrEmpty(node)) return false;
                string id = node.ToUpperInvariant();
                if (id.Contains("VID_17EF") || id.Contains("USBIP") || id.Contains("VIGEM") ||
                    id.Contains("VIIPER") || id.StartsWith(@"ROOT\") || id.StartsWith(@"SWD\")) return false;
                if (id.StartsWith(@"USB\") || id.StartsWith(@"BTHENUM\") || id.StartsWith(@"BTHLEDEVICE\"))
                    transport = true;
                if (id.StartsWith(@"PCI\")) return transport;
            }
            return false;
        }
    }
}
