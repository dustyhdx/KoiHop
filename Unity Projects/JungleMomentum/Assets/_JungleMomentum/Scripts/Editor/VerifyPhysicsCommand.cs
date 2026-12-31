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
                    vexaPeak >= 1.08f && vexaPeak <= 1.38f &&
                    solanaPeak >= 1.08f && solanaPeak <= 1.40f &&
                    lumiPeak >= 1.52f && lumiPeak <= 1.80f &&
                    solanaPeak < koraPeak && koraPeak < lumiPeak &&
                    vexaPeak < koraPeak && vexaPeak < lumiPeak;
                Check(
                    "Character Flat Jump Peaks (~1.15m Vexa/Solana to ~1.65m Lumi)",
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

                // Build to sprint cruise, excite a strong lateral swing (strafe reversal + carve impulse),
                // and verify Stop-Damping settles hips cleanly within 0.35s of releasing input
                float peakSwing = 0f;
                for (int i = 0; i < 96; i++)
                {
                    if (i == 48) st.Velocity.x -= 8.0f; // sharp carve / landing lateral snap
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

            // 13. Distinct Character Build Upsides & Downsides Matrix (all 4 profiles)
            if (profiles.TryGetValue("solana", out var pSolana) &&
                profiles.TryGetValue("kora", out var pKora) &&
                profiles.TryGetValue("vexa", out var pVexa) &&
                profiles.TryGetValue("lumi", out var pLumi))
            {
                // 13a. Zero-to-top acceleration (speed reached after 0.12s Hold-Shift from standstill)
                float accSol = MeasureZeroStartSpeed(pSolana, 14);
                float accKor = MeasureZeroStartSpeed(pKora, 14);
                float accVex = MeasureZeroStartSpeed(pVexa, 14);
                float accLum = MeasureZeroStartSpeed(pLumi, 14);
                Check(
                    "Build Delta — Zero-to-Cruise Acceleration (Lumi >> Kora > Solana > Vexa)",
                    accLum > accKor + 1.0f && accKor > accSol + 0.8f && accSol > accVex + 0.8f,
                    $"0.12s speed: Lumi={accLum:F2}, Kora={accKor:F2}, Solana={accSol:F2}, Vexa={accVex:F2} m/s");

                // 13b. Sustained Hold-Shift top sprint cruise
                float sprSol = MeasureSustainedSprint(pSolana);
                float sprKor = MeasureSustainedSprint(pKora);
                float sprVex = MeasureSustainedSprint(pVexa);
                float sprLum = MeasureSustainedSprint(pLumi);
                Check(
                    "Build Delta — Sustained Sprint Cruise (Kora Highest)",
                    sprKor > sprLum + 1.0f && sprLum > sprSol + 0.4f && sprKor > sprVex + 2.0f,
                    $"sprint cruise: Kora={sprKor:F2}, Lumi={sprLum:F2}, Solana={sprSol:F2}, Vexa={sprVex:F2} m/s");

                // 13c. High-speed 90-deg turn radius (tightest = Lumi, widest = Vexa / Solana)
                float turnSol = MeasureHighSpeedTurnAlignment(pSolana);
                float turnKor = MeasureHighSpeedTurnAlignment(pKora);
                float turnVex = MeasureHighSpeedTurnAlignment(pVexa);
                float turnLum = MeasureHighSpeedTurnAlignment(pLumi);
                Check(
                    "Build Delta — High-Speed Turn Control (Lumi Tightest, Vexa/Solana Widest)",
                    turnLum > turnKor + 0.05f && turnKor > turnSol + 0.15f && turnSol > turnVex + 0.05f,
                    $"0.25s +X turn align: Lumi={turnLum:F3}, Kora={turnKor:F3}, Solana={turnSol:F3}, Vexa={turnVex:F3}");

                // 13d. Braking / deceleration drift distance from 12 m/s (Kora longest, Lumi shortest)
                float stopSol = MeasureBrakingDistance(pSolana);
                float stopKor = MeasureBrakingDistance(pKora);
                float stopVex = MeasureBrakingDistance(pVexa);
                float stopLum = MeasureBrakingDistance(pLumi);
                Check(
                    "Build Delta — Braking Drift Distance (Kora Longest, Lumi Shortest)",
                    stopKor > stopVex + 0.5f && stopKor > stopSol + 1.0f && stopLum < stopSol - 0.5f,
                    $"stop dist from 12 m/s: Kora={stopKor:F2}m, Vexa={stopVex:F2}m, Solana={stopSol:F2}m, Lumi={stopLum:F2}m");

                // 13e. Flat slide speed retention after 1.2s from 18 m/s (Solana best, Lumi bleeds fastest)
                float slideSol = MeasureFlatSlideRetention(pSolana);
                float slideKor = MeasureFlatSlideRetention(pKora);
                float slideVex = MeasureFlatSlideRetention(pVexa);
                float slideLum = MeasureFlatSlideRetention(pLumi);
                Check(
                    "Build Delta — Slide Speed Retention (Solana Best, Lumi Bleeds Fastest)",
                    slideSol > slideVex + 0.6f && slideSol > slideKor + 1.5f && slideLum < slideKor - 1.5f,
                    $"1.2s flat slide from 18 m/s: Solana={slideSol:F2}, Vexa={slideVex:F2}, Kora={slideKor:F2}, Lumi={slideLum:F2} m/s");

                // 13f. Slam-Bounce peak height & horizontal rebound (Solana strongest, Lumi lowest peak, Kora weakest rebound)
                float sbPeakSol = SimulateSlamBounceWithRebound(pSolana, out float sbRebSol);
                float sbPeakVex = SimulateSlamBounceWithRebound(pVexa, out float sbRebVex);
                float sbPeakKor = SimulateSlamBounceWithRebound(pKora, out float sbRebKor);
                float sbPeakLum = SimulateSlamBounceWithRebound(pLumi, out float sbRebLum);
                Check(
                    "Build Delta — Slam-Bounce Height & Rebound (Solana Best, Lumi Lowest Lift, Kora Weakest Rebound)",
                    sbPeakSol > sbPeakVex + 0.6f && sbPeakVex > sbPeakKor + 0.5f && sbPeakLum < sbPeakKor && sbRebSol > sbRebKor + 1.2f,
                    $"peak(m)/rebound(m/s): Solana={sbPeakSol:F2}m/{sbRebSol:F2}, Vexa={sbPeakVex:F2}m/{sbRebVex:F2}, Kora={sbPeakKor:F2}m/{sbRebKor:F2}, Lumi={sbPeakLum:F2}m/{sbRebLum:F2}");

                // 13g. Inertia Whip burst (Kora strongest, Lumi lowest ceiling/gain)
                float whipGainKor = MeasureInertiaWhipGain(pKora, out float whipAfterKor);
                float whipGainVex = MeasureInertiaWhipGain(pVexa, out float whipAfterVex);
                float whipGainSol = MeasureInertiaWhipGain(pSolana, out float whipAfterSol);
                float whipGainLum = MeasureInertiaWhipGain(pLumi, out float whipAfterLum);
                Check(
                    "Build Delta — Inertia Whip Burst (Kora Strongest, Lumi Lowest)",
                    whipGainKor > whipGainVex + 0.5f && whipGainKor > whipGainLum + 1.5f && whipAfterKor > whipAfterLum + 1.5f,
                    $"whip delta(m/s): Kora=+{whipGainKor:F2} (to {whipAfterKor:F2}), Vexa=+{whipGainVex:F2} (to {whipAfterVex:F2}), Solana=+{whipGainSol:F2} (to {whipAfterSol:F2}), Lumi=+{whipGainLum:F2} (to {whipAfterLum:F2})");

                // 13h. Speed Pole launch (Vexa strongest) & Wall-Kick chain (Lumi highest gain) & Uphill bleed (Vexa steepest)
                float poleVex = MeasurePoleLaunchSpeed(pVexa);
                float poleSol = MeasurePoleLaunchSpeed(pSolana);
                float poleLum = MeasurePoleLaunchSpeed(pLumi);
                float wkLum = MeasureWallKickSpeed(pLumi, out float wkCdLum);
                float wkSol = MeasureWallKickSpeed(pSolana, out float wkCdSol);
                float upVex = MeasureUphillSpeed(pVexa);
                float upLum = MeasureUphillSpeed(pLumi);
                Check(
                    "Build Delta — Vexa Pole/Uphill & Lumi Wall-Kick Tradeoffs",
                    poleVex > poleSol + 2.5f && poleVex > poleLum + 2.5f && wkLum > wkSol + 2.0f && wkCdLum < wkCdSol - 0.05f && upVex < upLum - 1.5f,
                    $"pole: Vexa={poleVex:F2} vs Solana={poleSol:F2}/Lumi={poleLum:F2}; wallKick: Lumi={wkLum:F2}(cd={wkCdLum:F2}s) vs Solana={wkSol:F2}(cd={wkCdSol:F2}s); uphill: Vexa={upVex:F2} vs Lumi={upLum:F2}");
            }

            // 14. Anti-Cheese Max Velocity Cap under sustained Slam-Bounce + Inertia Whip + Speed Pole + Downhill Slide chains
            {
                ArenaGeometry capArena = MakeFlatArena();
                capArena.Poles.Add(new SpeedPole { Id = "cap_p1", X = 0f, Y = 0f, Z = 10f, Height = 12f, Radius = 0.4f });
                capArena.Poles.Add(new SpeedPole { Id = "cap_p2", X = 0f, Y = 0f, Z = 25f, Height = 12f, Radius = 0.4f });
                capArena.Ramps.Add(new ArenaRamp
                {
                    Id = "cap_ramp", MinX = -6f, MaxX = 6f, MinZ = -5f, MaxZ = 60f, BaseY = 0f, TopY = 24f, RiseDir = RampRiseDir.NegZ
                });

                CharacterPhysicsProfile vexa = profiles.TryGetValue("vexa", out var pv) ? pv : null;
                PhysicsModifiers mods = vexa != null ? vexa.ComputeModifiers() : PhysicsModifiers.Default;
                DualMassSettings dms = vexa != null ? ToDualMassSettings(vexa) : DualMassSettings.UnmodifiedZeroFeedback;
                var dm = new DualMassSystem();
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 24f, 0f), 0f);
                st.Velocity = new Vector3(0f, 0f, 35.5f);
                dm.Reset(st.Velocity, true, in dms);

                float maxObservedH = 0f;
                float maxObservedVy = float.NegativeInfinity;
                float minObservedVy = float.PositiveInfinity;
                bool softDragObserved = false;

                for (int i = 0; i < 300; i++)
                {
                    // Artificially inject repeated cheese bursts (pole + whip + slam + slide) every 25 ticks
                    if (i % 25 == 0)
                    {
                        st.Velocity.z += 12.0f;
                        st.Velocity.y += 14.0f;
                    }
                    MovementInput inp = new MovementInput
                    {
                        Forward = 1f,
                        CrouchHeld = true,
                        InteractJustPressed = (i % 15 == 0),
                        JumpJustPressed = (i % 20 == 0)
                    };
                    MovementEvents ev = KinetaPhysics.Step(ref st, in inp, capArena, Dt, in mods);
                    dm.Step(ref st, in inp, in ev, in dms, Dt);

                    float hSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                    maxObservedH = Mathf.Max(maxObservedH, hSpd);
                    maxObservedVy = Mathf.Max(maxObservedVy, st.Velocity.y);
                    minObservedVy = Mathf.Min(minObservedVy, st.Velocity.y);
                }

                // Verify smooth soft-drag resistance across top 4 m/s (32..36 m/s) in free air
                Vector3 softTest = new Vector3(0f, 0f, 35.5f);
                for (int i = 0; i < 60; i++)
                    KinetaPhysics.ApplyVelocityCaps(ref softTest, Dt);
                float afterSoftDrag = KinetaPhysics.HorizontalSpeed(softTest);
                softDragObserved = afterSoftDrag < 34.5f && afterSoftDrag >= KinetaPhysics.SoftSpeedCapStart - 0.01f;

                Check(
                    "Anti-Cheese Max Velocity Cap (<=36 m/s Hard Cap, Soft-Drag 32-36 m/s, Vertical Clamps)",
                    maxObservedH <= KinetaPhysics.MaxHorizontalSpeedHardCap + 0.001f &&
                    maxObservedVy <= KinetaPhysics.MaxVerticalLaunchSpeed + 0.001f &&
                    minObservedVy >= KinetaPhysics.TerminalFallSpeed - 0.001f &&
                    softDragObserved,
                    $"maxH={maxObservedH:F3} (cap {KinetaPhysics.MaxHorizontalSpeedHardCap:F1}), vy=[{minObservedVy:F2},{maxObservedVy:F2}], softDrag(35.5->0.5s)={afterSoftDrag:F2}");
            }

            // 15. DMC-Style Variety Combo & Rank System (D..SSS, Stale Penalty, Decay, Fall Drop, FMOD Events)
            {
                var tracker = new StyleComboTracker(emitGlobalAudioEvents: false);
                int skillEvents = 0;
                int rankChangeEvents = 0;
                int dropEvents = 0;
                StyleDropReason lastDropReason = StyleDropReason.Reset;

                tracker.OnStyleSkillTriggered += _ => skillEvents++;
                tracker.OnStyleRankChanged += (_, _, _) => rankChangeEvents++;
                tracker.OnStyleDropped += (_, _, reason) => { dropEvents++; lastDropReason = reason; };

                // 15a. Variety chain reaches SSS
                StyleSkillKind[] varietySeq =
                {
                    StyleSkillKind.SlideBoost,
                    StyleSkillKind.WallRun,
                    StyleSkillKind.WallKick,
                    StyleSkillKind.AirCarve,
                    StyleSkillKind.SlamBounce,
                    StyleSkillKind.SpeedPole,
                    StyleSkillKind.InertiaWhip,
                    StyleSkillKind.CleanLanding
                };
                foreach (StyleSkillKind sk in varietySeq)
                {
                    tracker.Step(0.35f, 22f);
                    tracker.TriggerSkill(sk);
                }
                StyleRank peakVarietyRank = tracker.PeakRank;
                float peakVarietyMult = tracker.VarietyMultiplier;
                bool threeStarReady = tracker.MeetsThreeStarStyleMastery;

                // 15b. Decay drops rank when idling
                for (int i = 0; i < 60; i++)
                    tracker.Step(0.15f, 0f);
                StyleRank rankAfterDecay = tracker.CurrentRank;
                bool decayDropped = rankAfterDecay < peakVarietyRank && dropEvents > 0;

                // 15c. Fall/Respawn triggers sharp drop
                tracker.TriggerSkill(StyleSkillKind.SlamBounce);
                tracker.TriggerSkill(StyleSkillKind.InertiaWhip);
                tracker.TriggerSkill(StyleSkillKind.SpeedPole);
                StyleRank preFallRank = tracker.CurrentRank;
                tracker.NotifyFallOrRespawn();
                StyleRank postFallRank = tracker.CurrentRank;
                bool fallDroppedSharp = postFallRank < preFallRank && lastDropReason == StyleDropReason.FallOrRespawn;

                // 15d. Spamming a single move back-to-back incurs stale penalty and stalls below B rank
                var spamTracker = new StyleComboTracker(emitGlobalAudioEvents: false);
                var spamGains = new List<int>();
                for (int i = 0; i < 8; i++)
                {
                    spamTracker.Step(0.20f, 16f);
                    var ev = spamTracker.TriggerSkill(StyleSkillKind.SlamBounce);
                    spamGains.Add(ev.AwardedPoints);
                }
                bool staleDiminished = spamGains[0] > spamGains[1] && spamGains[1] > spamGains[2] && spamGains[3] == 0;
                bool spamStalled = spamTracker.PeakRank < StyleRank.B && !spamTracker.MeetsThreeStarStyleMastery;

                Check(
                    "DMC Variety Combo Meter (D->SSS, Stale Stall, Decay, Fall Drop, FMOD Events)",
                    peakVarietyRank == StyleRank.SSS && threeStarReady && decayDropped && fallDroppedSharp &&
                    staleDiminished && spamStalled && skillEvents == 11 && rankChangeEvents >= 6,
                    $"varietyPeak={peakVarietyRank} (mult={peakVarietyMult:F2}x), afterDecay={rankAfterDecay}, fall={preFallRank}->{postFallRank}, spamPeak={spamTracker.PeakRank} gains=[{string.Join(",", spamGains)}], events=({skillEvents},{rankChangeEvents},{dropEvents})");
            }

            // 16. Zero AudioSources policy check in currently loaded scene
            {
                AudioSource[] audioSources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Check("Zero AudioSources In Scene", audioSources.Length == 0, $"AudioSource count={audioSources.Length}");
            }

            // 17. Arbitrary 3D Turn Support (Y-rotated OBBs, angled wall-runs/kicks, rotated & banked curved chutes)
            {
                // 17a. Angled 45-degree wall-run & wall-kick normal
                ArenaGeometry wallArena = new ArenaGeometry { BoundsHalfSize = 120f, HasFloorPlane = true, WallRunnableBounds = false };
                // Wall centered at (4, 3, 4) rotated 45 deg around Y (runs along NE diagonal (+0.707, +0.707))
                // Half-extents: thickness 0.5 (hx), length 20 (hz). Placing wall offset to the right of NE line:
                // Right of yaw=45deg is (+0.707, -0.707). Put wall center at (1.3, 3, -1.3) -> player at (0, 2, 0) moving NE has wall on right!
                wallArena.Boxes.Add(new ArenaBox
                {
                    Id = "diag_wall_45",
                    MinX = 1.3f - 0.5f, MaxX = 1.3f + 0.5f,
                    MinY = 0f, MaxY = 8f,
                    MinZ = -1.3f - 20f, MaxZ = -1.3f + 20f,
                    WallRunnable = true,
                    YawDeg = 45f
                });
                PlayerPhysicsState wst = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 2.0f, 0f), 45f * Mathf.Deg2Rad);
                wst.Grounded = false;
                wst.Velocity = new Vector3(7.5f, -2.0f, 7.5f); // moving NE along wall
                MovementInput wRunInp = new MovementInput { Forward = 1f };
                MovementEvents wRunEv = KinetaPhysics.Step(ref wst, in wRunInp, wallArena, Dt);
                Vector3 expectedNormal = new Vector3(-Mathf.Cos(45f * Mathf.Deg2Rad), 0f, Mathf.Sin(45f * Mathf.Deg2Rad)); // (-0.707, 0, +0.707)
                float normalDot = Vector3.Dot(wst.WallNormal.normalized, expectedNormal);

                MovementInput wKickInp = new MovementInput { Forward = 1f, JumpJustPressed = true };
                MovementEvents wKickEv = KinetaPhysics.Step(ref wst, in wKickInp, wallArena, Dt);
                bool angledWallOk = wRunEv.WallRunStarted && normalDot > 0.98f && wKickEv.WallJumped && wst.Velocity.y > 8.0f;

                // 17b. Y-rotated 135-degree banked downhill chute (slides toward SE: +X, -Z with 10 deg banking!)
                ArenaGeometry chuteArena = new ArenaGeometry { BoundsHalfSize = 200f, HasFloorPlane = false, WallRunnableBounds = false };
                // Yaw = 135 deg -> Forward = (+0.707, -0.707). NegZ ramp drops along local +Z = world (+0.707, -0.707).
                chuteArena.Ramps.Add(new ArenaRamp
                {
                    Id = "banked_chute_135",
                    MinX = 0f - 8f, MaxX = 0f + 8f,
                    MinZ = 0f - 25f, MaxZ = 0f + 25f,
                    BaseY = 10f, TopY = 26f,
                    RiseDir = RampRiseDir.NegZ,
                    YawDeg = 135f,
                    BankAngleDeg = 10f
                });
                // Start near top of ramp (local lz = -22 -> world = (-22*sin135, -22*cos135) = (-15.55, +15.55))
                float r135 = 135f * Mathf.Deg2Rad;
                Vector3 startTop = new Vector3(-22f * Mathf.Sin(r135), 25.0f, -22f * Mathf.Cos(r135));
                PlayerPhysicsState cst = KinetaPhysics.CreateInitialPlayerState(startTop, r135);
                cst.Velocity = new Vector3(8f * Mathf.Sin(r135), 0f, 8f * Mathf.Cos(r135));
                float maxChuteSpd = 0f;
                for (int i = 0; i < 180; i++)
                {
                    MovementInput slideInp = new MovementInput { Forward = 1f, CrouchHeld = true, CrouchJustPressed = i == 0 };
                    KinetaPhysics.Step(ref cst, in slideInp, chuteArena, Dt);
                    maxChuteSpd = Mathf.Max(maxChuteSpd, KinetaPhysics.HorizontalSpeed(cst.Velocity));
                }
                bool movedSE = cst.Position.x > 4f && cst.Position.z < -4f && cst.Position.y < 20f;
                bool bankedChuteOk = maxChuteSpd > 20f && movedSE;

                Check(
                    "3D Turn Physics (45° Angled Wall-Run/Kick & 135° Banked Downhill Chute)",
                    angledWallOk && bankedChuteOk,
                    $"angledWall=(hit={wRunEv.WallRunStarted}, nDot={normalDot:F3}, kick={wKickEv.WallJumped}), banked135Chute=(maxSpd={maxChuteSpd:F2} m/s, endPos={cst.Position})");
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
            return p != null ? p.ToDualMassSettings() : DualMassSettings.UnmodifiedZeroFeedback;
        }

        private static float MeasureZeroStartSpeed(CharacterPhysicsProfile profile, int ticks)
        {
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(Vector3.zero, true, in dms);
            MovementInput inp = new MovementInput { Forward = 1f, SprintHeld = true };
            for (int i = 0; i < ticks; i++)
            {
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                dm.Step(ref st, in inp, in ev, in dms, Dt);
            }
            return KinetaPhysics.HorizontalSpeed(st.Velocity);
        }

        private static float MeasureSustainedSprint(CharacterPhysicsProfile profile)
        {
            return MeasureZeroStartSpeed(profile, 360);
        }

        private static float MeasureHighSpeedTurnAlignment(CharacterPhysicsProfile profile)
        {
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
            st.Velocity = new Vector3(0f, 0f, 14.0f);
            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, true, in dms);

            // Turn 90 degrees right (+X) for 0.25s (30 ticks) while sprinting from 14 m/s
            MovementInput inp = new MovementInput { Right = 1f, SprintHeld = true };
            for (int i = 0; i < 30; i++)
            {
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                dm.Step(ref st, in inp, in ev, in dms, Dt);
            }
            float spd = KinetaPhysics.HorizontalSpeed(st.Velocity);
            return spd > 0.01f ? st.Velocity.x / spd : 0f;
        }

        private static float MeasureBrakingDistance(CharacterPhysicsProfile profile)
        {
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
            st.Velocity = new Vector3(0f, 0f, 12.0f);
            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, true, in dms);

            MovementInput none = default;
            for (int i = 0; i < 360; i++)
            {
                MovementEvents ev = KinetaPhysics.Step(ref st, in none, arena, Dt, in mods);
                dm.Step(ref st, in none, in ev, in dms, Dt);
                if (KinetaPhysics.HorizontalSpeed(st.Velocity) < 0.05f) break;
            }
            return st.Position.z;
        }

        private static float MeasureFlatSlideRetention(CharacterPhysicsProfile profile)
        {
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
            st.Velocity = new Vector3(0f, 0f, 18.0f);
            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, true, in dms);

            for (int i = 0; i < 144; i++)
            {
                MovementInput inp = new MovementInput { Forward = 1f, CrouchHeld = true, CrouchJustPressed = i == 0 };
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                dm.Step(ref st, in inp, in ev, in dms, Dt);
            }
            return KinetaPhysics.HorizontalSpeed(st.Velocity);
        }

        private static float SimulateSlamBounceWithRebound(CharacterPhysicsProfile profile, out float reboundHorizSpeed)
        {
            reboundHorizSpeed = 0f;
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 5.5f, 0f), 0f);
            st.Grounded = false;
            st.Velocity = new Vector3(0f, 0f, 10.0f);

            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, false, in dms);

            float peakAfterBounce = 0f;
            bool landed = false;
            bool triggered = false;
            for (int i = 0; i < 360; i++)
            {
                bool bufferJump = !landed && st.Position.y < 1.0f && st.Velocity.y < -10.0f;
                MovementInput inp = new MovementInput { Forward = 1f, JumpJustPressed = bufferJump, JumpHeld = bufferJump };
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in dms, Dt);

                if (!landed && ev.Landed) landed = true;
                if (dmEv.SlamBounceTriggered)
                {
                    triggered = true;
                    reboundHorizSpeed = KinetaPhysics.HorizontalSpeed(st.Velocity);
                }
                if (triggered && st.Position.y > peakAfterBounce) peakAfterBounce = st.Position.y;
                if (triggered && i > 120 && st.Grounded) break;
            }
            return peakAfterBounce;
        }

        private static float MeasureInertiaWhipGain(CharacterPhysicsProfile profile, out float speedAfter)
        {
            speedAfter = 0f;
            ArenaGeometry arena = MakeFlatArena();
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 10f, 0f), 0f);
            st.Grounded = false;
            st.Velocity = new Vector3(0f, 7f, 14f);

            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, false, in dms);

            // Force strong lateral carve so upper spring arms for every profile
            st.Velocity.x += 12.0f;
            MovementInput carve = new MovementInput { Right = 1f };
            MovementEvents ev0 = KinetaPhysics.Step(ref st, in carve, arena, Dt, in mods);
            dm.Step(ref st, in carve, in ev0, in dms, Dt);

            for (int i = 0; i < 90; i++)
            {
                float preSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                MovementInput inp = new MovementInput { Right = 1f };
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in dms, Dt);
                if (dmEv.InertiaWhipTriggered)
                {
                    speedAfter = KinetaPhysics.HorizontalSpeed(st.Velocity);
                    return speedAfter - preSpd;
                }
            }
            return 0f;
        }

        private static float MeasurePoleLaunchSpeed(CharacterPhysicsProfile profile)
        {
            ArenaGeometry arena = MakeFlatArena();
            arena.Poles.Add(new SpeedPole { Id = "p1", X = 0f, Y = 0f, Z = 2f, Height = 8f, Radius = 0.35f });
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(Vector3.zero, 0f);
            st.Velocity = new Vector3(0f, 0f, 24.0f);
            st.Pitch = 0.25f;
            PhysicsModifiers mods = profile.ComputeModifiers();
            MovementInput inp = new MovementInput { InteractJustPressed = true };
            KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
            return KinetaPhysics.HorizontalSpeed(st.Velocity);
        }

        private static float MeasureWallKickSpeed(CharacterPhysicsProfile profile, out float wallCooldown)
        {
            ArenaGeometry arena = MakeFlatArena();
            arena.Boxes.Add(new ArenaBox
            {
                Id = "wall_r", MinX = 1.0f, MaxX = 2.0f, MinY = 0f, MaxY = 7f, MinZ = -5f, MaxZ = 30f, WallRunnable = true
            });
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0.1f, 1.5f, 0f), 0f);
            st.Grounded = false;
            st.Velocity = new Vector3(0f, -2.0f, 11.0f);
            PhysicsModifiers mods = profile.ComputeModifiers();
            MovementInput runInp = new MovementInput { Forward = 1f };
            KinetaPhysics.Step(ref st, in runInp, arena, Dt, in mods);
            MovementInput kickInp = new MovementInput { Forward = 1f, JumpJustPressed = true };
            KinetaPhysics.Step(ref st, in kickInp, arena, Dt, in mods);
            wallCooldown = st.WallCooldown;
            return KinetaPhysics.HorizontalSpeed(st.Velocity);
        }

        private static float MeasureUphillSpeed(CharacterPhysicsProfile profile)
        {
            ArenaGeometry arena = MakeFlatArena();
            arena.Ramps.Add(new ArenaRamp
            {
                Id = "uphill", MinX = -4f, MaxX = 4f, MinZ = 0f, MaxZ = 24f, BaseY = 0f, TopY = 10f, RiseDir = RampRiseDir.PosZ
            });
            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 0.2f, 0.5f), 0f);
            st.Velocity = new Vector3(0f, 0f, 5.0f);
            PhysicsModifiers mods = profile.ComputeModifiers();
            DualMassSettings dms = ToDualMassSettings(profile);
            var dm = new DualMassSystem();
            dm.Reset(st.Velocity, true, in dms);

            MovementInput inp = new MovementInput { Forward = 1f, SprintHeld = true };
            for (int i = 0; i < 120; i++)
            {
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                dm.Step(ref st, in inp, in ev, in dms, Dt);
            }
            return KinetaPhysics.HorizontalSpeed(st.Velocity);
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
