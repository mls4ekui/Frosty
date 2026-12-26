using System.Diagnostics;
using System.Reflection;

namespace Frosty;

public static class AppConfig
{
    public const string GitHubUrl = "https://github.com/mls4ekui/Frosty";
    public const string TelegramUrl = "https://t.me/M1ELS1";
    public const string GitHubRepo = "mls4ekui/Frosty";
    public const string PreferredAssetName = "Frosty.exe";

    public static readonly string CurrentVersion = ReadAssemblyVersion();

    private static string ReadAssemblyVersion()
    {
        try
        {
            Assembly asm = typeof(AppConfig).Assembly;
            string? info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                int plusIdx = info.IndexOf('+');
                if (plusIdx >= 0) info = info[..plusIdx];
                string clean = info.Trim().TrimStart('v', 'V');
                if (!string.IsNullOrWhiteSpace(clean)) return clean;
            }

            Version? ver = asm.GetName().Version;
            if (ver != null)
            {
                return ver.Build >= 0 ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : $"{ver.Major}.{ver.Minor}.0";
            }
        }
        catch
        {
        }

        return "1.2.0";
    }

    public static void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            AppLogger.Info($"Blocked unsafe URL open attempt: {url}");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Failed to open URL: {uri.AbsoluteUri}", ex);
        }
    }
}
