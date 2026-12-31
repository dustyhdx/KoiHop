using System;
using System.Collections.Generic;
using UnityEngine;

namespace JungleMomentum.Physics
{
    public enum RampRiseDir
    {
        PosX,
        NegX,
        PosZ,
        NegZ
    }

    public enum MovementStateKind
    {
        Ground,
        Sprint,
        Air,
        Slide,
        WallRun,
        Slingshot
    }

    [Serializable]
    public struct ArenaBox
    {
        public string Id;
        public float MinX;
        public float MaxX;
        public float MinY;
        public float MaxY;
        public float MinZ;
        public float MaxZ;
        public bool WallRunnable;
        public float YawDeg;
    }

    [Serializable]
    public struct ArenaRamp
    {
        public string Id;
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;
        public float BaseY;
        public float TopY;
        public RampRiseDir RiseDir;
        public float YawDeg;
        public float BankAngleDeg;
    }

    [Serializable]
    public struct SpeedPole
    {
        public string Id;
        public float X;
        public float Y;
        public float Z;
        public float Height;
        public float Radius;
    }

    [Serializable]
    public struct LaunchPad
    {
        public string Id;
        public float X;
        public float Y;
        public float Z;
        public float Radius;
        public float ImpulseY;
        public float ImpulseX;
        public float ImpulseZ;
    }

    [Serializable]
    public struct BoundsRect
    {
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;
    }

    [Serializable]
    public class ArenaGeometry
    {
        public float BoundsHalfSize = 60f;
        public List<ArenaBox> Boxes = new List<ArenaBox>();
        public List<ArenaRamp> Ramps = new List<ArenaRamp>();
        public List<SpeedPole> Poles = new List<SpeedPole>();
        public List<LaunchPad> LaunchPads = new List<LaunchPad>();
        public bool HasFloorPlane = true;
        public bool WallRunnableBounds = true;
        public bool HasBoundsRect = false;
        public BoundsRect BoundsRect;
    }

    public struct PhysicsModifiers
    {
        public float GravityMultiplier;
        public float DownhillSlideAccelMultiplier;
        public float SlideFrictionMultiplier;
        public float GroundAccelMultiplier;
        public float GroundFrictionMultiplier;
        public float AirAccelMultiplier;
        public float ModelTurnRateRadPerSec;

        // Character build tradeoff multipliers (all default to 1f for exact unmodified parity)
        public float SprintSpeedMultiplier;
        public float ZeroStartAccelMultiplier;
        public float BrakingFrictionMultiplier;
        public float HighSpeedTurnControlMultiplier;
        public float BaseJumpForceMultiplier;
        public float AirControlMultiplier;
        public float AirDriftCarryMultiplier;
        public float FlatCoastDragMultiplier;
        public float UphillBleedMultiplier;
        public float PoleSlingshotSpeedMultiplier;
        public float PoleSlingshotUpMultiplier;
        public float WallRunMomentumMultiplier;
        public float WallKickGainMultiplier;
        public float WallCooldownMultiplier;
        public float LandingRecoveryMultiplier;

        public static PhysicsModifiers Default => new PhysicsModifiers
        {
            GravityMultiplier = 1f,
            DownhillSlideAccelMultiplier = 1f,
            SlideFrictionMultiplier = 1f,
            GroundAccelMultiplier = 1f,
            GroundFrictionMultiplier = 1f,
            AirAccelMultiplier = 1f,
            ModelTurnRateRadPerSec = 14f,
            SprintSpeedMultiplier = 1f,
            ZeroStartAccelMultiplier = 1f,
            BrakingFrictionMultiplier = 1f,
            HighSpeedTurnControlMultiplier = 1f,
            BaseJumpForceMultiplier = 1f,
            AirControlMultiplier = 1f,
            AirDriftCarryMultiplier = 1f,
            FlatCoastDragMultiplier = 1f,
            UphillBleedMultiplier = 1f,
            PoleSlingshotSpeedMultiplier = 1f,
            PoleSlingshotUpMultiplier = 1f,
            WallRunMomentumMultiplier = 1f,
            WallKickGainMultiplier = 1f,
            WallCooldownMultiplier = 1f,
            LandingRecoveryMultiplier = 1f
        };
    }

    public struct MovementInput
    {
        public float Forward; // -1 to 1
        public float Right;   // -1 to 1
        public bool JumpHeld;
        public bool JumpJustPressed;
        public bool CrouchHeld;
        public bool CrouchJustPressed;
        public bool SprintHeld;
        public bool LeanLeft;
        public bool LeanRight;
        public bool InteractJustPressed;
    }

    public struct MovementEvents
    {
        public bool Jumped;
        public bool Landed;
        public bool SprintStarted;
        public bool SprintStopped;
        public bool SlideStarted;
        public bool WallRunStarted;
        public bool WallJumped;
        public bool PoleSlingshot;
        public bool LaunchPadTriggered;
        public float ImpactSpeed;
        public float GravityAppliedThisStep;
    }

    public struct RampSample
    {
        public float Y;
        public float DownX;
        public float DownZ;
        public float SlopeSin;
    }

    [Serializable]
    public struct PlayerPhysicsState
    {
        public Vector3 Position; // feet center (y = ground level)
        public Vector3 Velocity;
        public float Yaw;        // radians, 0 looks toward +Z, positive rotates right (Unity convention)
        public float Pitch;      // radians, positive looks up
        public bool Grounded;
        public float CoyoteTimer;
        public float JumpBufferTimer;
        public float CapsuleHeight;
        public float EyeHeight;
        public bool IsSliding;
        public bool IsCrouching;
        public bool IsSprinting;
        public float SprintBlend;
        public int LeanDir;      // -1, 0, +1
        public float LeanOffset;
        public float CameraRollDeg;
        public float SlideBoostCooldown;
        public float FovPulse;
        public bool IsWallRunning;
        public Vector3 WallNormal;
        public int WallSide;     // -1 wall on left, +1 wall on right
        public float WallCooldown;
        public float PoleCooldown;
        public string LastPoleId;
        public string NearPoleId;
        public float SlingshotTimer;
        public float PeakSpeed;

        public MovementStateKind GetMovementStateKind()
        {
            if (SlingshotTimer > 0.05f) return MovementStateKind.Slingshot;
            if (IsWallRunning) return MovementStateKind.WallRun;
            if (IsSliding) return MovementStateKind.Slide;
            if (Grounded && IsSprinting && KinetaPhysics.HorizontalSpeed(Velocity) > KinetaPhysics.BaseWalkSpeed * 1.05f)
                return MovementStateKind.Sprint;
            return Grounded ? MovementStateKind.Ground : MovementStateKind.Air;
        }
    }

    /// <summary>
    /// Faithful 120 Hz C# port of Reference/physics.ts (Quake/Source + STRAFTAT + VHOLUME movement).
    /// Units: meters, seconds, radians (yaw/pitch), degrees (camera roll/FOV).
    /// </summary>
    public static class KinetaPhysics
    {
        public const float FixedTimestep = 1f / 120f;

        public const float Gravity = 22.0f;
        public const float BaseWalkSpeed = 7.5f;
        public const float GroundAccel = 14.0f;
        public const float GroundFriction = 6.0f;
        public const float StopSpeed = 1.8f;

        // Quake-style air strafing (zero air friction)
        public const float MaxAirWishSpeed = 3.2f;
        public const float AirAccel = 28.0f;

        // Jump & responsiveness
        public const float JumpForce = 8.6f;
        public const float CoyoteTime = 0.11f;
        public const float JumpBufferTime = 0.12f;

        // Hold-to-Sprint (Left Shift)
        public const float SprintSpeedMultiplier = 1.4f; // 10.5 m/s top sprint speed
        public const float SprintAccelMultiplier = 1.25f;
        public const float SprintFovBoostMax = 6.5f;
        public const float FovPulseMax = 12.0f;

        // Sliding & Crouch-Leaning
        public const float StandHeight = 1.8f;
        public const float CrouchHeight = 0.9f;
        public const float StandEyeOffset = 1.62f;
        public const float CrouchEyeOffset = 0.78f;
        public const float PlayerRadius = 0.42f;
        public const float SlideEntryMinSpeed = 5.8f;
        public const float SlideBoostSpeed = 14.2f;
        public const float SlideFriction = 0.95f;
        public const float SlideMinSpeed = 3.6f;
        public const float SlideDownhillAccel = 42.0f;
        public const float SlideMaxSpeed = 34.0f;
        public const float CrouchWalkSpeed = 4.2f;
        public const float LeanAngleDeg = 15.0f;
        public const float LeanHorizontalOffset = 0.42f;

        // Wall-Running & Wall-Jumping
        public const float WallDetectDist = 1.0f;
        public const float WallMinSpeed = 5.0f;
        public const float WallFallClamp = -1.5f;
        public const float WallEntrySpeedMult = 1.15f;
        public const float WallJumpOutward = 11.5f;
        public const float WallJumpUp = 8.8f;
        public const float WallTiltDeg = 12.0f;
        public const float WallCooldownDuration = 0.24f;

        // Kinetic Speed Poles (3D directional aim + upward climb)
        public const float PoleInteractRadius = 5.5f;
        public const float PoleSlingshotMult = 1.18f;
        public const float PoleSlingshotMinSpeed = 16.5f;
        public const float PoleSlingshotMaxSpeed = 22.0f;
        public const float PoleSlingshotUp = 9.2f;
        public const float PoleSlingshotUpAssist = 6.2f;
        public const float PoleSlingshotMaxUp = 21.0f;
        public const float PoleCooldownDuration = 0.45f;
        public const float PoleChainDebounce = 0.08f;

        // Anti-Cheese Max Velocity Cap (deterministic horizontal ceiling + smooth top 4 m/s soft-drag + vertical clamps)
        public const float SoftSpeedCapStart = 32.0f;
        public const float MaxHorizontalSpeedHardCap = 36.0f;
        public const float SoftSpeedCapDragRate = 4.5f;
        public const float MaxVerticalLaunchSpeed = 23.0f;
        public const float TerminalFallSpeed = -42.0f;

