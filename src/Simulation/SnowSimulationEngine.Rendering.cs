using SkiaSharp;

namespace Frosty;

public sealed partial class SnowSimulationEngine
{
    private void RebuildBakedBitmaps()
    {
        for (int colIdx = 0; colIdx < ColorVariantCount; colIdx++)
        {
            SKColor baseColor = _particleStyle switch
            {
                ParticleStyle.AutumnLeaves => AutumnPalette[colIdx % AutumnPalette.Length],
                ParticleStyle.SakuraPetals => SakuraPalette[colIdx % SakuraPalette.Length],
                ParticleStyle.Embers => EmberPalette[colIdx % EmberPalette.Length],
                _ => _colorTheme switch
                {
                    SnowColorTheme.CyberpunkNeon => NeonPalette[colIdx % NeonPalette.Length],
                    SnowColorTheme.RoyalGold => GoldPalette[colIdx % GoldPalette.Length],
                    SnowColorTheme.FestiveConfetti => ConfettiPalette[colIdx % ConfettiPalette.Length],
                    _ => new SKColor(255, 255, 255)
                }
            };

            byte alphaFactor = (byte)(185 + (colIdx % 4) * 20);

            for (int sIdx = 0; sIdx < SpriteCount; sIdx++)
            {
                _bakedBitmaps[colIdx, sIdx]?.Dispose();

                int sz = SpriteSizes[sIdx];
                float center = sz * 0.5f;
                float radius = center - 0.8f;

                var bmp = new SKBitmap(sz, sz, SKColorType.Bgra8888, SKAlphaType.Premul);
                using var canvas = new SKCanvas(bmp);
                canvas.Clear(SKColors.Transparent);

                if (_particleStyle == ParticleStyle.AutumnLeaves)
                {
                    DrawMapleLeaf(canvas, center, center, radius * 0.96f, (colIdx * 43 + sIdx * 29) % 360, baseColor);
                }
                else if (_particleStyle == ParticleStyle.SakuraPetals)
                {
                    DrawSakuraPetal(canvas, center, center, radius * 0.94f, (colIdx * 47 + sIdx * 31) % 360, baseColor);
                }
                else if (_particleStyle == ParticleStyle.Embers)
                {
                    DrawEmberSpark(canvas, center, center, radius * 0.95f, (colIdx * 37 + sIdx * 19) % 360, baseColor);
                }
                else
                {
                    using var shader = SKShader.CreateRadialGradient(
                        new SKPoint(center, center),
                        radius,
                        new[]
                        {
                            baseColor.WithAlpha(alphaFactor),
                            baseColor.WithAlpha((byte)(alphaFactor * 0.92f)),
                            baseColor.WithAlpha((byte)(alphaFactor * 0.55f)),
                            baseColor.WithAlpha((byte)(alphaFactor * 0.18f)),
                            baseColor.WithAlpha(0)
                        },
                        new[] { 0.0f, 0.32f, 0.62f, 0.85f, 1.0f },
                        SKShaderTileMode.Clamp);

                    using var paint = new SKPaint { IsAntialias = true, Shader = shader };
                    canvas.DrawCircle(center, center, radius, paint);
                }

                canvas.Flush();
                bmp.SetImmutable();
                _bakedBitmaps[colIdx, sIdx] = bmp;
            }
        }

        RebuildBankTexture();
    }

