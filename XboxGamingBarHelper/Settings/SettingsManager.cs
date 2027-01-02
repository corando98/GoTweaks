using XboxGamingBarHelper.Core;

namespace XboxGamingBarHelper.Settings
{
    internal class SettingsManager : Manager
    {
        private static SettingsManager instance;
        public static SettingsManager CreateInstance()
        {
            if (instance == null)
            {
                instance = new SettingsManager();
            }
            return instance;
        }

        public static SettingsManager GetInstance()
        {
            return instance;
        }

        private readonly AutoStartRTSSProperty autoStartRTSS;
        public AutoStartRTSSProperty AutoStartRTSS
        {
            get { return autoStartRTSS; }
        }

        private readonly OnScreenDisplayProviderProperty onScreenDisplayProvider;
        public OnScreenDisplayProviderProperty OnScreenDisplayProvider
        {
            get { return onScreenDisplayProvider; }
        }

        private readonly IsForegroundProperty isForeground;
        public IsForegroundProperty IsForeground
        {
            get { return isForeground; }
        }

        private readonly UseManufacturerWMIProperty useManufacturerWMI;
        /// <summary>
        /// DEPRECATED: Use TdpMethod instead
        /// </summary>
        public UseManufacturerWMIProperty UseManufacturerWMI
        {
            get { return useManufacturerWMI; }
        }

        private readonly TdpMethodProperty tdpMethod;
        public TdpMethodProperty TdpMethod
        {
            get { return tdpMethod; }
        }

        // Controller emulation backend selection (Legacy ViGEm vs VIIPER)
        private readonly EmulationBackendProperty emulationBackend;
        public EmulationBackendProperty EmulationBackend
        {
            get { return emulationBackend; }
        }

        private readonly InstallUsbipProperty installUsbip;
        public InstallUsbipProperty InstallUsbip
        {
            get { return installUsbip; }
        }

        private readonly UsbipInstalledProperty usbipInstalled;
        public UsbipInstalledProperty UsbipInstalled
        {
            get { return usbipInstalled; }
        }

        private readonly HidHideInstalledProperty hidHideInstalled;
        public HidHideInstalledProperty HidHideInstalled
        {
            get { return hidHideInstalled; }
        }

        // VIIPER emulation configuration (global, persisted)
        private readonly ViiperDeviceTypeProperty viiperDeviceType;
        public ViiperDeviceTypeProperty ViiperDeviceType
        {
            get { return viiperDeviceType; }
        }

        private readonly ViiperInputSourceProperty viiperInputSource;
        public ViiperInputSourceProperty ViiperInputSource
        {
            get { return viiperInputSource; }
        }

        private readonly ViiperGyroSourceProperty viiperGyroSource;
        public ViiperGyroSourceProperty ViiperGyroSource
        {
            get { return viiperGyroSource; }
        }

        private readonly ViiperJoyconGyroPerHalfProperty viiperJoyconGyroPerHalf;
        public ViiperJoyconGyroPerHalfProperty ViiperJoyconGyroPerHalf
        {
            get { return viiperJoyconGyroPerHalf; }
        }

        private readonly ViiperAlternateGyroConventionProperty viiperAlternateGyroConvention;
        public ViiperAlternateGyroConventionProperty ViiperAlternateGyroConvention
        {
            get { return viiperAlternateGyroConvention; }
        }

        private readonly ViiperSteamSubDeviceProperty viiperSteamSubDevice;
        public ViiperSteamSubDeviceProperty ViiperSteamSubDevice
        {
            get { return viiperSteamSubDevice; }
        }

        private readonly ViiperSonySubDeviceProperty viiperSonySubDevice;
        public ViiperSonySubDeviceProperty ViiperSonySubDevice
        {
            get { return viiperSonySubDevice; }
        }

        private readonly ViiperNintendoSubDeviceProperty viiperNintendoSubDevice;
        public ViiperNintendoSubDeviceProperty ViiperNintendoSubDevice
        {
            get { return viiperNintendoSubDevice; }
        }

        private readonly ViiperDesktopButtonTargetProperty viiperDesktopButtonTarget;
        public ViiperDesktopButtonTargetProperty ViiperDesktopButtonTarget
        {
            get { return viiperDesktopButtonTarget; }
        }

        private readonly ViiperPageButtonTargetProperty viiperPageButtonTarget;
        public ViiperPageButtonTargetProperty ViiperPageButtonTarget
        {
            get { return viiperPageButtonTarget; }
        }

