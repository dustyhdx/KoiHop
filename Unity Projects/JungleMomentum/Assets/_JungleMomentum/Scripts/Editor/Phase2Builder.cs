using System.Collections.Generic;
using System.IO;
using TMPro;
using UniVRM10;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    public static class Phase2Builder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string ProfilesDir = RootDir + "/Data/Profiles";
        private const string MaterialsDir = RootDir + "/Art/Materials/Temple";
        private const string SolanaVrmPath = RootDir + "/Art/Characters/Solana/Solana.vrm";
        private const string SolanaMeshesDir = RootDir + "/Art/Characters/Solana";
        private const string WhiteSpritePath = RootDir + "/Art/UI/WhitePixel.png";
        private const string RouteScenePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";

        [MenuItem("Jungle Momentum/Phase 2/Build Solana & Cascading Temple Chutes")]
        public static void BuildMenu()
        {
            BuildPhase2();
        }

        [CliCommand("build-phase2", "Build Cascading Temple Chutes route scene with Solana VRM 1.0, checkpoints, Finish Gate, and Route HUD", MainThreadRequired = true)]
        public static string BuildPhase2()
        {
            EnsureFolder(MaterialsDir);
            EnsureFirstPersonHiddenLayer();

            CharacterPhysicsProfile[] profiles = LoadAllProfiles();
            CharacterPhysicsProfile solanaProfile = FindProfile(profiles, "solana");
            if (solanaProfile == null)
                throw new System.InvalidOperationException("Profile_Solana.asset missing. Run build-phase1 first.");

            GameObject solanaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SolanaVrmPath);
            if (solanaPrefab == null)
                throw new System.InvalidOperationException($"Solana VRM 1.0 not found at {SolanaVrmPath}");

            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            TemplePalette pal = CreateTempleMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupSunlitJungleLighting();

            SolanaTempleRouteData.Build(
                out ArenaGeometry arena,
                out RouteDefinition route,
                out List<RouteBoxSpec> boxSpecs,
                out List<RouteRampSpec> rampSpecs);

            GameObject routeRoot = new GameObject("CascadingTempleChutes");
            ArenaGeometryProvider provider = routeRoot.AddComponent<ArenaGeometryProvider>();
            provider.SetArenaData(arena, SolanaTempleRouteData.SpawnPos, SolanaTempleRouteData.SpawnYawDeg);

            BuildTempleProBuilderGeometry(routeRoot.transform, arena, route, boxSpecs, rampSpecs, pal);
            BuildJungleTempleBackdrop(routeRoot.transform, pal);

            JunglePlayerController player = BuildSolanaPlayerAndCameras(
                provider,
                solanaProfile,
                profiles,
                solanaPrefab,
                pal,
                out VrmCharacterRig vrmRig,
                out CinemachineBrain brain,
                out CinemachineCamera dateCam,
                out Transform dateAnchor);

            RouteRunManager runManager = routeRoot.AddComponent<RouteRunManager>();
            runManager.Configure(player, provider, route);

            BuildRouteHudCanvas(player, vrmRig, runManager, brain, dateCam, dateAnchor, whiteSprite);

            EditorSceneManager.SaveScene(scene, RouteScenePath);
            EnsureBuildScenesOrder();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg =
                $"Phase 2 built successfully:\n" +
                $"- Scene: {RouteScenePath}\n" +
                $"- Character: Solana VRM 1.0 ({SolanaVrmPath}) bound with VrmCharacterRig + MToon10 veil/cross\n" +
                $"- Route: {route.routeName} (Par={route.parTimeMs}ms, StyleTarget={route.styleTarget}, CPs={route.checkpoints.Length}, Boxes={arena.Boxes.Count}, Ramps={arena.Ramps.Count}, Poles={arena.Poles.Count}, Pads={arena.LaunchPads.Count})";
            Debug.Log(msg);
            return msg;
        }

        private struct TemplePalette
        {
            public Material StoneDeck;
            public Material GoldChute;
            public Material MossWallRun;
            public Material TempleLintel;
            public Material AccentPillar;
            public Material SpeedPole;
            public Material LaunchPad;
            public Material GateArch;
            public Material FinishGate;
            public Material JungleFoliage;
            public Material VeilBlackMToon;
            public Material VeilWhiteMToon;
            public Material CrossGoldMToon;
            public Material Shockwave;
        }

        private static TemplePalette CreateTempleMaterials()
        {
            return new TemplePalette
            {
                StoneDeck = UpsertUrpMat("Mat_TempleStone", Hex("#4A515E"), 0.18f, Color.black),
                GoldChute = UpsertUrpMat("Mat_TempleGoldChute", Hex("#E8A419"), 0.42f, Hex("#8C5500") * 0.45f),
                MossWallRun = UpsertUrpMat("Mat_TempleWallRun", Hex("#00B8D4"), 0.35f, Hex("#00607A") * 0.85f),
                TempleLintel = UpsertUrpMat("Mat_TempleLintel", Hex("#C82848"), 0.25f, Hex("#6E1025") * 0.55f),
                AccentPillar = UpsertUrpMat("Mat_TemplePillar", Hex("#343B47"), 0.15f, Color.black),
                SpeedPole = UpsertUrpMat("Mat_TemplePole", Hex("#FF2A85"), 0.6f, Hex("#FF2A85") * 1.4f),
                LaunchPad = UpsertUrpMat("Mat_TempleLaunchPad", Hex("#C4FF00"), 0.5f, Hex("#98CC00") * 1.35f),
                GateArch = UpsertUrpMat("Mat_CheckpointGate", Hex("#00E5FF"), 0.5f, Hex("#00B4D8") * 1.25f),
                FinishGate = UpsertUrpMat("Mat_FinishGate", Hex("#FFD000"), 0.65f, Hex("#FFD000") * 1.75f),
                JungleFoliage = UpsertUrpMat("Mat_JungleCanopy", Hex("#1D5C3E"), 0.12f, Color.black),
                VeilBlackMToon = UpsertMToon10Mat("Mat_SolanaVeilBlack", Hex("#14151B"), Hex("#090A0E")),
                VeilWhiteMToon = UpsertMToon10Mat("Mat_SolanaVeilWhite", Hex("#F4F6FA"), Hex("#BCC4D4")),
                CrossGoldMToon = UpsertMToon10Mat("Mat_SolanaCrossGold", Hex("#FFD000"), Hex("#B88200")),
                Shockwave = UpsertUrpMat("Mat_SolanaShockwave", Hex("#FFD000"), 0.2f, Hex("#FFD000") * 2.2f)
            };
        }

        private static Material UpsertUrpMat(string name, Color baseColor, float smoothness, Color emission)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material UpsertMToon10Mat(string name, Color litColor, Color shadeColor)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("VRM10/Universal Render Pipeline/MToon10");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_Color")) mat.SetColor("_Color", litColor);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", litColor);
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", shadeColor);
            if (mat.HasProperty("_DoubleSided")) mat.SetFloat("_DoubleSided", 1f);
            if (mat.HasProperty("_M_CullMode")) mat.SetFloat("_M_CullMode", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetupSunlitJungleLighting()
        {
            var sunGo = new GameObject("SunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.80f);
            sun.intensity = 1.85f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.62f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.44f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.20f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.34f, 0.56f, 0.64f);
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 380f;
        }

        private static void BuildTempleProBuilderGeometry(
            Transform parent,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            TemplePalette pal)
        {
            // Boxes
            foreach (var spec in boxSpecs)
            {
                ArenaBox b = spec.Box;
                Vector3 center = new Vector3((b.MinX + b.MaxX) * 0.5f, (b.MinY + b.MaxY) * 0.5f, (b.MinZ + b.MaxZ) * 0.5f);
                Vector3 size = new Vector3(b.MaxX - b.MinX, b.MaxY - b.MinY, b.MaxZ - b.MinZ);
                Material mat = spec.Style switch
                {
                    RouteSurfaceStyle.GoldChute => pal.GoldChute,
                    RouteSurfaceStyle.MossWallRun => pal.MossWallRun,
                    RouteSurfaceStyle.TempleLintel => pal.TempleLintel,
                    RouteSurfaceStyle.AccentPillar => pal.AccentPillar,
                    _ => pal.StoneDeck
                };
                CreateProBuilderCube(parent, b.Id, center, size, mat, addCollider: true);
            }

            // Ramps
            foreach (var spec in rampSpecs)
            {
                ArenaRamp r = spec.Ramp;
                Material mat = spec.Style == RouteSurfaceStyle.GoldChute ? pal.GoldChute : pal.StoneDeck;
                CreateProBuilderRamp(parent, r, mat);
            }

            // Speed Poles
            foreach (var p in arena.Poles)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, p.Radius, p.Height, 1, 0);
                pb.gameObject.name = p.Id;
                pb.transform.SetParent(parent, false);
                pb.transform.position = new Vector3(p.X, p.Y + p.Height * 0.5f, p.Z);
                FinalizePb(pb, pal.SpeedPole, false);

                ProBuilderMesh halo = ShapeGenerator.GenerateTorus(PivotLocation.Center, 12, 16, p.Radius * 2.4f, p.Radius * 0.5f, true, 360f, 360f, true);
                halo.gameObject.name = p.Id + "_Halo";
                halo.transform.SetParent(pb.transform, false);
                halo.transform.localPosition = new Vector3(0f, p.Height * 0.28f, 0f);
                FinalizePb(halo, pal.SpeedPole, false);
            }

            // Launch Pads
            foreach (var pad in arena.LaunchPads)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 20, pad.Radius, 0.24f, 0, 0);
                pb.gameObject.name = pad.Id;
                pb.transform.SetParent(parent, false);
                pb.transform.position = new Vector3(pad.X, pad.Y + 0.12f, pad.Z);
                FinalizePb(pb, pal.LaunchPad, false);
            }

            // Visual Start Gate, 3 Checkpoint Gates, and Grand Finish Gate (non-colliding arches)
            BuildGateArch(parent, "StartGateArch", new Vector3(0f, 32f, 0f), 11f, 6.0f, pal.FinishGate, pal.AccentPillar);
            foreach (var cp in route.checkpoints)
            {
                float floorY = cp.RespawnPosition.y;
                BuildGateArch(parent, $"Gate_{cp.Label.Replace(" ", "")}", new Vector3(cp.TriggerCenter.x, floorY, cp.TriggerCenter.z), 12f, 6.2f, pal.GateArch, pal.AccentPillar);
            }
            BuildGateArch(parent, "FinishGateArch", new Vector3(0f, 3f, 268f), 14f, 8.0f, pal.FinishGate, pal.AccentPillar);
        }

        private static void BuildGateArch(Transform parent, string name, Vector3 baseCenter, float spanWidth, float height, Material glowMat, Material pillarMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            float halfW = spanWidth * 0.5f;

            CreateProBuilderCube(root.transform, "PillarL", baseCenter + new Vector3(-halfW, height * 0.5f, 0f), new Vector3(0.9f, height, 0.9f), pillarMat, false);
            CreateProBuilderCube(root.transform, "PillarR", baseCenter + new Vector3(halfW, height * 0.5f, 0f), new Vector3(0.9f, height, 0.9f), pillarMat, false);
            CreateProBuilderCube(root.transform, "TopBeam", baseCenter + new Vector3(0f, height + 0.45f, 0f), new Vector3(spanWidth + 1.8f, 0.9f, 1.1f), glowMat, false);
            CreateProBuilderCube(root.transform, "FloorStrip", baseCenter + new Vector3(0f, 0.03f, 0f), new Vector3(spanWidth, 0.06f, 0.6f), glowMat, false);
        }

        private static void BuildJungleTempleBackdrop(Transform parent, TemplePalette pal)
        {
            var bg = new GameObject("JungleTempleVista");
            bg.transform.SetParent(parent, false);

            // Distant monolith temple columns & canopy blocks framing the sunlit ravine
            float[] zOffsets = { 10f, 55f, 105f, 155f, 205f, 255f };
            for (int i = 0; i < zOffsets.Length; i++)
            {
                float z = zOffsets[i];
                float sideX = 24f + (i % 2) * 8f;
                float h = 36f + (i % 3) * 10f;
                CreateProBuilderCube(bg.transform, $"RuinsColL_{i}", new Vector3(-sideX, 4f, z), new Vector3(5.5f, h, 5.5f), pal.AccentPillar, false);
                CreateProBuilderCube(bg.transform, $"CanopyL_{i}", new Vector3(-sideX, 4f + h * 0.5f + 2f, z), new Vector3(11f, 4.5f, 11f), pal.JungleFoliage, false);

                CreateProBuilderCube(bg.transform, $"RuinsColR_{i}", new Vector3(sideX, 2f, z + 14f), new Vector3(5.5f, h, 5.5f), pal.AccentPillar, false);
                CreateProBuilderCube(bg.transform, $"CanopyR_{i}", new Vector3(sideX, 2f + h * 0.5f + 2f, z + 14f), new Vector3(11f, 4.5f, 11f), pal.JungleFoliage, false);
            }
        }

        public static JunglePlayerController BuildSolanaPlayerRigForScene(
            ArenaGeometryProvider provider,
            out VrmCharacterRig vrmRig,
            out CinemachineBrain brain,
            out CinemachineCamera dateCam,
            out Transform dateAnchor)
        {
            EnsureFolder(MaterialsDir);
            EnsureFirstPersonHiddenLayer();

            CharacterPhysicsProfile[] profiles = LoadAllProfiles();
            CharacterPhysicsProfile solanaProfile = FindProfile(profiles, "solana");
            if (solanaProfile == null)
                throw new System.InvalidOperationException("Profile_Solana.asset missing.");

            GameObject solanaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SolanaVrmPath);
            if (solanaPrefab == null)
                throw new System.InvalidOperationException($"Solana VRM 1.0 not found at {SolanaVrmPath}");

            TemplePalette pal = CreateTempleMaterials();
            return BuildSolanaPlayerAndCameras(provider, solanaProfile, profiles, solanaPrefab, pal, out vrmRig, out brain, out dateCam, out dateAnchor);
        }

        private static JunglePlayerController BuildSolanaPlayerAndCameras(
            ArenaGeometryProvider provider,
            CharacterPhysicsProfile solanaProfile,
            CharacterPhysicsProfile[] allProfiles,
            GameObject solanaPrefab,
            TemplePalette pal,
            out VrmCharacterRig vrmRig,
            out CinemachineBrain brain,
            out CinemachineCamera dateCam,
            out Transform dateAnchor)
        {
            GameObject playerGo = new GameObject("JunglePlayer");
            playerGo.transform.position = provider.SpawnPosition;
            playerGo.layer = 2;

            JunglePlayerController controller = playerGo.AddComponent<JunglePlayerController>();

            // VrmCharacterRig hierarchy
            GameObject rigGo = new GameObject("SolanaVrmRig");
            rigGo.transform.SetParent(playerGo.transform, false);
            vrmRig = rigGo.AddComponent<VrmCharacterRig>();

            GameObject yawRoot = new GameObject("YawRoot");
            yawRoot.transform.SetParent(rigGo.transform, false);

            GameObject squashPivot = new GameObject("SquashStretchPivot");
            squashPivot.transform.SetParent(yawRoot.transform, false);

            GameObject vrmObj = (GameObject)PrefabUtility.InstantiatePrefab(solanaPrefab, squashPivot.transform);
            vrmObj.name = "Solana_VRM10";
            vrmObj.transform.localPosition = Vector3.zero;
            vrmObj.transform.localRotation = Quaternion.identity;
            SetLayerRecursive(vrmObj, 2);

            Vrm10Instance vrmInstance = vrmObj.GetComponent<Vrm10Instance>();
            Animator anim = vrmObj.GetComponent<Animator>();

            var fpHeadRenderers = new List<Renderer>();
            foreach (Renderer r in vrmObj.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Face" || r.name == "Hair")
                    fpHeadRenderers.Add(r);
            }

            // Attach stylized MToon10 Nun Veil + White Headband + Gold Cross Collar Accent (measured against Hair mesh)
            Transform[] veilPanels = AttachSolanaNunVeilAndCross(vrmObj, anim, pal, fpHeadRenderers);

            // Slam-Bounce shockwave ring
            GameObject shockRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shockRing.name = "SlamShockwaveRing";
            shockRing.layer = 2;
            shockRing.transform.SetParent(rigGo.transform, false);
            shockRing.transform.localScale = new Vector3(1f, 0.04f, 1f);
            Object.DestroyImmediate(shockRing.GetComponent<Collider>());
            Renderer shockRend = shockRing.GetComponent<Renderer>();
            shockRend.sharedMaterial = pal.Shockwave;
            shockRing.SetActive(false);

            vrmRig.BindVrm(
                yawRoot.transform,
                squashPivot.transform,
                vrmInstance,
                fpHeadRenderers.ToArray(),
                veilPanels,
                shockRing.transform,
                shockRend);

            // Camera Pivots
            GameObject camPivotGo = new GameObject("CameraPivot");
            camPivotGo.transform.SetParent(playerGo.transform, false);
            camPivotGo.transform.localPosition = new Vector3(0f, KinetaPhysics.StandEyeOffset, 0f);

            GameObject fpAnchorGo = new GameObject("FirstPersonAnchor");
            fpAnchorGo.transform.SetParent(playerGo.transform, false);
            fpAnchorGo.transform.localPosition = new Vector3(0f, KinetaPhysics.StandEyeOffset, 0f);

            // Main Camera + CinemachineBrain (silent / zero AudioSources)
            GameObject mainCamGo = new GameObject("Main Camera");
            mainCamGo.tag = "MainCamera";
            Camera cam = mainCamGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(103f, 16f / 9f);

            brain = mainCamGo.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.12f);

            // 3rd-Person Cinemachine Camera (DEFAULT — Priority 20)
            GameObject thirdCamGo = new GameObject("CM_ThirdPerson");
            CinemachineCamera thirdCam = thirdCamGo.AddComponent<CinemachineCamera>();
            thirdCam.Priority = 20;
            thirdCam.Target = new CameraTarget { TrackingTarget = camPivotGo.transform };
            LensSettings thirdLens = thirdCam.Lens;
            thirdLens.FieldOfView = cam.fieldOfView;
            thirdLens.NearClipPlane = 0.08f;
            thirdCam.Lens = thirdLens;

            CinemachineThirdPersonFollow tpf = thirdCamGo.AddComponent<CinemachineThirdPersonFollow>();
            tpf.Damping = Vector3.zero;
            tpf.ShoulderOffset = new Vector3(0.45f, 0.25f, 0f);
            tpf.VerticalArmLength = 0.15f;
            tpf.CameraSide = 1f;
            tpf.CameraDistance = 3.6f;
            tpf.AvoidObstacles.Enabled = false;

            CinemachineDeoccluder deoccluder = thirdCamGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~((1 << 2) | (1 << VrmCharacterRig.FirstPersonHiddenLayer));
            deoccluder.MinimumDistanceFromTarget = 0.45f;
            deoccluder.AvoidObstacles.Enabled = true;
            deoccluder.AvoidObstacles.CameraRadius = 0.28f;
            deoccluder.AvoidObstacles.DampingWhenOccluded = 0f;
            deoccluder.AvoidObstacles.Damping = 0.35f;

            // 1st-Person Cinemachine Camera (V toggle — Priority 10)
            GameObject firstCamGo = new GameObject("CM_FirstPerson");
            CinemachineCamera firstCam = firstCamGo.AddComponent<CinemachineCamera>();
            firstCam.Priority = 10;
            firstCam.Target = new CameraTarget { TrackingTarget = fpAnchorGo.transform };
            LensSettings firstLens = firstCam.Lens;
            firstLens.FieldOfView = cam.fieldOfView;
            firstLens.NearClipPlane = 0.06f;
            firstCam.Lens = firstLens;

            CinemachineHardLockToTarget hardLock = firstCamGo.AddComponent<CinemachineHardLockToTarget>();
            hardLock.Damping = 0f;
            CinemachineRotateWithFollowTarget rotFollow = firstCamGo.AddComponent<CinemachineRotateWithFollowTarget>();
            rotFollow.Damping = 0f;

            // Front-3/4 Date Scene Cinemachine Camera (Priority 5 while inactive -> 35 on Finish Gate DATE CLEAR!)
            GameObject dateAnchorGo = new GameObject("DateCameraAnchor");
            dateAnchorGo.transform.position = provider.SpawnPosition + new Vector3(0.4f, 1.48f, 1.5f);
            dateAnchor = dateAnchorGo.transform;

            GameObject dateCamGo = new GameObject("CM_DateCamera");
            dateCam = dateCamGo.AddComponent<CinemachineCamera>();
            dateCam.Priority = 5;
            dateCam.Target = new CameraTarget { TrackingTarget = dateAnchor };
            LensSettings dateLens = dateCam.Lens;
            dateLens.FieldOfView = 34f;
            dateLens.NearClipPlane = 0.08f;
            dateCam.Lens = dateLens;

            CinemachineHardLockToTarget dateLock = dateCamGo.AddComponent<CinemachineHardLockToTarget>();
            dateLock.Damping = 0f;
            CinemachineRotateWithFollowTarget dateRot = dateCamGo.AddComponent<CinemachineRotateWithFollowTarget>();
            dateRot.Damping = 0f;

            controller.ConfigureReferences(
                provider,
                solanaProfile,
                allProfiles,
                vrmRig,
                cam,
                camPivotGo.transform,
                fpAnchorGo.transform,
                thirdCam,
                firstCam);

            return controller;
        }

        private static Transform[] AttachSolanaNunVeilAndCross(GameObject vrmObj, Animator anim, TemplePalette pal, List<Renderer> fpHeadRenderers)
        {
            var chainBones = new List<Transform>();
            if (anim == null || !anim.isHuman) return chainBones.ToArray();

            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                // Measure actual Hair renderer vertices in Head-local space so headband & veil clear every strand by +2.5–3.5 cm
                List<Vector3> hairHeadPts = SampleHairVerticesInHeadSpace(vrmObj, head, out Vector3 hairMin, out Vector3 hairMax);
                float crownTopY = Mathf.Max(0.216f, hairMax.y);
                float maxRearHairZ = Mathf.Min(-0.202f, hairMin.z);
                float maxHairHalfX = Mathf.Max(0.173f, Mathf.Max(Mathf.Abs(hairMin.x), Mathf.Abs(hairMax.x)));

                var veilRoot = new GameObject("Solana_NunVeil");
                veilRoot.layer = 2;
                veilRoot.transform.SetParent(head, false);
                veilRoot.transform.localPosition = Vector3.zero;
                veilRoot.transform.localRotation = Quaternion.identity;

                // 1. Smooth curved fitted white headband seated cleanly OVER crown/bangs (+2.6 cm clearance)
                Mesh headbandMesh = CreateAndSaveCurvedHeadbandMesh(crownTopY, hairHeadPts);
                var bandGo = new GameObject("VeilHeadband");
                bandGo.layer = 2;
                bandGo.transform.SetParent(veilRoot.transform, false);
                var bandMf = bandGo.AddComponent<MeshFilter>();
                bandMf.sharedMesh = headbandMesh;
                var bandMr = bandGo.AddComponent<MeshRenderer>();
                bandMr.sharedMaterial = pal.VeilWhiteMToon;
                fpHeadRenderers?.Add(bandMr);

                // 2. 5-bone articulated cloth spine for smooth multi-segment draped veil sway
                const int boneCount = 5;
                Vector3[] boneLocalPos =
                {
                    new Vector3(0f, crownTopY + 0.032f, -0.025f), // Bone 0: Crown anchor
                    new Vector3(0f, -0.145f, -0.168f),            // Bone 1: Occiput / generous upper back-hair clearance
                    new Vector3(0f, -0.155f, -0.068f),            // Bone 2: Fuller mid-back hair clearance
                    new Vector3(0f, -0.155f, -0.022f),            // Bone 3: Lower back drape
                    new Vector3(0f, -0.155f, -0.010f)             // Bone 4: Hem tip
                };

                Transform parentTf = veilRoot.transform;
                for (int i = 0; i < boneCount; i++)
                {
                    var boneGo = new GameObject($"VeilBone_{i}");
                    boneGo.layer = 2;
                    boneGo.transform.SetParent(parentTf, false);
                    boneGo.transform.localPosition = boneLocalPos[i];
                    boneGo.transform.localRotation = Quaternion.identity;
                    chainBones.Add(boneGo.transform);
                    parentTf = boneGo.transform;
                }

                // 3. Smooth curved draped cloth mesh skinned across the 5-bone chain with guaranteed +2.5–3.5 cm hair clearance
                Mesh veilMesh = CreateAndSaveDrapedVeilMesh(veilRoot.transform, chainBones, crownTopY, maxRearHairZ, maxHairHalfX, hairHeadPts);
                var veilMeshGo = new GameObject("SolanaVeilCloth");
                veilMeshGo.layer = 2;
                veilMeshGo.transform.SetParent(veilRoot.transform, false);
                var smr = veilMeshGo.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = veilMesh;
                smr.bones = chainBones.ToArray();
                smr.rootBone = chainBones[0];
                smr.sharedMaterials = new[] { pal.VeilBlackMToon, pal.VeilWhiteMToon };
                smr.updateWhenOffscreen = true;
                fpHeadRenderers?.Add(smr);
            }

            // Small gold cross at collar
            Transform upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (upperChest == null) upperChest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (upperChest != null)
            {
                var crossRoot = new GameObject("Solana_CollarCross");
                crossRoot.layer = 2;
                crossRoot.transform.SetParent(upperChest, false);
                crossRoot.transform.localPosition = new Vector3(0f, 0.11f, 0.105f);
                MakeAccessoryPart(crossRoot.transform, "CrossVert", PrimitiveType.Cube, Vector3.zero, new Vector3(0.012f, 0.056f, 0.008f), pal.CrossGoldMToon, null);
                MakeAccessoryPart(crossRoot.transform, "CrossHoriz", PrimitiveType.Cube, new Vector3(0f, 0.01f, 0f), new Vector3(0.036f, 0.011f, 0.008f), pal.CrossGoldMToon, null);
            }

            return chainBones.ToArray();
        }

        private static List<Vector3> SampleHairVerticesInHeadSpace(GameObject vrmObj, Transform head, out Vector3 minH, out Vector3 maxH)
        {
            var pts = new List<Vector3>();
            minH = new Vector3(-0.17f, -0.31f, -0.20f);
            maxH = new Vector3(0.17f, 0.216f, 0.118f);
            if (vrmObj == null || head == null) return pts;

            SkinnedMeshRenderer hairSmr = null;
            foreach (var r in vrmObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "Hair") { hairSmr = r; break; }
            }
            if (hairSmr == null) return pts;

            var baked = new Mesh();
            hairSmr.BakeMesh(baked);
            Vector3[] verts = baked.vertices;
            if (verts != null && verts.Length > 0)
            {
                minH = new Vector3(99f, 99f, 99f);
                maxH = new Vector3(-99f, -99f, -99f);
                int step = Mathf.Max(1, verts.Length / 1500);
                for (int i = 0; i < verts.Length; i += step)
                {
                    Vector3 w = hairSmr.transform.TransformPoint(verts[i]);
                    Vector3 hl = head.InverseTransformPoint(w);
                    minH = Vector3.Min(minH, hl);
                    maxH = Vector3.Max(maxH, hl);
                    pts.Add(hl);
                }
            }
            Object.DestroyImmediate(baked);
            return pts;
        }

        private static Mesh CreateAndSaveCurvedHeadbandMesh(float crownTopY, List<Vector3> hairHeadPts)
        {
            const int uSegs = 26;
            const int vSegs = 5;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Arch cleanly OVER the measured crown/bangs (+3.6 cm clearance above crownTopY)
            float centerY = 0.095f;
            float centerZ = 0.015f;
            float radiusX = 0.142f;
            float radiusY = (crownTopY + 0.038f) - centerY;
            const float bandWidth = 0.050f;

            for (int j = 0; j <= vSegs; j++)
            {
                float vf = (float)j / vSegs;
                float zOff = Mathf.Lerp(0.075f, 0.075f - bandWidth, vf);
                float bulge = Mathf.Sin(vf * Mathf.PI) * 0.006f;

                for (int i = 0; i <= uSegs; i++)
                {
                    float uf = (float)i / uSegs;
                    float angle = Mathf.Lerp(-86f, 86f, uf) * Mathf.Deg2Rad;
                    float x = Mathf.Sin(angle) * (radiusX + bulge);
                    float y = centerY + Mathf.Cos(angle) * (radiusY + bulge);
                    float z = centerZ + zOff - (1f - Mathf.Cos(angle)) * 0.054f;
                    Vector3 p = new Vector3(x, y, z);

                    // Push radially outward from head center if any crown hair strand comes within 2.4 cm
                    p = EnforceHairClearance(p, hairHeadPts, 0.024f, new Vector3(0f, 0.095f, 0.0f), pushRearOnly: false);
                    verts.Add(p);
                    uvs.Add(new Vector2(uf, vf));
                }
            }

            int stride = uSegs + 1;
            for (int j = 0; j < vSegs; j++)
            {
                for (int i = 0; i < uSegs; i++)
                {
                    int a = j * stride + i;
                    int b = a + 1;
                    int c = (j + 1) * stride + i;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "SolanaHeadbandMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, SolanaMeshesDir + "/SolanaHeadbandMesh.asset");
        }

        private static Mesh CreateAndSaveDrapedVeilMesh(
            Transform veilRoot,
            List<Transform> bones,
            float crownTopY,
            float maxRearHairZ,
            float maxHairHalfX,
            List<Vector3> hairHeadPts)
        {
            const int uSegs = 28;
            const int vSegs = 22;
            int stride = uSegs + 1;

            var verts = new List<Vector3>((uSegs + 1) * (vSegs + 1));
            var uvs = new List<Vector2>((uSegs + 1) * (vSegs + 1));
            var weights = new List<BoneWeight>((uSegs + 1) * (vSegs + 1));
            var mainTris = new List<int>();
            var trimTris = new List<int>();

            float crownStartY = crownTopY + 0.038f; // +3.8 cm above measured crown hair, tucked right beneath headband back edge
            float rearClearZ = maxRearHairZ - 0.068f; // Extra +3.0-3.5 cm rear-center clearance behind fullest back hair
            float minMidWidth = Mathf.Max(0.252f, maxHairHalfX + 0.075f);

            for (int j = 0; j <= vSegs; j++)
            {
                float v = (float)j / vSegs;

                float domeT = Mathf.Clamp01(v / 0.24f);
                float drapeT = Mathf.Clamp01((v - 0.24f) / 0.76f);

                // Smooth crown dome curving generously over her fuller silver hair (extra rear-center clearance)
                float baseY = Mathf.Lerp(crownStartY, 0.105f, Mathf.Sin(domeT * Mathf.PI * 0.5f)) - drapeT * 0.545f;
                float backZ = Mathf.Lerp(0.055f, -0.205f, Mathf.Sin(domeT * Mathf.PI * 0.5f)) - Mathf.Sin(drapeT * Mathf.PI * 0.65f) * Mathf.Max(0.088f, Mathf.Abs(rearClearZ + 0.205f));

                // Smooth flared mantle wider than side hair, tapering gracefully toward the white-trimmed cathedral hem
                float flare = Mathf.Sin(Mathf.Pow(drapeT, 0.72f) * Mathf.PI * 0.80f);
                float halfWidthX = Mathf.Lerp(0.146f, minMidWidth, flare) * Mathf.Lerp(1f, 0.86f, Mathf.Pow(drapeT, 2.2f));
                float arcDepthZ = Mathf.Lerp(0.112f, 0.082f, drapeT);

                // Organic vertical cloth folds
                float pleatAmp = Mathf.SmoothStep(0.15f, 0.85f, v) * 0.011f;

                float boneF = v * (bones.Count - 1);
                int b0 = Mathf.Clamp(Mathf.FloorToInt(boneF), 0, bones.Count - 1);
                int b1 = Mathf.Clamp(b0 + 1, 0, bones.Count - 1);
                float w1 = boneF - b0;
                float w0 = 1f - w1;

                for (int i = 0; i <= uSegs; i++)
                {
                    float u = (float)i / uSegs;
                    float centered = (u - 0.5f) * 2f; // -1 (left) .. 0 (center back) .. +1 (right)
                    float angle = centered * Mathf.Lerp(88f, 68f, drapeT) * Mathf.Deg2Rad;

                    float sinA = Mathf.Sin(angle);
                    float cosA = Mathf.Cos(angle);

                    float pleat = Mathf.Cos(centered * Mathf.PI * 3f) * pleatAmp;
                    // Extra rear-center dome/drape clearance bulge (+3.2 cm at center-back where back hair is thickest)
                    float rearCenterBulge = cosA * cosA * Mathf.Sin(Mathf.Clamp01(v * 1.15f) * Mathf.PI) * 0.032f;
                    float x = sinA * (halfWidthX + pleat * 0.5f);
                    float z = backZ + (1f - cosA) * arcDepthZ - pleat - rearCenterBulge;

                    float crownDipY = (1f - cosA) * Mathf.Lerp(0.095f, 0.0f, domeT);
                    float hemArchDrop = cosA * 0.055f * Mathf.Pow(drapeT, 1.5f);
                    float y = baseY - crownDipY - hemArchDrop;

                    Vector3 p = new Vector3(x, y, z);

                    // Enforce measured +3.8 cm clearance outside every Hair vertex so zero strands poke through crown, side, or back
                    p = EnforceHairClearance(p, hairHeadPts, 0.038f, new Vector3(0f, Mathf.Min(y, 0.095f), 0.02f), pushRearOnly: drapeT > 0.12f);

                    verts.Add(p);
                    uvs.Add(new Vector2(u, v));
                    weights.Add(new BoneWeight { boneIndex0 = b0, weight0 = w0, boneIndex1 = b1, weight1 = w1 });
                }
            }

            // Light Laplacian smoothing pass on drape rows ONLY (preserve full crown clearance on j <= 4!)
            for (int pass = 0; pass < 2; pass++)
            {
                var smoothed = new List<Vector3>(verts);
                for (int j = 5; j < vSegs; j++)
                {
                    for (int i = 1; i < uSegs; i++)
                    {
                        int idx = j * stride + i;
                        Vector3 avg = 0.25f * (verts[idx - 1] + verts[idx + 1] + verts[idx - stride] + verts[idx + stride]);
                        smoothed[idx] = Vector3.Lerp(verts[idx], avg, 0.35f);
                    }
                }
                verts = smoothed;
            }

            for (int j = 0; j < vSegs; j++)
            {
                for (int i = 0; i < uSegs; i++)
                {
                    int a = j * stride + i;
                    int b = a + 1;
                    int c = (j + 1) * stride + i;
                    int d = c + 1;

                    bool isTrim = (j >= vSegs - 1) || (i == 0) || (i == uSegs - 1);
                    List<int> dst = isTrim ? trimTris : mainTris;
                    dst.Add(a); dst.Add(c); dst.Add(d);
                    dst.Add(a); dst.Add(d); dst.Add(b);
                }
            }

            var bindposes = new Matrix4x4[bones.Count];
            for (int i = 0; i < bones.Count; i++)
                bindposes[i] = bones[i].worldToLocalMatrix * veilRoot.localToWorldMatrix;

            var mesh = new Mesh { name = "SolanaVeilMesh" };
            mesh.subMeshCount = 2;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(mainTris, 0);
            mesh.SetTriangles(trimTris, 1);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindposes;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMeshAsset(mesh, SolanaMeshesDir + "/SolanaVeilMesh.asset");
        }

        private static Vector3 EnforceHairClearance(Vector3 p, List<Vector3> hairPts, float margin, Vector3 radialOrigin, bool pushRearOnly)
        {
            if (hairPts == null || hairPts.Count == 0) return p;

            Vector3 dir = p - radialOrigin;
            if (pushRearOnly && dir.z > 0f) dir.z = -0.25f;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.back;
            dir.Normalize();

            float maxExtraPush = 0f;
            for (int i = 0; i < hairPts.Count; i++)
            {
                Vector3 h = hairPts[i];
                if (Mathf.Abs(h.y - p.y) > 0.055f) continue;
                if (pushRearOnly && h.z > 0.02f) continue; // ignore front bangs on back drape

                float dx = p.x - h.x;
                float dy = p.y - h.y;
                float dz = p.z - h.z;
                float distSq = dx * dx + dy * dy + dz * dz;
                if (distSq < margin * margin)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float needed = margin - dist;
                    if (needed > maxExtraPush) maxExtraPush = needed;
                }
            }

            if (maxExtraPush > 0f)
                p += dir * maxExtraPush;
            return p;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
                AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void EnsureFirstPersonHiddenLayer()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var layersProp = so.FindProperty("layers");
            if (layersProp != null && layersProp.arraySize > VrmCharacterRig.FirstPersonHiddenLayer)
            {
                var slot = layersProp.GetArrayElementAtIndex(VrmCharacterRig.FirstPersonHiddenLayer);
                if (slot != null && slot.stringValue != "FirstPersonHidden")
                {
                    slot.stringValue = "FirstPersonHidden";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static GameObject MakeAccessoryPart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, List<Renderer> fpList)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            fpList?.Add(r);
            return go;
        }

        private static void BuildRouteHudCanvas(
            JunglePlayerController player,
            VrmCharacterRig vrmRig,
            RouteRunManager runManager,
            CinemachineBrain brain,
            CinemachineCamera dateCam,
            Transform dateAnchor,
            Sprite whiteSprite)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            GameObject canvasGo = new GameObject("HUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            SpeedometerHud speedHud = canvasGo.AddComponent<SpeedometerHud>();
            RouteHud routeHud = canvasGo.AddComponent<RouteHud>();
            DateSceneHud dateHud = canvasGo.AddComponent<DateSceneHud>();
            DateSceneController dateController = canvasGo.AddComponent<DateSceneController>();

            // --- TOP-LEFT CHARACTER CARD ---
            RectTransform charPanel = CreatePanel(canvasGo.transform, "CharacterCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(490f, 110f), Hex("#0F131A", 0.90f), whiteSprite);
            charPanel.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            AddOutline(charPanel.gameObject, Color.black, 3f);

            UnityEngine.UI.Image charStripe = CreateImage(charPanel, "AccentStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);
            TMP_Text charNameTxt = CreateTmp(charPanel, "CharacterName", "SOLANA  SLIDE & BOUNCE", 28f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(24f, 22f), new Vector2(455f, 38f), new Vector2(0f, 0.5f));
            TMP_Text charStatsTxt = CreateTmp(charPanel, "CharacterStats", "BOTTOM-BASED  |  TORSO 0.7  GLUTE 2.0", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(24f, -10f), new Vector2(455f, 24f), new Vector2(0f, 0.5f));
            TMP_Text camModeTxt = CreateTmp(charPanel, "CameraMode", "CAM: 3RD PERSON [V]  |  [1-4] CAST", 14f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#94A3B8"), new Vector2(24f, -34f), new Vector2(455f, 22f), new Vector2(0f, 0.5f));

            // --- TOP-CENTER ROUTE TIMER & SPLITS CARD ---
            RectTransform timerPanel = CreatePanel(canvasGo.transform, "TimerCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(520f, 118f), Hex("#0F131A", 0.92f), whiteSprite);
            AddOutline(timerPanel.gameObject, Color.black, 3f);
            CreateImage(timerPanel, "TimerTopStripe", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f), Hex("#FFD000"), whiteSprite);

            TMP_Text sectionTxt = CreateTmp(timerPanel, "SectionLabel", "SECTION 1 · SUNLIT DESCENT STEPS   |   CP 0/3", 15f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, -12f), new Vector2(500f, 22f), new Vector2(0.5f, 1f));
            TMP_Text timerTxt = CreateTmp(timerPanel, "TimerValue", "00:00.000", 52f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -34f), new Vector2(480f, 56f), new Vector2(0.5f, 1f));
            TMP_Text pbParTxt = CreateTmp(timerPanel, "PbAndPar", "PB --:--.---   |   PAR 00:28.000", 15f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#CBD5E1"), new Vector2(0f, -92f), new Vector2(480f, 22f), new Vector2(0.5f, 1f));

            TMP_Text splitTxt = CreateTmp(canvasGo.transform, "SplitDeltaFlash", "CP 1  00:08.120  -0.420s", 26f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#80FF40"), new Vector2(0f, -152f), new Vector2(560f, 36f), new Vector2(0.5f, 1f));
            splitTxt.gameObject.SetActive(false);

            // --- TOP-RIGHT STYLE & CHEMISTRY RANK CARD ---
            RectTransform stylePanel = CreatePanel(canvasGo.transform, "StyleCard", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(390f, 110f), Hex("#0F131A", 0.90f), whiteSprite);
            stylePanel.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            AddOutline(stylePanel.gameObject, Color.black, 3f);

            RectTransform rankBox = CreatePanel(stylePanel, "RankBadge", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(76f, 76f), Hex("#94A3B8"), whiteSprite);
            AddOutline(rankBox.gameObject, Color.black, 3f);
            UnityEngine.UI.Image rankBg = rankBox.GetComponent<UnityEngine.UI.Image>();
            TMP_Text rankTxt = CreateTmp(rankBox, "RankText", "C", 48f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.black, Vector2.zero, new Vector2(72f, 72f), new Vector2(0.5f, 0.5f));

            TMP_Text styleTxt = CreateTmp(stylePanel, "StyleScore", "STYLE  0 / 1200", 22f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(18f, -20f), new Vector2(276f, 30f), new Vector2(0f, 1f));
            UnityEngine.UI.Image styleBar = CreateFilledBar(stylePanel, "StyleBar", new Vector2(18f, 34f), new Vector2(276f, 14f), Hex("#FFD000"), whiteSprite);
            TMP_Text feedTxt = CreateTmp(canvasGo.transform, "StyleFeed", "+250 SLAM-BOUNCE!", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Hex("#FFD000"), new Vector2(-34f, -150f), new Vector2(460f, 30f), new Vector2(1f, 1f));
            feedTxt.gameObject.SetActive(false);

            // --- BOTTOM-RIGHT SPEEDOMETER & STATE CARD ---
            RectTransform speedPanel = CreatePanel(canvasGo.transform, "SpeedometerCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(416f, 196f), Hex("#0F131A", 0.92f), whiteSprite);
            speedPanel.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            AddOutline(speedPanel.gameObject, Color.black, 3f);
            UnityEngine.UI.Image speedStripe = CreateImage(speedPanel, "SpeedAccentStripe", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);

            RectTransform stateBadge = CreatePanel(speedPanel, "StateBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(150f, 34f), Hex("#28303D"), whiteSprite);
            AddOutline(stateBadge.gameObject, Color.black, 2f);
            UnityEngine.UI.Image stateBg = stateBadge.GetComponent<UnityEngine.UI.Image>();
            TMP_Text stateTxt = CreateTmp(stateBadge, "StateText", "GROUND", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, Vector2.zero, new Vector2(146f, 32f), new Vector2(0.5f, 0.5f));

            TMP_Text peakTxt = CreateTmp(speedPanel, "PeakSpeed", "PEAK 00.0 m/s", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, Hex("#94A3B8"), new Vector2(-24f, -18f), new Vector2(190f, 26f), new Vector2(1f, 1f));
            TMP_Text speedTxt = CreateTmp(speedPanel, "SpeedValue", "00.0", 68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Color.white, new Vector2(-92f, -52f), new Vector2(280f, 76f), new Vector2(1f, 1f));
            CreateTmp(speedPanel, "SpeedUnit", "m/s", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.BottomLeft, Hex("#94A3B8"), new Vector2(-22f, -86f), new Vector2(62f, 34f), new Vector2(1f, 1f));

            CreateTmp(speedPanel, "SprintLabel", "PACE", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 35f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image sprintBar = CreateFilledBar(speedPanel, "SprintBar", new Vector2(78f, 44f), new Vector2(310f, 12f), Hex("#FFD000"), whiteSprite);
            CreateTmp(speedPanel, "SpringLabel", "MASS", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 11f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image upperBar = CreateFilledBar(speedPanel, "UpperSpringBar", new Vector2(78f, 20f), new Vector2(148f, 10f), Hex("#00E5FF"), whiteSprite);
            UnityEngine.UI.Image lowerBar = CreateFilledBar(speedPanel, "LowerSpringBar", new Vector2(240f, 20f), new Vector2(148f, 10f), Hex("#FF2A85"), whiteSprite);

            // --- BOTTOM-LEFT CONTROLS STRIP ---
            RectTransform ctrlPanel = CreatePanel(canvasGo.transform, "ControlsStrip", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(960f, 38f), Hex("#0F131A", 0.85f), whiteSprite);
            AddOutline(ctrlPanel.gameObject, Color.black, 2f);
            CreateTmp(ctrlPanel, "ControlsText", "WASD Move  |  SPACE Jump  |  SHIFT Sprint  |  C Slide  |  Q/E Lean & Pole  |  V Cam  |  R Restart  |  H Hub  |  Esc Pause", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#E2E8F0"), new Vector2(16f, 0f), new Vector2(928f, 32f), new Vector2(0f, 0.5f));

            // --- CENTER CROSSHAIR, POLE PROMPT, TECHNIQUE BANNER, PAUSE & FINISH OVERLAYS ---
            UnityEngine.UI.Image crosshairImg = CreateImage(canvasGo.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.85f), whiteSprite);

            TMP_Text poleTxt = CreateTmp(canvasGo.transform, "PolePrompt", "[E / SPACE] KINETIC SLINGSHOT", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, -64f), new Vector2(460f, 36f), new Vector2(0.5f, 0.5f));
            poleTxt.gameObject.SetActive(false);

            TMP_Text techTxt = CreateTmp(canvasGo.transform, "TechniqueBanner", "SLAM-BOUNCE!", 38f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, 130f), new Vector2(640f, 54f), new Vector2(0.5f, 0.5f));
            techTxt.gameObject.SetActive(false);

            RectTransform pausePanel = CreatePanel(canvasGo.transform, "PauseOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 110f), Hex("#0F131A", 0.92f), whiteSprite);
            AddOutline(pausePanel.gameObject, Color.black, 3f);
            CreateTmp(pausePanel, "PauseTitle", "PAUSED", 34f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, 18f), new Vector2(420f, 42f), new Vector2(0.5f, 0.5f));
            CreateTmp(pausePanel, "PauseHint", "Click Game View or Press ESC to Resume", 18f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -24f), new Vector2(420f, 30f), new Vector2(0.5f, 0.5f));
            pausePanel.gameObject.SetActive(false);

            // Finish Clear Card
            RectTransform finishPanel = CreatePanel(canvasGo.transform, "FinishCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(680f, 250f), Hex("#0F131A", 0.95f), whiteSprite);
            finishPanel.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(finishPanel.gameObject, Hex("#FFD000"), 4f);
            TMP_Text finishTitle = CreateTmp(finishPanel, "FinishTitle", "ROUTE CLEAR!", 40f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Hex("#FFD000"), new Vector2(28f, -20f), new Vector2(480f, 48f), new Vector2(0f, 1f));
            TMP_Text finishRank = CreateTmp(finishPanel, "FinishRank", "S", 110f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(-34f, -30f), new Vector2(130f, 130f), new Vector2(1f, 1f));
            TMP_Text finishStats = CreateTmp(finishPanel, "FinishStats", "TIME: 00:00.000", 22f, FontStyles.Bold, TextAlignmentOptions.TopLeft, Color.white, new Vector2(28f, -84f), new Vector2(480f, 146f), new Vector2(0f, 1f));
            finishStats.textWrappingMode = TextWrappingModes.Normal;
            finishPanel.gameObject.SetActive(false);

            speedHud.BindElements(
                player,
                speedTxt, peakTxt, stateTxt, stateBg,
                sprintBar, upperBar, lowerBar, speedStripe,
                charNameTxt, charStatsTxt, camModeTxt, charStripe,
                poleTxt, techTxt, pausePanel.gameObject);

            routeHud.BindElements(
                runManager,
                sectionTxt, timerTxt, pbParTxt, splitTxt,
                styleTxt, styleBar, rankTxt, rankBg, feedTxt,
                finishPanel.gameObject, finishTitle, finishStats, finishRank);

            // --- PHASE 3: DATE CLEAR! SLOW-MO BANNER & SKEWED ZZZ VISUAL NOVEL DATE OVERLAY ---
            BuildDateSceneOverlay(
                canvasGo.transform,
                dateHud,
                dateController,
                player,
                vrmRig,
                runManager,
                brain,
                dateCam,
                dateAnchor,
                new[]
                {
                    charPanel.gameObject,
                    timerPanel.gameObject,
                    stylePanel.gameObject,
                    speedPanel.gameObject,
                    ctrlPanel.gameObject,
                    crosshairImg.gameObject
                },
                whiteSprite);
        }

        private static void BuildDateSceneOverlay(
            Transform canvasRoot,
            DateSceneHud dateHud,
            DateSceneController dateController,
            JunglePlayerController player,
            VrmCharacterRig vrmRig,
            RouteRunManager runManager,
            CinemachineBrain brain,
            CinemachineCamera dateCam,
            Transform dateAnchor,
            GameObject[] gameplayHudElements,
            Sprite whiteSprite)
        {
            // 1. 1-Second Slow-Mo DATE CLEAR! Skewed Banner
            RectTransform clearBanner = CreatePanel(canvasRoot, "DateClearBanner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(920f, 168f), Hex("#0B0F17", 1.0f), whiteSprite);
            clearBanner.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            AddOutline(clearBanner.gameObject, Hex("#FFD000"), 5f);
            CreateImage(clearBanner, "ClearLeftAccent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(18f, 0f), Hex("#FFD000"), whiteSprite);
            TMP_Text clearTitle = CreateTmp(clearBanner, "DateClearTitle", "DATE CLEAR!", 68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Hex("#FFD000"), new Vector2(44f, 20f), new Vector2(680f, 82f), new Vector2(0f, 0.5f));
            TMP_Text clearSub = CreateTmp(clearBanner, "DateClearSub", "TIME 00:00.000   |   STYLE 1200   |   SOLANA", 22f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(46f, -44f), new Vector2(680f, 34f), new Vector2(0f, 0.5f));
            TMP_Text clearRank = CreateTmp(clearBanner, "DateClearRank", "S", 124f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(-28f, 0f), new Vector2(150f, 150f), new Vector2(1f, 0.5f));
            clearBanner.gameObject.SetActive(false);

            // 2. Skewed ZZZ Visual Novel Dialogue Box (bottom)
            RectTransform vnRoot = CreatePanel(canvasRoot, "VnDateOverlay", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1380f, 232f), Hex("#0C1018", 0.93f), whiteSprite);
            vnRoot.localRotation = Quaternion.Euler(0f, 0f, -1.0f);
            AddOutline(vnRoot.gameObject, Color.black, 4f);
            vnRoot.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            UnityEngine.UI.Button advanceBtn = vnRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
            advanceBtn.transition = Selectable.Transition.None;

            CreateImage(vnRoot, "VnTopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f), Hex("#FFD000"), whiteSprite);

            RectTransform speakerTag = CreatePanel(vnRoot, "SpeakerBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(36f, 6f), new Vector2(260f, 52f), Hex("#FFD000"), whiteSprite);
            speakerTag.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(speakerTag.gameObject, Color.black, 3f);
            TMP_Text speakerTxt = CreateTmp(speakerTag, "SpeakerName", "SOLANA", 30f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.black, Vector2.zero, new Vector2(246f, 44f), new Vector2(0.5f, 0.5f));

            TMP_Text runBadgeTxt = CreateTmp(vnRoot, "RunSummaryBadge", "RANK S   |   00:24.000   |   STYLE 1350", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, Hex("#FFD000"), new Vector2(-34f, -20f), new Vector2(620f, 28f), new Vector2(1f, 1f));

            TMP_Text bodyTxt = CreateTmp(vnRoot, "DialogueBody", "...", 29f, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white, new Vector2(44f, -54f), new Vector2(1290f, 128f), new Vector2(0f, 1f));
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;

            TMP_Text hintTxt = CreateTmp(vnRoot, "ContinueHint", "CLICK OR PRESS [SPACE] TO CONTINUE  ▸", 17f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Hex("#CBD5E1"), new Vector2(-34f, 16f), new Vector2(540f, 26f), new Vector2(1f, 0f));
            vnRoot.gameObject.SetActive(false);

            // 3. Skewed Choice Buttons Stack (right-center so Solana stays clearly visible on the left!)
            RectTransform choicesRoot = CreatePanel(canvasRoot, "DateChoicesContainer", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-64f, 70f), new Vector2(760f, 330f), new Color(0f, 0f, 0f, 0f), whiteSprite);
            var choiceBtns = new UnityEngine.UI.Button[3];
            var choiceLabels = new TMP_Text[3];
            var choiceSubs = new TMP_Text[3];

            for (int i = 0; i < 3; i++)
            {
                float yOff = 110f - i * 108f;
                RectTransform btnPanel = CreatePanel(choicesRoot, $"ChoiceButton_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yOff), new Vector2(740f, 92f), Hex("#101520", 1.0f), whiteSprite);
                btnPanel.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
                AddOutline(btnPanel.gameObject, Hex("#FFD000"), 3f);
                UnityEngine.UI.Image btnImg = btnPanel.GetComponent<UnityEngine.UI.Image>();
                btnImg.raycastTarget = true;

                UnityEngine.UI.Button btn = btnPanel.gameObject.AddComponent<UnityEngine.UI.Button>();
                ColorBlock colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = Hex("#FFF3B0");
                colors.pressedColor = Hex("#FFD000");
                colors.selectedColor = Hex("#FFF3B0");
                btn.colors = colors;
                btn.targetGraphic = btnImg;

                CreateImage(btnPanel, "ChoiceStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);
                TMP_Text subTxt = CreateTmp(btnPanel, "ChoiceSub", "SINCERE", 14f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#FFD000"), new Vector2(24f, -10f), new Vector2(690f, 20f), new Vector2(0f, 1f));
                TMP_Text lblTxt = CreateTmp(btnPanel, "ChoiceLabel", $"[{i + 1}] Option", 21f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(24f, -34f), new Vector2(696f, 52f), new Vector2(0f, 1f));
                lblTxt.textWrappingMode = TextWrappingModes.Normal;

                choiceBtns[i] = btn;
                choiceLabels[i] = lblTxt;
                choiceSubs[i] = subTxt;
            }
            choicesRoot.gameObject.SetActive(false);

            // 4. Ending Summary Card (right-center so Solana stays visible in portrait on the left!)
            RectTransform endingRoot = CreatePanel(canvasRoot, "DateEndingCard", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-64f, 10f), new Vector2(760f, 430f), Hex("#0C1018", 1.0f), whiteSprite);
            endingRoot.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(endingRoot.gameObject, Hex("#FFD000"), 4f);
            CreateImage(endingRoot, "EndingTopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f), Hex("#FFD000"), whiteSprite);

            TMP_Text endSub = CreateTmp(endingRoot, "EndingSubtitle", "SOLANA · QUIET SANCTUARY PACT", 17f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, -26f), new Vector2(700f, 26f), new Vector2(0.5f, 1f));
            TMP_Text endTitle = CreateTmp(endingRoot, "EndingTitle", "S-RANK SOULMATE", 50f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -56f), new Vector2(710f, 62f), new Vector2(0.5f, 1f));
            TMP_Text endHearts = CreateTmp(endingRoot, "EndingHearts", "♥  ♥  ♥", 56f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#FF3B7F"), new Vector2(0f, -126f), new Vector2(560f, 68f), new Vector2(0.5f, 1f));
            TMP_Text endStats = CreateTmp(endingRoot, "EndingStats", "CHEMISTRY RANK: S", 21f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#E2E8F0"), new Vector2(0f, -206f), new Vector2(690f, 100f), new Vector2(0.5f, 1f));
            endStats.textWrappingMode = TextWrappingModes.Normal;

            UnityEngine.UI.Button hubBtn = CreateActionButton(endingRoot, "ReturnHubButton", "RETURN TO JUNGLE HUB  [H]", new Vector2(-178f, 52f), new Vector2(336f, 62f), Hex("#FFD000"), Color.black, whiteSprite);
            UnityEngine.UI.Button retryBtn = CreateActionButton(endingRoot, "RunAgainButton", "RUN AGAIN  [R]", new Vector2(182f, 52f), new Vector2(316f, 62f), Hex("#1E293B"), Color.white, whiteSprite);
            endingRoot.gameObject.SetActive(false);

            dateHud.BindElements(
                clearBanner.gameObject, clearTitle, clearRank, clearSub,
                vnRoot.gameObject, speakerTxt, runBadgeTxt, bodyTxt, hintTxt, advanceBtn,
                choicesRoot.gameObject, choiceBtns, choiceLabels, choiceSubs,
                endingRoot.gameObject, endTitle, endSub, endHearts, endStats, hubBtn, retryBtn);

            dateController.Configure(
                player,
                vrmRig,
                runManager,
                brain,
                dateCam,
                dateAnchor,
                dateHud,
                gameplayHudElements);
        }

        private static UnityEngine.UI.Button CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor, Sprite whiteSprite)
        {
            RectTransform rt = CreatePanel(parent, name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, size, bgColor, whiteSprite);
            AddOutline(rt.gameObject, Color.black, 3f);
            UnityEngine.UI.Image img = rt.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;
            UnityEngine.UI.Button btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            CreateTmp(rt, "Label", label, 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, textColor, Vector2.zero, size - new Vector2(16f, 8f), new Vector2(0.5f, 0.5f));
            return btn;
        }

        public static void EnsureBuildScenesOrder()
        {
            string hubPath = RootDir + "/Scenes/JungleHub.unity";
            string routePath = RouteScenePath;
            string greyboxPath = RootDir + "/Scenes/GreyboxArena.unity";

            var ordered = new List<EditorBuildSettingsScene>();
            if (File.Exists(hubPath)) ordered.Add(new EditorBuildSettingsScene(hubPath, true));
            if (File.Exists(routePath)) ordered.Add(new EditorBuildSettingsScene(routePath, true));
            if (File.Exists(greyboxPath)) ordered.Add(new EditorBuildSettingsScene(greyboxPath, true));

            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (!ordered.Exists(s => s.path == existing.path))
                    ordered.Add(existing);
            }
            EditorBuildSettings.scenes = ordered.ToArray();
        }

        private static void CreateProBuilderCube(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool addCollider)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = center;
            FinalizePb(pb, mat, addCollider);
        }

        private static void CreateProBuilderRamp(Transform parent, ArenaRamp r, Material mat)
        {
            float sizeX = r.MaxX - r.MinX;
            float sizeZ = r.MaxZ - r.MinZ;
            float rise = Mathf.Max(0.05f, r.TopY - r.BaseY);

            bool alongX = r.RiseDir == RampRiseDir.PosX || r.RiseDir == RampRiseDir.NegX;
            float width = alongX ? sizeZ : sizeX;
            float run = alongX ? sizeX : sizeZ;
            float hw = width * 0.5f;
            float hr = run * 0.5f;

            var verts = new[]
            {
                new Vector3(-hw, 0f, -hr),
                new Vector3(hw, 0f, -hr),
                new Vector3(hw, 0f, hr),
                new Vector3(-hw, 0f, hr),
                new Vector3(hw, rise, hr),
                new Vector3(-hw, rise, hr)
            };

            var faces = new[]
            {
                new Face(new[] { 0, 5, 4, 0, 4, 1 }),
                new Face(new[] { 3, 2, 4, 3, 4, 5 }),
                new Face(new[] { 0, 3, 5 }),
                new Face(new[] { 1, 4, 2 }),
                new Face(new[] { 0, 1, 2, 0, 2, 3 })
            };

            ProBuilderMesh pb = ProBuilderMesh.Create(verts, faces);
            pb.gameObject.name = r.Id;
            pb.transform.SetParent(parent, false);
            pb.transform.position = new Vector3((r.MinX + r.MaxX) * 0.5f, r.BaseY, (r.MinZ + r.MaxZ) * 0.5f);

            float rotY = r.RiseDir switch
            {
                RampRiseDir.PosZ => 0f,
                RampRiseDir.PosX => 90f,
                RampRiseDir.NegZ => 180f,
                RampRiseDir.NegX => 270f,
                _ => 0f
            };
            pb.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            FinalizePb(pb, mat, true);
        }

        private static void FinalizePb(ProBuilderMesh pb, Material mat, bool addCollider)
        {
            pb.ToMesh();
            pb.Refresh();
            var mr = pb.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            if (addCollider)
            {
                var col = pb.gameObject.GetComponent<MeshCollider>();
                if (col == null) col = pb.gameObject.AddComponent<MeshCollider>();
                var mf = pb.GetComponent<MeshFilter>();
                if (mf != null) col.sharedMesh = mf.sharedMesh;
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static CharacterPhysicsProfile[] LoadAllProfiles()
        {
            var list = new List<CharacterPhysicsProfile>();
            string[] names = { "Profile_Solana.asset", "Profile_Kora.asset", "Profile_Vexa.asset", "Profile_Lumi.asset" };
            foreach (string n in names)
            {
                var p = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>($"{ProfilesDir}/{n}");
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }

        private static CharacterPhysicsProfile FindProfile(CharacterPhysicsProfile[] profiles, string id)
        {
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && profiles[i].characterId == id)
                    return profiles[i];
            return null;
        }

        private static void EnsureFolder(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            string leaf = Path.GetFileName(dir);
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static UnityEngine.UI.Image CreateImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
        {
            return CreatePanel(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size, color, sprite).GetComponent<UnityEngine.UI.Image>();
        }

        private static UnityEngine.UI.Image CreateFilledBar(Transform parent, string name, Vector2 posFromBottomLeft, Vector2 size, Color fillColor, Sprite sprite)
        {
            RectTransform bg = CreatePanel(parent, name + "_BG", Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), posFromBottomLeft, size, Hex("#1E2530"), sprite);
            RectTransform fillRt = CreatePanel(bg, name + "_Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, fillColor, sprite);
            UnityEngine.UI.Image fillImg = fillRt.GetComponent<UnityEngine.UI.Image>();
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 1f;
            return fillImg;
        }

        private static TMP_Text CreateTmp(Transform parent, string name, string text, float fontSize, FontStyles style, TextAlignmentOptions align, Color color, Vector2 anchoredPos, Vector2 size, Vector2 anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static void AddOutline(GameObject go, Color color, float thickness)
        {
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
        }

        private static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }
            return new Color(1f, 1f, 1f, alpha);
        }
    }
}