    private void RebuildBankTexture()
    {
        _snowdriftPaint.Shader = null;
        _bankTextureShader?.Dispose();
        _bankTextureShader = null;
        _bankTextureBitmap?.Dispose();
        _bankTextureBitmap = null;

        if (_particleStyle == ParticleStyle.Snow)
        {
            _snowdriftPaint.Color = _colorTheme switch
            {
                SnowColorTheme.CyberpunkNeon => new SKColor(220, 248, 255, 245),
                SnowColorTheme.RoyalGold => new SKColor(255, 248, 220, 245),
                _ => new SKColor(246, 250, 255, 248)
            };
            return;
        }

        const int tile = 128;
        var bmp = new SKBitmap(tile, tile, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bmp))
        {
            var rng = new Random(4242);

            if (_particleStyle == ParticleStyle.AutumnLeaves)
            {
                canvas.Clear(new SKColor(115, 48, 16, 250));
                for (int i = 0; i < 110; i++)
                {
                    float x = (float)(rng.NextDouble() * tile);
                    float y = (float)(rng.NextDouble() * tile);
                    float r = 7.5f + (float)(rng.NextDouble() * 7.5);
                    float ang = (float)(rng.NextDouble() * 360.0);
                    SKColor col = AutumnPalette[i % AutumnPalette.Length];

                    for (int ox = -tile; ox <= tile; ox += tile)
                    {
                        for (int oy = -tile; oy <= tile; oy += tile)
                        {
                            float dx = x + ox;
                            float dy = y + oy;
                            if (dx < -r * 2 || dx > tile + r * 2 || dy < -r * 2 || dy > tile + r * 2) continue;
                            DrawMapleLeaf(canvas, dx, dy, r, ang, col, withShadow: true);
                        }
                    }
                }
            }
            else if (_particleStyle == ParticleStyle.SakuraPetals)
            {
                canvas.Clear(new SKColor(242, 186, 206, 245));
                for (int i = 0; i < 120; i++)
                {
                    float x = (float)(rng.NextDouble() * tile);
                    float y = (float)(rng.NextDouble() * tile);
                    float r = 6.5f + (float)(rng.NextDouble() * 6.5);
                    float ang = (float)(rng.NextDouble() * 360.0);
                    SKColor col = SakuraPalette[i % SakuraPalette.Length];

                    for (int ox = -tile; ox <= tile; ox += tile)
                    {
                        for (int oy = -tile; oy <= tile; oy += tile)
                        {
                            float dx = x + ox;
                            float dy = y + oy;
                            if (dx < -r * 2 || dx > tile + r * 2 || dy < -r * 2 || dy > tile + r * 2) continue;
                            DrawSakuraPetal(canvas, dx, dy, r, ang, col, withShadow: true);
                        }
                    }
                }
            }
            else if (_particleStyle == ParticleStyle.Embers)
            {
                canvas.Clear(new SKColor(32, 24, 22, 246));
                using var ashPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
                for (int i = 0; i < 140; i++)
                {
                    float x = (float)(rng.NextDouble() * tile);
                    float y = (float)(rng.NextDouble() * tile);
                    float r = 3f + (float)(rng.NextDouble() * 6f);
                    byte v = (byte)(28 + rng.Next(36));
                    ashPaint.Color = new SKColor((byte)(v + 12), v, (byte)Math.Max(0, v - 4), 230);
                    canvas.DrawCircle(x, y, r, ashPaint);
                }
                for (int i = 0; i < 42; i++)
                {
                    float x = (float)(rng.NextDouble() * tile);
                    float y = (float)(rng.NextDouble() * tile);
                    float r = 3.5f + (float)(rng.NextDouble() * 4.5);
                    SKColor col = EmberPalette[i % EmberPalette.Length];
                    DrawEmberSpark(canvas, x, y, r, (float)(rng.NextDouble() * 360.0), col);
                }
            }

            canvas.Flush();
        }

        bmp.SetImmutable();
        _bankTextureBitmap = bmp;
        _bankTextureShader = SKShader.CreateBitmap(bmp, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
        _snowdriftPaint.Color = SKColors.White;
        _snowdriftPaint.Shader = _bankTextureShader;
    }

    private static void DrawMapleLeaf(SKCanvas canvas, float cx, float cy, float r, float angleDeg, SKColor color, bool withShadow = false)
    {
        canvas.Save();
        canvas.Translate(cx, cy);
        canvas.RotateDegrees(angleDeg);

        using var path = new SKPath();
        path.MoveTo(0f, -r);
        path.LineTo(r * 0.24f, -r * 0.36f);
        path.LineTo(r * 0.88f, -r * 0.32f);
        path.LineTo(r * 0.42f, r * 0.08f);
        path.LineTo(r * 0.66f, r * 0.56f);
        path.LineTo(r * 0.12f, r * 0.42f);
        path.LineTo(0f, r * 0.92f);
        path.LineTo(-r * 0.12f, r * 0.42f);
        path.LineTo(-r * 0.66f, r * 0.56f);
        path.LineTo(-r * 0.42f, r * 0.08f);
        path.LineTo(-r * 0.88f, -r * 0.32f);
        path.LineTo(-r * 0.24f, -r * 0.36f);
        path.Close();

        if (withShadow)
        {
            using var shadowPaint = new SKPaint { IsAntialias = true, Color = new SKColor(28, 12, 4, 110) };
            canvas.Save();
            canvas.Translate(1.2f, 1.4f);
            canvas.DrawPath(path, shadowPaint);
            canvas.Restore();
        }

        using var fillPaint = new SKPaint { IsAntialias = true, Color = color.WithAlpha(242), Style = SKPaintStyle.Fill };
        canvas.DrawPath(path, fillPaint);

        var edgeColor = new SKColor(
            (byte)(color.Red * 0.62f),
            (byte)(color.Green * 0.55f),
            (byte)(color.Blue * 0.50f),
            210);
        using var veinPaint = new SKPaint { IsAntialias = true, Color = edgeColor, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(0.8f, r * 0.09f) };
        canvas.DrawPath(path, veinPaint);
        canvas.DrawLine(0f, -r * 0.72f, 0f, r * 0.78f, veinPaint);

        canvas.Restore();
    }

