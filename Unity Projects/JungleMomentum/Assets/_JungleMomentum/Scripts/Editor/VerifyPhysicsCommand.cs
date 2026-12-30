using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unity.Pipeline.Commands;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    public static class VerifyPhysicsCommand
    {
        private const float Dt = KinetaPhysics.FixedTimestep;

        [CliCommand(
            "verify-physics",
            "Verify KinetaPhysics 120Hz parity against Reference/physics.ts, DualMass jump peaks, techniques, and zero spring drift",
            MainThreadRequired = true)]
        public static string VerifyPhysics()
        {
            var sb = new StringBuilder();
            var failures = new List<string>();

            void Check(string name, bool passed, string detail)
            {
                sb.AppendLine($"[{(passed ? "PASS" : "FAIL")}] {name}: {detail}");
                if (!passed) failures.Add($"{name}: {detail}");
            }

            sb.AppendLine("=== JUNGLE MOMENTUM PHASE 1 PHYSICS VERIFICATION (120 Hz) ===");

            // 1. Walk steady-state parity (Reference/physics.ts BASE_WALK_SPEED = 7.5 m/s)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                MovementInput inp = new MovementInput { Forward = 1f };
                for (int i = 0; i < 240; i++)
                    KinetaPhysics.Step(ref st, in inp, arena, Dt);
                float speed = KinetaPhysics.HorizontalSpeed(st.Velocity);
                Check("Unmodified Walk Speed", Mathf.Abs(speed - 7.5f) < 0.05f, $"speed={speed:F3} m/s (expected 7.500)");
            }

            // 2. Unmodified flat jump peak parity (v0=8.6, g=22.0 -> discrete 120Hz ~1.645m, analytic 1.681m)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                float peakY = SimulateFlatJump(ref st, arena, PhysicsModifiers.Default, DualMassSettings.UnmodifiedZeroFeedback, false);
                Check("Unmodified Flat Jump Peak", peakY >= 1.60f && peakY <= 1.72f, $"peakY={peakY:F3} m (expected ~1.645-1.681 m)");
            }

            // 3. Hold-to-Sprint (~1.4x base run speed = 10.5 m/s while holding Shift, smoothly easing back to 7.5 m/s on release)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                MovementInput sprintInp = new MovementInput { Forward = 1f, SprintHeld = true };
                bool sprintStarted = false;
                bool sprintStopped = false;
                for (int i = 0; i < 240; i++)
                {
                    MovementEvents ev = KinetaPhysics.Step(ref st, in sprintInp, arena, Dt);
                    if (ev.SprintStarted) sprintStarted = true;
                }
                float sprintSpeed = KinetaPhysics.HorizontalSpeed(st.Velocity);

                MovementInput walkInp = new MovementInput { Forward = 1f, SprintHeld = false };
                for (int i = 0; i < 240; i++)
                {
                    MovementEvents ev = KinetaPhysics.Step(ref st, in walkInp, arena, Dt);
                    if (ev.SprintStopped) sprintStopped = true;
                }
                float easedSpeed = KinetaPhysics.HorizontalSpeed(st.Velocity);

                Check(
                    "Hold-to-Sprint (1.4x Top Speed & Smooth Ease-Back)",
                    sprintStarted && sprintStopped && Mathf.Abs(sprintSpeed - 10.5f) < 0.12f && Mathf.Abs(easedSpeed - 7.5f) < 0.10f,
                    $"sprint={sprintSpeed:F2} m/s (exp 10.50), eased={easedSpeed:F2} m/s (exp 7.50), events=({sprintStarted},{sprintStopped})");
            }

            // 4. Speed Pole launch clamped to 22 m/s + 3D pitch climb
            {
                ArenaGeometry arena = MakeFlatArena();
                arena.Poles.Add(new SpeedPole { Id = "p1", X = 0f, Y = 0f, Z = 2f, Height = 8f, Radius = 0.35f });
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 0f, 0f), 0f);
                st.Velocity = new Vector3(0f, 0f, 28.0f);
                st.Pitch = 0.45f; // aiming upward ~25.8 deg
                MovementInput inp = new MovementInput { InteractJustPressed = true };
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt);
                float horiz = KinetaPhysics.HorizontalSpeed(st.Velocity);
                float expectedHoriz = 22.0f * Mathf.Cos(0.45f);
                Check(
                    "Pole Launch Clamp (22 m/s) & 3D Aim",
                    ev.PoleSlingshot && Mathf.Abs(horiz - expectedHoriz) < 0.15f && st.Velocity.y > 14.0f,
                    $"triggered={ev.PoleSlingshot}, horiz={horiz:F2} (exp {expectedHoriz:F2}), vy={st.Velocity.y:F2}");
            }

            // 5. Slide boost, downhill ramp accel (up to 34 m/s), and low slide barrier clearance
            {
                ArenaGeometry arena = MakeFlatArena();
                arena.Ramps.Add(new ArenaRamp
                {
                    Id = "downhill",
                    MinX = -4f, MaxX = 4f,
                    MinZ = 0f, MaxZ = 35f,
                    BaseY = 0f, TopY = 12f,
                    RiseDir = RampRiseDir.NegZ // high at Z=0 (12m), drops toward +Z (0m)
                });
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 12f, 0.5f), 0f);
                st.Velocity = new Vector3(0f, 0f, 7.0f);
                float maxSlideSpd = 0f;
                for (int i = 0; i < 240; i++)
                {
                    MovementInput inp = new MovementInput { Forward = 1f, CrouchHeld = true, CrouchJustPressed = i == 0 };
                    KinetaPhysics.Step(ref st, in inp, arena, Dt);
                    maxSlideSpd = Mathf.Max(maxSlideSpd, KinetaPhysics.HorizontalSpeed(st.Velocity));
                }

                // Low slide barrier check (minY = 1.15m blocks 1.8m standing, allows 0.9m crouching)
                ArenaGeometry barrierArena = MakeFlatArena();
                barrierArena.Boxes.Add(new ArenaBox
                {
                    Id = "low_barrier",
                    MinX = -4f, MaxX = 4f, MinY = 1.15f, MaxY = 3.5f, MinZ = 3f, MaxZ = 5f, WallRunnable = false
                });
                PlayerPhysicsState standSt = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 0f, 0f), 0f);
                PlayerPhysicsState slideSt = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 0f, 0f), 0f);
                slideSt.Velocity = new Vector3(0f, 0f, 12f);
                for (int i = 0; i < 180; i++)
                {
                    MovementInput walk = new MovementInput { Forward = 1f };
                    MovementInput slide = new MovementInput { Forward = 1f, CrouchHeld = true, CrouchJustPressed = i == 0 };
                    KinetaPhysics.Step(ref standSt, in walk, barrierArena, Dt);
                    KinetaPhysics.Step(ref slideSt, in slide, barrierArena, Dt);
                }

                Check(
                    "Downhill Slide & Low Barrier",
                    maxSlideSpd > 22.0f && maxSlideSpd <= 34.05f && standSt.Position.z < 3.0f && slideSt.Position.z > 5.5f,
                    $"maxDownhill={maxSlideSpd:F2} m/s, standZ={standSt.Position.z:F2} (blocked<3), slideZ={slideSt.Position.z:F2} (passed>5.5)");
            }

            // 6. Quake Air-Strafe gain (zero air friction)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                st.Velocity = new Vector3(0f, 0f, 7.5f);
                MovementInput jumpInp = new MovementInput { Forward = 1f, JumpJustPressed = true, JumpHeld = true };
                KinetaPhysics.Step(ref st, in jumpInp, arena, Dt);
                float initialAirSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                for (int i = 0; i < 70; i++)
                {
                    st.Yaw += 1.8f * Dt;
                    MovementInput strafe = new MovementInput { Right = 1f };
                    KinetaPhysics.Step(ref st, in strafe, arena, Dt);
                }
                float finalAirSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                Check("Quake Air-Strafe Gain", finalAirSpd - initialAirSpd > 0.5f, $"start={initialAirSpd:F2} -> end={finalAirSpd:F2} m/s (+{finalAirSpd - initialAirSpd:F2})");
            }

            // 7. Wall-Run & Wall-Kick parity
            {
                ArenaGeometry arena = MakeFlatArena();
                arena.Boxes.Add(new ArenaBox
                {
                    Id = "wall_r", MinX = 1.0f, MaxX = 2.0f, MinY = 0f, MaxY = 7f, MinZ = -5f, MaxZ = 30f, WallRunnable = true
                });
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0.1f, 1.5f, 0f), 0f);
                st.Grounded = false;
                st.Velocity = new Vector3(0f, -2.5f, 10.0f);
                MovementInput runInp = new MovementInput { Forward = 1f };
                MovementEvents evRun = KinetaPhysics.Step(ref st, in runInp, arena, Dt);
                float wallSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                bool clampedFall = st.Velocity.y >= KinetaPhysics.WallFallClamp - 0.05f;

                MovementInput kickInp = new MovementInput { Forward = 1f, JumpJustPressed = true };
                MovementEvents evKick = KinetaPhysics.Step(ref st, in kickInp, arena, Dt);
                Check(
                    "Wall-Run & Wall-Kick",
                    evRun.WallRunStarted && wallSpd >= 11.4f && clampedFall && evKick.WallJumped && st.Velocity.x < -10.0f && st.Velocity.y > 8.0f,
                    $"wallRun={evRun.WallRunStarted}, wallSpd={wallSpd:F2}, wallKick={evKick.WallJumped}, kickVel=({st.Velocity.x:F2}, {st.Velocity.y:F2}, {st.Velocity.z:F2})");
            }

            // 8. Load all 4 CharacterPhysicsProfiles & verify flat jump peaks (~1.2m Vexa to ~1.6m Lumi)
            var profiles = LoadProfiles();
            Check("4 CharacterPhysicsProfiles Present", profiles.Count == 4, $"loaded={profiles.Count}/4");

            var jumpPeaks = new Dictionary<string, float>();
            foreach (var kv in profiles)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                PhysicsModifiers mods = kv.Value.ComputeModifiers();
                DualMassSettings dms = ToDualMassSettings(kv.Value);
                float peak = SimulateFlatJump(ref st, arena, mods, dms, true);
                jumpPeaks[kv.Key] = peak;
                sb.AppendLine($"  Profile [{kv.Value.displayName}] ({kv.Value.GetDistributionLabel()}): T={kv.Value.upperTorsoMass:F1}, G={kv.Value.glutealMass:F1}, K={kv.Value.stiffness:F0}, D={kv.Value.dampingRatio:F2}, FB={kv.Value.feedbackStrength:F2} -> flatJumpPeak={peak:F3} m");
            }

            if (jumpPeaks.TryGetValue("vexa", out float vexaPeak) &&
                jumpPeaks.TryGetValue("lumi", out float lumiPeak) &&
                jumpPeaks.TryGetValue("solana", out float solanaPeak) &&
                jumpPeaks.TryGetValue("kora", out float koraPeak))
            {
                bool peaksValid =
                    vexaPeak >= 1.10f && vexaPeak <= 1.35f &&
                    lumiPeak >= 1.50f && lumiPeak <= 1.72f &&
                    vexaPeak < solanaPeak && solanaPeak < lumiPeak &&
                    vexaPeak < koraPeak && koraPeak < lumiPeak;
                Check(
                    "Character Flat Jump Peaks (~1.2m Vexa to ~1.6m Lumi)",
                    peaksValid,
                    $"Vexa={vexaPeak:F3}m, Solana={solanaPeak:F3}m, Kora={koraPeak:F3}m, Lumi={lumiPeak:F3}m");
            }

            // 9. Speed/Input-Adaptive Stop Damping (kills lingering left-right hip wobble within ~0.35s of stopping)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                CharacterPhysicsProfile sol = profiles.TryGetValue("solana", out var sProf) ? sProf : null;
                PhysicsModifiers solMods = sol != null ? sol.ComputeModifiers() : PhysicsModifiers.Default;
                DualMassSettings dms = sol != null
                    ? ToDualMassSettings(sol)
                    : new DualMassSettings { UpperTorsoMass = 0.7f, GlutealMass = 2.0f, Stiffness = 90f, DampingRatio = 0.45f, FeedbackStrength = 0.35f };
                var dm = new DualMassSystem();
                dm.Reset(Vector3.zero, true, in dms);

                // Sprint and strafe left-right hard to excite a big lower-body lateral swing
                float peakSwing = 0f;
                for (int i = 0; i < 96; i++)
                {
                    MovementInput inp = new MovementInput { Forward = 1f, SprintHeld = true, Right = i < 48 ? 1f : -1f };
                    MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in solMods);
                    dm.Step(ref st, in inp, in ev, in dms, Dt);
                    peakSwing = Mathf.Max(peakSwing, Mathf.Abs(dm.LastLowerLateralOffset));
                }

                // Release all input and measure lower-body lateral offset 0.35s later (42 ticks)
                MovementInput stopInp = default;
                for (int i = 0; i < 42; i++)
                {
                    MovementEvents ev = KinetaPhysics.Step(ref st, in stopInp, arena, Dt, in solMods);
                    dm.Step(ref st, in stopInp, in ev, in dms, Dt);
                }
                float settledLat = Mathf.Abs(dm.LastLowerLateralOffset);
                Check(
                    "DualMass Stop-Damping Clean Settle (<=0.35s)",
                    peakSwing > 0.25f && settledLat < 0.04f,
                    $"peakStrafeSwing={peakSwing:F3} -> after 0.35s stop={settledLat:F4} (exp <0.040)");
            }

            // 10. Inertia Whip verification (Kora top-based airborne whip)
            {
                ArenaGeometry arena = MakeFlatArena();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 8f, 0f), 0f);
                st.Grounded = false;
                st.Velocity = new Vector3(0f, 6f, 12f);
                DualMassSettings koraDms = profiles.TryGetValue("kora", out var kora)
                    ? ToDualMassSettings(kora)
                    : new DualMassSettings { UpperTorsoMass = 1.9f, GlutealMass = 0.7f, Stiffness = 70f, DampingRatio = 0.28f, FeedbackStrength = 0.35f };
                PhysicsModifiers koraMods = profiles.TryGetValue("kora", out var k2) ? k2.ComputeModifiers() : PhysicsModifiers.Default;
                var dm = new DualMassSystem();
                dm.Reset(st.Velocity, false, in koraDms);

                // Induce strong rightward lateral launch (e.g. off wall-kick / pole carve) so upper torso lags hard left (offset.x < -0.25)
                st.Velocity.x += 12.0f;
                MovementInput carveRight = new MovementInput { Right = 1f };
                MovementEvents evCarve = KinetaPhysics.Step(ref st, in carveRight, arena, Dt, in koraMods);
                dm.Step(ref st, in carveRight, in evCarve, in koraDms, Dt);

                bool armed = false;
                bool whipped = false;
                float speedBefore = 0f;
                float speedAfter = 0f;
                for (int i = 0; i < 90; i++)
                {
                    if (dm.IsWhipArmed) armed = true;
                    MovementInput inp = new MovementInput { Right = 1f };
                    float preSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                    MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in koraMods);
                    DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in koraDms, Dt);
                    if (dmEv.InertiaWhipTriggered)
                    {
                        whipped = true;
                        speedBefore = preSpd;
                        speedAfter = KinetaPhysics.HorizontalSpeed(st.Velocity);
                        break;
                    }
                }
                Check("DualMass Inertia Whip", armed && whipped && speedAfter > speedBefore * 1.04f, $"armed={armed}, whipped={whipped}, speed {speedBefore:F2} -> {speedAfter:F2} m/s");
            }

            // 11. Slam-Bounce verification (Solana bottom-based vs Lumi minimal)
            {
                float solanaBouncePeak = SimulateSlamBounce(
                    profiles.TryGetValue("solana", out var sol) ? sol : null,
                    out bool solTriggered,
                    out float solImpact);
                float lumiBouncePeak = SimulateSlamBounce(
                    profiles.TryGetValue("lumi", out var lum) ? lum : null,
                    out bool lumTriggered,
                    out float lumImpact);
                Check(
                    "DualMass Slam-Bounce",
                    solTriggered && lumTriggered && solanaBouncePeak > 3.0f && solanaBouncePeak > lumiBouncePeak + 1.0f,
                    $"Solana impact={solImpact:F2} -> peak={solanaBouncePeak:F2}m (triggered={solTriggered}), Lumi impact={lumImpact:F2} -> peak={lumiBouncePeak:F2}m (triggered={lumTriggered})");
            }

            // 12. Zero self-accelerating spring drift & high-stiffness numerical stability
            {
                bool allZeroDrift = true;
                float worstIdleSpeed = 0f;
                float worstCoastSpeed = 0f;
                float worstBorrowed = 0f;
                bool anyNan = false;

                foreach (var kv in profiles)
                {
                    ArenaGeometry arena = MakeFlatArena();
                    PhysicsModifiers mods = kv.Value.ComputeModifiers();
                    DualMassSettings dms = ToDualMassSettings(kv.Value);
                    var dm = new DualMassSystem();

                    // A: 5s idle
                    PlayerPhysicsState idleSt = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                    dm.Reset(Vector3.zero, true, in dms);
                    MovementInput none = default;
                    for (int i = 0; i < 600; i++)
                    {
                        MovementEvents ev = KinetaPhysics.Step(ref idleSt, in none, arena, Dt, in mods);
                        dm.Step(ref idleSt, in none, in ev, in dms, Dt);
                        float spd = KinetaPhysics.HorizontalSpeed(idleSt.Velocity);
                        worstIdleSpeed = Mathf.Max(worstIdleSpeed, spd);
                    }

                    // B: Sprint then stop & coast for 4s
                    PlayerPhysicsState coastSt = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                    dm.Reset(Vector3.zero, true, in dms);
                    MovementInput sprint = new MovementInput { Forward = 1f, SprintHeld = true };
                    for (int i = 0; i < 90; i++)
                    {
                        MovementEvents ev0 = KinetaPhysics.Step(ref coastSt, in sprint, arena, Dt, in mods);
                        dm.Step(ref coastSt, in sprint, in ev0, in dms, Dt);
                    }
                    for (int i = 0; i < 480; i++)
                    {
                        MovementEvents ev = KinetaPhysics.Step(ref coastSt, in none, arena, Dt, in mods);
                        dm.Step(ref coastSt, in none, in ev, in dms, Dt);
                    }
                    float finalSpd = KinetaPhysics.HorizontalSpeed(coastSt.Velocity);
                    worstCoastSpeed = Mathf.Max(worstCoastSpeed, finalSpd);
                    worstBorrowed = Mathf.Max(worstBorrowed, dm.BorrowedMomentum.magnitude);
                    if (float.IsNaN(finalSpd) || float.IsInfinity(finalSpd) || finalSpd > 0.02f || dm.BorrowedMomentum.magnitude > 0.02f)
                        allZeroDrift = false;
                }

                // C: Extreme stiffness + low mass stability check (k=200, m=0.5)
                {
                    ArenaGeometry arena = MakeFlatArena();
                    PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
                    DualMassSettings extreme = new DualMassSettings
                    {
                        UpperTorsoMass = 0.5f, GlutealMass = 0.5f, Stiffness = 200f, DampingRatio = 0.2f, FeedbackStrength = 0.4f
                    };
                    var dm = new DualMassSystem();
                    dm.Reset(Vector3.zero, true, in extreme);
                    for (int i = 0; i < 120; i++)
                    {
                        MovementInput inp = new MovementInput
                        {
                            Forward = 1f,
                            SprintHeld = true,
                            JumpJustPressed = (i == 3)
                        };
                        MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt);
                        dm.Step(ref st, in inp, in ev, in extreme, Dt);
                        if (float.IsNaN(st.Velocity.x) || float.IsNaN(dm.UpperBody.Offset.x) || dm.UpperBody.Offset.magnitude > 1.001f)
                            anyNan = true;
                    }
                }

                Check(
                    "Zero Self-Accelerating Spring Drift & 4-Substep Stability",
                    allZeroDrift && worstIdleSpeed < 1e-5f && !anyNan,
                    $"idleMax={worstIdleSpeed:F6}, coastEndMax={worstCoastSpeed:F5}, borrowedEndMax={worstBorrowed:F5}, stable={!anyNan}");
            }

            sb.AppendLine($"=== SUMMARY: {(failures.Count == 0 ? "ALL CHECKS PASSED" : failures.Count + " CHECK(S) FAILED")} ===");
            string report = sb.ToString();
            Debug.Log(report);

            if (failures.Count > 0)
            {
                throw new InvalidOperationException("verify-physics failed:\n" + string.Join("\n", failures));
            }

            return report;
        }

        private static ArenaGeometry MakeFlatArena()
        {
            return new ArenaGeometry
            {
                BoundsHalfSize = 100f,
                HasFloorPlane = true,
                WallRunnableBounds = false
            };
        }

        private static float SimulateFlatJump(
            ref PlayerPhysicsState st,
            ArenaGeometry arena,
            PhysicsModifiers mods,
            DualMassSettings dms,
            bool useDualMass)
        {
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, st.Grounded, in dms);

            float peakY = 0f;
            for (int i = 0; i < 180; i++)
            {
                MovementInput inp = new MovementInput { JumpJustPressed = (i == 1), JumpHeld = (i >= 1 && i < 10) };
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                if (useDualMass)
                    dm.Step(ref st, in inp, in ev, in dms, Dt);

                if (st.Position.y > peakY)
                    peakY = st.Position.y;
                if (i > 15 && st.Grounded)
                    break;
            }
            return peakY;
        }

        private static float SimulateSlamBounce(CharacterPhysicsProfile profile, out bool triggered, out float impactSpeed)
        {
            triggered = false;
            impactSpeed = 0f;
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 5.5f, 0f), 0f);
            st.Grounded = false;
            st.Velocity = new Vector3(0f, 0f, 8.0f);

            PhysicsModifiers mods = profile != null ? profile.ComputeModifiers() : PhysicsModifiers.Default;
            DualMassSettings dms = profile != null ? ToDualMassSettings(profile) : DualMassSettings.UnmodifiedZeroFeedback;
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, false, in dms);

            float peakAfterBounce = 0f;
            bool landed = false;
            for (int i = 0; i < 360; i++)
            {
                // Buffer jump just before landing
                bool bufferJump = !landed && st.Position.y < 1.0f && st.Velocity.y < -10.0f;
                MovementInput inp = new MovementInput { Forward = 1f, JumpJustPressed = bufferJump, JumpHeld = bufferJump };
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in dms, Dt);

                if (!landed && ev.Landed)
                {
                    landed = true;
                    impactSpeed = ev.ImpactSpeed;
                }
                if (dmEv.SlamBounceTriggered)
                    triggered = true;
                if (triggered && st.Position.y > peakAfterBounce)
                    peakAfterBounce = st.Position.y;
                if (triggered && i > 120 && st.Grounded)
                    break;
            }
            return peakAfterBounce;
        }

        private static DualMassSettings ToDualMassSettings(CharacterPhysicsProfile p)
        {
            return new DualMassSettings
            {
                UpperTorsoMass = p.upperTorsoMass,
                GlutealMass = p.glutealMass,
                Stiffness = p.stiffness,
                DampingRatio = p.dampingRatio,
                FeedbackStrength = p.feedbackStrength
            };
        }

        private static Dictionary<string, CharacterPhysicsProfile> LoadProfiles()
        {
            var dict = new Dictionary<string, CharacterPhysicsProfile>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:CharacterPhysicsProfile", new[] { "Assets/_JungleMomentum/Data/Profiles" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>(path);
                if (profile != null && !string.IsNullOrEmpty(profile.characterId))
                    dict[profile.characterId] = profile;
            }
            return dict;
        }
    }
}
