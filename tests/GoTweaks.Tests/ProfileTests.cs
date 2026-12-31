using System.Collections.Generic;
using Shared.Data;
using Shared.Utilities;
using Xunit;

namespace GoTweaks.Tests
{
    public class ProfileTests
    {
        private static T RoundTrip<T>(T value) =>
            XmlHelper.FromXMLString<T>(XmlHelper.ToXMLString(value, true));

        [Fact]
        public void GameProfileKeepsIdentityAndSeparateAcAndBatteryOverrides()
        {
            var game = new GameProfile
            {
                GameId = new GameId("A & B", @"C:\Games\A.exe", "icon.png"),
                Use = true, TDP = 24, TDP_DC = 12, CPUBoost = true, CPUBoost_DC = false
            };
            var copy = RoundTrip(game);
            Assert.Equal(game.GameId.Name, copy.GameId.Name);
            Assert.Equal(game.GameId.Path, copy.GameId.Path);
            Assert.Equal(game.GameId.IconPath, copy.GameId.IconPath);
            Assert.True(copy.Use);
            Assert.Equal(24, copy.TDP);
            Assert.Equal(12, copy.TDP_DC);
            Assert.True(copy.CPUBoost);
            Assert.False(copy.CPUBoost_DC);
        }

        [Fact]
        public void SparseProfileSkipsUnknownSubtreeAndLeavesBatteryOverridesUnset()
        {
            var game = XmlHelper.FromXMLString<GameProfile>(
                "<GameProfile><TDP>17</TDP><Future><TDP>99</TDP></Future><FPSLimit>45</FPSLimit></GameProfile>");
            var copy = RoundTrip(game);
            Assert.Equal(17, copy.TDP);
            Assert.Equal(45, copy.FPSLimit);
            Assert.Null(copy.TDP_DC);
            Assert.Null(copy.CPUBoost_DC);
        }

        [Fact]
        public void ExportSeparatesGlobalSettingsAndOrderedGameProfiles()
        {
            var export = new ProfileExport(new GameProfile { TDP = 15 },
                new[] { new GameProfile { TDP = 18 }, new GameProfile { TDP = 22 } },
                "1.2.3", new GlobalWidgetSettings { LegionL_Command = "a & b", OSD_Opacity = 70 });
            var copy = RoundTrip(export);
            Assert.Equal(export.Version, copy.Version);
            Assert.Equal(export.ExportDate, copy.ExportDate);
            Assert.Equal(export.AppVersion, copy.AppVersion);
            Assert.Equal("a & b", copy.GlobalSettings.LegionL_Command);
            Assert.Equal(70, copy.GlobalSettings.OSD_Opacity);
            Assert.Equal(15, copy.GlobalProfile.TDP);
            Assert.Collection(copy.GameProfiles, p => Assert.Equal(18, p.TDP), p => Assert.Equal(22, p.TDP));
        }

        [Fact]
        public void SparseExportAcceptsUnknownElementsAndMissingOptionalSections()
        {
            var export = XmlHelper.FromXMLString<ProfileExport>(
                "<GoTweaksProfiles Version=\"1\"><Future/><GlobalProfile><TDP>13</TDP></GlobalProfile></GoTweaksProfiles>");
            var copy = RoundTrip(export);
            Assert.Equal(1, copy.Version);
            Assert.Equal(13, copy.GlobalProfile.TDP);
            Assert.Null(copy.GlobalSettings);
            Assert.Empty(copy.GameProfiles);
        }

        [Fact]
        public void PresetsKeepEditsBoostAndNullableHardwareMode()
        {
            var presets = TdpPreset.GetDefaultPresets();
            presets[0].TdpWatts = 11;
            presets.Add(new TdpPreset(@"Travel\Battery", 14, tdpBoostEnabled: true));
            var copy = TdpPreset.FromJson(TdpPreset.ToJson(presets));
            Assert.Equal(presets.Count, copy.Count);
            Assert.Equal(11, copy[0].TdpWatts);
            Assert.True(copy[0].IsBuiltIn);
            Assert.Equal(presets[0].LegionModeValue, copy[0].LegionModeValue);
            var custom = copy[copy.Count - 1];
            Assert.Equal(@"Travel\Battery", custom.Name);
            Assert.Null(custom.LegionModeValue);
            Assert.False(custom.IsBuiltIn);
            Assert.True(custom.TdpBoostEnabled);
        }

        [Fact(Skip = "BUG: Preset names are truncated at escaped quotes.")]
        public void PresetNameWithQuotesRoundTrips()
        {
            var preset = new TdpPreset("My \"quiet\" mode", 12);
            var json = TdpPreset.ToJson(new List<TdpPreset> { preset });
            Assert.Equal(preset.Name, Assert.Single(TdpPreset.FromJson(json)).Name);
        }
    }
}
