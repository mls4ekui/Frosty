namespace Frosty;

public sealed partial class SnowSimulationEngine
{
    public bool ShouldInterceptMouse(float x, float y)
    {
        if (!IsSnowMode || !_enableSnowballCrafting || IsPointInsideExcludedUi(x, y))
            return false;

        if (_activeSnowball != null || _activeSnowman != null)
            return true;

        bool isLeftMouseButtonHeld = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;
        if (isLeftMouseButtonHeld)
            return false;

        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman sm = _snowmen[i];
            if (sm.IsHiddenWithWindow) continue;
            if (Math.Abs(x - sm.X) <= sm.MaxRadius + 14f && y >= sm.BottomY - sm.TotalHeight - 18f && y <= sm.BottomY + 8f)
            {
                int surfIdx = sm.IsGrounded ? FindSurfaceIndexByHandle(sm.GroundedWindowHandle) : -1;
                if (surfIdx <= 0 || !IsPointCoveredByHigherWindow(x, y, surfIdx))
                    return true;
            }
        }

        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball sb = _snowballs[i];
            if (sb.IsHiddenWithWindow) continue;
            float dx = x - sb.X;
            float dy = y - sb.Y;
            float hitR = sb.Radius + 10f;
            if (dx * dx + dy * dy <= hitR * hitR)
            {
                int surfIdx = sb.IsGrounded ? FindSurfaceIndexByHandle(sb.GroundedWindowHandle) : -1;
                if (surfIdx <= 0 || !IsPointCoveredByHigherWindow(x, y, surfIdx))
                    return true;
            }
        }

        for (int i = 0; i < _surfacesSnapshot.Count; i++)
        {
            TrackedSurface surf = _surfacesSnapshot[i];
            if (!CanAccumulateOnSurface(in surf)) continue;
            if (x < surf.Left || x > surf.Right) continue;

            if (_snowBanks.TryGetValue(surf.Handle, out SurfaceSnowBank? bank) && bank.HasAnySnow)
            {
                int winBuckets = GetWindowBucketCount(in surf, _bucketCount);
                int localB = GetLocalBucketIndex(x, surf.Left, winBuckets);
                float maxH = GetMaxBankHeightNearLocalBucket(bank, localB, winBuckets);
                float baseY = surf.TopY + SurfaceContactOffset;

                if (maxH >= 2.5f && y >= baseY - maxH - 12f && y <= baseY - 2f)
                {
                    if (!IsPointCoveredByHigherWindow(x, y, i))
                        return true;
                }
            }
        }

        return false;
    }

    public bool OnMouseDown(float x, float y)
    {
        if (!IsSnowMode || !_enableSnowballCrafting || IsPointInsideExcludedUi(x, y)) return false;

        _idleSeconds = 0f;
        _throwVx = 0f;
        _throwVy = 0f;

        for (int i = _snowmen.Count - 1; i >= 0; i--)
        {
            Snowman sm = _snowmen[i];
            if (sm.IsHiddenWithWindow) continue;
            if (Math.Abs(x - sm.X) <= sm.MaxRadius + 14f && y >= sm.BottomY - sm.TotalHeight - 18f && y <= sm.BottomY + 8f)
            {
                int surfIdx = sm.IsGrounded ? FindSurfaceIndexByHandle(sm.GroundedWindowHandle) : -1;
                if (surfIdx > 0 && IsPointCoveredByHigherWindow(x, y, surfIdx))
                    continue;

                _activeSnowman = sm;
                sm.IsGrounded = false;
                sm.IsHiddenWithWindow = false;
                sm.GroundedWindowHandle = IntPtr.Zero;
                sm.Vx = 0f;
                sm.Vy = 0f;
                return true;
            }
        }

        for (int i = _snowballs.Count - 1; i >= 0; i--)
        {
            Snowball sb = _snowballs[i];
            if (sb.IsHiddenWithWindow) continue;
            float dx = x - sb.X;
            float dy = y - sb.Y;
            float hitR = sb.Radius + 10f;
            if (dx * dx + dy * dy <= hitR * hitR)
            {
                int surfIdx = sb.IsGrounded ? FindSurfaceIndexByHandle(sb.GroundedWindowHandle) : -1;
                if (surfIdx > 0 && IsPointCoveredByHigherWindow(x, y, surfIdx))
                    continue;

                _activeSnowball = sb;
                sb.IsGrounded = false;
                sb.IsHiddenWithWindow = false;
                sb.IsSnowmanProjectile = false;
                sb.GroundedWindowHandle = IntPtr.Zero;
                sb.Vx = 0f;
                sb.Vy = 0f;
                return true;
            }
        }

        for (int i = 0; i < _surfacesSnapshot.Count; i++)
        {
            TrackedSurface surf = _surfacesSnapshot[i];
            if (!CanAccumulateOnSurface(in surf)) continue;
            if (x < surf.Left || x > surf.Right) continue;

            if (_snowBanks.TryGetValue(surf.Handle, out SurfaceSnowBank? bank) && bank.HasAnySnow)
            {
                int winBuckets = GetWindowBucketCount(in surf, _bucketCount);
                int localB = GetLocalBucketIndex(x, surf.Left, winBuckets);
                float maxH = GetMaxBankHeightNearLocalBucket(bank, localB, winBuckets);
                float baseY = surf.TopY + SurfaceContactOffset;

                if (maxH >= 2.5f && y >= baseY - maxH - 12f && y <= baseY - 2f)
                {
                    if (IsPointCoveredByHigherWindow(x, y, i))
                        continue;

                    ScoopSnowFromBank(bank, localB, 2, 3.5f, winBuckets);
                    var newBall = new Snowball
                    {
                        X = x,
                        Y = baseY - 9f,
                        Radius = 9f,
                        IsGrounded = false
                    };
                    _snowballs.Add(newBall);
                    _activeSnowball = newBall;
                    return true;
                }
            }
        }

        return false;
    }

    public bool OnRightMouseDown(float x, float y)
    {
        if (!IsSnowMode) return false;
        if (IsPointInsideExcludedUi(x, y)) return false;

        _idleSeconds = 0f;

        for (int i = _snowmen.Count - 1; i >= 0; i--)
        {
            Snowman sm = _snowmen[i];
            if (sm.IsHiddenWithWindow) continue;
            if (Math.Abs(x - sm.X) <= sm.MaxRadius + 14f && y >= sm.BottomY - sm.TotalHeight - 18f && y <= sm.BottomY + 8f)
            {
                int surfIdx = sm.IsGrounded ? FindSurfaceIndexByHandle(sm.GroundedWindowHandle) : -1;
                if (surfIdx > 0 && IsPointCoveredByHigherWindow(x, y, surfIdx))
                    continue;

                ShatterSnowman(sm, spawnSplatters: false);
                if (ReferenceEquals(_activeSnowman, sm)) _activeSnowman = null;
                _snowmen.RemoveAt(i);
                return true;
            }
        }

        for (int i = _snowballs.Count - 1; i >= 0; i--)
        {
            Snowball sb = _snowballs[i];
            if (sb.IsHiddenWithWindow) continue;
            float dx = x - sb.X;
            float dy = y - sb.Y;
            float hitR = sb.Radius + 10f;
            if (dx * dx + dy * dy <= hitR * hitR)
            {
                int surfIdx = sb.IsGrounded ? FindSurfaceIndexByHandle(sb.GroundedWindowHandle) : -1;
                if (surfIdx > 0 && IsPointCoveredByHigherWindow(x, y, surfIdx))
                    continue;

                ShatterSnowball(sb);
                if (ReferenceEquals(_activeSnowball, sb)) _activeSnowball = null;
                _snowballs.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    public void OnMouseUp(float x, float y)
    {
        if (_activeSnowman != null)
        {
            Snowman sm = _activeSnowman;
            _activeSnowman = null;

            sm.Vx = Math.Clamp(_throwVx * 0.9f, -1550f, 1550f);
            sm.Vy = Math.Clamp(_throwVy * 0.9f, -1550f, 1550f);
            return;
        }

        if (_activeSnowball != null)
        {
            Snowball ball = _activeSnowball;
            _activeSnowball = null;

            if (TryStackSnowball(ball))
            {
                return;
            }

            float speed = MathF.Sqrt(_throwVx * _throwVx + _throwVy * _throwVy);
            if (_enableScreenSplatters && speed > 1300f && ball.Radius >= 11f)
            {
                SpawnRealisticSplatter(ball.X, ball.Y, ball.Radius * 1.4f);
                ShatterSnowball(ball);
                _snowballs.Remove(ball);
                return;
            }

            ball.Vx = Math.Clamp(_throwVx, -1650f, 1650f);
            ball.Vy = Math.Clamp(_throwVy, -1650f, 1650f);
        }
    }

    private void SpawnRealisticSplatter(float x, float y, float baseRadius)
    {
        if (!_enableScreenSplatters) return;

        if (_splatters.Count >= 18)
        {
            _splatters.RemoveAt(0);
        }

        float clampedR = Math.Clamp(baseRadius, 14f, 46f);
        int lumpCount = 15;
        int dropletCount = 16;

        var splatter = new ScreenSplatter(lumpCount, dropletCount)
        {
            X = Math.Clamp(x, clampedR * 0.5f, _width - clampedR * 0.5f),
            Y = Math.Clamp(y, clampedR * 0.5f, _height - clampedR * 0.5f),
            BaseRadius = clampedR,
            MaxLife = 6.5f,
            Life = 6.5f,
            SlideSpeed = 5f + (float)_rng.NextDouble() * 7f
        };

        for (int i = 0; i < lumpCount; i++)
        {
            float baseAngle = i * (MathF.PI * 2f / lumpCount);
            float angle = baseAngle + ((float)_rng.NextDouble() - 0.5f) * 0.35f;
            float dist = clampedR * (0.38f + (float)_rng.NextDouble() * 0.45f);
            float r = clampedR * (0.28f + (float)_rng.NextDouble() * 0.32f);
            float drip = MathF.Sin(angle) > 0.25f ? (0.8f + (float)_rng.NextDouble() * 1.4f) : 0.2f;

            splatter.Lumps[i] = new SplatterBlob
            {
                OffsetX = MathF.Cos(angle) * dist,
                OffsetY = MathF.Sin(angle) * dist,
                Radius = r,
                DripFactor = drip
            };
        }

        for (int i = 0; i < dropletCount; i++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float dist = clampedR * (0.95f + (float)_rng.NextDouble() * 1.15f);
            float r = 2.0f + (float)_rng.NextDouble() * (clampedR * 0.16f);

            splatter.Droplets[i] = new SplatterBlob
            {
                OffsetX = MathF.Cos(angle) * dist,
                OffsetY = MathF.Sin(angle) * dist,
                Radius = r,
                DripFactor = 0.4f + (float)_rng.NextDouble() * 1.1f
            };
        }

        _splatters.Add(splatter);
    }

    private static float ScoopSnowFromBank(SurfaceSnowBank bank, int centerLocalBucket, int radiusBuckets, float amount, int maxWinBuckets)
    {
        float totalScooped = 0f;
        for (int b = centerLocalBucket - radiusBuckets; b <= centerLocalBucket + radiusBuckets; b++)
        {
            if (b < 0 || b >= maxWinBuckets) continue;
            float take = Math.Min(bank.Heights[b], amount);
            if (take > 0f)
            {
                bank.Heights[b] -= take;
                totalScooped += take;
                bank.IsDirty = true;
            }
        }
        return totalScooped;
    }

    private bool TryStackSnowball(Snowball topBall)
    {
        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman sm = _snowmen[i];
            if (sm.IsHiddenWithWindow || sm.Radii.Count >= 3) continue;

            float headY = sm.BottomY - sm.TotalHeight;
            float topRadius = sm.Radii[^1];
            float dx = Math.Abs(topBall.X - sm.X);
            float dy = Math.Abs((topBall.Y + topBall.Radius) - headY);

            if (dx <= topRadius + topBall.Radius * 0.9f && dy <= topRadius + topBall.Radius + 22f && topBall.Radius <= topRadius * 1.2f)
            {
                sm.Radii.Add(Math.Min(topBall.Radius, topRadius * 0.92f));
                sm.IsDressed = true;
                sm.ScarfColorIndex = (byte)_rng.Next(0, ScarfColors.Length);
                sm.TiltVelocity += (topBall.X - sm.X) * 0.25f;
                _snowballs.Remove(topBall);
                return true;
            }
        }

        for (int i = 0; i < _snowballs.Count; i++)
        {
            Snowball baseBall = _snowballs[i];
            if (baseBall.IsHiddenWithWindow || baseBall.IsSnowmanProjectile || ReferenceEquals(baseBall, topBall)) continue;

            float dx = Math.Abs(topBall.X - baseBall.X);
            float dy = baseBall.Y - topBall.Y;

            if (dx <= baseBall.Radius + topBall.Radius * 0.85f && dy > -6f && dy <= baseBall.Radius + topBall.Radius + 26f)
            {
                float bottomR = Math.Max(baseBall.Radius, topBall.Radius);
                float upperR = Math.Min(baseBall.Radius, topBall.Radius);
                if (upperR > bottomR * 0.9f) upperR = bottomR * 0.82f;

                var snowman = new Snowman
                {
                    X = baseBall.X,
                    BottomY = baseBall.Y + baseBall.Radius,
                    IsGrounded = baseBall.IsGrounded,
                    GroundedWindowHandle = baseBall.GroundedWindowHandle,
                    OffsetFromWindowLeft = baseBall.OffsetFromWindowLeft,
                    ScarfColorIndex = (byte)_rng.Next(0, ScarfColors.Length),
                    ThrowCooldown = 2.5f + (float)_rng.NextDouble() * 3.0f
                };
                snowman.Radii.Add(bottomR);
                snowman.Radii.Add(upperR);

                _snowmen.Add(snowman);
                _snowballs.Remove(baseBall);
                _snowballs.Remove(topBall);
                return true;
            }
        }

        return false;
    }

    private void UpdateDraggedObjects(float dt, float mouseX, float mouseY, float moveDist, float mouseVx, float mouseVy)
    {
        if (_activeSnowman != null)
        {
            _throwVx = _throwVx * 0.45f + mouseVx * 0.55f;
            _throwVy = _throwVy * 0.45f + mouseVy * 0.55f;

            _activeSnowman.X = Math.Clamp(mouseX, _activeSnowman.MaxRadius, _width - _activeSnowman.MaxRadius);
            _activeSnowman.BottomY = Math.Clamp(mouseY + _activeSnowman.TotalHeight * 0.45f, _activeSnowman.TotalHeight, _height);

            float targetTilt = Math.Clamp(-mouseVx * 0.00055f, -0.50f, 0.50f);
            float springForce = (targetTilt - _activeSnowman.TiltAngle) * 42f;
            _activeSnowman.TiltVelocity += springForce * dt;
            float tiltDamping = Math.Max(0f, 1f - 2.8f * dt);
            _activeSnowman.TiltVelocity *= tiltDamping;
            _activeSnowman.TiltAngle = Math.Clamp(_activeSnowman.TiltAngle + _activeSnowman.TiltVelocity * dt, -0.58f, 0.58f);
            return;
        }

        if (_activeSnowball != null)
        {
            _throwVx = _throwVx * 0.45f + mouseVx * 0.55f;
            _throwVy = _throwVy * 0.45f + mouseVy * 0.55f;

            _activeSnowball.X = Math.Clamp(mouseX, _activeSnowball.Radius, _width - _activeSnowball.Radius);
            _activeSnowball.Y = Math.Clamp(mouseY, _activeSnowball.Radius, _height - _activeSnowball.Radius);

            if (moveDist > 0.5f && _activeSnowball.Radius < 35f)
            {
                float growth = moveDist * 0.025f;

                for (int i = 0; i < _landingCacheCount; i++)
                {
                    ref LandingSurfaceEntry entry = ref _landingCache[i];
                    if (mouseX < entry.Left || mouseX > entry.Right) continue;

                    if (!entry.IsTaskbar &&
                        IsTopEdgeCovered((int)mouseX, entry.TopY, Math.Min(entry.SnapshotIndex, _surfacesSnapshot.Count)))
                    {
                        continue;
                    }

                    float baseY = entry.TopY + SurfaceContactOffset;
                    if (Math.Abs(mouseY - baseY) <= _activeSnowball.Radius + 24f)
                    {
                        int localB = GetLocalBucketIndex(mouseX, entry.Left, entry.WinBuckets);
                        float scooped = ScoopSnowFromBank(entry.Bank, localB, 1, 2.2f, entry.WinBuckets);
                        growth += scooped * 0.16f;
                    }
                }

                _activeSnowball.Radius = Math.Min(35f, _activeSnowball.Radius + growth);
            }
        }
    }

    private void UpdateSnowballs(float dt)
    {
        float gravity = BaseGravity * _objectGravityMultiplier;
        float wallThreshold = BaseWallShatterSpeed * _snowballToughnessMultiplier;
        float surfaceShatterThreshold = 950f * _snowballToughnessMultiplier;
        float airDrag = Math.Max(0f, 1f - 0.28f * dt);

        for (int i = _snowballs.Count - 1; i >= 0; i--)
        {
            Snowball sb = _snowballs[i];
            if (ReferenceEquals(sb, _activeSnowball)) continue;

            if (sb.IsGrounded && sb.GroundedWindowHandle != IntPtr.Zero)
            {
                int surfIdx = FindSurfaceIndexByHandle(sb.GroundedWindowHandle);
                if (surfIdx >= 0)
                {
                    sb.IsHiddenWithWindow = false;
                    TrackedSurface surf = _surfacesSnapshot[surfIdx];
                    sb.X = surf.Left + sb.OffsetFromWindowLeft;

                    bool canStay = CanAccumulateOnSurface(in surf);
                    bool outOfBounds = sb.X < surf.Left + 2 || sb.X > surf.Right - 2 || sb.X < 0 || sb.X > _width;

                    if (canStay && !outOfBounds)
                    {
                        sb.Y = surf.TopY + SurfaceContactOffset - sb.Radius;
                        continue;
                    }
                }
                else if (_keepSnowOnHiddenWindows && IsWindowStillAliveAndHidden(sb.GroundedWindowHandle))
                {
                    sb.IsHiddenWithWindow = true;
                    continue;
                }

                sb.IsHiddenWithWindow = false;
                sb.IsGrounded = false;
                sb.GroundedWindowHandle = IntPtr.Zero;
            }

            if (sb.IsGrounded) continue;

            float prevY = sb.Y;
            sb.Vy += gravity * dt;
            sb.Vx *= airDrag;
            sb.X += sb.Vx * dt;
            sb.Y += sb.Vy * dt;

            bool hitOtherSnowman = false;
            for (int m = _snowmen.Count - 1; m >= 0; m--)
            {
                Snowman targetSm = _snowmen[m];
                if (targetSm.IsHiddenWithWindow || ReferenceEquals(targetSm, sb.OwnerSnowman)) continue;

                float smTop = targetSm.BottomY - targetSm.TotalHeight;
                if (Math.Abs(sb.X - targetSm.X) <= targetSm.MaxRadius + sb.Radius &&
                    sb.Y >= smTop - sb.Radius && sb.Y <= targetSm.BottomY)
                {
                    targetSm.TiltVelocity += Math.Clamp(sb.Vx * 0.015f, -4.5f, 4.5f);
                    ShatterSnowball(sb);
                    _snowballs.RemoveAt(i);
                    hitOtherSnowman = true;
                    break;
                }
            }
            if (hitOtherSnowman) continue;

            if (sb.X - sb.Radius <= 0f)
            {
                if (_snowballToughnessMultiplier < 2.4f && Math.Abs(sb.Vx) > wallThreshold)
                {
                    SpawnRealisticSplatter(sb.Radius + 10f, sb.Y, sb.Radius * 1.45f);
                    sb.X = sb.Radius;
                    ShatterSnowballAgainstWall(sb, hitLeftWall: true);
                    _snowballs.RemoveAt(i);
                    continue;
                }
                sb.X = sb.Radius;
                sb.Vx = -sb.Vx * 0.55f;
            }
            else if (sb.X + sb.Radius >= _width)
            {
                if (_snowballToughnessMultiplier < 2.4f && Math.Abs(sb.Vx) > wallThreshold)
                {
                    SpawnRealisticSplatter(_width - sb.Radius - 10f, sb.Y, sb.Radius * 1.45f);
                    sb.X = _width - sb.Radius;
                    ShatterSnowballAgainstWall(sb, hitLeftWall: false);
                    _snowballs.RemoveAt(i);
                    continue;
                }
                sb.X = _width - sb.Radius;
                sb.Vx = -sb.Vx * 0.55f;
            }

            bool hitSurface = false;
            if (sb.Vy > 0f)
            {
                for (int s = 0; s < _surfacesSnapshot.Count; s++)
                {
                    TrackedSurface surf = _surfacesSnapshot[s];
                    if (!CanAccumulateOnSurface(in surf)) continue;
                    if (sb.X < surf.Left || sb.X > surf.Right) continue;

                    float targetY = surf.TopY + SurfaceContactOffset - sb.Radius;
                    if (prevY <= targetY + 12f && sb.Y >= targetY)
                    {
                        if (!surf.IsTaskbar && IsTopEdgeOccludedByHigherWindow((int)sb.X, surf.TopY, s))
                            continue;

                        float impactSpeed = sb.Vy;
                        sb.Y = targetY;

                        if (sb.IsSnowmanProjectile || (_snowballToughnessMultiplier < 2.4f && impactSpeed > surfaceShatterThreshold))
                        {
                            if (!sb.IsSnowmanProjectile)
                            {
                                SpawnRealisticSplatter(sb.X, sb.Y, sb.Radius * 1.3f);
                            }
                            ShatterSnowball(sb);
                            _snowballs.RemoveAt(i);
                            hitSurface = true;
                            break;
                        }

                        if (impactSpeed > 180f)
                        {
                            sb.Vy = -impactSpeed * 0.35f;
                            sb.Vx *= 0.65f;
                        }
                        else
                        {
                            sb.Vy = 0f;
                            sb.Vx = 0f;
                            sb.IsGrounded = true;
                            sb.IsHiddenWithWindow = false;
                            sb.GroundedWindowHandle = surf.Handle;
                            sb.OffsetFromWindowLeft = sb.X - surf.Left;
                        }
                        hitSurface = true;
                        break;
                    }
                }
            }

            if (hitSurface) continue;

            if (sb.Y - sb.Radius > _height + 30f)
            {
                _snowballs.RemoveAt(i);
            }
        }
    }

    private void ShatterSnowball(Snowball sb)
    {
        int count = Math.Clamp((int)(sb.Radius * 1.6f), 12, 38);
        for (int c = 0; c < count; c++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float speed = 70f + (float)_rng.NextDouble() * 240f;
            SpawnSplashParticle(
                sb.X + MathF.Cos(angle) * sb.Radius * 0.4f,
                sb.Y + MathF.Sin(angle) * sb.Radius * 0.4f,
                MathF.Cos(angle) * speed,
                MathF.Sin(angle) * speed - 85f);
        }
    }

    private void ShatterSnowballAgainstWall(Snowball sb, bool hitLeftWall)
    {
        int count = Math.Clamp((int)(sb.Radius * 1.8f), 14, 42);
        float dirX = hitLeftWall ? 1f : -1f;

        for (int c = 0; c < count; c++)
        {
            float vx = dirX * (60f + (float)_rng.NextDouble() * 260f);
            float vy = ((float)_rng.NextDouble() - 0.65f) * 280f;
            SpawnSplashParticle(
                sb.X,
                sb.Y + ((float)_rng.NextDouble() - 0.5f) * sb.Radius,
                vx,
                vy);
        }
    }

    private void ShatterSnowman(Snowman sm, bool spawnSplatters)
    {
        float currentY = sm.BottomY;
        for (int i = 0; i < sm.Radii.Count; i++)
        {
            float r = sm.Radii[i];
            float centerY = i == 0 ? currentY - r : currentY - r * 0.85f;
            int count = Math.Clamp((int)(r * 1.3f), 10, 28);

            if (spawnSplatters)
            {
                SpawnRealisticSplatter(sm.X, centerY, r * 1.38f);
            }

            for (int c = 0; c < count; c++)
            {
                float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float speed = 65f + (float)_rng.NextDouble() * 220f;
                SpawnSplashParticle(
                    sm.X + MathF.Cos(angle) * r * 0.4f,
                    centerY + MathF.Sin(angle) * r * 0.4f,
                    MathF.Cos(angle) * speed,
                    MathF.Sin(angle) * speed - 90f);
            }
            currentY = centerY - r * 0.8f;
        }
    }

    private bool IsAk47EasterEggModeActive()
    {
        return _enableLivingSnowmen && _forceAk47EasterEgg && _snowmen.Count >= 2;
    }

    private void UpdateSnowmen(float dt)
    {
        float gravity = BaseGravity * _objectGravityMultiplier;
        float wallThreshold = 580f * _snowballToughnessMultiplier;
        float landingShatterThreshold = 980f * _snowballToughnessMultiplier;
        float tiltDamping = Math.Max(0f, 1f - 2.5f * dt);
        float airDrag = Math.Max(0f, 1f - 0.28f * dt);
        bool akMode = IsAk47EasterEggModeActive();

        for (int i = _snowmen.Count - 1; i >= 0; i--)
        {
            Snowman sm = _snowmen[i];
            sm.HasAk47 = akMode && sm.Radii.Count >= 2;
            if (sm.AkMuzzleFlashTimer > 0f) sm.AkMuzzleFlashTimer -= dt;
            if (sm.AkRecoilOffset > 0f) sm.AkRecoilOffset = Math.Max(0f, sm.AkRecoilOffset - dt * 28f);

            if (ReferenceEquals(sm, _activeSnowman)) continue;

            if (sm.IsGrounded && sm.GroundedWindowHandle != IntPtr.Zero)
            {
                int surfIdx = FindSurfaceIndexByHandle(sm.GroundedWindowHandle);
                if (surfIdx >= 0)
                {
                    sm.IsHiddenWithWindow = false;
                    TrackedSurface surf = _surfacesSnapshot[surfIdx];

                    float prevX = sm.X;
                    sm.X = surf.Left + sbOffsetSafe(sm.OffsetFromWindowLeft);
                    float windowMoveVx = (sm.X - prevX) / dt;
                    if (Math.Abs(windowMoveVx) > 5f)
                    {
                        sm.TiltVelocity += Math.Clamp(-windowMoveVx * 0.0012f, -0.8f, 0.8f);
                    }

                    float windLean = Math.Clamp(_globalWind * 0.0004f, -0.08f, 0.08f);
                    float restoring = (windLean - sm.TiltAngle) * 32f;
                    sm.TiltVelocity += restoring * dt;
                    sm.TiltVelocity *= tiltDamping;
                    sm.TiltAngle = Math.Clamp(sm.TiltAngle + sm.TiltVelocity * dt, -0.55f, 0.55f);

                    bool canStay = CanAccumulateOnSurface(in surf);
                    bool outOfBounds = sm.X < surf.Left + 4 || sm.X > surf.Right - 4 || sm.X < 0 || sm.X > _width;

                    if (canStay && !outOfBounds)
                    {
                        sm.BottomY = surf.TopY + SurfaceContactOffset;
                        if (surfIdx == 0 || !IsPointCoveredByHigherWindow(sm.X, sm.BottomY - sm.TotalHeight * 0.5f, surfIdx))
                        {
                            UpdateLivingSnowmanAi(sm, dt);
                        }
                        continue;
                    }
                }
                else if (_keepSnowOnHiddenWindows && IsWindowStillAliveAndHidden(sm.GroundedWindowHandle))
                {
                    sm.IsHiddenWithWindow = true;
                    continue;
                }

                sm.IsHiddenWithWindow = false;
                sm.IsGrounded = false;
                sm.GroundedWindowHandle = IntPtr.Zero;
            }

            if (sm.IsGrounded) continue;

            float windLeanFree = Math.Clamp(_globalWind * 0.0004f, -0.08f, 0.08f);
            sm.TiltVelocity += ((windLeanFree - sm.TiltAngle) * 32f) * dt;
            sm.TiltVelocity *= tiltDamping;
            sm.TiltAngle = Math.Clamp(sm.TiltAngle + sm.TiltVelocity * dt, -0.55f, 0.55f);

            float prevBottomY = sm.BottomY;
            sm.Vy += gravity * dt;
            sm.Vx *= airDrag;
            sm.X += sm.Vx * dt;
            sm.BottomY += sm.Vy * dt;

            sm.TiltVelocity += Math.Clamp(-sm.Vx * 0.002f, -1.5f, 1.5f) * dt;

            float maxR = sm.MaxRadius;
            if (sm.X - maxR <= 0f)
            {
                if (_snowballToughnessMultiplier < 2.4f && Math.Abs(sm.Vx) > wallThreshold)
                {
                    sm.X = maxR + 6f;
                    ShatterSnowman(sm, spawnSplatters: true);
                    _snowmen.RemoveAt(i);
                    continue;
                }
                sm.X = maxR;
                sm.Vx = -sm.Vx * 0.45f;
                sm.TiltVelocity += 2.5f;
            }
            else if (sm.X + maxR >= _width)
            {
                if (_snowballToughnessMultiplier < 2.4f && Math.Abs(sm.Vx) > wallThreshold)
                {
                    sm.X = _width - maxR - 6f;
                    ShatterSnowman(sm, spawnSplatters: true);
                    _snowmen.RemoveAt(i);
                    continue;
                }
                sm.X = _width - maxR;
                sm.Vx = -sm.Vx * 0.45f;
                sm.TiltVelocity -= 2.5f;
            }

            if (sm.Vy > 0f)
            {
                bool landed = false;
                for (int s = 0; s < _surfacesSnapshot.Count; s++)
                {
                    TrackedSurface surf = _surfacesSnapshot[s];
                    if (!CanAccumulateOnSurface(in surf)) continue;
                    if (sm.X < surf.Left || sm.X > surf.Right) continue;

                    float targetY = surf.TopY + SurfaceContactOffset;
                    if (prevBottomY <= targetY + 14f && sm.BottomY >= targetY)
                    {
                        if (!surf.IsTaskbar && IsTopEdgeOccludedByHigherWindow((int)sm.X, surf.TopY, s))
                            continue;

                        if (_snowballToughnessMultiplier < 2.4f && sm.Vy > landingShatterThreshold)
                        {
                            ShatterSnowman(sm, spawnSplatters: true);
                            _snowmen.RemoveAt(i);
                            landed = true;
                            break;
                        }

                        sm.BottomY = targetY;
                        sm.TiltVelocity += Math.Clamp(sm.Vx * 0.008f, -3.5f, 3.5f);
                        sm.Vx = 0f;
                        sm.Vy = 0f;
                        sm.IsGrounded = true;
                        sm.IsHiddenWithWindow = false;
                        sm.GroundedWindowHandle = surf.Handle;
                        sm.OffsetFromWindowLeft = sm.X - surf.Left;
                        landed = true;
                        break;
                    }
                }
                if (landed) continue;
            }

            if (sm.BottomY - sm.TotalHeight > _height + 50f)
            {
                _snowmen.RemoveAt(i);
            }
        }
    }

    private Snowman? FindBestTargetSnowman(Snowman sm)
    {
        Snowman? target = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < _snowmen.Count; i++)
        {
            Snowman other = _snowmen[i];
            if (ReferenceEquals(other, sm) || other.IsHiddenWithWindow) continue;
            float dist = Math.Abs(other.X - sm.X);
            if (dist > 35f && dist < bestDist)
            {
                bestDist = dist;
                target = other;
            }
        }
        return target;
    }

    private void UpdateLivingSnowmanAi(Snowman sm, float dt)
    {
        if (!_enableLivingSnowmen || _snowmen.Count < 2)
            return;

        Snowman? target = FindBestTargetSnowman(sm);
        if (target == null) return;

        float dx = target.X - sm.X;
        float dy = (target.BottomY - target.TotalHeight * 0.55f) - (sm.BottomY - sm.TotalHeight * 0.55f);
        sm.FacingDir = dx >= 0f ? (sbyte)1 : (sbyte)-1;

        if (sm.HasAk47)
        {
            float rawAim = MathF.Atan2(dy, Math.Abs(dx));
            sm.AkAimAngle = Math.Clamp(rawAim, -0.55f, 0.55f);

            if (sm.AkBurstShotsLeft > 0)
            {
                sm.AkShotTimer -= dt;
                if (sm.AkShotTimer <= 0f)
                {
                    sm.AkShotTimer = 0.095f;
                    sm.AkBurstShotsLeft--;
                    FireAk47Shot(sm, dx, dy);
                }
                return;
            }

            sm.ThrowCooldown -= dt;
            if (sm.ThrowCooldown <= 0f)
            {
                sm.ThrowCooldown = 1.4f + (float)_rng.NextDouble() * 1.8f;
                sm.AkBurstShotsLeft = _rng.Next(4, 9);
                sm.AkShotTimer = 0f;
            }
            return;
        }

        if (_snowballs.Count >= 24)
            return;

        sm.ThrowCooldown -= dt;
        if (sm.ThrowCooldown > 0f)
            return;

        sm.ThrowCooldown = 3.5f + (float)_rng.NextDouble() * 4.5f;

        float flightTime = Math.Clamp(Math.Abs(dx) / 520f, 0.35f, 1.25f);
        float gravity = BaseGravity * _objectGravityMultiplier;
        float vx = (dx / flightTime) + ((float)_rng.NextDouble() - 0.5f) * 45f;
        float vy = (dy - 0.5f * gravity * flightTime * flightTime) / flightTime;

        sm.TiltVelocity -= Math.Sign(dx) * 1.4f;

        _snowballs.Add(new Snowball
        {
            X = sm.X + sm.FacingDir * (sm.MaxRadius + 6f),
            Y = sm.BottomY - sm.TotalHeight * 0.65f,
            Vx = Math.Clamp(vx, -950f, 950f),
            Vy = Math.Clamp(vy, -950f, 350f),
            Radius = 7.5f,
            IsGrounded = false,
            IsSnowmanProjectile = true,
            OwnerSnowman = sm
        });
    }

    private void FireAk47Shot(Snowman sm, float dx, float dy)
    {
        float gunY = sm.BottomY - sm.TotalHeight * 0.52f;
        float gunX = sm.X + sm.FacingDir * (sm.MaxRadius * 1.55f);

        float baseAngle = MathF.Atan2(dy, dx);
        float spread = ((float)_rng.NextDouble() - 0.5f) * 0.085f;
        float shotAngle = baseAngle + spread;
        const float bulletSpeed = 1480f;

        SpawnAkBullet(
            sm,
            gunX,
            gunY,
            MathF.Cos(shotAngle) * bulletSpeed,
            MathF.Sin(shotAngle) * bulletSpeed);

        SpawnShellCasing(sm.X + sm.FacingDir * (sm.MaxRadius * 0.45f), gunY - 3f, sm.FacingDir);

        sm.AkMuzzleFlashTimer = 0.055f;
        sm.AkRecoilOffset = 4.2f;
        sm.TiltVelocity -= sm.FacingDir * 0.95f;
    }

    private void UpdateAkBulletsAndShells(float dt)
    {
        float gravity = BaseGravity * _objectGravityMultiplier;

        for (int i = 0; i < MaxAkBullets; i++)
        {
            ref AkBullet b = ref _akBullets[i];
            if (!b.Active) continue;

            b.Life -= dt;
            if (b.Life <= 0f || b.X < -30f || b.X > _width + 30f || b.Y < -30f || b.Y > _height + 30f)
            {
                b.Active = false;
                b.Owner = null;
                continue;
            }

            b.Vy += gravity * 0.08f * dt;
            b.X += b.Vx * dt;
            b.Y += b.Vy * dt;

            for (int m = _snowmen.Count - 1; m >= 0; m--)
            {
                Snowman target = _snowmen[m];
                if (target.IsHiddenWithWindow || ReferenceEquals(target, b.Owner)) continue;

                float smTop = target.BottomY - target.TotalHeight;
                if (Math.Abs(b.X - target.X) <= target.MaxRadius * 0.95f &&
                    b.Y >= smTop && b.Y <= target.BottomY)
                {
                    target.TiltVelocity += Math.Clamp(b.Vx * 0.0022f, -3.5f, 3.5f);
                    for (int s = 0; s < 5; s++)
                    {
                        SpawnSplashParticle(
                            b.X,
                            b.Y,
                            -b.Vx * 0.12f + ((float)_rng.NextDouble() - 0.5f) * 140f,
                            -60f - (float)_rng.NextDouble() * 110f);
                    }
                    b.Active = false;
                    b.Owner = null;
                    break;
                }
            }
        }

        for (int i = 0; i < MaxShellCasings; i++)
        {
            ref ShellCasing sc = ref _shellCasings[i];
            if (!sc.Active) continue;

            sc.Life -= dt;
            if (sc.Life <= 0f || sc.Y > _height + 20f)
            {
                sc.Active = false;
                continue;
            }

            sc.Vy += gravity * 0.65f * dt;
            sc.X += sc.Vx * dt;
            sc.Y += sc.Vy * dt;
            sc.Angle += sc.AngularVel * dt;
        }
    }

    private void UpdateScreenSplatters(float dt)
    {
        for (int i = _splatters.Count - 1; i >= 0; i--)
        {
            ScreenSplatter sp = _splatters[i];
            sp.Life -= dt;
            if (sp.Life <= 0f)
            {
                _splatters.RemoveAt(i);
                continue;
            }
            sp.SlideDistance += sp.SlideSpeed * dt;
            sp.Y += sp.SlideSpeed * 0.35f * dt;
        }
    }

    private static float sbOffsetSafe(float val) => float.IsNaN(val) ? 0f : val;
}
