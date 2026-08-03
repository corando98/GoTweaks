using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace XboxGamingBar
{
    public sealed partial class GamingWidget
    {
        // --- Setup tab: first-run tool status + install actions ---
        //
        // Aggregates the tool checks the helper already performs (usbip-win2 for
        // VIIPER emulation, HidHide, RTSS, PawnIO) into one guided page. The tab
        // itself only appears while something is missing: UpdateSetupTabStatus
        // drives the tab-settings device-availability layer, so a fully-installed
        // system never sees it and it auto-hides right after the last install
        // completes. ViGEm is deliberately absent — VIIPER/usbip replaced it.

        private static readonly SolidColorBrush SetupOkBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 96, 192, 96));
        private static readonly SolidColorBrush SetupMissingBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 200, 160, 64));

        // "Show Setup tab" override (System → Customization): keeps the tab visible
        // even when every tool is installed — the auto-hide otherwise makes the tab
        // unreachable on a completed system. Persisted in LocalSettings.
        private bool setupTabForced;

        // Done-button dismissal: hides the tab regardless of every other show
        // condition (tools missing, forced toggle, first-run session). Cleared when
        // the user flips "Show Setup tab" back on. Persisted in LocalSettings.
        private bool setupTabDismissed;

        private void SetupDone_Click(object sender, RoutedEventArgs e)
        {
            setupTabDismissed = true;
            setupTabFirstRunSession = false;
            try
            {
                var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
                values["SetupTabDismissed"] = true;
                values["SetupTabShownOnce"] = true; // Done also consumes the first-run show
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to persist Setup dismissal: {ex.Message}");
            }

            // Turn the Customization toggle off so the UI never claims the tab is
            // forced-on while it's dismissed; its Toggled handler re-runs
            // UpdateSetupTabStatus and persists the flag.
            if (ShowSetupTabToggle != null && ShowSetupTabToggle.IsOn)
            {
                ShowSetupTabToggle.IsOn = false;
            }
            else
            {
                UpdateSetupTabStatus();
            }
            Logger.Info("Setup tab dismissed via Done button");
        }

        // One-time show after install/update: most users updating never see the tab
        // (their tools are complete, so it auto-hides). On the first widget open
        // after this version lands, the tab is shown and selected ONCE — welcome
        // note, detected device, quick personalization — then normal auto-hide
        // rules resume. Armed in LoadTabSettings from the absence of the flag.
        private bool setupTabShowOnceArmed;
        private bool setupTabFirstRunSession;

        /// <summary>
        /// Returns true when it performed the one-time show (caller then skips the
        /// default-tab-on-open override for this open).
        /// </summary>
        private bool ApplySetupTabFirstRun()
        {
            if (!setupTabShowOnceArmed) return false;
            setupTabShowOnceArmed = false;
            try
            {
                Windows.Storage.ApplicationData.Current.LocalSettings.Values["SetupTabShownOnce"] = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to persist SetupTabShownOnce: {ex.Message}");
            }

            setupTabFirstRunSession = true; // keeps availability through this session
            SetNavTabDeviceAvailability("Setup", true);
            SyncSetupMirrors();

            var pill = GetNavPillByTag("Setup");
            if (pill != null && pill.Visibility == Visibility.Visible && pill.IsChecked != true)
            {
                ArmUserNavIntent("Setup");
                pill.IsChecked = true;
            }
            Logger.Info("Setup tab first-run show: presented once after install/update");
            return true;
        }

        // --- Personalize card mirrors. The Setup-tab controls proxy to the canonical
        // Customization controls so persistence/apply logic stays in one place; the
        // guard stops the echo when SyncSetupMirrors copies values back. ---
        private bool isSyncingSetupMirrors;

        private void SyncSetupMirrors()
        {
            isSyncingSetupMirrors = true;
            try
            {
                if (SetupThemeComboBox != null && ThemeComboBox != null)
                    SetupThemeComboBox.SelectedIndex = ThemeComboBox.SelectedIndex;
                if (SetupNavBarIconsToggle != null && NavBarIconsToggle != null)
                    SetupNavBarIconsToggle.IsOn = NavBarIconsToggle.IsOn;
                if (SetupUpdateOnStartToggle != null && GoTweaksUpdateOnStartCheckbox != null)
                    SetupUpdateOnStartToggle.IsOn = GoTweaksUpdateOnStartCheckbox.IsOn;
                if (SetupQuickColumnsComboBox != null)
                    SetupQuickColumnsComboBox.SelectedIndex = Math.Max(0, Math.Min(2, qsColumnCount - 3));
            }
            catch (Exception ex)
            {
                Logger.Debug($"SyncSetupMirrors failed: {ex.Message}");
            }
            finally
            {
                isSyncingSetupMirrors = false;
            }
        }

        private void SetupThemeComboBox_SelectionChanged(object sender, Windows.UI.Xaml.Controls.SelectionChangedEventArgs e)
        {
            if (isSyncingSetupMirrors || ThemeComboBox == null || SetupThemeComboBox == null) return;
            if (ThemeComboBox.SelectedIndex != SetupThemeComboBox.SelectedIndex)
                ThemeComboBox.SelectedIndex = SetupThemeComboBox.SelectedIndex;
        }

        private void SetupNavBarIconsToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (isSyncingSetupMirrors || NavBarIconsToggle == null || SetupNavBarIconsToggle == null) return;
            if (NavBarIconsToggle.IsOn != SetupNavBarIconsToggle.IsOn)
                NavBarIconsToggle.IsOn = SetupNavBarIconsToggle.IsOn;
        }

        private void SetupUpdateOnStartToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (isSyncingSetupMirrors || GoTweaksUpdateOnStartCheckbox == null || SetupUpdateOnStartToggle == null) return;
            if (GoTweaksUpdateOnStartCheckbox.IsOn != SetupUpdateOnStartToggle.IsOn)
                GoTweaksUpdateOnStartCheckbox.IsOn = SetupUpdateOnStartToggle.IsOn;
        }

        private void SetupQuickColumnsComboBox_SelectionChanged(object sender, Windows.UI.Xaml.Controls.SelectionChangedEventArgs e)
        {
            if (isSyncingSetupMirrors || SetupQuickColumnsComboBox == null) return;
            int columns = 3 + Math.Max(0, Math.Min(2, SetupQuickColumnsComboBox.SelectedIndex));
            SetQuickColumnCount(columns);
        }

        private void UpdateSetupDeviceText()
        {
            if (SetupDeviceText == null) return;
            string name = deviceDisplayName?.Value;
            if (string.IsNullOrEmpty(name)) name = gpdDeviceName?.Value;
            SetupDeviceText.Text = string.IsNullOrEmpty(name)
                ? (App.IsConnected ? "Generic handheld" : "Waiting for helper...")
                : name;

            // Go S card's hardware line: firmware/MCU/sensor identity the unibody
            // reports, shown under its device image (the detachable-halves card is
            // hidden there, so this is the only place it surfaces).
            if (GoSDeviceInfoText != null)
            {
                string info = goSDeviceInfo?.Value;
                GoSDeviceInfoText.Text = string.IsNullOrEmpty(info)
                    ? (App.IsConnected ? "Reading device info..." : "Waiting for helper...")
                    : info;
            }
        }

        private void ShowSetupTabToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (isLoadingTabPrefs) return;
            setupTabForced = ShowSetupTabToggle?.IsOn == true;
            try
            {
                var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
                values["SetupTabForced"] = setupTabForced;
                if (setupTabForced && setupTabDismissed)
                {
                    // Re-enabling the toggle is an explicit request — it overrides a
                    // previous Done dismissal.
                    setupTabDismissed = false;
                    values["SetupTabDismissed"] = false;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to persist SetupTabForced: {ex.Message}");
            }
            UpdateSetupTabStatus();
        }

        /// <summary>
        /// Refreshes all Setup rows from current property values and shows/hides the
        /// Setup tab. Wired to PropertyChanged of the four *Installed properties, so
        /// it re-runs on initial sync and whenever the helper reports an install
        /// finished. Safe to call from any thread.
        /// </summary>
        private void UpdateSetupTabStatus()
        {
            TryRunOnDispatcher(() =>
            {
                try
                {
                    bool usbipOk = usbipInstalled?.Value == true;
                    bool hidHideOk = hidHideInstalled?.Value == true;
                    bool rtssOk = rtssInstalled?.Value == true;
                    bool pawnIOOk = pawnIOInstalled?.Value == true;

                    UpdateSetupRow(SetupStatusUsbip, SetupInstallUsbipButton, usbipOk);
                    UpdateSetupRow(SetupStatusHidHide, SetupInstallHidHideButton, hidHideOk);
                    UpdateSetupRow(SetupStatusRtss, SetupInstallRtssButton, rtssOk);
                    UpdateSetupRow(SetupStatusPawnIO, SetupInstallPawnIOButton, pawnIOOk);

                    UpdateSetupDeviceText();
                    SyncSetupMirrors();

                    bool complete = usbipOk && hidHideOk && rtssOk && pawnIOOk;
                    bool available = (!complete || setupTabForced || setupTabFirstRunSession) && !setupTabDismissed;
                    SetNavTabDeviceAvailability("Setup", available);
                }
                catch (Exception ex)
                {
                    Logger.Error($"UpdateSetupTabStatus failed: {ex.Message}");
                }
            }, "UpdateSetupTabStatus");
        }

        private void UpdateSetupRow(Windows.UI.Xaml.Controls.TextBlock status, Windows.UI.Xaml.Controls.Button action, bool installed)
        {
            if (status != null)
            {
                status.Text = installed ? "Installed" : "Not installed";
                status.Foreground = installed ? SetupOkBrush : SetupMissingBrush;
            }
            if (action != null)
            {
                action.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void SetupInstallUsbip_Click(object sender, RoutedEventArgs e)
        {
            if (SetupStatusUsbip != null) SetupStatusUsbip.Text = "Installing...";
            installUsbip?.TriggerInstall();
        }

        private void SetupInstallHidHide_Click(object sender, RoutedEventArgs e)
        {
            if (SetupStatusHidHide != null) SetupStatusHidHide.Text = "Installing...";
            installHidHide?.TriggerInstall();
        }

        private void SetupInstallPawnIO_Click(object sender, RoutedEventArgs e)
        {
            if (SetupStatusPawnIO != null) SetupStatusPawnIO.Text = "Installing...";
            installPawnIO?.TriggerInstall();
        }

        private async void SetupDownloadRtss_Click(object sender, RoutedEventArgs e)
        {
            // No silent-install path for RTSS (Guru3D installer only) — open the
            // official download page in the default browser.
            try
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri("https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/"));
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to launch RTSS download page: {ex.Message}");
            }
        }
    }
}
