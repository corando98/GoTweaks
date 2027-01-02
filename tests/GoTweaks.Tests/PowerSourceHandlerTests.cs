using System;
using System.Threading.Tasks;
using Shared.Data;
using Windows.Foundation.Collections;
using Windows.System.Power;
using XboxGamingBarHelper;
using XboxGamingBarHelper.Power;
using Xunit;

namespace Windows.System.Power
{
    public enum PowerSupplyStatus { NotPresent, Inadequate, Adequate }
}

namespace XboxGamingBarHelper
{
    // Run the helper handler with in-memory properties and no hardware.
    internal partial class Program
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        internal sealed class Setting<T> : GenericProperty<T>
        {
            internal Setting() : base(default(T)) { }
            protected override Task<object> SendMessageAsync(ValueSet request) => null;
        }

        internal sealed class MonitorStub
        {
            internal PowerSupplyStatus? CurrentPowerSupplyStatus;
            internal event Action<object, PowerSupplyStatus> PowerSourceChanged;
            internal void Notify(PowerSupplyStatus status) => PowerSourceChanged?.Invoke(this, status);
        }

        internal sealed class PerformanceStub
        {
            internal bool IsInCustomMode = true;
            internal bool IsAutoTDPActive;
            internal readonly Setting<int> TDP = new Setting<int>();
            internal readonly Setting<bool> TDPBoostEnabled = new Setting<bool>();
            internal int? LastWrite;
            internal void SetTDP(int watts) => LastWrite = watts;
        }

        internal static MonitorStub systemManager;
        internal static PerformanceStub performanceManager;
        private static readonly (bool TDP, bool CPUBoost, bool CPUEPP, bool AutoTDP, bool OSPowerMode, bool FPSLimit)
            ProfileSaveFlagsState = (true, true, true, true, true, true);
        internal static readonly ProfileStub profileManager = new ProfileStub();
        internal sealed class ProfileStub
        {
            internal bool DesktopActive { get; set; }
            internal bool IsGlobalProfile => !GameId.IsValid();
            internal bool Use => !IsGlobalProfile;
            internal GameId GameId;
            internal ProfileStub CurrentProfile => this;
        }
        internal sealed class OtherSettings
        {
            internal readonly Setting<bool> LegionGoDetected = new Setting<bool>(), ProfileEnabled = new Setting<bool>(),
                Enabled = new Setting<bool>(), CPUBoost = new Setting<bool>();
            internal readonly Setting<int> CPUEPP = new Setting<int>(), OSPowerMode = new Setting<int>(),
                FPSLimit = new Setting<int>(), TargetFPS = new Setting<int>();
        }
        internal static readonly OtherSettings legionManager = new OtherSettings(), defaultGameProfileManager = new OtherSettings(),
            autoTDPManager = new OtherSettings(), powerManager = new OtherSettings(), rtssManager = new OtherSettings();

        internal static void ResetPower(bool legionPreset = false)
        {
            profileManager.GameId = default;
            defaultGameProfileManager.ProfileEnabled.SetValueSilent(false);
            powerManager.CPUBoost.SetValueSilent(false);
            powerManager.CPUEPP.SetValueSilent(0);
            powerManager.OSPowerMode.SetValueSilent(0);
            rtssManager.FPSLimit.SetValueSilent(0);
            systemManager = new MonitorStub();
            performanceManager = new PerformanceStub { IsInCustomMode = !legionPreset };
            legionManager.LegionGoDetected.SetValueNow(legionPreset);
            powerSourceSet = PowerSourceSet.Empty;
            powerSourceStarted = false;
            _lastIsOnAC = null;
        }

        internal static void RestorePower() => ReapplyCurrentPowerSource();
    }
}

namespace GoTweaks.Tests
{
    public partial class PowerSourceSettingsTests
    {
        private const string Split = @"{""Global"":{""AcTdp"":28,""DcTdp"":15,""AcTdpBoost"":true,""DcTdpBoost"":false}}";

        [Fact]
        public void NonLegionUsesMonitorAtStartupAndReappliesAfterRestoreAndFreshMessage()
        {
            Program.ResetPower();
            var monitor = Program.systemManager;
            var performance = Program.performanceManager;
            monitor.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            Program.ApplyPowerSourceProfileValues(Split);
            Assert.Null(performance.LastWrite);
            Program.RestorePower();
            Assert.Equal(15, performance.LastWrite);

            performance.TDP.SetValue(28, DateTime.Now.AddSeconds(1).Ticks);
            performance.SetTDP(28);
            Program.RestorePower();
            Assert.Equal(15, performance.TDP.Value);
            Assert.Equal(15, performance.LastWrite);

            Program.ApplyPowerSourceProfileValues(Split.Replace("15", "13"));
            Assert.Equal(13, performance.LastWrite);
            monitor.CurrentPowerSupplyStatus = PowerSupplyStatus.Inadequate;
            monitor.Notify(PowerSupplyStatus.Inadequate);
            Assert.Equal(28, performance.LastWrite);
            Assert.True(performance.TDPBoostEnabled.Value);
            performance.LastWrite = null;
            monitor.Notify(PowerSupplyStatus.NotPresent);
            Assert.Null(performance.LastWrite);
            monitor.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            monitor.Notify(PowerSupplyStatus.NotPresent);
            Assert.Equal(13, performance.LastWrite);
            Assert.False(performance.TDPBoostEnabled.Value);
        }

