using System.IO;

namespace Frosty;

public static class AppLogger
{
    private const long MaxLogBytes = 128 * 1024;
    private static readonly object Sync = new();

    private static string GetLogPath()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Frosty");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "frosty.log");
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string context, Exception? ex = null)
    {
        string msg = ex == null ? context : $"{context}: {ex}";
        Write("ERROR", msg);
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (Sync)
            {
                string logFile = GetLogPath();
                if (File.Exists(logFile) && new FileInfo(logFile).Length > MaxLogBytes)
                {
                    File.WriteAllText(logFile, string.Empty);
                }

                File.AppendAllText(
                    logFile,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
        }
    }
}