        /// <summary>
        /// Deterministic anti-cheese velocity cap: applies smooth quadratic soft-drag across the top 4 m/s
        /// (32..36 m/s), enforces the 36.0 m/s horizontal hard ceiling, and clamps vertical launch/fall speed.
        /// </summary>
        public static void ApplyVelocityCaps(ref Vector3 vel, float dt)
        {
            float hSpeed = HorizontalSpeed(vel);
            if (hSpeed > SoftSpeedCapStart)
            {
                float band = MaxHorizontalSpeedHardCap - SoftSpeedCapStart;
                float excess = hSpeed - SoftSpeedCapStart;
                float t = Mathf.Clamp01(excess / band);
                float dragDrop = excess * (SoftSpeedCapDragRate * (0.35f + 0.65f * t * t)) * Mathf.Max(0f, dt);
                float newSpeed = Mathf.Max(SoftSpeedCapStart, hSpeed - dragDrop);
                if (newSpeed > MaxHorizontalSpeedHardCap)
                    newSpeed = MaxHorizontalSpeedHardCap;

                float scale = newSpeed / hSpeed;
                vel.x *= scale;
                vel.z *= scale;
            }

            if (vel.y > MaxVerticalLaunchSpeed)
                vel.y = MaxVerticalLaunchSpeed;
            else if (vel.y < TerminalFallSpeed)
                vel.y = TerminalFallSpeed;
        }

        public static PlayerPhysicsState CreateInitialPlayerState(Vector3 spawnPos, float yaw = 0f)
        {
            return new PlayerPhysicsState
            {
                Position = spawnPos,
                Velocity = Vector3.zero,
                Yaw = yaw,
                Pitch = 0f,
                Grounded = true,
                CoyoteTimer = CoyoteTime,
                JumpBufferTimer = 0f,
                CapsuleHeight = StandHeight,
                EyeHeight = StandEyeOffset,
                IsSliding = false,
                IsCrouching = false,
                IsSprinting = false,
                SprintBlend = 0f,
                LeanDir = 0,
                LeanOffset = 0f,
                CameraRollDeg = 0f,
                SlideBoostCooldown = 0f,
                FovPulse = 0f,
                IsWallRunning = false,
                WallNormal = Vector3.zero,
                WallSide = 0,
                WallCooldown = 0f,
                PoleCooldown = 0f,
                LastPoleId = null,
                NearPoleId = null,
                SlingshotTimer = 0f,
                PeakSpeed = 0f
            };
        }

        public static float HorizontalSpeed(Vector3 v)
        {
            return Mathf.Sqrt(v.x * v.x + v.z * v.z);
        }

        public static Vector3 ForwardFromYaw(float yaw)
        {
            return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        }

        public static Vector3 RightFromYaw(float yaw)
        {
            return new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
        }

        public static void ComputeWishDir(float yaw, float forward, float right, out float wishX, out float wishZ, out float mag)
        {
            float fwdX = Mathf.Sin(yaw);
            float fwdZ = Mathf.Cos(yaw);
            float rightX = Mathf.Cos(yaw);
            float rightZ = -Mathf.Sin(yaw);

            float wx = fwdX * forward + rightX * right;
            float wz = fwdZ * forward + rightZ * right;
            float len = Mathf.Sqrt(wx * wx + wz * wz);
            if (len < 1e-6f)
            {
                wishX = 0f;
                wishZ = 0f;
                mag = 0f;
                return;
            }

            wishX = wx / len;
            wishZ = wz / len;
            mag = Mathf.Min(len, 1f);
        }

        public static void ApplyGroundFriction(ref Vector3 vel, float friction, float dt)
        {
            float speed = HorizontalSpeed(vel);
            if (speed < 0.001f)
            {
                vel.x = 0f;
                vel.z = 0f;
                return;
            }

            float control = speed < StopSpeed ? StopSpeed : speed;
            float drop = control * friction * dt;
            float newSpeed = Mathf.Max(speed - drop, 0f);
            float scale = newSpeed / speed;
            vel.x *= scale;
            vel.z *= scale;
        }

        public static void AccelerateGround(ref Vector3 vel, float wishDirX, float wishDirZ, float wishSpeed, float accel, float dt)
        {
            float currentSpeed = vel.x * wishDirX + vel.z * wishDirZ;
            float addSpeed = wishSpeed - currentSpeed;
            if (addSpeed <= 0f) return;

            float accelSpeed = accel * wishSpeed * dt;
            if (accelSpeed > addSpeed) accelSpeed = addSpeed;
            vel.x += wishDirX * accelSpeed;
            vel.z += wishDirZ * accelSpeed;
        }

        public static void AccelerateAir(ref Vector3 vel, float wishDirX, float wishDirZ, float wishSpeed, float airAccel, float dt, float maxAirWishSpeed = MaxAirWishSpeed)
        {
            float clampedWish = Mathf.Clamp(wishSpeed, 0f, maxAirWishSpeed);
            float currentSpeed = vel.x * wishDirX + vel.z * wishDirZ;
            float addSpeed = clampedWish - currentSpeed;
            if (addSpeed <= 0f) return;

            float accelSpeed = Mathf.Min(addSpeed, airAccel * clampedWish * dt);
            vel.x += wishDirX * accelSpeed;
            vel.z += wishDirZ * accelSpeed;
        }

        public static void WorldToLocalXZ(
            float wx,
            float wz,
            float cx,
            float cz,
            float cosY,
            float sinY,
            out float lx,
            out float lz)
        {
            float dx = wx - cx;
            float dz = wz - cz;
            lx = dx * cosY - dz * sinY;
            lz = dx * sinY + dz * cosY;
        }

        public static void LocalDirToWorldXZ(
            float lx,
            float lz,
            float cosY,
            float sinY,
            out float wx,
            out float wz)
        {
            wx = lx * cosY + lz * sinY;
            wz = -lx * sinY + lz * cosY;
        }

        private static RampSample EvaluateRampSurfaceLocal(
            in ArenaRamp r,
            float lx,
            float lz,
            float hx,
            float hz,
            float cosY,
            float sinY)
        {
            float t;
            float run;
            float localDownX = 0f;
            float localDownZ = 0f;
            float crossPos;
            bool crossIsX;

            switch (r.RiseDir)
            {
                case RampRiseDir.PosX:
                    run = Mathf.Max(0.0001f, hx * 2f);
                    t = (lx + hx) / run;
                    localDownX = -1f;
                    crossPos = lz;
                    crossIsX = false;
                    break;
                case RampRiseDir.NegX:
                    run = Mathf.Max(0.0001f, hx * 2f);
                    t = (hx - lx) / run;
                    localDownX = 1f;
                    crossPos = lz;
                    crossIsX = false;
                    break;
                case RampRiseDir.PosZ:
                    run = Mathf.Max(0.0001f, hz * 2f);
                    t = (lz + hz) / run;
                    localDownZ = -1f;
                    crossPos = lx;
                    crossIsX = true;
                    break;
                default: // NegZ
                    run = Mathf.Max(0.0001f, hz * 2f);
                    t = (hz - lz) / run;
                    localDownZ = 1f;
                    crossPos = lx;
                    crossIsX = true;
                    break;
            }

            t = Mathf.Clamp01(t);
            float rise = r.TopY - r.BaseY;
            float bankTan = Mathf.Abs(r.BankAngleDeg) > 0.001f ? Mathf.Tan(r.BankAngleDeg * Mathf.Deg2Rad) : 0f;
            float y = r.BaseY + t * rise + crossPos * bankTan;

            float gradX = localDownX * (rise / run);
            float gradZ = localDownZ * (rise / run);
            if (bankTan != 0f)
            {
                if (crossIsX) gradX -= bankTan;
                else gradZ -= bankTan;
            }

            float gradMag = Mathf.Sqrt(gradX * gradX + gradZ * gradZ);
            float finalLocalDownX;
            float finalLocalDownZ;
            float slopeSin;
            if (gradMag > 1e-5f)
            {
                finalLocalDownX = gradX / gradMag;
                finalLocalDownZ = gradZ / gradMag;
                slopeSin = gradMag / Mathf.Sqrt(1f + gradMag * gradMag);
            }
            else
            {
                finalLocalDownX = localDownX;
                finalLocalDownZ = localDownZ;
                slopeSin = rise / Mathf.Sqrt(run * run + rise * rise);
            }

            LocalDirToWorldXZ(finalLocalDownX, finalLocalDownZ, cosY, sinY, out float downX, out float downZ);
            return new RampSample
            {
                Y = y,
                DownX = downX,
                DownZ = downZ,
                SlopeSin = slopeSin
            };
        }

        public static RampSample EvaluateRampSurface(in ArenaRamp r, float x, float z)
        {
            if (Mathf.Abs(r.YawDeg) < 0.001f && Mathf.Abs(r.BankAngleDeg) < 0.001f)
            {
                float t;
                float run;
                float downX = 0f;
                float downZ = 0f;

                switch (r.RiseDir)
                {
                    case RampRiseDir.PosX:
                        run = Mathf.Max(0.0001f, r.MaxX - r.MinX);
                        t = (x - r.MinX) / run;
                        downX = -1f;
                        break;
                    case RampRiseDir.NegX:
                        run = Mathf.Max(0.0001f, r.MaxX - r.MinX);
                        t = (r.MaxX - x) / run;
                        downX = 1f;
                        break;
                    case RampRiseDir.PosZ:
                        run = Mathf.Max(0.0001f, r.MaxZ - r.MinZ);
                        t = (z - r.MinZ) / run;
                        downZ = -1f;
                        break;
                    default: // NegZ
                        run = Mathf.Max(0.0001f, r.MaxZ - r.MinZ);
                        t = (r.MaxZ - z) / run;
                        downZ = 1f;
                        break;
                }

                t = Mathf.Clamp01(t);
                float rise = r.TopY - r.BaseY;
                float y = r.BaseY + t * rise;
                float slopeSin = rise / Mathf.Sqrt(run * run + rise * rise);

                return new RampSample
                {
                    Y = y,
                    DownX = downX,
                    DownZ = downZ,
                    SlopeSin = slopeSin
                };
            }

            float cx = 0.5f * (r.MinX + r.MaxX);
            float cz = 0.5f * (r.MinZ + r.MaxZ);
            float hx = Mathf.Max(0.0001f, 0.5f * (r.MaxX - r.MinX));
            float hz = Mathf.Max(0.0001f, 0.5f * (r.MaxZ - r.MinZ));
            float rad = r.YawDeg * Mathf.Deg2Rad;
            float cosY = Mathf.Cos(rad);
            float sinY = Mathf.Sin(rad);
            WorldToLocalXZ(x, z, cx, cz, cosY, sinY, out float lx, out float lz);
            return EvaluateRampSurfaceLocal(in r, lx, lz, hx, hz, cosY, sinY);
        }

