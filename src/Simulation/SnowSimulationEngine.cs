using System.Runtime.CompilerServices;
using SkiaSharp;

namespace Frosty;

public sealed partial class SnowSimulationEngine : IDisposable
{
    public const int MaxParticlesPool = 2500;
    private const int MaxSplashParticles = 360;
    private const int MaxAkBullets = 64;
    private const int MaxShellCasings = 48;
    private const int BucketSize = 8;
    private const float DefaultMaxSnowHeight = 38f;
    private const float BaseGravity = 980f;
    private const int SpriteCount = 4;
    private const int ColorVariantCount = 8;
    private const float SurfaceContactOffset = 2.0f;
    private const float BaseWallShatterSpeed = 420f;

    private const float ShakeAccelFloor = 12000f;
    private const float ShakeEnergyDecaySeconds = 0.45f;
    private const float ShakeBaseThreshold = 2800f;
    private const float ShakeStickyLayer = 1.4f;

    private static readonly int[] SpriteSizes = { 12, 18, 24, 32 };
    private static readonly float[] SpriteHalfSizes = { 6f, 9f, 12f, 16f };

    private struct LandingSurfaceEntry
    {
        public int SnapshotIndex;
        public int Left;
        public int Right;
        public int TopY;
        public int WinBuckets;
        public bool IsTaskbar;
        public SurfaceSnowBank Bank;
    }

    private int _originX;
    private int _originY;
    private int _width;
    private int _height;
    private int _bucketCount;
    private readonly IWindowTracker _tracker;

    private readonly Particle[] _particles = new Particle[MaxParticlesPool];
    private readonly SplashParticle[] _splashParticles = new SplashParticle[MaxSplashParticles];
    private readonly AkBullet[] _akBullets = new AkBullet[MaxAkBullets];
    private readonly ShellCasing[] _shellCasings = new ShellCasing[MaxShellCasings];
    private int _nextSplashIndex;
    private int _nextBulletIndex;
    private int _nextShellIndex;

    private readonly SKBitmap[,] _bakedBitmaps = new SKBitmap[ColorVariantCount, SpriteCount];

    private int _activeParticles = 1200;
    private float _windMultiplier = 1.0f;
    private float _windChangeInterval = 5.0f;
    private float _swayMultiplier = 1.0f;
    private float _speedMultiplier = 1.0f;
    private float _sizeMultiplier = 1.0f;
    private float _maxSnowHeight = DefaultMaxSnowHeight;
    private float _accumulationRateMultiplier = 1.0f;

    private bool _isBlizzardMode;
    private bool _enablePowerSaving = true;
    private float _powerSaveTimeoutSeconds = 60.0f;
    private bool _enableCursorScatter = true;
    private float _cursorScatterPower = 0.5f;
    private bool _enableSnowballCrafting = true;
    private float _objectGravityMultiplier = 1.0f;
    private float _snowballToughnessMultiplier = 1.0f;
    private bool _enableWindowOcclusion = true;
    private bool _keepSnowOnHiddenWindows = true;
    private bool _accumulateOnTaskbar = true;

    private bool _enableLivingSnowmen = true;
    private bool _forceAk47EasterEgg;
    private bool _enableWindowShakeShed = true;
    private float _windowShakeThreshold = 1.0f;
    private bool _enableScreenSplatters = true;

    private SnowColorTheme _colorTheme = SnowColorTheme.ClassicWhite;
    private ParticleStyle _particleStyle = ParticleStyle.Snow;
    private SKBitmap? _bankTextureBitmap;
    private SKShader? _bankTextureShader;

    private SKRect _settingsExclusionRect;
    private bool _hasSettingsExclusion;
    private SKRect _trayExclusionRect;
    private bool _hasTrayExclusion;
    private SKRect _welcomeExclusionRect;
    private bool _hasWelcomeExclusion;

    private readonly List<TrackedSurface> _surfacesSnapshot = new(64);
    private LandingSurfaceEntry[] _landingCache = new LandingSurfaceEntry[64];
    private int _landingCacheCount;

    private readonly Dictionary<IntPtr, SurfaceSnowBank> _snowBanks = new(64);
    private readonly List<IntPtr> _cleanupKeys = new(32);

    private readonly List<Snowball> _snowballs = new(32);
    private readonly List<Snowman> _snowmen = new(16);
    private readonly List<ScreenSplatter> _splatters = new(24);

    private Snowball? _activeSnowball;
    private Snowman? _activeSnowman;
    private float _throwVx;
    private float _throwVy;

    private readonly SKPaint _snowdriftPaint;
    private readonly SKPaint _ballShadowPaint;
    private readonly SKPaint _activeHighlightPaint;
    private readonly SKPaint _detailPaint;
    private readonly SKPaint _branchPaint;
    private readonly SKPaint _carrotPaint;
    private readonly SKPaint _hatPaint;
    private readonly SKPaint _scarfPaint;
    private readonly SKPaint _splatterShadowPaint;
    private readonly SKPaint _splatterBasePaint;
    private readonly SKPaint _splatterCorePaint;
    private readonly SKPaint _akMetalPaint;
    private readonly SKPaint _akWoodPaint;
    private readonly SKPaint _akFlashOuterPaint;
    private readonly SKPaint _akFlashInnerPaint;
    private readonly SKPaint _akTracerPaint;
    private readonly SKPaint _akShellPaint;
    private readonly SKPath _reusablePath = new();
    private readonly SKPath _occluderPath = new();
    private readonly Random _rng = new();

    private static readonly SKColor[] NeonPalette =
    {
        new(0, 245, 255),
        new(255, 42, 212),
        new(168, 85, 247),
        new(56, 189, 248),
        new(52, 211, 153),
        new(244, 114, 182),
        new(129, 140, 248),
        new(34, 211, 238)
    };

    private static readonly SKColor[] GoldPalette =
    {
        new(255, 215, 0),
        new(255, 236, 139),
        new(251, 191, 36),
        new(245, 158, 11),
        new(254, 240, 138),
        new(253, 224, 71),
        new(255, 250, 205),
        new(217, 119, 6)
    };

    private static readonly SKColor[] ConfettiPalette =
    {
        new(255, 99, 132),
        new(54, 162, 235),
        new(255, 206, 86),
        new(75, 192, 192),
        new(153, 102, 255),
        new(255, 159, 64),
        new(74, 222, 128),
        new(244, 114, 182)
    };

    private static readonly SKColor[] SakuraPalette =
    {
        new(255, 183, 197),
        new(255, 209, 220),
        new(244, 143, 177),
        new(255, 228, 235),
        new(251, 160, 184),
        new(255, 192, 203),
        new(249, 168, 212),
        new(255, 240, 245)
    };

    private static readonly SKColor[] AutumnPalette =
    {
        new(234, 88, 12),
        new(217, 119, 6),
        new(220, 38, 38),
        new(245, 158, 11),
        new(180, 83, 9),
        new(251, 146, 60),
        new(194, 65, 12),
        new(239, 68, 68)
    };

