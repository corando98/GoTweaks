using Shared.Data;
using XboxGamingBarHelper.Labs;
using XboxGamingBarHelper.ControllerEmulation.Viiper;
using Xunit;

namespace GoTweaks.Tests
{
    public class LegionButtonRemapTests
    {
        [Theory]
        [InlineData(1, LegionButtonAction.XboxGuide)]
        [InlineData(2, LegionButtonAction.KeyboardShortcut)]
        [InlineData(3, LegionButtonAction.RunCommand)]
        [InlineData(4, LegionButtonAction.FocusGoTweaks)]
        [InlineData(5, LegionButtonAction.ToggleDesktopControls)]
        [InlineData(6, LegionButtonAction.TouchKeyboard)]
        [InlineData(7, LegionButtonAction.ToggleControllerEmulation)]
        [InlineData(8, LegionButtonAction.XboxButton)]
        public void LiveAndSavedSelectionsAgree(int index, LegionButtonAction action)
        {
            var live = LegionButtonRemap.FromSelection(index);
            Assert.Equal((true, (int)action), live);
            Assert.Equal(index - 1, live.Action);
            Assert.Equal(index, LegionButtonRemap.RestoreSelection(live.Action + 1));
            Assert.Equal(live, LegionButtonRemap.FromSelection(LegionButtonRemap.RestoreSelection(index)));
            Assert.Equal(index == 1 || index == 8, LegionButtonRemap.IsGuide(action));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        [InlineData(9)]
        public void DisabledOrUnknownDoesNotSendGuide(int index)
        {
            Assert.Equal(0, LegionButtonRemap.RestoreSelection(index));
            Assert.False(LegionButtonRemap.FromSelection(index).Enabled);
        }
        [Fact]
        public void TapStopsMirroringImmediatelyAndOldReleaseCannotClearNewHold()
        {
            var hold = new GuideHold();
            int first = hold.Press(100);
            Assert.Equal(80, hold.Release(110));
            Assert.False(hold.Held);
            int pendingRelease = hold.Generation;
            Assert.NotEqual(first, pendingRelease);
            int second = hold.Press(120);
            Assert.NotEqual(pendingRelease, second);
            Assert.True(hold.Held);
            hold.Cancel();
            Assert.False(hold.Held);
            Assert.NotEqual(second, hold.Generation);
        }

        [Fact]
        public void LongHoldClearsWithoutDelayAcrossTickWrap()
        {
            var hold = new GuideHold();
            hold.Press(int.MaxValue - 50);
            Assert.Equal(0, hold.Release(int.MinValue + 50));
            Assert.False(hold.Held);
        }

        [Fact]
        public void SteamAncestryNeedsNoModuleAccess()
        {
            var tree = new SteamProcessTree();
            tree.Add(1, 0, "steamwebhelper.exe");
            Assert.False(tree.IsSteamOrChild(1));
            tree.Add(2, 0, "Steam.EXE");
            tree.Add(3, 2, "launcher.exe");
            tree.Add(4, 3, "protected.exe");
            tree.Add(5, 5, "unrelated.exe");
            Assert.True(tree.IsSteamOrChild(1));
            Assert.True(tree.IsSteamOrChild(2));
            Assert.True(tree.IsSteamOrChild(4));
            Assert.False(tree.IsSteamOrChild(5));
            Assert.False(tree.IsSteamOrChild(99));
        }
    }
}
