using Microsoft.Gaming.XboxGameBar;
using Microsoft.Gaming.XboxGameBar.Input;
using Microsoft.UI.Xaml.Controls;
using NLog;
using Shared.Data;
using Shared.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Data.Json;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;
using Windows.System.Power;
using Windows.Storage;
using Windows.System;
using Windows.UI.Xaml.Input;
using System.Runtime.InteropServices;
using Windows.UI;
using XboxGamingBar.Data;
using XboxGamingBar.Event;
using XboxGamingBar.IPC;
using XboxGamingBar.QuickSettings;
using Shared.Enums;

namespace XboxGamingBar
{
    public sealed partial class GamingWidget
    {
        private void DebugExpandButton_Click(object sender, RoutedEventArgs e)
        {
            isDebugExpanded = !isDebugExpanded;

            if (DebugContent != null)
            {
                DebugContent.Visibility = isDebugExpanded ? Visibility.Visible : Visibility.Collapsed;
            }

            if (DebugExpandIcon != null)
            {
                DebugExpandIcon.Glyph = isDebugExpanded ? "\uE70E" : "\uE70D";
            }
        }

        private readonly UISettings themeSettings = new UISettings();
        private readonly AccessibilitySettings accessibilitySettings = new AccessibilitySettings();
        private readonly Dictionary<string, Color> normalBrushColors = new Dictionary<string, Color>();
        private bool isThemeInitialized = false;

