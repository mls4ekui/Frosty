using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Frosty;

public sealed record UpdateInfo(
    string TagVersion,
    string DownloadUrl,
    string AssetName,
    string HtmlUrl,
    string? Sha256Url = null);

public static class AutoUpdater
{
    private static readonly HttpClient Http = CreateClient(TimeSpan.FromSeconds(15));
    private static readonly HttpClient DownloadHttp = CreateClient(TimeSpan.FromMinutes(5));

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FrostyApp", AppConfig.CurrentVersion));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    internal static bool TryParseSemVer(string tag, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(tag)) return false;

        string clean = tag.Trim().TrimStart('v', 'V');
        int buildIdx = clean.IndexOf('+');
        if (buildIdx >= 0) clean = clean[..buildIdx];

        int preIdx = clean.IndexOf('-');
        if (preIdx >= 0) clean = clean[..preIdx];

        return Version.TryParse(clean, out Version? parsed) && parsed != null && (version = parsed) != null;
    }

    internal static bool IsTrustedGitHubUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps) return false;

        string host = uri.Host;
        return string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<UpdateInfo?> CheckForUpdatesAsync()
    {
        if (string.IsNullOrWhiteSpace(AppConfig.GitHubRepo))
            return null;

        try
        {
            string apiUrl = $"https://api.github.com/repos/{AppConfig.GitHubRepo}/releases/latest";
            using var response = await Http.GetAsync(apiUrl);
            if (!response.IsSuccessStatusCode) return null;

            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("tag_name", out var tagProp)) return null;
            string tag = tagProp.GetString() ?? "";

            if (!TryParseSemVer(tag, out Version remoteVer)) return null;
            if (!TryParseSemVer(AppConfig.CurrentVersion, out Version localVer)) return null;

            if (remoteVer <= localVer) return null;

            string rawHtmlUrl = root.TryGetProperty("html_url", out var htmlProp) ? (htmlProp.GetString() ?? "") : "";
            string htmlUrl = IsTrustedGitHubUrl(rawHtmlUrl) ? rawHtmlUrl : AppConfig.GitHubUrl;

            string downloadUrl = "";
            string assetName = "";
            var sha256Urls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                    string url = asset.TryGetProperty("browser_download_url", out var u) ? (u.GetString() ?? "") : "";
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url) || !IsTrustedGitHubUrl(url))
                        continue;

                    if (name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                    {
                        sha256Urls[name[..^7]] = url;
                        continue;
                    }

                    if (!string.IsNullOrEmpty(AppConfig.PreferredAssetName) &&
                        string.Equals(name, AppConfig.PreferredAssetName, StringComparison.OrdinalIgnoreCase))
                    {
                        downloadUrl = url;
                        assetName = name;
                    }
                    else if (string.IsNullOrEmpty(downloadUrl) &&
                             (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                              name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                    {
                        downloadUrl = url;
                        assetName = name;
                    }
                }
            }

            string? sha256Url = !string.IsNullOrEmpty(assetName) && sha256Urls.TryGetValue(assetName, out string? hashUrl)
                ? hashUrl
                : null;

            return new UpdateInfo(tag, downloadUrl, assetName, htmlUrl, sha256Url);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Update check failed", ex);
            return null;
        }
    }

    public static async Task<bool> DownloadAndApplyUpdateAsync(UpdateInfo info)
    {
        if (string.IsNullOrWhiteSpace(info.DownloadUrl) || !IsTrustedGitHubUrl(info.DownloadUrl))
        {
            AppConfig.OpenUrl(IsTrustedGitHubUrl(info.HtmlUrl) ? info.HtmlUrl : AppConfig.GitHubUrl);
            return false;
        }

        string? tempDir = null;
        string? batPath = null;

        try
        {
            string? currentExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
            {
                AppConfig.OpenUrl(info.HtmlUrl);
                return false;
            }

            string safeAssetName = Path.GetFileName(info.AssetName);
            if (string.IsNullOrWhiteSpace(safeAssetName))
            {
                AppLogger.Error($"Invalid update asset name: '{info.AssetName}'");
                return false;
            }

            string appDir = Path.GetDirectoryName(currentExe)!;
            string exeName = Path.GetFileName(currentExe);
            string id = Guid.NewGuid().ToString("N")[..8];
            tempDir = Path.Combine(Path.GetTempPath(), "Frosty_Update_" + id);
            Directory.CreateDirectory(tempDir);

            string downloadedFile = Path.Combine(tempDir, safeAssetName);
            using (var resp = await DownloadHttp.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using var fs = new FileStream(downloadedFile, FileMode.Create, FileAccess.Write, FileShare.None);
                await resp.Content.CopyToAsync(fs);
            }

            if (!string.IsNullOrWhiteSpace(info.Sha256Url) && IsTrustedGitHubUrl(info.Sha256Url))
            {
                string expectedText = await Http.GetStringAsync(info.Sha256Url);
                string expectedHash = expectedText.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                if (expectedHash.Length != 64)
                {
                    throw new InvalidDataException("Downloaded SHA-256 checksum file has an invalid format.");
                }

                string actualHash;
                await using (var verifyStream = File.OpenRead(downloadedFile))
                {
                    byte[] hashBytes = await SHA256.HashDataAsync(verifyStream);
                    actualHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
                }

                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"SHA-256 mismatch for update file. Expected {expectedHash}, got {actualHash}.");
                }
            }

            string sourceFolderForCopy = tempDir;
            bool isExe = downloadedFile.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

            if (downloadedFile.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                string extractDir = Path.Combine(tempDir, "extracted");
                ZipFile.ExtractToDirectory(downloadedFile, extractDir, overwriteFiles: true);
                File.Delete(downloadedFile);
                sourceFolderForCopy = extractDir;
            }
            else if (isExe)
            {
                string targetExeInTemp = Path.Combine(tempDir, exeName);
                if (!string.Equals(downloadedFile, targetExeInTemp, StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(downloadedFile, targetExeInTemp, overwrite: true);
                }
            }
            else
            {
                throw new InvalidDataException($"Unsupported update asset extension: {safeAssetName}");
            }

            // Place the script OUTSIDE tempDir so rmdir /S /Q tempDir does not delete the running script.
            batPath = Path.Combine(Path.GetTempPath(), $"Frosty_Apply_{id}.bat");
            int pid = Environment.ProcessId;
            string errorLog = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Frosty",
                "update_error.log");

            string copyCmd = isExe
                ? $@"copy /Y ""{Path.Combine(tempDir, exeName)}"" ""{currentExe}"" >nul 2>&1"
                : $@"xcopy /E /Y /I ""{sourceFolderForCopy}\*"" ""{appDir}\"" >nul 2>&1";

            string batContent = $@"@echo off