        public static bool SampleRampAt(float x, float z, List<ArenaRamp> ramps, out RampSample best)
        {
            best = default;
            if (ramps == null || ramps.Count == 0) return false;

            bool found = false;
            for (int i = 0; i < ramps.Count; i++)
            {
                ArenaRamp r = ramps[i];
                RampSample surf;
                if (Mathf.Abs(r.YawDeg) < 0.001f)
                {
                    if (x < r.MinX || x > r.MaxX || z < r.MinZ || z > r.MaxZ) continue;
                    surf = EvaluateRampSurface(in r, x, z);
                }
                else
                {
                    float cx = 0.5f * (r.MinX + r.MaxX);
                    float cz = 0.5f * (r.MinZ + r.MaxZ);
                    float hx = Mathf.Max(0.0001f, 0.5f * (r.MaxX - r.MinX));
                    float hz = Mathf.Max(0.0001f, 0.5f * (r.MaxZ - r.MinZ));
                    float rad = r.YawDeg * Mathf.Deg2Rad;
                    float cosY = Mathf.Cos(rad);
                    float sinY = Mathf.Sin(rad);
                    WorldToLocalXZ(x, z, cx, cz, cosY, sinY, out float lx, out float lz);
                    if (lx < -hx || lx > hx || lz < -hz || lz > hz) continue;
                    surf = EvaluateRampSurfaceLocal(in r, lx, lz, hx, hz, cosY, sinY);
                }
                if (!found || surf.Y > best.Y)
                {
                    best = surf;
                    found = true;
                }
            }
            return found;
        }

        private static bool SampleRampForVertical(
            float x,
            float z,
            float radius,
            float footY,
            float climbMargin,
            List<ArenaRamp> ramps,
            out RampSample best)
        {
            best = default;
            if (ramps == null || ramps.Count == 0) return false;

            bool found = false;
            for (int i = 0; i < ramps.Count; i++)
            {
                ArenaRamp r = ramps[i];
                RampSample surf;
                if (Mathf.Abs(r.YawDeg) < 0.001f)
                {
                    if (x + radius <= r.MinX || x - radius >= r.MaxX || z + radius <= r.MinZ || z - radius >= r.MaxZ)
                        continue;

                    float clampedX = Mathf.Clamp(x, r.MinX, r.MaxX);
                    float clampedZ = Mathf.Clamp(z, r.MinZ, r.MaxZ);
                    surf = EvaluateRampSurface(in r, clampedX, clampedZ);
                }
                else
                {
                    float cx = 0.5f * (r.MinX + r.MaxX);
                    float cz = 0.5f * (r.MinZ + r.MaxZ);
                    float hx = Mathf.Max(0.0001f, 0.5f * (r.MaxX - r.MinX));
                    float hz = Mathf.Max(0.0001f, 0.5f * (r.MaxZ - r.MinZ));
                    float rad = r.YawDeg * Mathf.Deg2Rad;
                    float cosY = Mathf.Cos(rad);
                    float sinY = Mathf.Sin(rad);
                    WorldToLocalXZ(x, z, cx, cz, cosY, sinY, out float lx, out float lz);
                    if (lx + radius <= -hx || lx - radius >= hx || lz + radius <= -hz || lz - radius >= hz)
                        continue;

                    float clampedLx = Mathf.Clamp(lx, -hx, hx);
                    float clampedLz = Mathf.Clamp(lz, -hz, hz);
                    surf = EvaluateRampSurfaceLocal(in r, clampedLx, clampedLz, hx, hz, cosY, sinY);
                }

                if (footY < surf.Y - climbMargin) continue;

                if (!found || surf.Y > best.Y)
                {
                    best = surf;
                    found = true;
                }
            }
            return found;
        }

        private static bool HasCeilingClearance(Vector3 pos, List<ArenaBox> boxes)
        {
            if (boxes == null || boxes.Count == 0) return true;
            float r = PlayerRadius * 0.9f;
            float headY = pos.y + StandHeight;
            for (int i = 0; i < boxes.Count; i++)
            {
                ArenaBox b = boxes[i];
                bool insideXZ;
                if (Mathf.Abs(b.YawDeg) < 0.001f)
                {
                    insideXZ = pos.x + r > b.MinX && pos.x - r < b.MaxX && pos.z + r > b.MinZ && pos.z - r < b.MaxZ;
                }
                else
                {
                    float cx = 0.5f * (b.MinX + b.MaxX);
                    float cz = 0.5f * (b.MinZ + b.MaxZ);
                    float hx = 0.5f * (b.MaxX - b.MinX);
                    float hz = 0.5f * (b.MaxZ - b.MinZ);
                    float rad = b.YawDeg * Mathf.Deg2Rad;
                    WorldToLocalXZ(pos.x, pos.z, cx, cz, Mathf.Cos(rad), Mathf.Sin(rad), out float lx, out float lz);
                    insideXZ = lx + r > -hx && lx - r < hx && lz + r > -hz && lz - r < hz;
                }

                if (insideXZ && b.MinY >= pos.y + 0.5f && b.MinY < headY)
                    return false;
            }
            return true;
        }

        private static bool ProbeWallDirection(
            Vector3 pos,
            float dirX,
            float dirZ,
            float probeY,
            float dist,
            ArenaGeometry arena,
            out Vector3 normal)
        {
            float px = pos.x + dirX * dist;
            float pz = pos.z + dirZ * dist;

            if (arena.WallRunnableBounds)
            {
                float minX = arena.HasBoundsRect ? arena.BoundsRect.MinX : -arena.BoundsHalfSize;
                float maxX = arena.HasBoundsRect ? arena.BoundsRect.MaxX : arena.BoundsHalfSize;
                float minZ = arena.HasBoundsRect ? arena.BoundsRect.MinZ : -arena.BoundsHalfSize;
                float maxZ = arena.HasBoundsRect ? arena.BoundsRect.MaxZ : arena.BoundsHalfSize;

                if (px >= maxX) { normal = new Vector3(-1f, 0f, 0f); return true; }
                if (px <= minX) { normal = new Vector3(1f, 0f, 0f); return true; }
                if (pz >= maxZ) { normal = new Vector3(0f, 0f, -1f); return true; }
                if (pz <= minZ) { normal = new Vector3(0f, 0f, 1f); return true; }
            }

            if (arena.Boxes != null)
            {
                for (int i = 0; i < arena.Boxes.Count; i++)
                {
                    ArenaBox b = arena.Boxes[i];
                    if (!b.WallRunnable) continue;
                    if (probeY < b.MinY + 0.2f || probeY > b.MaxY - 0.1f) continue;

                    if (Mathf.Abs(b.YawDeg) < 0.001f)
                    {
                        if (px >= b.MinX && px <= b.MaxX && pz >= b.MinZ && pz <= b.MaxZ)
                        {
                            float dxMin = Mathf.Abs(pos.x - b.MinX);
                            float dxMax = Mathf.Abs(pos.x - b.MaxX);
                            float dzMin = Mathf.Abs(pos.z - b.MinZ);
                            float dzMax = Mathf.Abs(pos.z - b.MaxZ);
                            float minD = Mathf.Min(Mathf.Min(dxMin, dxMax), Mathf.Min(dzMin, dzMax));
                            if (minD == dxMin) normal = new Vector3(-1f, 0f, 0f);
                            else if (minD == dxMax) normal = new Vector3(1f, 0f, 0f);
                            else if (minD == dzMin) normal = new Vector3(0f, 0f, -1f);
                            else normal = new Vector3(0f, 0f, 1f);
                            return true;
                        }
                    }
                    else
                    {
                        float cx = 0.5f * (b.MinX + b.MaxX);
                        float cz = 0.5f * (b.MinZ + b.MaxZ);
                        float hx = 0.5f * (b.MaxX - b.MinX);
                        float hz = 0.5f * (b.MaxZ - b.MinZ);
                        float rad = b.YawDeg * Mathf.Deg2Rad;
                        float cosY = Mathf.Cos(rad);
                        float sinY = Mathf.Sin(rad);
                        WorldToLocalXZ(px, pz, cx, cz, cosY, sinY, out float plx, out float plz);
                        if (plx >= -hx && plx <= hx && plz >= -hz && plz <= hz)
                        {
                            WorldToLocalXZ(pos.x, pos.z, cx, cz, cosY, sinY, out float lx, out float lz);
                            float dxMin = Mathf.Abs(lx - (-hx));
                            float dxMax = Mathf.Abs(lx - hx);
                            float dzMin = Mathf.Abs(lz - (-hz));
                            float dzMax = Mathf.Abs(lz - hz);
                            float minD = Mathf.Min(Mathf.Min(dxMin, dxMax), Mathf.Min(dzMin, dzMax));
                            float nlx = 0f, nlz = 0f;
                            if (minD == dxMin) nlx = -1f;
                            else if (minD == dxMax) nlx = 1f;
                            else if (minD == dzMin) nlz = -1f;
                            else nlz = 1f;
                            LocalDirToWorldXZ(nlx, nlz, cosY, sinY, out float nwx, out float nwz);
                            normal = new Vector3(nwx, 0f, nwz);
                            return true;
                        }
                    }
                }
            }

            normal = Vector3.zero;
            return false;
        }

