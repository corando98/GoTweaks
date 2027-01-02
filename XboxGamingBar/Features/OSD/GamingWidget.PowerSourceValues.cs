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
        /// Sends the separate AC and DC values of the global profile and of the current game to
        /// the helper, which applies the right ones when the charger changes, even while the
        /// widget sleeps. A profile without separate values is sent as null: nothing has to
        /// change for it. Sending the global values there replaced a game's own wattage.
        /// Call this on pipe connect and whenever a profile with separate values is loaded,
        /// edited or switched to.
        /// </summary>
        internal void SendPowerSourceProfileValuesToHelper()
        {
            if (DesktopActive || (DesktopEnabled && !HasValidGame(currentGameName))) return;
            try
            {
                if (!App.IsConnected) return;

                bool game = HasValidGame(currentGameName) && GetPerGamePowerSourceProfileEnabled(currentGameName)
                    && ApplicationData.Current.LocalSettings.Containers.ContainsKey($"Profile_Game_{currentGameName}_AC");

                var jsonObj = new Windows.Data.Json.JsonObject();
                jsonObj["Global"] = GetGlobalPowerSourceProfileEnabled()
                    ? PowerSourceValuesToJson(acProfile, dcProfile) : Windows.Data.Json.JsonValue.CreateNullValue();
                jsonObj["Game"] = game
                    ? PowerSourceValuesToJson(gameACProfile, gameDCProfile) : Windows.Data.Json.JsonValue.CreateNullValue();
                jsonObj["GameName"] = Windows.Data.Json.JsonValue.CreateStringValue(currentGameName ?? "");

                var request = new Windows.Foundation.Collections.ValueSet
                {
                    { "Command", (int)Shared.Enums.Command.Set },
                    { "Function", (int)Shared.Enums.Function.PowerSourceProfileValues },
                    { "Content", jsonObj.Stringify() },
                };
                App.PipeClient?.SendValueSet(request);
                Logger.Info($"Sent PowerSourceProfileValues to helper: {request["Content"]}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Error sending PowerSourceProfileValues: {ex.Message}");
            }
        }

        private static Windows.Data.Json.IJsonValue PowerSourceValuesToJson(PerformanceProfile ac, PerformanceProfile dc)
        {
            var json = new Windows.Data.Json.JsonObject();
            void Add(string key, PerformanceProfile profile)
            {
                json[key + "Tdp"] = Windows.Data.Json.JsonValue.CreateNumberValue(profile.TDP);
                json[key + "TdpBoost"] = Windows.Data.Json.JsonValue.CreateBooleanValue(profile.TDPBoostEnabled);
                json[key + "CpuBoost"] = Windows.Data.Json.JsonValue.CreateBooleanValue(profile.CPUBoost);
                json[key + "CpuEpp"] = Windows.Data.Json.JsonValue.CreateNumberValue(profile.CPUEPP);
                json[key + "OsPowerMode"] = Windows.Data.Json.JsonValue.CreateNumberValue(profile.OSPowerMode);
                // One number on the wire: 0 = off, otherwise the cap.
                json[key + "FpsLimit"] = Windows.Data.Json.JsonValue.CreateNumberValue(profile.FPSLimitEnabled ? profile.FPSLimitValue : 0);
                // AutoTDP (#94 item 3)
                json[key + "AutoTdp"] = Windows.Data.Json.JsonValue.CreateBooleanValue(profile.AutoTDPEnabled);
                json[key + "AutoTdpFps"] = Windows.Data.Json.JsonValue.CreateNumberValue(profile.AutoTDPTargetFPS);
            }
            Add("Ac", ac);
            Add("Dc", dc);
            return json;
        }
    }
}
