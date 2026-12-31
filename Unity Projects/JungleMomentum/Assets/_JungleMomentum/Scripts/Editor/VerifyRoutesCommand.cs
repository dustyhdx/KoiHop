using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UniVRM10;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Comprehensive verification command across all 4 cast VRM 1.0 assets, JungleHub + all 4 route scenes,
    /// 120 Hz capped-velocity physics + DualMass + DMC Style simulations, zero Jump Pads, zero AudioSources,
    /// ~1-minute optimal runs (50-70 s, strictly within 30-90 s), strict 3-Star / S-Rank mastery,
    /// and unobstructed Finish Goal -> DateSceneController -> Return-to-Hub wiring.
    /// </summary>
    public static class VerifyRoutesCommand
    {
        private const float Dt = KinetaPhysics.FixedTimestep;

        private const string HubScenePath = "Assets/_JungleMomentum/Scenes/JungleHub.unity";
        private const string SolanaConventCliffsPath = "Assets/_JungleMomentum/Scenes/Route_Solana_ConventCliffs.unity";
        private const string SolanaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = "Assets/_JungleMomentum/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = "Assets/_JungleMomentum/Scenes/Route_Lumi_SpireAscent.unity";

        private delegate MovementInput SimPilot(ref PlayerPhysicsState state, ArenaGeometry arena, bool slamWindowActive);

        [CliCommand(
            "verify-routes",
            "Verify all 4 VRM 1.0 assets, 0 Jump Pads & 0 AudioSources across Hub + 4 routes, 120Hz ~1-minute capped-velocity S-Rank runs, strict 3-Star mastery, and Finish Goal -> Date Scene wiring",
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

            sb.AppendLine("=== JUNGLE MOMENTUM — ZERO-JUMP-PAD ~1-MIN VHOLUME & STRICT 3-STAR VERIFICATION ===");

            // 1. Verify all 4 locked VRM 1.0 assets remain intact
            VerifyVrmAsset("Solana", "Assets/_JungleMomentum/Art/Characters/Solana/Solana.vrm", Check);
            VerifyVrmAsset("Kora", "Assets/_JungleMomentum/Art/Characters/Kora/Kora.vrm", Check);
            VerifyVrmAsset("Vexa", "Assets/_JungleMomentum/Art/Characters/Vexa/Vexa.vrm", Check);
            VerifyVrmAsset("Lumi", "Assets/_JungleMomentum/Art/Characters/Lumi/Lumi.vrm", Check);

            // 2. Verify Build Settings contains JungleHub + all 4 routes for Return-to-Hub persistence
            bool hubInBuild = EditorBuildSettings.scenes.Any(s => s.enabled && s.path == HubScenePath);
            Check("Build Settings Return-to-Hub", hubInBuild, $"JungleHub enabled in BuildSettings={hubInBuild}");

            // 3. Audit all scenes on disk: 0 Jump Pads, 0 AudioSources, Finish Goal + DateSceneController wired
            AuditScene(HubScenePath, isRouteScene: false, Check);
            AuditScene(SolanaConventCliffsPath, isRouteScene: true, Check);
            AuditScene(SolanaRoutePath, isRouteScene: true, Check);
            AuditScene(KoraRoutePath, isRouteScene: true, Check);
            AuditScene(VexaRoutePath, isRouteScene: true, Check);
            AuditScene(LumiRoutePath, isRouteScene: true, Check);

            // Return cleanly to JungleHub
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);

            // 4. Simulate all routes at 120 Hz under Max Velocity Cap + DualMass + DMC Style variety chains
            VerifySolanaConventCliffsRoute(Check);
            VerifySolanaRoute(Check);
            VerifyKoraRoute(Check);
            VerifyVexaRoute(Check);
            VerifyLumiRoute(Check);

            sb.AppendLine($"=== SUMMARY: {(failures.Count == 0 ? "ALL CHECKS PASSED" : failures.Count + " CHECK(S) FAILED")} ===");
            string report = sb.ToString();
            Debug.Log(report);

            if (failures.Count > 0)
                throw new InvalidOperationException("verify-routes failed:\n" + string.Join("\n", failures));

            return report;
        }

        private static void AuditScene(string scenePath, bool isRouteScene, Action<string, bool, string> check)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);

            var prov = UnityEngine.Object.FindAnyObjectByType<ArenaGeometryProvider>();
            int arenaPads = prov != null && prov.Geometry != null && prov.Geometry.LaunchPads != null
                ? prov.Geometry.LaunchPads.Count
                : -1;

            int padObjects = 0;
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                string ln = t.name.ToLowerInvariant();
                if (ln.Contains("launchpad") || ln.Contains("jumppad") || ln.EndsWith("_pad") || ln.Contains("spirepad") ||
                    ln.Contains("whippad") || ln.Contains("chasmPad".ToLowerInvariant()) || ln.Contains("altarpad") ||
                    ln.Contains("corepad") || ln.Contains("summitpad") || ln.Contains("precisionpad") || ln.Contains("finalepad"))
                {
                    padObjects++;
                }
            }

            int audioCount = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;
            check($"Scene Audit ({sceneName})",
                prov != null && arenaPads == 0 && padObjects == 0 && audioCount == 0,
                $"arenaLaunchPads={arenaPads}, padObjects={padObjects}, audioSources={audioCount}");

            if (isRouteScene)
            {
                var rm = UnityEngine.Object.FindAnyObjectByType<RouteRunManager>();
                var dc = UnityEngine.Object.FindAnyObjectByType<DateSceneController>();
                var player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();
                bool finishConfigured = rm != null && rm.Route != null &&
                                        rm.Route.finishGate.TriggerHalfExtents.x >= 8f &&
                                        rm.Route.finishGate.TriggerHalfExtents.z >= 10f;
                bool finishArchPresent = GameObject.Find("FinishSanctuaryDressing") != null;
                check($"Finish Goal & Date Wiring ({sceneName})",
                    rm != null && dc != null && player != null && finishConfigured && finishArchPresent,
                    $"runMgr={rm != null}, dateCtrl={dc != null}, finishTrigger={finishConfigured}, sanctuaryArch={finishArchPresent}");
            }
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
                $"{label} VRM 1.0 Hard Lock Intact",
                hasPrefab && vrmInst != null && isHuman && springCount > 0 && totalMats > 0 && mtoon10Mats == totalMats,
                $"prefab={hasPrefab}, Vrm10Instance={vrmInst != null}, humanoid={isHuman}, springs={springCount}, MToon10={mtoon10Mats}/{totalMats}");
        }

        private static void VerifySolanaConventCliffsRoute(Action<string, bool, string> check)
        {
            SolanaConventCliffsRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _, out _, out _);

            Vector3[] nav =
            {
                new Vector3(13f, 74f, 13f),
                new Vector3(44f, 54f, 74f),
                new Vector3(60f, 34f, 148f),
                new Vector3(60f, 34f, 180f),
                new Vector3(48f, 18f, 254f),
                new Vector3(54f, 14f, 306f),
                new Vector3(84f, 14f, 336f),
                new Vector3(140f, 14f, 356f),
                new Vector3(196f, 13f, 340f),
                new Vector3(224f, 12f, 310f),
                new Vector3(208f, 10.8f, 258f),
                new Vector3(164f, 10.0f, 222f),
                new Vector3(148f, 9.8f, 188f),
                new Vector3(162f, 9.8f, 180f),
                new Vector3(204f, 10.2f, 173f),
                new Vector3(246f, 10.5f, 166f),
                new Vector3(278f, 11.5f, 162f),
                new Vector3(308f, 16.5f, 166f),
                new Vector3(332f, 16.5f, 170f),
                new Vector3(362f, 22.5f, 176f),
                new Vector3(384f, 22.5f, 180f),
                new Vector3(414f, 28.0f, 184f),
                new Vector3(440f, 28.0f, 187f)
            };
            int navIdx = 0;

            SimulateAndCheckRoute(
                "Solana — Convent Cliffs (3D Grounded Landscape)",
                "Assets/_JungleMomentum/Data/Profiles/Profile_Solana.asset",
                SolanaConventCliffsRouteData.SpawnPos,
                arena,
                route,
                (ref PlayerPhysicsState st, ArenaGeometry a, bool slamWin) =>
                {
                    while (navIdx < nav.Length - 1)
                    {
                        Vector2 diff = new Vector2(nav[navIdx].x - st.Position.x, nav[navIdx].z - st.Position.z);
                        if (diff.magnitude < 11.5f) navIdx++;
                        else break;
                    }

                    Vector3 tgt = nav[navIdx];
                    float dx = tgt.x - st.Position.x;
                    float dz = tgt.z - st.Position.z;
                    float desiredYaw = Mathf.Atan2(dx, dz);
                    float dyaw = Mathf.DeltaAngle(st.Yaw * Mathf.Rad2Deg, desiredYaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    st.Yaw += Mathf.Clamp(dyaw, -10.0f * Dt, 10.0f * Dt);

                    float curH = KinetaPhysics.HorizontalSpeed(st.Velocity);
                    bool onDownhill = KinetaPhysics.SampleRampAt(st.Position.x, st.Position.z, a.Ramps, out RampSample rs) &&
                                      (Mathf.Sin(st.Yaw) * rs.DownX + Mathf.Cos(st.Yaw) * rs.DownZ > 0.20f);

                    bool wantPole = !string.IsNullOrEmpty(st.NearPoleId) &&
                                    st.NearPoleId != "A3_UpperEntryPole";
                    if (wantPole)
                    {
                        Vector3 poleTgt = (new Vector2(dx, dz).magnitude < 14f && navIdx < nav.Length - 1) ? nav[navIdx + 1] : tgt;
                        float pdx = poleTgt.x - st.Position.x;
                        float pdz = poleTgt.z - st.Position.z;
                        st.Yaw = Mathf.Atan2(pdx, pdz);
                        float dy = poleTgt.y - st.Position.y;
                        st.Pitch = dy > 3.5f ? 0.36f : (dy > 1.0f ? 0.20f : 0.10f);
                    }
                    else st.Pitch = 0f;

                    bool onFlatCoast = st.Grounded && !onDownhill && Mathf.Abs(dyaw) < 0.22f &&
                                       navIdx >= 6 && navIdx <= 16 && st.SlideBoostCooldown <= 0f && curH >= 7.2f && curH < 13.8f;
                    bool keepSlide = st.IsSliding && !onDownhill && navIdx >= 6 && navIdx <= 16 && curH >= 12.2f && Mathf.Abs(dyaw) < 0.25f;
                    bool wantJump = (slamWin && (navIdx == 3 || navIdx == 6)) || st.IsWallRunning;
                    bool crouch = (onDownhill || onFlatCoast || keepSlide) && !wantJump && !wantPole && Mathf.Abs(dyaw) < 0.45f;

                    return new MovementInput
                    {
                        Forward = 1f,
                        Right = Mathf.Clamp(dyaw * 1.6f, -1f, 1f),
                        CrouchHeld = crouch,
                        CrouchJustPressed = crouch && !st.IsCrouching,
                        SprintHeld = !crouch,
                        JumpJustPressed = wantJump,
                        JumpHeld = wantJump,
                        InteractJustPressed = wantPole
                    };
                },
                check,
                SolanaConventCliffsRouteData.SpawnYawDeg);
        }

        private static void VerifySolanaRoute(Action<string, bool, string> check)
        {
            SolanaTempleRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            SimulateAndCheckRoute(
                "Solana — Cascading Temple Chutes",
                "Assets/_JungleMomentum/Data/Profiles/Profile_Solana.asset",
                SolanaTempleRouteData.SpawnPos,
                arena,
                route,
                (ref PlayerPhysicsState st, ArenaGeometry a, bool slamWin) =>
                {
                    float z = st.Position.z;
                    bool crouch = IsOnDownhillRamp(st.Position, a) || HasLowLintelAhead(st.Position, a);
                    st.Pitch = !string.IsNullOrEmpty(st.NearPoleId) ? 0.44f : 0f;
                    bool wantPole = !string.IsNullOrEmpty(st.NearPoleId);
                    bool edgeJump = st.Grounded && IsNearDeckFrontEdge(st.Position, a, 2.0f) && !crouch;
                    bool wantJump = slamWin || edgeJump || st.IsWallRunning;
                    float steer = 0f;
                    if (z >= 522f && z <= 558f) steer = st.Position.x > -2.5f ? -0.65f : 0f;
                    else if (z >= 560f && z <= 596f) steer = st.Position.x < 2.5f ? 0.65f : 0f;
                    else if (Mathf.Abs(st.Position.x) > 0.5f) steer = -Mathf.Clamp(st.Position.x * 0.4f, -0.6f, 0.6f);
                    return new MovementInput
                    {
                        Forward = 1f,
                        Right = steer,
                        CrouchHeld = crouch && !wantJump,
                        CrouchJustPressed = crouch && !st.IsCrouching && !wantJump,
                        SprintHeld = !crouch,
                        JumpJustPressed = wantJump,
                        JumpHeld = wantJump,
                        InteractJustPressed = wantPole
                    };
                },
                check);
        }

        private static void VerifyKoraRoute(Action<string, bool, string> check)
        {
            KoraCanopyRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            SimulateAndCheckRoute(
                "Kora — Emerald Canopy Run",
                "Assets/_JungleMomentum/Data/Profiles/Profile_Kora.asset",
                KoraCanopyRouteData.SpawnPos,
                arena,
                route,
                (ref PlayerPhysicsState st, ArenaGeometry a, bool slamWin) =>
                {
                    float z = st.Position.z;
                    bool crouch = IsOnDownhillRamp(st.Position, a);
                    st.Pitch = !string.IsNullOrEmpty(st.NearPoleId) ? 0.42f : 0f;
                    bool wantPole = !string.IsNullOrEmpty(st.NearPoleId);
                    bool wantJump = (st.Grounded && IsNearDeckFrontEdge(st.Position, a, 2.0f)) || st.IsWallRunning;
                    float steer = 0f;
                    if (z >= 260f && z <= 294f) steer = st.Position.x > -3.0f ? -0.7f : 0f;
                    else if (z >= 296f && z <= 330f) steer = st.Position.x < 3.0f ? 0.7f : 0f;
                    else if (z >= 856f && z <= 892f) steer = st.Position.x > -2.5f ? -0.7f : 0f;
                    else if (z >= 894f && z <= 932f) steer = st.Position.x < 2.5f ? 0.7f : 0f;
                    else if (Mathf.Abs(st.Position.x) > 0.5f) steer = -Mathf.Clamp(st.Position.x * 0.4f, -0.6f, 0.6f);
                    return new MovementInput
                    {
                        Forward = 1f,
                        Right = steer,
                        CrouchHeld = crouch && !wantJump,
                        CrouchJustPressed = crouch && !st.IsCrouching && !wantJump,
                        SprintHeld = !crouch,
                        JumpJustPressed = wantJump,
                        JumpHeld = wantJump,
                        InteractJustPressed = wantPole
                    };
                },
                check);
        }

        private static void VerifyVexaRoute(Action<string, bool, string> check)
        {
            VexaMonolithRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            SimulateAndCheckRoute(
                "Vexa — Sunken Monolith Abyss",
                "Assets/_JungleMomentum/Data/Profiles/Profile_Vexa.asset",
                VexaMonolithRouteData.SpawnPos,
                arena,
                route,
                (ref PlayerPhysicsState st, ArenaGeometry a, bool slamWin) =>
                {
                    bool crouch = IsOnDownhillRamp(st.Position, a) || HasLowLintelAhead(st.Position, a);
                    st.Pitch = !string.IsNullOrEmpty(st.NearPoleId) ? 0.42f : 0f;
                    bool wantPole = !string.IsNullOrEmpty(st.NearPoleId);
                    bool wantJump = slamWin || (st.Grounded && IsNearDeckFrontEdge(st.Position, a, 2.0f) && !crouch) || st.IsWallRunning;
                    float steer = Mathf.Abs(st.Position.x) > 0.5f ? -Mathf.Clamp(st.Position.x * 0.4f, -0.6f, 0.6f) : 0f;
                    return new MovementInput
                    {
                        Forward = 1f,
                        Right = steer,
                        CrouchHeld = crouch && !wantJump,
                        CrouchJustPressed = crouch && !st.IsCrouching && !wantJump,
                        SprintHeld = !crouch,
                        JumpJustPressed = wantJump,
                        JumpHeld = wantJump,
                        InteractJustPressed = wantPole
                    };
                },
                check);
        }

        private static void VerifyLumiRoute(Action<string, bool, string> check)
        {
            LumiSpireRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _);
            SimulateAndCheckRoute(
                "Lumi — Spire Vine Ascent",
                "Assets/_JungleMomentum/Data/Profiles/Profile_Lumi.asset",
                LumiSpireRouteData.SpawnPos,
                arena,
                route,
                (ref PlayerPhysicsState st, ArenaGeometry a, bool slamWin) =>
                {
                    float z = st.Position.z;
                    st.Pitch = !string.IsNullOrEmpty(st.NearPoleId) ? 0.58f : 0f;
                    bool wantPole = !string.IsNullOrEmpty(st.NearPoleId);
                    bool wantJump = (st.Grounded && IsNearDeckFrontEdge(st.Position, a, 2.2f)) || st.IsWallRunning;
                    float steer = 0f;
                    if (z >= 192f && z <= 218f) steer = st.Position.x > -2.0f ? -0.65f : 0f;
                    else if (z >= 220f && z <= 246f) steer = st.Position.x < 2.0f ? 0.65f : 0f;
                    else if (z >= 646f && z <= 674f) steer = st.Position.x > -2.0f ? -0.65f : 0f;
                    else if (z >= 676f && z <= 702f) steer = st.Position.x < 2.0f ? 0.65f : 0f;
                    else if (Mathf.Abs(st.Position.x) > 0.5f) steer = -Mathf.Clamp(st.Position.x * 0.4f, -0.6f, 0.6f);
                    return new MovementInput
                    {
                        Forward = 1f,
                        Right = steer,
                        SprintHeld = true,
                        JumpJustPressed = wantJump,
                        JumpHeld = wantJump,
                        InteractJustPressed = wantPole
                    };
                },
                check);
        }

        private static void SimulateAndCheckRoute(
            string routeLabel,
            string profilePath,
            Vector3 spawnPos,
            ArenaGeometry arena,
            RouteDefinition route,
            SimPilot pilot,
            Action<string, bool, string> check,
            float spawnYawDeg = 0f)
        {
            CharacterPhysicsProfile prof = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>(profilePath);
            check($"{routeLabel} Profile", prof != null, prof != null ? $"T={prof.upperTorsoMass}, G={prof.glutealMass}" : "MISSING");
            if (prof == null) return;

            PhysicsModifiers mods = prof.ComputeModifiers();
            DualMassSettings dms = prof.ToDualMassSettings();

            PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(spawnPos, spawnYawDeg * Mathf.Deg2Rad);
            var dm = new DualMassSystem();
            dm.Reset(Vector3.zero, true, in dms);

            var tracker = new StyleComboTracker(emitGlobalAudioEvents: false);
            var sourceCooldowns = new Dictionary<string, float>();
            bool wasGrounded = true;
            float airStartSpeed = 0f, airPeakHeading = 0f;
            Vector2 airLaunchDir = Vector2.up;
            bool airCarveAwarded = false;
            float highSpeedAccum = 0f, runClock = 0f;
            float lastCleanLand = -10f, lastSlideBoost = -10f;

            bool started = false;
            bool[] cpHit = new bool[route.checkpoints.Length];
            int[] cpMs = new int[route.checkpoints.Length];
            bool finished = false, fellVoid = false;
            int slams = 0, whips = 0, poles = 0, wallRuns = 0, wallKicks = 0, pads = 0;
            float peakSpd = 0f;
            double runMs = 0.0;
            int finishMs = -1;

            void TriggerCd(string key, StyleSkillKind sk, float cd)
            {
                if (sourceCooldowns.TryGetValue(key, out float ready) && runClock < ready) return;
                sourceCooldowns[key] = runClock + cd;
                tracker.TriggerSkill(sk);
            }

            for (int step = 0; step < 12000; step++)
            {
                MovementInput inp = pilot(ref st, arena, dm.IsSlamWindowActive);
                MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
                DualMassEvents dmEv = dm.Step(ref st, in inp, in ev, in dms, Dt);

                float hSpd = KinetaPhysics.HorizontalSpeed(st.Velocity);
                peakSpd = Mathf.Max(peakSpd, hSpd);

                if (dmEv.SlamBounceTriggered) slams++;
                if (dmEv.InertiaWhipTriggered) whips++;
                if (ev.PoleSlingshot) poles++;
                if (ev.WallRunStarted) wallRuns++;
                if (ev.WallJumped) wallKicks++;
                if (ev.LaunchPadTriggered) pads++;

                Vector3 center = st.Position + Vector3.up * (st.CapsuleHeight * 0.5f);
                if (!started && (route.ContainsPoint(in route.startGate, center) || Vector3.Distance(st.Position, spawnPos) > 2.2f))
                    started = true;

                if (started)
                {
                    runMs += Dt * 1000.0;
                    runClock += Dt;
                    tracker.Step(Dt, hSpd);

                    if (ev.WallRunStarted) TriggerCd($"w_{Mathf.RoundToInt(st.Position.x / 3f)}_{Mathf.RoundToInt(st.Position.z / 8f)}", StyleSkillKind.WallRun, 2.5f);
                    if (ev.WallJumped) TriggerCd($"k_{Mathf.RoundToInt(st.Position.x / 3f)}_{Mathf.RoundToInt(st.Position.z / 8f)}", StyleSkillKind.WallKick, 2.0f);
                    if (ev.PoleSlingshot) TriggerCd("p_" + (st.LastPoleId ?? "a"), StyleSkillKind.SpeedPole, 2.5f);
                    if (ev.SlideStarted && hSpd >= KinetaPhysics.SlideEntryMinSpeed && (runClock - lastSlideBoost) >= 0.75f)
                    {
                        lastSlideBoost = runClock;
                        tracker.TriggerSkill(StyleSkillKind.SlideBoost);
                    }
                    if (dmEv.SlamBounceTriggered) tracker.TriggerSkill(StyleSkillKind.SlamBounce);
                    if (dmEv.InertiaWhipTriggered) tracker.TriggerSkill(StyleSkillKind.InertiaWhip);
                    if (ev.Landed && !dmEv.SlamBounceTriggered && hSpd >= 9.5f && ev.ImpactSpeed >= 5.0f && (runClock - lastCleanLand) >= 1.25f)
                    {
                        lastCleanLand = runClock;
                        tracker.TriggerSkill(StyleSkillKind.CleanLanding);
                    }

                    if (wasGrounded && !st.Grounded)
                    {
                        airStartSpeed = hSpd;
                        airPeakHeading = 0f;
                        airLaunchDir = hSpd > 0.5f ? new Vector2(st.Velocity.x / hSpd, st.Velocity.z / hSpd) : Vector2.up;
                        airCarveAwarded = false;
                    }
                    else if (!st.Grounded && !airCarveAwarded && !ev.PoleSlingshot)
                    {
                        bool gained = hSpd >= airStartSpeed + 1.8f;
                        bool carved = false;
                        if (hSpd >= 10.5f)
                        {
                            Vector2 curDir = new Vector2(st.Velocity.x / hSpd, st.Velocity.z / hSpd);
                            float deg = Mathf.Acos(Mathf.Clamp(Vector2.Dot(airLaunchDir, curDir), -1f, 1f)) * Mathf.Rad2Deg;
                            if (deg > airPeakHeading) airPeakHeading = deg;
                            carved = airPeakHeading >= 28f;
                        }
                        if (gained || carved)
                        {
                            airCarveAwarded = true;
                            tracker.TriggerSkill(StyleSkillKind.AirCarve);
                        }
                    }
                    wasGrounded = st.Grounded;

                    if (hSpd > 18f)
                    {
                        highSpeedAccum += Dt;
                        if (highSpeedAccum >= 1f)
                        {
                            highSpeedAccum -= 1f;
                            tracker.AddOverdriveBonus(50);
                        }
                    }
                }

                for (int c = 0; c < route.checkpoints.Length; c++)
                {
                    if (!cpHit[c] && ContainsGateAir(route.checkpoints[c].TriggerCenter, route.checkpoints[c].TriggerHalfExtents, route.checkpoints[c].TriggerYawDeg, center, 18f))
                    {
                        cpHit[c] = true;
                        cpMs[c] = Mathf.RoundToInt((float)runMs);
                    }
                }

                if (cpHit.All(x => x) && ContainsGateAir(route.finishGate.TriggerCenter, route.finishGate.TriggerHalfExtents, route.finishGate.TriggerYawDeg, center, 16f))
                {
                    finished = true;
                    finishMs = Mathf.RoundToInt((float)runMs);
                    break;
                }

                if (st.Position.y < route.voidKillY) { fellVoid = true; break; }
            }

            // Evaluate legitimate 3-Star / S-Rank AND verify strict rejection when a requirement is missed!
            int starsClean = tracker.EvaluateMasteryStars(finishMs, route, fallOrRespawnCount: 0);
            ChemistryRank rankClean = RouteRunManager.EvaluateRank(tracker.TotalStyleScore, finishMs, route, tracker.PeakRank, fallOrRespawnCount: 0);

            int starsWithFall = tracker.EvaluateMasteryStars(finishMs, route, fallOrRespawnCount: 1);
            ChemistryRank rankWithFall = RouteRunManager.EvaluateRank(tracker.TotalStyleScore, finishMs, route, tracker.PeakRank, fallOrRespawnCount: 1);
            int starsOverPar = tracker.EvaluateMasteryStars(route.parTimeMs + 3000, route, fallOrRespawnCount: 0);
            int starsLowStyle = tracker.EvaluateMasteryStars(finishMs, route, fallOrRespawnCount: 0);
            ChemistryRank rankLowStyle = RouteRunManager.EvaluateRank(route.styleTarget - 200, finishMs, route, StyleRank.A, fallOrRespawnCount: 0);

            bool strictChecksOk = starsWithFall < 3 && rankWithFall < ChemistryRank.S &&
                                  starsOverPar < 3 && rankLowStyle < ChemistryRank.S &&
                                  starsWithFall >= 1 && starsOverPar >= 1;

            bool withinMinuteBand = finishMs >= 50000 && finishMs <= 70000;
            bool withinStrictLimits = finishMs >= 30000 && finishMs <= 90000;
            bool underCap = peakSpd <= KinetaPhysics.MaxHorizontalSpeedHardCap + 0.05f;

            check(routeLabel,
                finished && !fellVoid && cpHit.All(x => x) && arena.LaunchPads.Count == 0 && pads == 0 &&
                withinMinuteBand && withinStrictLimits && finishMs <= route.parTimeMs &&
                underCap && starsClean == 3 && rankClean == ChemistryRank.S && strictChecksOk,
                $"finished={finished}, void={fellVoid}, time={finishMs / 1000f:F2}s (S-par={route.parTimeMs / 1000f:F2}s), CPs=[{string.Join(",", cpMs)}], style={tracker.TotalStyleScore}/{route.styleTarget} (peak={tracker.PeakRank}), rank={rankClean}, stars={starsClean}, strictReject={strictChecksOk}, slams={slams}, whips={whips}, poles={poles}, wallR={wallRuns}, pads={pads}, peak={peakSpd:F1} m/s");
        }

        private static bool ContainsGateAir(Vector3 center, Vector3 halfExtents, float yawDeg, Vector3 point, float extraTopY)
        {
            float dx = point.x - center.x;
            float dz = point.z - center.z;
            if (Mathf.Abs(yawDeg) >= 0.001f)
            {
                float rad = yawDeg * Mathf.Deg2Rad;
                float cosY = Mathf.Cos(rad);
                float sinY = Mathf.Sin(rad);
                float lx = dx * cosY - dz * sinY;
                float lz = dx * sinY + dz * cosY;
                dx = lx;
                dz = lz;
            }
            return Mathf.Abs(dx) <= halfExtents.x &&
                   Mathf.Abs(dz) <= halfExtents.z &&
                   point.y >= center.y - halfExtents.y &&
                   point.y <= center.y + halfExtents.y + extraTopY;
        }

        private static bool IsOnDownhillRamp(Vector3 pos, ArenaGeometry arena)
        {
            foreach (ArenaRamp r in arena.Ramps)
            {
                if (r.RiseDir == RampRiseDir.NegZ && pos.x >= r.MinX && pos.x <= r.MaxX && pos.z >= r.MinZ - 1f && pos.z <= r.MaxZ + 1f)
                    return true;
            }
            return false;
        }

        private static bool IsNearDeckFrontEdge(Vector3 pos, ArenaGeometry arena, float margin)
        {
            foreach (ArenaBox b in arena.Boxes)
            {
                if (b.WallRunnable) continue;
                if (pos.x >= b.MinX && pos.x <= b.MaxX && Mathf.Abs(pos.y - b.MaxY) < 0.6f &&
                    pos.z >= b.MaxZ - margin && pos.z <= b.MaxZ + 0.3f)
                {
                    bool continued = false;
                    foreach (ArenaRamp r in arena.Ramps)
                        if (Mathf.Abs(r.MinZ - b.MaxZ) < 1.0f && pos.x >= r.MinX && pos.x <= r.MaxX) continued = true;
                    foreach (ArenaBox b2 in arena.Boxes)
                        if (!b2.WallRunnable && b2.Id != b.Id && Mathf.Abs(b2.MinZ - b.MaxZ) < 1.0f && Mathf.Abs(b2.MaxY - b.MaxY) < 0.8f && pos.x >= b2.MinX && pos.x <= b2.MaxX) continued = true;
                    if (!continued) return true;
                }
            }
            return false;
        }

        private static bool HasLowLintelAhead(Vector3 pos, ArenaGeometry arena)
        {
            foreach (ArenaBox b in arena.Boxes)
            {
                if (b.MinY > pos.y + 0.5f && b.MinY < pos.y + 2.0f && pos.z >= b.MinZ - 12f && pos.z <= b.MaxZ + 4f)
                    return true;
            }
            return false;
        }
    }
}
