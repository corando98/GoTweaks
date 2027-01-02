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
        private static readonly ProfileStub profileManager = new ProfileStub();
        private sealed class ProfileStub
        {
            internal bool DesktopActive { get; set; }
            internal bool IsGlobalProfile => true;
            internal bool Use => false;
            internal GameId GameId => default;
            internal ProfileStub CurrentProfile => this;
        }
        private sealed class OtherSettings
        {
            internal readonly Setting<bool> LegionGoDetected = new Setting<bool>(), ProfileEnabled = new Setting<bool>(),
                Enabled = new Setting<bool>(), CPUBoost = new Setting<bool>();
            internal readonly Setting<int> CPUEPP = new Setting<int>(), OSPowerMode = new Setting<int>(),
                FPSLimit = new Setting<int>(), TargetFPS = new Setting<int>();
        }
        private static readonly OtherSettings legionManager = new OtherSettings(), defaultGameProfileManager = new OtherSettings(),
            autoTDPManager = new OtherSettings(), powerManager = new OtherSettings(), rtssManager = new OtherSettings();

        internal static void ResetPower(bool legionPreset = false)
        {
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
