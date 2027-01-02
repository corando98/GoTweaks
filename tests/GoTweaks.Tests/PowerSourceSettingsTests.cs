using System.Collections.Generic;
using System.Text.Json;
using XboxGamingBarHelper.Power;
using XboxGamingBarHelper.Settings;
using Xunit;

namespace XboxGamingBarHelper.Settings
{
    // Stand in for WinRT/file storage. Only strings survive a helper restart.
    internal static class LocalSettingsHelper
    {
        internal static readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        internal static void SetValue(string key, string value) => Values[key] = value;
        internal static void Remove(string key) => Values.Remove(key);
        internal static bool TryGetValue<T>(string key, out T value)
        {
            bool found = Values.TryGetValue(key, out var stored);
            value = (T)(object)stored;
            return found;
        }
    }
}

namespace GoTweaks.Tests
{
    public partial class PowerSourceSettingsTests
    {
        private const string Both = @"{""Global"":{""AcTdp"":28,""DcCpuBoost"":false,""DcFpsLimit"":0},
            ""GameName"":""Hollow Knight"",""Game"":{""AcTdp"":20,""DcAutoTdp"":true,""DcAutoTdpFps"":45}}";

        public PowerSourceSettingsTests() => LocalSettingsHelper.Values.Clear();

        [Fact]
        public void RestartKeepsFlagsAndOnlyReturnsGameValuesForTheSameGame()
        {
            PowerSourceSettings.SaveValues(Both);
            PowerSourceSettings.SaveFlags(@"{""TDP"":false,""AutoTDP"":true}");
            var flags = PowerSourceSettings.LoadFlags();
            Assert.False(flags["TDP"]);
            Assert.True(flags["AutoTDP"]);

            var set = PowerSourceSettings.LoadValues();
            Assert.Equal(28, set.For(null).AcTdp);
            Assert.False(set.For(null).DcCpuBoost);
            Assert.Equal(0, set.For(null).DcFpsLimit);
            Assert.Null(set.For(null).DcAutoTdp);
            Assert.Same(PowerSourceValues.None, set.For("Another Game"));
            Assert.Equal(20, set.For("hollow knight").AcTdp);
            Assert.True(set.For("Hollow Knight").DcAutoTdp);
            Assert.Equal(45, set.For("Hollow Knight").DcAutoTdpFps);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("null")]
        [InlineData("{}")]
        [InlineData(@"{""Global"":null,""Game"":null}")]
        [InlineData(@"{""Global"":{},""Game"":{""AcTdp"":20}}")]
        public void DisabledOrMissingSplitsClearTheSnapshot(string json)
        {
            PowerSourceSettings.SaveValues(Both);
            Assert.Same(PowerSourceSet.Empty, PowerSourceSettings.SaveValues(json));
            Assert.Empty(LocalSettingsHelper.Values);
            Assert.Same(PowerSourceSet.Empty, PowerSourceSettings.LoadValues());
        }

        [Fact]
        public void ReplacingOneSplitDoesNotRetainTheOther()
        {
            PowerSourceSettings.SaveValues(Both);
            PowerSourceSettings.SaveValues(@"{""GameName"":""Other"",""Game"":{""AcTdp"":17}}");
            var set = PowerSourceSettings.LoadValues();
            Assert.Same(PowerSourceValues.None, set.For(null));
            Assert.Same(PowerSourceValues.None, set.For("Hollow Knight"));
            Assert.Equal(17, set.For("Other").AcTdp);

            PowerSourceSettings.SaveValues(@"{""Global"":{""AcTdp"":25},""Game"":null}");
            Assert.Same(PowerSourceValues.None, PowerSourceSettings.LoadValues().For("Other"));
        }

        [Fact]
        public void InvalidMessagesDoNotReplaceValidSettings()
        {
            PowerSourceSettings.SaveValues(Both);
            PowerSourceSettings.SaveFlags(@"{""TDP"":false}");
            Assert.ThrowsAny<JsonException>(() => PowerSourceSettings.SaveValues(@"{""Global"":{""AcTdp"":true}}"));
            Assert.ThrowsAny<JsonException>(() => PowerSourceSettings.SaveFlags(@"{""TDP"":42}"));
            Assert.Equal(28, PowerSourceSettings.LoadValues().For(null).AcTdp);
            Assert.False(PowerSourceSettings.LoadFlags()["TDP"]);
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[]")]
        [InlineData(@"{""GameName"":1,""Game"":{""AcTdp"":17}}")]
        [InlineData(@"{""Global"":{""AcTdp"":""bad""}}")]
        public void UnreadableSettingsAreIgnored(string json)
        {
            LocalSettingsHelper.SetValue("PowerSourceProfileValues", json);
            LocalSettingsHelper.SetValue("ProfileSaveFlags", json);
            Assert.Same(PowerSourceSet.Empty, PowerSourceSettings.LoadValues());
            Assert.Null(PowerSourceSettings.LoadFlags());
        }
    }
}
