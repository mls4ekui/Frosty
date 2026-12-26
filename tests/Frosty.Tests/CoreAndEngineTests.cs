using Xunit;

namespace Frosty.Tests;

public sealed class CoreAndEngineTests
{
    private sealed class FakeTaskbarTracker : IWindowTracker
    {
        public static readonly IntPtr TaskbarHandle = new(0x1001);
        private readonly TrackedSurface _taskbar;

        public FakeTaskbarTracker(int width, int height)
        {
            _taskbar = new TrackedSurface
            {
                Handle = TaskbarHandle,
                Left = 0,
                Right = width,
                TopY = height - 40,
                BottomY = height,
                IsTaskbar = true,
                IsMaximizedOrTopDocked = false
            };
        }

        public IntPtr ActivelyDraggedWindow => IntPtr.Zero;
        public bool IsWindowMinimizingOrHidden(IntPtr hwnd) => false;

        public void SyncSurfacesForFrame(List<TrackedSurface> destination)
        {
            destination.Clear();
            destination.Add(_taskbar);
        }

        public void RefreshMovedWindowImmediate(List<TrackedSurface> snapshot)
        {
        }
    }

    [Fact]
    public void ClampValues_BoundsOutOfRangeNumbersAndInvalidEnums()
    {
        var s = new AppSettings
        {
            ParticleCount = 99999,
            SizeMultiplier = 0.01f,
            SpeedMultiplier = 99f,
            WindMultiplier = -5f,
            WindChangeIntervalSeconds = 100f,
            SwayAmplitudeMultiplier = -1f,
            MaxSnowHeight = 500f,
            AccumulationRateMultiplier = 0.0f,
            CursorScatterPower = 9f,
            ObjectGravityMultiplier = 0.01f,
            SnowballToughnessMultiplier = 99f,
            WindowShakeThreshold = 0.0f,
            PowerSaveTimeoutSeconds = 999f,
            TargetFps = 144,
            ColorTheme = (SnowColorTheme)999,
            ParticleStyle = (ParticleStyle)(-1),
            MonitorMode = (MonitorMode)42,
            FullscreenWhitelist = null!,
            ForcePauseProcesses = null!
        };

        s.ClampValues();

        Assert.Equal(SnowSimulationEngine.MaxParticlesPool, s.ParticleCount);
        Assert.Equal(0.5f, s.SizeMultiplier);
        Assert.Equal(3.0f, s.SpeedMultiplier);
        Assert.Equal(0.0f, s.WindMultiplier);
        Assert.Equal(15.0f, s.WindChangeIntervalSeconds);
        Assert.Equal(0.0f, s.SwayAmplitudeMultiplier);
        Assert.Equal(95.0f, s.MaxSnowHeight);
        Assert.Equal(0.2f, s.AccumulationRateMultiplier);
        Assert.Equal(2.5f, s.CursorScatterPower);
        Assert.Equal(0.5f, s.ObjectGravityMultiplier);
        Assert.Equal(3.0f, s.SnowballToughnessMultiplier);
        Assert.Equal(0.3f, s.WindowShakeThreshold);
        Assert.Equal(180.0f, s.PowerSaveTimeoutSeconds);
        Assert.Equal(60, s.TargetFps);
        Assert.Equal(SnowColorTheme.ClassicWhite, s.ColorTheme);
        Assert.Equal(ParticleStyle.Snow, s.ParticleStyle);
        Assert.Equal(MonitorMode.AllMonitors, s.MonitorMode);
        Assert.Equal(string.Empty, s.FullscreenWhitelist);
        Assert.Equal(string.Empty, s.ForcePauseProcesses);
    }

    [Fact]
    public void CopyFrom_CopiesAllSettings()
    {
        var source = new AppSettings
        {
            IsFirstRunCompleted = true,
            IsEnglishLanguage = true,
            EnableAutoUpdate = false,
            ParticleCount = 1550,
            SizeMultiplier = 1.8f,
            SpeedMultiplier = 1.4f,
            WindMultiplier = 2.2f,
            WindChangeIntervalSeconds = 9.0f,
            SwayAmplitudeMultiplier = 1.5f,
            MaxSnowHeight = 60.0f,
            AccumulationRateMultiplier = 2.1f,
            IsBlizzardMode = true,
            ColorTheme = SnowColorTheme.RoyalGold,
            ParticleStyle = ParticleStyle.SakuraPetals,
            EnableSnowballCrafting = false,
            EnableCursorScatter = false,
            CursorScatterPower = 1.7f,
            ObjectGravityMultiplier = 1.3f,
            SnowballToughnessMultiplier = 2.0f,
            EnableWindowOcclusion = false,
            KeepSnowOnHiddenWindows = false,
            AccumulateOnTaskbar = false,
            PauseInFullscreenGames = false,
            EnableLivingSnowmen = false,
            EnableWindowShakeShed = false,
            WindowShakeThreshold = 2.4f,
            EnableScreenSplatters = false,
            EnablePowerSaving = false,
            PowerSaveTimeoutSeconds = 120.0f,
            EnableGlobalHotkeys = false,
            EnableUiAnimations = false,
            MonitorMode = MonitorMode.PrimaryOnly,
            TargetFps = 30,
            FullscreenWhitelist = "vlc, mpv",
            ForcePauseProcesses = "blender"
        };

        var target = new AppSettings();
        target.CopyFrom(source);

        Assert.Equal(source.IsFirstRunCompleted, target.IsFirstRunCompleted);
        Assert.Equal(source.IsEnglishLanguage, target.IsEnglishLanguage);
        Assert.Equal(source.EnableAutoUpdate, target.EnableAutoUpdate);
        Assert.Equal(source.ParticleCount, target.ParticleCount);
        Assert.Equal(source.MaxSnowHeight, target.MaxSnowHeight);
        Assert.Equal(source.IsBlizzardMode, target.IsBlizzardMode);
        Assert.Equal(source.ColorTheme, target.ColorTheme);
        Assert.Equal(source.ParticleStyle, target.ParticleStyle);
        Assert.Equal(source.MonitorMode, target.MonitorMode);
        Assert.Equal(source.TargetFps, target.TargetFps);
        Assert.Equal(source.FullscreenWhitelist, target.FullscreenWhitelist);
        Assert.Equal(source.ForcePauseProcesses, target.ForcePauseProcesses);
        Assert.Equal(source.EnableScreenSplatters, target.EnableScreenSplatters);
        Assert.Equal(source.WindowShakeThreshold, target.WindowShakeThreshold);
    }

