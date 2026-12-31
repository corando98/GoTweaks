using NLog;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using XboxGamingBarHelper.ControllerEmulation;

namespace XboxGamingBarHelper.Labs
{
    /// <summary>
    /// Utility class for HidHide detection and installation.
    /// </summary>
    internal static class HidHideHelper
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private const string HidHideWingetId = "NefariusSoftwareSolutions.HidHide";

        public static bool IsInstalled()
        {
            string cliPath = ControllerSuppressionManager.GetDetectedCliPath();
            bool installed = !string.IsNullOrEmpty(cliPath);
            Logger.Debug($"HidHide installed check: {installed}{(installed ? $" ({cliPath})" : string.Empty)}");
            return installed;
        }

        public static bool Install()
        {
            if (IsInstalled())
            {
                Logger.Info("HidHide already installed; skipping installation");
                return true;
            }

            Logger.Info("Starting HidHide installation via winget...");
            if (!TryInstallViaWinget())
            {
                // Field failure 2026-07-31 (Go S): winget exits 0x8A150014 within
                // seconds even with both accept flags — source-layer init failing
                // under the elevated helper context. Fall back to the pinned GitHub
                // release, same pattern as the usbip-win2 installer.
                Logger.Warn("HidHide installation via winget failed — falling back to direct download");
                if (!TryInstallViaDirectDownload())
                {
                    Logger.Warn("HidHide direct-download installation failed");
                    return false;
                }
            }

            bool installed = IsInstalled();
            Logger.Info($"HidHide installation completed. Installed={installed}");
            return installed;
        }

        private static bool TryInstallViaWinget()
        {
            string localWinget = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "WindowsApps",
                "winget.exe");

            string[] candidates = new[]
            {
                "winget",
                localWinget,
            };

            foreach (string candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (Path.IsPathRooted(candidate) && !File.Exists(candidate))
                {
                    continue;
                }

                if (RunWingetInstall(candidate))
                {
                    return true;
                }
            }

            return false;
        }

        // Pinned Nefarius release, mirroring the usbip-win2 installer approach.
        // The .exe is a WiX bundle: /quiet /norestart is its silent mode; exit 3010
        // = success-needs-reboot. IsInstalled() re-verification after the run is
        // the real success signal either way.
        private const string HidHideDirectDownloadUrl =
            "https://github.com/nefarius/HidHide/releases/download/v1.5.230.0/HidHide_1.5.230_x64.exe";
        private const string HidHideInstallerSha256 = "f4bbbcb82e6258641b887c74bc81c4c5f66e4aa811808dfc304347687b7605f6";

        private static bool TryInstallViaDirectDownload()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), "HidHide_setup.exe");
            try
            {
                Logger.Info($"Downloading HidHide installer from {HidHideDirectDownloadUrl}...");
                using (var client = new Core.TimedWebClient(TimeSpan.FromSeconds(120)))
                {
                    client.Headers.Add("User-Agent", "GoTweaks/1.0");
                    client.DownloadFile(HidHideDirectDownloadUrl, tempPath);
                }
                Logger.Info($"HidHide installer downloaded to {tempPath}");

                var startInfo = new ProcessStartInfo
                {
                    FileName = tempPath,
                    Arguments = "/quiet /norestart",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                using (Core.VerifiedDownload.OpenVerified(tempPath, HidHideInstallerSha256))
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        Logger.Warn("HidHide direct installer failed to start (UAC cancelled?)");
                        return false;
                    }
                    if (!process.WaitForExit(300000))
                    {
                        try { process.Kill(); } catch { }
                        Logger.Warn("HidHide direct installation timed out after 5 minutes");
                        return false;
                    }
                    Logger.Info($"HidHide direct installer exited with code {process.ExitCode}");
                    return process.ExitCode == 0 || process.ExitCode == 3010;
                }
            }
            catch (Exception ex)
            {
                Logger.Warn($"HidHide direct-download install failed: {ex.Message}");
                return false;
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }

        private static bool RunWingetInstall(string executable)
        {
            // --source winget: pins resolution to the community repo so the msstore
            // source (which needs its own per-context agreement/init and is the
            // usual 0x8A150014 culprit) is never touched.
            string arguments = $"install --id {HidHideWingetId} -e --source winget --accept-package-agreements --accept-source-agreements --silent --disable-interactivity";

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = arguments,
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };

                using Process process = Process.Start(startInfo);
                if (process == null)
                {
                    Logger.Warn($"HidHide install failed to start: {executable} {arguments}");
                    return false;
                }

                Logger.Info($"HidHide installer started ({executable}), PID={process.Id}");

                if (!process.WaitForExit(300000))
                {
                    try { process.Kill(); } catch { }
                    Logger.Warn("HidHide installation timed out after 5 minutes");
                    return false;
                }

                if (process.ExitCode == 0 || process.ExitCode == 3010)
                {
                    Logger.Info($"HidHide installation process exited with code {process.ExitCode}");
                    return true;
                }

                Logger.Warn($"HidHide installation failed with exit code {process.ExitCode}");
                return false;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                Logger.Info("HidHide installation cancelled by user (UAC prompt declined)");
                return false;
            }
            catch (Exception ex)
            {
                Logger.Warn($"HidHide installation exception: {ex.Message}");
                return false;
            }
        }
    }
}