chcp 65001 >nul
set /a WAIT_COUNT=0
:waitloop
tasklist /FI ""PID eq {pid}"" 2>NUL | find /I ""{pid}"" >NUL
if ""%ERRORLEVEL%""==""0"" (
    set /a WAIT_COUNT+=1
    if %WAIT_COUNT% GEQ 30 goto copyfailed
    timeout /t 1 /nobreak >nul
    goto waitloop
)

set /a RETRIES=0
:retryloop
{copyCmd}
if ""%ERRORLEVEL%""==""0"" goto copysuccess
set /a RETRIES+=1
if %RETRIES% GEQ 5 goto copyfailed
timeout /t 1 /nobreak >nul
goto retryloop

:copysuccess
start """" ""{currentExe}""
rmdir /S /Q ""{tempDir}"" >nul 2>&1
del /F /Q ""%~f0"" >nul 2>&1
exit /b 0

:copyfailed
echo %DATE% %TIME% Update failed for PID {pid} >> ""{errorLog}""
start """" ""{currentExe}""
rmdir /S /Q ""{tempDir}"" >nul 2>&1
del /F /Q ""%~f0"" >nul 2>&1
exit /b 1
";
            await File.WriteAllTextAsync(batPath, batContent);

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"\"{batPath}\"\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                System.Windows.Application.Current.Shutdown();
            });

            return true;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to download or apply update", ex);
            TryDeleteTemp(tempDir, batPath);
            AppConfig.OpenUrl(IsTrustedGitHubUrl(info.HtmlUrl) ? info.HtmlUrl : AppConfig.GitHubUrl);
            return false;
        }
    }

    private static void TryDeleteTemp(string? tempDir, string? batPath)
    {
        try
        {
            if (!string.IsNullOrEmpty(tempDir) && Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
        catch
        {
        }

        try
        {
            if (!string.IsNullOrEmpty(batPath) && File.Exists(batPath))
                File.Delete(batPath);
        }
        catch
        {
        }
    }
}