    private static void DrawSakuraPetal(SKCanvas canvas, float cx, float cy, float r, float angleDeg, SKColor color, bool withShadow = false)
    {
        canvas.Save();
        canvas.Translate(cx, cy);
        canvas.RotateDegrees(angleDeg);

        using var path = new SKPath();
        path.MoveTo(0f, r * 0.85f);
        path.CubicTo(-r * 0.78f, r * 0.30f, -r * 0.72f, -r * 0.58f, -r * 0.24f, -r * 0.88f);
        path.LineTo(0f, -r * 0.56f);
        path.LineTo(r * 0.24f, -r * 0.88f);
        path.CubicTo(r * 0.72f, -r * 0.58f, r * 0.78f, r * 0.30f, 0f, r * 0.85f);
        path.Close();

        if (withShadow)
        {
            using var shadowPaint = new SKPaint { IsAntialias = true, Color = new SKColor(150, 70, 100, 75) };
            canvas.Save();
            canvas.Translate(1.0f, 1.2f);
            canvas.DrawPath(path, shadowPaint);
            canvas.Restore();
        }

        using var grad = SKShader.CreateLinearGradient(
            new SKPoint(0, -r),
            new SKPoint(0, r),
            new[] { color.WithAlpha(245), new SKColor(255, 245, 250, 235) },
            SKShaderTileMode.Clamp);
        using var fillPaint = new SKPaint { IsAntialias = true, Shader = grad };
        canvas.DrawPath(path, fillPaint);

        canvas.Restore();
    }

    private static void DrawEmberSpark(SKCanvas canvas, float cx, float cy, float r, float angleDeg, SKColor color)
    {
        canvas.Save();
        canvas.Translate(cx, cy);
        canvas.RotateDegrees(angleDeg);

        using var glowShader = SKShader.CreateRadialGradient(
            new SKPoint(0, 0),
            r,
            new[] { new SKColor(255, 250, 210, 255), color.WithAlpha(220), color.WithAlpha(70), color.WithAlpha(0) },
            new[] { 0.0f, 0.35f, 0.72f, 1.0f },
            SKShaderTileMode.Clamp);
        using var glowPaint = new SKPaint { IsAntialias = true, Shader = glowShader };
        canvas.DrawOval(0, 0, r * 0.95f, r * 0.58f, glowPaint);

        canvas.Restore();
    }

    private bool TryBuildOccluderClipPath(int surfaceIndex, SKRect targetBounds)
    {
        _occluderPath.Reset();
        bool anyOverlap = false;

        if (surfaceIndex < 0 || surfaceIndex >= _surfacesSnapshot.Count)
            return false;

        TrackedSurface target = _surfacesSnapshot[surfaceIndex];

        for (int j = 0; j < _surfacesSnapshot.Count; j++)
        {
            if (j == surfaceIndex) continue;

            TrackedSurface other = _surfacesSnapshot[j];
            if (other.IsTaskbar && (target.IsTaskbar || j > surfaceIndex)) continue;
            if (j > surfaceIndex && (target.IsTaskbar || other.BottomY > target.TopY + 2)) continue;

            var rect = new SKRect(other.Left - 2, other.TopY - 2, other.Right + 2, other.BottomY + 2);
            if (rect.IntersectsWith(targetBounds))
            {
                _occluderPath.AddRect(rect);
                anyOverlap = true;
            }
        }

        return anyOverlap;
    }

