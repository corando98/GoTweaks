using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HidSharp;

namespace XboxGamingBarHelper.Devices.Libraries.Legion
{
    /// <summary>
    /// Legion Go S Controller HID Library
    ///
    /// Provides RGB lighting control for Lenovo Legion Go S devices.
    /// The Go S uses a different chipset (VID 0x1A86) and HID protocol than the original Legion Go.
    ///
    /// Protocol reference: https://github.com/honjow/HueSync (legion_go_s.py)
    /// Based on: https://github.com/hhd-dev/hhd (slim/hid.py)
    ///
    /// HID Protocol Reference:
    /// - Vendor ID: 0x1A86 (WinChipHead / QinHeng Electronics)
    /// - Product IDs: 0xE310 (XInput mode), 0xE311 (DInput mode)
    /// - Usage Page: 0xFFA0 (Vendor Defined)
    /// - Usage: 0x0001
    /// - Interface: 3
    ///
    /// Supported models: 83L3, 83N6, 83Q2, 83Q3
    /// </summary>
    public class LegionGoSController : IDisposable
    {
        #region Constants

        private const int VendorId = 0x1A86;
        private static readonly int[] ProductIds = { 0xE310, 0xE311 };
        private const int UsagePage = 0xFFA0;
        private const int Usage = 0x0001;
        private const int Interface = 3;
        private const int CommandDelayMs = 50;

        #endregion

        #region RGB Mode Constants

        /// <summary>
        /// RGB lighting modes supported by Legion Go S
        /// </summary>
        public enum RgbMode : byte
        {
            Solid = 0,
            Pulse = 1,
            Dynamic = 2,  // Rainbow
            Spiral = 3
        }

        #endregion

        #region Private Fields

        private HidDevice _device;
        private HidStream _stream;
        // True when the chosen collection exposes no output reports and commands
        // must ride feature reports instead (field log 2026-08-01: "Can't write to
        // this device" on every config/RGB write).
        private bool _useFeatureReports;
        // Whether the chosen collection declares feature reports at all. The
        // output->feature fallback must never engage on a collection without them:
        // a write failure there means a STALE HANDLE (cycle-port/re-enumeration),
        // not a missing transport. Field log 2026-08-03: the emu toggle's HidHide
        // cycle-port killed the handle, the fallback latched feature mode on a
        // feature=0 collection, and every later write failed with SetFeature
        // errors until the next reconnect.
        private bool _featureCapable;
        private bool _disposed;
        private RgbMode? _currentMode;
        private readonly object _deviceLock = new object();

        #endregion

        #region Events

        /// <summary>
        /// Raised when connection status changes.
        /// </summary>
        public event EventHandler<bool> ConnectionChanged;

        /// <summary>
        /// Raised when a HID command is sent (for debugging).
        /// </summary>
        public event EventHandler<byte[]> CommandSent;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether a Legion Go S controller is currently connected.
        /// </summary>
        public bool IsConnected => _device != null && _stream != null;

        /// <summary>
        /// Gets information about the connected device.
        /// </summary>
        public string DeviceInfo => _device?.ToString();

        #endregion

        #region Helper Methods

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        #endregion

        #region Connection Methods

