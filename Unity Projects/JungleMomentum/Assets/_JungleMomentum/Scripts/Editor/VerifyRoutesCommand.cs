using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UniVRM10;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Simulates required gaps, drops, Slam-Bounces, poles, and finishes for each character route
    /// using real 120 Hz KinetaPhysics + DualMassSystem to guarantee 100% completability.
    /// </summary>
    public static class VerifyRoutesCommand
    {
        private const float Dt = KinetaPhysics.FixedTimestep;

        [CliCommand(
            "verify-routes",
            "Simulate Solana on Cascading Temple Chutes at 120Hz (KinetaPhysics + DualMassSystem) to verify 100% completability, checkpoints, Slam-Bounce rises, Par time, and VRM 1.0 MToon10 setup",
            MainThreadRequired = true)]
        public static string VerifyRoutes()
        {
            var sb = new StringBuilder();
            var failures = new List<string>();

            void Check(string name, bool passed, string detail)
            {
                sb.AppendLine($"[{(passed ? "PASS" : "FAIL")}] {name}: {detail}");
                if (!passed) failures.Add($"{name}: {detail}");
            }

            sb.AppendLine("=== JUNGLE MOMENTUM PHASE 2 ROUTE & VRM 1.0 VERIFICATION ===");

            // 1. Verify Solana VRM 1.0 asset, Vrm10Instance, Humanoid, SpringBones, and URP MToon10 shaders
            {
                string vrmPath = "Assets/_JungleMomentum/Art/Characters/Solana/Solana.vrm";
                GameObject vrmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(vrmPath);
                bool hasPrefab = vrmPrefab != null;
                Vrm10Instance vrmInst = hasPrefab ? vrmPrefab.GetComponent<Vrm10Instance>() : null;
                Animator anim = hasPrefab ? vrmPrefab.GetComponent<Animator>() : null;
                bool isHuman = anim != null && anim.avatar != null && anim.avatar.isHuman;
                int springCount = (vrmInst != null && vrmInst.SpringBone != null) ? vrmInst.SpringBone.Springs.Count : 0;

                int totalMats = 0;
                int mtoon10Mats = 0;
                if (hasPrefab)
                {
                    foreach (Renderer r in vrmPrefab.GetComponentsInChildren<Renderer>(true))
                    {
                        foreach (Material m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            totalMats++;
                            if (m.shader != null && m.shader.name == "VRM10/Universal Render Pipeline/MToon10")
                                mtoon10Mats++;
                        }
                    }
                }

                Check(
                    "Solana VRM 1.0 & URP MToon10",
                    hasPrefab && vrmInst != null && isHuman && springCount > 0 && totalMats > 0 && mtoon10Mats == totalMats,
                    $"prefab={hasPrefab}, Vrm10Instance={vrmInst != null}, humanoid={isHuman}, springs={springCount}, MToon10={mtoon10Mats}/{totalMats}");
            }

            // 2. Load Solana profile & Cascading Temple Chutes route geometry
            CharacterPhysicsProfile solana = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>("Assets/_JungleMomentum/Data/Profiles/Profile_Solana.asset");
            Check("Profile_Solana Loaded", solana != null, solana != null ? $"T={solana.upperTorsoMass}, G={solana.glutealMass}" : "MISSING");

            if (solana != null)
            {
                SolanaTempleRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
                PhysicsModifiers mods = solana.ComputeModifiers();
                DualMassSettings dms = new DualMassSettings
                {
                    UpperTorsoMass = solana.upperTorsoMass,
                    GlutealMass = solana.glutealMass,
                    Stiffness = solana.stiffness,
                    DampingRatio = solana.dampingRatio,
                    FeedbackStrength = solana.feedbackStrength
                };

                // Full continuous 120Hz playthrough simulation from Start -> CP1 -> CP2 -> CP3 -> Finish Gate
                PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(SolanaTempleRouteData.SpawnPos, 0f);
                var dm = new DualMassSystem();
                dm.Reset(Vector3.zero, true, in dms);

                bool started = false;
                bool[] cpHit = new bool[route.checkpoints.Length];
                int[] cpMs = new int[route.checkpoints.Length];
                bool finished = false;
                bool fellVoid = false;

                int slamBounces = 0;
                int poleSlingshots = 0;
                int launchPads = 0;
                float peakSpeed = 0f;
                double runMs = 0.0;
                int finishMs = -1;

                bool sec1SlamArmed = false;
                bool sec3SlamArmed = false;

                for (int step = 0; step < 3600; step++) // up to 30 seconds simulated
                {
                    float z = st.Position.z;
                    float y = st.Position.y;

                    // Scripted natural player inputs tailored to Cascading Temple Chutes (Hold-to-Sprint + Slides + Slam-Bounces)
                    bool holdCrouch =
                        (z >= 0f && z <= 47f) ||        // Chute 1 + Low Lintel slide
                        (z >= 90f && z <= 129f) ||      // Chute 2 downhill slide
                        (z >= 186f && z <= 211f);       // Chute 3 downhill slide

                    bool holdSprint = !holdCrouch;

                    // Pitch up cleanly when approaching kinetic Speed Poles
                    if (z >= 145f && z <= 165f) st.Pitch = 0.35f;
                    else if (z >= 235f && z <= 258f) st.Pitch = 0.42f;
                    else st.Pitch = 0f;

                    bool interactPole =
                        (!string.IsNullOrEmpty(st.NearPoleId) && z >= 148f && z <= 160f) ||
                        (!string.IsNullOrEmpty(st.NearPoleId) && z >= 241f && z <= 253f);

                    // Slam-Bounce jump triggers (buffered right before/on basin landing)
                    bool wantSlamJump =
                        (z >= 55f && z <= 75f && ((y < 15.2f && st.Velocity.y < -10f) || (sec1SlamArmed && st.Grounded && z >= 68f))) ||
                        (z >= 222f && z <= 241f && ((y < -4.8f && st.Velocity.y < -10f) || (sec3SlamArmed && st.Grounded && z >= 232f)));

                    MovementInput inp = new MovementInput
                    {
                        Forward = 1f,
                        CrouchHeld = holdCrouch,
                        CrouchJustPressed = holdCrouch && !st.IsCrouching,
                        SprintHeld = holdSprint,
                        JumpJustPressed = wantSlamJump,
                        JumpHeld = wantSlamJump,
                        InteractJustPressed = interactPole
                    };

                    MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                    DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in dms, Dt);

                    peakSpeed = Mathf.Max(peakSpeed, KinetaPhysics.HorizontalSpeed(st.Velocity));
                    if (ev.Landed && ev.ImpactSpeed >= DualMassSystem.SlamImpactMinSpeed)
                    {
                        if (z >= 55f && z <= 76f) sec1SlamArmed = true;
                        if (z >= 222f && z <= 242f) sec3SlamArmed = true;
                    }
                    if (dmEv.SlamBounceTriggered) slamBounces++;
                    if (ev.PoleSlingshot) poleSlingshots++;
                    if (ev.LaunchPadTriggered) launchPads++;

                    Vector3 center = st.Position + Vector3.up * (st.CapsuleHeight * 0.5f);
                    if (!started && (route.ContainsPoint(in route.startGate, center) || z > -5.5f))
                        started = true;

                    if (started) runMs += Dt * 1000.0;

                    for (int c = 0; c < route.checkpoints.Length; c++)
                    {
                        if (!cpHit[c] && route.ContainsPoint(in route.checkpoints[c], center))
                        {
                            cpHit[c] = true;
                            cpMs[c] = Mathf.RoundToInt((float)runMs);
                        }
                    }

                    if (cpHit.All(x => x) && route.ContainsPoint(in route.finishGate, center))
                    {
                        finished = true;
                        finishMs = Mathf.RoundToInt((float)runMs);
                        break;
                    }

                    if (st.Position.y < route.voidKillY)
                    {
                        fellVoid = true;
                        break;
                    }
                }

                Check(
                    "Route End-to-End Completability (Cascading Temple Chutes)",
                    finished && !fellVoid,
                    $"finished={finished}, fellVoid={fellVoid}, endPos=({st.Position.x:F1}, {st.Position.y:F1}, {st.Position.z:F1}), peakSpeed={peakSpeed:F2} m/s");

                Check(
                    "All 3 Checkpoints Reached Sequentially",
                    cpHit.All(x => x) && cpMs[0] < cpMs[1] && cpMs[1] < cpMs[2],
                    $"CP1={cpMs[0]}ms, CP2={cpMs[1]}ms, CP3={cpMs[2]}ms");

                Check(
                    "Under Par Time & Signature Solana Mechanics",
                    finished && finishMs <= route.parTimeMs && slamBounces >= 1 && peakSpeed >= 24f,
                    $"finish={finishMs}ms (par={route.parTimeMs}ms), slamBounces={slamBounces}, poles={poleSlingshots}, launchPads={launchPads}, peak={peakSpeed:F2} m/s");

                // 3. Dedicated Section 1 Slam-Bounce Rise Verification (14m basin -> 16.2m CP1 deck, +2.2m rise)
                {
                    PlayerPhysicsState sbSt = KinetaPhysics.CreateInitialPlayerState(new Vector3(0f, 20f, 47f), 0f);
                    sbSt.Velocity = new Vector3(0f, 0f, 20f);
                    var sbDm = new DualMassSystem();
                    sbDm.Reset(sbSt.Velocity, true, in dms);
                    bool bounced = false;
                    bool reachedCp1Deck = false;
                    float maxY = 0f;

                    for (int i = 0; i < 360; i++)
                    {
                        bool buffer = sbSt.Position.z >= 56f && sbSt.Position.y < 15.2f && sbSt.Velocity.y < -10f;
                        MovementInput inp = new MovementInput { Forward = 1f, JumpJustPressed = buffer, JumpHeld = buffer };
                        MovementEvents ev = KinetaPhysics.Step(ref sbSt, in inp, arena, Dt, in mods);
                        DualMassEvents dmEv = sbDm.Step(ref sbSt, in inp, in ev, in dms, Dt);
                        if (dmEv.SlamBounceTriggered) bounced = true;
                        if (bounced) maxY = Mathf.Max(maxY, sbSt.Position.y);
                        if (sbSt.Position.z >= 76.5f && sbSt.Position.y >= 16.1f)
                        {
                            reachedCp1Deck = true;
                            break;
                        }
                    }
                    Check(
                        "Section 1 Slam-Bounce Gap & +2.2m Step Clearance",
                        bounced && reachedCp1Deck,
                        $"slamBounced={bounced}, peakY={maxY:F2}m (deck=16.2m), clearedToCP1={reachedCp1Deck}");
                }
            }

            sb.AppendLine($"=== SUMMARY: {(failures.Count == 0 ? "ALL ROUTE CHECKS PASSED" : failures.Count + " CHECK(S) FAILED")} ===");
            string report = sb.ToString();
            Debug.Log(report);

            if (failures.Count > 0)
                throw new InvalidOperationException("verify-routes failed:\n" + string.Join("\n", failures));

            return report;
        }
    }
}
