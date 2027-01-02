namespace Shared.Data
{
    public enum LegionButtonAction
    {
        XboxGuide = 0,
        KeyboardShortcut = 1,
        RunCommand = 2,
        FocusGoTweaks = 3,
        ToggleDesktopControls = 4,
        TouchKeyboard = 5,
        ToggleControllerEmulation = 6,
        XboxButton = 7
    }

    public static class LegionButtonRemap
    {
        // Local settings store the list position. The pipe carries a zero-based action.
        public static int RestoreSelection(int saved) =>
            saved > 0 && saved <= (int)LegionButtonAction.XboxButton + 1 ? saved : 0;

        public static (bool Enabled, int Action) FromSelection(int selection)
        {
            int index = RestoreSelection(selection);
            return (index != 0, index == 0 ? 0 : index - 1);
        }

        public static bool IsGuide(LegionButtonAction action) =>
            action == LegionButtonAction.XboxGuide || action == LegionButtonAction.XboxButton;
    }
}