    [Fact]
    public void SnowPresets_ApplyResetsParticleStyleAndDetectRespectsStyleAndBlizzard()
    {
        var s = new AppSettings
        {
            ParticleStyle = ParticleStyle.AutumnLeaves,
            IsBlizzardMode = true
        };

        SnowPresets.Apply(s, SnowPreset.Cyber);
        Assert.Equal(ParticleStyle.Snow, s.ParticleStyle);
        Assert.Equal(SnowColorTheme.CyberpunkNeon, s.ColorTheme);
        Assert.False(s.IsBlizzardMode);
        Assert.Equal(SnowPreset.Cyber, SnowPresets.Detect(s));

        s.ParticleStyle = ParticleStyle.Embers;
        Assert.Null(SnowPresets.Detect(s));

        s.ParticleStyle = ParticleStyle.Snow;
        s.IsBlizzardMode = true;
        Assert.Null(SnowPresets.Detect(s));
    }

    [Theory]
    [InlineData("chrome", "", false)]
    [InlineData("chrome", "chrome, msedge", true)]
    [InlineData("CHROME", "chrome.exe; firefox", true)]
    [InlineData("vlc", "mpv\r\nvlc.EXE\nobs64", true)]
    [InlineData("chrom", "chrome", false)]
    public void ProcessMatcher_MatchesExpectedProcesses(string procName, string list, bool expected)
    {
        Assert.Equal(expected, ProcessMatcher.Matches(procName, list));
    }

    [Theory]
    [InlineData("v1.2.3", true, 1, 2, 3)]
    [InlineData("1.2.3-beta.1", true, 1, 2, 3)]
    [InlineData("V2.0.0+abc123", true, 2, 0, 0)]
    [InlineData("not-a-version", false, 0, 0, 0)]
    [InlineData("", false, 0, 0, 0)]
    public void AutoUpdater_TryParseSemVer_HandlesTags(string tag, bool expectedOk, int maj, int min, int build)
    {
        bool ok = AutoUpdater.TryParseSemVer(tag, out Version ver);
        Assert.Equal(expectedOk, ok);
        if (expectedOk)
        {
            Assert.Equal(new Version(maj, min, build), ver);
        }
    }

    [Theory]
    [InlineData("https://github.com/mls4ekui/Frosty/releases", true)]
    [InlineData("https://objects.githubusercontent.com/some/file.exe", true)]
    [InlineData("https://api.github.com/repos/mls4ekui/Frosty", true)]
    [InlineData("http://github.com/mls4ekui/Frosty", false)]
    [InlineData("https://evil-github.com/Frosty.exe", false)]
    [InlineData("https://example.com/Frosty.exe", false)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    public void AutoUpdater_IsTrustedGitHubUrl_ValidatesSchemeAndHost(string url, bool expected)
    {
        Assert.Equal(expected, AutoUpdater.IsTrustedGitHubUrl(url));
    }

    [Fact]
    public void SnowSimulationEngine_TaskbarSnowNeverExceedsMaxSnowHeightAndClampsOnDecrease()
    {
        const int w = 640;
        const int h = 360;
        const float maxInitial = 22f;
        const float maxLowered = 12f;

        var tracker = new FakeTaskbarTracker(w, h);
        using var engine = new SnowSimulationEngine(0, 0, w, h, tracker);
        engine.SetMaxSnowHeight(maxInitial);
        engine.SetActiveParticleCount(SnowSimulationEngine.MaxParticlesPool);
        engine.SetAccumulationRateMultiplier(3.0f);
        engine.SetSpeedMultiplier(3.0f);
        engine.SetAccumulateOnTaskbar(true);
        engine.SetCursorScatter(false);

        for (int i = 0; i < 600; i++)
        {
            engine.Update(0.05f);
        }

        Assert.True(engine.SnowBanksForTests.TryGetValue(FakeTaskbarTracker.TaskbarHandle, out SurfaceSnowBank? bank));
        Assert.NotNull(bank);
        Assert.True(bank!.HasAnySnow);
        Assert.All(bank.Heights, height => Assert.InRange(height, 0f, maxInitial + 0.001f));

        engine.SetMaxSnowHeight(maxLowered);
        Assert.All(bank.Heights, height => Assert.InRange(height, 0f, maxLowered + 0.001f));
    }
}