    public void Render(SKCanvas canvas, int canvasWidth, int canvasHeight)
    {
        _tracker.RefreshMovedWindowImmediate(_surfacesSnapshot);
        SyncGroundedObjectsToLatestSurfaces();

        IntPtr draggedHwnd = _tracker.ActivelyDraggedWindow;

        canvas.Clear(SKColors.Transparent);

        canvas.Save();
        if (_hasSettingsExclusion)
        {
            canvas.ClipRect(_settingsExclusionRect, SKClipOperation.Difference);
        }
        if (_hasTrayExclusion)
        {
            canvas.ClipRect(_trayExclusionRect, SKClipOperation.Difference);
        }
        if (_hasWelcomeExclusion)
        {
            canvas.ClipRect(_welcomeExclusionRect, SKClipOperation.Difference);
        }

        for (int i = _surfacesSnapshot.Count - 1; i >= 0; i--)
        {
            TrackedSurface surf = _surfacesSnapshot[i];
            if (draggedHwnd != IntPtr.Zero && surf.Handle == draggedHwnd) continue;
            if (!CanAccumulateOnSurface(in surf)) continue;
            if (!_snowBanks.TryGetValue(surf.Handle, out SurfaceSnowBank? bank) || !bank.HasAnySnow)
                continue;

            _reusablePath.Reset();
            if (AppendSmoothSnowBankToPath(_reusablePath, in surf, bank))
            {
                var bankBounds = new SKRect(surf.Left, surf.TopY - _maxSnowHeight * 1.25f - 8f, surf.Right, surf.TopY + 6f);
                if (TryBuildOccluderClipPath(i, bankBounds))
                {
                    canvas.Save();
                    canvas.ClipPath(_occluderPath, SKClipOperation.Difference);
                    canvas.DrawPath(_reusablePath, _snowdriftPaint);
                    canvas.Restore();
                }
                else
                {
                    canvas.DrawPath(_reusablePath, _snowdriftPaint);
                }
            }
        }

        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman sm = _snowmen[i];
            if (sm.IsHiddenWithWindow) continue;
            if (draggedHwnd != IntPtr.Zero && sm.IsGrounded && sm.GroundedWindowHandle == draggedHwnd) continue;

            int surfIdx = sm.IsGrounded ? FindSurfaceIndexByHandle(sm.GroundedWindowHandle) : -1;
            if (sm.IsGrounded && surfIdx < 0) continue;

            if (surfIdx >= 0)
            {
                float r = sm.MaxRadius * 2f;
                var smBounds = new SKRect(sm.X - r, sm.BottomY - sm.TotalHeight - 15f, sm.X + r, sm.BottomY + 5f);
                if (TryBuildOccluderClipPath(surfIdx, smBounds))
                {
                    canvas.Save();
                    canvas.ClipPath(_occluderPath, SKClipOperation.Difference);
                    DrawSnowman(canvas, sm);
                    canvas.Restore();
                }
                else
                {
                    DrawSnowman(canvas, sm);
                }
            }
            else
            {
                DrawSnowman(canvas, sm);
            }
        }

        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball sb = _snowballs[i];
            if (sb.IsHiddenWithWindow) continue;
            if (draggedHwnd != IntPtr.Zero && sb.IsGrounded && sb.GroundedWindowHandle == draggedHwnd) continue;

            int surfIdx = sb.IsGrounded ? FindSurfaceIndexByHandle(sb.GroundedWindowHandle) : -1;
            if (smOrBallHidden(sb.IsGrounded, surfIdx)) continue;

