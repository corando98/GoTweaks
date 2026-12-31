using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using NLog;

namespace XboxGamingBarHelper.Services
{
    /// <summary>
    /// Checks the GoTweaks GitHub releases feed for a newer version of the
    /// installed package, and optionally downloads + installs the signed
    /// .msixbundle via PowerShell's Add-AppxPackage (helper runs elevated
    /// so the child inherits admin, and AppX install requires it).
    ///
    /// Repo is hard-coded to the fork that ships the releases users install
    /// from — <c>corando98/GoTweaks</c>. If we ever flip upstreams, change
    /// <see cref="RepoPath"/> only.
    ///
    /// Everything here is defensive — network issues, API rate limits, or
    /// asset-naming changes produce an empty/update-not-found result rather
    /// than throwing. The widget can always fall back to its manual
    /// "download from releases page" link.
    /// </summary>
    internal static class GoTweaksUpdateService
    {
        private const string RepoPath = "corando98/GoTweaks";
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private static readonly HttpClient _http = CreateHttpClient();

        private static GoTweaksUpdateResult _lastResult;
        public static GoTweaksUpdateResult LastResult => _lastResult;

        private static HttpClient CreateHttpClient()
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)12288; // Tls13
            }
            catch { }
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            // GitHub API requires a UA header on every request.
            client.DefaultRequestHeaders.Add("User-Agent", "GoTweaks-UpdateCheck/1.0");
            client.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
            return client;
        }

        /// <summary>
        /// Fetches the latest published release from GitHub and compares its
        /// tag to the supplied <paramref name="currentVersion"/>. Returns a
        /// populated result with IsUpdateAvailable + DownloadUrl when newer,
        /// or IsUpdateAvailable=false when up to date / unreachable.
        /// </summary>
        public static async Task<GoTweaksUpdateResult> CheckAsync(string currentVersion)
        {
            var result = new GoTweaksUpdateResult
            {
                CurrentVersion = currentVersion ?? "",
            };
            try
            {
                string url = $"https://api.github.com/repos/{RepoPath}/releases/latest";
                using var response = await _http.GetAsync(url);
                if (!response.IsSuccessStatusCode)
                {
                    Logger.Info($"GoTweaks update check: GitHub returned HTTP {(int)response.StatusCode} — assuming up to date");
                    _lastResult = result;
                    return result;
                }
                string body = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    _lastResult = result;
                    return result;
                }

                string tag = root.TryGetProperty("tag_name", out var t) && t.ValueKind == JsonValueKind.String
                    ? t.GetString() : "";
                string name = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                    ? n.GetString() : "";
                string htmlUrl = root.TryGetProperty("html_url", out var h) && h.ValueKind == JsonValueKind.String
                    ? h.GetString() : "";

                result.LatestVersion = GoTweaksUpdateRules.NormaliseVersion(tag);
                result.LatestTag = tag ?? "";
                result.ReleaseName = string.IsNullOrWhiteSpace(name) ? tag : name;
                result.ReleasePageUrl = htmlUrl ?? "";

                // Find the first msixbundle asset — that's the sideload-install
                // artefact. Skip cer/appxsym/pfx/etc.
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        if (asset.ValueKind != JsonValueKind.Object) continue;
                        var aname = asset.TryGetProperty("name", out var an) && an.ValueKind == JsonValueKind.String
                            ? an.GetString() ?? "" : "";
                        var aurl = asset.TryGetProperty("browser_download_url", out var au) && au.ValueKind == JsonValueKind.String
                            ? au.GetString() ?? "" : "";
                        if (aname.EndsWith(".msixbundle", StringComparison.OrdinalIgnoreCase))
                        {
                            result.DownloadUrl = aurl;
                            result.AssetName = aname;
                            break;
                        }
                    }
                }

                result.IsUpdateAvailable = GoTweaksUpdateRules.IsNewer(result.LatestVersion, currentVersion);
                Logger.Info($"GoTweaks update check: current={currentVersion}, latest={result.LatestVersion}, update={result.IsUpdateAvailable}, asset={result.AssetName}");
            }
            catch (Exception ex)
            {
                Logger.Warn($"GoTweaks update check threw: {ex.Message}");
            }
            _lastResult = result;
            return result;
        }

        internal const string SignatureError = "Windows could not verify this update's signature. " +
            "Install this update once using the full installer ZIP from the GoTweaks releases page.";

        private static readonly string PowerShellPath =
            Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

        // GitHub redirects release assets to a CDN. Check each hop before sending it.
        internal static void DownloadAsset(string url, string target)
        {
            for (int redirects = 0; redirects <= 5; redirects++)
            {
                if (!GoTweaksUpdateRules.IsAllowedDownloadUrl(url))
                    throw new WebException("Expected an HTTPS GitHub download URL.");

                var request = WebRequest.CreateHttp(url);
                request.AllowAutoRedirect = false;
                request.UserAgent = "GoTweaks/1.0";
                request.Timeout = request.ReadWriteTimeout = 300000;
                using var response = (HttpWebResponse)request.GetResponse();
                if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                {
                    url = new Uri(request.RequestUri, response.Headers["Location"]).AbsoluteUri;
                    continue;
                }
                using var src = response.GetResponseStream();
                using var dst = File.Create(target);
                src.CopyTo(dst);
                return;
            }
            throw new WebException("Too many update redirects.");
        }

        internal static bool HasTrustedSignature(string path)
        {
            // "Valid" means trusted here, and either unexpired or timestamped before expiry.
            const string check =
                "$s = Get-AuthenticodeSignature -LiteralPath $env:GOTWEAKS_BUNDLE -ErrorAction Stop; " +
                "if ($s.Status -eq 'Valid') { exit 0 }; exit 1";
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = PowerShellPath,
                    Arguments = "-NoProfile -NonInteractive -Command \"" + check + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                info.EnvironmentVariables["GOTWEAKS_BUNDLE"] = path;
                using var process = Process.Start(info);
                if (process.WaitForExit(30000))
                {
                    if (process.ExitCode == 0) return true;
                    Logger.Warn($"Update signature rejected for {path} (exit code {process.ExitCode}).");
                    return false;
                }
                process.Kill();
                Logger.Warn("Update signature verification timed out.");
            }
            catch (Exception ex)
            {
                Logger.Warn($"Update signature verification failed: {ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// Downloads the msixbundle and launches `Add-AppxPackage` via
        /// PowerShell. Returns JSON the widget can display. Requires the
        /// msix signing cert to be trusted on the machine — if it isn't,
        /// the install fails cleanly and the user is pointed at the
        /// releases page.
        /// </summary>
        public static async Task<string> InstallAsync(string downloadUrl)
        {
            if (string.IsNullOrWhiteSpace(downloadUrl))
                return "{\"success\":false,\"message\":\"No download URL from GitHub release.\"}";

            if (!GoTweaksUpdateRules.IsAllowedDownloadUrl(downloadUrl))
                return "{\"success\":false,\"message\":\"Expected an HTTPS GitHub download URL.\"}";

            string fileName = Guid.NewGuid().ToString("N") + ".msixbundle";
            string dir = Path.Combine(Path.GetTempPath(), "GoTweaksSelfUpdate");
            try { Directory.CreateDirectory(dir); }
            catch (Exception ex) { return "{\"success\":false,\"message\":\"Temp dir: " + ex.Message.Replace("\"", "'") + "\"}"; }

            string target = Path.Combine(dir, fileName);
            Logger.Info($"GoTweaksUpdateService: downloading {downloadUrl} -> {target}");
            try
            {
                await Task.Run(() => DownloadAsset(downloadUrl, target));
            }
            catch (Exception ex)
            {
                Logger.Warn($"GoTweaks download failed: {ex.Message}");
                return "{\"success\":false,\"message\":\"Download failed: " + ex.Message.Replace("\"", "'") + "\"}";
            }

            if (!HasTrustedSignature(target))
            {
                try { File.Delete(target); }
                catch (Exception ex) { Logger.Warn($"Failed to remove rejected bundle: {ex.Message}"); }
                return JsonSerializer.Serialize(new { success = false, message = SignatureError });
            }

            // Kick off the install via PowerShell. Add-AppxPackage blocks for
            // seconds, so run it detached — we report "launched" and the
            // widget will disappear on its own once the app is reinstalled.
            try
            {
                string psCommand = $"Add-AppxPackage -Path '{target.Replace("'", "''")}' -ForceApplicationShutdown";
                var psi = new ProcessStartInfo
                {
                    FileName = PowerShellPath,
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{psCommand}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                Process.Start(psi);
                Logger.Info($"GoTweaks update install started via PowerShell for {target}");
                return "{\"success\":true,\"message\":\"Installing update — the widget will reload when finished.\"}";
            }
            catch (Exception ex)
            {
                Logger.Warn($"GoTweaks install launch failed: {ex.Message}");
                return "{\"success\":false,\"message\":\"Install failed: " + ex.Message.Replace("\"", "'") + "\"}";
            }
        }
    }

    internal sealed class GoTweaksUpdateResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string CurrentVersion { get; set; } = "";
        public string LatestVersion { get; set; } = "";
        public string LatestTag { get; set; } = "";
        public string ReleaseName { get; set; } = "";
        public string ReleasePageUrl { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string AssetName { get; set; } = "";

        public string ToJson()
        {
            return JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            });
        }
    }
}
