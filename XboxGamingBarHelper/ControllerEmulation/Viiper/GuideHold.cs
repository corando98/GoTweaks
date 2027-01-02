namespace XboxGamingBarHelper.ControllerEmulation.Viiper
{
    // The manager serializes transitions and frame submission under the same lock.
    internal sealed class GuideHold
    {
        // Deferred clicks arrive as a press and release in the same HID report.
        // Keep Guide visible across polls, but never extend the mirrored controls.
        private const int MinimumMs = 90;
        private int pressedAt;
        public int Generation { get; private set; }
        public bool Held { get; private set; }

        public int Press(int now)
        {
            pressedAt = now;
            Held = true;
            return ++Generation;
        }

        public int Release(int now)
        {
            Cancel();
            uint elapsed = unchecked((uint)(now - pressedAt));
            return elapsed >= MinimumMs ? 0 : MinimumMs - (int)elapsed;
        }

        public void Cancel()
        {
            Held = false;
            Generation++;
        }
    }
}