            if (surfIdx >= 0)
            {
                var sbBounds = new SKRect(sb.X - sb.Radius - 2f, sb.Y - sb.Radius - 2f, sb.X + sb.Radius + 2f, sb.Y + sb.Radius + 2f);
                if (TryBuildOccluderClipPath(surfIdx, sbBounds))
                {
                    canvas.Save();
                    canvas.ClipPath(_occluderPath, SKClipOperation.Difference);
                    DrawSingleSnowball(canvas, sb);
                    canvas.Restore();
                }
                else
                {
                    DrawSingleSnowball(canvas, sb);
                }
            }
            else
            {
                DrawSingleSnowball(canvas, sb);
            }
        }

        DrawAkBulletsAndShells(canvas);

        int count = _activeParticles;
        for (int i = 0; i < count; i++)
        {
            ref Particle p = ref _particles[i];
            float half = SpriteHalfSizes[p.SpriteIndex];
            canvas.DrawBitmap(_bakedBitmaps[p.ColorIndex, p.SpriteIndex], p.X - half, p.Y - half);
        }

        for (int i = 0; i < MaxSplashParticles; i++)
        {
            ref SplashParticle sp = ref _splashParticles[i];
            if (!sp.Active) continue;

            float half = SpriteHalfSizes[sp.SpriteIndex];
            canvas.DrawBitmap(_bakedBitmaps[sp.ColorIndex, sp.SpriteIndex], sp.X - half, sp.Y - half);
        }

        if (_enableScreenSplatters && _splatters.Count > 0)
        {
            DrawScreenSplatters(canvas);
        }

        canvas.Restore();
    }

    public void RenderSingleWindowCompanion(SKCanvas canvas, IntPtr targetHwnd, int width, int baseOffsetY)
    {
        canvas.Clear(SKColors.Transparent);

        int targetIdx = FindSurfaceIndexByHandle(targetHwnd);
        if (targetIdx >= 0)
        {
            TrackedSurface ts = _surfacesSnapshot[targetIdx];
            float originX = ts.Left;
            float originY = ts.TopY - baseOffsetY;

            // Draw in screen coordinates so UI exclusion rects, occluders, and repeating shaders align with the main overlay.
            canvas.Save();
            canvas.Translate(-originX, -originY);

            if (_hasSettingsExclusion)
            {
                canvas.ClipRect(_settingsExclusionRect, SKClipOperation.Difference);
            }
            if (_hasTrayExclusion)
            {
                canvas.ClipRect(_trayExclusionRect, SKClipOperation.Difference);
            }
            if (_hasWelcomeExclusion)
            {
                canvas.ClipRect(_welcomeExclusionRect, SKClipOperation.Difference);
            }

            var companionBounds = new SKRect(ts.Left, originY, ts.Left + width, originY + DragCompanionWindow.CompanionHeight);
            if (TryBuildOccluderClipPath(targetIdx, companionBounds))
            {
                canvas.ClipPath(_occluderPath, SKClipOperation.Difference);
            }

            if (_snowBanks.TryGetValue(targetHwnd, out SurfaceSnowBank? bank) && bank.HasAnySnow)
            {
                _reusablePath.Reset();
                if (AppendSmoothSnowBankToPath(_reusablePath, in ts, bank))
                {
                    canvas.DrawPath(_reusablePath, _snowdriftPaint);
                }
            }

            for (int i = 0; i < _snowmen.Count; i++)
            {
                Snowman sm = _snowmen[i];
                if (!sm.IsGrounded || sm.GroundedWindowHandle != targetHwnd || sm.IsHiddenWithWindow) continue;

                float savedX = sm.X;
                float savedY = sm.BottomY;
                sm.X = ts.Left + sm.OffsetFromWindowLeft;
                sm.BottomY = ts.TopY + SurfaceContactOffset;
                DrawSnowman(canvas, sm);
                sm.X = savedX;
                sm.BottomY = savedY;
            }

            for (int i = 0; i < _snowballs.Count; i++)
            {
                Snowball sb = _snowballs[i];
                if (!sb.IsGrounded || sb.GroundedWindowHandle != targetHwnd || sb.IsHiddenWithWindow) continue;

                float savedX = sb.X;
                float savedY = sb.Y;
                sb.X = ts.Left + sb.OffsetFromWindowLeft;
                sb.Y = ts.TopY + SurfaceContactOffset - sb.Radius;
                DrawSingleSnowball(canvas, sb);
                sb.X = savedX;
                sb.Y = savedY;
            }

            canvas.Restore();
            return;
        }

        if (_snowBanks.TryGetValue(targetHwnd, out SurfaceSnowBank? localBank) && localBank.HasAnySnow)
        {
            var localSurf = new TrackedSurface
            {
                Handle = targetHwnd,
                Left = 0,
                Right = width,
                TopY = baseOffsetY,
                BottomY = baseOffsetY + 100,
                IsTaskbar = false
            };

            _reusablePath.Reset();
            if (AppendSmoothSnowBankToPath(_reusablePath, in localSurf, localBank))
            {
                canvas.DrawPath(_reusablePath, _snowdriftPaint);
            }
        }

        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman sm = _snowmen[i];
            if (!sm.IsGrounded || sm.GroundedWindowHandle != targetHwnd || sm.IsHiddenWithWindow) continue;

            float savedX = sm.X;
            float savedY = sm.BottomY;
            sm.X = sm.OffsetFromWindowLeft;
            sm.BottomY = baseOffsetY + SurfaceContactOffset;
            DrawSnowman(canvas, sm);
            sm.X = savedX;
            sm.BottomY = savedY;
        }

        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball sb = _snowballs[i];
            if (!sb.IsGrounded || sb.GroundedWindowHandle != targetHwnd || sb.IsHiddenWithWindow) continue;

            float savedX = sb.X;
            float savedY = sb.Y;
            sb.X = sb.OffsetFromWindowLeft;
            sb.Y = baseOffsetY + SurfaceContactOffset - sb.Radius;
            DrawSingleSnowball(canvas, sb);
            sb.X = savedX;
            sb.Y = savedY;
        }
    }

    private void DrawAkBulletsAndShells(SKCanvas canvas)
    {
        for (int i = 0; i < MaxAkBullets; i++)
        {
            ref AkBullet b = ref _akBullets[i];
            if (!b.Active) continue;

            float tailX = b.X - b.Vx * 0.014f;
            float tailY = b.Y - b.Vy * 0.014f;
            canvas.DrawLine(tailX, tailY, b.X, b.Y, _akTracerPaint);
        }

        for (int i = 0; i < MaxShellCasings; i++)
        {
            ref ShellCasing sc = ref _shellCasings[i];
            if (!sc.Active) continue;

            canvas.Save();
            canvas.Translate(sc.X, sc.Y);
            canvas.RotateDegrees(sc.Angle * 57.2958f);
            canvas.DrawRect(-2.5f, -1.1f, 5.0f, 2.2f, _akShellPaint);
            canvas.Restore();
        }
    }

    private static bool smOrBallHidden(bool isGrounded, int surfIdx) => isGrounded && surfIdx < 0;

    private void DrawSingleSnowball(SKCanvas canvas, Snowball sb)
    {
        canvas.DrawCircle(sb.X, sb.Y, sb.Radius, _snowdriftPaint);
        canvas.DrawCircle(sb.X, sb.Y, sb.Radius - 0.7f, _ballShadowPaint);

        if (ReferenceEquals(sb, _activeSnowball))
        {
            canvas.DrawCircle(sb.X, sb.Y, sb.Radius + 1.2f, _activeHighlightPaint);
        }
    }

    private void DrawScreenSplatters(SKCanvas canvas)
    {
        for (int i = 0; i < _splatters.Count; i++)
        {
            ScreenSplatter sp = _splatters[i];
            float alphaFactor = Math.Clamp(sp.Life / sp.MaxLife, 0f, 1f);

            _splatterShadowPaint.Color = new SKColor(150, 178, 208, (byte)(95 * alphaFactor));
            _splatterBasePaint.Color = new SKColor(226, 238, 250, (byte)(220 * alphaFactor));
            _splatterCorePaint.Color = new SKColor(250, 253, 255, (byte)(248 * alphaFactor));

            canvas.DrawCircle(sp.X, sp.Y + 2.5f, sp.BaseRadius * 0.78f, _splatterShadowPaint);
            for (int L = 0; L < sp.Lumps.Length; L++)
            {
                ref SplatterBlob lump = ref sp.Lumps[L];
                float dripY = sp.SlideDistance * lump.DripFactor;
                canvas.DrawCircle(sp.X + lump.OffsetX, sp.Y + lump.OffsetY + dripY + 2.0f, lump.Radius, _splatterShadowPaint);
            }

            canvas.DrawCircle(sp.X, sp.Y, sp.BaseRadius * 0.74f, _splatterBasePaint);
            for (int L = 0; L < sp.Lumps.Length; L++)
            {
                ref SplatterBlob lump = ref sp.Lumps[L];
                float dripY = sp.SlideDistance * lump.DripFactor;
                canvas.DrawCircle(sp.X + lump.OffsetX, sp.Y + lump.OffsetY + dripY, lump.Radius * (0.65f + 0.35f * alphaFactor), _splatterBasePaint);
            }

            for (int d = 0; d < sp.Droplets.Length; d++)
            {
                ref SplatterBlob drop = ref sp.Droplets[d];
                float dripY = sp.SlideDistance * drop.DripFactor * 1.25f;
                canvas.DrawCircle(sp.X + drop.OffsetX, sp.Y + drop.OffsetY + dripY, drop.Radius * alphaFactor, _splatterBasePaint);
            }

            canvas.DrawCircle(sp.X, sp.Y - 1.0f, sp.BaseRadius * 0.52f * alphaFactor, _splatterCorePaint);
            for (int L = 0; L < sp.Lumps.Length; L += 2)
            {
                ref SplatterBlob lump = ref sp.Lumps[L];
                canvas.DrawCircle(
                    sp.X + lump.OffsetX * 0.65f,
                    sp.Y + lump.OffsetY * 0.65f + sp.SlideDistance * lump.DripFactor * 0.4f,
                    lump.Radius * 0.65f * alphaFactor,
                    _splatterCorePaint);
            }
        }
    }

    private bool AppendSmoothSnowBankToPath(SKPath path, in TrackedSurface surf, SurfaceSnowBank bank)
    {
        int winBuckets = GetWindowBucketCount(in surf, _bucketCount);
        if (winBuckets <= 2) return false;

        float baseY = surf.TopY + SurfaceContactOffset;
        float firstX = surf.Left;
        float prevX = firstX;
        float prevY = baseY;

        path.MoveTo(firstX, baseY);

        for (int b = 0; b < winBuckets; b++)
        {
            float currX = Math.Min((float)surf.Right, surf.Left + b * BucketSize);
            float h = (b == 0 || b == winBuckets - 1) ? Math.Min(1.5f, bank.Heights[b] * 0.4f) : bank.Heights[b];
            float currY = baseY - h;

            if (b == 0)
            {
                path.LineTo(currX, currY);
            }
            else
            {
                float midX = (prevX + currX) * 0.5f;
                float midY = (prevY + currY) * 0.5f;
                path.QuadTo(prevX, prevY, midX, midY);
            }

            prevX = currX;
            prevY = currY;
        }

        path.LineTo(surf.Right, baseY);
        path.Close();
        return true;
    }

    private void DrawSnowman(SKCanvas canvas, Snowman sm)
    {
        float currentY = sm.BottomY;
        float currentX = sm.X;
        float midBallX = currentX;
        float midBallY = currentY;
        float midBallR = 12f;

        for (int i = 0; i < sm.Radii.Count; i++)
        {
            float r = sm.Radii[i];
            float centerY = i == 0 ? currentY - r : currentY - r * 0.85f;

            float tiltShift = i == 0 ? 0f : MathF.Sin(sm.TiltAngle) * (r * 0.85f * i);
            float ballX = currentX + tiltShift;

            if (i == 1)
            {
                midBallX = ballX;
                midBallY = centerY;
                midBallR = r;
            }

            if (sm.Radii.Count == 3 && i == 1 && sm.IsDressed && !sm.HasAk47)
            {
                float armY = centerY - r * 0.15f;
                canvas.DrawLine(ballX - r * 0.85f, armY, ballX - r * 1.85f, armY - r * 0.55f + tiltShift * 0.3f, _branchPaint);
                canvas.DrawLine(ballX - r * 1.45f, armY - r * 0.33f, ballX - r * 1.65f, armY - r * 0.72f + tiltShift * 0.3f, _branchPaint);
                canvas.DrawLine(ballX + r * 0.85f, armY, ballX + r * 1.85f, armY - r * 0.45f - tiltShift * 0.3f, _branchPaint);
                canvas.DrawLine(ballX + r * 1.45f, armY - r * 0.25f, ballX + r * 1.70f, armY - r * 0.65f - tiltShift * 0.3f, _branchPaint);
            }

            canvas.DrawCircle(ballX, centerY, r, _snowdriftPaint);
            canvas.DrawCircle(ballX, centerY, r - 0.7f, _ballShadowPaint);

            if (ReferenceEquals(sm, _activeSnowman))
            {
                canvas.DrawCircle(ballX, centerY, r + 1.0f, _activeHighlightPaint);
            }

            if (sm.Radii.Count == 3 && i == 1)
            {
                canvas.DrawCircle(ballX, centerY - r * 0.22f, 2.2f, _detailPaint);
                canvas.DrawCircle(ballX, centerY + r * 0.25f, 2.2f, _detailPaint);
            }

            if (i == sm.Radii.Count - 1)
            {
                if (sm.Radii.Count == 3 && sm.IsDressed)
                {
                    _scarfPaint.Color = ScarfColors[sm.ScarfColorIndex % ScarfColors.Length];
                    float neckY = centerY + r * 0.75f;
                    canvas.DrawRoundRect(ballX - r * 0.85f, neckY - 3.5f, r * 1.7f, 7.5f, 3.5f, 3.5f, _scarfPaint);

                    float windSway = Math.Clamp(_globalWind * 0.04f - sm.TiltAngle * 14f, -8f, 8f);
                    _reusablePath.Reset();
                    _reusablePath.MoveTo(ballX + r * 0.35f, neckY + 2f);
                    _reusablePath.LineTo(ballX + r * 0.68f, neckY + 2f);
                    _reusablePath.LineTo(ballX + r * 0.75f + windSway, neckY + r * 0.95f);
                    _reusablePath.LineTo(ballX + r * 0.30f + windSway, neckY + r * 0.95f);
                    _reusablePath.Close();
                    canvas.DrawPath(_reusablePath, _scarfPaint);
                }

                float eyeOffsetX = r * 0.34f;
                float eyeY = centerY - r * 0.22f;
                canvas.DrawCircle(ballX - eyeOffsetX, eyeY, 2.1f, _detailPaint);
                canvas.DrawCircle(ballX + eyeOffsetX, eyeY, 2.1f, _detailPaint);

                _reusablePath.Reset();
                _reusablePath.MoveTo(ballX, centerY);
                _reusablePath.LineTo(ballX + sm.FacingDir * r * 0.75f, centerY + r * 0.12f);
                _reusablePath.LineTo(ballX, centerY + r * 0.22f);
                _reusablePath.Close();
                canvas.DrawPath(_reusablePath, _carrotPaint);

                if (sm.Radii.Count == 3)
                {
                    float brimY = centerY - r * 0.82f;
                    canvas.DrawRect(ballX - r * 0.85f, brimY - 3f, r * 1.7f, 3.5f, _hatPaint);
                    canvas.DrawRect(ballX - r * 0.55f, brimY - r * 0.85f, r * 1.1f, r * 0.85f, _hatPaint);
                }
            }

            currentY = centerY - r * 0.8f;
        }

        if (sm.HasAk47 && sm.Radii.Count >= 2)
        {
            DrawSnowmanAk47(canvas, sm, midBallX, midBallY, midBallR);
        }
    }

    private void DrawSnowmanAk47(SKCanvas canvas, Snowman sm, float bodyX, float bodyY, float bodyR)
    {
        float scale = Math.Clamp(bodyR / 13f, 0.75f, 1.45f);
        canvas.Save();
        canvas.Translate(bodyX, bodyY + 1f);
        canvas.Scale(sm.FacingDir * scale, scale);
        canvas.RotateRadians(sm.AkAimAngle);
        canvas.Translate(-sm.AkRecoilOffset, 0f);

        canvas.DrawLine(-bodyR * 0.35f, -2f, 2f, 4f, _branchPaint);
        canvas.DrawLine(bodyR * 0.25f, 2f, 13f, 1f, _branchPaint);

        _reusablePath.Reset();
        _reusablePath.MoveTo(-13f, 0f);
        _reusablePath.LineTo(-3f, -2.2f);
        _reusablePath.LineTo(-3f, 2.5f);
        _reusablePath.LineTo(-13f, 5.2f);
        _reusablePath.Close();
        canvas.DrawPath(_reusablePath, _akWoodPaint);

        canvas.DrawRoundRect(-3.5f, -3.2f, 13.5f, 5.2f, 1.2f, 1.2f, _akMetalPaint);

        _reusablePath.Reset();
        _reusablePath.MoveTo(-1.5f, 1.8f);
        _reusablePath.LineTo(2.0f, 1.8f);
        _reusablePath.LineTo(0.2f, 7.5f);
        _reusablePath.LineTo(-3.0f, 7.2f);
        _reusablePath.Close();
        canvas.DrawPath(_reusablePath, _akWoodPaint);

        _reusablePath.Reset();
        _reusablePath.MoveTo(4.5f, 1.8f);
        _reusablePath.LineTo(8.5f, 1.8f);
        _reusablePath.QuadTo(10.5f, 7.5f, 13.0f, 11.2f);
        _reusablePath.LineTo(9.2f, 12.2f);
        _reusablePath.QuadTo(6.5f, 7.5f, 4.5f, 1.8f);
        _reusablePath.Close();
        canvas.DrawPath(_reusablePath, _akMetalPaint);

        canvas.DrawRoundRect(9.5f, -2.6f, 7.5f, 4.2f, 1.0f, 1.0f, _akWoodPaint);

        canvas.DrawRect(16.5f, -1.6f, 11.5f, 2.0f, _akMetalPaint);
        canvas.DrawRect(10.0f, -3.5f, 9.5f, 1.3f, _akMetalPaint);

        _reusablePath.Reset();
        _reusablePath.MoveTo(25.0f, -1.6f);
        _reusablePath.LineTo(26.8f, -4.5f);
        _reusablePath.LineTo(27.8f, -1.6f);
        _reusablePath.Close();
        canvas.DrawPath(_reusablePath, _akMetalPaint);

        if (sm.AkMuzzleFlashTimer > 0f)
        {
            _reusablePath.Reset();
            _reusablePath.MoveTo(28.2f, -0.6f);
            _reusablePath.LineTo(35.5f, -5.2f);
            _reusablePath.LineTo(33.2f, -1.2f);
            _reusablePath.LineTo(40.5f, -0.6f);
            _reusablePath.LineTo(33.2f, 0.2f);
            _reusablePath.LineTo(35.5f, 4.2f);
            _reusablePath.Close();
            canvas.DrawPath(_reusablePath, _akFlashOuterPaint);
            canvas.DrawCircle(31.2f, -0.6f, 2.4f, _akFlashInnerPaint);
        }

        canvas.Restore();
    }
}