        [Fact]
        public void MissingStartupReadingWaitsForMonitorAndClearedSplitDoesNotWrite()
        {
            Program.ResetPower();
            Program.ApplyPowerSourceProfileValues(Split);
            Program.RestorePower();
            Assert.Null(Program.performanceManager.LastWrite);
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            Program.systemManager.Notify(PowerSupplyStatus.NotPresent);
            Assert.Equal(15, Program.performanceManager.LastWrite);

            Program.performanceManager.LastWrite = null;
            Program.ApplyPowerSourceProfileValues("{}");
            Program.RestorePower();
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.Adequate;
            Program.systemManager.Notify(PowerSupplyStatus.Adequate);
            Assert.Null(Program.performanceManager.LastWrite);
        }

        [Fact]
        public void GameEntryAndResumeUseOnlyMatchingChargerValues()
        {
            Program.ResetPower();
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            Program.ApplyPowerSourceProfileValues(@"{""Global"":{""DcTdp"":18},""GameName"":""A"",""Game"":{""AcTdp"":25,""DcTdp"":12}}");
            Program.profileManager.GameId = new GameId("A", "a.exe");
            Program.RestorePower();
            Assert.Equal(12, Program.performanceManager.LastWrite);
            Program.performanceManager.LastWrite = null;
            Program.RestorePower();
            Assert.Equal(12, Program.performanceManager.LastWrite);
            Program.performanceManager.LastWrite = null;
            Program.profileManager.GameId = new GameId("B", "b.exe");
            Program.RestorePower();
            Assert.Null(Program.performanceManager.LastWrite);
        }

        [Fact]
        public void ExternalCustomAfterUnplugUsesBatteryWattsAndBoost()
        {
            Program.ResetPower(legionPreset: true);
            Program.performanceManager.TDP.SetValueNow(28);
            Program.performanceManager.TDPBoostEnabled.SetValueNow(true);
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            Program.ApplyPowerSourceProfileValues(Split);
            Program.RestorePower();
            Assert.Null(Program.performanceManager.LastWrite);
            Program.performanceManager.IsInCustomMode = true;
            Program.RestorePower();
            Assert.Equal(15, Program.performanceManager.TDP.Value);
            Assert.False(Program.performanceManager.TDPBoostEnabled.Value);
        }

        [Fact]
        public void AutoTdpOnlySkipsStaticWattsAndBoost()
        {
            Program.ResetPower();
            Program.performanceManager.IsAutoTDPActive = true;
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            Program.ApplyPowerSourceProfileValues(@"{""Global"":{""DcTdp"":12,""DcTdpBoost"":true,
                ""DcCpuBoost"":true,""DcCpuEpp"":60,""DcOsPowerMode"":1,""DcFpsLimit"":45}}");
            Program.RestorePower();
            Assert.Null(Program.performanceManager.LastWrite);
            Assert.False(Program.performanceManager.TDPBoostEnabled.Value);
            Assert.True(Program.powerManager.CPUBoost.Value);
            Assert.Equal(60, Program.powerManager.CPUEPP.Value);
            Assert.Equal(1, Program.powerManager.OSPowerMode.Value);
            Assert.Equal(45, Program.rtssManager.FPSLimit.Value);
        }

        [Fact]
        public void DefaultProfileKeepsControlDuringPowerRefresh()
        {
            Program.ResetPower();
            Program.defaultGameProfileManager.ProfileEnabled.SetValueNow(true);
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.Adequate;
            Program.ApplyPowerSourceProfileValues(Split);
            Program.RestorePower();
            Assert.Null(Program.performanceManager.LastWrite);
            Assert.False(Program.performanceManager.TDPBoostEnabled.Value);
        }

        [Fact]
        public void LegionPresetSkipsWattageAndBoost()
        {
            Program.ResetPower(legionPreset: true);
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.Adequate;
            Program.ApplyPowerSourceProfileValues(Split);
            Program.RestorePower();
            Assert.Null(Program.performanceManager.LastWrite);
            Assert.False(Program.performanceManager.TDPBoostEnabled.Value);
            Program.systemManager.CurrentPowerSupplyStatus = PowerSupplyStatus.NotPresent;
            Program.systemManager.Notify(PowerSupplyStatus.NotPresent);
            Assert.Null(Program.performanceManager.LastWrite);
        }
    }
}
