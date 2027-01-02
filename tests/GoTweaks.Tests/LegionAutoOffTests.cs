using XboxGamingBarHelper.ControllerEmulation.Viiper;
using XboxGamingBarHelper.Devices.Libraries.Legion;
using XboxGamingBarHelper.Services;
using Xunit;

namespace GoTweaks.Tests
{
    public class LegionAutoOffTests
    {
        [Fact]
        public void SuspendBlocksAutoOffReleaseAndReconcilesOnceOnWake()
        {
            var state = new EmulationSuspendState();
            Assert.False(state.SetSuspended(false));
            Assert.False(state.SetSuspended(true));
            Assert.False(state.SetSuspended(true));
            Assert.True(state.Suspended);
            Assert.True(state.SetSuspended(false));
            Assert.False(state.Suspended);
            Assert.False(state.SetSuspended(false));
        }

        [Fact]
        public void EitherWirelessHalfBlocksAutoOff()
        {
            Assert.True(AutoOffRules.AttachedOnly(true, true, true, true));
            Assert.True(AutoOffRules.AttachedOnly(true, true, false, false));
            Assert.False(AutoOffRules.AttachedOnly(true, true, false, true));
            Assert.False(AutoOffRules.AttachedOnly(false, true, true, true));
            Assert.False(AutoOffRules.AttachedOnly(false, false, false, false));
        }

        [Theory]
        [InlineData(false, false, true, false)]
        [InlineData(true, false, true, true)]
        [InlineData(true, false, false, false)]
        [InlineData(false, true, false, true)]
        [InlineData(false, true, true, false)]
        [InlineData(true, true, null, false)]
        public void DisplayOptionsAreIndependent(bool docked, bool undocked, bool? display, bool expected)
        {
            Assert.Equal(expected, AutoOffRules.ShouldHide(docked, undocked, display, true, true));
            Assert.False(AutoOffRules.ShouldHide(docked, undocked, display, false, true));
            Assert.False(AutoOffRules.ShouldHide(docked, undocked, display, true, false));
        }

        [Theory]
        [InlineData(@"USB\VID_045E&PID_028E", @"PCI\host", true)]
        [InlineData(@"BTHLEDEVICE\pad", @"PCI\adapter", true)]
        [InlineData(@"USB\VID_17ef&PID_1234", @"PCI\host", false)]
        [InlineData(@"USB\VID_045E&PID_028E", @"ROOT\USB\0000", false)]
        [InlineData(@"USB\VID_045E&PID_028E", @"ROOT\ViGEmBus", false)]
        [InlineData(@"USB\VID_045E&PID_028E", @"USBIP2_UDE\pad", false)]
        [InlineData(@"USB\VID_045E&PID_028E", null, false)]
        [InlineData(@"SWD\pad", @"PCI\host", false)]
        public void RequiresPhysicalAncestry(string leaf, string parent, bool expected)
        {
            Assert.Equal(expected, AutoOffRules.IsPhysicalPad(new[] { leaf, parent }));
        }

        [Fact]
        public void RejectsLegionBridgeAndVirtualPadsEvenWithPhysicalLookingChildren()
        {
            const string bridge = @"HID\VID_045E&PID_028E";
            const string usb = @"USB\VID_045E&PID_028E";
            Assert.False(AutoOffRules.IsPhysicalPad(new[] { bridge, usb, @"USB\VID_17EF&PID_61EB", @"PCI\host" }));
            Assert.False(AutoOffRules.IsPhysicalPad(new[] { bridge, usb, @"ROOT\USB\0000" }));
            Assert.False(AutoOffRules.IsPhysicalPad(new[] { bridge, usb, @"USBIP2_UDE\pad", @"PCI\host" }));
            Assert.True(AutoOffRules.IsPhysicalPad(new[] { bridge, usb, @"USB\ROOT_HUB30", @"PCI\host" }));
        }

        [Theory]
        [InlineData(@"C:\Program Files\Lenovo\LegionSpace\1.2\LegionSpace.exe", true)]
        [InlineData(@"c:\PROGRAM FILES\LENOVO\Legion Space\LSDaemon.exe", true)]
        [InlineData(@"C:\Program Files\Lenovo\LegionSpaceBackup\LegionSpace.exe", false)]
        [InlineData(@"C:\Program Files\Lenovo\LegionSpace\..\Other\LSDaemon.exe", false)]
        [InlineData(@"D:\Temp\Lenovo\LegionSpace\LSDaemon.exe", false)]
        [InlineData(null, false)]
        public void OnlyKnownInstallationFolders(string path, bool expected)
        {
            Assert.Equal(expected, LegionSpaceRules.IsLegionSpacePath(path, @"C:\Program Files"));
        }

        [Fact]
        public void RunningTakesPrecedenceOverStartupType()
        {
            Assert.Equal(5, LegionSpaceRules.Status(false, true));
            Assert.Equal(5, LegionSpaceRules.Status(null, true));
            Assert.Equal(0, LegionSpaceRules.Status(false, false));
            Assert.Equal(1, LegionSpaceRules.Status(true, false));
            Assert.Equal(2, LegionSpaceRules.Status(null, false));
        }
    }
}
