using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Frosty;

public enum SnowPreset
{
    Cozy,
    Classic,
    Heavy,
    Cyber
}

public enum MonitorMode
{
    AllMonitors = 0,
    PrimaryOnly = 1,
    SecondaryOnly = 2
}

internal static class ProcessMatcher
{
    private static readonly char[] Separators = { ',', ';', '\n', '\r' };

    public static bool Matches(string procName, string csvList)
    {
        if (string.IsNullOrWhiteSpace(procName) || string.IsNullOrWhiteSpace(csvList))
            return false;

        foreach (string raw in csvList.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string clean = raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? raw[..^4] : raw;
            if (string.Equals(procName, clean, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

public static class SnowPresets
{
    private readonly record struct Values(int Count, float Speed, float Wind, float Height);

    private static Values Get(SnowPreset p) => p switch
    {
        SnowPreset.Cozy => new Values(450, 0.7f, 0.4f, 26f),
        SnowPreset.Heavy => new Values(1400, 1.1f, 1.1f, 42f),
        _ => new Values(900, 0.9f, 0.8f, 34f)
    };

    public static void Apply(AppSettings s, SnowPreset preset)
    {
        Values v = Get(preset);
        s.ParticleCount = v.Count;
        s.SpeedMultiplier = v.Speed;
        s.WindMultiplier = v.Wind;
        s.MaxSnowHeight = v.Height;
        s.IsBlizzardMode = false;
        s.ParticleStyle = ParticleStyle.Snow;

        if (preset == SnowPreset.Cyber)
            s.ColorTheme = SnowColorTheme.CyberpunkNeon;
        else if (s.ColorTheme == SnowColorTheme.CyberpunkNeon)
            s.ColorTheme = SnowColorTheme.ClassicWhite;
    }

    public static SnowPreset? Detect(AppSettings s)
    {
        if (s.IsBlizzardMode || s.ParticleStyle != ParticleStyle.Snow) return null;

        bool neon = s.ColorTheme == SnowColorTheme.CyberpunkNeon;
        foreach (SnowPreset p in Enum.GetValues<SnowPreset>())
        {
            if ((p == SnowPreset.Cyber) != neon) continue;
            Values v = Get(p);
            if (s.ParticleCount == v.Count &&
                Math.Abs(s.SpeedMultiplier - v.Speed) < 0.01f &&
                Math.Abs(s.WindMultiplier - v.Wind) < 0.01f &&
                Math.Abs(s.MaxSnowHeight - v.Height) < 0.5f)
            {
                return p;
            }
        }
        return null;
    }
}

public sealed class AppSettings
{
    private const string RegistryRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRegistryName = "Frosty";

    public bool IsFirstRunCompleted { get; set; } = false;
    public bool IsEnglishLanguage { get; set; } = false;
    public bool EnableAutoUpdate { get; set; } = true;

    public int ParticleCount { get; set; } = 900;
    public float SizeMultiplier { get; set; } = 1.0f;
    public float SpeedMultiplier { get; set; } = 0.9f;
    public float WindMultiplier { get; set; } = 0.8f;
    public float WindChangeIntervalSeconds { get; set; } = 5.0f;
    public float SwayAmplitudeMultiplier { get; set; } = 1.0f;
    public float MaxSnowHeight { get; set; } = 34.0f;
    public float AccumulationRateMultiplier { get; set; } = 1.0f;
    public bool IsBlizzardMode { get; set; } = false;
    public SnowColorTheme ColorTheme { get; set; } = SnowColorTheme.ClassicWhite;
    public ParticleStyle ParticleStyle { get; set; } = ParticleStyle.Snow;

    public bool EnableSnowballCrafting { get; set; } = true;
    public bool EnableCursorScatter { get; set; } = true;
    public float CursorScatterPower { get; set; } = 0.5f;
    public float ObjectGravityMultiplier { get; set; } = 1.0f;
    public float SnowballToughnessMultiplier { get; set; } = 1.0f;
    public bool EnableWindowOcclusion { get; set; } = true;
    public bool KeepSnowOnHiddenWindows { get; set; } = true;
    public bool AccumulateOnTaskbar { get; set; } = true;
    public bool PauseInFullscreenGames { get; set; } = true;

    public bool EnableLivingSnowmen { get; set; } = true;
    public bool EnableWindowShakeShed { get; set; } = true;
    public float WindowShakeThreshold { get; set; } = 1.0f;
    public bool EnableScreenSplatters { get; set; } = true;

    public bool EnablePowerSaving { get; set; } = true;
    public float PowerSaveTimeoutSeconds { get; set; } = 60.0f;
    public bool EnableGlobalHotkeys { get; set; } = true;

    public bool EnableUiAnimations { get; set; } = true;
    public MonitorMode MonitorMode { get; set; } = MonitorMode.AllMonitors;
    public int TargetFps { get; set; } = 60;
    public string FullscreenWhitelist { get; set; } = "";
    public string ForcePauseProcesses { get; set; } = "";

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void CopyFrom(AppSettings other)
    {
        IsFirstRunCompleted = other.IsFirstRunCompleted;
        IsEnglishLanguage = other.IsEnglishLanguage;
        EnableAutoUpdate = other.EnableAutoUpdate;

        ParticleCount = other.ParticleCount;
        SizeMultiplier = other.SizeMultiplier;
        SpeedMultiplier = other.SpeedMultiplier;
        WindMultiplier = other.WindMultiplier;
        WindChangeIntervalSeconds = other.WindChangeIntervalSeconds;
        SwayAmplitudeMultiplier = other.SwayAmplitudeMultiplier;
        MaxSnowHeight = other.MaxSnowHeight;
        AccumulationRateMultiplier = other.AccumulationRateMultiplier;
        IsBlizzardMode = other.IsBlizzardMode;
        ColorTheme = other.ColorTheme;
        ParticleStyle = other.ParticleStyle;

        EnableSnowballCrafting = other.EnableSnowballCrafting;
        EnableCursorScatter = other.EnableCursorScatter;
        CursorScatterPower = other.CursorScatterPower;
        ObjectGravityMultiplier = other.ObjectGravityMultiplier;
        SnowballToughnessMultiplier = other.SnowballToughnessMultiplier;
        EnableWindowOcclusion = other.EnableWindowOcclusion;
        KeepSnowOnHiddenWindows = other.KeepSnowOnHiddenWindows;
        AccumulateOnTaskbar = other.AccumulateOnTaskbar;
        PauseInFullscreenGames = other.PauseInFullscreenGames;

        EnableLivingSnowmen = other.EnableLivingSnowmen;
        EnableWindowShakeShed = other.EnableWindowShakeShed;
        WindowShakeThreshold = other.WindowShakeThreshold;
        EnableScreenSplatters = other.EnableScreenSplatters;

        EnablePowerSaving = other.EnablePowerSaving;
        PowerSaveTimeoutSeconds = other.PowerSaveTimeoutSeconds;
        EnableGlobalHotkeys = other.EnableGlobalHotkeys;

        EnableUiAnimations = other.EnableUiAnimations;
        MonitorMode = other.MonitorMode;
        TargetFps = other.TargetFps;
        FullscreenWhitelist = other.FullscreenWhitelist;
        ForcePauseProcesses = other.ForcePauseProcesses;
    }

    private static string GetSettingsFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string dir = Path.Combine(appData, "Frosty");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "settings.json");
    }

    public static AppSettings Load()
    {
        string path = GetSettingsFilePath();
        if (!File.Exists(path))
            return new AppSettings();

        try
        {
            string json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json);
            if (loaded == null) return new AppSettings();
            loaded.ClampValues();
            return loaded;
        }
        catch (JsonException ex)
        {
            AppLogger.Error("Failed to parse settings.json; backing up corrupt file", ex);
            try
            {
                File.Copy(path, path + ".corrupt", overwrite: true);
            }
            catch
            {
            }
            return new AppSettings();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to load settings.json", ex);
            return new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            ClampValues();
            string path = GetSettingsFilePath();
            string tempPath = path + ".tmp";
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to save settings.json", ex);
        }
    }

    public void ClampValues()
    {
        ParticleCount = Math.Clamp(ParticleCount, 100, SnowSimulationEngine.MaxParticlesPool);
        SizeMultiplier = Math.Clamp(SizeMultiplier, 0.5f, 2.5f);
        SpeedMultiplier = Math.Clamp(SpeedMultiplier, 0.3f, 3.0f);
        WindMultiplier = Math.Clamp(WindMultiplier, 0.0f, 4.0f);
        WindChangeIntervalSeconds = Math.Clamp(WindChangeIntervalSeconds, 1.0f, 15.0f);
        SwayAmplitudeMultiplier = Math.Clamp(SwayAmplitudeMultiplier, 0.0f, 2.5f);
        MaxSnowHeight = Math.Clamp(MaxSnowHeight, 10.0f, 95.0f);
        AccumulationRateMultiplier = Math.Clamp(AccumulationRateMultiplier, 0.2f, 3.0f);
        CursorScatterPower = Math.Clamp(CursorScatterPower, 0.5f, 2.5f);
        ObjectGravityMultiplier = Math.Clamp(ObjectGravityMultiplier, 0.5f, 2.0f);
        SnowballToughnessMultiplier = Math.Clamp(SnowballToughnessMultiplier, 0.4f, 3.0f);
        WindowShakeThreshold = Math.Clamp(WindowShakeThreshold, 0.3f, 3.0f);
        PowerSaveTimeoutSeconds = Math.Clamp(PowerSaveTimeoutSeconds, 15.0f, 180.0f);
        if (TargetFps != 0 && TargetFps != 30 && TargetFps != 60) TargetFps = 60;
        if (!Enum.IsDefined(ColorTheme)) ColorTheme = SnowColorTheme.ClassicWhite;
        if (!Enum.IsDefined(ParticleStyle)) ParticleStyle = ParticleStyle.Snow;
        if (!Enum.IsDefined(MonitorMode)) MonitorMode = MonitorMode.AllMonitors;
        FullscreenWhitelist ??= string.Empty;
        ForcePauseProcesses ??= string.Empty;
    }

    public void ApplyToEngine(SnowSimulationEngine engine)
    {
        ClampValues();
        engine.SetActiveParticleCount(ParticleCount);
        engine.SetSizeMultiplier(SizeMultiplier);
        engine.SetSpeedMultiplier(SpeedMultiplier);
        engine.SetWindMultiplier(WindMultiplier);
        engine.SetWindChangeInterval(WindChangeIntervalSeconds);
        engine.SetSwayAmplitudeMultiplier(SwayAmplitudeMultiplier);
        engine.SetMaxSnowHeight(MaxSnowHeight);
        engine.SetAccumulationRateMultiplier(AccumulationRateMultiplier);
        engine.SetBlizzardMode(IsBlizzardMode);
        engine.SetColorTheme(ColorTheme);
        engine.SetParticleStyle(ParticleStyle);
        engine.SetSnowballCrafting(EnableSnowballCrafting);
        engine.SetCursorScatter(EnableCursorScatter);
        engine.SetCursorScatterPower(CursorScatterPower);
        engine.SetObjectGravityMultiplier(ObjectGravityMultiplier);
        engine.SetSnowballToughnessMultiplier(SnowballToughnessMultiplier);
        engine.SetWindowOcclusion(EnableWindowOcclusion);
        engine.SetKeepSnowOnHiddenWindows(KeepSnowOnHiddenWindows);
        engine.SetAccumulateOnTaskbar(AccumulateOnTaskbar);
        engine.SetLivingSnowmen(EnableLivingSnowmen);
        engine.SetWindowShakeShed(EnableWindowShakeShed);
        engine.SetWindowShakeThreshold(WindowShakeThreshold);
        engine.SetScreenSplatters(EnableScreenSplatters);
        engine.SetPowerSaving(EnablePowerSaving);
        engine.SetPowerSaveTimeoutSeconds(PowerSaveTimeoutSeconds);
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryRunKeyPath, writable: false);
            if (key?.GetValue(AppRegistryName) is not string val || string.IsNullOrWhiteSpace(val))
                return false;

            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
                return true;

            string cleaned = val.Trim().Trim('"');
            return string.Equals(cleaned, exePath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void SetAutoStart(bool enable)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryRunKeyPath, writable: true);
            if (key == null) return;

            if (enable)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(AppRegistryName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppRegistryName, throwOnMissingValue: false);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to update Windows autostart registry entry", ex);
        }
    }
}
