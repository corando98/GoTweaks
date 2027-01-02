using Microsoft.Win32;
using NLog;
using System;
using System.ComponentModel;
using System.Threading;
using Windows.Gaming.Input;
using XboxGamingBarHelper.ControllerEmulation.Viiper;
using XboxGamingBarHelper.Labs;
using XboxGamingBarHelper.Settings;
using XboxGamingBarHelper.Windows;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    internal sealed class AttachedControllerAutoOff : IDisposable
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly SettingsManager settings;
        private readonly LegionButtonMonitor monitor;
        private readonly LegionOsReportingDisabledProperty reporting;
        private readonly ViiperEmulationManager viiper;
        private readonly Timer timer;
        private readonly object gate = new object();
        private bool active;
        private volatile bool lastAttached;
        private bool suspended;
        private bool restoreOnWake;
        private bool disposed;
        private int revision;

        internal AttachedControllerAutoOff(SettingsManager settings, LegionButtonMonitor monitor,
            LegionOsReportingDisabledProperty reporting, ViiperEmulationManager viiper)
        {
            this.settings = settings;
            this.monitor = monitor;
            this.reporting = reporting;
            this.viiper = viiper;
            reporting.RecoverAutoOff();
            monitor.LatestBatteryReport = null;
            timer = new Timer(Evaluate, null, Timeout.Infinite, Timeout.Infinite);
            settings.LegionAutoOffWhenDocked.PropertyChanged += OptionChanged;
            settings.LegionAutoOffWhenUndocked.PropertyChanged += OptionChanged;
            monitor.BatteryUpdated += BatteryChanged;
            try { SystemEvents.DisplaySettingsChanged += DisplayChanged; }
            catch (Exception ex) { Logger.Warn($"Display notifications unavailable: {ex.Message}"); }
            try
            {
                RawGameController.RawGameControllerAdded += PadChanged;
                RawGameController.RawGameControllerRemoved += PadChanged;
            }
            catch (Exception ex) { Logger.Warn($"Gamepad notifications unavailable: {ex.Message}"); }
            Schedule();
        }

        private void BatteryChanged(object sender, LegionButtonBatteryEventArgs report)
        {
            bool attached = AutoOffRules.AttachedOnly(report.LeftDocked, report.LeftConnected,
                report.RightDocked, report.RightConnected);
            if (attached == lastAttached && !reporting.RestorePending) return;
            lastAttached = attached;
            Schedule();
        }

        private void PadChanged(object sender, RawGameController pad) => Schedule();
        private void DisplayChanged(object sender, EventArgs e) => Schedule();
        private void OptionChanged(object sender, PropertyChangedEventArgs e) => Schedule();

        private void Schedule()
        {
            Interlocked.Increment(ref revision);
            try { timer.Change(150, Timeout.Infinite); }
            catch (ObjectDisposedException) { }
        }

        private void Evaluate(object state)
        {
            lock (gate)
            {
                if (disposed || suspended) return;
                int snapshot = Volatile.Read(ref revision);
                bool docked = settings.LegionAutoOffWhenDocked.Value;
                bool undocked = settings.LegionAutoOffWhenUndocked.Value;
                bool hide = false;
                try
                {
                    var report = monitor.LatestBatteryReport;
                    // HidHide can briefly re-enumerate the receiver. Never engage
                    // without a live report, or restart emulation on our own USB cycle.
                    bool attached = report == null ? active : AutoOffRules.AttachedOnly(
                        report.LeftDocked, report.LeftConnected, report.RightDocked, report.RightConnected);
                    if ((docked || undocked) && attached)
                    {
                        bool? display = User32.IsExternalDisplayActive();
                        hide = AutoOffRules.ShouldHide(docked, undocked, display, attached, ExternalGamepad.IsConnected());
                    }
                }
                catch (Exception ex) { Logger.Warn($"Auto-off detection failed: {ex.Message}"); }

                // A newer event during enumeration owns the next decision.
                if (Volatile.Read(ref revision) != snapshot) return;
                if (hide && !active && monitor.LatestBatteryReport == null) hide = false;
                try
                {
                    if (hide && !active)
                    {
                        if (reporting.SetAutoOff(true))
                        {
                            active = true;
                            viiper.SetLegionAutoOff(true);
                        }
                        else Release();
                    }
                    else if (!hide) Release();
                }
                catch (Exception ex) { Logger.Warn($"Auto-off change failed: {ex.Message}"); }

                // One slow fallback for missed device notifications, none when disabled.
                if (docked || undocked || reporting.RestorePending)
                {
                    timer.Change(60000, Timeout.Infinite);
                    if (Volatile.Read(ref revision) != snapshot) Schedule();
                }
            }
        }

        private void Release()
        {
            try { reporting.SetAutoOff(false); }
            finally
            {
                if (active)
                {
                    active = false;
                    viiper.SetLegionAutoOff(false);
                }
            }
        }

        internal void SetSuspended(bool sleeping)
        {
            lock (gate)
            {
                if (disposed) return;
                suspended = sleeping;
                lastAttached = false;
                monitor.LatestBatteryReport = null;
                if (sleeping) restoreOnWake |= active || reporting.RestorePending;
                Release();
                if (!sleeping)
                {
                    if (restoreOnWake) reporting.SetAutoOff(false, force: true);
                    restoreOnWake = false;
                    Schedule();
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                timer.Dispose();
                Release();
                settings.LegionAutoOffWhenDocked.PropertyChanged -= OptionChanged;
                settings.LegionAutoOffWhenUndocked.PropertyChanged -= OptionChanged;
                monitor.BatteryUpdated -= BatteryChanged;
                SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                RawGameController.RawGameControllerAdded -= PadChanged;
                RawGameController.RawGameControllerRemoved -= PadChanged;
            }
        }
    }
}