        private static bool DetectWallRunSurface(
            Vector3 pos,
            float yaw,
            float capsuleHeight,
            ArenaGeometry arena,
            bool hasPrevWall,
            Vector3 prevWallNormal,
            int prevWallSide,
            out int side,
            out Vector3 normal)
        {
            float rightX = Mathf.Cos(yaw);
            float rightZ = -Mathf.Sin(yaw);
            float probeY = pos.y + capsuleHeight * 0.55f;
            float dist = PlayerRadius + WallDetectDist;

            // Check right (+1) then left (-1) perpendicular to camera yaw
            if (ProbeWallDirection(pos, rightX, rightZ, probeY, dist, arena, out normal))
            {
                side = 1;
                return true;
            }
            if (ProbeWallDirection(pos, -rightX, -rightZ, probeY, dist, arena, out normal))
            {
                side = -1;
                return true;
            }

            // Fallback while already wall-running: probe directly into the active wall normal
            if (hasPrevWall && (prevWallNormal.x != 0f || prevWallNormal.z != 0f))
            {
                if (ProbeWallDirection(pos, -prevWallNormal.x, -prevWallNormal.z, probeY, dist + 0.12f, arena, out normal))
                {
                    float rightDotWall = rightX * -normal.x + rightZ * -normal.z;
                    side = Mathf.Abs(rightDotWall) > 0.12f
                        ? (rightDotWall >= 0f ? 1 : -1)
                        : (prevWallSide == -1 ? -1 : 1);
                    return true;
                }
            }

            side = 0;
            normal = Vector3.zero;
            return false;
        }

        private static bool FindNearestPole(Vector3 pos, List<SpeedPole> poles, out SpeedPole closest)
        {
            closest = default;
            if (poles == null || poles.Count == 0) return false;

            bool found = false;
            float bestDistSq = PoleInteractRadius * PoleInteractRadius;
            for (int i = 0; i < poles.Count; i++)
            {
                SpeedPole p = poles[i];
                if (pos.y < p.Y - 3.5f || pos.y > p.Y + p.Height + 3.5f) continue;
                float dx = pos.x - p.X;
                float dz = pos.z - p.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    closest = p;
                    found = true;
                }
            }
            return found;
        }

        public static MovementEvents Step(
            ref PlayerPhysicsState state,
            in MovementInput input,
            ArenaGeometry arena,
            float rawDt)
        {
            return Step(ref state, in input, arena, rawDt, PhysicsModifiers.Default);
        }

