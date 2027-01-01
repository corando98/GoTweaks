using System;

namespace XboxGamingBarHelper.AutoTDP
{
    /// <summary>
    /// RTSS keeps the last FPS of a game that stopped drawing. AutoTDP took that for a steady
    /// frame rate and went on lowering the wattage, for example on a loading screen.
    /// </summary>
    internal sealed class FrameClock
    {
        internal const int StaleSeconds = 3;

        private int process;
        private TimeSpan lastFrame;
        private DateTime unchangedSince;

        /// <param name="nowMinusLastFrame">
        /// The current time minus RTSS's InstantaneousTimeEnd. It is no age: the library adds the
        /// tick count where it should subtract it, so this difference stands for the tick of the
        /// last frame. Measured: constant within milliseconds while a game is paused, and about a
        /// second more every second while it draws.
        /// </param>
        internal bool IsStale(int processId, TimeSpan nowMinusLastFrame, DateTime now)
        {
            if (processId != process || Math.Abs((nowMinusLastFrame - lastFrame).TotalMilliseconds) > 250)
            {
                process = processId;
                lastFrame = nowMinusLastFrame;
                unchangedSince = now;
            }
            return (now - unchangedSince).TotalSeconds >= StaleSeconds;
        }
    }
}