        private readonly ViiperGuideButtonModeProperty viiperGuideButtonMode;
        public ViiperGuideButtonModeProperty ViiperGuideButtonMode
        {
            get { return viiperGuideButtonMode; }
        }

        private readonly ViiperSwapRumbleMotorsProperty viiperSwapRumbleMotors;
        public ViiperSwapRumbleMotorsProperty ViiperSwapRumbleMotors
        {
            get { return viiperSwapRumbleMotors; }
        }

        private readonly ViiperRumbleIntensityProperty viiperRumbleIntensity;
        public ViiperRumbleIntensityProperty ViiperRumbleIntensity
        {
            get { return viiperRumbleIntensity; }
        }

        private readonly GoTweaksLightingConfigProperty goTweaksLightingConfig;
        public GoTweaksLightingConfigProperty GoTweaksLightingConfig
        {
            get { return goTweaksLightingConfig; }
        }

        private readonly GoTweaksHapticsConfigProperty goTweaksHapticsConfig;
        public GoTweaksHapticsConfigProperty GoTweaksHapticsConfig
        {
            get { return goTweaksHapticsConfig; }
        }

        public readonly LegionAutoOffToggleProperty LegionAutoOffWhenDocked;
        public readonly LegionAutoOffToggleProperty LegionAutoOffWhenUndocked;

        private readonly LegionControllerSleepMinutesProperty legionControllerSleepMinutes;
        public LegionControllerSleepMinutesProperty LegionControllerSleepMinutes
        {
            get { return legionControllerSleepMinutes; }
        }

        private readonly ViiperMirrorLightbarToStickProperty viiperMirrorLightbarToStick;
        public ViiperMirrorLightbarToStickProperty ViiperMirrorLightbarToStick
        {
            get { return viiperMirrorLightbarToStick; }
        }

        private readonly ViiperStickGyroEnabledProperty viiperStickGyroEnabled;
        public ViiperStickGyroEnabledProperty ViiperStickGyroEnabled
        {
            get { return viiperStickGyroEnabled; }
        }

        private readonly ViiperStickTriggerConfigProperty viiperStickTriggerConfig;
        public ViiperStickTriggerConfigProperty ViiperStickTriggerConfig
        {
            get { return viiperStickTriggerConfig; }
        }

        private readonly ViiperStickTriggerPreviewEnabledProperty viiperStickTriggerPreviewEnabled;
        public ViiperStickTriggerPreviewEnabledProperty ViiperStickTriggerPreviewEnabled
        {
            get { return viiperStickTriggerPreviewEnabled; }
        }

        private readonly ViiperGyroAxisMapProperty viiperGyroAxisMapX;
        public ViiperGyroAxisMapProperty ViiperGyroAxisMapX
        {
            get { return viiperGyroAxisMapX; }
        }

        private readonly ViiperGyroAxisMapProperty viiperGyroAxisMapY;
        public ViiperGyroAxisMapProperty ViiperGyroAxisMapY
        {
            get { return viiperGyroAxisMapY; }
        }

        private readonly ViiperGyroAxisMapProperty viiperGyroAxisMapZ;
        public ViiperGyroAxisMapProperty ViiperGyroAxisMapZ
        {
            get { return viiperGyroAxisMapZ; }
        }

        // Gyro Tuning: separate packed tuning strings for gyro and accel.
        private readonly ViiperTuningProperty viiperGyroTuning;
        public ViiperTuningProperty ViiperGyroTuning
        {
            get { return viiperGyroTuning; }
        }

        private readonly ViiperTuningProperty viiperAccelTuning;
        public ViiperTuningProperty ViiperAccelTuning
        {
            get { return viiperAccelTuning; }
        }

        // Profile Detection Settings
        public DesktopProfileEnabledProperty DesktopProfileEnabled { get; }
        public HelperProperty<bool, SettingsManager> DesktopProfileActive { get; }
        private readonly ProfileMatchByExeProperty profileMatchByExe;
        public ProfileMatchByExeProperty ProfileMatchByExe
        {
            get { return profileMatchByExe; }
        }

        private readonly ProfileCustomGamePathProperty profileCustomGamePath;
        public ProfileCustomGamePathProperty ProfileCustomGamePath
        {
            get { return profileCustomGamePath; }
        }

        private readonly ProfileGamesOnlyProperty profileGamesOnly;
        public ProfileGamesOnlyProperty ProfileGamesOnly
        {
            get { return profileGamesOnly; }
        }