        public static MovementEvents Step(
            ref PlayerPhysicsState state,
            in MovementInput input,
            ArenaGeometry arena,
            float rawDt,
            in PhysicsModifiers mods)
        {
            float dt = Mathf.Clamp(rawDt, 0.0001f, 0.05f);
            MovementEvents events = default;

            // Cooldowns & timers
            state.SlideBoostCooldown = Mathf.Max(0f, state.SlideBoostCooldown - dt);
            state.WallCooldown = Mathf.Max(0f, state.WallCooldown - dt);
            state.PoleCooldown = Mathf.Max(0f, state.PoleCooldown - dt);
            state.SlingshotTimer = Mathf.Max(0f, state.SlingshotTimer - dt);
            state.FovPulse *= Mathf.Exp(-7.5f * dt);
            if (state.FovPulse < 0.05f) state.FovPulse = 0f;

            if (input.JumpJustPressed)
                state.JumpBufferTimer = JumpBufferTime;
            else
                state.JumpBufferTimer = Mathf.Max(0f, state.JumpBufferTimer - dt);

            if (state.Grounded)
                state.CoyoteTimer = CoyoteTime;
            else
                state.CoyoteTimer = Mathf.Max(0f, state.CoyoteTimer - dt);

            ComputeWishDir(state.Yaw, input.Forward, input.Right, out float wishX, out float wishZ, out float wishMag);
            float prevSpeed = HorizontalSpeed(state.Velocity);

            // Sanitize optional modifier fields in case a caller created a partial struct with 0f defaults
            float sprintSpeedMod = mods.SprintSpeedMultiplier > 0f ? mods.SprintSpeedMultiplier : 1f;
            float zeroStartMod = mods.ZeroStartAccelMultiplier > 0f ? mods.ZeroStartAccelMultiplier : 1f;
            float brakingMod = mods.BrakingFrictionMultiplier > 0f ? mods.BrakingFrictionMultiplier : 1f;
            float turnControlMod = mods.HighSpeedTurnControlMultiplier > 0f ? mods.HighSpeedTurnControlMultiplier : 1f;
            float baseJumpMod = mods.BaseJumpForceMultiplier > 0f ? mods.BaseJumpForceMultiplier : 1f;
            float airControlMod = mods.AirControlMultiplier > 0f ? mods.AirControlMultiplier : 1f;
            float airCarryMod = mods.AirDriftCarryMultiplier > 0f ? mods.AirDriftCarryMultiplier : 1f;
            float flatCoastMod = mods.FlatCoastDragMultiplier > 0f ? mods.FlatCoastDragMultiplier : 1f;
            float uphillBleedMod = mods.UphillBleedMultiplier > 0f ? mods.UphillBleedMultiplier : 1f;
            float poleSpeedMod = mods.PoleSlingshotSpeedMultiplier > 0f ? mods.PoleSlingshotSpeedMultiplier : 1f;
            float poleUpMod = mods.PoleSlingshotUpMultiplier > 0f ? mods.PoleSlingshotUpMultiplier : 1f;
            float wallMomentumMod = mods.WallRunMomentumMultiplier > 0f ? mods.WallRunMomentumMultiplier : 1f;
            float wallKickMod = mods.WallKickGainMultiplier > 0f ? mods.WallKickGainMultiplier : 1f;
            float wallCooldownMod = mods.WallCooldownMultiplier > 0f ? mods.WallCooldownMultiplier : 1f;
            float landingRecoveryMod = mods.LandingRecoveryMultiplier > 0f ? mods.LandingRecoveryMultiplier : 1f;

            // 1. Speed Poles / Kinetic Rails (VHOLUME — 3D directional launch along yaw + pitch, clamped within global cap)
            bool hasNearPole = FindNearestPole(state.Position, arena.Poles, out SpeedPole nearPole);
            state.NearPoleId = hasNearPole ? nearPole.Id : null;
            bool samePoleReady = state.PoleCooldown <= 0f;
            bool differentPoleReady =
                hasNearPole &&
                nearPole.Id != state.LastPoleId &&
                state.PoleCooldown <= PoleCooldownDuration - PoleChainDebounce;
            bool poleReady = samePoleReady || differentPoleReady;
            bool wantsPole =
                input.InteractJustPressed ||
                ((input.JumpJustPressed || state.JumpBufferTimer > 0f) && !state.Grounded && !state.IsWallRunning);

            if (hasNearPole && poleReady && wantsPole)
            {
                float cosPitch = Mathf.Cos(state.Pitch);
                float aimX = Mathf.Sin(state.Yaw) * cosPitch;
                float aimY = Mathf.Sin(state.Pitch);
                float aimZ = Mathf.Cos(state.Yaw) * cosPitch;

                float poleMaxSpd = Mathf.Min(MaxHorizontalSpeedHardCap, PoleSlingshotMaxSpeed * poleSpeedMod);
                float poleMinSpd = PoleSlingshotMinSpeed * poleSpeedMod;
                float poleMult = PoleSlingshotMult * Mathf.Lerp(1f, poleSpeedMod, 0.5f);
                float launchSpeed = Mathf.Min(
                    poleMaxSpd,
                    Mathf.Max(prevSpeed * poleMult, poleMinSpd));
                state.Velocity.x = aimX * launchSpeed;
                state.Velocity.z = aimZ * launchSpeed;

                float minUp = state.Pitch >= -0.05f ? PoleSlingshotUp * poleUpMod : 3.5f;
                float directedUp = aimY * launchSpeed + PoleSlingshotUpAssist * poleUpMod;
                float maxPoleUp = Mathf.Min(MaxVerticalLaunchSpeed, PoleSlingshotMaxUp * poleUpMod);
                state.Velocity.y = Mathf.Min(maxPoleUp, Mathf.Max(directedUp, minUp));

                state.Grounded = false;
                state.IsSliding = false;
                state.IsWallRunning = false;
                state.CoyoteTimer = 0f;
                state.JumpBufferTimer = 0f;
                state.PoleCooldown = PoleCooldownDuration;
                state.LastPoleId = nearPole.Id;
                state.SlingshotTimer = 0.45f;
                state.FovPulse = Mathf.Max(state.FovPulse, FovPulseMax);
                events.PoleSlingshot = true;
            }

            // 2. Crouch / Slide state & capsule height (1.8m <-> 0.9m)
            bool wantsCrouch = input.CrouchHeld;
            bool canStand = HasCeilingClearance(state.Position, arena.Boxes);
            bool hasRampUnderFeet = SampleRampAt(state.Position.x, state.Position.z, arena.Ramps, out RampSample rampUnderFeet);
            bool movingDownhillOnRamp =
                hasRampUnderFeet &&
                (state.Velocity.x * rampUnderFeet.DownX + state.Velocity.z * rampUnderFeet.DownZ >= -0.25f ||
                 wishX * rampUnderFeet.DownX + wishZ * rampUnderFeet.DownZ > 0.15f);
            float preSlideSpeed = HorizontalSpeed(state.Velocity);

            if (wantsCrouch || !canStand)
            {
                if (state.Grounded &&
                    !state.IsSliding &&
                    ((!state.IsCrouching && preSlideSpeed >= SlideEntryMinSpeed) ||
                     (wantsCrouch && movingDownhillOnRamp && preSlideSpeed >= 2.0f)))
                {
                    state.IsSliding = true;
                    events.SlideStarted = true;
                    float dirX = preSlideSpeed > 0.1f ? state.Velocity.x / preSlideSpeed : Mathf.Sin(state.Yaw);
                    float dirZ = preSlideSpeed > 0.1f ? state.Velocity.z / preSlideSpeed : Mathf.Cos(state.Yaw);
                    float slideSpeed = state.SlideBoostCooldown <= 0f
                        ? Mathf.Min(SlideMaxSpeed, Mathf.Max(preSlideSpeed * 1.12f, SlideBoostSpeed))
                        : preSlideSpeed;
                    state.Velocity.x = dirX * slideSpeed;
                    state.Velocity.z = dirZ * slideSpeed;
                    state.SlideBoostCooldown = 0.35f;
                }
                state.IsCrouching = true;
                state.CapsuleHeight = CrouchHeight;
            }
            else
            {
                state.IsCrouching = false;
                state.IsSliding = false;
                state.CapsuleHeight = StandHeight;
            }

            if (state.IsSliding &&
                (!state.Grounded || (!movingDownhillOnRamp && HorizontalSpeed(state.Velocity) < SlideMinSpeed)))
            {
                state.IsSliding = false;
            }

            // 3. Hold-to-Sprint state (Left Shift)
            bool wasSprinting = state.IsSprinting;
            bool nowSprinting = input.SprintHeld && state.Grounded && !state.IsCrouching && !state.IsSliding && wishMag > 0.05f;
            state.IsSprinting = nowSprinting;
            if (nowSprinting && !wasSprinting)
                events.SprintStarted = true;
            else if (!nowSprinting && wasSprinting)
                events.SprintStopped = true;

            float sprintTarget = nowSprinting ? 1f : 0f;
            float sprintRate = nowSprinting ? 8.5f : 6.0f;
            state.SprintBlend = Mathf.Lerp(state.SprintBlend, sprintTarget, 1f - Mathf.Exp(-sprintRate * dt));
            if (state.SprintBlend < 0.001f) state.SprintBlend = 0f;

            // 4. Crouch-Leaning (Q / E while crouching or sliding)
            int targetLean = 0;
            if (state.IsCrouching || state.IsSliding)
            {
                if (input.LeanLeft && !input.LeanRight) targetLean = -1;
                else if (input.LeanRight && !input.LeanLeft) targetLean = 1;
            }
            state.LeanDir = targetLean;
            float targetLeanOffset = targetLean * LeanHorizontalOffset;
            state.LeanOffset += (targetLeanOffset - state.LeanOffset) * (1f - Mathf.Exp(-16f * dt));

            // 5. Wall-Running detection (in air)
            bool wasWallRunning = state.IsWallRunning;
            Vector3 prevWallNormal = wasWallRunning ? state.WallNormal : Vector3.zero;
            int prevWallSide = wasWallRunning ? state.WallSide : 0;
            state.IsWallRunning = false;
            state.WallSide = 0;

            if (!state.Grounded && state.WallCooldown <= 0f && !state.IsCrouching)
            {
                bool wallHit = DetectWallRunSurface(
                    state.Position,
                    state.Yaw,
                    state.CapsuleHeight,
                    arena,
                    wasWallRunning,
                    prevWallNormal,
                    prevWallSide,
                    out int hitSide,
                    out Vector3 hitNormal);

                float hSpeed = HorizontalSpeed(state.Velocity);
                if (wallHit && hSpeed >= WallMinSpeed && input.Forward >= 0f)
                {
                    float dotN = state.Velocity.x * hitNormal.x + state.Velocity.z * hitNormal.z;
                    float tanX = state.Velocity.x - hitNormal.x * dotN;
                    float tanZ = state.Velocity.z - hitNormal.z * dotN;
                    float tanLen = Mathf.Sqrt(tanX * tanX + tanZ * tanZ);
                    if (tanLen >= WallMinSpeed * 0.65f)
                    {
                        state.IsWallRunning = true;
                        state.WallNormal = hitNormal;
                        state.WallSide = hitSide;

                        if (!wasWallRunning)
                        {
                            events.WallRunStarted = true;
                            float entryMult = WallEntrySpeedMult * wallMomentumMod;
                            float entryFloor = 11.5f * wallMomentumMod;
                            float boosted = Mathf.Min(MaxHorizontalSpeedHardCap, Mathf.Max(tanLen * entryMult, entryFloor));
                            state.Velocity.x = (tanX / tanLen) * boosted;
                            state.Velocity.z = (tanZ / tanLen) * boosted;
                        }
                        else if (dotN > 0f && dotN < 4.5f)
                        {
                            state.Velocity.x = tanX;
                            state.Velocity.z = tanZ;
                        }

                        float wallClamp = WallFallClamp / Mathf.Max(0.75f, wallMomentumMod);
                        if (state.Velocity.y < wallClamp)
                            state.Velocity.y = wallClamp;
                    }
                }
            }

            // 6. Jump / Wall-Jump execution
            if (state.JumpBufferTimer > 0f)
            {
                if (state.IsWallRunning)
                {
                    state.Velocity.x += state.WallNormal.x * (WallJumpOutward * wallKickMod);
                    state.Velocity.z += state.WallNormal.z * (WallJumpOutward * wallKickMod);
                    if (wallKickMod > 1.001f)
                    {
                        float chainFwdBoost = (wallKickMod - 1f) * 8.5f;
                        state.Velocity.x += Mathf.Sin(state.Yaw) * chainFwdBoost;
                        state.Velocity.z += Mathf.Cos(state.Yaw) * chainFwdBoost;
                    }
                    state.Velocity.y = WallJumpUp * Mathf.Lerp(1f, wallKickMod, 0.45f);
                    state.IsWallRunning = false;
                    state.WallCooldown = WallCooldownDuration * wallCooldownMod;
                    state.JumpBufferTimer = 0f;
                    state.CoyoteTimer = 0f;
                    state.FovPulse = Mathf.Max(state.FovPulse, 6.0f);
                    events.WallJumped = true;
                }
                else if (state.CoyoteTimer > 0f)
                {
                    state.Velocity.y = JumpForce * baseJumpMod;
                    state.Grounded = false;
                    state.IsSliding = false;
                    state.CoyoteTimer = 0f;
                    state.JumpBufferTimer = 0f;
                    events.Jumped = true;
                }
            }

            // 7. Ground / Slide / Air Horizontal Acceleration & Gravity
            bool hasRampSample = SampleRampAt(state.Position.x, state.Position.z, arena.Ramps, out RampSample rampSample);

            if (state.Grounded)
            {
                if (state.IsSliding)
                {
                    float downDot = hasRampSample
                        ? state.Velocity.x * rampSample.DownX + state.Velocity.z * rampSample.DownZ
                        : -1f;
                    bool isDownhillSlide = hasRampSample && downDot >= -0.5f;

                    if (isDownhillSlide)
                    {
                        float boost = (SlideDownhillAccel * mods.DownhillSlideAccelMultiplier) * Mathf.Max(rampSample.SlopeSin, 0.18f) * dt;
                        state.Velocity.x += rampSample.DownX * boost;
                        state.Velocity.z += rampSample.DownZ * boost;
                        float newSpd = HorizontalSpeed(state.Velocity);
                        if (newSpd > SlideMaxSpeed)
                        {
                            float clampScale = SlideMaxSpeed / newSpd;
                            state.Velocity.x *= clampScale;
                            state.Velocity.z *= clampScale;
                        }
                    }
                    else
                    {
                        float slideFric = SlideFriction * mods.SlideFrictionMultiplier;
                        if (flatCoastMod > 1.001f || flatCoastMod < 0.999f)
                            slideFric *= Mathf.Lerp(1f, flatCoastMod, 0.45f);
                        ApplyGroundFriction(ref state.Velocity, slideFric, dt);
                    }

                    if (wishMag > 0f)
                    {
                        AccelerateGround(ref state.Velocity, wishX, wishZ, 4.0f, 4.5f * mods.GroundAccelMultiplier * turnControlMod, dt);
                    }
                }
                else
                {
                    float sprintTop = BaseWalkSpeed * SprintSpeedMultiplier * sprintSpeedMod;
                    float velSpeed = HorizontalSpeed(state.Velocity);
                    float wishDotVel = velSpeed > 0.25f && wishMag > 0.05f
                        ? (state.Velocity.x * wishX + state.Velocity.z * wishZ) / velSpeed
                        : 0f;
                    bool isBraking = wishMag <= 0.05f || wishDotVel < -0.15f;

                    float effectiveFriction = GroundFriction * mods.GroundFrictionMultiplier;
                    if (isBraking)
                        effectiveFriction *= brakingMod;
                    else if (velSpeed > sprintTop + 0.5f)
                        effectiveFriction *= Mathf.Lerp(1f, flatCoastMod, Mathf.Clamp01((velSpeed - sprintTop) / 8f));

                    ApplyGroundFriction(ref state.Velocity, effectiveFriction, dt);

                    float maxGroundSpeed = state.IsCrouching
                        ? CrouchWalkSpeed
                        : Mathf.Lerp(BaseWalkSpeed, sprintTop, state.SprintBlend);

                    // Steep uphill bleed without momentum (Vexa heavy juggernaut downside):
                    // Limits uphill climb speed & adds downhill gravity drag when climbing from low momentum
                    float uphillDragBoost = 0f;
                    if (hasRampSample && uphillBleedMod > 1.001f)
                    {
                        float upSpeed = -(state.Velocity.x * rampSample.DownX + state.Velocity.z * rampSample.DownZ);
                        float wishUp = -(wishX * rampSample.DownX + wishZ * rampSample.DownZ);
                        if (upSpeed > 0.25f || wishUp > 0.25f)
                        {
                            float lowMomentumWeight = 1f - Mathf.Clamp01(velSpeed / 15.0f);
                            float speedPenalty = Mathf.Clamp((uphillBleedMod - 1f) * rampSample.SlopeSin * 0.92f * lowMomentumWeight, 0f, 0.38f);
                            maxGroundSpeed *= (1f - speedPenalty);
                            uphillDragBoost = (uphillBleedMod - 1f) * rampSample.SlopeSin * 26.0f * (0.35f + 0.65f * lowMomentumWeight);
                        }
                    }

                    // Differentiate zero-to-cruise startup acceleration per character build
                    float lowSpeedWeight = 1f - Mathf.Clamp01(velSpeed / 10.5f);
                    float startAccelCurve = Mathf.Pow(zeroStartMod, 1.65f);
                    float startAccelFactor = Mathf.Lerp(1f, startAccelCurve, 0.30f + 0.70f * lowSpeedWeight);

                    // Differentiate sharp turning arc at high speed (wide heavy inertia vs razor-tight carve)
                    float postFricSpeed = HorizontalSpeed(state.Velocity);
                    float turnFactor = 0f;
                    float turnCrossAbs = 0f;
                    float preTurnDirX = 0f;
                    float preTurnDirZ = 0f;
                    if (postFricSpeed > 5.0f && wishMag > 0.05f)
                    {
                        preTurnDirX = state.Velocity.x / postFricSpeed;
                        preTurnDirZ = state.Velocity.z / postFricSpeed;
                        turnCrossAbs = Mathf.Abs(preTurnDirX * wishZ - preTurnDirZ * wishX);
                        turnFactor = Mathf.Clamp01(turnCrossAbs) * Mathf.Clamp01((postFricSpeed - 5.0f) / 4.5f);
                    }
                    float turnAccelScale = Mathf.Lerp(1f, turnControlMod, turnFactor);

                    float groundAccel = GroundAccel * Mathf.Lerp(1f, SprintAccelMultiplier, state.SprintBlend) * mods.GroundAccelMultiplier * startAccelFactor * turnAccelScale;
                    if (wishMag > 0f)
                    {
                        AccelerateGround(ref state.Velocity, wishX, wishZ, maxGroundSpeed * wishMag, groundAccel, dt);

                        // Wide high-speed turn arc for heavy builds (turnControlMod < 1):
                        // snappy & responsive at low/mid speed (<=5 m/s), wide momentum-preserving arc at high speed (>=9.5 m/s)
                        if (turnControlMod < 0.999f && postFricSpeed > 5.0f && turnCrossAbs > 0.05f)
                        {
                            float postSpd = HorizontalSpeed(state.Velocity);
                            if (postSpd > 0.1f)
                            {
                                float postDirX = state.Velocity.x / postSpd;
                                float postDirZ = state.Velocity.z / postSpd;
                                float dot = Mathf.Clamp(preTurnDirX * postDirX + preTurnDirZ * postDirZ, -1f, 1f);
                                float cross = preTurnDirX * postDirZ - preTurnDirZ * postDirX;
                                float deltaRad = Mathf.Atan2(cross, dot);
                                float speedWeight = Mathf.Clamp01((postFricSpeed - 5.0f) / 4.5f);
                                float maxTurnRad = Mathf.Lerp(6.0f, 1.9f * turnControlMod, speedWeight) * dt;
                                if (Mathf.Abs(deltaRad) > maxTurnRad)
                                {
                                    float clampedRad = Mathf.Sign(deltaRad) * maxTurnRad;
                                    float cosA = Mathf.Cos(clampedRad);
                                    float sinA = Mathf.Sin(clampedRad);
                                    float rotX = preTurnDirX * cosA - preTurnDirZ * sinA;
                                    float rotZ = preTurnDirX * sinA + preTurnDirZ * cosA;
                                    // Preserve carving speed instead of stalling to a dead stop during wide turns
                                    float carveSpd = Mathf.Max(postSpd, Mathf.Min(velSpeed, maxGroundSpeed));
                                    state.Velocity.x = rotX * carveSpd;
                                    state.Velocity.z = rotZ * carveSpd;
                                }
                            }
                        }
                        // Crisp heading redirection for agile builds (turnControlMod > 1) on sharp high-speed turns
                        else if (turnControlMod > 1.001f && turnFactor > 0.1f && velSpeed > 5.5f)
                        {
                            float curSpd = HorizontalSpeed(state.Velocity);
                            if (curSpd > 0.1f)
                            {
                                float curDirX = state.Velocity.x / curSpd;
                                float curDirZ = state.Velocity.z / curSpd;
                                float steerBlend = Mathf.Clamp01((turnControlMod - 1f) * 3.4f * turnFactor * dt);
                                float newDirX = curDirX + (wishX - curDirX) * steerBlend;
                                float newDirZ = curDirZ + (wishZ - curDirZ) * steerBlend;
                                float newDirLen = Mathf.Sqrt(newDirX * newDirX + newDirZ * newDirZ);
                                if (newDirLen > 1e-4f)
                                {
                                    state.Velocity.x = (newDirX / newDirLen) * curSpd;
                                    state.Velocity.z = (newDirZ / newDirLen) * curSpd;
                                }
                            }
                        }
                    }

                    if (uphillDragBoost > 0f && hasRampSample)
                    {
                        float upSpeed = -(state.Velocity.x * rampSample.DownX + state.Velocity.z * rampSample.DownZ);
                        if (upSpeed > 0.2f)
                        {
                            float clampedBleed = Mathf.Min(uphillDragBoost * dt, upSpeed * 0.85f);
                            state.Velocity.x += rampSample.DownX * clampedBleed;
                            state.Velocity.z += rampSample.DownZ * clampedBleed;
                        }
                    }
                }
            }
            else
            {
                if (wishMag > 0f)
                {
                    float effAirWish = MaxAirWishSpeed * Mathf.Lerp(1f, airControlMod, 0.35f);
                    AccelerateAir(ref state.Velocity, wishX, wishZ, BaseWalkSpeed * wishMag, AirAccel * mods.AirAccelMultiplier * airControlMod, dt, effAirWish);

                    // Razor-sharp mid-air steering redirect for agile builds (Lumi)
                    if (airControlMod > 1.05f)
                    {
                        float airSpd = HorizontalSpeed(state.Velocity);
                        if (airSpd > 3.5f)
                        {
                            float dirX = state.Velocity.x / airSpd;
                            float dirZ = state.Velocity.z / airSpd;
                            float crossAbs = Mathf.Abs(dirX * wishZ - dirZ * wishX);
                            if (crossAbs > 0.12f)
                            {
                                float airTurnRate = (airControlMod - 1f) * 2.2f * crossAbs * dt;
                                float nx = dirX + (wishX - dirX) * Mathf.Clamp01(airTurnRate);
                                float nz = dirZ + (wishZ - dirZ) * Mathf.Clamp01(airTurnRate);
                                float nLen = Mathf.Sqrt(nx * nx + nz * nz);
                                if (nLen > 1e-4f)
                                {
                                    state.Velocity.x = (nx / nLen) * airSpd;
                                    state.Velocity.z = (nz / nLen) * airSpd;
                                }
                            }
                        }
                    }
                }
                else if (airCarryMod < 0.999f)
                {
                    // Light agile builds bleed unsteered high-speed air coast slightly faster
                    float airSpd = HorizontalSpeed(state.Velocity);
                    if (airSpd > 11.0f)
                    {
                        float airDrag = (1f - airCarryMod) * 0.45f * (airSpd - 11.0f) * dt;
                        float newSpd = Mathf.Max(11.0f, airSpd - airDrag);
                        float scale = newSpd / airSpd;
                        state.Velocity.x *= scale;
                        state.Velocity.z *= scale;
                    }
                }

                float baseGrav = Gravity * mods.GravityMultiplier;
                // Horizontal air drift carry: high-carry drift sprinters (Kora) get subtle aerodynamic glide lift at speed
                if (!state.IsWallRunning && airCarryMod > 1.001f)
                {
                    float airSpd = HorizontalSpeed(state.Velocity);
                    float carryNorm = Mathf.Clamp01((airSpd - 8.5f) / 11.0f);
                    float liftReduction = Mathf.Clamp((airCarryMod - 1f) * 0.28f * carryNorm, 0f, 0.075f);
                    baseGrav *= (1f - liftReduction);
                }

                float grav = state.IsWallRunning
                    ? baseGrav * (0.28f / Mathf.Max(0.75f, wallMomentumMod))
                    : baseGrav;

                float gravDelta = grav * dt;
                state.Velocity.y -= gravDelta;
                events.GravityAppliedThisStep = gravDelta;

                float wallClamp = WallFallClamp / Mathf.Max(0.75f, wallMomentumMod);
                if (state.IsWallRunning && state.Velocity.y < wallClamp)
                {
                    state.Velocity.y = wallClamp;
                }
            }

            // 8. Integrate Position & Resolve Collisions (with high-speed micro sub-steps)
            bool wasGrounded = state.Grounded;
            float prevVy = state.Velocity.y;

            float rightX = Mathf.Cos(state.Yaw);
            float rightZ = -Mathf.Sin(state.Yaw);

            float hMove = HorizontalSpeed(state.Velocity) * dt;
            float vMove = Mathf.Abs(state.Velocity.y) * dt;
            float maxMove = Mathf.Max(hMove, vMove);
            int steps = maxMove > 0.28f ? Mathf.Min(6, Mathf.CeilToInt(maxMove / 0.26f)) : 1;
            float subDt = dt / steps;

            for (int s = 0; s < steps; s++)
            {
                state.Position.x += state.Velocity.x * subDt;
                state.Position.z += state.Velocity.z * subDt;
                ResolveHorizontalCollisions(ref state, arena, rightX * state.LeanOffset, rightZ * state.LeanOffset);
                state.Position.y += state.Velocity.y * subDt;
                ResolveVerticalCollisions(ref state, arena);
            }

            // Touchdown into Slide
            if (!wasGrounded && state.Grounded && wantsCrouch)
            {
                float landSpeed = HorizontalSpeed(state.Velocity);
                bool hasLandRamp = SampleRampAt(state.Position.x, state.Position.z, arena.Ramps, out RampSample landRamp);
                bool landDownhill =
                    hasLandRamp &&
                    (state.Velocity.x * landRamp.DownX + state.Velocity.z * landRamp.DownZ >= -0.25f ||
                     wishX * landRamp.DownX + wishZ * landRamp.DownZ > 0.15f);

                if (landSpeed >= SlideMinSpeed || (landDownhill && landSpeed >= 1.5f))
                {
                    state.IsSliding = true;
                    state.IsCrouching = true;
                    state.CapsuleHeight = CrouchHeight;
                    events.SlideStarted = true;

                    if (state.SlideBoostCooldown <= 0f && landSpeed >= SlideEntryMinSpeed)
                    {
                        float dirX = landSpeed > 0.1f ? state.Velocity.x / landSpeed : Mathf.Sin(state.Yaw);
                        float dirZ = landSpeed > 0.1f ? state.Velocity.z / landSpeed : Mathf.Cos(state.Yaw);
                        float targetSpeed = Mathf.Min(SlideMaxSpeed, Mathf.Max(landSpeed, SlideBoostSpeed));
                        state.Velocity.x = dirX * targetSpeed;
                        state.Velocity.z = dirZ * targetSpeed;
                        state.SlideBoostCooldown = 0.35f;
                    }
                }
            }

            // Launch Pads check
            if (arena.LaunchPads != null)
            {
                for (int i = 0; i < arena.LaunchPads.Count; i++)
                {
                    LaunchPad pad = arena.LaunchPads[i];
                    float dx = state.Position.x - pad.X;
                    float dz = state.Position.z - pad.Z;
                    if (dx * dx + dz * dz <= pad.Radius * pad.Radius &&
                        Mathf.Abs(state.Position.y - pad.Y) <= 0.75f &&
                        state.Velocity.y <= 3.0f)
                    {
                        state.Velocity.y = pad.ImpulseY;
                        state.Velocity.x += pad.ImpulseX;
                        state.Velocity.z += pad.ImpulseZ;
                        state.Grounded = false;
                        state.IsSliding = false;
                        state.FovPulse = Mathf.Max(state.FovPulse, 10.0f);
                        events.LaunchPadTriggered = true;
                    }
                }
            }

            if (!wasGrounded && state.Grounded && prevVy < -3.5f)
            {
                events.Landed = true;
                events.ImpactSpeed = Mathf.Abs(prevVy);
                // Landing speed conservation for planted/heavy builds vs slight landing drift bleed on low-recovery builds
                if (landingRecoveryMod < 0.999f && !state.IsSliding && events.ImpactSpeed >= 9.0f)
                {
                    float bleed = Mathf.Clamp((1f - landingRecoveryMod) * 0.35f, 0f, 0.08f);
                    state.Velocity.x *= (1f - bleed);
                    state.Velocity.z *= (1f - bleed);
                }
            }

            // Anti-cheese deterministic horizontal & vertical velocity cap (with smooth top 4 m/s soft-drag)
            ApplyVelocityCaps(ref state.Velocity, dt);

            // 9. Smooth eye height & procedural camera roll
            float targetEye = state.IsCrouching ? CrouchEyeOffset : StandEyeOffset;
            state.EyeHeight += (targetEye - state.EyeHeight) * (1f - Mathf.Exp(-22f * dt));

            float lateralVel = state.Velocity.x * rightX + state.Velocity.z * rightZ;
            float strafeTilt = Mathf.Clamp(-lateralVel * 0.28f, -4.5f, 4.5f);
            float wallTilt = state.IsWallRunning ? state.WallSide * WallTiltDeg : 0f;
            float leanTilt = -state.LeanDir * LeanAngleDeg;
            float targetRoll = state.LeanDir != 0 ? leanTilt : (state.IsWallRunning ? wallTilt : strafeTilt);
            state.CameraRollDeg += (targetRoll - state.CameraRollDeg) * (1f - Mathf.Exp(-14f * dt));

            float curSpeed = HorizontalSpeed(state.Velocity);
            if (curSpeed > state.PeakSpeed)
            {
                state.PeakSpeed = curSpeed;
            }

            return events;
        }