    private static readonly SKColor[] EmberPalette =
    {
        new(255, 107, 53),
        new(255, 159, 28),
        new(255, 214, 10),
        new(247, 127, 0),
        new(255, 84, 0),
        new(255, 190, 11),
        new(251, 86, 7),
        new(255, 230, 150)
    };

    private static readonly SKColor[] ScarfColors =
    {
        new(220, 45, 55),
        new(35, 135, 230),
        new(40, 175, 95),
        new(230, 140, 25)
    };

    private float _globalWind;
    private float _targetWind;
    private float _windTimer;
    private float _blizzardGustPhase;

    private float _prevMouseX;
    private float _prevMouseY;
    private bool _resetMouseDelta = true;
    private float _idleSeconds;

    public bool IsInPowerSaveSleep => _enablePowerSaving && _idleSeconds >= _powerSaveTimeoutSeconds && !HasActiveInteraction;
    public bool HasActiveInteraction => _activeSnowball != null || _activeSnowman != null;
    public bool IsAk47EasterEggActive => _forceAk47EasterEgg;
    internal IReadOnlyDictionary<IntPtr, SurfaceSnowBank> SnowBanksForTests => _snowBanks;

    public SnowSimulationEngine(int originX, int originY, int width, int height, IWindowTracker tracker)
    {
        _originX = originX;
        _originY = originY;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _bucketCount = (_width / BucketSize) + 4;
        _tracker = tracker;

        _snowdriftPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(246, 250, 255, 248)
        };