        private readonly ProfileBlacklistPathsProperty profileBlacklistPaths;
        public ProfileBlacklistPathsProperty ProfileBlacklistPaths
        {
            get { return profileBlacklistPaths; }
        }

        protected SettingsManager() : base()
        {
            autoStartRTSS = new AutoStartRTSSProperty(this);
            onScreenDisplayProvider = new OnScreenDisplayProviderProperty(this);
            isForeground = new IsForegroundProperty(this);
            useManufacturerWMI = new UseManufacturerWMIProperty(this);
            tdpMethod = new TdpMethodProperty(this);
            emulationBackend = new EmulationBackendProperty(this);
            usbipInstalled = new UsbipInstalledProperty(this);
            installUsbip = new InstallUsbipProperty(this);
            hidHideInstalled = new HidHideInstalledProperty(this);
            viiperDeviceType = new ViiperDeviceTypeProperty(this);
            viiperInputSource = new ViiperInputSourceProperty(this);
            viiperGyroSource = new ViiperGyroSourceProperty(this);
            viiperJoyconGyroPerHalf = new ViiperJoyconGyroPerHalfProperty(this);
            viiperAlternateGyroConvention = new ViiperAlternateGyroConventionProperty(this);
            viiperSteamSubDevice = new ViiperSteamSubDeviceProperty(this);
            viiperSonySubDevice = new ViiperSonySubDeviceProperty(this);
            viiperNintendoSubDevice = new ViiperNintendoSubDeviceProperty(this);
            viiperDesktopButtonTarget = new ViiperDesktopButtonTargetProperty(this);
            viiperPageButtonTarget = new ViiperPageButtonTargetProperty(this);
            viiperGuideButtonMode = new ViiperGuideButtonModeProperty(this);
            viiperSwapRumbleMotors = new ViiperSwapRumbleMotorsProperty(this);
            viiperRumbleIntensity = new ViiperRumbleIntensityProperty(this);
            goTweaksLightingConfig = new GoTweaksLightingConfigProperty(this);
            goTweaksHapticsConfig = new GoTweaksHapticsConfigProperty(this);
            LegionAutoOffWhenDocked = new LegionAutoOffToggleProperty(Shared.Enums.Function.LegionAutoOffWhenDocked, this);
            LegionAutoOffWhenUndocked = new LegionAutoOffToggleProperty(Shared.Enums.Function.LegionAutoOffWhenUndocked, this);
            legionControllerSleepMinutes = new LegionControllerSleepMinutesProperty(this);
            viiperMirrorLightbarToStick = new ViiperMirrorLightbarToStickProperty(this);
            viiperStickGyroEnabled = new ViiperStickGyroEnabledProperty(this);
            viiperStickTriggerConfig = new ViiperStickTriggerConfigProperty(this);
            viiperStickTriggerPreviewEnabled = new ViiperStickTriggerPreviewEnabledProperty(this);
            viiperGyroAxisMapX = new ViiperGyroAxisMapProperty(this, Shared.Enums.Function.Viiper_GyroAxisMapX, "ViiperGyroAxisMapX", "X");
            viiperGyroAxisMapY = new ViiperGyroAxisMapProperty(this, Shared.Enums.Function.Viiper_GyroAxisMapY, "ViiperGyroAxisMapY", "Y");
            viiperGyroAxisMapZ = new ViiperGyroAxisMapProperty(this, Shared.Enums.Function.Viiper_GyroAxisMapZ, "ViiperGyroAxisMapZ", "Z");
            viiperGyroTuning = new ViiperTuningProperty(this, Shared.Enums.Function.Viiper_GyroTuning, "ViiperGyroTuning");
            viiperAccelTuning = new ViiperTuningProperty(this, Shared.Enums.Function.Viiper_AccelTuning, "ViiperAccelTuning");
            // Profile Detection Settings
            DesktopProfileEnabled = new DesktopProfileEnabledProperty(this);
            DesktopProfileActive = new HelperProperty<bool, SettingsManager>(false, null, Shared.Enums.Function.DesktopProfileActive, this);
            profileMatchByExe = new ProfileMatchByExeProperty(this);
            profileCustomGamePath = new ProfileCustomGamePathProperty(this);
            profileGamesOnly = new ProfileGamesOnlyProperty(this);
            profileBlacklistPaths = new ProfileBlacklistPathsProperty(this);
        }
    }
}
