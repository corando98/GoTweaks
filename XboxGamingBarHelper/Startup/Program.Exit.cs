using NLog;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using XboxGamingBarHelper.ControllerEmulation.Viiper;
using XboxGamingBarHelper.Devices.Libraries.Legion;

namespace XboxGamingBarHelper
{
    internal partial class Program
    {
        // Cleanup normally takes well under a second. Restarting hidden controllers or
        // detaching virtual ones can hang, and then nobody may be left without a helper.
        private const int ExitDeadlineMs = 10000;
        private const int CleanupDeadlineMs = 4000;
        private static int exitDeadlineStarted;
        private static int exitCleanupStarted;
        private static readonly ManualResetEvent exitCleanupDone = new ManualResetEvent(false);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        /// <summary>
        /// Cleans up and ends this process, always within <see cref="ExitDeadlineMs"/>.
        /// Environment.Exit can hang after the cleanup (finalizers, native DLL unload),
        /// which kept the next helper from starting. Does not return.
        /// </summary>
        internal static void ExitNow(string reason)
        {
            _isShuttingDown = true;
            StartExitDeadline();
            CleanUpForExit(reason);
            TerminateProcess(GetCurrentProcess(), 0);
        }

        /// <summary>
        /// From now on this process ends by the deadline, whatever else hangs. If the
        /// requester is stuck (a full pipe, a blocked main loop), cleanup starts without it.
        /// </summary>
        internal static void StartExitDeadline()
        {
            if (Interlocked.Exchange(ref exitDeadlineStarted, 1) != 0) return;
            ViiperService.Closing = true;
            new Thread(() =>
            {
                Thread.Sleep(CleanupDeadlineMs);
                new Thread(() => ExitNow("deadline")) { IsBackground = true }.Start();
                Thread.Sleep(ExitDeadlineMs - CleanupDeadlineMs);
                TerminateProcess(GetCurrentProcess(), 0);
            }) { IsBackground = true, Name = "ExitDeadline" }.Start();
        }

        /// <summary>
        /// Gives the hardware back. Runs once; a second caller waits for the first.
        ///   1. EC fan override: 0xC6C8 keeps the last RPM we wrote until reboot, so it
        ///      goes first, before anything that can block.
        ///   2. Profile writes still waiting for their 250 ms debounce.
        ///   3. The firmware's own fan curve (WMI, can be slow).
        ///   4. HidHide: its block list survives us and would leave the user without a
        ///      controller. The next start applies the right state again.
        ///   5. The virtual controllers and the tray icon.
        /// </summary>
        private static void CleanUpForExit(string reason)
        {
            if (Interlocked.Exchange(ref exitCleanupStarted, 1) != 0)
            {
                exitCleanupDone.WaitOne(ExitDeadlineMs);
                return;
            }

            try
            {
                bool released = false;
                ExitStep("fan release", () => released = LegionGo2EcAccess.ReleaseFanForExit());
                ViiperService.Closing = true;
                ExitStep("controller reporting", () => attachedControllerAutoOff?.Dispose());
                ExitStep("profile save", Shared.Data.GameProfile.FlushAllPendingWrites);
                ExitStep("log", () => Logger.Warn($"Exiting ({reason}): fan override {(released ? "released" : "not in use")}, profiles saved"));
                ExitStep("fan curve", () => legionManager?.RestoreFirmwareCurveForExit());
                ExitStep("HidHide", () => controllerEmulationManager?.SuppressionManager?.Disable());
                ExitStep("VIIPER", () => viiperEmulationManager?.Dispose());
                ExitStep("tray icon", DisposeTrayIndicator);
                ExitStep("log", () => Logger.Info("Exit cleanup finished"));
                ExitStep("last messages", () => pipeServer?.WaitUntilSent(500));
                ExitStep("log flush", () => LogManager.Flush(TimeSpan.FromMilliseconds(500)));
            }
            finally { exitCleanupDone.Set(); }
        }

        private static void ExitStep(string name, Action step)
        {
            try { step(); }
            catch (Exception ex)
            {
                try { Logger.Warn($"Exit cleanup, {name} failed: {ex.Message}"); } catch { }
            }
        }
    }
}
