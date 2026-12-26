namespace Frosty;

public enum SnowColorTheme
{
    ClassicWhite = 0,
    CyberpunkNeon = 1,
    RoyalGold = 2,
    FestiveConfetti = 3
}

public enum ParticleStyle
{
    Snow = 0,
    AutumnLeaves = 1,
    SakuraPetals = 2,
    Embers = 3
}

public struct Particle
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float BaseRadius;
    public float Radius;
    public float Phase;
    public float SwingAmplitude;
    public float SwingFrequency;
    public byte SpriteIndex;
    public byte ColorIndex;
}

public struct SplashParticle
{
    public bool Active;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Life;
    public float MaxLife;
    public byte SpriteIndex;
    public byte ColorIndex;
}

public struct AkBullet
{
    public bool Active;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Life;
    public Snowman? Owner;
}

public struct ShellCasing
{
    public bool Active;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Angle;
    public float AngularVel;
    public float Life;
}

public sealed class Snowball
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Radius;
    public bool IsGrounded;
    public bool IsHiddenWithWindow;
    public bool IsSnowmanProjectile;
    public Snowman? OwnerSnowman;
    public IntPtr GroundedWindowHandle;
    public float OffsetFromWindowLeft;
}

public sealed class Snowman
{
    public float X;
    public float BottomY;
    public float Vx;
    public float Vy;
    public float TiltAngle;
    public float TiltVelocity;
    public bool IsGrounded;
    public bool IsHiddenWithWindow;
    public IntPtr GroundedWindowHandle;
    public float OffsetFromWindowLeft;
    public bool IsDressed = true;
    public byte ScarfColorIndex;
    public sbyte FacingDir = 1;
    public float ThrowCooldown = 3.5f;
    public bool HasAk47;
    public int AkBurstShotsLeft;
    public float AkShotTimer;
    public float AkMuzzleFlashTimer;
    public float AkAimAngle;
    public float AkRecoilOffset;
    public readonly List<float> Radii = new(3);

    public float TotalHeight
    {
        get
        {
            float h = 0f;
            for (int i = 0; i < Radii.Count; i++)
            {
                h += i == 0 ? Radii[i] * 2f : Radii[i] * 1.65f;
            }
            return h;
        }
    }

    public float MaxRadius => Radii.Count > 0 ? Radii[0] : 15f;
}

public struct SplatterBlob
{
    public float OffsetX;
    public float OffsetY;
    public float Radius;
    public float DripFactor;
}

public sealed class ScreenSplatter
{
    public float X;
    public float Y;
    public float BaseRadius;
    public float Life;
    public float MaxLife;
    public float SlideDistance;
    public float SlideSpeed;
    public readonly SplatterBlob[] Lumps;
    public readonly SplatterBlob[] Droplets;

    public ScreenSplatter(int lumpCount, int dropletCount)
    {
        Lumps = new SplatterBlob[lumpCount];
        Droplets = new SplatterBlob[dropletCount];
    }
}

public sealed class SurfaceSnowBank
{
    public IntPtr Handle;
    public int LastLeft;
    public int LastRight;
    public int LastTopY;
    public int LastBottomY;
    public int LastMoveSignX;
    public float ShakeEnergy;
    public float SmoothVelX;
    public float SmoothVelY;
    public float ShakeCooldown;
    public bool IsTaskbar;
    public bool SeenInCurrentFrame;
    public bool IsDirty;
    public bool HasAnySnow;
    public float[] Heights;

    public SurfaceSnowBank(int bucketCount)
    {
        Heights = new float[bucketCount];
    }

    public void EnsureCapacity(int bucketCount)
    {
        if (Heights.Length < bucketCount)
        {
            Array.Resize(ref Heights, bucketCount);
        }
    }

    public void ClearHeights()
    {
        Array.Clear(Heights, 0, Heights.Length);
        IsDirty = false;
        HasAnySnow = false;
    }
}
