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
    /// Simulates all 4 character signature routes (Solana, Kora, Vexa, Lumi) at 120 Hz using real
    /// KinetaPhysics + DualMassSystem (Hold-to-Sprint, zero Dash) and verifies all 4 VRM 1.0 assets
    /// use URP MToon10 materials, Humanoid avatars, and SpringBones.
    /// </summary>
    public static class VerifyRoutesCommand
    {
        private const float Dt = KinetaPhysics.FixedTimestep;

        [CliCommand(
            "verify-routes",
            "Verify all 4 VRM 1.0 characters (MToon10, Humanoid, SpringBones) and simulate all 4 signature routes at 120Hz (KinetaPhysics + DualMassSystem) for 100% completability and Par time",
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

            sb.AppendLine("=== JUNGLE MOMENTUM PHASE 4 — ALL 4 CAST & ROUTES VERIFICATION ===");

            // 1. Verify all 4 VRM 1.0 assets
            VerifyVrmAsset("Solana", "Assets/_JungleMomentum/Art/Characters/Solana/Solana.vrm", Check);
            VerifyVrmAsset("Kora", "Assets/_JungleMomentum/Art/Characters/Kora/Kora.vrm", Check);
            VerifyVrmAsset("Vexa", "Assets/_JungleMomentum/Art/Characters/Vexa/Vexa.vrm", Check);
            VerifyVrmAsset("Lumi", "Assets/_JungleMomentum/Art/Characters/Lumi/Lumi.vrm", Check);

            // 2. Route 1: Solana — Cascading Temple Chutes
            VerifySolanaRoute(Check);

            // 3. Route 2: Kora — Emerald Canopy Run
            VerifyKoraRoute(Check);

            // 4. Route 3: Vexa — Sunken Monolith Abyss
            VerifyVexaRoute(Check);

            // 5. Route 4: Lumi — Spire Vine Ascent
            VerifyLumiRoute(Check);

            sb.AppendLine($"=== SUMMARY: {(failures.Count == 0 ? "ALL 4 CAST & ROUTE CHECKS PASSED" : failures.Count + " CHECK(S) FAILED")} ===");
            string report = sb.ToString();
            Debug.Log(report);

            if (failures.Count > 0)
                throw new InvalidOperationException("verify-routes failed:\n" + string.Join("\n", failures));

            return report;
        }

        private static void VerifyVrmAsset(string label, string vrmPath, Action<string, bool, string> check)
        {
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

            check(
                $"{label} VRM 1.0 & URP MToon10",
                hasPrefab && vrmInst != null && isHuman && springCount > 0 && totalMats > 0 && mtoon10Mats == totalMats,
                $"prefab={hasPrefab}, Vrm10Instance={vrmInst != null}, humanoid={isHuman}, springs={springCount}, MToon10={mtoon10Mats}/{totalMats}");
        }

        private static DualMassSettings ToSettings(CharacterPhysicsProfile p) => new DualMassSettings
        {
            UpperTorsoMass = p.upperTorsoMass,
            GlutealMass = p.glutealMass,
            Stiffness = p.stiffness,
            DampingRatio = p.dampingRatio,
            FeedbackStrength = p.feedbackStrength
        };

        private static void VerifySolanaRoute(Action<string, bool, string> check)
        {
            CharacterPhysicsProfile solana = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>("Assets/_JungleMomentum/Data/Profiles/Profile_Solana.asset");
            check("Profile_Solana Loaded", solana != null, solana != null ? $"T={solana.upperTorsoMass}, G={solana.glutealMass}" : "MISSING");
            if (solana == null) return;

            SolanaTempleRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            PhysicsModifiers mods = solana.ComputeModifiers();
            DualMassSettings dms = ToSettings(solana);

            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(SolanaTempleRouteData.SpawnPos, 0f);
            var dm = new DualMassSystem();
            dm.Reset(Vector3.zero, true, in dms);

            bool started = false;
            bool[] cpHit = new bool[route.checkpoints.Length];
            int[] cpMs = new int[route.checkpoints.Length];
            bool finished = false;
            bool fellVoid = false;

            int slamBounces = 0, poleSlingshots = 0, launchPads = 0;
            float peakSpeed = 0f;
            double runMs = 0.0;
            int finishMs = -1;
            bool sec1SlamArmed = false, sec3SlamArmed = false;

            for (int step = 0; step < 3600; step++)
            {
                float z = st.Position.z;
                float y = st.Position.y;

                bool holdCrouch = (z >= 0f && z <= 47f) || (z >= 90f && z <= 129f) || (z >= 186f && z <= 211f);
                bool holdSprint = !holdCrouch;

                if (z >= 145f && z <= 165f) st.Pitch = 0.35f;
                else if (z >= 235f && z <= 258f) st.Pitch = 0.42f;
                else st.Pitch = 0f;

                bool interactPole =
                    (!string.IsNullOrEmpty(st.NearPoleId) && z >= 148f && z <= 160f) ||
                    (!string.IsNullOrEmpty(st.NearPoleId) && z >= 241f && z <= 253f);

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
                if (!started && (route.ContainsPoint(in route.startGate, center) || z > -5.5f)) started = true;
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
                if (st.Position.y < route.voidKillY) { fellVoid = true; break; }
            }

            check("Solana — Cascading Temple Chutes",
                finished && !fellVoid && cpHit.All(x => x) && finishMs <= route.parTimeMs && slamBounces >= 1,
                $"finished={finished}, void={fellVoid}, finish={finishMs}ms (par={route.parTimeMs}ms), CPs=[{string.Join(",", cpMs)}], slamBounces={slamBounces}, poles={poleSlingshots}, pads={launchPads}, peak={peakSpeed:F1} m/s");
        }

        private static void VerifyKoraRoute(Action<string, bool, string> check)
        {
            CharacterPhysicsProfile kora = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>("Assets/_JungleMomentum/Data/Profiles/Profile_Kora.asset");
            check("Profile_Kora Loaded", kora != null, kora != null ? $"T={kora.upperTorsoMass}, G={kora.glutealMass}" : "MISSING");
            if (kora == null) return;

            KoraCanopyRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            PhysicsModifiers mods = kora.ComputeModifiers();
            DualMassSettings dms = ToSettings(kora);

            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(KoraCanopyRouteData.SpawnPos, 0f);
            var dm = new DualMassSystem();
            dm.Reset(Vector3.zero, true, in dms);

            bool started = false;
            bool[] cpHit = new bool[route.checkpoints.Length];
            int[] cpMs = new int[route.checkpoints.Length];
            bool finished = false, fellVoid = false;
            int whips = 0, poles = 0, pads = 0;
            float peakSpeed = 0f;
            double runMs = 0.0;
            int finishMs = -1;

            for (int step = 0; step < 3600; step++)
            {
                float z = st.Position.z;
                bool holdCrouch = (z >= 0f && z <= 28f) || (z >= 84f && z <= 112f) || (z >= 180f && z <= 204f);
                bool holdSprint = !holdCrouch;

                // Subtle lateral air-carve steering for Kora's Inertia Whip & offset poles
                float steerX = 0f;
                if (z >= 40f && z <= 64f && !st.Grounded)
                    steerX = (z < 50f) ? 0.65f : -0.65f;
                else if (z >= 124f && z <= 140f)
                    steerX = st.Position.x > -2.0f ? -0.6f : 0f;
                else if (z >= 141f && z <= 156f)
                    steerX = st.Position.x < 2.0f ? 0.6f : 0f;
                else if (z >= 157f && z <= 170f)
                    steerX = -Mathf.Clamp(st.Position.x * 0.35f, -0.7f, 0.7f);

                if (z >= 46f && z <= 60f) st.Pitch = 0.36f;
                else if (z >= 130f && z <= 158f) st.Pitch = 0.34f;
                else if (z >= 228f && z <= 246f) st.Pitch = 0.44f;
                else st.Pitch = 0f;

                bool interactPole = !string.IsNullOrEmpty(st.NearPoleId) &&
                    ((z >= 49f && z <= 57f) || (z >= 132f && z <= 140f) || (z >= 148f && z <= 156f) || (z >= 232f && z <= 241f));

                MovementInput inp = new MovementInput
                {
                    Forward = 1f,
                    Right = steerX,
                    CrouchHeld = holdCrouch,
                    CrouchJustPressed = holdCrouch && !st.IsCrouching,
                    SprintHeld = holdSprint,
                    InteractJustPressed = interactPole
                };

                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in dms, Dt);

                peakSpeed = Mathf.Max(peakSpeed, KinetaPhysics.HorizontalSpeed(st.Velocity));
                if (dmEv.InertiaWhipTriggered) whips++;
                if (ev.PoleSlingshot) poles++;
                if (ev.LaunchPadTriggered) pads++;

                Vector3 center = st.Position + Vector3.up * (st.CapsuleHeight * 0.5f);
                if (!started && (route.ContainsPoint(in route.startGate, center) || z > -5.5f)) started = true;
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
                if (st.Position.y < route.voidKillY) { fellVoid = true; break; }
            }

            check("Kora — Emerald Canopy Run",
                finished && !fellVoid && cpHit.All(x => x) && finishMs <= route.parTimeMs && poles >= 2,
                $"finished={finished}, void={fellVoid}, endPos=({st.Position.x:F1},{st.Position.y:F1},{st.Position.z:F1}), finish={finishMs}ms (par={route.parTimeMs}ms), CPs=[{string.Join(",", cpMs)}], whips={whips}, poles={poles}, pads={pads}, peak={peakSpeed:F1} m/s");
        }

        private static void VerifyVexaRoute(Action<string, bool, string> check)
        {
            CharacterPhysicsProfile vexa = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>("Assets/_JungleMomentum/Data/Profiles/Profile_Vexa.asset");
            check("Profile_Vexa Loaded", vexa != null, vexa != null ? $"T={vexa.upperTorsoMass}, G={vexa.glutealMass}" : "MISSING");
            if (vexa == null) return;

            VexaMonolithRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            PhysicsModifiers mods = vexa.ComputeModifiers();
            DualMassSettings dms = ToSettings(vexa);

            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(VexaMonolithRouteData.SpawnPos, 0f);
            var dm = new DualMassSystem();
            dm.Reset(Vector3.zero, true, in dms);

            bool started = false;
            bool[] cpHit = new bool[route.checkpoints.Length];
            int[] cpMs = new int[route.checkpoints.Length];
            bool finished = false, fellVoid = false;
            int slamBounces = 0, poles = 0, pads = 0, wallRuns = 0;
            float peakSpeed = 0f;
            double runMs = 0.0;
            int finishMs = -1;
            bool dropSlamArmed = false;

            for (int step = 0; step < 3600; step++)
            {
                float z = st.Position.z;
                float y = st.Position.y;

                bool holdCrouch = (z >= 2f && z <= 22f) || (z >= 178f && z <= 202f);
                bool holdSprint = !holdCrouch;

                if (z >= 44f && z <= 56f) st.Pitch = 0.34f;
                else if (z >= 136f && z <= 150f) st.Pitch = 0.34f;
                else if (z >= 242f && z <= 258f) st.Pitch = 0.44f;
                else st.Pitch = 0f;

                bool interactPole = !string.IsNullOrEmpty(st.NearPoleId) &&
                    ((z >= 46f && z <= 54f) || (z >= 138f && z <= 146f) || (z >= 244f && z <= 253f));

                bool wantSlamJump = z >= 86f && z <= 105f &&
                    ((y < 23.2f && st.Velocity.y < -9f) || (dropSlamArmed && st.Grounded && z >= 96f));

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
                if (ev.Landed && ev.ImpactSpeed >= DualMassSystem.SlamImpactMinSpeed && z >= 85f && z <= 106f)
                    dropSlamArmed = true;
                if (dmEv.SlamBounceTriggered) slamBounces++;
                if (ev.PoleSlingshot) poles++;
                if (ev.LaunchPadTriggered) pads++;
                if (ev.WallRunStarted) wallRuns++;

                Vector3 center = st.Position + Vector3.up * (st.CapsuleHeight * 0.5f);
                if (!started && (route.ContainsPoint(in route.startGate, center) || z > -5.5f)) started = true;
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
                if (st.Position.y < route.voidKillY) { fellVoid = true; break; }
            }

            check("Vexa — Sunken Monolith Abyss",
                finished && !fellVoid && cpHit.All(x => x) && finishMs <= route.parTimeMs && poles >= 2,
                $"finished={finished}, void={fellVoid}, endPos=({st.Position.x:F1},{st.Position.y:F1},{st.Position.z:F1}), finish={finishMs}ms (par={route.parTimeMs}ms), CPs=[{string.Join(",", cpMs)}], slams={slamBounces}, poles={poles}, pads={pads}, wallRuns={wallRuns}, peak={peakSpeed:F1} m/s");
        }

        private static void VerifyLumiRoute(Action<string, bool, string> check)
        {
            CharacterPhysicsProfile lumi = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>("Assets/_JungleMomentum/Data/Profiles/Profile_Lumi.asset");
            check("Profile_Lumi Loaded", lumi != null, lumi != null ? $"T={lumi.upperTorsoMass}, G={lumi.glutealMass}" : "MISSING");
            if (lumi == null) return;

            LumiSpireRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            PhysicsModifiers mods = lumi.ComputeModifiers();
            DualMassSettings dms = ToSettings(lumi);

            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(LumiSpireRouteData.SpawnPos, 0f);
            var dm = new DualMassSystem();
            dm.Reset(Vector3.zero, true, in dms);

            bool started = false;
            bool[] cpHit = new bool[route.checkpoints.Length];
            int[] cpMs = new int[route.checkpoints.Length];
            bool finished = false, fellVoid = false;
            int poles = 0, pads = 0;
            float peakSpeed = 0f;
            float maxHeight = 0f;
            double runMs = 0.0;
            int finishMs = -1;

            for (int step = 0; step < 3600; step++)
            {
                float z = st.Position.z;

                if (z >= 52f && z <= 66f) st.Pitch = 0.44f;
                else if (z >= 137f && z <= 151f) st.Pitch = 0.42f;
                else if (z >= 214f && z <= 228f) st.Pitch = 0.46f;
                else st.Pitch = 0f;

                bool interactPole = !string.IsNullOrEmpty(st.NearPoleId) &&
                    ((z >= 54f && z <= 62f) || (z >= 139f && z <= 147f) || (z >= 216f && z <= 225f));

                MovementInput inp = new MovementInput
                {
                    Forward = 1f,
                    SprintHeld = true, // Crisp Hold-to-Sprint vertical ascent
                    InteractJustPressed = interactPole
                };

                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                dm.Step(ref st, in inp, in ev, in dms, Dt);

                peakSpeed = Mathf.Max(peakSpeed, KinetaPhysics.HorizontalSpeed(st.Velocity));
                maxHeight = Mathf.Max(maxHeight, st.Position.y);
                if (ev.PoleSlingshot) poles++;
                if (ev.LaunchPadTriggered) pads++;

                Vector3 center = st.Position + Vector3.up * (st.CapsuleHeight * 0.5f);
                if (!started && (route.ContainsPoint(in route.startGate, center) || z > -5.5f)) started = true;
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
                if (st.Position.y < route.voidKillY) { fellVoid = true; break; }
            }

            check("Lumi — Spire Vine Ascent",
                finished && !fellVoid && cpHit.All(x => x) && finishMs <= route.parTimeMs && poles >= 2 && maxHeight >= 41.5f,
                $"finished={finished}, void={fellVoid}, endPos=({st.Position.x:F1},{st.Position.y:F1},{st.Position.z:F1}), maxY={maxHeight:F1}m, finish={finishMs}ms (par={route.parTimeMs}ms), CPs=[{string.Join(",", cpMs)}], poles={poles}, pads={pads}, peak={peakSpeed:F1} m/s");
        }
    }
}