        private static void ResolveHorizontalCollisions(
            ref PlayerPhysicsState state,
            ArenaGeometry arena,
            float leanOffX,
            float leanOffZ)
        {
            float r = PlayerRadius;
            float minX = (arena.HasBoundsRect ? arena.BoundsRect.MinX : -arena.BoundsHalfSize) + r;
            float maxX = (arena.HasBoundsRect ? arena.BoundsRect.MaxX : arena.BoundsHalfSize) - r;
            float minZ = (arena.HasBoundsRect ? arena.BoundsRect.MinZ : -arena.BoundsHalfSize) + r;
            float maxZ = (arena.HasBoundsRect ? arena.BoundsRect.MaxZ : arena.BoundsHalfSize) - r;

            if (state.Position.x > maxX)
            {
                state.Position.x = maxX;
                if (state.Velocity.x > 0f) state.Velocity.x = 0f;
            }
            else if (state.Position.x < minX)
            {
                state.Position.x = minX;
                if (state.Velocity.x < 0f) state.Velocity.x = 0f;
            }

            if (state.Position.z > maxZ)
            {
                state.Position.z = maxZ;
                if (state.Velocity.z > 0f) state.Velocity.z = 0f;
            }
            else if (state.Position.z < minZ)
            {
                state.Position.z = minZ;
                if (state.Velocity.z < 0f) state.Velocity.z = 0f;
            }

            float footY = state.Position.y;
            float headY = state.Position.y + state.CapsuleHeight;
            float stepHeight = !state.Grounded && state.Velocity.y > -4.0f ? 0.65f : 0.35f;

            if (arena.Boxes != null)
            {
                for (int i = 0; i < arena.Boxes.Count; i++)
                {
                    ArenaBox b = arena.Boxes[i];
                    if (headY <= b.MinY + 0.02f || footY >= b.MaxY - stepHeight) continue;

                    float cx = state.Position.x + leanOffX;
                    float cz = state.Position.z + leanOffZ;

                    if (Mathf.Abs(b.YawDeg) < 0.001f)
                    {
                        float closestX = Mathf.Clamp(cx, b.MinX, b.MaxX);
                        float closestZ = Mathf.Clamp(cz, b.MinZ, b.MaxZ);
                        float dx = cx - closestX;
                        float dz = cz - closestZ;
                        float distSq = dx * dx + dz * dz;

                        if (distSq < r * r)
                        {
                            if (distSq > 1e-8f)
                            {
                                float dist = Mathf.Sqrt(distSq);
                                float pen = r - dist;
                                float nx = dx / dist;
                                float nz = dz / dist;
                                state.Position.x += nx * pen;
                                state.Position.z += nz * pen;
                                float vn = state.Velocity.x * nx + state.Velocity.z * nz;
                                if (vn < 0f)
                                {
                                    state.Velocity.x -= nx * vn;
                                    state.Velocity.z -= nz * vn;
                                }
                            }
                            else
                            {
                                float penLeft = Mathf.Abs(cx - b.MinX) + r;
                                float penRight = Mathf.Abs(b.MaxX - cx) + r;
                                float penFront = Mathf.Abs(cz - b.MinZ) + r;
                                float penBack = Mathf.Abs(b.MaxZ - cz) + r;
                                float minPen = Mathf.Min(Mathf.Min(penLeft, penRight), Mathf.Min(penFront, penBack));
                                if (minPen == penLeft)
                                {
                                    state.Position.x = b.MinX - r - leanOffX;
                                    if (state.Velocity.x > 0f) state.Velocity.x = 0f;
                                }
                                else if (minPen == penRight)
                                {
                                    state.Position.x = b.MaxX + r - leanOffX;
                                    if (state.Velocity.x < 0f) state.Velocity.x = 0f;
                                }
                                else if (minPen == penFront)
                                {
                                    state.Position.z = b.MinZ - r - leanOffZ;
                                    if (state.Velocity.z > 0f) state.Velocity.z = 0f;
                                }
                                else
                                {
                                    state.Position.z = b.MaxZ + r - leanOffZ;
                                    if (state.Velocity.z < 0f) state.Velocity.z = 0f;
                                }
                            }
                        }
                    }
                    else
                    {
                        float bcx = 0.5f * (b.MinX + b.MaxX);
                        float bcz = 0.5f * (b.MinZ + b.MaxZ);
                        float hx = 0.5f * (b.MaxX - b.MinX);
                        float hz = 0.5f * (b.MaxZ - b.MinZ);
                        float rad = b.YawDeg * Mathf.Deg2Rad;
                        float cosY = Mathf.Cos(rad);
                        float sinY = Mathf.Sin(rad);
                        WorldToLocalXZ(cx, cz, bcx, bcz, cosY, sinY, out float lx, out float lz);

                        float closestLx = Mathf.Clamp(lx, -hx, hx);
                        float closestLz = Mathf.Clamp(lz, -hz, hz);
                        float dx = lx - closestLx;
                        float dz = lz - closestLz;
                        float distSq = dx * dx + dz * dz;

                        if (distSq < r * r)
                        {
                            float nlx, nlz, pen;
                            if (distSq > 1e-8f)
                            {
                                float dist = Mathf.Sqrt(distSq);
                                pen = r - dist;
                                nlx = dx / dist;
                                nlz = dz / dist;
                            }
                            else
                            {
                                float penLeft = Mathf.Abs(lx - (-hx)) + r;
                                float penRight = Mathf.Abs(hx - lx) + r;
                                float penFront = Mathf.Abs(lz - (-hz)) + r;
                                float penBack = Mathf.Abs(hz - lz) + r;
                                pen = Mathf.Min(Mathf.Min(penLeft, penRight), Mathf.Min(penFront, penBack));
                                if (pen == penLeft) { nlx = -1f; nlz = 0f; }
                                else if (pen == penRight) { nlx = 1f; nlz = 0f; }
                                else if (pen == penFront) { nlx = 0f; nlz = -1f; }
                                else { nlx = 0f; nlz = 1f; }
                            }

                            LocalDirToWorldXZ(nlx, nlz, cosY, sinY, out float nwx, out float nwz);
                            state.Position.x += nwx * pen;
                            state.Position.z += nwz * pen;
                            float vn = state.Velocity.x * nwx + state.Velocity.z * nwz;
                            if (vn < 0f)
                            {
                                state.Velocity.x -= nwx * vn;
                                state.Velocity.z -= nwz * vn;
                            }
                        }
                    }
                }
            }

            float rampStepHeight = Mathf.Max(0.75f, !state.Grounded && state.Velocity.y > -4.0f ? 0.85f : 0.75f);
            if (arena.Ramps != null)
            {
                for (int i = 0; i < arena.Ramps.Count; i++)
                {
                    ArenaRamp rmp = arena.Ramps[i];
                    if (headY <= rmp.BaseY + 0.02f) continue;

                    float cx = state.Position.x + leanOffX;
                    float cz = state.Position.z + leanOffZ;

                    if (Mathf.Abs(rmp.YawDeg) < 0.001f)
                    {
                        float closestX = Mathf.Clamp(cx, rmp.MinX, rmp.MaxX);
                        float closestZ = Mathf.Clamp(cz, rmp.MinZ, rmp.MaxZ);
                        float dx = cx - closestX;
                        float dz = cz - closestZ;
                        float distSq = dx * dx + dz * dz;

                        if (distSq >= r * r) continue;

                        RampSample contactSurf = EvaluateRampSurface(in rmp, closestX, closestZ);
                        if (footY >= contactSurf.Y - rampStepHeight) continue;

                        if (distSq > 1e-8f)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            float pen = r - dist;
                            float nx = dx / dist;
                            float nz = dz / dist;
                            state.Position.x += nx * pen;
                            state.Position.z += nz * pen;
                            float vn = state.Velocity.x * nx + state.Velocity.z * nz;
                            if (vn < 0f)
                            {
                                state.Velocity.x -= nx * vn;
                                state.Velocity.z -= nz * vn;
                            }
                        }
                        else
                        {
                            float penLeft = Mathf.Abs(cx - rmp.MinX) + r;
                            float penRight = Mathf.Abs(rmp.MaxX - cx) + r;
                            float penFront = Mathf.Abs(cz - rmp.MinZ) + r;
                            float penBack = Mathf.Abs(rmp.MaxZ - cz) + r;
                            float minPen = Mathf.Min(Mathf.Min(penLeft, penRight), Mathf.Min(penFront, penBack));
                            if (minPen == penLeft)
                            {
                                state.Position.x = rmp.MinX - r - leanOffX;
                                if (state.Velocity.x > 0f) state.Velocity.x = 0f;
                            }
                            else if (minPen == penRight)
                            {
                                state.Position.x = rmp.MaxX + r - leanOffX;
                                if (state.Velocity.x < 0f) state.Velocity.x = 0f;
                            }
                            else if (minPen == penFront)
                            {
                                state.Position.z = rmp.MinZ - r - leanOffZ;
                                if (state.Velocity.z > 0f) state.Velocity.z = 0f;
                            }
                            else
                            {
                                state.Position.z = rmp.MaxZ + r - leanOffZ;
                                if (state.Velocity.z < 0f) state.Velocity.z = 0f;
                            }
                        }
                    }
                    else
                    {
                        float rcx = 0.5f * (rmp.MinX + rmp.MaxX);
                        float rcz = 0.5f * (rmp.MinZ + rmp.MaxZ);
                        float hx = Mathf.Max(0.0001f, 0.5f * (rmp.MaxX - rmp.MinX));
                        float hz = Mathf.Max(0.0001f, 0.5f * (rmp.MaxZ - rmp.MinZ));
                        float rad = rmp.YawDeg * Mathf.Deg2Rad;
                        float cosY = Mathf.Cos(rad);
                        float sinY = Mathf.Sin(rad);
                        WorldToLocalXZ(cx, cz, rcx, rcz, cosY, sinY, out float lx, out float lz);

                        float closestLx = Mathf.Clamp(lx, -hx, hx);
                        float closestLz = Mathf.Clamp(lz, -hz, hz);
                        float dx = lx - closestLx;
                        float dz = lz - closestLz;
                        float distSq = dx * dx + dz * dz;

                        if (distSq >= r * r) continue;

                        RampSample contactSurf = EvaluateRampSurfaceLocal(in rmp, closestLx, closestLz, hx, hz, cosY, sinY);
                        if (footY >= contactSurf.Y - rampStepHeight) continue;

                        float nlx, nlz, pen;
                        if (distSq > 1e-8f)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            pen = r - dist;
                            nlx = dx / dist;
                            nlz = dz / dist;
                        }
                        else
                        {
                            float penLeft = Mathf.Abs(lx - (-hx)) + r;
                            float penRight = Mathf.Abs(hx - lx) + r;
                            float penFront = Mathf.Abs(lz - (-hz)) + r;
                            float penBack = Mathf.Abs(hz - lz) + r;
                            pen = Mathf.Min(Mathf.Min(penLeft, penRight), Mathf.Min(penFront, penBack));
                            if (pen == penLeft) { nlx = -1f; nlz = 0f; }
                            else if (pen == penRight) { nlx = 1f; nlz = 0f; }
                            else if (pen == penFront) { nlx = 0f; nlz = -1f; }
                            else { nlx = 0f; nlz = 1f; }
                        }

                        LocalDirToWorldXZ(nlx, nlz, cosY, sinY, out float nwx, out float nwz);
                        state.Position.x += nwx * pen;
                        state.Position.z += nwz * pen;
                        float vn = state.Velocity.x * nwx + state.Velocity.z * nwz;
                        if (vn < 0f)
                        {
                            state.Velocity.x -= nwx * vn;
                            state.Velocity.z -= nwz * vn;
                        }
                    }
                }
            }
        }

        private static void ResolveVerticalCollisions(ref PlayerPhysicsState state, ArenaGeometry arena)
        {
            float r = PlayerRadius * 0.92f;
            float floorY = arena.HasFloorPlane ? 0f : float.NegativeInfinity;
            float ceilingY = float.PositiveInfinity;

            float horizSpd = HorizontalSpeed(state.Velocity);
            float rampClimbMargin = Mathf.Max(0.85f, horizSpd * 0.06f + 0.65f);
            bool hasRamp = SampleRampForVertical(
                state.Position.x,
                state.Position.z,
                r,
                state.Position.y,
                rampClimbMargin,
                arena.Ramps,
                out RampSample ramp);

            if (hasRamp)
            {
                floorY = Mathf.Max(floorY, ramp.Y);
                if (state.Position.y < ramp.Y)
                {
                    state.Position.y = ramp.Y;
                    if (state.Velocity.y < 0f)
                        state.Velocity.y = 0f;
                }
            }

            if (arena.Boxes != null)
            {
                for (int i = 0; i < arena.Boxes.Count; i++)
                {
                    ArenaBox b = arena.Boxes[i];
                    bool overlapXZ;
                    if (Mathf.Abs(b.YawDeg) < 0.001f)
                    {
                        overlapXZ = state.Position.x + r > b.MinX &&
                                    state.Position.x - r < b.MaxX &&
                                    state.Position.z + r > b.MinZ &&
                                    state.Position.z - r < b.MaxZ;
                    }
                    else
                    {
                        float bcx = 0.5f * (b.MinX + b.MaxX);
                        float bcz = 0.5f * (b.MinZ + b.MaxZ);
                        float hx = 0.5f * (b.MaxX - b.MinX);
                        float hz = 0.5f * (b.MaxZ - b.MinZ);
                        float rad = b.YawDeg * Mathf.Deg2Rad;
                        WorldToLocalXZ(state.Position.x, state.Position.z, bcx, bcz, Mathf.Cos(rad), Mathf.Sin(rad), out float lx, out float lz);
                        float clx = Mathf.Clamp(lx, -hx, hx);
                        float clz = Mathf.Clamp(lz, -hz, hz);
                        float ddx = lx - clx;
                        float ddz = lz - clz;
                        overlapXZ = (ddx * ddx + ddz * ddz) < r * r;
                    }

                    if (overlapXZ)
                    {
                        float mantleMargin = !state.Grounded && state.Velocity.y > -4.0f ? 0.65f : 0.45f;
                        if (state.Position.y >= b.MaxY - mantleMargin && state.Velocity.y <= 0.1f)
                        {
                            floorY = Mathf.Max(floorY, b.MaxY);
                        }
                        if (state.Position.y + state.CapsuleHeight > b.MinY &&
                            state.Position.y < b.MinY &&
                            state.Velocity.y > 0f)
                        {
                            ceilingY = Mathf.Min(ceilingY, b.MinY);
                        }
                    }
                }
            }

            float rampDropMargin = hasRamp ? horizSpd * 0.055f * ramp.SlopeSin + 0.38f : 0.32f;
            float snapTolerance = state.Grounded && state.Velocity.y <= 0.1f ? Mathf.Max(0.32f, rampDropMargin) : 0.04f;
            if (state.Position.y <= floorY + snapTolerance && state.Velocity.y <= 0.1f)
            {
                state.Position.y = floorY;
                state.Velocity.y = 0f;
                state.Grounded = true;
            }
            else
            {
                state.Grounded = false;
            }

            if (state.Position.y + state.CapsuleHeight > ceilingY)
            {
                state.Position.y = ceilingY - state.CapsuleHeight;
                if (state.Velocity.y > 0f) state.Velocity.y = 0f;
            }
        }
    }
}