        private async void ThemeSettings_ColorValuesChanged(object sender, object args)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (!isUnloading)
                    ApplyTheme(currentThemeName);
            });
        }

        private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!isThemeInitialized) return; // Don't save until initial load completes

            if (ThemeComboBox?.SelectedItem is ComboBoxItem item)
            {
                string themeName = item.Content?.ToString() ?? "Default";
                ApplyTheme(themeName);
                SaveThemeSetting(themeName);
            }
        }

        private void ApplyTheme(string themeName)
        {
            if (!WidgetThemes.TryGetValue(themeName, out var theme))
            {
                Logger.Warn($"Theme '{themeName}' not found, using Default");
                theme = WidgetThemes["Default"];
                themeName = "Default";
            }

            currentThemeName = themeName;
            Logger.Info($"Applying theme: {themeName}");

            // Every element that uses a role shares that role's brush object, so recolouring
            // the object updates the whole widget, including pages not opened yet.
            try
            {
                if (accessibilitySettings.HighContrast)
                {
                    ApplyHighContrast();
                    return;
                }

                // Restore static XAML colours before applying the latest theme and accent.
                foreach (var pair in normalBrushColors)
                    SetBrushColor(pair.Key, pair.Value);
                normalBrushColors.Clear();

                var white = Windows.UI.Colors.White;
                var black = Windows.UI.Colors.Black;
                var accent = theme.AccentColor
                    ?? themeSettings.GetColorValue(UIColorType.AccentLight2);

                SetBrushColor("PageBackgroundBrush", theme.PageBackground);
                SetBrushColor("CardBackgroundBrush", theme.CardBackground);
                SetBrushColor("InsetBackgroundBrush", theme.InsetBackground);
                SetBrushColor("TextPrimaryBrush", theme.TextPrimary);
                SetBrushColor("TextSecondaryBrush", theme.TextSecondary);
                SetBrushColor("SystemAccentBrush", accent);
                SetBrushColor("AccentSubtleBrush", accent);
                SetBrushColor("ButtonBackground", theme.ButtonBackground);
                SetBrushColor("ButtonBackgroundPointerOver", Mix(theme.ButtonBackground, white, 0.05));
                SetBrushColor("ButtonBackgroundPressed", Mix(theme.ButtonBackground, black, 0.15));
                SetBrushColor("ButtonBackgroundDisabled", Mix(theme.ButtonBackground, theme.PageBackground, 0.7));
                SetBrushColor("TileOffBackground", theme.CardBackground);
                SetBrushColor("TileOnBackground", Mix(theme.CardBackground, accent, 0.16));
            }
            catch (Exception ex)
            {
                Logger.Error($"Error applying theme '{themeName}': {ex.Message}");
            }
        }

        private void ApplyHighContrast()
        {
            // Keep the original colours across repeated system palette changes.
            void SetColors(Color color, params string[] keys)
            {
                foreach (var key in keys)
                {
                    if (!normalBrushColors.ContainsKey(key))
                        normalBrushColors.Add(key, ThemeBrush(key).Color);
                    SetBrushColor(key, color);
                }
            }

            // Tile overlays sit above the border. Leave the stroke visible.
            SetColors(Colors.Transparent, "TileHoverBrush", "TilePressedBrush", "AccentSubtleBrush");

            // Tiles and callouts contain their own window-text labels, even when selected.
            SetColors(themeSettings.UIElementColor(UIElementType.Window), "PageBackgroundBrush", "CardBackgroundBrush", "InsetBackgroundBrush",
                "TileOffBackground", "TileOnBackground",
                "ExpanderHoverBrush", "ExpanderPressedBrush", "SuccessSubtleBrush",
                "WarningSubtleBrush", "DangerSubtleBrush", "InfoSubtleBrush",
                "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed");
            SetColors(themeSettings.UIElementColor(UIElementType.WindowText), "TextPrimaryBrush", "TextSecondaryBrush", "CardBorderBrush",
                "DividerBrush", "SuccessBrush", "WarningBrush", "DangerBrush", "InfoBrush");
            SetColors(themeSettings.UIElementColor(UIElementType.Highlight), "FocusStrokeBrush", "CardFocusBorderBrush", "FocusBackgroundBrush",
                "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ComboBoxBorderBrushPointerOver",
                "ComboBoxBorderBrushPressed");
            SetColors(themeSettings.UIElementColor(UIElementType.HighlightText), "TextOnLightBrush", "ButtonBorderBrushPointerOver",
                "ButtonBorderBrushPressed");
            SetColors(themeSettings.UIElementColor(UIElementType.ButtonFace), "ButtonBackground", "ButtonBackgroundDisabled");
            SetColors(themeSettings.UIElementColor(UIElementType.ButtonText), "ButtonBorderBrush");
            SetColors(themeSettings.UIElementColor(UIElementType.GrayText), "TextDisabledBrush", "ButtonBorderBrushDisabled");
            SetColors(themeSettings.UIElementColor(UIElementType.Hotlight), "SystemAccentBrush");
        }

        /// <summary>
        /// Shared brush for a colour role in Styles/DesignSystem.xaml. Use this instead of
        /// creating a brush, so the element follows the theme.
        /// </summary>
        private SolidColorBrush ThemeBrush(string key) => (SolidColorBrush)Resources[key];

        /// <summary>Shared style from Styles/DesignSystem.xaml.</summary>
        private Style ThemeStyle(string key) => (Style)Resources[key];

        private void SetBrushColor(string key, Windows.UI.Color color)
        {
            var brush = ThemeBrush(key);
            if (brush.Color != color) brush.Color = color;
        }

        private static Windows.UI.Color Mix(Windows.UI.Color from, Windows.UI.Color to, double amount)
        {
            byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
            return Windows.UI.Color.FromArgb(255, Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
        }

        private async Task ApplyThemeOnLoadAsync(string themeName)
        {
            // Wait for UI to fully initialize
            await Task.Delay(100);

            try
            {
                // Set ComboBox selection (isThemeInitialized is still false, so this won't trigger save)
                if (ThemeComboBox != null)
                {
                    for (int i = 0; i < ThemeComboBox.Items.Count; i++)
                    {
                        if (ThemeComboBox.Items[i] is ComboBoxItem item && item.Content?.ToString() == themeName)
                        {
                            ThemeComboBox.SelectedIndex = i;
                            break;
                        }
                    }
                }

                ApplyTheme(themeName);
            }
            finally
            {
                // Now allow saves on future changes
                isThemeInitialized = true;
            }
        }

        private void SaveThemeSetting(string themeName)
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values["WidgetTheme"] = themeName;
                Logger.Info($"Theme setting saved: {themeName}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to save theme setting: {ex.Message}");
            }
        }

        private void LoadThemeSetting()
        {
            try
            {
                var settings = ApplicationData.Current.LocalSettings;

                // One-time migration (v0.3.2761): Win11 became the default theme and is
                // the most polished variant — switch EVERY existing install to it ONCE on
                // the first launch after updating. The flag makes it once-only: anyone who
                // picks a different theme afterwards keeps their choice forever (the
                // migration never re-runs). Fresh installs land here too and simply get
                // Win11 as their starting theme.
                if (!settings.Values.ContainsKey("Win11ThemeMigrationDone"))
                {
                    settings.Values["Win11ThemeMigrationDone"] = true;
                    var previous = settings.Values.TryGetValue("WidgetTheme", out var prev) && prev is string p ? p : "(none)";
                    settings.Values["WidgetTheme"] = "Win11";
                    currentThemeName = "Win11";
                    Logger.Info($"One-time theme migration: forcing Win11 (previous saved theme: {previous})");
                    _ = ApplyThemeOnLoadAsync("Win11");
                    return;
                }

                if (settings.Values.TryGetValue("WidgetTheme", out var saved) && saved is string themeName)
                {
                    currentThemeName = themeName;
                    Logger.Info($"Theme loaded from settings: {themeName}");

                    // Defer visual updates until UI is fully ready
                    _ = ApplyThemeOnLoadAsync(themeName);
                }
                else
                {
                    // No saved theme = fresh install. Win11 is the default theme (it
                    // follows the system accent and is the most polished variant);
                    // ApplyThemeOnLoadAsync also syncs the combo selection and flips
                    // isThemeInitialized when done so the user's later choice saves.
                    currentThemeName = "Win11";
                    Logger.Info("No saved theme - defaulting to Win11");
                    _ = ApplyThemeOnLoadAsync("Win11");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to load theme setting: {ex.Message}");
                isThemeInitialized = true; // Allow saves even on error
            }
        }

        private bool isAboutExpanded = false;

        private void AboutExpandButton_Click(object sender, RoutedEventArgs e)
        {
            isAboutExpanded = !isAboutExpanded;

            if (AboutContent != null)
            {
                AboutContent.Visibility = isAboutExpanded ? Visibility.Visible : Visibility.Collapsed;
            }

            if (AboutExpandIcon != null)
            {
                AboutExpandIcon.Glyph = isAboutExpanded ? "\uE70E" : "\uE70D";
            }

            // Update version text dynamically
            if (isAboutExpanded && AboutVersionText != null)
            {
                try
                {
                    var version = Windows.ApplicationModel.Package.Current.Id.Version;
                    // Releases are X.Y.Z.0; only test builds have a last number worth showing.
                    AboutVersionText.Text = $"{version.Major}.{version.Minor}.{version.Build}"
                        + (version.Revision > 0 ? $".{version.Revision} (test build)" : "");
                }
                catch
                {
                    // Keep default version text
                }
            }
        }

        private async void DonateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Send message to helper to launch URL (Game Bar blocks direct URL launching)
                if (App.IsConnected)
                {
                    var message = new Windows.Foundation.Collections.ValueSet();
                    message.Add("LaunchUrl", "https://paypal.me/corando98");
                    await App.SendMessageAsync(message);
                    Logger.Info("Sent LaunchUrl request to helper");
                }
                else
                {
                    Logger.Warn("Cannot launch donate URL - no connection to helper");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to send donate link request: {ex.Message}");
            }
        }

        private async void RestartHelperButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                RestartHelperButton.IsEnabled = false;
                RestartHelperButton.Content = "Restarting...";

                // Send exit command to helper via IPC
                if (App.IsConnected)
                {
                    var message = new Windows.Foundation.Collections.ValueSet();
                    message.Add("ExitHelper", true);

                    Logger.Info("Sending ExitHelper command to helper");
                    var response = await App.SendMessageAsync(message);

                    if (response != null)
                    {
                        Logger.Info("Helper acknowledged exit command");
                    }

                    // Disconnect the pipe so we can detect when helper is truly gone
                    App.PipeClient?.Disconnect();
                }

                // Wait for helper to exit and release mutex
                // Helper waits 3 seconds before force-killing, so we wait 4 seconds to be safe
                Logger.Info("Waiting for helper to exit...");
                await Task.Delay(4000);

                // Verify helper has disconnected
                if (App.IsConnected)
                {
                    Logger.Warn("Helper still connected after exit command - forcing disconnect");
                    App.PipeClient?.Disconnect();
                    await Task.Delay(1000);
                }

                // Launch new helper instance through the guarded path so it shares the
                // isLaunchingHelper / alive-check guards with the pipe-disconnect relaunch and
                // can't spawn a second helper racing this one (issue #81). forceLaunch: we just
                // killed the helper and waited, so the alive-check should pass — force ensures we
                // launch even if a stale heartbeat lingers.
                Logger.Info("Launching new helper instance (guarded)");
                await LaunchHelperWithGuardsAsync("Restart Helper button", forceLaunch: true);

                await Task.Delay(1500);
                RestartHelperButton.Content = "Restart Helper";
                RestartHelperButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to restart helper: {ex.Message}");
                RestartHelperButton.Content = "Restart Helper";
                RestartHelperButton.IsEnabled = true;
            }
        }

        private async void ExportLogsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ExportLogsButton.IsEnabled = false;
                ExportLogsButton.Content = "Exporting...";

                // Send export logs command to helper via IPC
                if (App.IsConnected)
                {
                    var message = new Windows.Foundation.Collections.ValueSet();
                    message.Add("ExportLogs", true);

                    Logger.Info("Sending ExportLogs command to helper");
                    var response = await App.SendMessageAsync(message);

                    if (response != null)
                    {
                        bool success = false;
                        if (response.TryGetValue("Success", out object successObj) && successObj is bool successVal)
                            success = successVal;

                        if (success)
                        {
                            var path = response.TryGetValue("Path", out object pathObj) ? pathObj as string : "Desktop";
                            Logger.Info($"Logs exported successfully to: {path}");
                            ExportLogsButton.Content = "Exported!";
                        }
                        else
                        {
                            var error = response.TryGetValue("Error", out object errorObj) ? errorObj as string : "Unknown error";
                            Logger.Error($"Export logs failed: {error}");
                            ExportLogsButton.Content = "Export Failed";
                        }
                    }
                    else
                    {
                        Logger.Error("Export logs request failed - no response");
                        ExportLogsButton.Content = "Export Failed";
                    }
                }
                else
                {
                    Logger.Error("Cannot export logs - no connection to helper");
                    ExportLogsButton.Content = "No Helper";
                }

                await Task.Delay(2000);
                ExportLogsButton.Content = "Export Logs";
                ExportLogsButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to export logs: {ex.Message}");
                ExportLogsButton.Content = "Export Failed";
                await Task.Delay(2000);
                ExportLogsButton.Content = "Export Logs";
                ExportLogsButton.IsEnabled = true;
            }
        }

        private async void KillGoTweaksButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("Kill GoTweaks requested by user");

                // Send exit command to helper using all available methods
                bool exitSent = false;

                // Try via Named Pipe
                if (App.PipeClient?.IsConnected == true)
                {
                    var message = new Windows.Foundation.Collections.ValueSet();
                    message.Add("ExitHelper", true);
                    Logger.Info("Sending ExitHelper via Named Pipe");
                    await App.SendMessageAsync(message);
                    exitSent = true;
                }
                // Not connected - try temporary pipe connection
                else
                {
                    Logger.Info("Not connected - attempting temporary pipe connection for ExitHelper");
                    try
                    {
                        using (var tempPipe = new System.IO.Pipes.NamedPipeClientStream(".", "GoTweaksHelper", System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.Asynchronous))
                        {
                            var connectTask = tempPipe.ConnectAsync(2000);
                            if (await Task.WhenAny(connectTask, Task.Delay(2500)) == connectTask)
                            {
                                using (var writer = new System.IO.StreamWriter(tempPipe, System.Text.Encoding.UTF8, 4096, leaveOpen: true))
                                {
                                    writer.AutoFlush = true;
                                    await writer.WriteLineAsync("{\"RequestId\":0,\"ExitHelper\":true}");
                                }
                                Logger.Info("Sent ExitHelper via temporary pipe connection");
                                exitSent = true;
                            }
                        }
                    }
                    catch (Exception pipeEx)
                    {
                        Logger.Warn($"Temporary pipe connection failed: {pipeEx.Message}");
                    }
                }

                if (exitSent)
                {
                    // Give helper time to exit (helper waits 3 seconds before force-killing)
                    Logger.Info("Waiting for helper to exit...");
                    await Task.Delay(4000);
                }
                else
                {
                    Logger.Warn("Could not send ExitHelper - helper may still be running");
                }

                // Exit the widget application
                Application.Current.Exit();
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to kill GoTweaks: {ex.Message}");
                // Still try to exit even if helper communication failed
                Application.Current.Exit();
            }
        }

        /// <summary>
        /// Compares two version strings (e.g., "v0.3.902" vs "v0.3.1001.0").
        /// Returns true if latestVersion is newer than currentVersion.
        /// </summary>
        private bool IsNewerVersion(string latestVersion, string currentVersion)
        {
            // Strip 'v' prefix if present
            var latest = latestVersion.TrimStart('v', 'V');
            var current = currentVersion.TrimStart('v', 'V');

            // Split into parts
            var latestParts = latest.Split('.');
            var currentParts = current.Split('.');

            // Compare each part numerically
            int maxLength = Math.Max(latestParts.Length, currentParts.Length);
            for (int i = 0; i < maxLength; i++)
            {
                int latestNum = 0;
                int currentNum = 0;

                if (i < latestParts.Length && int.TryParse(latestParts[i], out int lp))
                    latestNum = lp;
                if (i < currentParts.Length && int.TryParse(currentParts[i], out int cp))
                    currentNum = cp;

                if (latestNum > currentNum)
                    return true;
                if (latestNum < currentNum)
                    return false;
            }

            return false; // Versions are equal
        }

        private async void CheckForUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                CheckForUpdateButton.IsEnabled = false;
                CheckForUpdateButton.Content = "Checking...";
                UpdateStatusText.Visibility = Visibility.Visible;
                UpdateStatusText.Text = "Checking for updates...";
                UpdateButton.Visibility = Visibility.Collapsed;
                _pendingUpdateZipUrl = null;
                _pendingUpdateVersion = null;

                using (var httpClient = new HttpClient())
                {
                    httpClient.DefaultRequestHeaders.Add("User-Agent", "GoTweaks-UpdateChecker");
                    var response = await httpClient.GetStringAsync("https://api.github.com/repos/corando98/GoTweaks/releases/latest");

                    // Parse JSON response using Windows.Data.Json
                    var jsonObject = Windows.Data.Json.JsonObject.Parse(response);
                    var latestVersion = jsonObject.GetNamedString("tag_name", "");

                    // Get current version from package
                    var packageVersion = Package.Current.Id.Version;
                    var currentVersion = $"v{packageVersion.Major}.{packageVersion.Minor}.{packageVersion.Build}.{packageVersion.Revision}";

                    Logger.Info($"Update check: current={currentVersion}, latest={latestVersion}");

                    if (!string.IsNullOrEmpty(latestVersion) && IsNewerVersion(latestVersion, currentVersion))
                    {
                        // Find the .zip asset download URL
                        string zipUrl = null;
                        if (jsonObject.ContainsKey("assets"))
                        {
                            var assets = jsonObject.GetNamedArray("assets");
                            foreach (var asset in assets)
                            {
                                var assetObj = asset.GetObject();
                                var name = assetObj.GetNamedString("name", "");
                                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                                {
                                    zipUrl = assetObj.GetNamedString("browser_download_url", "");
                                    break;
                                }
                            }
                        }

                        UpdateStatusText.Foreground = ThemeBrush("SuccessBrush");
                        UpdateStatusText.Text = $"New version available: {latestVersion}\nCurrent: {currentVersion}";

                        if (!string.IsNullOrEmpty(zipUrl))
                        {
                            _pendingUpdateZipUrl = zipUrl;
                            _pendingUpdateVersion = latestVersion;
                            UpdateButton.Visibility = Visibility.Visible;
                            Logger.Info($"Update zip URL found: {zipUrl}");
                        }
                        else
                        {
                            UpdateStatusText.Text += "\n(No zip asset found in release)";
                            Logger.Warn("No zip asset found in latest release");
                        }
                    }
                    else
                    {
                        UpdateStatusText.Foreground = ThemeBrush("TextSecondaryBrush");
                        UpdateStatusText.Text = $"You're up to date! ({currentVersion})";
                    }
                }

                CheckForUpdateButton.Content = "Check for Update";
                CheckForUpdateButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to check for update: {ex.Message}");
                UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                UpdateStatusText.Text = $"Failed to check for updates: {ex.Message}";
                CheckForUpdateButton.Content = "Check for Update";
                CheckForUpdateButton.IsEnabled = true;
            }
        }

        private async void UpdateButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_pendingUpdateZipUrl))
            {
                Logger.Warn("Update clicked but no pending update URL");
                return;
            }

            try
            {
                UpdateButton.IsEnabled = false;
                UpdateButton.Content = "Downloading...";
                UpdateStatusText.Text = $"Downloading {_pendingUpdateVersion}...";

                if (App.IsConnected)
                {
                    var message = new Windows.Foundation.Collections.ValueSet();
                    message.Add("Command", (int)Shared.Enums.Command.Set);
                    message.Add("Function", (int)Shared.Enums.Function.InstallUpdate);
                    message.Add("Content", _pendingUpdateZipUrl);
                    var result = await App.SendMessageAsync(message, UpdateInstallTimeoutMs);

                    if (result != null)
                    {
                        if (result.TryGetValue("UpdateStatus", out object status))
                        {
                            var statusStr = status?.ToString() ?? "";
                            if (statusStr == "Installing")
                            {
                                UpdateStatusText.Foreground = ThemeBrush("SuccessBrush");
                                UpdateStatusText.Text = "Installing update... Please follow the installer prompts.";
                                UpdateButton.Content = "Installing...";
                            }
                            else if (statusStr.StartsWith("Error"))
                            {
                                UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                                UpdateStatusText.Text = statusStr;
                                UpdateButton.Content = "Update";
                                UpdateButton.IsEnabled = true;
                            }
                        }
                    }
                    else
                    {
                        UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                        UpdateStatusText.Text = "Failed to communicate with helper";
                        UpdateButton.Content = "Update";
                        UpdateButton.IsEnabled = true;
                    }
                }
                else
                {
                    UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                    UpdateStatusText.Text = "Helper not connected";
                    UpdateButton.Content = "Update";
                    UpdateButton.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to start update: {ex.Message}");
                UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                UpdateStatusText.Text = $"Update failed: {ex.Message}";
                UpdateButton.Content = "Update";
                UpdateButton.IsEnabled = true;
            }
        }

        /// <summary>
        /// Automatically checks for updates on startup if the setting is enabled.
        /// Shows a banner if an update is available.
        /// </summary>
        private async Task CheckForUpdatesOnStartupAsync()
        {
            try
            {
                // Check if auto-update check is enabled (default: true)
                var settings = Windows.Storage.ApplicationData.Current.LocalSettings;
                bool autoCheckEnabled = true;
                if (settings.Values.TryGetValue("AutoUpdateCheckEnabled", out object val) && val is bool b)
                {
                    autoCheckEnabled = b;
                }

                // Update the toggle to match saved setting
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    if (AutoUpdateCheckToggle != null)
                    {
                        AutoUpdateCheckToggle.IsOn = autoCheckEnabled;
                    }
                    // From here on, Toggled events are real user input.
                    _autoUpdateToggleLoaded = true;
                });

                if (!autoCheckEnabled)
                {
                    Logger.Info("Auto-update check is disabled, skipping startup check");
                    return;
                }

                Logger.Info("Checking for updates on startup...");

                // Small delay to let the UI settle first
                await Task.Delay(2000);

                var packageVersion = Package.Current.Id.Version;
                var currentVersion = $"v{packageVersion.Major}.{packageVersion.Minor}.{packageVersion.Build}.{packageVersion.Revision}";

                string remoteVersion = null;
                string remoteZipUrl = null;
                try
                {
                    using (var httpClient = new HttpClient())
                    {
                        httpClient.DefaultRequestHeaders.Add("User-Agent", "GoTweaks-UpdateChecker");
                        var response = await httpClient.GetStringAsync("https://api.github.com/repos/corando98/GoTweaks/releases/latest");

                        var jsonObject = Windows.Data.Json.JsonObject.Parse(response);
                        remoteVersion = jsonObject.GetNamedString("tag_name", "");

                        if (jsonObject.ContainsKey("assets"))
                        {
                            var assets = jsonObject.GetNamedArray("assets");
                            foreach (var asset in assets)
                            {
                                var assetObj = asset.GetObject();
                                var name = assetObj.GetNamedString("name", "");
                                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                                {
                                    remoteZipUrl = assetObj.GetNamedString("browser_download_url", "");
                                    break;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn($"Startup update check: remote check failed: {ex.Message}");
                }

                // Probe the helper's local AppPackages folder for a newer debug build so the
                // developer iteration loop (build → install) surfaces an update banner without
                // having to click "Check for Update (Debug)". Silently skipped if the helper
                // isn't connected yet.
                string localVersionStr = null;
                string localMsixPath = null;
                string localFolderName = null;
                try
                {
                    // The pipe often finishes connecting AFTER widget startup (especially
                    // when the widget opens right after a resume), and the old silent
                    // IsConnected skip made the local probe report "(n/a)" in that race -
                    // fresh builds in AppPackages never surfaced an update banner. Wait
                    // for the connection briefly before probing.
                    for (int i = 0; i < 25 && !App.IsConnected; i++)
                    {
                        await Task.Delay(400);
                    }
                    if (!App.IsConnected)
                    {
                        Logger.Warn("Startup update check: helper not connected after 10s - skipping local debug probe");
                    }
                    if (App.IsConnected)
                    {
                        var localMsg = new Windows.Foundation.Collections.ValueSet
                        {
                            { "Command", (int)Shared.Enums.Command.Get },
                            { "Function", (int)Shared.Enums.Function.CheckLocalUpdate },
                        };
                        var localResult = await App.SendMessageAsync(localMsg);
                        if (localResult != null
                            && !localResult.ContainsKey("Error")
                            && localResult.TryGetValue("LatestVersion", out object lvObj)
                            && localResult.TryGetValue("MsixbundlePath", out object lpObj))
                        {
                            localVersionStr = lvObj?.ToString();
                            localMsixPath = lpObj?.ToString();
                            localFolderName = localResult.TryGetValue("FolderName", out object lfObj) ? lfObj?.ToString() : "";
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn($"Startup update check: local debug probe failed: {ex.Message}");
                }

                Logger.Info($"Startup update check: current={currentVersion}, remote={remoteVersion ?? "(n/a)"}, local={(localVersionStr != null ? "v" + localVersionStr : "(n/a)")}");

                // Pick whichever source is newer than current and newer than the other source.
                // Local debug wins ties against remote — the developer who has a fresher build
                // in AppPackages almost always wants to test that first.
                bool remoteIsNewer = !string.IsNullOrEmpty(remoteVersion) && IsNewerVersion(remoteVersion, currentVersion);
                bool localIsNewer = !string.IsNullOrEmpty(localVersionStr)
                    && Version.TryParse(localVersionStr, out var localParsed)
                    && localParsed > new Version(packageVersion.Major, packageVersion.Minor, packageVersion.Build, packageVersion.Revision);

                // Tie-breaking on equal versions: prefer local. IsNewerVersion returns false
                // for equal versions, so we use !IsNewerVersion(remote, local) which is
                // true when remote ≤ local (i.e., local wins on ties).
                bool preferLocal = localIsNewer && (!remoteIsNewer
                    || string.IsNullOrEmpty(remoteVersion)
                    || !IsNewerVersion(remoteVersion, "v" + localVersionStr));

                if (preferLocal)
                {
                    var localBannerVersion = $"v{localVersionStr} [Debug]";
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        _pendingUpdateZipUrl = localMsixPath; // local .msixbundle
                        _pendingUpdateVersion = localBannerVersion;
                        ShowUpdateBanner(localBannerVersion);
                    });
                    Logger.Info($"Update available (local debug): {localBannerVersion}, folder={localFolderName}, path={localMsixPath}");
                }
                else if (remoteIsNewer)
                {
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        _pendingUpdateZipUrl = remoteZipUrl;
                        _pendingUpdateVersion = remoteVersion;
                        ShowUpdateBanner(remoteVersion);
                    });
                    Logger.Info($"Update available (remote): {remoteVersion}, zip URL: {remoteZipUrl ?? "not found"}");
                }
                else
                {
                    Logger.Info("No update available");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to check for updates on startup: {ex.Message}");
                // Silently fail - don't show error to user for automatic check
            }
        }

        /// <summary>
        /// Shows the update available banner with the new version.
        /// </summary>
        private void ShowUpdateBanner(string newVersion)
        {
            if (UpdateAvailableBanner != null && UpdateAvailableText != null)
            {
                UpdateAvailableText.Text = $"Update Available: {newVersion}";
                UpdateAvailableBanner.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// Hides the update available banner.
        /// </summary>
        private void HideUpdateBanner()
        {
            if (UpdateAvailableBanner != null)
            {
                UpdateAvailableBanner.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// Handles the Update button click on the update banner.
        /// </summary>
        private async void UpdateBannerButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_pendingUpdateZipUrl))
            {
                Logger.Warn("Update banner clicked but no pending update URL");
                return;
            }

            try
            {
                UpdateBannerButton.IsEnabled = false;
                UpdateBannerButton.Content = "Updating...";

                if (App.IsConnected)
                {
                    var message = new Windows.Foundation.Collections.ValueSet();
                    message.Add("Command", (int)Shared.Enums.Command.Set);
                    message.Add("Function", (int)Shared.Enums.Function.InstallUpdate);
                    message.Add("Content", _pendingUpdateZipUrl);
                    var result = await App.SendMessageAsync(message, UpdateInstallTimeoutMs);

                    if (result != null && result.TryGetValue("UpdateStatus", out object status))
                    {
                        var statusStr = status?.ToString() ?? "";
                        if (statusStr == "Installing")
                        {
                            UpdateBannerButton.Content = "Installing...";
                            Logger.Info("Update installation started from banner");
                        }
                        else if (statusStr.StartsWith("Error"))
                        {
                            Logger.Error($"Update failed: {statusStr}");
                            UpdateAvailableText.Text = statusStr;
                            UpdateBannerButton.Content = "Update";
                            UpdateBannerButton.IsEnabled = true;
                        }
                    }
                    else
                    {
                        UpdateBannerButton.Content = "Failed";
                        await Task.Delay(2000);
                        UpdateBannerButton.Content = "Update";
                        UpdateBannerButton.IsEnabled = true;
                    }
                }
                else
                {
                    Logger.Warn("Helper not connected for update");
                    UpdateBannerButton.Content = "No Helper";
                    await Task.Delay(2000);
                    UpdateBannerButton.Content = "Update";
                    UpdateBannerButton.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to start update from banner: {ex.Message}");
                UpdateBannerButton.Content = "Update";
                UpdateBannerButton.IsEnabled = true;
            }
        }

        /// <summary>
        /// Handles the dismiss button click on the update banner.
        /// </summary>
        private void DismissUpdateBannerButton_Click(object sender, RoutedEventArgs e)
        {
            HideUpdateBanner();
        }

        /// <summary>
        /// Handles the auto-update check toggle change.
        /// </summary>
        // Guard: same pattern as _tdpPresetsLoaded. Programmatic IsOn writes
        // (XAML parse, the startup load below) fire Toggled just like user
        // clicks; saving from those stomped the stored value on every launch.
        private bool _autoUpdateToggleLoaded;

        private void AutoUpdateCheckToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (AutoUpdateCheckToggle == null)
                return;

            if (!_autoUpdateToggleLoaded)
            {
                Logger.Debug("AutoUpdateCheckToggle_Toggled before load; not saving");
                return;
            }

            var settings = Windows.Storage.ApplicationData.Current.LocalSettings;
            settings.Values["AutoUpdateCheckEnabled"] = AutoUpdateCheckToggle.IsOn;
            Logger.Info($"Auto-update check setting changed to: {AutoUpdateCheckToggle.IsOn}");
        }

        private async void CheckForUpdateDebugButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                CheckForUpdateDebugButton.IsEnabled = false;
                CheckForUpdateDebugButton.Content = "Checking...";
                UpdateStatusText.Visibility = Visibility.Visible;
                UpdateStatusText.Text = "Checking local AppPackages...";
                UpdateButton.Visibility = Visibility.Collapsed;
                _pendingUpdateZipUrl = null;
                _pendingUpdateVersion = null;

                if (!App.IsConnected)
                {
                    UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                    UpdateStatusText.Text = "Helper not connected";
                    CheckForUpdateDebugButton.Content = "Check for Update (Debug)";
                    CheckForUpdateDebugButton.IsEnabled = true;
                    return;
                }

                // Ask helper to check for local updates (helper has file system access)
                var message = new Windows.Foundation.Collections.ValueSet();
                message.Add("Command", (int)Shared.Enums.Command.Get);
                message.Add("Function", (int)Shared.Enums.Function.CheckLocalUpdate);
                var result = await App.SendMessageAsync(message);

                if (result != null)
                {
                    if (result.TryGetValue("Error", out object errorObj))
                    {
                        UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                        UpdateStatusText.Text = errorObj?.ToString() ?? "Unknown error";
                    }
                    else if (result.TryGetValue("LatestVersion", out object versionObj) &&
                             result.TryGetValue("MsixbundlePath", out object pathObj))
                    {
                        var foundVersionStr = versionObj?.ToString();
                        var msixbundlePath = pathObj?.ToString();
                        var folderName = result.TryGetValue("FolderName", out object folderObj) ? folderObj?.ToString() : "";

                        // Get current version
                        var packageVersion = Package.Current.Id.Version;
                        var currentVersion = $"v{packageVersion.Major}.{packageVersion.Minor}.{packageVersion.Build}.{packageVersion.Revision}";
                        var foundVersion = $"v{foundVersionStr}";

                        Logger.Info($"Debug update check: current={currentVersion}, found={foundVersion}, path={msixbundlePath}");

                        // Compare versions
                        var currentVer = new Version(packageVersion.Major, packageVersion.Minor, packageVersion.Build, packageVersion.Revision);
                        if (Version.TryParse(foundVersionStr, out var latestVersion) && latestVersion > currentVer)
                        {
                            UpdateStatusText.Foreground = ThemeBrush("SuccessBrush");
                            UpdateStatusText.Text = $"[DEBUG] New version found: {foundVersion}\nCurrent: {currentVersion}\n{folderName}";
                            _pendingUpdateZipUrl = msixbundlePath; // Local path to msixbundle
                            _pendingUpdateVersion = foundVersion;
                            UpdateButton.Visibility = Visibility.Visible;
                        }
                        else
                        {
                            UpdateStatusText.Foreground = ThemeBrush("TextSecondaryBrush");
                            UpdateStatusText.Text = $"[DEBUG] You're up to date! ({currentVersion})\nLatest in AppPackages: {foundVersion}";
                        }
                    }
                    else
                    {
                        UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                        UpdateStatusText.Text = "Invalid response from helper";
                    }
                }
                else
                {
                    UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                    UpdateStatusText.Text = "Failed to communicate with helper";
                }

                CheckForUpdateDebugButton.Content = "Check for Update (Debug)";
                CheckForUpdateDebugButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to check for debug update: {ex.Message}");
                UpdateStatusText.Foreground = ThemeBrush("WarningBrush");
                UpdateStatusText.Text = $"Failed: {ex.Message}";
                CheckForUpdateDebugButton.Content = "Check for Update (Debug)";
                CheckForUpdateDebugButton.IsEnabled = true;
            }
        }

        private async void ExportDGPsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ExportDGPsButton.IsEnabled = false;
                ExportDGPsButton.Content = "Exporting...";

                if (!App.IsConnected)
                {
                    ExportDGPsButton.Content = "Helper not connected";
                    await Task.Delay(2000);
                    ExportDGPsButton.Content = "Export DGPs (Desktop)";
                    ExportDGPsButton.IsEnabled = true;
                    return;
                }

                // Send request to helper to export DGPs
                var message = new Windows.Foundation.Collections.ValueSet();
                message.Add("Command", (int)Shared.Enums.Command.Set);
                message.Add("Function", (int)Shared.Enums.Function.Debug_ExportDGPs);
                var result = await App.SendMessageAsync(message);

                if (result != null)
                {
                    if (result.TryGetValue("ExportPath", out object pathObj))
                    {
                        ExportDGPsButton.Content = $"Exported!";
                        Logger.Info($"DGPs exported to: {pathObj}");
                    }
                    else if (result.TryGetValue("Error", out object errorObj))
                    {
                        ExportDGPsButton.Content = $"Error: {errorObj}";
                    }
                }
                else
                {
                    ExportDGPsButton.Content = "Failed";
                }

                await Task.Delay(2000);
                ExportDGPsButton.Content = "Export DGPs (Desktop)";
                ExportDGPsButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to export DGPs: {ex.Message}");
                ExportDGPsButton.Content = "Export DGPs (Desktop)";
                ExportDGPsButton.IsEnabled = true;
            }
        }

        private async void ExportAllDataButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ExportAllDataButton.IsEnabled = false;
                ExportAllDataButton.Content = "Exporting...";

                if (!App.IsConnected)
                {
                    ExportAllDataButton.Content = "Helper not connected";
                    await Task.Delay(2000);
                    ExportAllDataButton.Content = "Export All Data";
                    ExportAllDataButton.IsEnabled = true;
                    return;
                }

                // Gather widget LocalSettings to include in export
                string widgetSettingsJson = GatherWidgetSettingsForExport();

                // Send request to helper to export all data
                var message = new Windows.Foundation.Collections.ValueSet();
                message.Add("Command", (int)Shared.Enums.Command.Set);
                message.Add("Function", (int)Shared.Enums.Function.ExportAllData);
                message.Add("Content", widgetSettingsJson);
                var result = await App.SendMessageAsync(message);

                if (result != null && result.TryGetValue("Content", out object contentObj))
                {
                    string resultText = contentObj?.ToString() ?? "";
                    if (resultText.StartsWith("Error:"))
                    {
                        ExportAllDataButton.Content = "Failed";
                        Logger.Error($"Export failed: {resultText}");
                    }
                    else
                    {
                        ExportAllDataButton.Content = "Exported!";
                        Logger.Info($"All data exported to: {resultText}");
                    }
                }
                else
                {
                    ExportAllDataButton.Content = "Failed";
                }

                await Task.Delay(2000);
                ExportAllDataButton.Content = "Export All Data";
                ExportAllDataButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to export all data: {ex.Message}");
                ExportAllDataButton.Content = "Export All Data";
                ExportAllDataButton.IsEnabled = true;
            }
        }

        private async void ImportAllDataButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Open folder picker to select backup folder
                var folderPicker = new Windows.Storage.Pickers.FolderPicker();
                folderPicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop;
                folderPicker.FileTypeFilter.Add("*");

                var folder = await folderPicker.PickSingleFolderAsync();
                if (folder == null)
                    return; // User cancelled

                // Check if this looks like a valid backup folder
                var manifestFile = await folder.TryGetItemAsync("manifest.json");
                if (manifestFile == null)
                {
                    var warningDialog = new Windows.UI.Popups.MessageDialog(
                        "The selected folder doesn't appear to be a valid GoTweaks backup.\n\n" +
                        "Please select a folder created by 'Export All Data' (e.g., GoTweaks_Backup_2024-...).",
                        "Invalid Backup Folder");
                    await warningDialog.ShowAsync();
                    return;
                }

                // Show confirmation dialog
                var dialog = new Windows.UI.Popups.MessageDialog(
                    $"Import data from:\n{folder.Name}\n\n" +
                    "This will:\n" +
                    "• Import all per-game profiles\n" +
                    "• Import global settings\n" +
                    "• Import AutoTDP Q-learning model\n" +
                    "• Import helper settings\n" +
                    "• Apply widget settings\n\n" +
                    "Existing data will be overwritten. Continue?",
                    "Import All Data");

                dialog.Commands.Add(new Windows.UI.Popups.UICommand("Import"));
                dialog.Commands.Add(new Windows.UI.Popups.UICommand("Cancel"));
                dialog.DefaultCommandIndex = 1;
                dialog.CancelCommandIndex = 1;

                var confirmResult = await dialog.ShowAsync();
                if (confirmResult.Label == "Cancel")
                    return;

                ImportAllDataButton.IsEnabled = false;
                ImportAllDataButton.Content = "Importing...";

                if (!App.IsConnected)
                {
                    ImportAllDataButton.Content = "Helper not connected";
                    await Task.Delay(2000);
                    ImportAllDataButton.Content = "Import All Data";
                    ImportAllDataButton.IsEnabled = true;
                    return;
                }

                // Send request to helper to import all data
                var message = new Windows.Foundation.Collections.ValueSet();
                message.Add("Command", (int)Shared.Enums.Command.Set);
                message.Add("Function", (int)Shared.Enums.Function.ImportAllData);
                message.Add("Content", folder.Path);
                var result = await App.SendMessageAsync(message);

                if (result != null && result.TryGetValue("Content", out object contentObj))
                {
                    string summary = contentObj?.ToString() ?? "Import completed";

                    // Check if widget settings were returned
                    if (result.TryGetValue("WidgetSettings", out object widgetSettingsObj))
                    {
                        string widgetSettingsJson = widgetSettingsObj?.ToString();
                        if (!string.IsNullOrEmpty(widgetSettingsJson))
                        {
                            ApplyImportedWidgetSettings(widgetSettingsJson);
                            summary += "\n\nWidget settings have been applied.";
                        }
                    }

                    // Show result dialog
                    var resultDialog = new Windows.UI.Popups.MessageDialog(summary, "Import Complete");
                    await resultDialog.ShowAsync();

                    ImportAllDataButton.Content = "Imported!";
                }
                else
                {
                    ImportAllDataButton.Content = "Failed";
                }

                await Task.Delay(2000);
                ImportAllDataButton.Content = "Import All Data";
                ImportAllDataButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to import all data: {ex.Message}");
                ImportAllDataButton.Content = "Import All Data";
                ImportAllDataButton.IsEnabled = true;
            }
        }

        /// <summary>
        /// Gathers widget LocalSettings as JSON for export.
        /// </summary>
        private string GatherWidgetSettingsForExport()
        {
            try
            {
                var settings = Windows.Storage.ApplicationData.Current.LocalSettings;
                var jsonObj = new Windows.Data.Json.JsonObject();

                // Export all known settings keys
                var keysToExport = new[]
                {
                    // AutoTDP settings
                    "AutoTDPEnabled", "AutoTDPTargetFPS", "AutoTDPMinTDP", "AutoTDPMaxTDP",
                    "AutoTDPUseMLMode", "AutoTDPPauseWhenUnfocused",
                    // TDP Boost settings
                    "TDPBoostEnabled", "TDPBoostSPPT", "TDPBoostFPPT",
                    // OSD settings
                    "OSDConfig", "OLEDConfig",
                    // Profile settings
                    "ProfileMatchByExe", "ProfileGamesOnly", "ProfileCustomGamePath", "ProfileBlacklistPaths",
                    // Legion settings
                    "LegionL_Action", "LegionL_Shortcut", "LegionL_Command",
                    "LegionR_Action", "LegionR_Shortcut", "LegionR_Command",
                    "LegionTouchpadVibration", "LegionDesktopControls",
                    // Controller hotkey settings
                    "ControllerHotkeyConfig",
                    // Display settings
                    "RefreshRateProfile",
                    // Other settings
                    "TdpMethod", "ForceDefaultGameProfile"
                };

                foreach (var key in keysToExport)
                {
                    if (settings.Values.ContainsKey(key))
                    {
                        var value = settings.Values[key];
                        if (value is bool boolVal)
                            jsonObj[key] = Windows.Data.Json.JsonValue.CreateBooleanValue(boolVal);
                        else if (value is int intVal)
                            jsonObj[key] = Windows.Data.Json.JsonValue.CreateNumberValue(intVal);
                        else if (value is double doubleVal)
                            jsonObj[key] = Windows.Data.Json.JsonValue.CreateNumberValue(doubleVal);
                        else if (value is string strVal)
                            jsonObj[key] = Windows.Data.Json.JsonValue.CreateStringValue(strVal);
                    }
                }

                return jsonObj.Stringify();
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to gather widget settings for export: {ex.Message}");
                return "{}";
            }
        }

        /// <summary>
        /// Applies imported widget settings from JSON.
        /// </summary>
        private void ApplyImportedWidgetSettings(string json)
        {
            try
            {
                var settings = Windows.Storage.ApplicationData.Current.LocalSettings;

                if (!Windows.Data.Json.JsonObject.TryParse(json, out Windows.Data.Json.JsonObject jsonObj))
                {
                    Logger.Error("Failed to parse imported widget settings JSON");
                    return;
                }

                int importedCount = 0;
                foreach (var key in jsonObj.Keys)
                {
                    try
                    {
                        var jsonValue = jsonObj[key];
                        object value = null;

                        switch (jsonValue.ValueType)
                        {
                            case Windows.Data.Json.JsonValueType.Boolean:
                                value = jsonValue.GetBoolean();
                                break;
                            case Windows.Data.Json.JsonValueType.Number:
                                // Try to preserve int vs double
                                double numVal = jsonValue.GetNumber();
                                if (numVal == Math.Floor(numVal) && numVal >= int.MinValue && numVal <= int.MaxValue)
                                    value = (int)numVal;
                                else
                                    value = numVal;
                                break;
                            case Windows.Data.Json.JsonValueType.String:
                                value = jsonValue.GetString();
                                break;
                        }

                        if (value != null)
                        {
                            settings.Values[key] = value;
                            importedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn($"Failed to import setting '{key}': {ex.Message}");
                    }
                }

                Logger.Info($"Applied {importedCount} widget settings from import");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to apply imported widget settings: {ex.Message}");
            }
        }

        private async void PrepareForUninstallButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Show confirmation dialog
                var dialog = new Windows.UI.Popups.MessageDialog(
                    "This will:\n\n" +
                    "• Remove the scheduled task\n" +
                    "• Restore original CPU Boost, EPP, Max/Min CPU State and Power Mode settings\n" +
                    "• Re-enable Legion Space service (if disabled)\n" +
                    "• Re-enable the touchscreen (if disabled)\n" +
                    "• Release any active custom fan curve\n" +
                    "• Stop controller emulation and clear HidHide rules\n\n" +
                    "This does not remove drivers (PawnIO, usbip-win2, HidHide) or the deployed " +
                    "helper copy - for a full cleanup, run Uninstall-GoTweaks.ps1 after uninstalling.\n\n" +
                    "After this, you can safely uninstall the app.",
                    "Prepare for Uninstall");

                dialog.Commands.Add(new Windows.UI.Popups.UICommand("Continue"));
                dialog.Commands.Add(new Windows.UI.Popups.UICommand("Cancel"));
                dialog.DefaultCommandIndex = 1;
                dialog.CancelCommandIndex = 1;

                var result = await dialog.ShowAsync();
                if (result.Label == "Cancel")
                    return;

                PrepareForUninstallButton.IsEnabled = false;
                PrepareForUninstallButton.Content = "Restoring...";

                if (!App.IsConnected)
                {
                    PrepareForUninstallButton.Content = "Helper not connected";
                    await Task.Delay(2000);
                    PrepareForUninstallButton.Content = "Prepare for Uninstall";
                    PrepareForUninstallButton.IsEnabled = true;
                    return;
                }

                // Send request to helper to prepare for uninstall
                var message = new Windows.Foundation.Collections.ValueSet();
                message.Add("Command", (int)Shared.Enums.Command.Set);
                message.Add("Function", (int)Shared.Enums.Function.PrepareForUninstall);
                var response = await App.SendMessageAsync(message);

                if (response != null && response.TryGetValue("Content", out object contentObj))
                {
                    string resultText = contentObj?.ToString() ?? "Completed";
                    Logger.Info($"PrepareForUninstall result:\n{resultText}");

                    // Show result in a dialog
                    var resultDialog = new Windows.UI.Popups.MessageDialog(
                        resultText,
                        "Uninstall Preparation Complete");
                    await resultDialog.ShowAsync();

                    PrepareForUninstallButton.Content = "Done!";
                }
                else
                {
                    PrepareForUninstallButton.Content = "Failed";
                }

                await Task.Delay(2000);
                PrepareForUninstallButton.Content = "Prepare for Uninstall";
                PrepareForUninstallButton.IsEnabled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to prepare for uninstall: {ex.Message}");
                PrepareForUninstallButton.Content = "Prepare for Uninstall";
                PrepareForUninstallButton.IsEnabled = true;
            }
        }
    }
}
