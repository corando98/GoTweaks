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

        /// <summary>
        /// Rebuild tile grid with only visible tiles, in 3-column layout
        /// </summary>
        private void RebuildQuickSettingsTiles()
        {
            if (QuickSettingsTilesContainer == null) return;

            // Record which structural style this build uses so ApplyTheme knows
            // when a Win11 <-> classic switch requires a rebuild.
            quickSettingsBuiltForWin11 = IsWin11Theme;

            QuickSettingsTilesContainer.Children.Clear();

            // Get tiles to display - in edit mode show all (including hidden), otherwise only visible
            var tilesToShow = qsTileDefinitions
                .Where(t => !ShouldSkipTile(t) && (qsEditMode || t.IsVisible))
                .OrderBy(t => t.Order)
                .ToList();

            // Build rows of tiles (3 or 4 columns based on setting)
            Grid currentRow = null;
            int colIndex = 0;
            var tileButtonRows = new List<List<Button>>();

            for (int i = 0; i < tilesToShow.Count; i++)
            {
                if (colIndex == 0)
                {
                    currentRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                    // Add column definitions dynamically based on qsColumnCount
                    for (int c = 0; c < qsColumnCount; c++)
                    {
                        if (c > 0) currentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });  // Spacer
                        currentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    }
                    QuickSettingsTilesContainer.Children.Add(currentRow);
                    tileButtonRows.Add(new List<Button>());
                }

                var tile = tilesToShow[i];
                var tileButton = CreateTileButton(tile);
                tileButtonRows[tileButtonRows.Count - 1].Add(tileButton);

                // In edit mode, stack a controller-combo bind button under each tile so a
                // combo can be assigned to activate it (helper fires it via ControllerHotkeyMonitor).
                FrameworkElement cellContent = tileButton;
                if (qsEditMode)
                {
                    var cell = new Grid();
                    cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Grid.SetRow(tileButton, 0);
                    cell.Children.Add(tileButton);

                    var bindButton = CreateTileComboBindButton(tile);
                    Grid.SetRow(bindButton, 1);
                    cell.Children.Add(bindButton);
                    cellContent = cell;
                }

                Grid.SetColumn(cellContent, colIndex * 2);
                currentRow.Children.Add(cellContent);

                colIndex++;
                if (colIndex >= qsColumnCount)
                {
                    colIndex = 0;
                }
            }

            // Explicit column-aligned D-pad wiring. XY strategies proved unreliable
            // here (NavigationDirectionDistance ties on the vertical axis and lands
            // on the FIRST tile of the adjacent row; even Projection misresolved on
            // hardware). Skipped in edit mode, where each cell stacks a combo-bind
            // button under the tile and explicit links would jump over it. The rows
            // are kept so UpdateQuickSettingsTileStates can RE-wire after runtime
            // enable/disable changes (built-in-panel gating).
            qsMainTileButtonRows = qsEditMode ? null : tileButtonRows;
            if (!qsEditMode)
            {
                WireTileGridXYFocus(tileButtonRows);
            }
        }

        // Rows of the CURRENT main tile grid build (null while in edit mode);
        // consumed by the re-wire pass at the end of UpdateQuickSettingsTileStates.
        private List<List<Button>> qsMainTileButtonRows;

        /// <summary>
        /// Links each tile's XYFocusUp/Down to the nearest FOCUSABLE tile in the
        /// SAME column of the rows above/below (clamped to a shorter last row).
        /// Disabled tiles (built-in-panel gate dims Resolution/Rotation) are walked
        /// over — an explicit XYFocus target that can't take focus dead-ends the
        /// press instead of falling through. When no focusable tile exists in the
        /// column, the link is cleared so default navigation exits the grid.
        /// Gating flips at runtime, so UpdateQuickSettingsTileStates re-runs this
        /// after every state pass.
        /// </summary>
        private static void WireTileGridXYFocus(List<List<Button>> rows)
        {
            Button FindFocusableInColumn(int fromRow, int col, int dir)
            {
                for (int r = fromRow + dir; r >= 0 && r < rows.Count; r += dir)
                {
                    var row = rows[r];
                    if (row.Count == 0) continue;
                    var candidate = row[Math.Min(col, row.Count - 1)];
                    if (candidate.IsEnabled && candidate.Visibility == Visibility.Visible)
                    {
                        return candidate;
                    }
                }
                return null;
            }

            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; c < rows[r].Count; c++)
                {
                    var btn = rows[r][c];
                    btn.XYFocusUp = FindFocusableInColumn(r, c, -1);
                    btn.XYFocusDown = FindFocusableInColumn(r, c, +1);
                }
            }
        }

        /// <summary>
        /// Create a tile button for the given definition
        /// </summary>
        private Button CreateTileButton(TileDefinition tile)
        {
            bool win11 = IsWin11Theme;

            // Classic: action tiles get a distinct background color.
            // Win11 (fork 77a24806): every tile shares the same neutral background -
            // only the subtitle + bottom accent bar color is distinct.
            var bgBrush = (!win11 && tile.IsAction)
                ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 37, 32, 48))  // Dark purple for action tiles
                : tileOffBrush;

            var button = new Button
            {
                Tag = tile.Id,
                Style = Resources["QuickSettingsTileStyle"] as Style,
                Background = bgBrush,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                // Override QuickSettingsTileStyle's Center default so the ContentPresenter
                // actually hands the inner StackPanel the full tile width (minus the style's
                // 12,16 padding). Without this, Center alignment sizes the ContentPresenter to
                // the StackPanel's DesiredSize — which is the widest child (the Center-aligned
                // label), leaving the state-text Canvas squeezed and the marquee scrolling in
                // a narrow strip while the tile itself looks mostly empty.
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };

            if (win11)
            {
                // Compact Win11 tile geometry (fork values; the shared
                // QuickSettingsTileStyle keeps its classic Padding/MinHeight, so
                // override per-button here where it's rebuilt on theme change).
                // Slightly taller at 4 columns - narrower tiles read as too squat.
                button.Padding = qsColumnCount == 4 ? new Thickness(10, 9, 10, 9) : new Thickness(10, 7, 10, 7);
                button.MinHeight = 54;
            }

            // Stretch so the state-text Canvas below gets the full tile width to scroll in
            // (otherwise the StackPanel sizes to its widest child — usually the centered label —
            // and marquees scroll in a narrow strip). Icon and label stay Center-aligned per-child
            // so the tile still looks centered.
            var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };

            // Win11: smaller icon in Segoe Fluent Icons (Windows 11's icon font)
            // instead of the FontIcon default of Segoe MDL2 Assets. Icon and tile
            // name stay white always in Win11 - the active-tile accent signal lives
            // in the state text color and the bottom accent bar (SetTileAccentBar).
            var icon = new FontIcon
            {
                Glyph = tile.Glyph,
                FontSize = win11 ? 21 : 28,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            if (win11)
            {
                icon.FontFamily = new FontFamily("Segoe Fluent Icons");
            }
            content.Children.Add(icon);
            tile.IconElement = icon;

            content.Children.Add(new TextBlock
            {
                Text = tile.Name,
                // Win11: slightly smaller at 4 columns, where tiles are narrowest.
                FontSize = win11 ? (qsColumnCount == 4 ? 13 : 14) : 14,
                Margin = win11 ? new Thickness(0, 4, 0, 0) : new Thickness(0, 8, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center
            });

            // Action tiles show "Action" instead of state
            var stateText = new TextBlock
            {
                Text = tile.IsAction ? "Action" : "Off",
                FontSize = win11 ? 12 : 13,
                Foreground = tile.IsAction
                    ? (SolidColorBrush)(win11 ? tileActionBrush : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 180, 150, 200)))  // Light purple for action
                    : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 136, 136, 136)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0),
                TextWrapping = TextWrapping.NoWrap
            };

            // Wrap every tile's state text in a Canvas that clips to the tile's
            // available width and supports marquee scrolling when the text overflows.
            // Width binds to the parent Grid column via HorizontalAlignment=Stretch +
            // SizeChanged so the clip geometry tracks column resizes (3/4/5 cols).
            var transform = new TranslateTransform { X = 0 };
            stateText.RenderTransform = transform;

            double canvasHeight = win11 ? 15 : 18;
            var canvas = new Canvas
            {
                Height = canvasHeight,
                Margin = win11 ? new Thickness(0, 1, 0, 0) : new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            canvas.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, 0, canvasHeight) };
            canvas.Children.Add(stateText);

            // Keep the clip rect in sync with the actual laid-out width so scroll
            // calculations reflect the real tile width at 3/4/5 column settings.
            canvas.SizeChanged += (s, e) =>
            {
                if (e.NewSize.Width > 0)
                {
                    canvas.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, canvasHeight) };
                    // Re-evaluate scroll state now that the available width changed
                    UpdateTileScrollAnimation(tile);
                }
            };

            content.Children.Add(canvas);

            tile.StateTextCanvas = canvas;
            tile.StateTextTransform = transform;

            if (win11)
            {
                // Active-tile accent bar (Win11 only): a small rounded bar centered
                // along the bottom edge, ~1/4 of the tile's own width - width tracks
                // the button's actual laid-out size via SizeChanged. Muted gray when
                // the tile is off - see SetTileAccentBar. Action tiles get
                // tileActionBrush immediately.
                var accentBar = new Border
                {
                    Height = 3,
                    CornerRadius = new CornerRadius(1.5),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 5, 0, -3),
                    Background = tile.IsAction ? tileActionBrush : tileBarOffBrush
                };
                content.Children.Add(accentBar);
                tile.AccentBar = accentBar;

                button.SizeChanged += (s, e) =>
                {
                    if (e.NewSize.Width > 0)
                    {
                        accentBar.Width = e.NewSize.Width * 0.25;
                    }
                };
            }
            else
            {
                tile.AccentBar = null;
            }

            button.Content = content;
            button.Click += QuickSettingsTile_Click;

            tile.TileButton = button;
            tile.StateText = stateText;

            return button;
        }

        /// <summary>
        /// Win11 theme only: sets a tile's bottom accent bar to the live Windows
        /// accent color when on, or a muted gray (same tone as the off state text)
        /// when off. No-op in classic themes (AccentBar is null). Call with the same
        /// boolean condition used for that tile's StateText.Foreground.
        /// </summary>
        /// <summary>
        /// Dims and disables an entire tile (not just its state text) when it's blocked by the
        /// built-in-panel-only gate (only an external monitor is active). Used by Resolution
        /// and Rotation - a dimmed-but-clickable tile with just an "N/A" label reads as a bug
        /// to the user, so this makes the whole tile visibly non-interactive instead.
        /// </summary>
        private void ApplyPanelGateVisual(TileDefinition tile, bool internalActive)
        {
            if (tile?.TileButton == null) return;
            tile.TileButton.IsEnabled = internalActive;
            tile.TileButton.Opacity = internalActive ? 1.0 : 0.4;
        }

        private void SetTileAccentBar(TileDefinition tile, bool isOn)
        {
            if (tile?.AccentBar == null) return;
            tile.AccentBar.Background = isOn ? tileAccentBrush : tileBarOffBrush;
        }

        /// <summary>
        /// Updates the scroll animation for a tile's state text.
        /// If the rendered text is wider than the tile's column, marquees it
        /// left-right-left on a loop so the full value is readable. Otherwise
        /// centers it. Safe to call repeatedly — it stops any existing storyboard
        /// before starting a new one. Replaces the old Profile-only variant now
        /// that every tile gets the same scrolling treatment.
        /// </summary>
        private void UpdateTileScrollAnimation(TileDefinition tile)
        {
            if (tile?.StateText == null || tile.StateTextCanvas == null || tile.StateTextTransform == null)
                return;

            // Stop any existing animation
            if (tile.ScrollStoryboard != null)
            {
                tile.ScrollStoryboard.Stop();
                tile.ScrollStoryboard = null;
            }

            // Reset transform
            tile.StateTextTransform.X = 0;

            // Measure text width at its natural size
            tile.StateText.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            double textWidth = tile.StateText.DesiredSize.Width;

            // Prefer the actual laid-out width; fall back to the declared Width
            // when the canvas hasn't had its first layout pass yet. The declared
            // Width defaults to NaN in XAML, and `NaN <= 0` is false, so guard
            // against NaN/Infinity explicitly — otherwise it propagates into
            // TimeSpan.FromSeconds below and throws.
            double canvasWidth = tile.StateTextCanvas.ActualWidth;
            if (!(canvasWidth > 0)) canvasWidth = tile.StateTextCanvas.Width;
            if (!(canvasWidth > 0)) return; // Not yet laid out — SizeChanged will retry
            if (!(textWidth >= 0) || double.IsInfinity(textWidth)) return;

            // If text fits, no animation needed — just center it
            if (textWidth <= canvasWidth)
            {
                Canvas.SetLeft(tile.StateText, (canvasWidth - textWidth) / 2);
                return;
            }

            // Text is too wide - set up scrolling animation
            Canvas.SetLeft(tile.StateText, 0);

            // Calculate scroll distance and duration
            double scrollDistance = textWidth - canvasWidth + 10; // Extra padding
            double scrollSpeed = 30; // pixels per second
            double scrollDuration = scrollDistance / scrollSpeed;

            var storyboard = new Storyboard();
            var animation = new DoubleAnimationUsingKeyFrames
            {
                RepeatBehavior = RepeatBehavior.Forever
            };

            // Pause at start
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame
            {
                KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero),
                Value = 0
            });
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame
            {
                KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.5)),
                Value = 0
            });

            // Scroll left
            animation.KeyFrames.Add(new LinearDoubleKeyFrame
            {
                KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.5 + scrollDuration)),
                Value = -scrollDistance
            });

            // Pause at end
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame
            {
                KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3 + scrollDuration)),
                Value = -scrollDistance
            });

            // Scroll back right
            animation.KeyFrames.Add(new LinearDoubleKeyFrame
            {
                KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3 + scrollDuration * 2)),
                Value = 0
            });

            // Pause before repeat
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame
            {
                KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.5 + scrollDuration * 2)),
                Value = 0
            });

            Storyboard.SetTarget(animation, tile.StateTextTransform);
            Storyboard.SetTargetProperty(animation, "X");
            storyboard.Children.Add(animation);

            tile.ScrollStoryboard = storyboard;
            storyboard.Begin();
        }

        /// <summary>
        /// Update all Quick Settings tile states based on current property values
        /// </summary>
        private void UpdateQuickSettingsTileStates()
        {
            if (!quickSettingsInitialized)
            {
                InitializeQuickSettings();
            }

            try
            {
                // Win11 theme: state is presented on the bottom accent bar (and for
                // TDP/Power/EPP as a fixed severity color there) while backgrounds
                // stay neutral. Classic themes: state tints the tile background.
                bool win11 = IsWin11Theme;

                var accentForeground = new SolidColorBrush((Windows.UI.Color)Application.Current.Resources["SystemAccentColorLight2"]);
                var offForeground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 136, 136, 136));

                // TDP Mode tile - color-coded backgrounds based on preset or mode
                if (qsTileMap.TryGetValue("TDPMode", out var tdpTile) && tdpTile.TileButton != null)
                {
                    bool isLegion = legionGoDetected?.Value == true;
                    int selectedIndex = TDPModeComboBox?.SelectedIndex ?? 0;
                    string modeText;
                    SolidColorBrush tdpModeBrush;
                    // Win11 theme: fixed severity color for the bottom accent bar,
                    // matched to the Legion power light bar so both surfaces agree
                    // (field report, Go S): blue=Quiet, white=Balanced,
                    // red=Performance, purple=Custom.
                    SolidColorBrush tdpModeColor;

                    // Use custom presets if enabled
                    if (useCustomTDPPresets && tdpPresets != null && tdpPresets.Count > 0)
                    {
                        if (selectedIndex < tdpPresets.Count)
                        {
                            var preset = tdpPresets[selectedIndex];
                            modeText = $"{preset.Name} ({preset.TdpWatts}W)";

                            // Color based on LegionModeValue or default to purple for custom
                            switch (preset.LegionModeValue)
                            {
                                case 1: // Quiet - Desaturated Blue
                                    tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 35, 45, 60));
                                    tdpModeColor = tileSeverityBlueBrush;
                                    break;
                                case 2: // Balanced - Grey
                                    tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 50, 55));
                                    tdpModeColor = tileSeverityWhiteBrush;
                                    break;
                                case 3: // Performance - Desaturated Red
                                    tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 60, 40, 40));
                                    tdpModeColor = tileSeverityRedBrush;
                                    break;
                                default: // Custom preset (no LegionModeValue) - Purple
                                    tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 42, 58));
                                    tdpModeColor = tileSeverityPurpleBrush;
                                    break;
                            }
                        }
                        else
                        {
                            // Custom mode (last item, slider-controlled)
                            int currentTdp = (int)(TDPSlider?.Value ?? 15);
                            modeText = $"Custom ({currentTdp}W)";
                            tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 42, 58));
                            tdpModeColor = tileSeverityPurpleBrush;
                        }
                    }
                    else
                    {
                        // Default hardcoded mode display
                        int mode;
                        if (isLegion && legionPerformanceMode != null)
                        {
                            mode = legionPerformanceMode.Value;
                        }
                        else
                        {
                            int[] modeValues = { 1, 2, 3, 255 };
                            mode = (selectedIndex >= 0 && selectedIndex < modeValues.Length) ? modeValues[selectedIndex] : 2;
                        }

                        int[] genericTDPValues = { 8, 15, 25 }; // Quiet, Balanced, Performance TDP values
                        switch (mode)
                        {
                            case 1: // Quiet - Desaturated Blue
                                modeText = isLegion ? "Quiet" : $"Quiet ({genericTDPValues[0]}W)";
                                tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 35, 45, 60));
                                tdpModeColor = tileSeverityBlueBrush;
                                break;
                            case 2: // Balanced - Grey
                                modeText = isLegion ? "Balanced" : $"Balanced ({genericTDPValues[1]}W)";
                                tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 50, 55));
                                tdpModeColor = tileSeverityWhiteBrush;
                                break;
                            case 3: // Performance - Desaturated Red
                                modeText = isLegion ? "Performance" : $"Perf ({genericTDPValues[2]}W)";
                                tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 60, 40, 40));
                                tdpModeColor = tileSeverityRedBrush;
                                break;
                            case 255: // Custom - Desaturated Purple
                                int currentTdp = (int)(TDPSlider?.Value ?? 15);
                                modeText = $"Custom ({currentTdp}W)";
                                tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 42, 58));
                                tdpModeColor = tileSeverityPurpleBrush;
                                break;
                            default:
                                modeText = isLegion ? "Balanced" : $"Balanced ({genericTDPValues[1]}W)";
                                tdpModeBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 50, 55));
                                tdpModeColor = tileSeverityWhiteBrush;
                                break;
                        }
                    }

                    tdpTile.StateText.Text = modeText;
                    if (win11)
                    {
                        // Background/border stay neutral like every other tile; the
                        // bottom bar carries the severity color, state text stays gray.
                        tdpTile.StateText.Foreground = offForeground;
                        if (tdpTile.AccentBar != null) tdpTile.AccentBar.Background = tdpModeColor;
                        tdpTile.TileButton.Background = tileOffBrush;
                    }
                    else
                    {
                        tdpTile.StateText.Foreground = accentForeground;
                        tdpTile.TileButton.Background = tdpModeBrush;
                    }
                }

                // AutoTDP tile
                if (qsTileMap.TryGetValue("AutoTDP", out var autoTdpTile) && autoTdpTile.TileButton != null)
                {
                    bool enabled = AutoTDPToggle?.IsOn ?? false;
                    int targetFps = (int)(AutoTDPTargetFPSSlider?.Value ?? 60);
                    string stateText = enabled ? $"{targetFps} FPS" : "Off";
                    autoTdpTile.StateText.Text = stateText;
                    autoTdpTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                    SetTileAccentBar(autoTdpTile, enabled);
                    autoTdpTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Profile tile
                if (qsTileMap.TryGetValue("Profile", out var profileTile) && profileTile.TileButton != null)
                {
                    bool perGame = perGameProfile?.Value ?? false;
                    bool defaultProfileActive = defaultGameProfileEnabled?.Value ?? false;
                    string gameName = (runningGame != null && runningGame.Value.IsValid()) ? runningGame.Value.GameId.Name : "Per-Game";

                    // Show game name with gradient when default game profile is active
                    string profileName;
                    if (defaultProfileActive)
                    {
                        // Use game name from current profile or running game
                        profileName = currentDefaultGameProfile?.GameName ?? gameName;
                        profileTile.StateText.Text = profileName;
                        profileTile.StateText.Foreground = accentForeground;
                        if (win11)
                        {
                            // Win11: background stays neutral; the "default game
                            // profile" special state moves to a purple bottom bar
                            // (distinct from the accent used for a plain per-game hit).
                            if (profileTile.AccentBar != null) profileTile.AccentBar.Background = tileSeverityPurpleBrush;
                            profileTile.TileButton.Background = tileOffBrush;
                        }
                        else
                        {
                            profileTile.TileButton.Background = tileDefaultProfileBrush;
                        }
                    }
                    else
                    {
                        profileName = perGame ? gameName : "Global";
                        profileTile.StateText.Text = profileName;
                        profileTile.StateText.Foreground = perGame ? accentForeground : offForeground;
                        SetTileAccentBar(profileTile, perGame);
                        profileTile.TileButton.Background = perGame ? tileOnBrush : tileOffBrush;
                    }

                    // Update scroll animation for long profile names (per-tile loop
                    // below also runs this for every tile, but re-running it here
                    // keeps the profile tile responsive to name changes without
                    // waiting for the next tile-state refresh pass).
                    UpdateTileScrollAnimation(profileTile);
                }

                // Performance Overlay tile
                if (qsTileMap.TryGetValue("Overlay", out var overlayTile) && overlayTile.TileButton != null)
                {
                    // (AMD Adrenalin overlay pass-through removed - RTSS only.)
                    {
                        int level = (int)(osd?.Value ?? 0);
                        string levelText;
                        switch (level)
                        {
                            case 0: levelText = "Off"; break;
                            case 1: levelText = "Basic"; break;
                            case 2: levelText = "Detailed"; break;
                            case 3: levelText = "Full"; break;
                            default: levelText = "Off"; break;
                        }
                        overlayTile.StateText.Text = levelText;
                        overlayTile.StateText.Foreground = level > 0 ? accentForeground : offForeground;
                        SetTileAccentBar(overlayTile, level > 0);
                        overlayTile.TileButton.Background = level > 0 ? tileOnBrush : tileOffBrush;
                    }
                }

                // Power Mode tile - Win11: background/border stay neutral; the
                // bottom bar carries a fixed severity color per mode.
                if (qsTileMap.TryGetValue("PowerMode", out var powerModeTile) && powerModeTile.TileButton != null)
                {
                    int mode = osPowerMode?.Value ?? 1;
                    string modeText;
                    SolidColorBrush powerModeColor;
                    switch (mode)
                    {
                        case 0: modeText = "Efficiency"; powerModeColor = tileSeverityGreenBrush; break;
                        case 1: modeText = "Balanced"; powerModeColor = tileSeverityBlueBrush; break;
                        case 2: modeText = "Performance"; powerModeColor = tileSeverityRedBrush; break;
                        default: modeText = "Balanced"; powerModeColor = tileSeverityBlueBrush; break;
                    }
                    powerModeTile.StateText.Text = modeText;
                    if (win11)
                    {
                        powerModeTile.StateText.Foreground = offForeground;
                        if (powerModeTile.AccentBar != null) powerModeTile.AccentBar.Background = powerModeColor;
                        powerModeTile.TileButton.Background = tileOffBrush;
                    }
                    else
                    {
                        powerModeTile.StateText.Foreground = mode != 1 ? accentForeground : offForeground;
                        powerModeTile.TileButton.Background = mode == 2 ? tileOnBrush : (mode == 0 ? tileActiveBrush : tileOffBrush);
                    }
                }

                // FPS Limit tile
                if (qsTileMap.TryGetValue("FPSLimit", out var fpsLimitTile) && fpsLimitTile.TileButton != null)
                {
                    int limit = fpsLimit?.Value ?? 0;
                    string limitText = limit == 0 ? "Off" : $"{limit}";
                    fpsLimitTile.StateText.Text = limitText;
                    fpsLimitTile.StateText.Foreground = limit > 0 ? accentForeground : offForeground;
                    SetTileAccentBar(fpsLimitTile, limit > 0);
                    fpsLimitTile.TileButton.Background = limit > 0 ? tileOnBrush : tileOffBrush;
                }

                // Resolution tile - blocked (whole tile dimmed + disabled) when only an external
                // monitor is active, since the resolution override only applies to the built-in panel.
                if (qsTileMap.TryGetValue("Resolution", out var resTile) && resTile.TileButton != null)
                {
                    string currentRes = resolution?.Value ?? "1920x1080";
                    resTile.StateText.Text = _internalPanelActive ? currentRes : "Built-in Only";
                    resTile.StateText.Foreground = _internalPanelActive ? accentForeground : offForeground;
                    SetTileAccentBar(resTile, _internalPanelActive);
                    resTile.TileButton.Background = tileOffBrush;
                    ApplyPanelGateVisual(resTile, _internalPanelActive);
                }

                // Refresh Rate tile - blocked (whole tile dimmed + disabled) when only an external
                // monitor is active, same reasoning as the Resolution tile above.
                if (qsTileMap.TryGetValue("RefreshRate", out var refreshRateTile) && refreshRateTile.TileButton != null)
                {
                    int currentRate = refreshRate?.Value ?? 60;
                    refreshRateTile.StateText.Text = _internalPanelActive ? $"{currentRate} Hz" : "Built-in Only";
                    refreshRateTile.StateText.Foreground = _internalPanelActive ? accentForeground : offForeground;
                    SetTileAccentBar(refreshRateTile, _internalPanelActive);
                    refreshRateTile.TileButton.Background = tileOffBrush;
                    ApplyPanelGateVisual(refreshRateTile, _internalPanelActive);
                }

                // Rotation tile - blocked (whole tile dimmed + disabled) when only an external
                // monitor is active, since display rotation only applies to the built-in panel.
                if (qsTileMap.TryGetValue("Rotation", out var rotationTile) && rotationTile.TileButton != null)
                {
                    if (_internalPanelActive)
                    {
                        string orientationText = displayOrientation?.GetOrientationText() ?? "Landscape";
                        bool isPortrait = (displayOrientation?.Value ?? 0) == 1 || (displayOrientation?.Value ?? 0) == 3;
                        rotationTile.StateText.Text = orientationText;
                        rotationTile.StateText.Foreground = isPortrait ? accentForeground : offForeground;
                        SetTileAccentBar(rotationTile, isPortrait);
                        rotationTile.TileButton.Background = isPortrait ? tileOnBrush : tileOffBrush;
                    }
                    else
                    {
                        rotationTile.StateText.Text = "Built-in Only";
                        rotationTile.StateText.Foreground = offForeground;
                        SetTileAccentBar(rotationTile, false);
                        rotationTile.TileButton.Background = tileOffBrush;
                    }
                    ApplyPanelGateVisual(rotationTile, _internalPanelActive);
                }

                // HDR tile
                if (qsTileMap.TryGetValue("HDR", out var hdrTile) && hdrTile.TileButton != null)
                {
                    bool supported = hdrSupported?.Value ?? false;
                    bool enabled = hdrEnabled?.Value ?? false;
                    hdrTile.StateText.Text = !supported ? "N/A" : (enabled ? "On" : "Off");
                    hdrTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                    SetTileAccentBar(hdrTile, enabled);
                    hdrTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Lossless Scaling tile
                if (qsTileMap.TryGetValue("LosslessScaling", out var lsTile) && lsTile.TileButton != null)
                {
                    bool enabled = losslessScalingEnabled?.Value ?? false;
                    lsTile.StateText.Text = enabled ? "On" : "Off";
                    lsTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                    SetTileAccentBar(lsTile, enabled);
                    lsTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // RIS (Radeon Image Sharpening) tile
                if (qsTileMap.TryGetValue("RIS", out var risTile) && risTile.TileButton != null)
                {
                    bool supported = amdImageSharpeningSupported?.Value ?? false;
                    bool enabled = amdImageSharpeningEnabled?.Value ?? false;
                    risTile.StateText.Text = !supported ? "N/A" : (enabled ? "On" : "Off");
                    risTile.StateText.Foreground = enabled ? tileSeverityRedBrush : offForeground;
                    if (risTile.AccentBar != null) risTile.AccentBar.Background = enabled ? tileSeverityRedBrush : tileBarOffBrush;
                    risTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // AFMF tile
                if (qsTileMap.TryGetValue("AFMF", out var afmfTile) && afmfTile.TileButton != null)
                {
                    bool supported = amdFluidMotionFrameSupported?.Value ?? false;
                    bool enabled = amdFluidMotionFrameEnabled?.Value ?? false;
                    afmfTile.StateText.Text = !supported ? "N/A" : (enabled ? "On" : "Off");
                    afmfTile.StateText.Foreground = enabled ? tileSeverityRedBrush : offForeground;
                    if (afmfTile.AccentBar != null) afmfTile.AccentBar.Background = enabled ? tileSeverityRedBrush : tileBarOffBrush;
                    afmfTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // RSR tile
                if (qsTileMap.TryGetValue("RSR", out var rsrTile) && rsrTile.TileButton != null)
                {
                    bool supported = amdRadeonSuperResolutionSupported?.Value ?? false;
                    bool enabled = amdRadeonSuperResolutionEnabled?.Value ?? false;
                    rsrTile.StateText.Text = !supported ? "N/A" : (enabled ? "On" : "Off");
                    rsrTile.StateText.Foreground = enabled ? tileSeverityRedBrush : offForeground;
                    if (rsrTile.AccentBar != null) rsrTile.AccentBar.Background = enabled ? tileSeverityRedBrush : tileBarOffBrush;
                    rsrTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Anti-Lag tile
                if (qsTileMap.TryGetValue("AntiLag", out var antiLagTile) && antiLagTile.TileButton != null)
                {
                    bool supported = amdRadeonAntiLagSupported?.Value ?? false;
                    bool enabled = amdRadeonAntiLagEnabled?.Value ?? false;
                    antiLagTile.StateText.Text = !supported ? "N/A" : (enabled ? "On" : "Off");
                    antiLagTile.StateText.Foreground = enabled ? tileSeverityRedBrush : offForeground;
                    if (antiLagTile.AccentBar != null) antiLagTile.AccentBar.Background = enabled ? tileSeverityRedBrush : tileBarOffBrush;
                    antiLagTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Radeon Chill tile
                if (qsTileMap.TryGetValue("RadeonChill", out var chillTile) && chillTile.TileButton != null)
                {
                    bool supported = amdRadeonChillSupported?.Value ?? false;
                    bool enabled = amdRadeonChillEnabled?.Value ?? false;
                    chillTile.StateText.Text = !supported ? "N/A" : (enabled ? "On" : "Off");
                    chillTile.StateText.Foreground = enabled ? tileSeverityRedBrush : offForeground;
                    if (chillTile.AccentBar != null) chillTile.AccentBar.Background = enabled ? tileSeverityRedBrush : tileBarOffBrush;
                    chillTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // CPU Boost tile
                if (qsTileMap.TryGetValue("CPUBoost", out var boostTile) && boostTile.TileButton != null)
                {
                    bool enabled = cpuBoost?.Value ?? false;
                    boostTile.StateText.Text = enabled ? "On" : "Off";
                    boostTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                    SetTileAccentBar(boostTile, enabled);
                    boostTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // EPP tile - Win11: background/border stay neutral; the bottom bar
                // carries a fixed severity color banded around the 0/30/80/100
                // anchors: 0 = gray (matches "off"), ~1-55 = green, ~56-90 = blue,
                // ~91-100 = red.
                if (qsTileMap.TryGetValue("EPP", out var eppTile) && eppTile.TileButton != null)
                {
                    int eppValue = (int)(cpuEPP?.Value ?? 0);
                    eppTile.StateText.Text = $"{eppValue}%";
                    if (win11)
                    {
                        SolidColorBrush eppColor;
                        if (eppValue <= 0) eppColor = offForeground;
                        else if (eppValue <= 55) eppColor = tileSeverityGreenBrush;
                        else if (eppValue <= 90) eppColor = tileSeverityBlueBrush;
                        else eppColor = tileSeverityRedBrush;
                        eppTile.StateText.Foreground = offForeground;
                        if (eppTile.AccentBar != null) eppTile.AccentBar.Background = eppColor;
                        eppTile.TileButton.Background = tileOffBrush;
                    }
                    else
                    {
                        eppTile.StateText.Foreground = accentForeground;
                        eppTile.TileButton.Background = eppValue > 50 ? tileActiveBrush : tileOffBrush;
                    }
                }

                // Keyboard trigger tile - Win11: action-colored subtitle + bar (it
                // always fires an action, it doesn't toggle); background stays
                // the same neutral as every other tile.
                if (qsTileMap.TryGetValue("Keyboard", out var keyboardTile) && keyboardTile.TileButton != null)
                {
                    keyboardTile.StateText.Text = "Open";
                    if (win11)
                    {
                        keyboardTile.StateText.Foreground = tileActionBrush;
                        if (keyboardTile.AccentBar != null) keyboardTile.AccentBar.Background = tileActionBrush;
                        keyboardTile.TileButton.Background = tileOffBrush;
                    }
                    else
                    {
                        keyboardTile.StateText.Foreground = accentForeground;
                        keyboardTile.TileButton.Background = tileTriggerBrush;
                    }
                }

                // Custom shortcut tiles - Win11: same action-colored treatment as Keyboard.
                foreach (var shortcutTile in qsCustomShortcuts)
                {
                    if (shortcutTile.TileButton != null && shortcutTile.StateText != null)
                    {
                        shortcutTile.StateText.Text = shortcutTile.CustomShortcut ?? "Run";
                        if (win11)
                        {
                            shortcutTile.StateText.Foreground = tileActionBrush;
                            if (shortcutTile.AccentBar != null) shortcutTile.AccentBar.Background = tileActionBrush;
                            shortcutTile.TileButton.Background = tileOffBrush;
                        }
                        else
                        {
                            shortcutTile.StateText.Foreground = accentForeground;
                            shortcutTile.TileButton.Background = tileTriggerBrush;
                        }
                    }
                }

                // Legion Touchpad tile
                if (qsTileMap.TryGetValue("LegionTouchpad", out var touchpadTile) && touchpadTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        bool enabled = legionTouchpadEnabled?.Value ?? false;
                        touchpadTile.StateText.Text = enabled ? "On" : "Off";
                        touchpadTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                        SetTileAccentBar(touchpadTile, enabled);
                        touchpadTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                    }
                }

                // Touchscreen tile
                if (qsTileMap.TryGetValue("Touchscreen", out var touchscreenTile) && touchscreenTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        bool enabled = touchscreenEnabled?.Value ?? true;
                        touchscreenTile.StateText.Text = enabled ? "On" : "Off";
                        touchscreenTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                        SetTileAccentBar(touchscreenTile, enabled);
                        touchscreenTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                    }
                }

                // Legion Light Mode tile
                if (qsTileMap.TryGetValue("LegionLightMode", out var lightTile) && lightTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        int mode = legionLightMode?.Value ?? 0;
                        string modeText;
                        switch (mode)
                        {
                            case 0: modeText = "Off"; break;
                            case 1: modeText = "Static"; break;
                            case 2: modeText = "Breathing"; break;
                            case 3: modeText = "Rainbow"; break;
                            case 4: modeText = "Spiral"; break;
                            default: modeText = "Off"; break;
                        }
                        lightTile.StateText.Text = modeText;
                        lightTile.StateText.Foreground = mode > 0 ? accentForeground : offForeground;
                        SetTileAccentBar(lightTile, mode > 0);
                        lightTile.TileButton.Background = mode > 0 ? tileOnBrush : tileOffBrush;
                    }
                }

                // Legion Desktop Controls tile
                if (qsTileMap.TryGetValue("LegionDesktopControls", out var desktopTile) && desktopTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        bool enabled = LegionDesktopControlsToggle?.IsOn ?? false;
                        desktopTile.StateText.Text = enabled ? "On" : "Off";
                        desktopTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                        SetTileAccentBar(desktopTile, enabled);
                        desktopTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                    }
                }

                // Legion Remap Controls tile
                if (qsTileMap.TryGetValue("LegionRemapControls", out var remapTile) && remapTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        bool isGameProfile = LegionControllerProfileToggle?.IsOn == true && HasValidGame(currentGameName);
                        string profileName = isGameProfile ? currentGameName : "Global";
                        // Truncate long names
                        if (profileName.Length > 10)
                            profileName = profileName.Substring(0, 9) + "…";
                        remapTile.StateText.Text = profileName;
                        remapTile.StateText.Foreground = isGameProfile ? accentForeground : offForeground;
                        SetTileAccentBar(remapTile, isGameProfile);
                        remapTile.TileButton.Background = isGameProfile ? tileOnBrush : tileOffBrush;
                    }
                }

                // Legion Charge Limit tile (80% battery limit)
                if (qsTileMap.TryGetValue("LegionChargeLimit", out var chargeLimitTile) && chargeLimitTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        bool enabled = legionChargeLimit?.Value ?? false;
                        chargeLimitTile.StateText.Text = enabled ? "80%" : "Off";
                        chargeLimitTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                        SetTileAccentBar(chargeLimitTile, enabled);
                        chargeLimitTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                    }
                }

                // Legion Power Light tile
                if (qsTileMap.TryGetValue("LegionPowerLight", out var powerLightTile) && powerLightTile.TileButton != null)
                {
                    if (legionGoDetected?.Value == true)
                    {
                        bool enabled = legionPowerLight?.Value ?? false;
                        powerLightTile.StateText.Text = enabled ? "On" : "Off";
                        powerLightTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                        SetTileAccentBar(powerLightTile, enabled);
                        powerLightTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                    }
                }

                // Controller tile (ControllerEmuPower) — single on/off action; the state
                // label still shows the active VIIPER virtual-device tag when enabled
                // (Xbox / DS4 / DS Edge / Steam / Switch), "Off"/"N/A" otherwise.
                if (qsTileMap.TryGetValue("ControllerEmuPower", out var cepTile) && cepTile.TileButton != null)
                {
                    bool available = controllerEmulationAvailable?.Value == true;
                    bool enabled = available && (controllerEmulationEnabled?.Value == true);
                    string label;
                    if (!available)
                    {
                        label = "N/A";
                    }
                    else if (!enabled)
                    {
                        label = "Off";
                    }
                    else
                    {
                        string device = viiperDeviceType?.Value ?? "";
                        switch (device)
                        {
                            case "xbox360": label = "Xbox"; break;
                            case "dualshock4": label = "DS4"; break;
                            case "dualsenseedge": label = "DS Edge"; break;
                            case "xboxelite2": label = "Xbox"; break;
                            case "steam-generic": label = "Steam"; break;
                            case "sony": label = "Sony"; break;
                            case "nintendo": label = "Switch"; break;
                            case "switchpro": label = "Switch"; break;
                            case "joycon-left": label = "JoyL"; break;
                            case "joycon-right": label = "JoyR"; break;
                            case "joycon-pair": label = "JoyPair"; break;
                            default: label = "On"; break;
                        }
                    }
                    if (cepTile.StateText != null)
                    {
                        cepTile.StateText.Text = label;
                        cepTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                    }
                    SetTileAccentBar(cepTile, enabled);
                    cepTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Fan Full Speed tile (Legion or GPD)
                if (qsTileMap.TryGetValue("LegionFanFullSpeed", out var fanFullSpeedTile) && fanFullSpeedTile.TileButton != null)
                {
                    bool enabled = false;
                    if (legionGoDetected?.Value == true)
                    {
                        enabled = legionFanFullSpeed?.Value ?? false;
                    }
                    else if (gpdDetected?.Value == true)
                    {
                        enabled = gpdFanMaxActive;
                    }
                    fanFullSpeedTile.StateText.Text = enabled ? "On" : "Off";
                    fanFullSpeedTile.StateText.Foreground = enabled ? accentForeground : offForeground;
                    SetTileAccentBar(fanFullSpeedTile, enabled);
                    fanFullSpeedTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Legion Vibration intensity tile
                if (qsTileMap.TryGetValue("LegionVibration", out var vibrationTile) && vibrationTile.TileButton != null && legionGoDetected?.Value == true)
                {
                    int level = legionVibration?.Value ?? 0;
                    string levelText;
                    switch (level)
                    {
                        case 1: levelText = "Weak"; break;
                        case 2: levelText = "Medium"; break;
                        case 3: levelText = "Strong"; break;
                        default: levelText = "Off"; break;
                    }
                    vibrationTile.StateText.Text = levelText;
                    vibrationTile.StateText.Foreground = level > 0 ? accentForeground : offForeground;
                    SetTileAccentBar(vibrationTile, level > 0);
                    vibrationTile.TileButton.Background = level > 0 ? tileOnBrush : tileOffBrush;
                }

                // Legion Vibration Mode tile (0-4: FPS, Racing, AVG, SPG, RPG)
                if (qsTileMap.TryGetValue("LegionVibrationMode", out var vibrationModeTile) && vibrationModeTile.TileButton != null && legionGoDetected?.Value == true)
                {
                    // legionVibrationMode.Value is 1-based (FPS=1, Racing=2, AVG=3, SPG=4,
                    // RPG=5 — VibrationMode enum in LegionGoController.cs), not 0-based.
                    int vibMode = legionVibrationMode?.Value ?? 1;
                    string vibModeText;
                    switch (vibMode)
                    {
                        case 1: vibModeText = "FPS"; break;
                        case 2: vibModeText = "Racing"; break;
                        case 3: vibModeText = "AVG"; break;
                        case 4: vibModeText = "SPG"; break;
                        case 5: vibModeText = "RPG"; break;
                        default: vibModeText = "FPS"; break;
                    }
                    vibrationModeTile.StateText.Text = vibModeText;
                    vibrationModeTile.StateText.Foreground = accentForeground;
                    SetTileAccentBar(vibrationModeTile, true);
                    vibrationModeTile.TileButton.Background = tileOnBrush;
                }

                // Screen Saver tile
                if (qsTileMap.TryGetValue("ScreenSaver", out var screenSaverTile) && screenSaverTile.TileButton != null)
                {
                    bool enabled = screenSaverEnabled;
                    if (enabled)
                    {
                        // Don't overwrite countdown text — let the timer handle it
                        screenSaverTile.StateText.Foreground = accentForeground;
                    }
                    else
                    {
                        screenSaverTile.StateText.Text = "Off";
                        screenSaverTile.StateText.Foreground = offForeground;
                    }
                    SetTileAccentBar(screenSaverTile, enabled);
                    screenSaverTile.TileButton.Background = enabled ? tileOnBrush : tileOffBrush;
                }

                // Battery tile - device battery in title, controllers in state text
                if (qsTileMap.TryGetValue("Battery", out var batteryTile) && batteryTile.TileButton != null)
                {
                    // Get device battery info (hide bolt at 100%)
                    int deviceBat = PowerManager.RemainingChargePercent;
                    // On AC = not NotPresent, matching the isOnAC check used elsewhere. NOT
                    // == Adequate, which flips to Inadequate once the battery hits 100% (the
                    // charger stops actively drawing current), wrongly showing the non-charging
                    // icon on a fully-charged, still-plugged-in device.
                    bool deviceCharging = PowerManager.PowerSupplyStatus != PowerSupplyStatus.NotPresent;
                    string deviceIndicator = (deviceCharging && deviceBat < 100) ? "⚡" : "";

                    // Get the tile content elements
                    var content = batteryTile.TileButton.Content as StackPanel;
                    var iconElement = content?.Children.Count >= 1 ? content.Children[0] as FontIcon : null;
                    var labelText = content?.Children.Count >= 2 ? content.Children[1] as TextBlock : null;

                    // Update battery icon based on level and charging state
                    // Battery icons: \uE850-\uE859 (0-9), \uE83F (full)
                    // Charging icons: \uE85A-\uE863 (0-9), \uEBB5 (charging full)
                    if (iconElement != null)
                    {
                        string glyph;
                        if (deviceCharging)
                        {
                            // Charging icons
                            if (deviceBat >= 90) glyph = "\uEA93";      // Full charging (BatteryCharging10)
                            else if (deviceBat >= 70) glyph = "\uE862"; // Charging 8
                            else if (deviceBat >= 50) glyph = "\uE85F"; // Charging 5
                            else if (deviceBat >= 30) glyph = "\uE85C"; // Charging 2
                            else glyph = "\uE85A";                       // Charging 0
                        }
                        else
                        {
                            // Normal battery icons
                            if (deviceBat >= 90) glyph = "\uE83F";      // Full
                            else if (deviceBat >= 70) glyph = "\uE858"; // Battery 8
                            else if (deviceBat >= 50) glyph = "\uE855"; // Battery 5
                            else if (deviceBat >= 30) glyph = "\uE852"; // Battery 2
                            else glyph = "\uE850";                       // Battery 0 (low)
                        }
                        iconElement.Glyph = glyph;
                    }

                    string stateText;
                    SolidColorBrush bgBrush;
                    int minBat = deviceBat; // Start with device battery

                    // Update title with device battery
                    if (labelText != null)
                    {
                        labelText.Text = $"{deviceBat}%{deviceIndicator}";
                    }

                    if (legionGoDetected?.Value == true)
                    {
                        int leftBat = controllerBatteryLeft?.Value ?? -1;
                        int rightBat = controllerBatteryRight?.Value ?? -1;
                        bool leftCharging = controllerChargingLeft?.Value ?? false;
                        bool rightCharging = controllerChargingRight?.Value ?? false;

                        if (leftBat > 0 && rightBat > 0)
                        {
                            // Controllers connected - show L/R with % (hide bolt at 100%)
                            string leftIndicator = (leftCharging && leftBat < 100) ? "⚡" : "";
                            string rightIndicator = (rightCharging && rightBat < 100) ? "⚡" : "";
                            stateText = $"L:{leftBat}%{leftIndicator} R:{rightBat}%{rightIndicator}";

                            // Color based on lowest of all batteries
                            minBat = Math.Min(deviceBat, Math.Min(leftBat, rightBat));
                        }
                        else
                        {
                            // Controllers not connected
                            stateText = "No Ctrl";
                        }
                    }
                    else
                    {
                        // Not Legion Go - just show "Device" in state
                        stateText = "Device";
                    }

                    // Color based on minimum battery level
                    if (minBat < 20)
                        bgBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 60, 35, 35)); // Red
                    else if (minBat < 50)
                        bgBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 60, 55, 35)); // Yellow
                    else
                        bgBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 35, 55, 40)); // Green

                    batteryTile.StateText.Text = stateText;
                    if (win11)
                    {
                        // Win11: background stays neutral - our min-of-all-batteries
                        // severity keeps its meaning but moves to the bottom bar and
                        // subtitle color (the fork pinned this tile to green; we keep
                        // our charge-level semantics and only move the presentation).
                        SolidColorBrush batSeverity = minBat < 20 ? tileSeverityRedBrush
                            : (minBat < 50 ? tileSeverityYellowBrush : tileSeverityGreenBrush);
                        batteryTile.StateText.Foreground = batSeverity;
                        if (batteryTile.AccentBar != null) batteryTile.AccentBar.Background = batSeverity;
                        batteryTile.TileButton.Background = tileOffBrush;
                    }
                    else
                    {
                        batteryTile.StateText.Foreground = accentForeground;
                        batteryTile.TileButton.Background = bgBrush;
                    }
                }

                // Re-evaluate scrolling for every tile whose state text may have
                // changed above. Text that fits centers; text that overflows the
                // tile's column starts the marquee loop.
                foreach (var t in qsTileDefinitions)
                {
                    if (t?.StateText != null && t.StateTextCanvas != null)
                    {
                        UpdateTileScrollAnimation(t);
                    }
                }

                // Re-wire the tile D-pad links: the state pass above may have flipped
                // IsEnabled (built-in-panel gate on Resolution/Rotation), and an
                // explicit XYFocus link pointing at a now-disabled tile dead-ends
                // navigation instead of skipping over it.
                if (qsMainTileButtonRows != null)
                {
                    WireTileGridXYFocus(qsMainTileButtonRows);
                }

                Logger.Debug("Quick Settings tile states updated");
            }
            catch (Exception ex)
            {
                Logger.Error($"Error updating Quick Settings tile states: {ex.Message}");
            }
        }

    }
}