        _ballShadowPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = new SKColor(195, 215, 235, 200)
        };

        _activeHighlightPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.2f,
            Color = new SKColor(56, 189, 248, 220)
        };

        _detailPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(35, 40, 48, 255)
        };

        _branchPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.4f,
            StrokeCap = SKStrokeCap.Round,
            Color = new SKColor(105, 68, 42, 255)
        };

        _carrotPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(245, 115, 25, 255)
        };

        _hatPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(45, 52, 64, 255)
        };

        _scarfPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = ScarfColors[0]
        };

        _splatterShadowPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(165, 190, 215, 110)
        };

        _splatterBasePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(232, 242, 252, 225)
        };

        _splatterCorePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(250, 253, 255, 245)
        };

        _akMetalPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(36, 40, 46, 255)
        };

        _akWoodPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(145, 76, 32, 255)
        };

        _akFlashOuterPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(255, 150, 20, 220)
        };

        _akFlashInnerPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(255, 245, 175, 250)
        };

        _akTracerPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.2f,
            StrokeCap = SKStrokeCap.Round,
            Color = new SKColor(255, 220, 75, 245)
        };

        _akShellPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = new SKColor(230, 185, 55, 255)
        };

        RebuildBakedBitmaps();
        InitializeParticles();
    }

    public void WakeFromIdle()
    {
        _idleSeconds = 0f;
    }

    public void SetUiExclusionRects(NativeMethods.RECT? settingsRect, NativeMethods.RECT? trayRect, NativeMethods.RECT? welcomeRect = null)
    {
        if (settingsRect.HasValue)
        {
            var r = settingsRect.Value;
            _settingsExclusionRect = new SKRect(r.Left - _originX, r.Top - _originY, r.Right - _originX, r.Bottom - _originY);
            _hasSettingsExclusion = true;
        }
        else
        {
            _hasSettingsExclusion = false;
        }

        if (trayRect.HasValue)
        {
            var r = trayRect.Value;
            _trayExclusionRect = new SKRect(r.Left - _originX, r.Top - _originY, r.Right - _originX, r.Bottom - _originY);
            _hasTrayExclusion = true;
        }
        else
        {
            _hasTrayExclusion = false;
        }

        if (welcomeRect.HasValue)
        {
            var r = welcomeRect.Value;
            _welcomeExclusionRect = new SKRect(r.Left - _originX, r.Top - _originY, r.Right - _originX, r.Bottom - _originY);
            _hasWelcomeExclusion = true;
        }
        else
        {
            _hasWelcomeExclusion = false;
        }
    }

    public void NotifyResume()
    {
        _resetMouseDelta = true;
        _idleSeconds = 0f;
    }

    public void UpdateScreenBounds(int originX, int originY, int width, int height)
    {
        _originX = originX;
        _originY = originY;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _bucketCount = (_width / BucketSize) + 4;

        foreach (var bank in _snowBanks.Values)
        {
            bank.EnsureCapacity(_bucketCount);
        }

        for (int i = 0; i < MaxParticlesPool; i++)
        {
            ref Particle p = ref _particles[i];
            while (p.X < 0f) p.X += _width;
            while (p.X >= _width) p.X -= _width;
            if (p.Y > _height + 15f)
            {
                p.Y = (float)(_rng.NextDouble() * _height);
            }
        }

        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball sb = _snowballs[i];
            if (!sb.IsGrounded)
            {
                sb.X = Math.Clamp(sb.X, sb.Radius, Math.Max(sb.Radius, _width - sb.Radius));
                sb.Y = Math.Clamp(sb.Y, sb.Radius, Math.Max(sb.Radius, _height - sb.Radius));
            }
        }

        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman sm = _snowmen[i];
            if (!sm.IsGrounded)
            {
                sm.X = Math.Clamp(sm.X, sm.MaxRadius, Math.Max(sm.MaxRadius, _width - sm.MaxRadius));
                sm.BottomY = Math.Clamp(sm.BottomY, sm.TotalHeight, Math.Max(sm.TotalHeight, _height));
            }
        }

        for (int i = 0; i < _splatters.Count; i++)
        {
            ScreenSplatter sp = _splatters[i];
            float pad = sp.BaseRadius * 0.5f;
            sp.X = Math.Clamp(sp.X, pad, Math.Max(pad, _width - pad));
            sp.Y = Math.Clamp(sp.Y, pad, Math.Max(pad, _height - pad));
        }

        _resetMouseDelta = true;
    }

    public void SetActiveParticleCount(int count) => _activeParticles = Math.Clamp(count, 100, MaxParticlesPool);
    public void SetPreviewParticleCount(int count) => _activeParticles = Math.Clamp(count, 15, MaxParticlesPool);
    public void SetWindMultiplier(float multiplier) => _windMultiplier = Math.Clamp(multiplier, 0f, 4f);
    public void SetWindChangeInterval(float seconds) => _windChangeInterval = Math.Clamp(seconds, 1f, 15f);
    public void SetSwayAmplitudeMultiplier(float multiplier) => _swayMultiplier = Math.Clamp(multiplier, 0f, 2.5f);
    public void SetSpeedMultiplier(float multiplier) => _speedMultiplier = Math.Clamp(multiplier, 0.3f, 3.0f);

    public void SetSizeMultiplier(float multiplier)
    {
        float clamped = Math.Clamp(multiplier, 0.5f, 2.5f);
        if (Math.Abs(_sizeMultiplier - clamped) < 0.005f) return;
        _sizeMultiplier = clamped;

        for (int i = 0; i < MaxParticlesPool; i++)
        {
            ref Particle p = ref _particles[i];
            p.Radius = p.BaseRadius * _sizeMultiplier;
            p.SpriteIndex = (byte)Math.Clamp((int)((p.Radius - 1.2f) * 0.75f), 0, SpriteCount - 1);
        }
    }

    public void SetMaxSnowHeight(float maxHeight)
    {
        _maxSnowHeight = Math.Clamp(maxHeight, 10f, 95f);

        foreach (var bank in _snowBanks.Values)
        {
            if (!bank.HasAnySnow) continue;

            bool modified = false;
            for (int b = 0; b < bank.Heights.Length; b++)
            {
                if (bank.Heights[b] > _maxSnowHeight)
                {
                    bank.Heights[b] = _maxSnowHeight;
                    modified = true;
                }
            }
            if (modified)
            {
                bank.IsDirty = true;
            }
        }
    }

    public void SetAccumulationRateMultiplier(float mult) => _accumulationRateMultiplier = Math.Clamp(mult, 0.2f, 3.0f);
    public void SetBlizzardMode(bool enabled) => _isBlizzardMode = enabled;
    public void SetPowerSaving(bool enabled) => _enablePowerSaving = enabled;
    public void SetPowerSaveTimeoutSeconds(float seconds) => _powerSaveTimeoutSeconds = Math.Clamp(seconds, 15f, 180f);
    public void SetCursorScatter(bool enabled) => _enableCursorScatter = enabled;
    public void SetCursorScatterPower(float power) => _cursorScatterPower = Math.Clamp(power, 0.5f, 2.5f);
    public void SetSnowballCrafting(bool enabled) => _enableSnowballCrafting = enabled;
    public void SetObjectGravityMultiplier(float mult) => _objectGravityMultiplier = Math.Clamp(mult, 0.5f, 2.0f);
    public void SetSnowballToughnessMultiplier(float mult) => _snowballToughnessMultiplier = Math.Clamp(mult, 0.4f, 3.0f);
    public void SetWindowOcclusion(bool enabled) => _enableWindowOcclusion = enabled;
    public void SetKeepSnowOnHiddenWindows(bool enabled) => _keepSnowOnHiddenWindows = enabled;

    public void SetLivingSnowmen(bool enabled) => _enableLivingSnowmen = enabled;
    public void SetWindowShakeShed(bool enabled) => _enableWindowShakeShed = enabled;
    public void SetWindowShakeThreshold(float value) => _windowShakeThreshold = Math.Clamp(value, 0.3f, 3.0f);
    public void SetScreenSplatters(bool enabled)
    {
        _enableScreenSplatters = enabled;
        if (!enabled) _splatters.Clear();
    }

    public void SetAccumulateOnTaskbar(bool enabled)
    {
        if (_accumulateOnTaskbar == enabled) return;
        _accumulateOnTaskbar = enabled;
        if (!enabled)
        {
            foreach (var bank in _snowBanks.Values)
            {
                if (bank.IsTaskbar) bank.ClearHeights();
            }
        }
    }

    public void SetColorTheme(SnowColorTheme theme)
    {
        if (_colorTheme == theme) return;
        _colorTheme = theme;
        if (_particleStyle == ParticleStyle.Snow)
            RebuildBakedBitmaps();
    }

    private bool IsSnowMode => _particleStyle == ParticleStyle.Snow;

    public void SetParticleStyle(ParticleStyle style)
    {
        if (_particleStyle == style) return;
        _particleStyle = style;
        if (!IsSnowMode)
        {
            ClearSnowmenAndSnowballs();
        }
        RebuildBakedBitmaps();
    }

    public bool ToggleAk47EasterEgg()
    {
        _forceAk47EasterEgg = !_forceAk47EasterEgg;
        return _forceAk47EasterEgg;
    }

    public void ClearAllSnow()
    {
        foreach (var bank in _snowBanks.Values)
        {
            bank.ClearHeights();
        }
        Array.Clear(_splashParticles, 0, _splashParticles.Length);
        Array.Clear(_akBullets, 0, _akBullets.Length);
        Array.Clear(_shellCasings, 0, _shellCasings.Length);
        _snowballs.Clear();
        _snowmen.Clear();
        _splatters.Clear();
        _activeSnowball = null;
        _activeSnowman = null;
    }

    public void ClearSnowmenAndSnowballs()
    {
        for (int i = 0; i < _snowmen.Count; i++)
        {
            ShatterSnowman(_snowmen[i], spawnSplatters: false);
        }
        for (int i = 0; i < _snowballs.Count; i++)
        {
            ShatterSnowball(_snowballs[i]);
        }
        Array.Clear(_akBullets, 0, _akBullets.Length);
        Array.Clear(_shellCasings, 0, _shellCasings.Length);
        _snowballs.Clear();
        _snowmen.Clear();
        _splatters.Clear();
        _activeSnowball = null;
        _activeSnowman = null;
    }

    private void InitializeParticles()
    {
        for (int i = 0; i < MaxParticlesPool; i++)
        {
            ResetParticle(ref _particles[i], randomY: true);
        }
    }

    private void ResetParticle(ref Particle p, bool randomY)
    {
        p.X = (float)(_rng.NextDouble() * _width);
        p.Y = randomY ? (float)(_rng.NextDouble() * _height) : -12f - (float)(_rng.NextDouble() * 45f);
        p.BaseRadius = 1.8f + (float)(_rng.NextDouble() * 3.4f);
        p.Radius = p.BaseRadius * _sizeMultiplier;
        p.Vy = (38f + p.Radius * 16f + (float)(_rng.NextDouble() * 18f)) * _speedMultiplier;
        p.Vx = 0f;
        p.Phase = (float)(_rng.NextDouble() * Math.PI * 2.0);
        p.SwingAmplitude = 12f + (float)(_rng.NextDouble() * 22f);
        p.SwingFrequency = 1.1f + (float)(_rng.NextDouble() * 1.6f);
        p.SpriteIndex = (byte)Math.Clamp((int)((p.Radius - 1.2f) * 0.75f), 0, SpriteCount - 1);
        p.ColorIndex = (byte)_rng.Next(0, ColorVariantCount);
    }

    private void SpawnSplashParticle(float x, float y, float vx, float vy)
    {
        ref SplashParticle sp = ref _splashParticles[_nextSplashIndex];
        _nextSplashIndex = (_nextSplashIndex + 1) % MaxSplashParticles;

        sp.Active = true;
        sp.X = x;
        sp.Y = y;
        sp.Vx = vx + ((float)_rng.NextDouble() - 0.5f) * 55f;
        sp.Vy = vy;
        sp.MaxLife = 0.55f + (float)_rng.NextDouble() * 0.65f;
        sp.Life = sp.MaxLife;
        sp.SpriteIndex = (byte)_rng.Next(0, 2);
        sp.ColorIndex = (byte)_rng.Next(0, ColorVariantCount);
    }

    private void SpawnAkBullet(Snowman owner, float x, float y, float vx, float vy)
    {
        ref AkBullet b = ref _akBullets[_nextBulletIndex];
        _nextBulletIndex = (_nextBulletIndex + 1) % MaxAkBullets;
        b.Active = true;
        b.X = x;
        b.Y = y;
        b.Vx = vx;
        b.Vy = vy;
        b.Life = 1.6f;
        b.Owner = owner;
    }

    private void SpawnShellCasing(float x, float y, sbyte facingDir)
    {
        ref ShellCasing sc = ref _shellCasings[_nextShellIndex];
        _nextShellIndex = (_nextShellIndex + 1) % MaxShellCasings;
        sc.Active = true;
        sc.X = x;
        sc.Y = y;
        sc.Vx = -facingDir * (55f + (float)_rng.NextDouble() * 85f);
        sc.Vy = -140f - (float)_rng.NextDouble() * 90f;
        sc.Angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
        sc.AngularVel = (facingDir >= 0 ? -1f : 1f) * (12f + (float)_rng.NextDouble() * 16f);
        sc.Life = 0.85f;
    }

    private static int GetLocalBucketIndex(float screenX, int windowLeft, int maxBuckets)
    {
        int localPx = (int)screenX - windowLeft;
        return Math.Clamp(localPx / BucketSize, 0, maxBuckets - 1);
    }

    private static int GetWindowBucketCount(in TrackedSurface surf, int maxBuckets)
    {
        int widthPx = Math.Max(0, surf.Right - surf.Left);
        return Math.Clamp((widthPx / BucketSize) + 1, 3, maxBuckets - 1);
    }

    private static float GetMaxBankHeightNearLocalBucket(SurfaceSnowBank bank, int localBucket, int windowBucketCount)
    {
        int start = Math.Max(0, localBucket - 2);
        int end = Math.Min(windowBucketCount - 1, localBucket + 2);
        float maxH = 0f;
        for (int b = start; b <= end; b++)
        {
            if (bank.Heights[b] > maxH)
                maxH = bank.Heights[b];
        }
        return maxH;
    }

    private bool CanAccumulateOnSurface(in TrackedSurface surf)
    {
        if (surf.IsTaskbar) return _accumulateOnTaskbar;
        if (surf.IsMaximizedOrTopDocked) return false;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsPointInsideExcludedUi(float x, float y)
    {
        if (_hasSettingsExclusion && _settingsExclusionRect.Contains(x, y))
            return true;
        if (_hasTrayExclusion && _trayExclusionRect.Contains(x, y))
            return true;
        if (_hasWelcomeExclusion && _welcomeExclusionRect.Contains(x, y))
            return true;
        return false;
    }

    private bool IsPointCoveredByHigherWindow(float x, float y, int surfaceIndex)
    {
        if (!_enableWindowOcclusion)
            return false;

        for (int j = 0; j < surfaceIndex; j++)
        {
            TrackedSurface higher = _surfacesSnapshot[j];
            if (higher.IsTaskbar) continue;
            if (higher.IsMaximizedOrTopDocked) return true;
            if (x >= higher.Left - 2 && x <= higher.Right + 2 && y >= higher.TopY - 2 && y <= higher.BottomY + 2)
                return true;
        }
        return false;
    }

    private bool IsPointHiddenBehindHigherWindow(float x, float y, int limit)
    {
        int n = Math.Min(limit, _surfacesSnapshot.Count);
        for (int j = 0; j < n; j++)
        {
            TrackedSurface higher = _surfacesSnapshot[j];
            if (higher.IsMaximizedOrTopDocked) return true;
            if (x >= higher.Left - 2 && x <= higher.Right + 2 && y >= higher.TopY - 2 && y <= higher.BottomY + 2)
                return true;
        }
        return false;
    }

    private bool IsSpotHidden(in TrackedSurface surf, float x, float y)
    {
        int idx = FindSurfaceIndexByHandle(surf.Handle);
        return idx > 0 && IsPointHiddenBehindHigherWindow(x, y, idx);
    }

    public void Update(float dt)
    {
        _blizzardGustPhase += dt * 2.2f;

        _windTimer -= dt;
        if (_windTimer <= 0f)
        {
            _windTimer = _isBlizzardMode
                ? Math.Max(0.8f, _windChangeInterval * 0.4f)
                : _windChangeInterval * (0.75f + (float)_rng.NextDouble() * 0.5f);

            float baseTarget = ((float)_rng.NextDouble() - 0.5f) * 65f;
            if (_isBlizzardMode)
            {
                baseTarget = 165f + (float)_rng.NextDouble() * 95f;
            }
            _targetWind = baseTarget;
        }

        float effectiveMultiplier = _isBlizzardMode ? Math.Max(1.8f, _windMultiplier * 1.9f) : _windMultiplier;
        float gust = _isBlizzardMode ? MathF.Sin(_blizzardGustPhase) * 55f : 0f;
        _globalWind += ((_targetWind * effectiveMultiplier + gust) - _globalWind) * dt * 1.2f;

        NativeMethods.GetCursorPos(out NativeMethods.POINT pt);
        float mouseX = pt.X - _originX;
        float mouseY = pt.Y - _originY;

        if (_resetMouseDelta)
        {
            _prevMouseX = mouseX;
            _prevMouseY = mouseY;
            _resetMouseDelta = false;
        }

        float moveDx = mouseX - _prevMouseX;
        float moveDy = mouseY - _prevMouseY;
        float moveDist = MathF.Sqrt(moveDx * moveDx + moveDy * moveDy);
        float mouseVx = moveDx / dt;
        float mouseVy = moveDy / dt;
        float mouseSpeed = moveDist / dt;

        if (moveDist > 1.5f)
        {
            _idleSeconds = 0f;
        }
        else
        {
            _idleSeconds += dt;
        }

        _prevMouseX = mouseX;
        _prevMouseY = mouseY;

        _tracker.SyncSurfacesForFrame(_surfacesSnapshot);

        UpdateDraggedObjects(dt, mouseX, mouseY, moveDist, mouseVx, mouseVy);
        SyncSnowBanksWithWindows(dt, mouseX, mouseY, mouseVx, mouseVy, mouseSpeed);
        BuildLandingCache();
        UpdateSnowballs(dt);
        UpdateSnowmen(dt);
        UpdateAkBulletsAndShells(dt);
        UpdateScreenSplatters(dt);
        UpdateParticles(dt, mouseX, mouseY, mouseVx, mouseVy);
        UpdateSplashParticles(dt);
    }

    private void BuildLandingCache()
    {
        int count = _surfacesSnapshot.Count;
        if (_landingCache.Length < count)
        {
            Array.Resize(ref _landingCache, count + 16);
        }

        int writeIdx = 0;
        for (int i = 0; i < count; i++)
        {
            TrackedSurface surf = _surfacesSnapshot[i];
            if (!CanAccumulateOnSurface(in surf)) continue;

            if (_snowBanks.TryGetValue(surf.Handle, out SurfaceSnowBank? bank))
            {
                _landingCache[writeIdx++] = new LandingSurfaceEntry
                {
                    SnapshotIndex = i,
                    Left = surf.Left,
                    Right = surf.Right,
                    TopY = surf.TopY,
                    WinBuckets = GetWindowBucketCount(in surf, _bucketCount),
                    IsTaskbar = surf.IsTaskbar,
                    Bank = bank
                };
            }
        }
        _landingCacheCount = writeIdx;
    }

    private int FindSurfaceIndexByHandle(IntPtr handle)
    {
        for (int i = 0; i < _surfacesSnapshot.Count; i++)
        {
            if (_surfacesSnapshot[i].Handle == handle)
                return i;
        }
        return -1;
    }

    private bool IsWindowStillAliveAndHidden(IntPtr hwnd)
    {
        return _tracker.IsWindowMinimizingOrHidden(hwnd);
    }

    private void UpdateParticles(float dt, float mouseX, float mouseY, float mouseVx, float mouseVy)
    {
        float cursorRadius = 65f * _cursorScatterPower;
        float cursorRadiusSq = cursorRadius * cursorRadius;
        int count = _activeParticles;
        float speedFactor = _isBlizzardMode ? _speedMultiplier * 1.45f : _speedMultiplier;

        float particleDamping = Math.Max(0f, 1f - 2.1f * dt);
        float dtScale = Math.Min(1f, dt * 60f);
        float clampedMouseVx = Math.Clamp(mouseVx, -1600f, 1600f);
        float clampedMouseVy = Math.Clamp(mouseVy, -1600f, 1600f);

        for (int i = 0; i < count; i++)
        {
            ref Particle p = ref _particles[i];
            p.Phase += p.SwingFrequency * dt;

            p.Vx *= particleDamping;
            float targetVy = (38f + p.Radius * 16f) * speedFactor;
            p.Vy += (targetVy - p.Vy) * dt * 2.5f;

            if (_enableCursorScatter && _activeSnowball == null && _activeSnowman == null)
            {
                float dx = p.X - mouseX;
                float dy = p.Y - mouseY;
                float distSq = dx * dx + dy * dy;
                if (distSq < cursorRadiusSq && distSq > 1f)
                {
                    float dist = MathF.Sqrt(distSq);
                    float factor = (1f - dist / cursorRadius) * _cursorScatterPower;
                    p.Vx += (dx / dist) * 180f * factor * dt + clampedMouseVx * 0.25f * factor * dtScale;
                    p.Vy += (dy / dist) * 140f * factor * dt + clampedMouseVy * 0.20f * factor * dtScale;
                }
            }

            float sway = MathF.Sin(p.Phase) * p.SwingAmplitude * _swayMultiplier;
            float prevY = p.Y;

            p.X += (_globalWind + sway + p.Vx) * dt;
            p.Y += p.Vy * dt;

            while (p.X < 0f) p.X += _width;
            while (p.X >= _width) p.X -= _width;

            if (p.Vy > 0f && TryLandParticleOnSurface(ref p, prevY))
            {
                ResetParticle(ref p, randomY: false);
                continue;
            }

            if (p.Y > _height + 15f)
            {
                ResetParticle(ref p, randomY: false);
            }
        }
    }

    private void UpdateSplashParticles(float dt)
    {
        float gravity = BaseGravity * _objectGravityMultiplier;
        float splashDamping = Math.Max(0f, 1f - 1.05f * dt);

        for (int i = 0; i < MaxSplashParticles; i++)
        {
            ref SplashParticle sp = ref _splashParticles[i];
            if (!sp.Active) continue;

            sp.Life -= dt;
            if (sp.Life <= 0f || sp.Y > _height + 15f)
            {
                sp.Active = false;
                continue;
            }

            sp.Vy += gravity * 0.42f * dt;
            sp.Vx *= splashDamping;
            sp.X += (sp.Vx + _globalWind * 0.4f) * dt;
            sp.Y += sp.Vy * dt;
        }
    }

    private void SyncSnowBanksWithWindows(float dt, float mouseX, float mouseY, float mouseVx, float mouseVy, float mouseSpeed)
    {
        foreach (var bank in _snowBanks.Values)
        {
            bank.SeenInCurrentFrame = false;
        }

        bool isLeftMouseButtonHeld = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;
        float dtScale = Math.Min(1f, dt * 60f);

        for (int i = 0; i < _surfacesSnapshot.Count; i++)
        {
            TrackedSurface surf = _surfacesSnapshot[i];
            if (!CanAccumulateOnSurface(in surf))
            {
                if (_snowBanks.TryGetValue(surf.Handle, out SurfaceSnowBank? maxBank) && maxBank.HasAnySnow)
                {
                    if (surf.IsMaximizedOrTopDocked)
                    {
                        ScatterBankIntoParticles(maxBank);
                    }
                    else
                    {
                        maxBank.SeenInCurrentFrame = true;
                    }
                }
                continue;
            }

            if (!_snowBanks.TryGetValue(surf.Handle, out SurfaceSnowBank? bank))
            {
                bank = new SurfaceSnowBank(_bucketCount)
                {
                    Handle = surf.Handle,
                    LastLeft = surf.Left,
                    LastRight = surf.Right,
                    LastTopY = surf.TopY,
                    LastBottomY = surf.BottomY,
                    IsTaskbar = surf.IsTaskbar,
                    SeenInCurrentFrame = true
                };
                _snowBanks[surf.Handle] = bank;
            }
            else
            {
                bank.SeenInCurrentFrame = true;

                int prevWidth = bank.LastRight - bank.LastLeft;
                int currWidth = surf.Right - surf.Left;

                if (Math.Abs(currWidth - prevWidth) > 45)
                {
                    ScatterBankIntoParticles(bank);
                }
                else
                {
                    int deltaX = surf.Left - bank.LastLeft;
                    int deltaY = surf.TopY - bank.LastTopY;
                    float moveStep = MathF.Sqrt(deltaX * deltaX + deltaY * deltaY);

                    if (moveStep > 0.5f && bank.HasAnySnow)
                    {
                        ApplyWindowMotionErosion(in surf, bank, deltaX, deltaY, moveStep);
                    }

                    if (_enableWindowShakeShed)
                    {
                        UpdateWindowShake(in surf, bank, dt, deltaX, deltaY);
                    }
                }

                bank.LastLeft = surf.Left;
                bank.LastRight = surf.Right;
                bank.LastTopY = surf.TopY;
                bank.LastBottomY = surf.BottomY;
            }

            if (!bank.HasAnySnow) continue;

            int winBuckets = GetWindowBucketCount(in surf, _bucketCount);

            if (!isLeftMouseButtonHeld && _enableCursorScatter && _activeSnowball == null && _activeSnowman == null &&
                mouseSpeed > (200f / _cursorScatterPower) && Math.Abs(mouseY - surf.TopY) < 42f * _cursorScatterPower &&
                mouseX >= surf.Left && mouseX <= surf.Right)
            {
                int centerLocalB = GetLocalBucketIndex(mouseX, surf.Left, winBuckets);
                int radiusBuckets = Math.Max(2, (int)(4 * _cursorScatterPower));
                float removeFrac = 1f - MathF.Exp(-dt * 28f * _cursorScatterPower);

                for (int b = centerLocalB - radiusBuckets; b <= centerLocalB + radiusBuckets; b++)
                {
                    if (b < 0 || b >= winBuckets) continue;

                    if (!surf.IsTaskbar &&
                        IsTopEdgeCovered(surf.Left + b * BucketSize, surf.TopY, i))
                    {
                        continue;
                    }

                    float h = bank.Heights[b];
                    if (h > 1.0f)
                    {
                        float removed = h * removeFrac;
                        bank.Heights[b] -= removed;
                        bank.IsDirty = true;

                        if (_rng.NextDouble() <= dtScale)
                        {
                            SpawnSplashParticle(
                                surf.Left + b * BucketSize + (float)_rng.NextDouble() * BucketSize,
                                surf.TopY + SurfaceContactOffset - h * 0.5f,
                                Math.Clamp(mouseVx * 0.32f * _cursorScatterPower, -280f, 280f),
                                -55f - (float)_rng.NextDouble() * 80f);
                        }
                    }
                }
            }

            if (bank.IsDirty)
            {
                SimulateSnowAvalancheAndEdges(in surf, bank, winBuckets);
            }
        }

        _cleanupKeys.Clear();
        foreach (var kvp in _snowBanks)
        {
            if (!kvp.Value.SeenInCurrentFrame)
            {
                if (_keepSnowOnHiddenWindows && NativeMethods.IsWindow(kvp.Key) && !NativeMethods.IsZoomed(kvp.Key))
                {
                    continue;
                }

                ScatterBankIntoParticles(kvp.Value);
                _cleanupKeys.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _cleanupKeys.Count; i++)
        {
            _snowBanks.Remove(_cleanupKeys[i]);
        }
    }

    private void ApplyWindowMotionErosion(in TrackedSurface surf, SurfaceSnowBank bank, int deltaX, int deltaY, float moveStep)
    {
        int winBuckets = GetWindowBucketCount(in surf, _bucketCount);
        if (winBuckets <= 3) return;

        if (Math.Abs(deltaX) >= 2)
        {
            float shiftFactor = Math.Clamp(Math.Abs(deltaX) * 0.015f, 0.02f, 0.22f);
            if (deltaX > 0)
            {
                for (int b = 1; b < winBuckets - 1; b++)
                {
                    float transfer = bank.Heights[b] * shiftFactor;
                    bank.Heights[b] -= transfer;
                    bank.Heights[b - 1] = Math.Min(_maxSnowHeight, bank.Heights[b - 1] + transfer);
                }
            }
            else
            {
                for (int b = winBuckets - 2; b >= 1; b--)
                {
                    float transfer = bank.Heights[b] * shiftFactor;
                    bank.Heights[b] -= transfer;
                    bank.Heights[b + 1] = Math.Min(_maxSnowHeight, bank.Heights[b + 1] + transfer);
                }
            }
            bank.IsDirty = true;
        }

        if (moveStep > 18f)
        {
            float shedRatio = Math.Clamp((moveStep - 18f) * 0.0008f, 0.0f, 0.015f);
            for (int b = 1; b < winBuckets - 1; b++)
            {
                float h = bank.Heights[b];
                if (h > 4.0f)
                {
                    bank.Heights[b] -= h * shedRatio;
                    bank.IsDirty = true;

                    if ((b & 7) == 0 && _rng.NextDouble() < 0.25 &&
                        !IsSpotHidden(in surf, surf.Left + b * BucketSize, surf.TopY + SurfaceContactOffset - h * 0.7f))
                    {
                        SpawnSplashParticle(
                            surf.Left + b * BucketSize,
                            surf.TopY + SurfaceContactOffset - h * 0.7f,
                            -deltaX * 2.2f + ((float)_rng.NextDouble() - 0.5f) * 45f,
                            -Math.Abs(deltaY) * 1.2f - 15f - (float)_rng.NextDouble() * 35f);
                    }
                }
            }
        }
    }

    private void SimulateSnowAvalancheAndEdges(in TrackedSurface surf, SurfaceSnowBank bank, int winBuckets)
    {
        const float maxSlopeDiff = 4.2f;
        bool stillDirty = false;

        for (int b = 0; b < winBuckets - 1; b++)
        {
            float diff = bank.Heights[b] - bank.Heights[b + 1];
            if (Math.Abs(diff) > maxSlopeDiff)
            {
                float transfer = (Math.Abs(diff) - maxSlopeDiff) * 0.38f;
                if (diff > 0f)
                {
                    bank.Heights[b] -= transfer;
                    bank.Heights[b + 1] += transfer;
                }
                else
                {
                    bank.Heights[b] += transfer;
                    bank.Heights[b + 1] -= transfer;
                }
                stillDirty = true;
            }
        }

        if (!surf.IsTaskbar)
        {
            if (bank.Heights[0] > 3.2f)
            {
                float spill = bank.Heights[0] - 2.0f;
                bank.Heights[0] = 2.0f;
                stillDirty = true;
                if (spill > 0.9f && !IsSpotHidden(in surf, surf.Left - 2f, surf.TopY + SurfaceContactOffset))
                {
                    SpawnSplashParticle(
                        surf.Left - 2f,
                        surf.TopY + SurfaceContactOffset,
                        -18f - (float)_rng.NextDouble() * 35f,
                        15f + (float)_rng.NextDouble() * 35f);
                }
            }

            int lastIdx = winBuckets - 1;
            if (bank.Heights[lastIdx] > 3.2f)
            {
                float spill = bank.Heights[lastIdx] - 2.0f;
                bank.Heights[lastIdx] = 2.0f;
                stillDirty = true;
                if (spill > 0.9f && !IsSpotHidden(in surf, surf.Right + 2f, surf.TopY + SurfaceContactOffset))
                {
                    SpawnSplashParticle(
                        surf.Right + 2f,
                        surf.TopY + SurfaceContactOffset,
                        18f + (float)_rng.NextDouble() * 35f,
                        15f + (float)_rng.NextDouble() * 35f);
                }
            }
        }

        bool hasAny = false;
        for (int b = 1; b < winBuckets - 1; b++)
        {
            float currentH = bank.Heights[b];
            if (currentH <= 0.05f)
            {
                bank.Heights[b] = 0f;
                continue;
            }

            float avg = (bank.Heights[b - 1] + currentH * 2f + bank.Heights[b + 1]) * 0.25f;
            float newH = Math.Min(_maxSnowHeight, currentH * 0.82f + avg * 0.18f);
            bank.Heights[b] = newH;
            if (newH > 0.35f) hasAny = true;
        }

        if (winBuckets > 0) bank.Heights[0] = Math.Min(_maxSnowHeight, bank.Heights[0]);
        if (winBuckets > 1) bank.Heights[winBuckets - 1] = Math.Min(_maxSnowHeight, bank.Heights[winBuckets - 1]);

        bank.HasAnySnow = hasAny || bank.Heights[0] > 0.35f || (winBuckets > 1 && bank.Heights[winBuckets - 1] > 0.35f);
        bank.IsDirty = stillDirty;
    }

    private void UpdateWindowShake(in TrackedSurface surf, SurfaceSnowBank bank, float dt, int deltaX, int deltaY)
    {
        if (dt < 0.004f) return;

        float rawVx = deltaX / dt;
        float rawVy = deltaY / dt;

        float prevVx = bank.SmoothVelX;
        float prevVy = bank.SmoothVelY;

        bank.SmoothVelX = prevVx * 0.45f + rawVx * 0.55f;
        bank.SmoothVelY = prevVy * 0.45f + rawVy * 0.55f;

        float ax = (bank.SmoothVelX - prevVx) / dt;
        float ay = (bank.SmoothVelY - prevVy) / dt;
        float accel = MathF.Sqrt(ax * ax + ay * ay);

        float threshold = ShakeBaseThreshold * _windowShakeThreshold;

        bank.ShakeEnergy *= MathF.Exp(-dt / ShakeEnergyDecaySeconds);
        if (accel > ShakeAccelFloor)
        {
            float gain = (accel - ShakeAccelFloor) * dt;
            bank.ShakeEnergy = Math.Min(bank.ShakeEnergy + Math.Min(gain, threshold * 3f), threshold * 6f);
        }

        if (bank.ShakeCooldown > 0f)
        {
            bank.ShakeCooldown -= dt;
        }

        if (bank.ShakeEnergy <= threshold) return;

        float energy = bank.ShakeEnergy;
        float excess = energy - threshold;

        if (bank.ShakeCooldown <= 0f && energy > threshold * 1.6f)
        {
            if (DislodgeObjectsFromWindow(surf.Handle, bank.SmoothVelX, energy > threshold * 2.4f))
            {
                bank.ShakeCooldown = 0.35f;
            }
        }

        bank.ShakeEnergy -= excess * 0.45f;

        if (!bank.HasAnySnow) return;

        float shedFrac = Math.Clamp(excess / (threshold * 2.5f), 0.04f, 0.6f);
        int winBuckets = GetWindowBucketCount(in surf, _bucketCount);

        float carryVx = Math.Clamp(bank.SmoothVelX * 0.55f, -380f, 380f);
        float carryVy = Math.Clamp(bank.SmoothVelY * 0.30f, -260f, 260f);
        float jolt = Math.Clamp(accel * 0.004f, 0f, 140f);

        int spawned = 0;
        for (int b = 0; b < winBuckets; b++)
        {
            float h = bank.Heights[b];
            float loose = h - ShakeStickyLayer;
            if (loose <= 0.2f) continue;

            bool nearEdge = b < 5 || b >= winBuckets - 5;
            float weight = (nearEdge ? 1.45f : 1.0f) * (0.55f + 0.45f * (float)_rng.NextDouble());
            float removed = Math.Min(loose, loose * shedFrac * weight);
            if (removed <= 0.05f) continue;

            bank.Heights[b] -= removed;

            if (spawned < 45 && removed > 0.6f && _rng.NextDouble() < 0.75 &&
                !IsSpotHidden(in surf, surf.Left + b * BucketSize, surf.TopY + SurfaceContactOffset - h * 0.6f))
            {
                spawned++;
                SpawnSplashParticle(
                    surf.Left + b * BucketSize + (float)_rng.NextDouble() * BucketSize,
                    surf.TopY + SurfaceContactOffset - h * 0.6f,
                    carryVx + ((float)_rng.NextDouble() - 0.5f) * 140f,
                    carryVy - 30f - jolt * (float)_rng.NextDouble() - (float)_rng.NextDouble() * 60f);
            }
        }

        bank.IsDirty = true;
    }

    private bool DislodgeObjectsFromWindow(IntPtr windowHandle, float windowVelX, bool includeSnowmen)
    {
        bool any = false;
        float carry = Math.Clamp(windowVelX * 0.35f, -260f, 260f);

        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball sb = _snowballs[i];
            if (sb.IsGrounded && sb.GroundedWindowHandle == windowHandle && !ReferenceEquals(sb, _activeSnowball))
            {
                sb.IsGrounded = false;
                sb.GroundedWindowHandle = IntPtr.Zero;
                sb.Vx = carry + ((float)_rng.NextDouble() - 0.5f) * 220f;
                sb.Vy = -150f - (float)_rng.NextDouble() * 120f;
                any = true;
            }
        }

        if (includeSnowmen)
        {
            for (int i = 0; i < _snowmen.Count; i++)
            {
                Snowman sm = _snowmen[i];
                if (sm.IsGrounded && sm.GroundedWindowHandle == windowHandle && !ReferenceEquals(sm, _activeSnowman))
                {
                    sm.IsGrounded = false;
                    sm.GroundedWindowHandle = IntPtr.Zero;
                    sm.Vx = carry * 0.8f + ((float)_rng.NextDouble() - 0.5f) * 160f;
                    sm.Vy = -190f;
                    any = true;
                }
            }
        }

        return any;
    }

    private void ScatterBankIntoParticles(SurfaceSnowBank bank)
    {
        if (!bank.HasAnySnow) return;

        int winBuckets = Math.Clamp(((bank.LastRight - bank.LastLeft) / BucketSize) + 1, 3, _bucketCount - 1);
        for (int b = 0; b < winBuckets; b++)
        {
            float h = bank.Heights[b];
            if (h > 2.0f && (b & 1) == 0)
            {
                float screenX = bank.LastLeft + b * BucketSize;
                float spawnY = bank.LastTopY + SurfaceContactOffset - h * 0.5f;

                int ownIdx = FindSurfaceIndexByHandle(bank.Handle);
                if (IsPointHiddenBehindHigherWindow(screenX, spawnY, ownIdx >= 0 ? ownIdx : _surfacesSnapshot.Count))
                    continue;

                SpawnSplashParticle(
                    screenX + (float)_rng.NextDouble() * BucketSize,
                    spawnY,
                    0f,
                    15f + (float)_rng.NextDouble() * 40f);
            }
        }
        bank.ClearHeights();
    }

    private bool TryLandParticleOnSurface(ref Particle p, float prevY)
    {
        int px = (int)p.X;

        if (IsPointInsideExcludedUi(p.X, p.Y))
            return false;

        for (int i = 0; i < _landingCacheCount; i++)
        {
            ref LandingSurfaceEntry entry = ref _landingCache[i];

            if (px < entry.Left || px > entry.Right)
                continue;

            int localB = GetLocalBucketIndex(p.X, entry.Left, entry.WinBuckets);

            SurfaceSnowBank bank = entry.Bank;
            float driftHeight = bank.Heights[localB];
            float baseContactY = entry.TopY + SurfaceContactOffset;
            float surfaceLineY = baseContactY - driftHeight;

            if (prevY <= surfaceLineY + 7f && p.Y >= surfaceLineY - 2f)
            {
                if (!entry.IsTaskbar && _enableWindowOcclusion && IsTopEdgeOccludedByHigherWindow(px, entry.TopY, entry.SnapshotIndex))
                    continue;

                if (!entry.IsTaskbar && (localB <= 1 || localB >= entry.WinBuckets - 2) && driftHeight > 3.5f)
                {
                    bool isLeftEdge = localB <= 1;
                    if (!IsTopEdgeCovered(px, entry.TopY, entry.SnapshotIndex))
                    {
                        SpawnSplashParticle(
                            isLeftEdge ? entry.Left - 2f : entry.Right + 2f,
                            entry.TopY + SurfaceContactOffset,
                            isLeftEdge ? (-22f - (float)_rng.NextDouble() * 35f) : (22f + (float)_rng.NextDouble() * 35f),
                            20f + (float)_rng.NextDouble() * 40f);
                    }
                    if (_enableWindowOcclusion || entry.IsTaskbar)
                        return true;
                    continue;
                }

                float add = p.Radius * 0.72f * _accumulationRateMultiplier;
                if (driftHeight < _maxSnowHeight)
                {
                    bank.Heights[localB] = Math.Min(_maxSnowHeight, bank.Heights[localB] + add);
                    if (localB > 0)
                        bank.Heights[localB - 1] = Math.Min(_maxSnowHeight, bank.Heights[localB - 1] + add * 0.50f);
                    if (localB < entry.WinBuckets - 1)
                        bank.Heights[localB + 1] = Math.Min(_maxSnowHeight, bank.Heights[localB + 1] + add * 0.50f);

                    bank.HasAnySnow = true;
                    bank.IsDirty = true;
                }
                else
                {
                    int spillIdx = -1;
                    float leftH = localB > 0 ? bank.Heights[localB - 1] : float.MaxValue;
                    float rightH = localB < entry.WinBuckets - 1 ? bank.Heights[localB + 1] : float.MaxValue;
                    if (leftH <= rightH && leftH < _maxSnowHeight) spillIdx = localB - 1;
                    else if (rightH < _maxSnowHeight) spillIdx = localB + 1;

                    if (spillIdx >= 0)
                    {
                        bank.Heights[spillIdx] = Math.Min(_maxSnowHeight, bank.Heights[spillIdx] + add * 0.45f);
                        bank.HasAnySnow = true;
                        bank.IsDirty = true;
                    }
                }

                if (!_enableWindowOcclusion && !entry.IsTaskbar)
                {
                    continue;
                }

                return true;
            }
        }

        return false;
    }

    private bool IsTopEdgeOccludedByHigherWindow(int x, int surfaceTopY, int currentSurfaceIndex)
    {
        if (!_enableWindowOcclusion)
            return false;

        return IsTopEdgeCovered(x, surfaceTopY, currentSurfaceIndex);
    }

    private bool IsTopEdgeCovered(int x, int surfaceTopY, int currentSurfaceIndex)
    {
        int snowTopLimit = (int)_maxSnowHeight + 12;

        for (int j = 0; j < currentSurfaceIndex; j++)
        {
            TrackedSurface higher = _surfacesSnapshot[j];
            if (higher.IsMaximizedOrTopDocked) return true;

            if (x >= higher.Left - 2 && x <= higher.Right + 2 &&
                surfaceTopY >= higher.TopY - 2 && (surfaceTopY - snowTopLimit) <= higher.BottomY)
            {
                return true;
            }
        }

        for (int j = currentSurfaceIndex + 1; j < _surfacesSnapshot.Count; j++)
        {
            TrackedSurface other = _surfacesSnapshot[j];
            if (other.IsTaskbar) continue;
            if (other.BottomY > surfaceTopY + 2) continue;

            if (x >= other.Left - 2 && x <= other.Right + 2 && (surfaceTopY - snowTopLimit) <= other.BottomY)
            {
                return true;
            }
        }
        return false;
    }

    private void SyncGroundedObjectsToLatestSurfaces()
    {
        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball sb = _snowballs[i];
            if (!sb.IsGrounded || sb.GroundedWindowHandle == IntPtr.Zero || ReferenceEquals(sb, _activeSnowball))
                continue;

            int surfIdx = FindSurfaceIndexByHandle(sb.GroundedWindowHandle);
            if (surfIdx >= 0)
            {
                sb.IsHiddenWithWindow = false;
                TrackedSurface surf = _surfacesSnapshot[surfIdx];
                sb.X = surf.Left + sb.OffsetFromWindowLeft;
                sb.Y = surf.TopY + SurfaceContactOffset - sb.Radius;
            }
            else if (_keepSnowOnHiddenWindows && IsWindowStillAliveAndHidden(sb.GroundedWindowHandle))
            {
                sb.IsHiddenWithWindow = true;
            }
        }

        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman sm = _snowmen[i];
            if (!sm.IsGrounded || sm.GroundedWindowHandle == IntPtr.Zero || ReferenceEquals(sm, _activeSnowman))
                continue;

            int surfIdx = FindSurfaceIndexByHandle(sm.GroundedWindowHandle);
            if (surfIdx >= 0)
            {
                sm.IsHiddenWithWindow = false;
                TrackedSurface surf = _surfacesSnapshot[surfIdx];
                sm.X = surf.Left + sm.OffsetFromWindowLeft;
                sm.BottomY = surf.TopY + SurfaceContactOffset;
            }
            else if (_keepSnowOnHiddenWindows && IsWindowStillAliveAndHidden(sm.GroundedWindowHandle))
            {
                sm.IsHiddenWithWindow = true;
            }
        }
    }

    public void Dispose()
    {
        for (int c = 0; c < ColorVariantCount; c++)
        {
            for (int s = 0; s < SpriteCount; s++)
            {
                _bakedBitmaps[c, s]?.Dispose();
            }
        }
        _snowdriftPaint.Shader = null;
        _bankTextureShader?.Dispose();
        _bankTextureBitmap?.Dispose();
        _snowdriftPaint.Dispose();
        _ballShadowPaint.Dispose();
        _activeHighlightPaint.Dispose();
        _detailPaint.Dispose();
        _branchPaint.Dispose();
        _carrotPaint.Dispose();
        _hatPaint.Dispose();
        _scarfPaint.Dispose();
        _splatterShadowPaint.Dispose();
        _splatterBasePaint.Dispose();
        _splatterCorePaint.Dispose();
        _akMetalPaint.Dispose();
        _akWoodPaint.Dispose();
        _akFlashOuterPaint.Dispose();
        _akFlashInnerPaint.Dispose();
        _akTracerPaint.Dispose();
        _akShellPaint.Dispose();
        _reusablePath.Dispose();
        _occluderPath.Dispose();
    }
}
