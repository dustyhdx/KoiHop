using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FMODUnity;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Landscape-First Genshin-Style Builder for Assets/_JungleMomentum/Scenes/Route_Solana_ConventCliffs.unity:
    /// - Real sculpted 1350m x 1350m Unity Terrain (max height 210m) with 4 URP Terrain Layers
    ///   (vibrant lush sunlit grass, warm weathered stone cliffs, worn cobble-earth path, sandy lakeshore).
    /// - Terrain IS the visible ground on all grounded trail segments (no primitive boxy slabs!),
    ///   while analytical 120 Hz ArenaBox/ArenaRamp colliders align seamlessly beneath the ground & walls!
    /// - Continuous 360° alpine mountain ring (sculpted ridges + angular faceted low-poly peaks).
    /// - Sunlit Cider Lake + winding Waterfall Gorge river + grounded Multi-Arch Stone Bridge +
    ///   Mondstadt-inspired terracotta-roofed Convent Peninsula & Bell Tower.
    /// - ZERO neon accents, ZERO AudioSources, ZERO Jump Pads, 77/77 Poiyomi locked.
    /// </summary>
    public static class SolanaConventCliffsSceneBuilder
    {
        public const string NewScenePath = "Assets/_JungleMomentum/Scenes/Route_Solana_ConventCliffs.unity";
        private const string BackupSolanaScenePath = "Assets/_JungleMomentum/Scenes/Route_Solana_TempleChutes.unity";
        private const string HubScenePath = "Assets/_JungleMomentum/Scenes/JungleHub.unity";

        private const string PrefabRoot = "Assets/_JungleMomentum/Prefabs/ImportedURP";
        private const string MatRoot = "Assets/_JungleMomentum/Art/Materials/ImportedURP";
        private const string TerrainDir = "Assets/_JungleMomentum/Art/Terrain";
        private const string LightingDir = "Assets/_JungleMomentum/Art/Lighting";
        private const string LivingMatsDir = "Assets/_JungleMomentum/Art/Materials/LivingWorld";
        private const string MeshDir = "Assets/_JungleMomentum/Art/Meshes/Environment";

        private const float TerrainSize = 1350f;
        private const float TerrainMaxHeight = 210f;
        private static readonly Vector3 TerrainOrigin = new Vector3(-420f, 0f, -400f);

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

        [MenuItem("Jungle Momentum/Build/Build Route_Solana_ConventCliffs (Landscape-First)")]
        public static void BuildMenu()
        {
            BuildSceneAndIntegrate();
        }

        [CliCommand("build-convent-cliffs", "Build landscape-first Genshin-style Route_Solana_ConventCliffs.unity with sculpted Terrain, Cider Lake, grounded route, and golden-hour lighting", MainThreadRequired = true)]
        public static string BuildSceneAndIntegrate()
        {
            SolanaConventCliffsRouteData.BuildWithSpans(
                out ArenaGeometry arena,
                out RouteDefinition route,
                out List<RouteBoxSpec> boxSpecs,
                out List<RouteRampSpec> rampSpecs,
                out List<ConventWaypointInfo> waypoints,
                out List<ConventPropAnchor> propAnchors,
                out List<RouteCorridorSpan> corridorSpans);

            if (arena.LaunchPads != null && arena.LaunchPads.Count > 0)
                throw new InvalidOperationException("Strict hard lock violation: LaunchPads must be 0!");

            // 1. Clone pre-wired Player rig, Cinemachine cameras & HUD READ-ONLY from backup scene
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

            EditorSceneManager.CloseScene(backupScene, removeScene: true);
            SceneManager.SetActiveScene(newScene);

            // 2. Golden-Hour Genshin Lighting, Skybox & Dedicated URP Volume
            SetupGoldenHourLightingAndAtmosphere();

            // 3. Wire Route Root, Player, Camera, HUD, FMOD
            var routeRoot = new GameObject("ConventCliffsRoute");
            var provider = routeRoot.AddComponent<ArenaGeometryProvider>();
            var runManager = routeRoot.AddComponent<RouteRunManager>();

            provider.SetArenaData(arena, SolanaConventCliffsRouteData.SpawnPos, SolanaConventCliffsRouteData.SpawnYawDeg);

            JunglePlayerController player = infraMap["JunglePlayer"].GetComponent<JunglePlayerController>();
            player.transform.position = SolanaConventCliffsRouteData.SpawnPos;
            player.transform.rotation = Quaternion.Euler(0f, SolanaConventCliffsRouteData.SpawnYawDeg, 0f);
            {
                var pso = new SerializedObject(player);
                pso.FindProperty("arenaProvider").objectReferenceValue = provider;
                pso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(player);
            }

            foreach (VrmCharacterRig rig in player.GetComponentsInChildren<VrmCharacterRig>(true))
            {
                VrmLipSyncDriver lip = rig.GetComponent<VrmLipSyncDriver>();
                if (lip == null) lip = rig.gameObject.AddComponent<VrmLipSyncDriver>();
                lip.BindRig(rig);
                EditorUtility.SetDirty(lip);
            }

            runManager.Configure(player, provider, route);
            RebindHudAndDateController(infraMap, player, runManager);
            EnsureFmodBridgeAndSingleListener(infraMap["Main Camera"]);
            ExpandCameraFarClip(4500f);

            // 4. WORLD FIRST: Sculpt real 1350m x 1350m Unity Terrain + 4-Layer Splatmap!
            var envRoot = new GameObject("ConventCliffs_World");
            Terrain terrain = BuildSculptedValleyTerrain(envRoot.transform, corridorSpans);

            // 5. Build Terrain-Flush Colliders, Dressed Cliff/Masonry Wall-Run Planes & Bronze Speed Poles (ZERO blocky slabs, ZERO neon!)
            var pal = LoadPalette();
            var assetCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            BuildGroundedRouteGeometry(routeRoot.transform, arena, route, boxSpecs, rampSpecs, pal, assetCounts);

            // 6. Populate Sunlit Cider Lake, Waterfall Gorge, Multi-Arch Stone Bridge, Convent Peninsula,
            //    360° Angular Alpine Mountains, Dense Tree Groves, Wildflowers & Wind Petals!
            BuildLakeAndWaterfallGorge(envRoot.transform, terrain, pal, assetCounts);
            BuildGroundedStoneBridge(envRoot.transform, pal, assetCounts);
            BuildConventPeninsulaSanctuary(envRoot.transform, terrain, route, boxSpecs, pal, assetCounts);
            BuildMountainRingAndCliffs(envRoot.transform, terrain, corridorSpans, assetCounts);
            BuildDenseFoliageGrovesAndWildflowers(envRoot.transform, terrain, corridorSpans, assetCounts);
            BuildWindVfxAccents(envRoot.transform, assetCounts);

            var livingRoot = new GameObject("ConventCliffs_LivingWorld");
            livingRoot.AddComponent<LivingWorldAnimator>();

            // 7. Strict Hard-Lock Sanitization
            int strippedAudio = 0;
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
            {
                UnityEngine.Object.DestroyImmediate(aud);
                strippedAudio++;
            }

            int badMaterials = AuditSceneMaterials(out List<string> badMatDetails);

            // 8. Save scene & ensure Build Settings + Hub metadata stay cleanly wired
            EditorSceneManager.MarkSceneDirty(newScene);
            EditorSceneManager.SaveScene(newScene, NewScenePath);
            EnsureSceneInBuildSettings(NewScenePath);
            UpdateJungleHubSolanaMetadata();

            EditorSceneManager.OpenScene(NewScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();

            // 9. Print Complete Report
            var report = new StringBuilder();
            report.AppendLine("=== ROUTE_SOLANA_CONVENTCLIFFS (LANDSCAPE-FIRST) BUILT ===");
            report.AppendLine($"Scene: {NewScenePath}");
            report.AppendLine($"Terrain: {TerrainSize:F0}m x {TerrainSize:F0}m (maxH={TerrainMaxHeight:F0}m) | Boxes={arena.Boxes.Count}, Ramps={arena.Ramps.Count}, BronzeSpeedPoles={arena.Poles.Count}, JumpPads={arena.LaunchPads.Count}, AudioStripped={strippedAudio}, BadMats={badMaterials}");
            foreach (string bm in badMatDetails) report.AppendLine("  [BAD MAT] " + bm);

            report.AppendLine("\n--- SEQUENTIAL ROUTE WAYPOINTS ---");
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
            for (int i = 0; i < waypoints.Count; i++)
            {
                ConventWaypointInfo wp = waypoints[i];
                minX = Mathf.Min(minX, wp.Position.x); maxX = Mathf.Max(maxX, wp.Position.x);
                minY = Mathf.Min(minY, wp.Position.y); maxY = Mathf.Max(maxY, wp.Position.y);
                minZ = Mathf.Min(minZ, wp.Position.z); maxZ = Mathf.Max(maxZ, wp.Position.z);
                float deltaDeg = i == 0 ? 0f : Mathf.DeltaAngle(waypoints[i - 1].HeadingDeg, wp.HeadingDeg);
                report.AppendLine($"  {i,2}. {wp.Name,-34} | ({wp.Position.x,6:F1}, {wp.Position.y,5:F1}, {wp.Position.z,6:F1}) | Hdg={wp.HeadingDeg,5:F1}° | dHdg={deltaDeg,+6:F1}° | {wp.Act}");
            }
            report.AppendLine($"  X=[{minX:F1}..{maxX:F1}] (span={maxX - minX:F1}m), Z=[{minZ:F1}..{maxZ:F1}] (span={maxZ - minZ:F1}m), Y=[{minY:F1}..{maxY:F1}] (delta={maxY - minY:F1}m)");

            report.AppendLine("\n--- IMPORTED URP PREFAB INSTANCE COUNTS ---");
            int totalInstances = 0;
            var byCategory = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var kv in assetCounts.OrderByDescending(x => x.Value))
            {
                report.AppendLine($"  {kv.Value,4}x  {kv.Key}");
                totalInstances += kv.Value;
                string cat = kv.Key.Contains("/") ? kv.Key.Substring(0, kv.Key.IndexOf('/')) : "Other";
                byCategory[cat] = byCategory.TryGetValue(cat, out int cc) ? cc + kv.Value : kv.Value;
            }
            report.AppendLine("--- BY CATEGORY ---");
            foreach (var kv in byCategory.OrderByDescending(x => x.Value))
                report.AppendLine($"  {kv.Value,4}x  {kv.Key}");
            report.AppendLine($"  TOTAL IMPORTED PACK INSTANCES: {totalInstances}");

            string finalReport = report.ToString();
            Debug.Log(finalReport);
            return finalReport;
        }

        // =========================================================================
        // 1. GOLDEN-HOUR GENSHIN LIGHTING, SKYBOX & URP VOLUME
        // =========================================================================

        private static void SetupGoldenHourLightingAndAtmosphere()
        {
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(LightingDir + "/Sky_SolanaConventCliffs_GoldenHour.mat");
            if (skyMat == null)
                skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Fantasy Skybox FREE/Panoramics/FS003/FS003_Sunset.mat");
            if (skyMat != null)
                RenderSettings.skybox = skyMat;

            // Warm golden sunlight vs rich cool sky-blue / lavender ambient shadows (Mondstadt golden-hour palette!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#7EA2DC");
            RenderSettings.ambientEquatorColor = Hex("#DCBFA8");
            RenderSettings.ambientGroundColor = Hex("#45486A");

            // Soft sunlit blue-lavender exponential distance fog creating distinct near / mid / far mountain layers!
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Hex("#BAB9D6");
            RenderSettings.fogDensity = 0.00112f;

            // Low Golden Directional Sun (~19° pitch, warm sunlit gold backlighting the Convent Peninsula & sparkling lake!)
            var sunGo = new GameObject("SunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFDCA0");
            sun.intensity = 2.30f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.74f;
            sun.shadowBias = 0.06f;
            sun.shadowNormalBias = 0.45f;
            sunGo.transform.rotation = Quaternion.Euler(19.0f, 56f, 0f);
            RenderSettings.sun = sun;

            string volPath = LightingDir + "/Vol_SolanaConventCliffs_GoldenHour.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(volPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, volPath);
            }
            profile.components.Clear();

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.Neutral;

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.36f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.68f;
            bloom.tint.overrideState = true;
            bloom.tint.value = Hex("#FFE8C2");

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.10f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 12f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 20f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = Hex("#FFF9F0");

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.14f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.44f;

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("ConventCliffs_GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;
        }

        // =========================================================================
        // 2. REAL SCULPTED 1350m x 1350m UNITY TERRAIN + 4-LAYER SPLATMAP
        // =========================================================================

        private static Terrain BuildSculptedValleyTerrain(Transform parent, List<RouteCorridorSpan> spans)
        {
            if (!Directory.Exists(TerrainDir))
                Directory.CreateDirectory(TerrainDir);

            string tdPath = TerrainDir + "/TerrainData_SolanaConventCliffs.asset";
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, tdPath);
            }

            const int hmRes = 513;
            const int amRes = 512;
            td.heightmapResolution = hmRes;
            td.size = new Vector3(TerrainSize, TerrainMaxHeight, TerrainSize);
            td.alphamapResolution = amRes;

            TerrainLayer tlGrass = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainDir + "/Layers/TL_LushGrass.terrainlayer");
            TerrainLayer tlRock = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainDir + "/Layers/TL_MossyCliffRock.terrainlayer");
            TerrainLayer tlPath = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainDir + "/Layers/TL_CobbleEarthPath.terrainlayer");
            TerrainLayer tlSand = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainDir + "/Layers/TL_SandyShore.terrainlayer");
            td.terrainLayers = new[] { tlGrass, tlRock, tlPath, tlSand };

            // 1. Generate Heightfield
            float[,] heights = new float[hmRes, hmRes];
            for (int iz = 0; iz < hmRes; iz++)
            {
                float wz = TerrainOrigin.z + (iz / (float)(hmRes - 1)) * TerrainSize;
                for (int ix = 0; ix < hmRes; ix++)
                {
                    float wx = TerrainOrigin.x + (ix / (float)(hmRes - 1)) * TerrainSize;
                    float h = EvaluateMacroLandscapeY(wx, wz);

                    EvaluateCorridorOverlay(wx, wz, spans, out float corridorW, out float corridorTargetY);
                    if (corridorW > 0.0001f)
                        h = Mathf.Lerp(h, corridorTargetY, corridorW);

                    heights[iz, ix] = Mathf.Clamp01(h / TerrainMaxHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // 2. Auto-paint 4-Layer Splatmap (Lush vibrant Mondstadt grass across hills, warm weathered rock on true cliffs, golden-earth trail, sandy shores!)
            float[,,] alpha = new float[amRes, amRes, 4];
            for (int iz = 0; iz < amRes; iz++)
            {
                float nz = iz / (float)(amRes - 1);
                float wz = TerrainOrigin.z + nz * TerrainSize;
                for (int ix = 0; ix < amRes; ix++)
                {
                    float nx = ix / (float)(amRes - 1);
                    float wx = TerrainOrigin.x + nx * TerrainSize;
                    float y = td.GetInterpolatedHeight(nx, nz);
                    float steep = td.GetSteepness(nx, nz);

                    float distToTrail = DistanceToPaintedTrail(wx, wz, spans);

                    // Keep rolling hills lush sunlit green! Only expose stone cliff texture on genuinely steep cliff faces (> 32°) or alpine crags (> 128m)
                    float wRock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 48f, steep));
                    float highRock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(128f, 165f, y)) * 0.55f;
                    wRock = Mathf.Clamp01(Mathf.Max(wRock, highRock));

                    float wSand = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9.2f, 6.1f, y)) * (1f - wRock * 0.7f);
                    float wPath = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11.5f, 6.5f, distToTrail)) * (1f - wRock * 0.65f);
                    float wGrass = Mathf.Clamp01(1f - Mathf.Clamp01(wRock + wSand * 0.85f + wPath * 0.85f));

                    float n = Mathf.PerlinNoise(wx * 0.025f + 11f, wz * 0.025f + 23f);
                    wGrass += (1f - wRock) * (1f - wSand) * 0.14f * n;

                    float sum = wGrass + wRock + wPath + wSand;
                    if (sum < 1e-4f) { wGrass = 1f; sum = 1f; }
                    alpha[iz, ix, 0] = wGrass / sum;
                    alpha[iz, ix, 1] = wRock / sum;
                    alpha[iz, ix, 2] = wPath / sum;
                    alpha[iz, ix, 3] = wSand / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(td);

            GameObject tGo = Terrain.CreateTerrainGameObject(td);
            tGo.name = "ConventCliffs_ValleyTerrain";
            tGo.transform.SetParent(parent, false);
            tGo.transform.position = TerrainOrigin;

            Terrain t = tGo.GetComponent<Terrain>();
            t.heightmapPixelError = 3f;
            t.basemapDistance = 1800f;
            t.drawInstanced = true;
            t.shadowCastingMode = ShadowCastingMode.On;

            Shader urpTerrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (urpTerrainShader != null)
            {
                string tMatPath = TerrainDir + "/Mat_Terrain_ConventCliffs.mat";
                Material tMat = AssetDatabase.LoadAssetAtPath<Material>(tMatPath);
                if (tMat == null)
                {
                    tMat = new Material(urpTerrainShader);
                    AssetDatabase.CreateAsset(tMat, tMatPath);
                }
                else tMat.shader = urpTerrainShader;
                t.materialTemplate = tMat;
            }

            return t;
        }

        private static float EvaluateMacroLandscapeY(float wx, float wz)
        {
            float vx = wx - 225f;
            float vz = wz - 200f;
            float radialDist = Mathf.Sqrt(vx * vx + vz * vz);

            float n1 = Fbm(wx * 0.0038f + 3.1f, wz * 0.0038f + 7.4f);
            float n2 = Fbm(wx * 0.0105f + 19.3f, wz * 0.0105f + 5.7f);
            float rolling = 16f + (n1 - 0.5f) * 26f + (n2 - 0.5f) * 8f;

            // 1. High Grassy Southwest Overlook Cliff around (0, 0) at ~74m dropping steeply NE into a lush ravine so
            //    Act 1 Start has an UNOBSTRUCTED panoramic Mondstadt vista straight across Cider Lake & Convent Peninsula!
            float overlookMask = Gaussian2D(wx, wz, -16f, -16f, 72f, 68f);
            float westRidgeMask = Gaussian2D(wx, wz, -14f, 120f, 82f, 108f);
            float h = rolling + overlookMask * 62f + westRidgeMask * 24f;

            // Carve open foreground sightline valley directly between Overlook lip (15,15) and Cider Lake (140,140)
            float vistaDip = Gaussian2D(wx, wz, 64f, 52f, 64f, 54f);
            h = Mathf.Lerp(h, 7.5f + n2 * 3.5f, vistaDip * 0.90f);

            // 2. Sculpted Cider Lake Basin (broad winding azure lake with sunlit bays & coves, dipping cleanly below LakeY=6.0m!)
            float lakeMain = Gaussian2D(wx, wz, 205f, 165f, 118f, 102f);
            float lakeSouthArm = Gaussian2D(wx, wz, 265f, 58f, 145f, 102f);
            float lakeWestBay = Gaussian2D(wx, wz, 138f, 142f, 76f, 66f);
            float lakeNorthCove = Gaussian2D(wx, wz, 172f, 255f, 64f, 50f);
            float lakeMask = Mathf.Clamp01(lakeMain * 1.18f + lakeSouthArm * 1.0f + lakeWestBay * 0.88f + lakeNorthCove * 0.62f);
            h = Mathf.Lerp(h, 1.0f + n2 * 1.5f, Mathf.SmoothStep(0f, 1f, lakeMask));

            // 3. Winding Highland Waterfall Gorge & River feeding from NW highlands into Cider Lake!
            float riverX = 48f + Mathf.Sin(wz * 0.016f) * 16f;
            float gorgeDist = Mathf.Abs(wx - riverX);
            if (wz > 175f && wz < 340f)
            {
                float gorgeCut = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(8f, 38f, gorgeDist));
                float gorgeEndFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(175f, 215f, wz)) *
                                     Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(340f, 300f, wz));
                h = Mathf.Lerp(h, 4.0f, gorgeCut * gorgeEndFade * 0.72f);
            }
            float riverLinkDist = DistancePointToSegment2D(wx, wz, 55f, 280f, 145f, 215f);
            float riverLinkMask = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(6f, 24f, riverLinkDist));
            h = Mathf.Lerp(h, 3.0f, riverLinkMask * 0.85f);

            // 4. Broad Grounded Terraced Convent Peninsula jutting into Cider Lake from the east!
            float penOuter = Gaussian2D(wx, wz, 355f, 180f, 118f, 68f);
            float penFinishHead = Gaussian2D(wx, wz, 435f, 188f, 74f, 56f);
            float penMask = Mathf.Clamp01(penOuter * 1.15f + penFinishHead * 0.95f);
            float penTargetY = 17f + penFinishHead * 12f + (n2 - 0.5f) * 3.0f;
            if (penMask > 0.08f)
            {
                h = Mathf.Lerp(h, penTargetY, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.55f, penMask)));
            }

            // 5. Continuous 360° Alpine Mountain Ring with crisp jagged ridgelines wrapping the entire valley!
            float ang = Mathf.Atan2(vz, vx);
            float ridgeVar = 320f + Mathf.Sin(ang * 3f + 0.7f) * 36f + Mathf.Cos(ang * 5f - 1.1f) * 26f;
            float ringT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ridgeVar, ridgeVar + 260f, radialDist));
            // Ridged noise for sharper alpine crests instead of round bumps!
            float ridgedNoise = 1f - Mathf.Abs(Fbm(wx * 0.0055f + 41f, wz * 0.0055f + 17f) * 2f - 1f);
            float peakMod = 0.55f + 0.85f * ridgedNoise * ridgedNoise;
            h += ringT * ringT * 155f * peakMod;

            // Signature dramatic backdrop peaks behind Cider Lake & Convent Peninsula (just like Mondstadt's horizon!)
            float centralBackdropPeak = Gaussian2D(wx, wz, 330f, 560f, 145f, 105f) * 105f;
            float nePeak = Gaussian2D(wx, wz, 590f, 440f, 145f, 115f) * 112f;
            float nwPeak = Gaussian2D(wx, wz, 40f, 520f, 150f, 110f) * 95f;
            h += (centralBackdropPeak + nePeak + nwPeak) * (0.72f + 0.48f * ridgedNoise);

            return Mathf.Clamp(h, 0.5f, TerrainMaxHeight - 4f);
        }

        private static void EvaluateCorridorOverlay(
            float wx,
            float wz,
            List<RouteCorridorSpan> spans,
            out float bestWeight,
            out float bestY)
        {
            bestWeight = 0f;
            bestY = 0f;

            float weightedYSum = 0f;
            float weightSum = 0f;
            float maxWeight = 0f;

            for (int i = 0; i < spans.Count; i++)
            {
                RouteCorridorSpan s = spans[i];
                float dist = DistanceAndTPointToSegment2D(wx, wz, s.Start.x, s.Start.z, s.End.x, s.End.z, out float t);
                float inner = s.HalfWidth + 1.8f;
                float outer = s.HalfWidth + (s.IsBridgeOverWater ? 16f : 26f);
                if (dist >= outer) continue;

                float w = dist <= inner ? 1f : Mathf.SmoothStep(1f, 0f, (dist - inner) / (outer - inner));
                // Terrain sits right at exact playable surface Y (0.0m flush!) so disabling boxy meshes leaves crisp ground contact!
                float targetY = s.IsBridgeOverWater ? 1.2f : Mathf.Lerp(s.Start.y, s.End.y, t);

                float wPow = w * w + 0.0001f;
                weightedYSum += targetY * wPow;
                weightSum += wPow;
                if (w > maxWeight) maxWeight = w;
            }

            if (weightSum > 0f)
            {
                bestWeight = maxWeight;
                bestY = weightedYSum / weightSum;
            }
        }

        private static float DistanceToPaintedTrail(float wx, float wz, List<RouteCorridorSpan> spans)
        {
            float best = 999f;
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].IsBridgeOverWater || !spans[i].PaintTrailPath) continue;
                float d = DistancePointToSegment2D(wx, wz, spans[i].Start.x, spans[i].Start.z, spans[i].End.x, spans[i].End.z);
                float edgeD = Mathf.Max(0f, d - spans[i].HalfWidth + 7.5f);
                if (edgeD < best) best = edgeD;
            }
            return best;
        }

        private static float DistanceToAnyCorridor(float wx, float wz, List<RouteCorridorSpan> spans)
        {
            float best = 999f;
            for (int i = 0; i < spans.Count; i++)
            {
                float d = DistancePointToSegment2D(wx, wz, spans[i].Start.x, spans[i].Start.z, spans[i].End.x, spans[i].End.z);
                float edgeD = Mathf.Max(0f, d - spans[i].HalfWidth);
                if (edgeD < best) best = edgeD;
            }
            return best;
        }

        // =========================================================================
        // 3. TERRAIN-FLUSH COLLIDERS, NATURAL WALL-RUN DRESSING & BRONZE POLES
        // =========================================================================

        private struct Palette
        {
            public Material TrailCobble;
            public Material StoneWall1;
            public Material WaterLake;
            public Material Waterfall;
            public Mesh WaterGridMesh;
        }

        private static Palette LoadPalette()
        {
            return new Palette
            {
                TrailCobble = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/URP_Trail_Cobblestone.mat"),
                StoneWall1 = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/URP_AP4_Atlas1.mat"),
                WaterLake = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/URP_Water_CiderLake.mat"),
                Waterfall = AssetDatabase.LoadAssetAtPath<Material>(LivingMatsDir + "/Mat_Living_WaterfallSolana.mat"),
                WaterGridMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/Mesh_WaterSurfaceGrid.asset")
            };
        }

        private static void BuildGroundedRouteGeometry(
            Transform parent,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            Palette pal,
            Dictionary<string, int> counts)
        {
            // 1. Playable Boxes:
            //    - Terrain-grounded terraces: keep invisible analytical BoxCollider flush with sculpted Terrain (ZERO boxy slabs!)
            //    - Only Finish Sanctuary has a visible weathered stone plaza floor.
            //    - WallRunnable cliff/rampart walls: hide primitive cube & dress with real ImportedURP masonry walls or faceted cliffs!
            foreach (RouteBoxSpec spec in boxSpecs)
            {
                ArenaBox b = spec.Box;
                Vector3 center = new Vector3(0.5f * (b.MinX + b.MaxX), 0.5f * (b.MinY + b.MaxY), 0.5f * (b.MinZ + b.MaxZ));
                Vector3 size = new Vector3(b.MaxX - b.MinX, b.MaxY - b.MinY, b.MaxZ - b.MinZ);
                Quaternion rot = Quaternion.Euler(0f, b.YawDeg, 0f);

                bool showMesh = b.Id == "A4_FinishSanctuary";
                GameObject go = CreateSolidBox(parent, b.Id, center, size, rot, pal.TrailCobble);
                if (!showMesh)
                {
                    var mr = go.GetComponent<Renderer>();
                    if (mr != null) mr.enabled = false;
                }

                if (b.WallRunnable)
                {
                    DressWallRunSurfaceNaturally(parent, b, center, size, rot, counts);
                }
            }

            // 2. Playable Sloped & Banked Ramps:
            //    - Sculpted Terrain provides the organic grassy/cobble-earth visual surface!
            //    - ONLY A4_ArchedStoneBridge renders its clean stone bridge deck (recessed neatly inside the stone bridge arches!).
            foreach (RouteRampSpec spec in rampSpecs)
            {
                ArenaRamp r = spec.Ramp;
                bool showMesh = r.Id == "A4_ArchedStoneBridge";
                CreateBankedRampMesh(parent, r, pal.TrailCobble, showMesh);
            }

            // 3. Dark Weathered-Bronze Speed Poles with Carved Stone Plinths & Warm Brass Rings (ZERO hot-pink!)
            foreach (SpeedPole p in arena.Poles)
            {
                float yScale = Mathf.Clamp(p.Height / 14.5f, 0.7f, 1.35f);
                GameObject inst = PlaceImported("Props/URP_Prop_SpeedPole_Bronze", parent,
                    new Vector3(p.X, p.Y, p.Z), Quaternion.identity, new Vector3(1f, yScale, 1f), counts);
                if (inst != null) inst.name = p.Id;
            }

            // 4. Subtle Grounded Stone Trail Cairns at Checkpoints (ZERO giant yellow frames, ZERO clutter on Overlook!)
            foreach (RouteCheckpointData cp in route.checkpoints)
            {
                PlaceNaturalStoneCairnPair(parent, $"Landmark_{cp.Label.Replace(" ", "")}",
                    new Vector3(cp.TriggerCenter.x, cp.RespawnPosition.y, cp.TriggerCenter.z),
                    cp.TriggerYawDeg, 20.0f, counts);
            }
        }

        private static void DressWallRunSurfaceNaturally(
            Transform parent, ArenaBox b, Vector3 center, Vector3 size, Quaternion rot, Dictionary<string, int> counts)
        {
            bool isConventMasonry = b.Id.StartsWith("A4_TerraceWall");
            bool isGorgeWall = b.Id.Contains("Gorge");
            Vector3 fwd = rot * Vector3.forward;
            float len = size.z;

            if (isConventMasonry)
            {
                // Dress Convent terrace wall-run flanks with real weathered AP4 stone rampart walls!
                int segs = Mathf.Max(2, Mathf.RoundToInt(len / 11f));
                for (int i = 0; i < segs; i++)
                {
                    float t = ((i + 0.5f) / segs) - 0.5f;
                    Vector3 pos = new Vector3(center.x, b.MinY, center.z) + fwd * (t * len);
                    string pref = (i % 2 == 0) ? "Ruins_Arches_Towers/URP_Ruin_StoneWall1" : "Ruins_Arches_Towers/URP_Ruin_StoneWall2";
                    PlaceImported(pref, parent, pos, rot, new Vector3(3.2f, 3.4f, 3.1f), counts);
                }
            }
            else
            {
                // Dress hillside / gorge / lakeside cliff wall-run faces with real angular faceted cliff rocks embedded into the slope!
                int segs = Mathf.Max(2, Mathf.RoundToInt(len / 20f));
                string pref = isGorgeWall ? "CliffWalls_Rocks/URP_Cliff_GorgeDark" : "CliffWalls_Rocks/URP_Cliff_BroadFace_A";
                for (int i = 0; i < segs; i++)
                {
                    float t = ((i + 0.5f) / segs) - 0.5f;
                    // Embed the cliff rock cleanly behind the analytical wall-run plane so its faceted stone face sits right on the wall!
                    Vector3 pos = new Vector3(center.x, b.MinY + 2f, center.z) + fwd * (t * len) - (rot * Vector3.right) * 4.5f;
                    PlaceImported(pref, parent, pos, Quaternion.Euler(0f, b.YawDeg + (i % 2 == 0 ? 8f : -8f), 0f),
                        new Vector3(0.62f, 0.85f, 0.95f), counts);
                }
            }
        }

        private static void PlaceNaturalStoneCairnPair(Transform parent, string name, Vector3 center, float yawDeg, float spanWidth, Dictionary<string, int> counts)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = center;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            float hw = spanWidth * 0.5f;

            PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneBlock1", root.transform,
                root.transform.TransformPoint(new Vector3(-hw, -0.1f, 0f)),
                Quaternion.Euler(0f, yawDeg + 12f, 0f), new Vector3(2.2f, 2.2f, 2.2f), counts);
            PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneBlock1", root.transform,
                root.transform.TransformPoint(new Vector3(hw, -0.1f, 0f)),
                Quaternion.Euler(0f, yawDeg - 14f, 0f), new Vector3(2.2f, 2.2f, 2.2f), counts);
        }

        private static void CreateBankedRampMesh(Transform parent, ArenaRamp r, Material mat, bool showMesh)
        {
            float cx = 0.5f * (r.MinX + r.MaxX);
            float cz = 0.5f * (r.MinZ + r.MaxZ);
            float hx = 0.5f * (r.MaxX - r.MinX);
            float hz = 0.5f * (r.MaxZ - r.MinZ);
            float rise = r.TopY - r.BaseY;
            float bankTan = Mathf.Abs(r.BankAngleDeg) > 0.001f ? Mathf.Tan(r.BankAngleDeg * Mathf.Deg2Rad) : 0f;
            float baseThickness = 1.2f;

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
                new Vector3(-hx, y00, -hz), new Vector3(hx, y10, -hz), new Vector3(hx, y11, hz), new Vector3(-hx, y01, hz),
                new Vector3(-hx, botY, -hz), new Vector3(hx, botY, -hz), new Vector3(hx, botY, hz), new Vector3(-hx, botY, hz)
            };

            var verts = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);
            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uS, float vS)
            {
                int idx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(uS, 0)); uvs.Add(new Vector2(uS, vS)); uvs.Add(new Vector2(0, vS));
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            float wTiling = (hx * 2f) * 0.22f;
            float lTiling = (hz * 2f) * 0.22f;
            AddQuad(v[0], v[1], v[2], v[3], wTiling, lTiling);
            AddQuad(v[7], v[6], v[5], v[4], wTiling, lTiling);
            AddQuad(v[4], v[0], v[3], v[7], 1f, lTiling);
            AddQuad(v[1], v[5], v[6], v[2], 1f, lTiling);
            AddQuad(v[4], v[5], v[1], v[0], wTiling, 1f);
            AddQuad(v[3], v[2], v[6], v[7], wTiling, 1f);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.enabled = showMesh;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // =========================================================================
        // 4. SUNLIT CIDER LAKE, HIGHLAND RIVER & WATERFALL GORGE
        // =========================================================================

        private static void BuildLakeAndWaterfallGorge(Transform envRoot, Terrain terrain, Palette pal, Dictionary<string, int> counts)
        {
            var waterRoot = new GameObject("CiderLake_And_WaterfallGorge");
            waterRoot.transform.SetParent(envRoot, false);

            if (pal.WaterGridMesh != null && pal.WaterLake != null)
            {
                var lakeGo = new GameObject("CiderLake_Surface");
                lakeGo.transform.SetParent(waterRoot.transform, false);
                lakeGo.transform.position = new Vector3(235f, SolanaConventCliffsRouteData.LakeY, 165f);
                lakeGo.transform.localScale = new Vector3(620f, 1f, 560f);
                lakeGo.AddComponent<MeshFilter>().sharedMesh = pal.WaterGridMesh;
                var mr = lakeGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = pal.WaterLake;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Wooden coastal boats moored along Cider Lake's coves
            PlaceImported("Props/URP_Prop_SmallBoat", waterRoot.transform, new Vector3(132f, SolanaConventCliffsRouteData.LakeY + 0.12f, 148f), Quaternion.Euler(0f, 28f, 0f), Vector3.one * 2.2f, counts);
            PlaceImported("Props/URP_Prop_SmallBoat", waterRoot.transform, new Vector3(268f, SolanaConventCliffsRouteData.LakeY + 0.12f, 118f), Quaternion.Euler(0f, -64f, 0f), Vector3.one * 2.3f, counts);
            PlaceImported("Props/URP_Prop_SmallBoat", waterRoot.transform, new Vector3(198f, SolanaConventCliffsRouteData.LakeY + 0.12f, 236f), Quaternion.Euler(0f, 142f, 0f), Vector3.one * 2.1f, counts);

            // 2 Monumental StylizedWaterfallURP curtains pouring down the dark faceted gorge cliffs!
            if (pal.Waterfall != null)
            {
                CreateWaterfallCurtain(waterRoot.transform, "GorgeWaterfall_Upper",
                    new Vector3(25f, 30f, 232f), Quaternion.Euler(0f, 82f, 0f), new Vector3(18f, 40f, 1f), pal.Waterfall);
                CreateWaterfallCurtain(waterRoot.transform, "GorgeWaterfall_Lower",
                    new Vector3(27f, 21f, 278f), Quaternion.Euler(0f, 96f, 0f), new Vector3(20f, 36f, 1f), pal.Waterfall);
            }

            // Angular dark wet gorge cliffs & river boulder piles framing the waterfalls
            Vector3[] gorgeCliffs =
            {
                new Vector3(14f, 16f, 214f), new Vector3(12f, 14f, 248f), new Vector3(12f, 12f, 280f),
                new Vector3(18f, 10f, 308f), new Vector3(82f, 14f, 248f), new Vector3(86f, 12f, 276f)
            };
            for (int i = 0; i < gorgeCliffs.Length; i++)
            {
                Vector3 p = gorgeCliffs[i];
                PlaceImported("CliffWalls_Rocks/URP_Cliff_GorgeDark", waterRoot.transform, p,
                    Quaternion.Euler(0f, i * 47f, 0f), new Vector3(1.1f, 1.15f, 1.05f), counts);
                PlaceImported("CliffWalls_Rocks/URP_Rock_RiverPile", waterRoot.transform,
                    new Vector3(p.x + 16f, SampleTerrainY(terrain, p.x + 16f, p.z) - 0.15f, p.z),
                    Quaternion.Euler(0f, i * 73f, 0f), Vector3.one * 5.2f, counts);
            }
        }

        private static void CreateWaterfallCurtain(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject wf = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wf.name = name;
            wf.transform.SetParent(parent, false);
            wf.transform.position = pos;
            wf.transform.rotation = rot;
            wf.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(wf.GetComponent<Collider>());
            var r = wf.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // =========================================================================
        // 5. GROUNDED LOW MULTI-ARCH STONE BRIDGE ANCHORED INTO BOTH RIVERBANKS
        // =========================================================================

        private static void BuildGroundedStoneBridge(Transform envRoot, Palette pal, Dictionary<string, int> counts)
        {
            var bridgeRoot = new GameObject("GroundedStoneBridge");
            bridgeRoot.transform.SetParent(envRoot, false);

            Vector3 pW = SolanaConventCliffsRouteData.BridgeWestPos;
            Vector3 pE = SolanaConventCliffsRouteData.BridgeEastPos;
            Vector3 span = pE - pW;
            float yaw = Mathf.Atan2(span.x, span.z) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = rot * Vector3.right;

            // 5 seamlessly linked MaxiBrut arched stone bridges seated slightly lower so clean stone deck stays 100% flush with zero z-fighting!
            const int archCount = 5;
            for (int i = 0; i < archCount; i++)
            {
                float t = (i + 0.5f) / archCount;
                Vector3 pos = Vector3.Lerp(pW, pE, t);
                PlaceImported("Bridges_Steps/URP_Bridge_RockArch", bridgeRoot.transform,
                    new Vector3(pos.x, pos.y - 4.35f, pos.z), rot, new Vector3(2.38f, 1.85f, 1.52f), counts);
            }

            // Solid weathered masonry piers going all the way down into the lakebed + low stone parapet walls!
            for (int i = 0; i <= archCount; i++)
            {
                float t = i / (float)archCount;
                Vector3 pierPos = Vector3.Lerp(pW, pE, t);
                CreateNoColBox(bridgeRoot.transform, $"BridgePier_{i}",
                    new Vector3(pierPos.x, 4.4f, pierPos.z), new Vector3(14.8f, 9.4f, 3.0f), rot, pal.StoneWall1);

                PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneBlock1", bridgeRoot.transform,
                    pierPos - right * 7.1f + Vector3.up * 0.05f, rot, new Vector3(1.8f, 2.0f, 1.8f), counts);
                PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneBlock1", bridgeRoot.transform,
                    pierPos + right * 7.1f + Vector3.up * 0.05f, rot, new Vector3(1.8f, 2.0f, 1.8f), counts);
            }

            // Low weathered stone bridge railings along both sides
            for (int i = 0; i < archCount; i++)
            {
                float t = (i + 0.5f) / archCount;
                Vector3 mid = Vector3.Lerp(pW, pE, t);
                PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneWall3", bridgeRoot.transform,
                    mid - right * 7.1f - Vector3.up * 0.05f, rot, new Vector3(1.4f, 1.05f, 5.4f), counts);
                PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneWall3", bridgeRoot.transform,
                    mid + right * 7.1f - Vector3.up * 0.05f, rot, new Vector3(1.4f, 1.05f, 5.4f), counts);
            }
        }

        // =========================================================================
        // 6. MONDSTADT-INSPIRED GROUNDED CONVENT SANCTUARY PENINSULA & BELL TOWER
        // =========================================================================

        private static void BuildConventPeninsulaSanctuary(
            Transform envRoot,
            Terrain terrain,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            Palette pal,
            Dictionary<string, int> counts)
        {
            var convRoot = new GameObject("ConventPeninsula_Sanctuary");
            convRoot.transform.SetParent(envRoot, false);

            // 1. Stone Gatehouse Arch & Twin Turrets welcoming the player off the Stone Bridge!
            Vector3 gatePos = new Vector3(254f, 10.6f, 165f);
            PlaceImported("Ruins_Arches_Towers/URP_Ruin_DoorArch", convRoot.transform, gatePos, Quaternion.Euler(0f, 96f, 0f), new Vector3(2.8f, 2.6f, 2.8f), counts);
            PlaceImported("Ruins_Arches_Towers/URP_Convent_WatchTurret", convRoot.transform, gatePos + new Vector3(2f, -1.8f, 15.5f), Quaternion.Euler(0f, 15f, 0f), Vector3.one * 1.25f, counts);
            PlaceImported("Ruins_Arches_Towers/URP_Convent_WatchTurret", convRoot.transform, gatePos + new Vector3(2f, -1.8f, -15.5f), Quaternion.Euler(0f, -25f, 0f), Vector3.one * 1.25f, counts);

            // 2. Towering Mondstadt-Inspired Convent Cathedral Bell Tower (tall dramatic skyline!)
            Vector3 belfryPos = SolanaConventCliffsRouteData.ConventBellTowerPos;
            float belfryGroundY = SampleTerrainY(terrain, belfryPos.x, belfryPos.z);
            PlaceImported("Ruins_Arches_Towers/URP_Convent_BellTower", convRoot.transform,
                new Vector3(belfryPos.x, belfryGroundY - 2.2f, belfryPos.z), Quaternion.Euler(0f, -12f, 0f), Vector3.one * 1.85f, counts);

            // 3. Clustered Red-Terracotta Convent Chapel Halls & Watch Turrets across the grounded peninsula!
            (Vector3 pos, float yaw, float scale)[] chapels =
            {
                (new Vector3(312f, 16f, 198f), 14f, 1.22f),
                (new Vector3(322f, 16f, 134f), -18f, 1.15f),
                (new Vector3(356f, 20f, 140f), 82f, 1.20f),
                (new Vector3(398f, 24f, 218f), 25f, 1.25f),
                (new Vector3(404f, 24f, 146f), -15f, 1.18f),
                (new Vector3(338f, 18f, 224f), 68f, 1.12f),
                (new Vector3(286f, 14f, 192f), -12f, 1.08f)
            };
            foreach (var c in chapels)
            {
                float gy = SampleTerrainY(terrain, c.pos.x, c.pos.z);
                PlaceImported("Ruins_Arches_Towers/URP_Convent_ChapelHall", convRoot.transform,
                    new Vector3(c.pos.x, gy - 2.0f, c.pos.z), Quaternion.Euler(0f, c.yaw, 0f), Vector3.one * c.scale, counts);
            }

            (Vector3 pos, float scale)[] turrets =
            {
                (new Vector3(288f, 14f, 214f), 1.15f),
                (new Vector3(290f, 13f, 128f), 1.10f),
                (new Vector3(346f, 19f, 232f), 1.28f),
                (new Vector3(392f, 24f, 236f), 1.38f),
                (new Vector3(448f, 26f, 222f), 1.30f),
                (new Vector3(448f, 26f, 152f), 1.28f),
                (new Vector3(382f, 22f, 132f), 1.22f)
            };
            for (int i = 0; i < turrets.Length; i++)
            {
                float gy = SampleTerrainY(terrain, turrets[i].pos.x, turrets[i].pos.z);
                PlaceImported("Ruins_Arches_Towers/URP_Convent_WatchTurret", convRoot.transform,
                    new Vector3(turrets[i].pos.x, gy - 2.2f, turrets[i].pos.z), Quaternion.Euler(0f, i * 37f, 0f), Vector3.one * turrets[i].scale, counts);
            }

            // 4. Perimeter Weathered Stone Citadel Rampart Walls encircling the Convent Peninsula coastline!
            Vector3 penC = SolanaConventCliffsRouteData.ConventPeninsulaCenter;
            for (int i = 0; i < 20; i++)
            {
                float ang = (i * (360f / 20f)) * Mathf.Deg2Rad;
                if (Mathf.Cos(ang) < -0.78f) continue;
                float wx = penC.x + Mathf.Cos(ang) * 98f;
                float wz = penC.z + Mathf.Sin(ang) * 58f;
                float gy = Mathf.Max(SolanaConventCliffsRouteData.LakeY + 1.4f, SampleTerrainY(terrain, wx, wz));
                float wallYaw = -ang * Mathf.Rad2Deg;
                string wallPrefab = (i % 2 == 0) ? "Ruins_Arches_Towers/URP_Ruin_StoneWall1" : "Ruins_Arches_Towers/URP_Ruin_StoneWall2";
                PlaceImported(wallPrefab, convRoot.transform, new Vector3(wx, gy - 1.6f, wz), Quaternion.Euler(0f, wallYaw, 0f), new Vector3(3.4f, 3.3f, 5.2f), counts);
            }

            PlaceImported("Props/URP_Prop_Well", convRoot.transform, new Vector3(322f, 16.5f, 158f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 1.25f, counts);

            // 5. Unobstructed Convent Seawall Finish Sanctuary ("FinishSanctuaryDressing" for DateSceneController & VerifyRoutesCommand!)
            ArenaBox finishBox = boxSpecs[boxSpecs.Count - 1].Box;
            float fcx = 0.5f * (finishBox.MinX + finishBox.MaxX);
            float fcz = 0.5f * (finishBox.MinZ + finishBox.MaxZ);
            float fy = finishBox.MaxY;
            float fYaw = finishBox.YawDeg;

            var sanct = new GameObject("FinishSanctuaryDressing");
            sanct.transform.position = new Vector3(fcx, fy, fcz);
            sanct.transform.rotation = Quaternion.Euler(0f, fYaw, 0f);
            Vector3 right = sanct.transform.right;
            Vector3 fwd = sanct.transform.forward;

            PlaceImported("Ruins_Arches_Towers/URP_Ruin_DoorArch", sanct.transform,
                sanct.transform.position - fwd * 2.5f, Quaternion.Euler(0f, fYaw + 90f, 0f), new Vector3(2.8f, 2.7f, 2.9f), counts);

            for (int side = -1; side <= 1; side += 2)
            {
                PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneWall3", sanct.transform,
                    sanct.transform.position + right * (side * 12.8f) + fwd * 8f, Quaternion.Euler(0f, fYaw, 0f), new Vector3(2.0f, 1.5f, 4.5f), counts);
                PlaceImported("Ruins_Arches_Towers/URP_Ruin_StoneWall5", sanct.transform,
                    sanct.transform.position + right * (side * 12.8f) - fwd * 8f, Quaternion.Euler(0f, fYaw, 0f), new Vector3(2.0f, 1.5f, 4.5f), counts);
                PlaceImported("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalHigh", sanct.transform,
                    sanct.transform.position + right * (side * 11.2f) + fwd * 14f, Quaternion.Euler(0f, side * 40f, 0f), Vector3.one * 1.4f, counts);
                PlaceImported("Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch1", sanct.transform,
                    sanct.transform.position + right * (side * 10.4f) + fwd * 6f, Quaternion.Euler(0f, side * 25f, 0f), Vector3.one * 1.8f, counts);
            }

            var altarLightGo = new GameObject("FinishLight_Altar");
            altarLightGo.transform.SetParent(sanct.transform, false);
            altarLightGo.transform.localPosition = new Vector3(0f, 6.5f, 8.0f);
            var al = altarLightGo.AddComponent<Light>();
            al.type = LightType.Point;
            al.color = Hex("#FFE3B0");
            al.intensity = 22f;
            al.range = 24f;
            al.shadows = LightShadows.None;
        }

        // =========================================================================
        // 7. 360° ANGULAR ALPINE MOUNTAINS & EMBEDDED FACETED CLIFF FACES
        // =========================================================================

        private static void BuildMountainRingAndCliffs(
            Transform envRoot,
            Terrain terrain,
            List<RouteCorridorSpan> spans,
            Dictionary<string, int> counts)
        {
            var mtnRoot = new GameObject("MountainRing_And_CliffFaces");
            mtnRoot.transform.SetParent(envRoot, false);
            var rng = new System.Random(4201);

            // 1. Mid-Ring Angular Faceted Alpine Mountain Peaks seated solidly at Y=0..18m around the outer rim (ZERO floating skirts!)
            Vector3 center = new Vector3(225f, 0f, 200f);
            for (int i = 0; i < 18; i++)
            {
                float ang = (i * (360f / 18f) + 6f) * Mathf.Deg2Rad;
                float dist = 545f + (float)(rng.NextDouble() * 65.0);
                float wx = center.x + Mathf.Cos(ang) * dist;
                float wz = center.z + Mathf.Sin(ang) * dist;
                string prefab = (i % 2 == 0) ? "Mountains_Peaks/URP_Mountain_BroadPeak_A" : "Mountains_Peaks/URP_Mountain_BroadPeak_B";
                float sx = 1.45f + (float)(rng.NextDouble() * 0.45);
                float sy = 1.45f + (float)(rng.NextDouble() * 0.55);
                PlaceImported(prefab, mtnRoot.transform, new Vector3(wx, 22f + (i % 3) * 10f, wz),
                    Quaternion.Euler(0f, i * 43f, 0f), new Vector3(sx, sy, sx * 0.95f), counts);
            }

            // 2. Outer Distant Misty Lavender-Blue Alpine Horizon Ring (740-860m out -> distinct layered Genshin silhouettes!)
            for (int i = 0; i < 18; i++)
            {
                float ang = (i * (360f / 18f) + 14f) * Mathf.Deg2Rad;
                float dist = 755f + (i % 3) * 55f;
                float wx = center.x + Mathf.Cos(ang) * dist;
                float wz = center.z + Mathf.Sin(ang) * dist;
                float sx = 1.95f + (i % 3) * 0.35f;
                float sy = 1.75f + (i % 4) * 0.35f;
                PlaceImported("Mountains_Peaks/URP_Mountain_DistantRidge", mtnRoot.transform,
                    new Vector3(wx, 20f + (i % 3) * 14f, wz),
                    Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f), new Vector3(sx, sy, sx * 0.85f), counts);
            }

            // 3. Natural Polytope Cliff Outcrops embedded HALFWAY into steep cliff edges & coastal headlands!
            Vector3[] cliffSpots =
            {
                // Act 1 lower cliff face beneath the overlook lip (kept off the center sightline to the Convent!)
                new Vector3(-24f, 52f, 22f), new Vector3(14f, 44f, 48f),
                // Act 2 Hillside outer cliff banks
                new Vector3(22f, 38f, 92f), new Vector3(28f, 32f, 130f), new Vector3(92f, 24f, 122f),
                new Vector3(92f, 22f, 172f),
                // Act 3 Lakeside cliff bluff
                new Vector3(114f, 18f, 376f), new Vector3(172f, 18f, 374f), new Vector3(230f, 18f, 354f),
                new Vector3(266f, 16f, 298f), new Vector3(258f, 14f, 246f),
                // Convent Peninsula rocky shoreline cliffs
                new Vector3(276f, 8f, 132f), new Vector3(324f, 8f, 120f), new Vector3(398f, 10f, 124f),
                new Vector3(474f, 12f, 162f), new Vector3(478f, 12f, 214f), new Vector3(422f, 10f, 244f),
                new Vector3(336f, 8f, 242f), new Vector3(278f, 8f, 226f)
            };
            for (int i = 0; i < cliffSpots.Length; i++)
            {
                Vector3 cs = cliffSpots[i];
                float gy = SampleTerrainY(terrain, cs.x, cs.z);
                string cliffP = (i % 2 == 0) ? "CliffWalls_Rocks/URP_Cliff_BroadFace_A" : "CliffWalls_Rocks/URP_Cliff_BroadFace_B";
                float s = 0.85f + (float)(rng.NextDouble() * 0.35);
                PlaceImported(cliffP, mtnRoot.transform, new Vector3(cs.x, gy - 2.5f, cs.z),
                    Quaternion.Euler(0f, i * 53f, 0f), new Vector3(s, s * 0.85f, s), counts);
            }
        }

        // =========================================================================
        // 8. DENSE HILLSIDE TREE GROVES, FOREGROUND WILDFLOWERS & BUSHES
        // =========================================================================

        private static void BuildDenseFoliageGrovesAndWildflowers(
            Transform envRoot,
            Terrain terrain,
            List<RouteCorridorSpan> spans,
            Dictionary<string, int> counts)
        {
            var folRoot = new GameObject("FoliageGroves_And_Meadows");
            folRoot.transform.SetParent(envRoot, false);
            var rng = new System.Random(7731);

            string[] pineAndBroadleaf =
            {
                "Trees_Bushes_Grass_Flowers/URP_Tree_PineGreen",
                "Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafGreen",
                "Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafApples",
                "Trees_Bushes_Grass_Flowers/URP_Tree_Coastal1",
                "Trees_Bushes_Grass_Flowers/URP_Tree_Coastal2",
                "Trees_Bushes_Grass_Flowers/URP_Tree_Coastal4",
                "Trees_Bushes_Grass_Flowers/URP_Tree_OakBroadleaf"
            };
            string[] bushes =
            {
                "Trees_Bushes_Grass_Flowers/URP_Bush_Green",
                "Trees_Bushes_Grass_Flowers/URP_Bush_CoastalHigh",
                "Trees_Bushes_Grass_Flowers/URP_Bush_CoastalMid",
                "Trees_Bushes_Grass_Flowers/URP_Bush_CoastalLow"
            };

            // 1. Lush Sunlit Wildflower Meadow right on the Act 1 Grassy Cliff Overlook (like Mondstadt!)
            for (int i = 0; i < 42; i++)
            {
                float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                float rad = 3.2f + (float)(rng.NextDouble() * 17.0);
                float wx = 4f + Mathf.Cos(ang) * rad;
                float wz = 4f + Mathf.Sin(ang) * rad;
                if (Vector2.Distance(new Vector2(wx, wz), Vector2.zero) < 2.8f) continue;
                float gy = SampleTerrainY(terrain, wx, wz);
                if (gy < 69f) continue;

                string fPref = (i % 4 == 0) ? "Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch1"
                             : (i % 4 == 1) ? "Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch2"
                             : (i % 4 == 2) ? "Trees_Bushes_Grass_Flowers/URP_Grass_Tuft"
                                            : "Trees_Bushes_Grass_Flowers/URP_Grass_High";
                float s = 1.35f + (float)(rng.NextDouble() * 0.95);
                PlaceImported(fPref, folRoot.transform, new Vector3(wx, gy - 0.05f, wz),
                    Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * s, counts);

                if (i % 5 == 0)
                {
                    PlaceImported("Trees_Bushes_Grass_Flowers/URP_Flower_Poppy", folRoot.transform,
                        new Vector3(wx + 0.7f, gy - 0.04f, wz - 0.6f), Quaternion.Euler(0f, i * 45f, 0f), Vector3.one * 1.1f, counts);
                }
            }
            // Low framing bushes along the left & right cliff edges of the Act 1 Overlook
            PlaceImported("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalMid", folRoot.transform, new Vector3(-7f, SampleTerrainY(terrain, -7f, 11f) - 0.1f, 11f), Quaternion.Euler(0f, 32f, 0f), Vector3.one * 1.4f, counts);
            PlaceImported("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalMid", folRoot.transform, new Vector3(13f, SampleTerrainY(terrain, 13f, -5f) - 0.1f, -5f), Quaternion.Euler(0f, 115f, 0f), Vector3.one * 1.4f, counts);

            // 2. Dense Clustered Tree Groves carpeting the valley floor below Overlook, hillsides, lakeshore & Convent gardens!
            (Vector2 center, float radius, int count)[] groves =
            {
                // Dense emerald forest plunging right below the Act 1 Overlook cliff (positioned LOW so treetops frame the vista instead of blocking the lake!)
                (new Vector2(68f, 30f), 26f, 18),
                (new Vector2(96f, 68f), 28f, 18),
                (new Vector2(36f, -18f), 26f, 14),
                (new Vector2(-28f, 36f), 28f, 14),
                // Act 2 Hillside Chute flanking groves
                (new Vector2(12f, 108f), 32f, 16),
                (new Vector2(98f, 118f), 26f, 14),
                (new Vector2(12f, 182f), 28f, 14),
                (new Vector2(98f, 198f), 26f, 12),
                // Waterfall Gorge rim pines
                (new Vector2(8f, 258f), 26f, 12),
                (new Vector2(94f, 286f), 24f, 12),
                // Northern Lakeside hillside forest
                (new Vector2(105f, 386f), 38f, 16),
                (new Vector2(184f, 382f), 38f, 16),
                (new Vector2(266f, 344f), 34f, 16),
                // Cove & Lakeside shore trees
                (new Vector2(268f, 266f), 26f, 12),
                (new Vector2(120f, 224f), 22f, 10),
                // Convent Peninsula lush courtyard & coastal shoreline trees
                (new Vector2(292f, 206f), 22f, 10),
                (new Vector2(304f, 132f), 22f, 10),
                (new Vector2(376f, 232f), 24f, 12),
                (new Vector2(382f, 134f), 24f, 12),
                (new Vector2(452f, 224f), 24f, 10),
                // Rolling green hills all across the mid-background (eliminating bare slopes!)
                (new Vector2(-55f, 145f), 52f, 18),
                (new Vector2(-42f, 250f), 52f, 16),
                (new Vector2(130f, 445f), 62f, 18),
                (new Vector2(335f, 395f), 58f, 18),
                (new Vector2(465f, 330f), 56f, 16),
                (new Vector2(485f, 70f), 58f, 16),
                (new Vector2(135f, -35f), 52f, 14)
            };

            foreach (var g in groves)
            {
                for (int k = 0; k < g.count; k++)
                {
                    float a = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float r = Mathf.Sqrt((float)rng.NextDouble()) * g.radius;
                    float wx = g.center.x + Mathf.Cos(a) * r;
                    float wz = g.center.y + Mathf.Sin(a) * r;

                    // Keep playable trail unobstructed AND keep immediate Overlook sightline cone (Y>46m near (15..42, 10..40)) clear!
                    if (DistanceToAnyCorridor(wx, wz, spans) < 3.8f) continue;
                    float gy = SampleTerrainY(terrain, wx, wz);
                    if (gy < SolanaConventCliffsRouteData.LakeY + 1.6f) continue;
                    if (wx > 4f && wx < 48f && wz > 4f && wz < 46f && gy > 40f) continue; // preserve clear Mondstadt overlook sightline!
                    if (SampleTerrainSteepness(terrain, wx, wz) > 44f) continue;

                    string treePrefab = pineAndBroadleaf[rng.Next(pineAndBroadleaf.Length)];
                    float sc = 1.25f + (float)(rng.NextDouble() * 0.90);
                    PlaceImported(treePrefab, folRoot.transform, new Vector3(wx, gy - 0.4f, wz),
                        Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * sc, counts);

                    if (k % 3 == 0)
                    {
                        string bushP = bushes[rng.Next(bushes.Length)];
                        float bx = wx + (float)(rng.NextDouble() - 0.5) * 5f;
                        float bz = wz + (float)(rng.NextDouble() - 0.5) * 5f;
                        float bgy = SampleTerrainY(terrain, bx, bz);
                        if (bgy > SolanaConventCliffsRouteData.LakeY + 1.2f && DistanceToAnyCorridor(bx, bz, spans) >= 2.5f)
                        {
                            PlaceImported(bushP, folRoot.transform, new Vector3(bx, bgy - 0.1f, bz),
                                Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * (1.0f + (float)rng.NextDouble() * 0.7f), counts);
                        }
                    }
                }
            }

            // 3. Trail-edge Wildflowers, Ferns & Coastal Rocks lining scenic shoulders
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].IsBridgeOverWater) continue;
                Vector3 mid = Vector3.Lerp(spans[i].Start, spans[i].End, 0.5f);
                Vector3 dir = (spans[i].End - spans[i].Start);
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) continue;
                dir.Normalize();
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float offset = spans[i].HalfWidth + 1.8f;

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 fp = mid + right * (side * offset);
                    float gy = SampleTerrainY(terrain, fp.x, fp.z);
                    if (gy < SolanaConventCliffsRouteData.LakeY + 1.0f) continue;
                    PlaceImported(side < 0 ? "Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch1" : "Trees_Bushes_Grass_Flowers/URP_Foliage_FernPatch1",
                        folRoot.transform, new Vector3(fp.x, gy - 0.05f, fp.z), Quaternion.Euler(0f, i * 33f, 0f), Vector3.one * 1.6f, counts);
                    if (i % 3 == 0)
                    {
                        PlaceImported("CliffWalls_Rocks/URP_Rock_Boulder_A", folRoot.transform,
                            new Vector3(fp.x + right.x * side * 2.0f, gy - 0.35f, fp.z + right.z * side * 2.0f),
                            Quaternion.Euler(0f, i * 57f, 0f), Vector3.one * 5.0f, counts);
                    }
                }
            }
        }

        private static void BuildWindVfxAccents(Transform envRoot, Dictionary<string, int> counts)
        {
            string petalsPath = "Assets/Vefects/Wind VFX URP/VFX/Prefabs/VFX_Wind_Debris_Flower_Petals_01_Colored.prefab";
            GameObject petalsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(petalsPath);
            if (petalsPrefab == null) return;

            var vfxRoot = new GameObject("WindVfx_GoldenPetals");
            vfxRoot.transform.SetParent(envRoot, false);
            Vector3[] spots =
            {
                new Vector3(8f, 77f, 10f),
                new Vector3(60f, 38f, 160f),
                new Vector3(204f, 14f, 173f),
                new Vector3(436f, 32f, 187f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(petalsPrefab, vfxRoot.transform);
                inst.transform.position = spots[i];
                inst.transform.localScale = Vector3.one * 1.35f;
                foreach (AudioSource a in inst.GetComponentsInChildren<AudioSource>(true))
                    UnityEngine.Object.DestroyImmediate(a);
                counts["Vefects/VFX_Wind_Debris_Flower_Petals"] = counts.TryGetValue("Vefects/VFX_Wind_Debris_Flower_Petals", out int c) ? c + 1 : 1;
            }
        }

        // =========================================================================
        // 9. WIRING, AUDIT & MATH HELPERS
        // =========================================================================

        private static void RebindHudAndDateController(
            Dictionary<string, GameObject> infraMap,
            JunglePlayerController player,
            RouteRunManager runManager)
        {
            if (!infraMap.TryGetValue("RouteHUDCanvas", out GameObject hudCanvas) || hudCanvas == null) return;

            RouteHud routeHud = hudCanvas.GetComponent<RouteHud>();
            if (routeHud != null)
            {
                var so = new SerializedObject(routeHud);
                if (so.FindProperty("runManager") != null) so.FindProperty("runManager").objectReferenceValue = runManager;
                if (so.FindProperty("player") != null) so.FindProperty("player").objectReferenceValue = player;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(routeHud);
            }

            SpeedometerHud speedHud = hudCanvas.GetComponent<SpeedometerHud>();
            if (speedHud != null)
            {
                var so = new SerializedObject(speedHud);
                if (so.FindProperty("player") != null) so.FindProperty("player").objectReferenceValue = player;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(speedHud);
            }

            DateSceneController dateCtrl = hudCanvas.GetComponent<DateSceneController>();
            if (dateCtrl != null)
            {
                var so = new SerializedObject(dateCtrl);
                so.FindProperty("player").objectReferenceValue = player;
                so.FindProperty("runManager").objectReferenceValue = runManager;
                VrmCharacterRig solRig = player.GetComponentsInChildren<VrmCharacterRig>(true)
                    .FirstOrDefault(r => r.gameObject.name.IndexOf("Solana", StringComparison.OrdinalIgnoreCase) >= 0);
                if (solRig != null) so.FindProperty("vrmRig").objectReferenceValue = solRig;
                if (infraMap.TryGetValue("Main Camera", out GameObject camGo))
                    so.FindProperty("cinemachineBrain").objectReferenceValue = camGo.GetComponent<CinemachineBrain>();
                if (infraMap.TryGetValue("CM_DateCamera", out GameObject dCamGo))
                    so.FindProperty("dateCamera").objectReferenceValue = dCamGo.GetComponent<CinemachineCamera>();
                if (infraMap.TryGetValue("DateCameraAnchor", out GameObject anchorGo))
                    so.FindProperty("dateCameraAnchor").objectReferenceValue = anchorGo.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dateCtrl);
            }

            CinemachineCamera tpCm = null, fpCm = null;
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
                if (tpCm != null) pso.FindProperty("thirdPersonCamera").objectReferenceValue = tpCm;
                if (fpCm != null) pso.FindProperty("firstPersonCamera").objectReferenceValue = fpCm;
                pso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(player);
            }
        }

        private static void EnsureFmodBridgeAndSingleListener(GameObject mainCamGo)
        {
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

        private static GameObject PlaceImported(string relPath, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Dictionary<string, int> counts)
        {
            string path = $"{PrefabRoot}/{relPath}.prefab";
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
            counts[relPath] = counts.TryGetValue(relPath, out int c) ? c + 1 : 1;
            return inst;
        }

        private static GameObject CreateSolidBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateNoColBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = CreateSolidBox(parent, name, pos, scale, rot, mat);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
                scenes[existing].enabled = true;
            else
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void UpdateJungleHubSolanaMetadata()
        {
            Scene hub = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            var phone = UnityEngine.Object.FindAnyObjectByType<SmartphoneHud>();
            if (phone != null)
            {
                var so = new SerializedObject(phone);
                SerializedProperty contacts = so.FindProperty("contacts");
                if (contacts != null && contacts.isArray)
                {
                    for (int i = 0; i < contacts.arraySize; i++)
                    {
                        SerializedProperty el = contacts.GetArrayElementAtIndex(i);
                        SerializedProperty cid = el.FindPropertyRelative("characterId");
                        if (cid != null && string.Equals(cid.stringValue, "solana", StringComparison.OrdinalIgnoreCase))
                        {
                            el.FindPropertyRelative("routeId").stringValue = "convent-cliffs";
                            el.FindPropertyRelative("routeDisplayName").stringValue = "Convent Cliffs";
                        }
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(phone);
            }
            EditorSceneManager.MarkSceneDirty(hub);
            EditorSceneManager.SaveScene(hub, HubScenePath);
        }

        private static int AuditSceneMaterials(out List<string> badDetails)
        {
            badDetails = new List<string>();
            int bad = 0;
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (r is ParticleSystemRenderer) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null)
                    {
                        bad++;
                        badDetails.Add($"{r.name}: NULL material");
                    }
                    else if (m.shader == null || m.shader.name.Contains("InternalError") || m.shader.name == "Standard" || m.shader.name.StartsWith("Polytope Studio/"))
                    {
                        bad++;
                        badDetails.Add($"{r.name}: shader={m.shader?.name ?? "NULL"}");
                    }
                }
            }
            return bad;
        }

        private static float SampleTerrainY(Terrain t, float wx, float wz)
        {
            return t.SampleHeight(new Vector3(wx, 0f, wz)) + t.transform.position.y;
        }

        private static float SampleTerrainSteepness(Terrain t, float wx, float wz)
        {
            float nx = Mathf.Clamp01((wx - t.transform.position.x) / t.terrainData.size.x);
            float nz = Mathf.Clamp01((wz - t.transform.position.z) / t.terrainData.size.z);
            return t.terrainData.GetSteepness(nx, nz);
        }

        private static float Fbm(float x, float z)
        {
            float v = 0f, amp = 0.55f, freq = 1f;
            for (int i = 0; i < 4; i++)
            {
                v += amp * Mathf.PerlinNoise(x * freq, z * freq);
                freq *= 2.04f;
                amp *= 0.48f;
            }
            return v;
        }

        private static float Gaussian2D(float x, float z, float cx, float cz, float rx, float rz)
        {
            float dx = (x - cx) / rx;
            float dz = (z - cz) / rz;
            return Mathf.Exp(-(dx * dx + dz * dz));
        }

        private static float DistancePointToSegment2D(float px, float pz, float ax, float az, float bx, float bz)
        {
            return DistanceAndTPointToSegment2D(px, pz, ax, az, bx, bz, out _);
        }

        private static float DistanceAndTPointToSegment2D(float px, float pz, float ax, float az, float bx, float bz, out float t)
        {
            float abx = bx - ax, abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 1e-6f) { t = 0f; return Mathf.Sqrt((px - ax) * (px - ax) + (pz - az) * (pz - az)); }
            t = Mathf.Clamp01(((px - ax) * abx + (pz - az) * abz) / lenSq);
            float cx = ax + abx * t;
            float cz = az + abz * t;
            return Mathf.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz));
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
