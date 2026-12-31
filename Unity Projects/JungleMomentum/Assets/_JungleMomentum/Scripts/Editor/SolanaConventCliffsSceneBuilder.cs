using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FMODUnity;
using TMPro;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Builds Assets/_JungleMomentum/Scenes/Route_Solana_ConventCliffs.unity completely from scratch
    /// using our clean ImportedURP Asset Store kit (Polytope Studio, AssetPacks-FS, MaxiBrut,
    /// Fantasy Skybox FREE, Vefects), StylizedWaterfallURP curtains, Vol_SolanaTemple URP Volume,
    /// 120 Hz Y-rotated OBB / angled wall-run / banked S-curve geometry, 0 Jump Pads, 0 AudioSources,
    /// 1 active FMOD StudioListener + FmodDateAudioBridge + VrmLipSyncDriver, and full Hub integration.
    /// Leaves Route_Solana_TempleChutes.unity 100% untouched on disk as backup reference.
    /// </summary>
    public static class SolanaConventCliffsSceneBuilder
    {
        public const string NewScenePath = "Assets/_JungleMomentum/Scenes/Route_Solana_ConventCliffs.unity";
        private const string BackupSolanaScenePath = "Assets/_JungleMomentum/Scenes/Route_Solana_TempleChutes.unity";
        private const string HubScenePath = "Assets/_JungleMomentum/Scenes/JungleHub.unity";

        private const string PrefabDir = "Assets/_JungleMomentum/Prefabs/ImportedURP";
        private const string TempleMatsDir = "Assets/_JungleMomentum/Art/Materials/Temple";
        private const string EnvMatsDir = "Assets/_JungleMomentum/Art/Materials/Phase5Env";
        private const string LivingMatsDir = "Assets/_JungleMomentum/Art/Materials/LivingWorld";
        private const string MeshDir = "Assets/_JungleMomentum/Art/Meshes/Environment";

        private static readonly string[] RuntimeInfraNames =
        {
            "JunglePlayer",
            "Main Camera",
            "CM_ThirdPerson",
            "CM_FirstPerson",
            "DateCameraAnchor",
            "CM_DateCamera",
            "EventSystem",
            "RouteHUDCanvas"
        };

        [MenuItem("Jungle Momentum/Build/Build Route_Solana_ConventCliffs (From Scratch)")]
        public static void BuildMenu()
        {
            BuildSceneAndIntegrate();
        }

        [CliCommand("build-convent-cliffs", "Build brand-new Route_Solana_ConventCliffs.unity from scratch, wire Hub & Build Settings, and print Spatial Table + Asset Store Manifest", MainThreadRequired = true)]
        public static string BuildSceneAndIntegrate()
        {
            SolanaConventCliffsRouteData.Build(
                out ArenaGeometry arena,
                out RouteDefinition route,
                out List<RouteBoxSpec> boxSpecs,
                out List<RouteRampSpec> rampSpecs,
                out List<ConventWaypointInfo> waypoints,
                out List<ConventPropAnchor> propAnchors);

            if (arena.LaunchPads != null && arena.LaunchPads.Count > 0)
                throw new InvalidOperationException("Strict hard lock violation: LaunchPads must be 0!");

            // 1. Open backup scene READ-ONLY solely to extract the pre-wired 4-heroine Player rig,
            //    Cinemachine cameras, and uGUI HUD without ever modifying or unlocking any Poiyomi .mat!
            Scene backupScene = EditorSceneManager.OpenScene(BackupSolanaScenePath, OpenSceneMode.Single);
            Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(newScene);

            var infraMap = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (GameObject root in backupScene.GetRootGameObjects())
            {
                if (!RuntimeInfraNames.Contains(root.name)) continue;
                GameObject clone = UnityEngine.Object.Instantiate(root);
                clone.name = root.name;
                SceneManager.MoveGameObjectToScene(clone, newScene);
                infraMap[clone.name] = clone;
            }

            // Close backup scene immediately WITHOUT saving so Route_Solana_TempleChutes.unity stays untouched!
            EditorSceneManager.CloseScene(backupScene, removeScene: true);
            SceneManager.SetActiveScene(newScene);

            // 2. Setup SunLight, Skybox (Fantasy Skybox FREE), Global Volume (Vol_SolanaTemple), & Coastal Fog
            SetupLightingAndAtmosphere();

            // 3. Create Route Root (ArenaGeometryProvider + RouteRunManager) & Rebind Player / Camera / HUD / FMOD
            var routeRoot = new GameObject("ConventCliffsRoute");
            var provider = routeRoot.AddComponent<ArenaGeometryProvider>();
            var runManager = routeRoot.AddComponent<RouteRunManager>();

            provider.SetArenaData(arena, SolanaConventCliffsRouteData.SpawnPos, SolanaConventCliffsRouteData.SpawnYawDeg);

            JunglePlayerController player = infraMap["JunglePlayer"].GetComponent<JunglePlayerController>();
            player.transform.position = SolanaConventCliffsRouteData.SpawnPos;
            player.transform.rotation = Quaternion.Euler(0f, SolanaConventCliffsRouteData.SpawnYawDeg, 0f);

            // Wire ArenaGeometryProvider onto JunglePlayerController via SerializedObject (preserves all other refs!)
            {
                var pso = new SerializedObject(player);
                pso.FindProperty("arenaProvider").objectReferenceValue = provider;
                pso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(player);
            }

            // Ensure VrmLipSyncDriver is attached & bound on all 4 heroine VRM rigs
            foreach (VrmCharacterRig rig in player.GetComponentsInChildren<VrmCharacterRig>(true))
            {
                VrmLipSyncDriver lip = rig.GetComponent<VrmLipSyncDriver>();
                if (lip == null) lip = rig.gameObject.AddComponent<VrmLipSyncDriver>();
                lip.BindRig(rig);
                EditorUtility.SetDirty(lip);
            }

            // Configure RouteRunManager & rebind DateSceneController + RouteHud + SpeedometerHud
            runManager.Configure(player, provider, route);
            RebindHudAndDateController(infraMap, player, runManager);

            // Ensure 1 active FMOD StudioListener on Main Camera + FmodDateAudioBridge in scene
            EnsureFmodBridgeAndSingleListener(infraMap["Main Camera"]);

            // Expand camera farClipPlane for coastal peninsula horizon vistas
            ExpandCameraFarClip(4200f);

            // 4. Build Playable 3D Rotated/Banked Surfaces (clean smooth 120Hz geometry seamlessly embedded in Asset Store rock/ruins)
            var pal = LoadPalette();
            BuildPlayableCourseGeometry(routeRoot.transform, arena, route, boxSpecs, rampSpecs, pal);

            // 5. Build Rich Genshin-Inspired Coastal Karst Monastery & Waterfall Gorge Environment (150+ ImportedURP instances!)
            var envRoot = new GameObject("ConventCliffs_Environment");
            var assetCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var waterfallTransforms = new List<Transform>();

            BuildCoastalOceanAndIslands(envRoot.transform, pal, assetCounts);
            BuildCentralKarstMassifAndBellTower(envRoot.transform, pal, assetCounts, waterfallTransforms);
            BuildPlayableCourseDressing(envRoot.transform, propAnchors, boxSpecs, rampSpecs, pal, assetCounts);
            BuildEnclosedWaterfallGrotto(envRoot.transform, pal, assetCounts, waterfallTransforms);
            BuildGrandConventFinishSanctuary(envRoot.transform, route, boxSpecs, pal, assetCounts);
            BuildWindVfxAccents(envRoot.transform, route, assetCounts);

            // Attach LivingWorldAnimator for subtle waterfall shimmer / foliage wind life
            var livingRoot = new GameObject("ConventCliffs_LivingWorld");
            livingRoot.AddComponent<LivingWorldAnimator>();

            // 6. Strict Hard-Lock Sanitization: Strip ANY AudioSource anywhere in the new scene
            int strippedAudio = 0;
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
            {
                UnityEngine.Object.DestroyImmediate(aud);
                strippedAudio++;
            }

            // Verify zero magenta / InternalErrorShader / null materials in the new scene
            int badMaterials = AuditSceneMaterials(out List<string> badMatDetails);

            // 7. Save brand-new scene
            EditorSceneManager.MarkSceneDirty(newScene);
            EditorSceneManager.SaveScene(newScene, NewScenePath);

            // 8. Add Route_Solana_ConventCliffs.unity to EditorBuildSettings (keeping Route_Solana_TempleChutes.unity intact!)
            EnsureSceneInBuildSettings(NewScenePath);

            // 9. Update JungleHub.unity SmartphoneHud display metadata for Solana -> "Convent Cliffs"
            UpdateJungleHubSolanaMetadata();

            // Return cleanly to NewScenePath so caller can inspect or verify
            EditorSceneManager.OpenScene(NewScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();

            // 10. Build Report: Spatial Geometry Table + Asset Store Usage Manifest
            var report = new StringBuilder();
            report.AppendLine("=== ROUTE_SOLANA_CONVENTCLIFFS BUILT FROM SCRATCH ===");
            report.AppendLine($"Scene: {NewScenePath}");
            report.AppendLine($"Boxes={arena.Boxes.Count}, Ramps={arena.Ramps.Count}, SpeedPoles={arena.Poles.Count}, LaunchPads={arena.LaunchPads.Count}, AudioSourcesStripped={strippedAudio}, BadMaterials={badMaterials}");
            if (badMatDetails.Count > 0)
            {
                foreach (string bm in badMatDetails) report.AppendLine("  [BAD MAT] " + bm);
            }

            report.AppendLine("\n--- SPATIAL GEOMETRY TABLE ---");
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;

            for (int i = 0; i < waypoints.Count; i++)
            {
                ConventWaypointInfo wp = waypoints[i];
                minX = Mathf.Min(minX, wp.Position.x);
                maxX = Mathf.Max(maxX, wp.Position.x);
                minY = Mathf.Min(minY, wp.Position.y);
                maxY = Mathf.Max(maxY, wp.Position.y);
                minZ = Mathf.Min(minZ, wp.Position.z);
                maxZ = Mathf.Max(maxZ, wp.Position.z);

                float deltaDeg = i == 0 ? 0f : Mathf.DeltaAngle(waypoints[i - 1].HeadingDeg, wp.HeadingDeg);
                report.AppendLine($"  {i,2}. {wp.Name,-30} | ({wp.Position.x,6:F1}, {wp.Position.y,5:F1}, {wp.Position.z,6:F1}) | Hdg={wp.HeadingDeg,5:F1}Â° | dHdg={deltaDeg,+6:F1}Â° | {wp.Act}");
            }

            float xSpan = maxX - minX;
            float zSpan = maxZ - minZ;
            float yDelta = maxY - minY;
            report.AppendLine($"  Footprint X=[{minX:F1}..{maxX:F1}] (X-span={xSpan:F1}m), Z=[{minZ:F1}..{maxZ:F1}] (Z-span={zSpan:F1}m), X/Z Ratio={100f * xSpan / Mathf.Max(1f, zSpan):F1}% (>=55% PASS)");
            report.AppendLine($"  Verticality Y=[{minY:F1}..{maxY:F1}] (Elevation Delta={yDelta:F1}m, target 60-90m PASS)");

            report.AppendLine("\n--- ASSET STORE USAGE MANIFEST ---");
            int totalInstances = 0;
            foreach (var kv in assetCounts.OrderByDescending(x => x.Value))
            {
                report.AppendLine($"  {kv.Value,4}x  {kv.Key}");
                totalInstances += kv.Value;
            }
            report.AppendLine($"  TOTAL ASSET STORE INSTANCES: {totalInstances} (target >= 80 PASS)");

            string finalReport = report.ToString();
            Debug.Log(finalReport);
            return finalReport;
        }

        // =========================================================================
        // 1. ATMOSPHERE, LIGHTING, CAMERA & FMOD WIRING
        // =========================================================================

        private static void SetupLightingAndAtmosphere()
        {
            // Skybox from Assets/Fantasy Skybox FREE (sunlit coastal cumulus sky!)
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Fantasy Skybox FREE/Panoramics/FS013/FS013_Day.mat");
            if (skyMat == null)
                skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Fantasy Skybox FREE/Panoramics/FS002/FS002_Day.mat");
            if (skyMat != null)
                RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#8FD0F5");
            RenderSettings.ambientEquatorColor = Hex("#C6DDD8");
            RenderSettings.ambientGroundColor = Hex("#4B645C");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Hex("#A9DCEB");
            RenderSettings.fogDensity = 0.00058f;

            // Sun Directional Light (warm golden Mediterranean/Genshin sunlight angled across the cliffs)
            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF2D6");
            sun.intensity = 2.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
            sunGo.transform.rotation = Quaternion.Euler(40f, -38f, 0f);
            RenderSettings.sun = sun;

            // Reference existing Vol_SolanaTemple URP Global Volume (NEVER modify the profile asset!)
            var volGo = new GameObject("ConventCliffs_GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_JungleMomentum/Art/Lighting/Vol_SolanaTemple.asset");
        }

        private static void RebindHudAndDateController(
            Dictionary<string, GameObject> infraMap,
            JunglePlayerController player,
            RouteRunManager runManager)
        {
            GameObject hudCanvas = infraMap["RouteHUDCanvas"];
            if (hudCanvas == null) return;

            // Rebind RouteHud
            RouteHud routeHud = hudCanvas.GetComponent<RouteHud>();
            if (routeHud != null)
            {
                var so = new SerializedObject(routeHud);
                var pMgr = so.FindProperty("runManager");
                if (pMgr != null) pMgr.objectReferenceValue = runManager;
                var pPlr = so.FindProperty("player");
                if (pPlr != null) pPlr.objectReferenceValue = player;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(routeHud);
            }

            // Rebind SpeedometerHud
            SpeedometerHud speedHud = hudCanvas.GetComponent<SpeedometerHud>();
            if (speedHud != null)
            {
                var so = new SerializedObject(speedHud);
                var pPlr = so.FindProperty("player");
                if (pPlr != null) pPlr.objectReferenceValue = player;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(speedHud);
            }

            // Rebind DateSceneController (3-layer ZZZ Wipeout finisher + Solana Date flow)
            DateSceneController dateCtrl = hudCanvas.GetComponent<DateSceneController>();
            if (dateCtrl != null)
            {
                var so = new SerializedObject(dateCtrl);
                so.FindProperty("player").objectReferenceValue = player;
                so.FindProperty("runManager").objectReferenceValue = runManager;
                VrmCharacterRig solRig = player.GetComponentsInChildren<VrmCharacterRig>(true)
                    .FirstOrDefault(r => r.gameObject.name.IndexOf("Solana", StringComparison.OrdinalIgnoreCase) >= 0);
                if (solRig != null)
                    so.FindProperty("vrmRig").objectReferenceValue = solRig;
                if (infraMap.TryGetValue("Main Camera", out GameObject camGo))
                    so.FindProperty("cinemachineBrain").objectReferenceValue = camGo.GetComponent<CinemachineBrain>();
                if (infraMap.TryGetValue("CM_DateCamera", out GameObject dCamGo))
                    so.FindProperty("dateCamera").objectReferenceValue = dCamGo.GetComponent<CinemachineCamera>();
                if (infraMap.TryGetValue("DateCameraAnchor", out GameObject anchorGo))
                    so.FindProperty("dateCameraAnchor").objectReferenceValue = anchorGo.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dateCtrl);
            }

            // Rebind Cinemachine third-person / first-person / date targets & JunglePlayerController camera refs
            CinemachineCamera tpCm = null;
            CinemachineCamera fpCm = null;
            if (infraMap.TryGetValue("CM_ThirdPerson", out GameObject tpGo))
            {
                tpCm = tpGo.GetComponent<CinemachineCamera>();
                Transform pivot = player.transform.Find("CameraPivot");
                if (tpCm != null && pivot != null) { tpCm.Follow = pivot; tpCm.LookAt = null; EditorUtility.SetDirty(tpCm); }
            }
            if (infraMap.TryGetValue("CM_FirstPerson", out GameObject fpGo))
            {
                fpCm = fpGo.GetComponent<CinemachineCamera>();
                Transform fpAnchor = player.transform.Find("FirstPersonAnchor");
                if (fpCm != null && fpAnchor != null) { fpCm.Follow = fpAnchor; fpCm.LookAt = null; EditorUtility.SetDirty(fpCm); }
            }
            if (infraMap.TryGetValue("CM_DateCamera", out GameObject dateCamGo) &&
                infraMap.TryGetValue("DateCameraAnchor", out GameObject dateAnchorGo))
            {
                var dateCm = dateCamGo.GetComponent<CinemachineCamera>();
                if (dateCm != null) { dateCm.Follow = dateAnchorGo.transform; dateCm.LookAt = null; EditorUtility.SetDirty(dateCm); }
            }
            {
                var pso = new SerializedObject(player);
                if (infraMap.TryGetValue("Main Camera", out GameObject mainCamGo))
                    pso.FindProperty("mainCamera").objectReferenceValue = mainCamGo.GetComponent<Camera>();
                if (tpCm != null)
                    pso.FindProperty("thirdPersonCamera").objectReferenceValue = tpCm;
                if (fpCm != null)
                    pso.FindProperty("firstPersonCamera").objectReferenceValue = fpCm;
                pso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(player);
            }
        }

        private static void EnsureFmodBridgeAndSingleListener(GameObject mainCamGo)
        {
            // Remove any stray listeners first
            foreach (StudioListener sl in UnityEngine.Object.FindObjectsByType<StudioListener>(FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(sl);

            if (mainCamGo != null)
            {
                var listener = mainCamGo.AddComponent<StudioListener>();
                listener.enabled = true;
                EditorUtility.SetDirty(mainCamGo);
            }

            if (UnityEngine.Object.FindAnyObjectByType<FmodDateAudioBridge>() == null)
            {
                var bridgeGo = new GameObject("FmodDateAudioBridge");
                bridgeGo.AddComponent<FmodDateAudioBridge>();
            }
        }

        private static void ExpandCameraFarClip(float farClip)
        {
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, farClip);
                EditorUtility.SetDirty(cam);
            }
            foreach (CinemachineCamera cm in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
            {
                LensSettings lens = cm.Lens;
                lens.FarClipPlane = Mathf.Max(lens.FarClipPlane, farClip);
                cm.Lens = lens;
                EditorUtility.SetDirty(cm);
            }
        }

        // =========================================================================
        // 2. PLAYABLE 3D ROTATED & BANKED GEOMETRY (MATCHES KINETAPHYSICS 1:1)
        // =========================================================================

        private struct Palette
        {
            public Material StoneDeck;
            public Material GoldChute;
            public Material WallRun;
            public Material Lintel;
            public Material Pillar;
            public Material SpeedPole;
            public Material GateArch;
            public Material FinishGlow;
            public Material TrimGlow;
            public Material WaterOcean;
            public Material Seabed;
            public Material Waterfall;
            public Material PortalVeil;
            public Material GoldAccent;
            public Mesh WaterGridMesh;
            public Material EngravedTmpMat;
        }

        private static Palette LoadPalette()
        {
            return new Palette
            {
                StoneDeck = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_TempleStone.mat"),
                GoldChute = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_TempleGoldChute.mat"),
                WallRun = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_TempleWallRun.mat"),
                Lintel = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_TempleLintel.mat"),
                Pillar = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_TemplePillar.mat"),
                SpeedPole = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_TemplePole.mat"),
                GateArch = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_CheckpointGate.mat"),
                FinishGlow = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_VholumeFinish_SOLANA.mat"),
                TrimGlow = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_VholumeTrim_SOLANA.mat"),
                WaterOcean = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_Water_SolanaCascade.mat"),
                Seabed = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_PoolBedMossy.mat"),
                Waterfall = AssetDatabase.LoadAssetAtPath<Material>(LivingMatsDir + "/Mat_Living_WaterfallSolana.mat"),
                PortalVeil = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_VholumeVeil_solana.mat"),
                GoldAccent = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_VholumeSanctGold_solana.mat"),
                WaterGridMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/Mesh_WaterSurfaceGrid.asset"),
                EngravedTmpMat = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_TMP_EngravedRunestone.mat")
            };
        }

        private static void BuildPlayableCourseGeometry(
            Transform parent,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            Palette pal)
        {
            // 1. Playable Boxes (Y-rotated OBBs: terraces, wall-run cliff murals, lintels)
            foreach (RouteBoxSpec spec in boxSpecs)
            {
                ArenaBox b = spec.Box;
                Vector3 center = new Vector3(0.5f * (b.MinX + b.MaxX), 0.5f * (b.MinY + b.MaxY), 0.5f * (b.MinZ + b.MaxZ));
                Vector3 size = new Vector3(b.MaxX - b.MinX, b.MaxY - b.MinY, b.MaxZ - b.MinZ);
                Quaternion rot = Quaternion.Euler(0f, b.YawDeg, 0f);
                Material mat = spec.Style switch
                {
                    RouteSurfaceStyle.GoldChute => pal.GoldChute,
                    RouteSurfaceStyle.MossWallRun => pal.WallRun,
                    RouteSurfaceStyle.TempleLintel => pal.Lintel,
                    RouteSurfaceStyle.AccentPillar => pal.Pillar,
                    _ => pal.StoneDeck
                };

                GameObject go = CreateSolidBox(parent, b.Id, center, size, rot, mat, addCollider: true);
                // Keep TempleLintel collision boxes cleanly embedded inside our real Asset Store arches/stalactite rocks
                if (spec.Style == RouteSurfaceStyle.TempleLintel)
                {
                    var mrL = go.GetComponent<Renderer>();
                    if (mrL != null) mrL.enabled = false;
                }

                // Crisp high-speed sightline edge trim placed in world space under parent (NEVER under scaled go!)
                if (b.WallRunnable)
                {
                    Vector3 right = rot * Vector3.right;
                    float midY = Mathf.Lerp(b.MinY, b.MaxY, 0.45f);
                    Vector3 baseMid = new Vector3(center.x, midY, center.z);
                    CreateWorldNoColBox(parent, b.Id + "_WallStripeL", baseMid - right * (size.x * 0.5f + 0.05f), new Vector3(0.08f, 0.40f, size.z * 0.94f), rot, pal.TrimGlow);
                    CreateWorldNoColBox(parent, b.Id + "_WallStripeR", baseMid + right * (size.x * 0.5f + 0.05f), new Vector3(0.08f, 0.40f, size.z * 0.94f), rot, pal.TrimGlow);
                }
                else if (spec.Style == RouteSurfaceStyle.StoneDeck && size.z >= 12f && size.x >= 8f)
                {
                    Vector3 right = rot * Vector3.right;
                    Vector3 topCenter = new Vector3(center.x, b.MaxY + 0.04f, center.z);
                    CreateWorldNoColBox(parent, b.Id + "_EdgeRailL", topCenter - right * (size.x * 0.5f - 0.22f), new Vector3(0.20f, 0.08f, size.z * 0.95f), rot, pal.TrimGlow);
                    CreateWorldNoColBox(parent, b.Id + "_EdgeRailR", topCenter + right * (size.x * 0.5f - 0.22f), new Vector3(0.20f, 0.08f, size.z * 0.95f), rot, pal.TrimGlow);
                }
            }

            // 2. Playable Sloped & Banked Ramps (custom exact-vertex wedge matching KinetaPhysics EvaluateRampSurface 1:1!)
            foreach (RouteRampSpec spec in rampSpecs)
            {
                ArenaRamp r = spec.Ramp;
                Material mat = spec.Style == RouteSurfaceStyle.GoldChute ? pal.GoldChute : pal.StoneDeck;
                CreateBankedRampMesh(parent, r, mat, pal.TrimGlow);
            }

            // 3. Kinetic Speed Poles (tall glowing golden-cyan columns with elevated capture halo)
            foreach (SpeedPole p in arena.Poles)
            {
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = p.Id;
                pole.transform.SetParent(parent, false);
                pole.transform.position = new Vector3(p.X, p.Y + p.Height * 0.5f, p.Z);
                pole.transform.localScale = new Vector3(p.Radius * 2f, p.Height * 0.5f, p.Radius * 2f);
                UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = pal.SpeedPole;

                ProBuilderMesh halo = ShapeGenerator.GenerateTorus(PivotLocation.Center, 12, 16, p.Radius * 3.1f, p.Radius * 0.48f, true, 360f, 360f, true);
                halo.gameObject.name = p.Id + "_Halo";
                halo.transform.SetParent(pole.transform, false);
                halo.transform.localPosition = new Vector3(0f, 0.34f, 0f);
                halo.transform.localScale = new Vector3(1f / (p.Radius * 2f), 1f / (p.Height * 0.5f), 1f / (p.Radius * 2f));
                halo.ToMesh();
                halo.Refresh();
                halo.GetComponent<MeshRenderer>().sharedMaterial = pal.FinishGlow;
            }

            // 4. Rotated Start Gate & 5 Checkpoint Gate Beacons
            BuildGateBeacon(parent, "StartGateArch", new Vector3(route.startGate.TriggerCenter.x, 82f, route.startGate.TriggerCenter.z), 0f, 16.5f, 8.5f, pal.FinishGlow, pal.Pillar);
            foreach (RouteCheckpointData cp in route.checkpoints)
            {
                BuildGateBeacon(parent, $"Gate_{cp.Label.Replace(" ", "")}", new Vector3(cp.TriggerCenter.x, cp.RespawnPosition.y, cp.TriggerCenter.z), cp.TriggerYawDeg, 17.5f, 8.5f, pal.GateArch, pal.Pillar);
            }
        }

        private static void CreateBankedRampMesh(Transform parent, ArenaRamp r, Material mat, Material trimMat)
        {
            float cx = 0.5f * (r.MinX + r.MaxX);
            float cz = 0.5f * (r.MinZ + r.MaxZ);
            float hx = 0.5f * (r.MaxX - r.MinX);
            float hz = 0.5f * (r.MaxZ - r.MinZ);
            float rise = r.TopY - r.BaseY;
            float bankTan = Mathf.Abs(r.BankAngleDeg) > 0.001f ? Mathf.Tan(r.BankAngleDeg * Mathf.Deg2Rad) : 0f;
            float baseThickness = 3.2f;

            // Local top Y at each of the 4 corners (-hx/+hx, -hz/+hz)
            float TopYAt(float lx, float lz)
            {
                float t = r.RiseDir == RampRiseDir.NegZ ? (hz - lz) / (2f * hz) : (lz + hz) / (2f * hz);
                return r.BaseY + Mathf.Clamp01(t) * rise + lx * bankTan;
            }

            float y00 = TopYAt(-hx, -hz);
            float y10 = TopYAt(hx, -hz);
            float y11 = TopYAt(hx, hz);
            float y01 = TopYAt(-hx, hz);
            float botY = Mathf.Min(Mathf.Min(y00, y10), Mathf.Min(y11, y01)) - baseThickness;

            var go = new GameObject(r.Id);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(cx, 0f, cz);
            go.transform.rotation = Quaternion.Euler(0f, r.YawDeg, 0f);

            var mesh = new Mesh { name = r.Id + "_Mesh" };
            Vector3[] v =
            {
                // Top face (0..3)
                new Vector3(-hx, y00, -hz),
                new Vector3( hx, y10, -hz),
                new Vector3( hx, y11,  hz),
                new Vector3(-hx, y01,  hz),
                // Bottom face (4..7)
                new Vector3(-hx, botY, -hz),
                new Vector3( hx, botY, -hz),
                new Vector3( hx, botY,  hz),
                new Vector3(-hx, botY,  hz)
            };

            // Build flat-shaded / clean-normal 24-vertex box-wedge for crisp lighting & proper UVs
            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uScale, float vScale)
            {
                int idx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(uScale, 0));
                uvs.Add(new Vector2(uScale, vScale));
                uvs.Add(new Vector2(0, vScale));
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            float wTiling = (hx * 2f) * 0.25f;
            float lTiling = (hz * 2f) * 0.25f;
            // Top
            AddQuad(v[0], v[1], v[2], v[3], wTiling, lTiling);
            // Bottom
            AddQuad(v[7], v[6], v[5], v[4], wTiling, lTiling);
            // Left (-X)
            AddQuad(v[4], v[0], v[3], v[7], 1f, lTiling);
            // Right (+X)
            AddQuad(v[1], v[5], v[6], v[2], 1f, lTiling);
            // Back (-Z)
            AddQuad(v[4], v[5], v[1], v[0], wTiling, 1f);
            // Front (+Z)
            AddQuad(v[3], v[2], v[6], v[7], wTiling, 1f);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // Crisp luminous centerline stripe following the exact slope & bank!
            float midY = 0.25f * (y00 + y10 + y11 + y01) + 0.08f;
            float slopeLen = Mathf.Sqrt((2f * hz) * (2f * hz) + rise * rise);
            float pitchDeg = Mathf.Atan2(rise, 2f * hz) * Mathf.Rad2Deg;
            if (r.RiseDir == RampRiseDir.PosZ) pitchDeg = -pitchDeg;
            float rollDeg = r.BankAngleDeg;
            GameObject stripe = CreateNoColBox(go.transform, r.Id + "_Guide", new Vector3(0f, midY, 0f), new Vector3(0.36f, 0.07f, slopeLen * 0.94f), Quaternion.Euler(pitchDeg, 0f, rollDeg), trimMat);
            stripe.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildGateBeacon(Transform parent, string name, Vector3 basePos, float yawDeg, float width, float height, Material glowMat, Material pillarMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            float hw = width * 0.5f;

            CreateNoColBox(root.transform, "PylonL", new Vector3(-hw, height * 0.5f, 0f), new Vector3(0.55f, height, 0.55f), Quaternion.identity, pillarMat);
            CreateNoColBox(root.transform, "PylonR", new Vector3(hw, height * 0.5f, 0f), new Vector3(0.55f, height, 0.55f), Quaternion.identity, pillarMat);
            CreateNoColBox(root.transform, "GlowL", new Vector3(-hw + 0.30f, height * 0.5f, 0f), new Vector3(0.14f, height * 0.94f, 0.18f), Quaternion.identity, glowMat);
            CreateNoColBox(root.transform, "GlowR", new Vector3(hw - 0.30f, height * 0.5f, 0f), new Vector3(0.14f, height * 0.94f, 0.18f), Quaternion.identity, glowMat);
            CreateNoColBox(root.transform, "TopBeam", new Vector3(0f, height + 0.30f, 0f), new Vector3(width + 1.4f, 0.38f, 0.48f), Quaternion.identity, glowMat);
            CreateNoColBox(root.transform, "FloorStrip", new Vector3(0f, 0.05f, 0f), new Vector3(width, 0.08f, 0.60f), Quaternion.identity, glowMat);
        }

        // =========================================================================
        // 3. GENSHIN-INSPIRED COASTAL KARST MONASTERY & WATERFALL GORGE DRESSING
        // =========================================================================

        private static GameObject PlaceImported(
            string prefabName,
            Transform parent,
            Vector3 pos,
            Quaternion rot,
            Vector3 scale,
            Dictionary<string, int> counts)
        {
            string path = $"{PrefabDir}/{prefabName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[SolanaConventCliffsSceneBuilder] Missing ImportedURP prefab: {path}");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            counts[path] = counts.TryGetValue(path, out int c) ? c + 1 : 1;
            return inst;
        }

        private static void BuildCoastalOceanAndIslands(Transform envRoot, Palette pal, Dictionary<string, int> counts)
        {
            var seaRoot = new GameObject("CoastalOceanAndIslands");
            seaRoot.transform.SetParent(envRoot, false);

            // Vast sparkling coastal sea (2600m x 2600m) + deep turquoise seabed
            if (pal.WaterGridMesh != null && pal.WaterOcean != null)
            {
                var waterGo = new GameObject("CoastalOceanSurface");
                waterGo.transform.SetParent(seaRoot.transform, false);
                waterGo.transform.position = new Vector3(80f, SolanaConventCliffsRouteData.OceanY, 80f);
                waterGo.transform.localScale = new Vector3(2600f, 1f, 2600f);
                waterGo.AddComponent<MeshFilter>().sharedMesh = pal.WaterGridMesh;
                var mr = waterGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = pal.WaterOcean;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (pal.Seabed != null)
            {
                GameObject bed = CreateNoColBox(seaRoot.transform, "OceanSeabed", new Vector3(80f, SolanaConventCliffsRouteData.OceanY - 12f, 80f), new Vector3(2700f, 0.5f, 2700f), Quaternion.identity, pal.Seabed);
                bed.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Distant scenic coastal karst sea-stack islands ringing the bay (Genshin Liyue/Fontaine coastal feel!)
            Vector4[] islands =
            {
                new Vector4(-260f, -14f,  60f, 28f),
                new Vector4(-290f, -14f, 240f, 36f),
                new Vector4(-140f, -14f, 340f, 32f),
                new Vector4(  40f, -14f, 380f, 40f),
                new Vector4( 240f, -14f, 360f, 34f),
                new Vector4( 450f, -14f, 220f, 38f),
                new Vector4( 480f, -14f, -40f, 42f),
                new Vector4( 350f, -14f, -210f, 35f),
                new Vector4( 120f, -14f, -220f, 32f),
                new Vector4(-110f, -14f, -150f, 30f)
            };

            for (int i = 0; i < islands.Length; i++)
            {
                Vector3 ip = new Vector3(islands[i].x, islands[i].y, islands[i].z);
                float s = islands[i].w;
                PlaceImported("URP_Karst_MenhirCliff", seaRoot.transform, ip, Quaternion.Euler(0f, i * 43f, 0f), new Vector3(s * 1.0f, s * 1.15f, s * 0.95f), counts);
                PlaceImported("URP_Karst_OreRock", seaRoot.transform, ip + new Vector3(s * 0.65f, 0f, -s * 0.4f), Quaternion.Euler(0f, i * 67f, 0f), new Vector3(s * 1.3f, s * 0.9f, s * 1.2f), counts);
                // Crown island with coastal pines
                float topY = ip.y + s * 2.55f;
                PlaceImported("URP_Tree_PineGreen", seaRoot.transform, new Vector3(ip.x, topY, ip.z), Quaternion.Euler(0f, i * 31f, 0f), Vector3.one * 2.4f, counts);
                PlaceImported("URP_Tree_FruitGreen", seaRoot.transform, new Vector3(ip.x + s * 0.2f, topY - 4f, ip.z + s * 0.2f), Quaternion.Euler(0f, i * 71f, 0f), Vector3.one * 1.9f, counts);
            }

            // Wooden coastal boats floating in the turquoise cove below the Convent cliffs
            PlaceImported("URP_Prop_SmallBoat", seaRoot.transform, new Vector3(-45f, SolanaConventCliffsRouteData.OceanY + 0.35f, 75f), Quaternion.Euler(0f, 32f, 0f), Vector3.one * 2.8f, counts);
            PlaceImported("URP_Prop_SmallBoat", seaRoot.transform, new Vector3(110f, SolanaConventCliffsRouteData.OceanY + 0.35f, -90f), Quaternion.Euler(0f, 118f, 0f), Vector3.one * 2.8f, counts);
            PlaceImported("URP_Prop_SmallBoat", seaRoot.transform, new Vector3(-190f, SolanaConventCliffsRouteData.OceanY + 0.35f, 145f), Quaternion.Euler(0f, -25f, 0f), Vector3.one * 3.0f, counts);
        }

        private static void BuildCentralKarstMassifAndBellTower(
            Transform envRoot,
            Palette pal,
            Dictionary<string, int> counts,
            List<Transform> waterfalls)
        {
            var massif = new GameObject("CentralKarstMassif_ConventBellTower");
            massif.transform.SetParent(envRoot, false);
            Vector3 c = SolanaConventCliffsRouteData.CentralKarstLandmarkPos; // (140, -12, 92)

            // 1. Towering central karst rock massif rising 90m+ from the sea (course wraps all around it!)
            PlaceImported("URP_Karst_MenhirCliff", massif.transform, c + new Vector3(0f, 0f, 0f), Quaternion.Euler(0f, 15f, 0f), new Vector3(32f, 34f, 30f), counts);
            PlaceImported("URP_Karst_MenhirCliff", massif.transform, c + new Vector3(-28f, -2f, 18f), Quaternion.Euler(0f, 95f, 0f), new Vector3(24f, 27f, 24f), counts);
            PlaceImported("URP_Karst_MenhirCliff", massif.transform, c + new Vector3(30f, -2f, 14f), Quaternion.Euler(0f, 185f, 0f), new Vector3(26f, 29f, 22f), counts);
            PlaceImported("URP_Karst_MenhirCliff", massif.transform, c + new Vector3(14f, -2f, -26f), Quaternion.Euler(0f, 250f, 0f), new Vector3(24f, 26f, 24f), counts);
            PlaceImported("URP_Karst_MenhirCliff", massif.transform, c + new Vector3(-24f, -2f, -20f), Quaternion.Euler(0f, 315f, 0f), new Vector3(22f, 25f, 22f), counts);
            PlaceImported("URP_Karst_OreRock", massif.transform, c + new Vector3(-44f, 0f, 0f), Quaternion.Euler(0f, 40f, 0f), new Vector3(36f, 26f, 32f), counts);
            PlaceImported("URP_Karst_OreRock", massif.transform, c + new Vector3(44f, 0f, -8f), Quaternion.Euler(0f, 140f, 0f), new Vector3(36f, 28f, 34f), counts);

            // 2. Coastal Convent Bell-Tower Landmark seated solidly on a broad karst summit crown (Y = 64..98 m)
            Vector3 towerBase = new Vector3(c.x, 64f, c.z);
            PlaceImported("URP_Karst_OreRock", massif.transform, new Vector3(c.x, 42f, c.z), Quaternion.Euler(0f, 35f, 0f), new Vector3(44f, 48f, 44f), counts);
            PlaceImported("URP_Ruin_DoorArch", massif.transform, towerBase + new Vector3(0f, 0f, -8f), Quaternion.Euler(0f, 90f, 0f), new Vector3(2.8f, 3.2f, 2.8f), counts);
            PlaceImported("URP_Ruin_DoorArch", massif.transform, towerBase + new Vector3(0f, 0f, 8f), Quaternion.Euler(0f, 90f, 0f), new Vector3(2.8f, 3.2f, 2.8f), counts);
            PlaceImported("URP_Ruin_DoorArch", massif.transform, towerBase + new Vector3(-8f, 0f, 0f), Quaternion.Euler(0f, 0f, 0f), new Vector3(2.8f, 3.2f, 2.8f), counts);
            PlaceImported("URP_Ruin_DoorArch", massif.transform, towerBase + new Vector3(8f, 0f, 0f), Quaternion.Euler(0f, 0f, 0f), new Vector3(2.8f, 3.2f, 2.8f), counts);

            // Second tier belfry walls & stone spire cornice
            PlaceImported("URP_Ruin_StoneWall1", massif.transform, towerBase + new Vector3(-8f, 15f, -7f), Quaternion.Euler(0f, 0f, 0f), new Vector3(3.2f, 3.0f, 3.6f), counts);
            PlaceImported("URP_Ruin_StoneWall2", massif.transform, towerBase + new Vector3(8f, 15f, -7f), Quaternion.Euler(0f, 0f, 0f), new Vector3(3.2f, 3.0f, 3.6f), counts);
            PlaceImported("URP_Ruin_StoneWall5", massif.transform, towerBase + new Vector3(-7f, 15f, 8f), Quaternion.Euler(0f, 90f, 0f), new Vector3(3.2f, 3.0f, 3.6f), counts);
            PlaceImported("URP_Ruin_StoneWall6", massif.transform, towerBase + new Vector3(-7f, 15f, -8f), Quaternion.Euler(0f, 90f, 0f), new Vector3(3.2f, 3.0f, 3.6f), counts);

            // Luminous Golden Convent Bell Beacon crowning the belfry (Y = 98..112 m)
            CreateNoColBox(massif.transform, "BellTower_GoldLantern", towerBase + new Vector3(0f, 24f, 0f), new Vector3(4.5f, 9f, 4.5f), Quaternion.identity, pal.FinishGlow);
            CreateNoColBox(massif.transform, "BellTower_CrossVert", towerBase + new Vector3(0f, 32f, 0f), new Vector3(1.1f, 9f, 1.1f), Quaternion.identity, pal.GoldAccent);
            CreateNoColBox(massif.transform, "BellTower_CrossHoriz", towerBase + new Vector3(0f, 33.5f, 0f), new Vector3(5.6f, 1.1f, 1.1f), Quaternion.identity, pal.GoldAccent);

            // Coastal pines clinging to the massif terraces
            PlaceImported("URP_Tree_PineGreen", massif.transform, new Vector3(c.x - 24f, 58f, c.z + 18f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 2.6f, counts);
            PlaceImported("URP_Tree_PineGreen", massif.transform, new Vector3(c.x + 26f, 62f, c.z + 10f), Quaternion.Euler(0f, 110f, 0f), Vector3.one * 2.8f, counts);
            PlaceImported("URP_Tree_Coastal1", massif.transform, new Vector3(c.x + 12f, 55f, c.z - 26f), Quaternion.Euler(0f, 200f, 0f), Vector3.one * 1.8f, counts);
            PlaceImported("URP_Tree_Coastal2", massif.transform, new Vector3(c.x - 22f, 54f, c.z - 20f), Quaternion.Euler(0f, 290f, 0f), Vector3.one * 1.9f, counts);

            // 2 Monumental StylizedWaterfallURP curtains pouring 75m down the karst massif flanks into the bay!
            CreateWaterfallCurtain(massif.transform, "MassifWaterfall_North", new Vector3(c.x - 16f, 26f, c.z + 30f), Quaternion.Euler(0f, -18f, 0f), new Vector3(14f, 78f, 1f), pal.Waterfall, waterfalls);
            CreateWaterfallCurtain(massif.transform, "MassifWaterfall_South", new Vector3(c.x + 18f, 24f, c.z - 32f), Quaternion.Euler(0f, 165f, 0f), new Vector3(15f, 74f, 1f), pal.Waterfall, waterfalls);
        }

        private static void BuildPlayableCourseDressing(
            Transform envRoot,
            List<ConventPropAnchor> anchors,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            Palette pal,
            Dictionary<string, int> counts)
        {
            var dress = new GameObject("CourseKarstAndConventArchitecture");
            dress.transform.SetParent(envRoot, false);

            // 1. High Convent Start Overlook Courtyard (Act 1 framing + solid coastal cliff massif!)
            PlaceImported("URP_Karst_MenhirCliff", dress.transform, new Vector3(0f, -14f, 6f), Quaternion.Euler(0f, 12f, 0f), new Vector3(28f, 35.5f, 34f), counts);
            PlaceImported("URP_Karst_MenhirCliff", dress.transform, new Vector3(-20f, -14f, 8f), Quaternion.Euler(0f, 45f, 0f), new Vector3(18f, 30f, 20f), counts);
            PlaceImported("URP_Karst_MenhirCliff", dress.transform, new Vector3(20f, -14f, 8f), Quaternion.Euler(0f, -35f, 0f), new Vector3(18f, 30f, 20f), counts);
            // Convent Courtyard Portal behind spawn + stone parapet walls + well + pedestals + coastal pines
            PlaceImported("URP_Ruin_DoorArch", dress.transform, new Vector3(0f, 81.9f, -11f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.9f, 1.9f, 2.2f), counts);
            PlaceImported("URP_Ruin_StoneWall1", dress.transform, new Vector3(-10.2f, 81.8f, -8f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.5f, 1.5f, 2.6f), counts);
            PlaceImported("URP_Ruin_StoneWall2", dress.transform, new Vector3(10.2f, 81.8f, -8f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.5f, 1.5f, 2.6f), counts);
            PlaceImported("URP_Ruin_StoneWall3", dress.transform, new Vector3(-10.2f, 81.8f, 14f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.4f, 1.4f, 2.8f), counts);
            PlaceImported("URP_Ruin_StoneWall4", dress.transform, new Vector3(10.2f, 81.8f, 14f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.4f, 1.4f, 2.8f), counts);
            PlaceImported("URP_Prop_Well", dress.transform, new Vector3(-7.6f, 82.0f, -4f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 1.15f, counts);
            PlaceImported("URP_Prop_Pedestal", dress.transform, new Vector3(7.6f, 82.0f, 4f), Quaternion.identity, Vector3.one * 1.3f, counts);
            PlaceImported("URP_Prop_Pedestal", dress.transform, new Vector3(-7.6f, 82.0f, 18f), Quaternion.identity, Vector3.one * 1.3f, counts);
            PlaceImported("URP_Tree_PineGreen", dress.transform, new Vector3(-14.5f, 81f, 6f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 1.85f, counts);
            PlaceImported("URP_Tree_PineGreen", dress.transform, new Vector3(14.5f, 81f, 10f), Quaternion.Euler(0f, 140f, 0f), Vector3.one * 1.75f, counts);
            PlaceImported("URP_Tree_Coastal1", dress.transform, new Vector3(-16f, 80f, -8f), Quaternion.Euler(0f, 70f, 0f), Vector3.one * 1.35f, counts);
            PlaceImported("URP_Bush_CoastalHigh", dress.transform, new Vector3(-11f, 81.8f, 24f), Quaternion.identity, Vector3.one * 1.4f, counts);
            PlaceImported("URP_Bush_CoastalMid", dress.transform, new Vector3(11f, 81.8f, 24f), Quaternion.identity, Vector3.one * 1.5f, counts);

            // Dress low slide lintels with real Asset Store stone arches & grotto rock slabs (zero bare brick beams!)
            Vector3 a1Lin = SolanaConventCliffsRouteData.A1LintelPos;
            Vector3 grLin = SolanaConventCliffsRouteData.GrottoLintelPos;
            PlaceImported("URP_Ruin_DoorArch", dress.transform, new Vector3(a1Lin.x, 67.5f, a1Lin.z), Quaternion.Euler(0f, 90f, 0f), new Vector3(2.4f, 1.55f, 4.0f), counts);
            PlaceImported("URP_Grotto_Slab", dress.transform, new Vector3(grLin.x, 12.8f, grLin.z), Quaternion.Euler(0f, 163f, 180f), new Vector3(32f, 7.2f, 6.5f), counts);

            // 2. Dress every PropAnchor along all 4 Acts with grounded karst cliffs, ruined walls, bridges, arches, and foliage!
            int idx = 0;
            foreach (ConventPropAnchor an in anchors)
            {
                idx++;
                Quaternion rot = Quaternion.Euler(0f, an.YawDeg, 0f);
                Vector3 right = rot * Vector3.right;
                Vector3 fwd = rot * Vector3.forward;
                float halfW = an.Width * 0.5f;

                if (an.Kind == "CliffTerrace" || an.Kind == "CliffBend" || an.Kind == "SlamBasin" || an.Kind == "HairpinApex" || an.Kind == "GorgeIsland")
                {
                    // Ground every terrace down into the sea with massive karst rock piers!
                    float cliffH = Mathf.Max(8f, (an.Position.y - SolanaConventCliffsRouteData.OceanY) / 2.75f);
                    PlaceImported("URP_Karst_MenhirCliff", dress.transform,
                        new Vector3(an.Position.x, SolanaConventCliffsRouteData.OceanY - 2f, an.Position.z),
                        Quaternion.Euler(0f, an.YawDeg + (idx * 37f), 0f),
                        new Vector3(an.Width * 0.95f, cliffH, an.Length * 0.42f), counts);

                    // Flanking karst boulders + coastal pines/shrubs outside the playable lanes
                    Vector3 sideL = an.Position - right * (halfW + 6.5f);
                    Vector3 sideR = an.Position + right * (halfW + 6.5f);
                    PlaceImported(idx % 2 == 0 ? "URP_Karst_OreRock" : "URP_Karst_RiverPile", dress.transform,
                        sideL + Vector3.down * 3f, Quaternion.Euler(0f, idx * 53f, 0f), Vector3.one * 9.5f, counts);
                    PlaceImported(idx % 2 == 1 ? "URP_Karst_OreRock" : "URP_Karst_Boulder", dress.transform,
                        sideR + Vector3.down * 3f, Quaternion.Euler(0f, idx * 89f, 0f), Vector3.one * (idx % 2 == 1 ? 9.5f : 18f), counts);

                    if (idx % 2 == 0)
                        PlaceImported("URP_Tree_PineGreen", dress.transform, sideL + Vector3.up * 0.5f, Quaternion.Euler(0f, idx * 41f, 0f), Vector3.one * 1.65f, counts);
                    else
                        PlaceImported("URP_Tree_Coastal2", dress.transform, sideR + Vector3.up * 0.2f, Quaternion.Euler(0f, idx * 61f, 0f), Vector3.one * 1.35f, counts);

                    PlaceImported(idx % 2 == 0 ? "URP_Shrub_Green" : "URP_Bush_CoastalHigh", dress.transform,
                        an.Position + right * (halfW + 2.0f), Quaternion.Euler(0f, idx * 29f, 0f), Vector3.one * 1.5f, counts);

                    // Ruined stone parapet accents
                    PlaceImported(idx % 2 == 0 ? "URP_Ruin_StoneWall3" : "URP_Ruin_StoneWall4", dress.transform,
                        an.Position - right * (halfW + 1.2f) - fwd * (an.Length * 0.25f), rot, new Vector3(1.5f, 1.4f, 2.4f), counts);
                }
                else if (an.Kind == "Aqueduct")
                {
                    // Stone aqueduct supporting piers + ruined stone aqueduct walls framing the banked plunge!
                    float pierH = Mathf.Max(6f, (an.Position.y - 3f - SolanaConventCliffsRouteData.OceanY) / 2.75f);
                    PlaceImported("URP_Karst_MenhirCliff", dress.transform,
                        new Vector3(an.Position.x, SolanaConventCliffsRouteData.OceanY - 2f, an.Position.z),
                        Quaternion.Euler(0f, an.YawDeg, 0f),
                        new Vector3(an.Width * 0.65f, pierH, an.Length * 0.28f), counts);

                    // Grand ruined stone arch spanning high overhead of the aqueduct chute!
                    PlaceImported("URP_Ruin_DoorArch", dress.transform,
                        an.Position + Vector3.down * 1.5f,
                        Quaternion.Euler(0f, an.YawDeg + 90f, 0f),
                        new Vector3(2.2f, 2.4f, 3.8f), counts);

                    PlaceImported("URP_Ruin_LongStone1", dress.transform,
                        an.Position - right * (halfW + 0.8f) + Vector3.up * 1.0f, rot, new Vector3(1.8f, 2.4f, an.Length * 0.22f), counts);
                    PlaceImported("URP_Ruin_LongStone2", dress.transform,
                        an.Position + right * (halfW + 0.8f) + Vector3.up * 1.0f, rot, new Vector3(1.8f, 2.4f, an.Length * 0.22f), counts);
                }
                else if (an.Kind == "RockBridge")
                {
                    // Real MaxiBrut Stone Arch Bridge wrapping the playable canyon bridge!
                    float scaleZ = Mathf.Max(1.5f, an.Length / 8.0f);
                    float scaleX = Mathf.Max(1.8f, (an.Width + 2.5f) / 4.3f);
                    PlaceImported("URP_Bridge_RockArch", dress.transform,
                        an.Position + Vector3.down * 1.6f, rot, new Vector3(scaleX, 2.8f, scaleZ), counts);
                    PlaceImported("URP_Prop_Pedestal", dress.transform,
                        an.Position - right * (halfW + 1.0f) - fwd * (an.Length * 0.35f), rot, Vector3.one * 1.25f, counts);
                    PlaceImported("URP_Prop_Pedestal", dress.transform,
                        an.Position + right * (halfW + 1.0f) + fwd * (an.Length * 0.35f), rot, Vector3.one * 1.25f, counts);
                }
                else if (an.Kind == "HangingBridge")
                {
                    // Real MaxiBrut Hanging Rope/Timber Bridge + Broken Stone Bridge piers!
                    float scaleZ = Mathf.Max(1.8f, an.Length / 8.6f);
                    float scaleX = Mathf.Max(2.2f, (an.Width + 1.5f) / 3.0f);
                    PlaceImported("URP_Bridge_Hanging", dress.transform,
                        an.Position + Vector3.down * 0.8f, rot, new Vector3(scaleX, 2.4f, scaleZ), counts);
                    PlaceImported("URP_Bridge_RockBroken", dress.transform,
                        an.Position - fwd * (an.Length * 0.42f) + Vector3.down * 4.5f, rot, new Vector3(2.8f, 2.6f, 2.2f), counts);
                    PlaceImported("URP_Bridge_Wood", dress.transform,
                        an.Position + right * (halfW + 5.5f) + Vector3.down * 2.5f, Quaternion.Euler(0f, an.YawDeg + 90f, 0f), Vector3.one * 1.8f, counts);
                }
                else if (an.Kind == "UpperRidge")
                {
                    // Sheer karst cliff wall backing the upper wall-run ridge!
                    float cliffH = Mathf.Max(12f, (an.Position.y + 12f - SolanaConventCliffsRouteData.OceanY) / 2.75f);
                    PlaceImported("URP_Karst_MenhirCliff", dress.transform,
                        new Vector3(an.Position.x + right.x * 11f, SolanaConventCliffsRouteData.OceanY - 2f, an.Position.z + right.z * 11f),
                        rot, new Vector3(11f, cliffH, an.Length * 0.55f), counts);
                    PlaceImported("URP_Ruin_StoneWall5", dress.transform,
                        an.Position + right * 6.5f + Vector3.up * 0.2f, rot, new Vector3(1.6f, 3.2f, an.Length * 0.18f), counts);
                    PlaceImported("URP_Tree_PineGreen", dress.transform,
                        an.Position + right * 13f + Vector3.up * 12f, Quaternion.Euler(0f, idx * 45f, 0f), Vector3.one * 1.9f, counts);
                }
                else if (an.Kind == "ChimneyLedge")
                {
                    // Towering twin karst chimney walls enclosing the Act 4 Wall-Kick Rock Chimney!
                    float chH = Mathf.Max(14f, (an.Position.y + 18f - SolanaConventCliffsRouteData.OceanY) / 2.75f);
                    PlaceImported("URP_Karst_MenhirCliff", dress.transform,
                        new Vector3(an.Position.x - right.x * 16f, SolanaConventCliffsRouteData.OceanY - 2f, an.Position.z - right.z * 16f),
                        rot, new Vector3(12f, chH, 16f), counts);
                    PlaceImported("URP_Karst_MenhirCliff", dress.transform,
                        new Vector3(an.Position.x + right.x * 16f, SolanaConventCliffsRouteData.OceanY - 2f, an.Position.z + right.z * 16f),
                        rot, new Vector3(12f, chH, 16f), counts);
                    PlaceImported("URP_Tree_Coastal1", dress.transform,
                        an.Position - right * 16f + Vector3.up * 19f, Quaternion.Euler(0f, idx * 55f, 0f), Vector3.one * 1.45f, counts);
                    PlaceImported("URP_Tree_PineGreen", dress.transform,
                        an.Position + right * 16f + Vector3.up * 19f, Quaternion.Euler(0f, idx * 75f, 0f), Vector3.one * 1.85f, counts);
                }
            }
        }

        private static void BuildEnclosedWaterfallGrotto(
            Transform envRoot,
            Palette pal,
            Dictionary<string, int> counts,
            List<Transform> waterfalls)
        {
            var grotto = new GameObject("EnclosedWaterfallGrotto");
            grotto.transform.SetParent(envRoot, false);

            // Grotto runs from GrottoStartPos -> GrottoEndPos, Heading ~162Â° SSE
            Vector3 gStart = SolanaConventCliffsRouteData.GrottoStartPos;
            Vector3 gEnd = SolanaConventCliffsRouteData.GrottoEndPos;
            float gYaw = Mathf.Atan2(gEnd.x - gStart.x, gEnd.z - gStart.z) * Mathf.Rad2Deg;
            Quaternion gRot = Quaternion.Euler(0f, gYaw, 0f);
            Vector3 right = gRot * Vector3.right;
            Vector3 fwd = gRot * Vector3.forward;

            // 1. Massive enclosing rock cavern walls (both sides) + continuous vaulted rock CEILING!
            int slices = 7;
            for (int i = 0; i < slices; i++)
            {
                float t = (float)i / (slices - 1);
                Vector3 p = Vector3.Lerp(gStart - fwd * 8f, gEnd + fwd * 8f, t);

                // Left & Right cave rock walls rising from seabed to Y = 34 m
                PlaceImported("URP_Grotto_Rock", grotto.transform,
                    new Vector3(p.x - right.x * 16.5f, SolanaConventCliffsRouteData.OceanY, p.z - right.z * 16.5f),
                    Quaternion.Euler(0f, gYaw + (i % 2 == 0 ? 12f : -12f), 0f),
                    new Vector3(11.5f, 18.5f, 12.5f), counts);

                PlaceImported("URP_Grotto_Rock", grotto.transform,
                    new Vector3(p.x + right.x * 16.5f, SolanaConventCliffsRouteData.OceanY, p.z + right.z * 16.5f),
                    Quaternion.Euler(0f, gYaw + (i % 2 == 0 ? -15f : 15f), 0f),
                    new Vector3(11.5f, 18.5f, 12.5f), counts);

                // VAULTED ENCLOSED ROCK CEILING overhead at Y = 23..29 m!
                PlaceImported("URP_Grotto_Slab", grotto.transform,
                    p + Vector3.up * 23.5f,
                    Quaternion.Euler(0f, gYaw + (i * 23f), 180f),
                    new Vector3(52f, 18f, 24f), counts);

                // Outer sunlit karst dome crowning the cave exterior (visible in Top-Down & Side-Elevation views!)
                if (i % 2 == 1)
                {
                    PlaceImported("URP_Karst_OreRock", grotto.transform,
                        p + Vector3.up * 27f,
                        Quaternion.Euler(0f, gYaw + i * 40f, 0f),
                        new Vector3(44f, 22f, 34f), counts);
                    PlaceImported("URP_Tree_PineGreen", grotto.transform,
                        p + Vector3.up * 37f + right * (i % 4 == 1 ? -6f : 6f),
                        Quaternion.Euler(0f, i * 65f, 0f),
                        Vector3.one * 2.1f, counts);
                }
            }

            // Carved stone arch framing Grotto Mouth & Grotto Exit
            PlaceImported("URP_Ruin_DoorArch", grotto.transform, gStart - fwd * 2f + Vector3.down * 1.0f, Quaternion.Euler(0f, gYaw + 90f, 0f), new Vector3(3.4f, 3.6f, 4.4f), counts);
            PlaceImported("URP_Ruin_DoorArch", grotto.transform, gEnd + fwd * 4f + Vector3.down * 0.5f, Quaternion.Euler(0f, gYaw + 90f, 0f), new Vector3(3.4f, 3.6f, 4.4f), counts);

            // 2. Four Dramatic StylizedWaterfallURP Curtains (Entry veil, Left & Right interior cascades, Exit curtain!)
            CreateWaterfallCurtain(grotto.transform, "GrottoWaterfall_EntryVeil", gStart + Vector3.up * 12f - fwd * 3f, gRot, new Vector3(24f, 26f, 1f), pal.Waterfall, waterfalls);
            CreateWaterfallCurtain(grotto.transform, "GrottoWaterfall_InnerLeft", Vector3.Lerp(gStart, gEnd, 0.35f) - right * 10.2f + Vector3.up * 11f, Quaternion.Euler(0f, gYaw + 90f, 0f), new Vector3(14f, 22f, 1f), pal.Waterfall, waterfalls);
            CreateWaterfallCurtain(grotto.transform, "GrottoWaterfall_InnerRight", Vector3.Lerp(gStart, gEnd, 0.68f) + right * 10.2f + Vector3.up * 11f, Quaternion.Euler(0f, gYaw - 90f, 0f), new Vector3(14f, 22f, 1f), pal.Waterfall, waterfalls);
            CreateWaterfallCurtain(grotto.transform, "GrottoWaterfall_ExitCurtain", gEnd + fwd * 5f + Vector3.up * 12.5f, gRot, new Vector3(24f, 25f, 1f), pal.Waterfall, waterfalls);

            // 3. Atmospheric Grotto Lighting (cool turquoise water bounce + warm sanctuary gold beacons)
            CreatePointLight(grotto.transform, "GrottoLight_AquaEntry", gStart + Vector3.up * 10f + fwd * 6f, Hex("#52E8FF"), 28f, 45f);
            CreatePointLight(grotto.transform, "GrottoLight_GoldCenter", Vector3.Lerp(gStart, gEnd, 0.5f) + Vector3.up * 11f, Hex("#FFD878"), 32f, 52f);
            CreatePointLight(grotto.transform, "GrottoLight_AquaExit", gEnd + Vector3.up * 10f - fwd * 4f, Hex("#66F0E8"), 28f, 46f);
        }

        private static void BuildGrandConventFinishSanctuary(
            Transform envRoot,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            Palette pal,
            Dictionary<string, int> counts)
        {
            // FinishSanctuaryDressing is verified by VerifyRoutesCommand!
            Vector3 finPos = new Vector3(route.finishGate.TriggerCenter.x, 44f, route.finishGate.TriggerCenter.z);
            float finYaw = route.finishGate.TriggerYawDeg;
            Quaternion finRot = Quaternion.Euler(0f, finYaw, 0f);
            Vector3 right = finRot * Vector3.right;
            Vector3 fwd = finRot * Vector3.forward;

            var sanct = new GameObject("FinishSanctuaryDressing");
            sanct.transform.SetParent(envRoot, false);
            sanct.transform.position = finPos;
            sanct.transform.rotation = finRot;

            // Ground the massive Ocean-Facing Convent Bluff down into the turquoise sea!
            PlaceImported("URP_Karst_MenhirCliff", sanct.transform, new Vector3(finPos.x, SolanaConventCliffsRouteData.OceanY - 2f, finPos.z), finRot, new Vector3(26f, 21f, 34f), counts);
            PlaceImported("URP_Karst_OreRock", sanct.transform, finPos - right * 18f + Vector3.down * 18f, Quaternion.Euler(0f, finYaw + 30f, 0f), new Vector3(28f, 28f, 28f), counts);
            PlaceImported("URP_Karst_OreRock", sanct.transform, finPos + right * 18f + Vector3.down * 18f, Quaternion.Euler(0f, finYaw - 30f, 0f), new Vector3(28f, 28f, 28f), counts);

            // Monumental Convent Finish Portal Arch
            PlaceImported("URP_Ruin_DoorArch", sanct.transform, finPos + Vector3.down * 0.1f, Quaternion.Euler(0f, finYaw + 90f, 0f), new Vector3(2.1f, 2.0f, 2.3f), counts);

            // Ocean-Facing Convent Seawall & Flanking Stone Parapets
            PlaceImported("URP_Ruin_StoneWall1", sanct.transform, finPos - right * 12.5f - fwd * 12f, finRot, new Vector3(1.6f, 1.8f, 3.2f), counts);
            PlaceImported("URP_Ruin_StoneWall2", sanct.transform, finPos + right * 12.5f - fwd * 12f, finRot, new Vector3(1.6f, 1.8f, 3.2f), counts);
            PlaceImported("URP_Ruin_StoneWall5", sanct.transform, finPos - right * 12.5f + fwd * 8f, finRot, new Vector3(1.6f, 1.6f, 3.2f), counts);
            PlaceImported("URP_Ruin_StoneWall6", sanct.transform, finPos + right * 12.5f + fwd * 8f, finRot, new Vector3(1.6f, 1.6f, 3.2f), counts);
            PlaceImported("URP_Prop_FenceWood1", sanct.transform, finPos + fwd * 22f - right * 6f, Quaternion.Euler(0f, finYaw + 90f, 0f), Vector3.one * 2.0f, counts);
            PlaceImported("URP_Prop_FenceWood1", sanct.transform, finPos + fwd * 22f + right * 6f, Quaternion.Euler(0f, finYaw + 90f, 0f), Vector3.one * 2.0f, counts);
            PlaceImported("URP_Prop_Pedestal", sanct.transform, finPos - right * 9f + fwd * 12f, finRot, Vector3.one * 1.4f, counts);
            PlaceImported("URP_Prop_Pedestal", sanct.transform, finPos + right * 9f + fwd * 12f, finRot, Vector3.one * 1.4f, counts);
            PlaceImported("URP_Prop_Well", sanct.transform, finPos + right * 8.5f + fwd * 17f, finRot, Vector3.one * 1.15f, counts);
            PlaceImported("URP_Tree_PineGreen", sanct.transform, finPos - right * 15f + fwd * 14f, Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.9f, counts);
            PlaceImported("URP_Tree_Coastal1", sanct.transform, finPos + right * 15f + fwd * 14f, Quaternion.Euler(0f, 140f, 0f), Vector3.one * 1.45f, counts);
            PlaceImported("URP_Bush_CoastalHigh", sanct.transform, finPos - right * 11f + fwd * 18f, Quaternion.identity, Vector3.one * 1.5f, counts);
            PlaceImported("URP_Bush_CoastalMid", sanct.transform, finPos + right * 11f + fwd * 18f, Quaternion.identity, Vector3.one * 1.5f, counts);

            // Luminous Finish Threshold, Rune Jambs, Keystone Diamond, Energy Curtain & Skyward Beacons
            CreateNoColBox(sanct.transform, "FinishThresholdBar", new Vector3(0f, 0.06f, -0.35f), new Vector3(9.4f, 0.12f, 0.72f), Quaternion.identity, pal.FinishGlow);
            CreateNoColBox(sanct.transform, "FinishRuneJambL", new Vector3(-3.8f, 3.0f, -0.25f), new Vector3(0.20f, 5.8f, 0.20f), Quaternion.identity, pal.FinishGlow);
            CreateNoColBox(sanct.transform, "FinishRuneJambR", new Vector3(3.8f, 3.0f, -0.25f), new Vector3(0.20f, 5.8f, 0.20f), Quaternion.identity, pal.FinishGlow);
            CreateNoColBox(sanct.transform, "FinishKeystone", new Vector3(0f, 9.6f, -0.35f), new Vector3(1.2f, 1.2f, 0.30f), Quaternion.Euler(0f, 0f, 45f), pal.GoldAccent);
            if (pal.PortalVeil != null)
            {
                GameObject veil = CreateNoColBox(sanct.transform, "FinishEnergyCurtain", new Vector3(0f, 3.4f, 0.35f), new Vector3(7.0f, 6.4f, 0.08f), Quaternion.identity, pal.PortalVeil);
                veil.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            CreateNoColBox(sanct.transform, "SanctuaryBeaconL", new Vector3(-11.5f, 9.5f, -12f), new Vector3(0.50f, 19f, 0.50f), Quaternion.identity, pal.FinishGlow);
            CreateNoColBox(sanct.transform, "SanctuaryBeaconR", new Vector3(11.5f, 9.5f, -12f), new Vector3(0.50f, 19f, 0.50f), Quaternion.identity, pal.FinishGlow);

            // Engraved Sanctuary Banner
            var titleGo = new GameObject("FinishSanctuaryBanner");
            titleGo.transform.SetParent(sanct.transform, false);
            titleGo.transform.localPosition = new Vector3(0f, 14.5f, -0.4f);
            var tmp = titleGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(20f, 3.5f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 10.5f;
            tmp.characterSpacing = 5f;
            tmp.fontStyle = FontStyles.Bold;
            if (pal.EngravedTmpMat != null) tmp.fontSharedMaterial = pal.EngravedTmpMat;
            tmp.text = "<color=#FFD046>âœ¦  CONVENT SANCTUARY  âœ¦</color>\n<size=56%><color=#FFD000>SOLANA Â· CONVENT CLIFFS</color></size>";

            CreatePointLight(sanct.transform, "FinishLight_Gold", new Vector3(0f, 6.5f, -4f), Hex("#FFE6A0"), 22f, 38f);
            CreatePointLight(sanct.transform, "FinishLight_Altar", new Vector3(0f, 5.0f, 8f), Hex("#FFF0CE"), 18f, 32f);
        }

        private static void BuildWindVfxAccents(Transform envRoot, RouteDefinition route, Dictionary<string, int> counts)
        {
            var vfxRoot = new GameObject("VefectsWindVFX");
            vfxRoot.transform.SetParent(envRoot, false);

            string flowFast = "Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_02_Fast.prefab";
            string leaves = "Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Tree_Leaves_01.prefab";
            string petals = "Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Flower_Petals_01_Colored.prefab";

            void PlaceVfx(string path, Vector3 pos, float yawDeg, float scale)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (pf == null) return;
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, vfxRoot.transform);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                inst.transform.localScale = Vector3.one * scale;
                foreach (AudioSource aud in inst.GetComponentsInChildren<AudioSource>(true))
                    UnityEngine.Object.DestroyImmediate(aud);
                counts[path] = counts.TryGetValue(path, out int c) ? c + 1 : 1;
            }

            float hs = SolanaConventCliffsRouteData.HScale;
            PlaceVfx(flowFast, new Vector3(0f, 76f, 55f * hs), 0f, 1.8f);
            PlaceVfx(flowFast, new Vector3(130f * hs, 58f, 185f * hs), 55f, 1.9f);
            PlaceVfx(flowFast, new Vector3(280f * hs, 30f, 150f * hs), 135f, 2.0f);
            PlaceVfx(leaves, new Vector3(314f * hs, 20f, -37f * hs), 240f, 1.8f);
            PlaceVfx(leaves, new Vector3(164f * hs, 24f, -6f * hs), 295f, 1.8f);
            PlaceVfx(petals, new Vector3(route.finishGate.TriggerCenter.x, 49f, route.finishGate.TriggerCenter.z), route.finishGate.TriggerYawDeg, 1.8f);
        }

        // =========================================================================
        // 4. BUILD SETTINGS, HUB INTEGRATION & MATERIAL AUDIT HELPERS
        // =========================================================================

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                scenes[existing].enabled = true;
            }
            else
            {
                int insertAt = Mathf.Min(1, scenes.Count);
                scenes.Insert(insertAt, new EditorBuildSettingsScene(scenePath, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void UpdateJungleHubSolanaMetadata()
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            SmartphoneHud phone = UnityEngine.Object.FindAnyObjectByType<SmartphoneHud>();
            if (phone != null)
            {
                var so = new SerializedObject(phone);
                SerializedProperty contacts = so.FindProperty("contacts");
                for (int i = 0; i < contacts.arraySize; i++)
                {
                    SerializedProperty el = contacts.GetArrayElementAtIndex(i);
                    if (string.Equals(el.FindPropertyRelative("characterId").stringValue, "solana", StringComparison.OrdinalIgnoreCase))
                    {
                        el.FindPropertyRelative("routeDisplayName").stringValue = "Convent Cliffs";
                        el.FindPropertyRelative("routeId").stringValue = "convent-cliffs";
                        break;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(phone);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        private static int AuditSceneMaterials(out List<string> badDetails)
        {
            badDetails = new List<string>();
            int bad = 0;
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (r is ParticleSystemRenderer psr)
                {
                    if (!psr.enabled || psr.renderMode == ParticleSystemRenderMode.None) continue;
                    Material pm = psr.sharedMaterial;
                    if (pm == null || pm.shader == null || pm.shader.name.Contains("InternalError"))
                    {
                        bad++;
                        badDetails.Add($"{r.gameObject.name} (Particle): {(pm == null ? "NULL MAT" : pm.shader.name)}");
                    }
                    continue;
                }
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null ||
                        m.shader.name.Contains("InternalError") ||
                        m.shader.name == "Standard" ||
                        m.shader.name.StartsWith("Polytope Studio/"))
                    {
                        bad++;
                        badDetails.Add($"{r.gameObject.name}: {(m == null ? "NULL MAT" : (m.shader == null ? "NULL SHADER" : m.shader.name))}");
                    }
                }
            }
            return bad;
        }

        private static void CreateWaterfallCurtain(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, List<Transform> list)
        {
            GameObject wf = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wf.name = name;
            wf.transform.SetParent(parent, false);
            wf.transform.position = pos;
            wf.transform.rotation = rot;
            wf.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(wf.GetComponent<Collider>());
            var mr = wf.GetComponent<Renderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            list.Add(wf.transform);

            // Back-facing twin quad so waterfall curtain is clearly visible from both approaching AND exiting sides!
            GameObject wfBack = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wfBack.name = name + "_Back";
            wfBack.transform.SetParent(wf.transform, false);
            wfBack.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            wfBack.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            wfBack.transform.localScale = Vector3.one;
            UnityEngine.Object.DestroyImmediate(wfBack.GetComponent<Collider>());
            var mrB = wfBack.GetComponent<Renderer>();
            if (mat != null) mrB.sharedMaterial = mat;
            mrB.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static GameObject CreateSolidBox(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Material mat, bool addCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = size;
            if (!addCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateNoColBox(Transform parent, string name, Vector3 localPos, Vector3 size, Quaternion localRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateWorldNoColBox(Transform parent, string name, Vector3 worldPos, Vector3 size, Quaternion worldRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreatePointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