        /// <summary>
        /// Attempts to connect to a Legion Go S controller.
        /// Searches for devices matching the Legion Go S VID/PIDs with the correct usage page.
        /// </summary>
        /// <returns>True if connection successful, false otherwise.</returns>
        public bool Connect()
        {
            lock (_deviceLock)
            {
                try
                {
                    Disconnect();

                    var devices = DeviceList.Local.GetHidDevices()
                        .Where(d => d.VendorID == VendorId &&
                                    ProductIds.Contains(d.ProductID));

                    // Survey EVERY VID/PID collection - capabilities AND usage.
                    // Two field failures taught us the shape of this problem:
                    // 2026-08-01 log: the 0xFFA0-usage collection we picked exposes
                    // no output reports ("Can't write to this device" on every
                    // config/RGB write). Handheld Companion (working Go S lighting
                    // on Windows, LegionGoSZ1.IsReady) does NOT select by usage at
                    // all - it takes the collection whose input AND output report
                    // lengths are exactly 65. Mirror that as the primary criterion,
                    // across ALL collections, since the config interface may not
                    // surface usage 0xFFA0/0x0001 through HidSharp's descriptor
                    // parse at all.
                    var candidates = new List<Tuple<HidDevice, int, int, int, bool>>();
                    foreach (var device in devices)
                    {
                        try
                        {
                            bool usageMatch = false;
                            try
                            {
                                var reportDescriptor = device.GetReportDescriptor();
                                foreach (var deviceItem in reportDescriptor.DeviceItems)
                                {
                                    foreach (var usage in deviceItem.Usages.GetAllValues())
                                    {
                                        if (((usage >> 16) & 0xFFFF) == UsagePage && (usage & 0xFFFF) == Usage)
                                        {
                                            usageMatch = true;
                                            break;
                                        }
                                    }
                                    if (usageMatch) break;
                                }
                            }
                            catch { /* descriptor parse failure - still a length candidate */ }

                            int maxIn = 0, maxOut = 0, maxFeature = 0;
                            try { maxIn = device.GetMaxInputReportLength(); } catch { }
                            try { maxOut = device.GetMaxOutputReportLength(); } catch { }
                            try { maxFeature = device.GetMaxFeatureReportLength(); } catch { }
                            candidates.Add(Tuple.Create(device, maxIn, maxOut, maxFeature, usageMatch));
                            Logger.Info($"Go S HID candidate: in={maxIn}, out={maxOut}, feature={maxFeature}, usage0xFFA0={usageMatch}, path={device.DevicePath}");
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    // Selection order:
                    //   1. HC's criterion: input==65 && output==65 (the config pipe).
                    //   2. Usage-matched collection with writable output reports.
                    //   3. Any collection with writable output reports.
                    //   4. Usage-matched feature-capable, then usage-matched anything
                    //      (never regress to "no device found").
                    var chosen = candidates.FirstOrDefault(c => c.Item2 == 65 && c.Item3 == 65)
                              ?? candidates.FirstOrDefault(c => c.Item5 && c.Item3 > 0)
                              ?? candidates.FirstOrDefault(c => c.Item3 > 0)
                              ?? candidates.FirstOrDefault(c => c.Item5 && c.Item4 > 0)
                              ?? candidates.FirstOrDefault(c => c.Item5);

                    if (chosen != null)
                    {
                        _device = chosen.Item1;
                        _stream = chosen.Item1.Open();
                        _featureCapable = chosen.Item4 > 0;
                        _useFeatureReports = chosen.Item3 <= 0 && chosen.Item4 > 0;
                        _currentMode = null;
                        Logger.Info($"Go S config interface opened: in={chosen.Item2}, out={chosen.Item3}, feature={chosen.Item4}, usage0xFFA0={chosen.Item5}, transport={(_useFeatureReports ? "feature-report" : "output-report")}");
                        ConnectionChanged?.Invoke(this, true);
                        return true;
                    }

                    Logger.Warn("Go S config interface not found (no VID/PID collection usable)");
                    return false;
                }
                catch
                {
                    Disconnect();
                    return false;
                }
            }
        }

        /// <summary>
        /// Disconnects from the controller.
        /// </summary>
        public void Disconnect()
        {
            lock (_deviceLock)
            {
                if (_stream != null)
                {
                    try { _stream.Close(); } catch { }
                    _stream = null;
                }

                if (_device != null)
                {
                    _device = null;
                    _currentMode = null;
                    ConnectionChanged?.Invoke(this, false);
                }
            }
        }

        #endregion

        #region Gamepad Config Methods (per hid-lenovo-go-s.c: SET_GAMEPAD_CFG=0x04, features 0-based)

        /// <summary>
        /// Sets the auto-sleep (hibernation) timeout. 0 = never.
        ///
        /// HID Command: [0x04, 0x04, minutes] (SET_GAMEPAD_CFG, FEATURE_AUTO_SLEEP_TIME)
        /// </summary>
        public bool SetAutoSleepTime(int minutes)
        {
            byte min = (byte)Clamp(minutes, 0, 255);
            return SendCommand(new byte[] { 0x04, 0x04, min });
        }

        /// <summary>
        /// Sets the gamepad mode. NOTE: Go S values are 0-based (0=XInput, 1=DInput),
        /// unlike the Go 2 protocol (1=XInput, 2=DInput).
        ///
        /// HID Command: [0x04, 0x01, mode] (SET_GAMEPAD_CFG, FEATURE_GAMEPAD_MODE)
        /// </summary>
        public bool SetGamepadMode(bool xinput)
        {
            return SendCommand(new byte[] { 0x04, 0x01, (byte)(xinput ? 0x00 : 0x01) });
        }

        // --- Documented Go S device settings (hid-lenovo-go-s.c feature indexes) ---

        /// <summary>Polling rate: 0=125, 1=250, 2=500, 3=1000 Hz. [0x04, 0x10, idx]</summary>
        public bool SetPollRate(int index)
        {
            return SendCommand(new byte[] { 0x04, 0x10, (byte)Clamp(index, 0, 3) });
        }

        /// <summary>D-pad mode: 0=8-way, 1=4-way. [0x04, 0x11, idx]</summary>
        public bool SetDpadMode(int index)
        {
            return SendCommand(new byte[] { 0x04, 0x11, (byte)Clamp(index, 0, 1) });
        }

        /// <summary>Touchpad master enable. [0x04, 0x08, 0/1]</summary>
        public bool SetTouchpadEnabled(bool enabled)
        {
            return SendCommand(new byte[] { 0x04, 0x08, (byte)(enabled ? 0x01 : 0x00) });
        }

        /// <summary>
        /// Touchpad haptic feedback (the buzz on tap/click). [0x08, 0x03, 0/1]
        ///
        /// Command 0x08 is NOT in the Linux driver's documented command set
        /// (01-06, 0F, 10, DF); taken from Handheld Companion's working Go S
        /// implementation, which writes it alongside the touchpad mode.
        /// </summary>
        public bool SetTouchpadVibration(bool enabled)
        {
            return SendCommand(new byte[] { 0x08, 0x03, (byte)(enabled ? 0x01 : 0x00) });
        }

        /// <summary>
        /// Direct controller rumble via the Go S RumbleData output report.
        /// Source: ShadowBlip/InputPlumber legos driver (src/drivers/legos).
        /// 9-byte report, report ID 0x04 as the FIRST byte:
        ///   [0x04, 0x00, 0x08, 0x00, leftMotor, rightMotor, 0, 0, 0]
        /// leftMotor/rightMotor are 0-255 motor speeds. work_mode + the two
        /// motor_feature bytes are unknown (InputPlumber leaves them 0).
        ///
        /// UNTESTED on Windows: unlike our config commands (report ID 0x00 on
        /// the 0xFFA0 config collection), this is a NUMBERED report (ID 0x04)
        /// and may require a different HID collection than the one Connect()
        /// opened - InputPlumber writes it to the XInput hidraw. We try the open
        /// config stream first; the tester's log + feel is the validation.
        /// Go S ONLY - on Go 1/2 report 0x04 is INPUT data, not rumble.
        /// </summary>
        public bool SetRumble(byte leftMotor, byte rightMotor)
        {
            lock (_deviceLock)
            {
                if (!IsConnected || _stream == null) return false;
                try
                {
                    int len = 9;
                    try { int m = _device.GetMaxOutputReportLength(); if (m > len) len = m; } catch { }
                    byte[] report = new byte[len];
                    report[0] = 0x04; // report ID (RumbleData)
                    report[1] = 0x00;
                    report[2] = 0x08;
                    report[3] = 0x00;
                    report[4] = leftMotor;
                    report[5] = rightMotor;
                    // bytes 6-8 (work_mode, l/r motor_feature) left 0
                    _stream.Write(report);
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.Warn($"Go S SetRumble([{leftMotor},{rightMotor}]) failed: {ex.GetType().Name}: {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>IMU (gyro) master enable. [0x04, 0x07, 0/1]</summary>
        public bool SetImuEnabled(bool enabled)
        {
            return SendCommand(new byte[] { 0x04, 0x07, (byte)(enabled ? 0x01 : 0x00) });
        }

        /// <summary>Raw IMU passthrough into the gamepad HID stream (experimental).
        /// [0x04, 0x05, 0/1]</summary>
        public bool SetImuBypass(bool enabled)
        {
            return SendCommand(new byte[] { 0x04, 0x05, (byte)(enabled ? 0x01 : 0x00) });
        }

        /// <summary>Mouse-wheel step size. [0x04, 0x12, step]</summary>
        public bool SetMouseWheelStep(int step)
        {
            return SendCommand(new byte[] { 0x04, 0x12, (byte)Clamp(step, 1, 10) });
        }

        /// <summary>Touchpad relative/absolute mode for the WINDOWS slot (the Go S
        /// stores the mode per OS). [0x06, 0x03, 0=relative/1=absolute]</summary>
        public bool SetTouchpadWindowsMode(bool absolute)
        {
            return SendCommand(new byte[] { 0x06, 0x03, (byte)(absolute ? 0x01 : 0x00) });
        }

        // --- GET queries (write GET frame, read matching input report) ---

        /// <summary>
        /// Sends a GET command and reads response reports until one whose first
        /// payload byte matches <paramref name="cmd"/> arrives (the Go S answers on
        /// the same interface; unrelated status frames are skipped).
        /// </summary>
        private bool TryQuery(byte cmd, byte subCmd, out byte[] response, int timeoutMs = 500)
        {
            response = null;
            lock (_deviceLock)
            {
                if (!IsConnected || _stream == null)
                    return false;

                try
                {
                    int reportLength = 65;
                    try
                    {
                        int maxLen = _device.GetMaxOutputReportLength();
                        if (maxLen > 2) reportLength = maxLen;
                    }
                    catch { }

                    byte[] frame = new byte[reportLength];
                    frame[0] = 0x00;
                    frame[1] = cmd;
                    frame[2] = subCmd;
                    _stream.Write(frame);

                    int oldTimeout = _stream.ReadTimeout;
                    _stream.ReadTimeout = timeoutMs;
                    try
                    {
                        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                        byte[] buf = new byte[Math.Max(65, _device.GetMaxInputReportLength())];
                        while (DateTime.UtcNow < deadline)
                        {
                            int read = _stream.Read(buf, 0, buf.Length);
                            if (read < 3) continue;
                            // buf[0] = report ID (0), payload starts at 1: [cmd, sub, data...]
                            if (buf[1] != cmd) continue;
                            response = new byte[read - 1];
                            Array.Copy(buf, 1, response, 0, read - 1);
                            return true;
                        }
                    }
                    finally
                    {
                        try { _stream.ReadTimeout = oldTimeout; } catch { }
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    Logger.Debug($"Go S query [{cmd:X2} {subCmd:X2}] failed: {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>Firmware version (GET_VERSION 0x01; u32 LE right after the cmd byte).</summary>
        public bool TryGetFirmwareVersion(out uint version)
        {
            version = 0;
            if (!TryQuery(0x01, 0x00, out var resp) || resp.Length < 5) return false;
            version = BitConverter.ToUInt32(resp, 1);
            return true;
        }

        /// <summary>12-byte MCU ID (GET_MCU_ID 0x02; starts at the sub_cmd byte).</summary>
        public bool TryGetMcuId(out string mcuId)
        {
            mcuId = null;
            if (!TryQuery(0x02, 0x00, out var resp) || resp.Length < 13) return false;
            mcuId = BitConverter.ToString(resp, 1, 12).Replace("-", "");
            return true;
        }

        /// <summary>Reads one GET_GAMEPAD_CFG (0x03) value by feature index — the
        /// readback half of every setting we write. Used by the connect-time
        /// diagnostics so remote logs show applied-vs-actual without hardware on
        /// hand.</summary>
        public bool TryGetGamepadCfg(byte featureIndex, out byte value)
        {
            value = 0;
            if (!TryQuery(0x03, featureIndex, out var resp) || resp.Length < 3) return false;
            value = resp[2];
            return true;
        }

        /// <summary>Production-line probe (GET_PL_TEST 0xDF): sub 0x02=touchpad mfr
        /// (1=BetterLife, 2=SIPO), 0x03=IMU mfr (1=Bosch, 2=ST), 0x04=touchpad ver.</summary>
        public bool TryGetPlTestByte(byte subCommand, out byte value)
        {
            value = 0;
            if (!TryQuery(0xDF, subCommand, out var resp) || resp.Length < 3) return false;
            value = resp[2];
            return true;
        }

        /// <summary>
        /// Composes a one-line diagnostics string (firmware, MCU id, touchpad/IMU
        /// manufacturer). Manufacturer variance is real hardware variance (BetterLife
        /// vs SIPO touchpads, Bosch vs ST IMUs) and explains per-unit field behavior.
        /// </summary>
        public string BuildDeviceInfoString()
        {
            var parts = new System.Collections.Generic.List<string>();
            if (TryGetFirmwareVersion(out uint fw)) parts.Add($"FW {fw >> 24 & 0xFF}.{fw >> 16 & 0xFF}.{fw >> 8 & 0xFF}.{fw & 0xFF}");
            if (TryGetMcuId(out string mcu)) parts.Add($"MCU {mcu.Substring(0, Math.Min(8, mcu.Length))}…");
            if (TryGetPlTestByte(0x02, out byte tp)) parts.Add($"Touchpad {(tp == 1 ? "BetterLife" : tp == 2 ? "SIPO" : $"#{tp}")}");
            if (TryGetPlTestByte(0x03, out byte imu)) parts.Add($"IMU {(imu == 1 ? "Bosch" : imu == 2 ? "ST" : $"#{imu}")}");
            return parts.Count > 0 ? string.Join(" • ", parts) : "";
        }

        #endregion

        #region RGB Control Methods

        /// <summary>
        /// Enables or disables RGB lighting.
        ///
        /// HID Command: [0x04, 0x06, enable (0 or 1)]
        /// </summary>
        /// <param name="enable">True to enable, false to disable.</param>
        /// <returns>True if command sent successfully.</returns>
        public bool SetRgbEnabled(bool enable)
        {
            var command = new byte[] { 0x04, 0x06, (byte)(enable ? 0x01 : 0x00) };
            return SendCommand(command);
        }

        /// <summary>
        /// Loads (activates) a saved RGB profile.
        ///
        /// HID Command: [0x10, 0x02, profile (1-3)]
        /// </summary>
        /// <param name="profile">Profile number (1, 2, or 3).</param>
        /// <returns>True if command sent successfully.</returns>
        public bool LoadRgbProfile(byte profile = 3)
        {
            profile = (byte)Clamp(profile, 1, 3);
            var command = new byte[] { 0x10, 0x02, profile };
            return SendCommand(command);
        }

        /// <summary>
        /// Selects the CUSTOM light mode so user profiles take effect. The firmware
        /// ships in "dynamic" mode where the three user profiles are ignored —
        /// writing them without this select changes nothing visible
        /// (hid-lenovo-go-s.c LIGHT_MODE_SEL: 0=dynamic, 1=custom).
        ///
        /// HID Command: [0x10, 0x01, 0x01]
        /// </summary>
        public bool SelectCustomLightMode()
        {
            return SendCommand(new byte[] { 0x10, 0x01, 0x01 });
        }

        /// <summary>
        /// Sets the RGB profile settings.
        ///
        /// HID Command: [0x10, profile+2, mode, R, G, B, brightness (0-100), speed (0-100)]
        /// </summary>
        /// <param name="profile">Profile number (1, 2, or 3).</param>
        /// <param name="mode">RGB mode.</param>
        /// <param name="red">Red color component (0-255).</param>
        /// <param name="green">Green color component (0-255).</param>
        /// <param name="blue">Blue color component (0-255).</param>
        /// <param name="brightness">Brightness (0.0-1.0).</param>
        /// <param name="speed">Animation speed (0.0-1.0).</param>
        /// <returns>True if command sent successfully.</returns>
        public bool SetRgbProfile(
            byte profile,
            RgbMode mode,
            byte red, byte green, byte blue,
            double brightness = 1.0,
            double speed = 0.5)
        {
            profile = (byte)Clamp(profile, 1, 3);

            // 0-100 scale per the reference driver (rgb_speed_store validates 0-100;
            // brightness is the LED class max, also 100) — the old 0-63 scaling made
            // everything dim/slow at best.
            byte brightnessValue = (byte)Clamp((int)(100 * brightness), 0, 100);
            byte speedValue = (byte)Clamp((int)(100 * speed), 0, 100);

            var command = new byte[]
            {
                0x10,
                (byte)(profile + 2),  // Profile 1=3, 2=4, 3=5
                (byte)mode,
                red,
                green,
                blue,
                brightnessValue,
                speedValue
            };

            return SendCommand(command);
        }

        /// <summary>
        /// Disables RGB lighting (turns off LEDs).
        /// </summary>
        /// <returns>True if command sent successfully.</returns>
        public bool DisableRgb()
        {
            _currentMode = null;
            return SetRgbEnabled(false);
        }

        /// <summary>
        /// Sets solid color mode with the specified color.
        /// </summary>
        /// <param name="red">Red component (0-255).</param>
        /// <param name="green">Green component (0-255).</param>
        /// <param name="blue">Blue component (0-255).</param>
        /// <param name="brightness">Brightness (0-100).</param>
        /// <returns>True if all commands sent successfully.</returns>
        public bool SetSolidColor(byte red, byte green, byte blue, int brightness = 100)
        {
            // If color is black, disable RGB
            if (red == 0 && green == 0 && blue == 0)
            {
                return DisableRgb();
            }

            return SetRgbMode(RgbMode.Solid, red, green, blue, brightness);
        }

        /// <summary>
        /// Sets RGB mode with full parameters.
        /// </summary>
        /// <param name="mode">RGB mode.</param>
        /// <param name="red">Red component (0-255).</param>
        /// <param name="green">Green component (0-255).</param>
        /// <param name="blue">Blue component (0-255).</param>
        /// <param name="brightness">Brightness (0-100).</param>
        /// <param name="speed">Animation speed (0-100).</param>
        /// <param name="profile">Profile slot (1-3).</param>
        /// <returns>True if all commands sent successfully.</returns>
        public bool SetRgbMode(
            RgbMode mode,
            byte red, byte green, byte blue,
            int brightness = 100,
            int speed = 50,
            byte profile = 3)
        {
            lock (_deviceLock)
            {
                bool isInit = _currentMode != mode;
                double brightnessNormalized = brightness / 100.0;
                double speedNormalized = speed / 100.0;

                // If mode changed, send init sequence
                if (isInit)
                {
                    // Step 1: Enable RGB
                    if (!SetRgbEnabled(true))
                        return false;
                    Thread.Sleep(CommandDelayMs);

                    // Step 2: Custom light mode — without this the firmware stays in
                    // "dynamic" mode and ignores the user profiles entirely.
                    if (!SelectCustomLightMode())
                        return false;
                    Thread.Sleep(CommandDelayMs);

                    // Step 3: Load profile
                    if (!LoadRgbProfile(profile))
                        return false;
                    Thread.Sleep(CommandDelayMs);
                }

                // Step 3: Set profile with color and mode
                if (!SetRgbProfile(profile, mode, red, green, blue, brightnessNormalized, speedNormalized))
                    return false;

                _currentMode = mode;
                return true;
            }
        }

        /// <summary>
        /// Sets pulse/breathing mode with the specified color.
        /// </summary>
        public bool SetPulseMode(byte red, byte green, byte blue, int brightness = 100, int speed = 50)
        {
            return SetRgbMode(RgbMode.Pulse, red, green, blue, brightness, speed);
        }

        /// <summary>
        /// Sets rainbow/dynamic mode.
        /// </summary>
        public bool SetRainbowMode(int brightness = 100, int speed = 50)
        {
            return SetRgbMode(RgbMode.Dynamic, 255, 0, 0, brightness, speed);
        }

        /// <summary>
        /// Sets spiral mode.
        /// </summary>
        public bool SetSpiralMode(int brightness = 100, int speed = 50)
        {
            return SetRgbMode(RgbMode.Spiral, 255, 0, 0, brightness, speed);
        }

        #endregion

        #region HID Communication

        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        private bool SendCommand(byte[] command)
        {
            lock (_deviceLock)
            {
                if (!IsConnected || _stream == null)
                    return false;

                // The Go S MCU speaks fixed 64-byte frames with the command byte
                // FIRST (hid-lenovo-go-s.c mcu_property_out pads every frame to
                // GO_S_PACKET_SIZE=64 on an unnumbered report). On Windows that is a
                // report-ID 0x00 prefix + the frame.
                byte[] BuildFrame(int length)
                {
                    byte[] f = new byte[length];
                    f[0] = 0x00; // report ID (unnumbered)
                    Array.Copy(command, 0, f, 1, Math.Min(command.Length, length - 1));
                    return f;
                }

                // Two attempts: a write failure on attempt 0 is treated as a stale
                // handle (the emu toggle's HidHide cycle-port re-enumerates the pad
                // and silently kills our open stream) - reconnect once and retry on
                // the fresh handle. Only a failure on the FRESH handle counts as a
                // transport problem, and the feature-report fallback only engages on
                // collections that actually declare feature reports.
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (attempt == 1)
                    {
                        Logger.Info("Go S HID write hit a stale handle - reconnecting and retrying once");
                        Disconnect();
                        if (!Connect())
                        {
                            Logger.Warn($"Go S reconnect failed; command [{BitConverter.ToString(command)}] not sent");
                            return false;
                        }
                    }

                    int outLen = 65, featLen = 65;
                    try { int m = _device.GetMaxOutputReportLength(); if (m > command.Length) outLen = m; } catch { }
                    try { int m = _device.GetMaxFeatureReportLength(); if (m > command.Length) featLen = m; } catch { }

                    try
                    {
                        if (_useFeatureReports)
                            _stream.SetFeature(BuildFrame(featLen));
                        else
                            _stream.Write(BuildFrame(outLen));
                        CommandSent?.Invoke(this, command);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        if (attempt == 0)
                        {
                            Logger.Warn($"Go S HID write [{BitConverter.ToString(command)}] failed: {ex.GetType().Name}: {ex.Message} - assuming stale handle");
                            continue;
                        }
                        // Fresh handle and the write still failed. Switch transports
                        // only if this collection can actually do feature reports.
                        if (!_useFeatureReports && _featureCapable)
                        {
                            Logger.Warn("Go S output-report write failed on a fresh handle - switching to feature-report transport");
                            _useFeatureReports = true;
                            try
                            {
                                _stream.SetFeature(BuildFrame(featLen));
                                CommandSent?.Invoke(this, command);
                                return true;
                            }
                            catch (Exception ex2)
                            {
                                Logger.Warn($"Go S feature-report write [{BitConverter.ToString(command)}] failed: {ex2.GetType().Name}: {ex2.Message}");
                                return false;
                            }
                        }
                        Logger.Warn($"Go S HID write [{BitConverter.ToString(command)}] failed on a fresh handle: {ex.GetType().Name}: {ex.Message}");
                        return false;
                    }
                }
                return false;
            }
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    Disconnect();
                }
                _disposed = true;
            }
        }

        ~LegionGoSController()
        {
            Dispose(false);
        }

        #endregion
    }
}
