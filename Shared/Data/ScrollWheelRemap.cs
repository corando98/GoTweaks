namespace Shared.Data
{
    public static class ScrollWheelRemap
    {
        // Startup and live changes must target the same binding, including when disabled.
        public static (string Direction, bool Enabled, int Action) FromSelection(int selection, bool click)
        {
            bool enabled = selection >= 1 && selection <= 4;
            return (click ? "Click" : "Scroll", enabled, enabled ? selection - 1 : 0);
        }
    }
}
