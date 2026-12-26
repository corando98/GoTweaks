namespace XboxGamingBar
{
    /// <summary>
    /// Turns one trigger's input into presses: a press counts once, and the next one only after
    /// the trigger was let go. How far or how long it is pulled makes no difference.
    ///
    /// The same pull arrives twice: as an analog value, and as a key event once it is pulled far
    /// enough. The key goes up again when the pull merely eases off, so the trigger only counts
    /// as released when both say so.
    /// </summary>
    internal sealed class TriggerPress
    {
        private const double PressThreshold = 0.20;   // a soft pull is enough
        private const double ReleaseThreshold = 0.10; // lower, so that a trembling finger doesn't press twice

        private bool analogDown;
        private bool ignoreAnalog;
        private bool keyDown;

        private bool IsDown => analogDown || keyDown;

        /// <returns>True if this is a new press.</returns>
        public bool SetAnalog(double value)
        {
            bool wasDown = IsDown;
            if (value >= PressThreshold)
            {
                analogDown = !ignoreAnalog;
            }
            else if (value < ReleaseThreshold)
            {
                // The key event for the release can get lost, for example when the controller
                // is hidden or replaced in the middle of a pull.
                if (analogDown) keyDown = false;
                analogDown = false;
                ignoreAnalog = false;
            }
            return !wasDown && IsDown;
        }

        /// <returns>True if this is a new press.</returns>
        public bool SetKey(bool isDown)
        {
            bool wasDown = IsDown;
            // A tap so quick that no analog value was read: the next one can still be on its way down.
            if (!isDown && keyDown && !analogDown) ignoreAnalog = true;
            keyDown = isDown;
            return !wasDown && IsDown;
        }

        /// <summary>
        /// The analog value isn't ours or isn't known. If the trigger is pulled when it comes
        /// back, that is no new press. Key events still count.
        /// </summary>
        public void LoseAnalog()
        {
            analogDown = false;
            ignoreAnalog = true;
        }

        /// <summary>Forgets a pull, because its release can have gone to another window.</summary>
        public void Reset()
        {
            keyDown = false;
            LoseAnalog();
        }
    }
}
