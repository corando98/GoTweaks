using System.Collections.Generic;
using System.Text.Json;
using XboxGamingBarHelper.Power;

namespace XboxGamingBarHelper.Settings
{
    internal static class PowerSourceSettings
    {
        private const string ValuesKey = "PowerSourceProfileValues";
        private const string FlagsKey = "ProfileSaveFlags";

        internal static PowerSourceSet LoadValues()
        {
            if (!LocalSettingsHelper.TryGetValue<string>(ValuesKey, out var json)) return PowerSourceSet.Empty;
            try { return ParseValues(json); }
            catch (JsonException) { return PowerSourceSet.Empty; }
        }

        internal static PowerSourceSet SaveValues(string json)
        {
            // Each message replaces both profiles, including any omitted or disabled split.
            var set = ParseValues(json);
            if (set == PowerSourceSet.Empty) LocalSettingsHelper.Remove(ValuesKey);
            else LocalSettingsHelper.SetValue(ValuesKey, json);
            return set;
        }

        internal static Dictionary<string, bool> LoadFlags()
        {
            if (!LocalSettingsHelper.TryGetValue<string>(FlagsKey, out var json) || json == null) return null;
            try { return JsonSerializer.Deserialize<Dictionary<string, bool>>(json); }
            catch (JsonException) { return null; }
        }

        internal static Dictionary<string, bool> SaveFlags(string json)
        {
            var flags = JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
            if (flags != null) LocalSettingsHelper.SetValue(FlagsKey, json);
            return flags;
        }

        private static PowerSourceSet ParseValues(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return PowerSourceSet.Empty;
            using (var doc = JsonDocument.Parse(json))
            {
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Null) return PowerSourceSet.Empty;
                if (root.ValueKind != JsonValueKind.Object) throw new JsonException();

                string gameName = root.TryGetProperty("GameName", out var name) ? name.Deserialize<string>() : null;
                var global = ParseProfile(root, "Global");
                var game = string.IsNullOrWhiteSpace(gameName) ? null : ParseProfile(root, "Game");
                return global == null && game == null ? PowerSourceSet.Empty : new PowerSourceSet(global, gameName, game);
            }
        }

        private static PowerSourceValues ParseProfile(JsonElement root, string key)
        {
            if (!root.TryGetProperty(key, out var values) || values.ValueKind == JsonValueKind.Null) return null;
            if (values.ValueKind != JsonValueKind.Object) throw new JsonException();

            bool populated = false;
            T? Field<T>(string field) where T : struct
            {
                if (!values.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
                    return null;
                populated = true;
                return value.Deserialize<T>();
            }

            var profile = new PowerSourceValues(Field<int>, Field<bool>);
            return populated ? profile : null;
        }
    }
}
