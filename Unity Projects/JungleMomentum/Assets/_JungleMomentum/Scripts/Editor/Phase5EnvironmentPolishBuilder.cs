using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using JungleMomentum.Physics;
using JungleMomentum.Player;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Phase 5 Environment Polish Builder:
    /// 1. Enables Depth & Opaque textures on all URP Pipeline Assets & scene cameras so StylizedTropicalWaterURP
    ///    renders real depth gradients, shore foam, Voronoi caustics, and refracted underwater ripples.
    /// 2. Generates high-contrast seamless stylized temple cobblestone, carved gold flagstone, and weathered
    ///    runestone albedo + tangent-space normal maps and applies world-space triplanar stone shaders to
    ///    eliminate UV stretching across all floors, daises, ramps, and walls.
    /// 3. Removes leftover greybox neon portal beams in JungleHub.unity, normalizes ruin arch / wall / bush
    ///    scales to ~1.7 m characters (~3.47 m archway openings), builds sculpted rimmed water basins with zero
    ///    floor/bush clipping, and audits/adds ground colliders (plus Hub ArenaGeometryProvider sync) across all 5 scenes.
    /// 4. Restyles portal signage into weathered carved Runestone Steles, upgrades the Romance Board into a grand
    ///    Sanctuary Runestone Monument, and harmonizes HUD/Date overlays with warm temple-gold & obsidian stone.
    /// Preserves all locked .vrm & Solana mesh assets, Poiyomi character shaders, ZZZ secondary physics,
    /// verified 120 Hz parkour routes, and 0 AudioSources.
    /// </summary>
    public static class Phase5EnvironmentPolishBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string TexDir = RootDir + "/Art/Textures/Environment";
        private const string EnvMatsDir = RootDir + "/Art/Materials/Phase5Env";
        private const string HubMatsDir = RootDir + "/Art/Materials/Hub";
        private const string MeshDir = RootDir + "/Art/Meshes/Environment";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private const string DressingRootName = "Phase5_EnvironmentDressing";
        private const string WaterGridMeshPath = MeshDir + "/Mesh_WaterSurfaceGrid.asset";

        private struct PolishAssets
        {
            public Texture2D CobbleAlbedo;
            public Texture2D CobbleNormal;
            public Texture2D GoldStoneAlbedo;
            public Texture2D GoldStoneNormal;
            public Texture2D RunestoneAlbedo;
            public Texture2D RunestoneNormal;

            public Material HubStoneMat;
            public Material HubWallMat;
            public Material HubGoldMat;
            public Material RunestoneMat;
            public Material PoolBedMat;
            public Material HubWaterMat;
            public Material SolanaWaterMat;
            public Material KoraWaterMat;
            public Material VexaWaterMat;
            public Material EngravedRuneTmpMat;
            public Mesh WaterGridMesh;

            public GameObject DoorArch;
            public GameObject[] StoneWalls;
            public GameObject[] Stones;
            public GameObject[] LongStones;
            public GameObject[] Trees;
            public GameObject[] Bushes;
            public GameObject[] Flowers;
            public GameObject WindPetals;
            public GameObject WindLeaves;
            public GameObject WindFlowSlow;
        }

        [MenuItem("Jungle Momentum/Phase 5/Apply Environment, Water, Normal & Runestone Polish")]
        public static void PolishMenu()
        {
            ApplyEnvironmentPolish();
        }

        [CliCommand("polish-phase5-env", "Fix Hub prop scaling & greybox portals, enable URP depth/opaque water with rimmed basins, add cobblestone normal maps & uniform triplanar UVs, audit/add missing ground colliders, and restyle world UI into carved temple runestones", MainThreadRequired = true)]
        public static string ApplyEnvironmentPolish()
        {
            EnsureFolder(TexDir);
            EnsureFolder(EnvMatsDir);
            EnsureFolder(HubMatsDir);
            EnsureFolder(MeshDir);

            // 1. Enable Depth & Opaque textures on all URP Pipeline Assets
            EnableUrpDepthAndOpaqueTextures();

            // 2. Generate seamless temple cobblestone, carved gold stone & runestone albedo + tangent-space normal maps
            PolishAssets assets = BuildProceduralAssetsAndMaterials();

            // 3. Upgrade all route ground/pad materials so every stone surface has a real normal map & clean contrast
            int upgradedRouteMats = UpgradeRouteGroundMaterials(assets);

            // 4. Overhaul JungleHub.unity (arches, scale, water basins, colliders, ArenaGeometryProvider, runestone signage & HUD)
            string hubReport = PolishJungleHubScene(assets);

            // 5. Apply water grid/seabed depth, missing walkable pad/strip colliders, camera depth/opaque & cohesive HUD across all 4 routes
            int routeCollidersAdded = 0;
            int routeWatersUpgraded = 0;
            routeCollidersAdded += PolishRouteScene(SolanaRoutePath, assets, assets.SolanaWaterMat, ref routeWatersUpgraded);
            routeCollidersAdded += PolishRouteScene(KoraRoutePath, assets, assets.KoraWaterMat, ref routeWatersUpgraded);
            routeCollidersAdded += PolishRouteScene(VexaRoutePath, assets, assets.VexaWaterMat, ref routeWatersUpgraded);
            routeCollidersAdded += PolishRouteScene(LumiRoutePath, assets, assets.HubWaterMat, ref routeWatersUpgraded);

            // Return cleanly to JungleHub in Edit Mode
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                "Phase 5 Environment, Water, Normal Map, Collider & Runestone Polish complete!\n" +
                $"- URP DepthTexture & OpaqueTexture enabled across PC_RPAsset, Mobile_RPAsset, and all scene cameras.\n" +
                $"- Generated seamless temple cobblestone, carved gold stone & runestone albedo + tangent-space normal maps with world-space triplanar stone shader.\n" +
                $"- Route ground/pad materials upgraded with normal maps: {upgradedRouteMats}\n" +
                $"- Route water surfaces upgraded with subdivided grid + seabed depth planes: {routeWatersUpgraded}\n" +
                $"- Missing walkable pad/strip BoxColliders added across routes: {routeCollidersAdded}\n" +
                hubReport;
            Debug.Log(summary);
            return summary;
        }

        // =========================================================================
        // 1. URP DEPTH & OPAQUE TEXTURE ENFORCEMENT
        // =========================================================================

        private static void EnableUrpDepthAndOpaqueTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (rp == null) continue;
                rp.supportsCameraDepthTexture = true;
                rp.supportsCameraOpaqueTexture = true;
                if (rp.name.Contains("PC") && rp.shadowDistance < 120f)
                    rp.shadowDistance = 120f;
                EditorUtility.SetDirty(rp);
            }
        }

        private static void EnableSceneCamerasDepthOpaque()
        {
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                var urp = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urp == null) urp = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urp.requiresDepthOption = CameraOverrideOption.On;
                urp.requiresColorOption = CameraOverrideOption.On;
                urp.renderPostProcessing = true;
                EditorUtility.SetDirty(urp);
            }
        }

        // =========================================================================
        // 2. PROCEDURAL SEAMLESS STONE TEXTURES, NORMAL MAPS & MATERIALS
        // =========================================================================

        private static PolishAssets BuildProceduralAssetsAndMaterials()
        {
            var a = new PolishAssets();

            // Generate 3 distinct 512x512 seamless stylized stone albedo + crisp tangent-space normal pairs
            GenerateCobblestoneTextures(
                TexDir + "/Tex_TempleCobble_Albedo.png",
                TexDir + "/Tex_TempleCobble_Normal.png",
                512,
                baseStone: new Color(0.56f, 0.54f, 0.49f, 1f),
                warmStone: new Color(0.66f, 0.61f, 0.52f, 1f),
                mortarCol: new Color(0.22f, 0.25f, 0.21f, 1f),
                rows: 6, cols: 4, bevelWidth: 0.085f, seed: 101, normalStrength: 5.8f);

            GenerateCobblestoneTextures(
                TexDir + "/Tex_CarvedGoldStone_Albedo.png",
                TexDir + "/Tex_CarvedGoldStone_Normal.png",
                512,
                baseStone: new Color(0.76f, 0.66f, 0.45f, 1f),
                warmStone: new Color(0.86f, 0.74f, 0.48f, 1f),
                mortarCol: new Color(0.32f, 0.25f, 0.14f, 1f),
                rows: 4, cols: 4, bevelWidth: 0.075f, seed: 207, normalStrength: 6.2f, carvedInnerGroove: true);

            GenerateCobblestoneTextures(
                TexDir + "/Tex_Runestone_Albedo.png",
                TexDir + "/Tex_Runestone_Normal.png",
                512,
                baseStone: new Color(0.15f, 0.18f, 0.17f, 1f),
                warmStone: new Color(0.22f, 0.26f, 0.24f, 1f),
                mortarCol: new Color(0.08f, 0.11f, 0.10f, 1f),
                rows: 3, cols: 2, bevelWidth: 0.055f, seed: 313, normalStrength: 5.4f, carvedInnerGroove: true);

            AssetDatabase.Refresh();

            a.CobbleAlbedo = ConfigureTextureImporter(TexDir + "/Tex_TempleCobble_Albedo.png", isNormal: false);
            a.CobbleNormal = ConfigureTextureImporter(TexDir + "/Tex_TempleCobble_Normal.png", isNormal: true);
            a.GoldStoneAlbedo = ConfigureTextureImporter(TexDir + "/Tex_CarvedGoldStone_Albedo.png", isNormal: false);
            a.GoldStoneNormal = ConfigureTextureImporter(TexDir + "/Tex_CarvedGoldStone_Normal.png", isNormal: true);
            a.RunestoneAlbedo = ConfigureTextureImporter(TexDir + "/Tex_Runestone_Albedo.png", isNormal: false);
            a.RunestoneNormal = ConfigureTextureImporter(TexDir + "/Tex_Runestone_Normal.png", isNormal: true);

            // Build subdivided 32x32 water grid mesh (10x10 units like Unity Plane for drop-in scaling)
            a.WaterGridMesh = CreateOrUpdateWaterGridMesh(32, 10f);

            // World-space triplanar stone shader -> zero UV stretching & crisp normal relief!
            Shader stoneSh = Shader.Find("JungleMomentum/StylizedTempleStoneURP");
            if (stoneSh == null)
                throw new InvalidOperationException("Missing shader 'JungleMomentum/StylizedTempleStoneURP'. Recompile first.");

            a.HubStoneMat = CreateOrUpdateStoneMaterial(
                HubMatsDir + "/Mat_HubStone.mat", stoneSh,
                a.CobbleAlbedo, a.CobbleNormal,
                baseTint: new Color(0.95f, 0.93f, 0.88f, 1f),
                shadowTint: new Color(0.46f, 0.54f, 0.66f, 1f),
                bumpScale: 1.50f, tileScale: 2.8f, smoothness: 0.24f,
                mossCol: new Color(0.24f, 0.48f, 0.26f, 1f), mossStrength: 0.16f, rimStrength: 0.08f);

            a.HubWallMat = CreateOrUpdateStoneMaterial(
                HubMatsDir + "/Mat_HubTempleWall.mat", stoneSh,
                a.CobbleAlbedo, a.CobbleNormal,
                baseTint: new Color(0.76f, 0.77f, 0.72f, 1f),
                shadowTint: new Color(0.40f, 0.48f, 0.60f, 1f),
                bumpScale: 1.45f, tileScale: 2.6f, smoothness: 0.20f,
                mossCol: new Color(0.22f, 0.46f, 0.24f, 1f), mossStrength: 0.22f, rimStrength: 0.06f);

            a.HubGoldMat = CreateOrUpdateStoneMaterial(
                HubMatsDir + "/Mat_HubGold.mat", stoneSh,
                a.GoldStoneAlbedo, a.GoldStoneNormal,
                baseTint: new Color(1.00f, 0.94f, 0.78f, 1f),
                shadowTint: new Color(0.58f, 0.48f, 0.36f, 1f),
                bumpScale: 1.40f, tileScale: 2.4f, smoothness: 0.32f,
                mossCol: new Color(0.36f, 0.50f, 0.24f, 1f), mossStrength: 0.06f, rimStrength: 0.14f);

            a.RunestoneMat = CreateOrUpdateStoneMaterial(
                EnvMatsDir + "/Mat_RunestoneCarved.mat", stoneSh,
                a.RunestoneAlbedo, a.RunestoneNormal,
                baseTint: new Color(0.88f, 0.94f, 0.90f, 1f),
                shadowTint: new Color(0.26f, 0.34f, 0.38f, 1f),
                bumpScale: 1.50f, tileScale: 1.6f, smoothness: 0.22f,
                mossCol: new Color(0.20f, 0.48f, 0.30f, 1f), mossStrength: 0.25f, rimStrength: 0.12f);

            a.PoolBedMat = CreateOrUpdateStoneMaterial(
                EnvMatsDir + "/Mat_PoolBedMossy.mat", stoneSh,
                a.CobbleAlbedo, a.CobbleNormal,
                baseTint: new Color(0.36f, 0.46f, 0.42f, 1f),
                shadowTint: new Color(0.18f, 0.30f, 0.34f, 1f),
                bumpScale: 1.35f, tileScale: 2.2f, smoothness: 0.35f,
                mossCol: new Color(0.14f, 0.42f, 0.30f, 1f), mossStrength: 0.35f, rimStrength: 0.02f);

            // Upgraded Depth + Opaque + Caustics + Shore Foam Water Materials
            a.HubWaterMat = UpdateWaterMaterial(
                EnvMatsDir + "/Mat_Water_HubSanctuary.mat",
                shallow: new Color(0.14f, 0.90f, 0.88f, 0.48f),
                deep: new Color(0.02f, 0.38f, 0.58f, 0.90f),
                foam: new Color(0.95f, 1.00f, 0.99f, 1f),
                caustics: new Color(0.76f, 1.00f, 0.96f, 1f),
                spec: new Color(1.00f, 0.97f, 0.82f, 1f),
                depthMax: 0.55f, foamDist: 0.14f, foamCutoff: 0.62f,
                refract: 0.026f, waveScale: 0.72f, waveSpeed: 0.58f, waveAmp: 0.016f,
                causticsScale: 1.55f, causticsStr: 0.72f, normalStr: 0.52f, glow: 0.06f);

            a.SolanaWaterMat = UpdateWaterMaterial(
                EnvMatsDir + "/Mat_Water_SolanaCascade.mat",
                shallow: new Color(0.14f, 0.88f, 0.86f, 0.62f),
                deep: new Color(0.02f, 0.34f, 0.54f, 0.95f),
                foam: new Color(0.94f, 1.00f, 0.99f, 1f),
                caustics: new Color(0.74f, 1.00f, 0.94f, 1f),
                spec: new Color(1.00f, 0.95f, 0.78f, 1f),
                depthMax: 4.5f, foamDist: 1.15f, foamCutoff: 0.46f,
                refract: 0.028f, waveScale: 0.22f, waveSpeed: 0.65f, waveAmp: 0.10f,
                causticsScale: 0.55f, causticsStr: 0.45f, normalStr: 0.55f, glow: 0.12f);

            a.KoraWaterMat = UpdateWaterMaterial(
                EnvMatsDir + "/Mat_Water_KoraCanopy.mat",
                shallow: new Color(0.10f, 0.88f, 0.76f, 0.65f),
                deep: new Color(0.02f, 0.32f, 0.48f, 0.95f),
                foam: new Color(0.90f, 1.00f, 0.96f, 1f),
                caustics: new Color(0.66f, 1.00f, 0.90f, 1f),
                spec: new Color(0.94f, 1.00f, 0.92f, 1f),
                depthMax: 5.5f, foamDist: 1.35f, foamCutoff: 0.46f,
                refract: 0.026f, waveScale: 0.18f, waveSpeed: 0.58f, waveAmp: 0.12f,
                causticsScale: 0.48f, causticsStr: 0.42f, normalStr: 0.52f, glow: 0.12f);

            a.VexaWaterMat = UpdateWaterMaterial(
                EnvMatsDir + "/Mat_Water_VexaAbyss.mat",
                shallow: new Color(0.10f, 0.78f, 0.88f, 0.68f),
                deep: new Color(0.04f, 0.14f, 0.34f, 0.96f),
                foam: new Color(0.84f, 0.96f, 1.00f, 1f),
                caustics: new Color(0.64f, 0.92f, 1.00f, 1f),
                spec: new Color(1.00f, 0.70f, 0.88f, 1f),
                depthMax: 6.0f, foamDist: 1.45f, foamCutoff: 0.45f,
                refract: 0.028f, waveScale: 0.20f, waveSpeed: 0.52f, waveAmp: 0.11f,
                causticsScale: 0.50f, causticsStr: 0.46f, normalStr: 0.56f, glow: 0.22f);

            // Engraved Runestone TMP SDF material (carved dark outline + soft golden glow)
            a.EngravedRuneTmpMat = CreateEngravedRuneTmpMaterial();

            // Load modular ruins & tropical flora prefabs
            a.DoorArch = LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/Door.prefab");
            a.StoneWalls = new[] {
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall1.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall2.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall5.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall6.prefab")
            };
            a.Stones = new[] {
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone1.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone2.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone3.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone5.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone6.prefab")
            };
            a.LongStones = new[] {
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone1.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone2.prefab")
            };
            a.Trees = new[] {
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree1.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree2.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree4.prefab")
            };
            a.Bushes = new[] {
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushHigh.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushMid.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushLow.prefab")
            };
            a.Flowers = new[] {
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower3Patch.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower4Patch.prefab"),
                LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Foliage1Patch.prefab")
            };
            a.WindPetals = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Flower_Petals_01_Colored.prefab");
            a.WindLeaves = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Tree_Leaves_01_Colored.prefab");
            a.WindFlowSlow = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_01.prefab");

            return a;
        }

        private static int UpgradeRouteGroundMaterials(PolishAssets a)
        {
            int count = 0;
            Shader stoneSh = Shader.Find("JungleMomentum/StylizedTempleStoneURP");
            string[] dirs = { RootDir + "/Art/Materials/Temple", RootDir + "/Art/Materials/Phase4" };

            foreach (string dir in dirs)
            {
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null || m.shader == null) continue;
                    string shName = m.shader.name;
                    if (!shName.Contains("Universal Render Pipeline/Lit") && !shName.Contains("StylizedTempleStoneURP"))
                        continue;

                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("shockwave") || n.Contains("pole") || n.Contains("gate") || n.Contains("finish"))
                        continue;

                    // Convert non-emissive stone decks, walls, chutes & monoliths to world-space triplanar stonework!
                    bool isPad = n.Contains("pad");
                    bool isChute = n.Contains("chute") || n.Contains("slide") || n.Contains("ramp");
                    bool isStoneSurface = n.Contains("stone") || n.Contains("slate") || n.Contains("obsidian") ||
                                          n.Contains("wall") || n.Contains("pillar") || n.Contains("lintel") ||
                                          n.Contains("monolith") || n.Contains("deck") || isChute;

                    if (isPad)
                    {
                        // Keep emissive launch pads glowing brightly while adding carved temple stone normal relief
                        if (m.HasProperty("_BumpMap"))
                        {
                            m.SetTexture("_BumpMap", a.GoldStoneNormal);
                            m.SetTextureScale("_BumpMap", new Vector2(1.5f, 1.5f));
                            m.SetFloat("_BumpScale", 0.95f);
                            m.EnableKeyword("_NORMALMAP");
                            EditorUtility.SetDirty(m);
                            count++;
                        }
                    }
                    else if (isStoneSurface && stoneSh != null)
                    {
                        Color origCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : new Color(0.8f, 0.8f, 0.78f, 1f);
                        bool isDarkObsidian = n.Contains("obsidian") || n.Contains("abyss");
                        Texture2D alb = isChute ? a.GoldStoneAlbedo : (isDarkObsidian ? a.RunestoneAlbedo : a.CobbleAlbedo);
                        Texture2D norm = isChute ? a.GoldStoneNormal : (isDarkObsidian ? a.RunestoneNormal : a.CobbleNormal);

                        m.shader = stoneSh;
                        m.SetTexture("_BaseMap", alb);
                        m.SetTexture("_BumpMap", norm);
                        m.SetColor("_BaseColor", Color.Lerp(origCol, Color.white, 0.25f));
                        m.SetColor("_ShadowTint", isDarkObsidian ? new Color(0.32f, 0.36f, 0.56f, 1f) : new Color(0.45f, 0.54f, 0.66f, 1f));
                        m.SetFloat("_BumpScale", isChute ? 1.15f : 1.38f);
                        m.SetFloat("_TileScale", isChute ? 3.0f : 3.2f);
                        m.SetFloat("_Smoothness", isChute ? 0.42f : 0.24f);
                        m.SetColor("_TopMossColor", new Color(0.22f, 0.50f, 0.28f, 1f));
                        m.SetFloat("_TopMossStrength", isChute ? 0.04f : 0.14f);
                        m.SetFloat("_RimStrength", 0.10f);
                        EditorUtility.SetDirty(m);
                        count++;
                    }
                }
            }
            return count;
        }

        // =========================================================================
        // 3. JUNGLE HUB COMPLETE SCALE, PORTALS, WATER BASINS, COLLIDERS & RUNESTONES
        // =========================================================================

        private struct PortalSpec
        {
            public string PortalObjName;
            public string NpcObjName;
            public string DaisObjName; // optional top-level dais (SolanaStandDais)
            public string CharTitle;
            public string RouteName;
            public string ArchetypeTag;
            public Color AccentColor;
            public string AccentHex;
        }

        private static string PolishJungleHubScene(PolishAssets a)
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            EnableSceneCamerasDepthOpaque();

            GameObject hubRoot = GameObject.Find("JungleHubSanctuary");
            if (hubRoot == null)
                throw new InvalidOperationException("Could not find 'JungleHubSanctuary' in JungleHub.unity.");

            // Clean old environment dressing root to rebuild cleanly & idempotently
            GameObject oldDress = GameObject.Find(DressingRootName);
            if (oldDress != null) UnityEngine.Object.DestroyImmediate(oldDress);
            var dressRoot = new GameObject(DressingRootName);
            Transform dressT = dressRoot.transform;

            // --- A. Normalize Courtyard Floor, Perimeter Walls, Runway & Hide Giant 14m Greybox Columns & Clipping Moss ---
            NormalizeHubCourtyardShell(hubRoot.transform, dressT, a);

            // --- B. Rebuild All 4 Portals: Remove Greybox Beams, Scale Door Arches (~3.47m opening), Add Runestone Steles & Dais Colliders ---
            var portalSpecs = new[]
            {
                new PortalSpec
                {
                    PortalObjName = "SolanaRoutePortal",
                    NpcObjName = "NPC_SOLANA",
                    DaisObjName = "SolanaStandDais",
                    CharTitle = "SOLANA",
                    RouteName = "CASCADING TEMPLE CHUTES",
                    ArchetypeTag = "SLIDE & BOUNCE  ·  PRESS [E]",
                    AccentColor = Hex("#FFD046"),
                    AccentHex = "#FFD55A"
                },
                new PortalSpec
                {
                    PortalObjName = "KoraRoutePortal",
                    NpcObjName = "NPC_KORA",
                    DaisObjName = null,
                    CharTitle = "KORA",
                    RouteName = "EMERALD CANOPY RUN",
                    ArchetypeTag = "DRIFT SPRINTER  ·  PRESS [E]",
                    AccentColor = Hex("#2CE8F5"),
                    AccentHex = "#4FF0FF"
                },
                new PortalSpec
                {
                    PortalObjName = "VexaRoutePortal",
                    NpcObjName = "NPC_VEXA",
                    DaisObjName = null,
                    CharTitle = "VEXA",
                    RouteName = "SUNKEN MONOLITH ABYSS",
                    ArchetypeTag = "BALANCED JUGGERNAUT  ·  PRESS [E]",
                    AccentColor = Hex("#FF4D94"),
                    AccentHex = "#FF66A8"
                },
                new PortalSpec
                {
                    PortalObjName = "LumiRoutePortal",
                    NpcObjName = "NPC_LUMI",
                    DaisObjName = null,
                    CharTitle = "LUMI",
                    RouteName = "SPIRE VINE ASCENT",
                    ArchetypeTag = "MINIMAL ACROBAT  ·  PRESS [E]",
                    AccentColor = Hex("#C6FF33"),
                    AccentHex = "#D6FF4F"
                }
            };

            var extraArenaBoxes = new List<ArenaBox>();
            int portalsRebuilt = 0;
            foreach (PortalSpec spec in portalSpecs)
            {
                if (RebuildHubPortal(hubRoot.transform, dressT, spec, a, extraArenaBoxes))
                    portalsRebuilt++;
            }

            // --- C. Restyle Romance Board into a Grand Carved Sanctuary Runestone Monument ---
            RebuildRomanceRunestoneMonument(hubRoot.transform, dressT, a, extraArenaBoxes);

            // --- D. Build 2 Sculpted, Rimmed & Recessed Sanctuary Water Basins (Zero Ground/Bush Clipping!) ---
            // Outer deep moat surrounding the sanctuary temple walls
            PlaceSubdividedWater("HubWater_OuterMoat", dressT, new Vector3(0f, -1.35f, 0f), new Vector3(170f, 1f, 170f), a.HubWaterMat, a.WaterGridMesh);
            PlaceDarkSeabed("HubWater_OuterMoatBed", dressT, new Vector3(0f, -2.55f, 0f), new Vector3(180f, 0.2f, 180f), a.PoolBedMat);

            // Basin 1: East Courtyard Reflecting Basin (clean open plaza south of WarmupDeck)
            BuildRimmedWaterBasin("SanctuaryBasin_East", dressT, new Vector3(10.0f, 0f, -16.2f), 7.6f, 5.4f, a, extraArenaBoxes);

            // Basin 2: West Courtyard Reflecting Basin (cleanly south of Lumi's portal at z=-8.5 -> zero overlap!)
            BuildRimmedWaterBasin("SanctuaryBasin_West", dressT, new Vector3(-13.8f, 0f, -18.2f), 6.8f, 4.8f, a, extraArenaBoxes);

            // --- E. Add Perimeter Sculpted Ruins, Tropical Trees & Wind VFX ---
            DressHubPerimeter(dressT, a);

            // --- F. Sync ArenaGeometryProvider Boxes (Courtyard + Walls + Warmup + All 4 Daises + Steps + Monument + Pool Curbs) ---
            SyncHubArenaGeometry(hubRoot, extraArenaBoxes);

            // --- G. Harmonize Hub HUD & Romance Board Overlay to Temple-Gold & Obsidian Stone ---
            RestyleSceneHudToTempleTheme();

            // Guarantee ZERO AudioSources
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(aud);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            return $"- JungleHub rebuilt: {portalsRebuilt}/4 portals rescaled (~3.47m stone arches + carved Runestone Steles), Romance Board upgraded to Sanctuary Runestone Monument, 2 rimmed water basins built, {extraArenaBoxes.Count} synced ground/dais/curb colliders + ArenaBoxes added.";
        }

        private static void NormalizeHubCourtyardShell(Transform hubRoot, Transform dressT, PolishAssets a)
        {
            // Assign triplanar cobblestone & temple stone materials cleanly
            Transform floor = hubRoot.Find("HubCourtyardFloor");
            if (floor != null)
            {
                SetRendererMaterial(floor, a.HubStoneMat);
                EnsureCollider(floor.gameObject);
            }

            // Lower perimeter walls from 4.5 m to natural 3.2 m temple parapet height
            string[] wallNames = { "WallNorth", "WallSouth", "WallWest", "WallEast" };
            foreach (string wn in wallNames)
            {
                Transform w = hubRoot.Find(wn);
                if (w == null) continue;
                Vector3 p = w.localPosition;
                // Keep bottom at y = 0: original ProBuilder mesh is 4.5m tall centered at y=2.25 -> scaleY = 3.2/4.5 = 0.711
                w.localScale = new Vector3(1f, 3.2f / 4.5f, 1f);
                w.localPosition = new Vector3(p.x, 1.60f, p.z);
                SetRendererMaterial(w, a.HubWallMat);
                EnsureCollider(w.gameObject);
                EditorUtility.SetDirty(w);
            }

            // Central Runway Inlay & Warmup Deck/Ramps -> carved gold/stone with crisp normal maps
            Transform runway = hubRoot.Find("CentralRunwayInlay");
            if (runway != null)
            {
                SetRendererMaterial(runway, a.HubGoldMat);
                Vector3 rp = runway.localPosition;
                runway.localPosition = new Vector3(rp.x, 0.015f, rp.z);
                EditorUtility.SetDirty(runway);
            }

            Transform warmupDeck = hubRoot.Find("WarmupDeck");
            if (warmupDeck != null) { SetRendererMaterial(warmupDeck, a.HubWallMat); EnsureCollider(warmupDeck.gameObject); }
            Transform rampS = hubRoot.Find("WarmupRampSouth");
            if (rampS != null) { SetRendererMaterial(rampS, a.HubGoldMat); EnsureCollider(rampS.gameObject); }
            Transform rampN = hubRoot.Find("WarmupRampNorth");
            if (rampN != null) { SetRendererMaterial(rampN, a.HubGoldMat); EnsureCollider(rampN.gameObject); }

            // Hide legacy MossStripWest / MossStripEast that clipped with pools & Lumi's portal
            foreach (string ms in new[] { "MossStripWest", "MossStripEast" })
            {
                Transform m = hubRoot.Find(ms);
                if (m != null) { m.gameObject.SetActive(false); EditorUtility.SetDirty(m.gameObject); }
            }

            // Hide giant 14m greybox SanctuaryColumn_0..5 towers & old canopy cubes (replaced with human-scale ruins + trees)
            for (int i = 0; i < 6; i++)
            {
                Transform col = hubRoot.Find($"SanctuaryColumn_{i}");
                if (col != null) { col.gameObject.SetActive(false); EditorUtility.SetDirty(col.gameObject); }
                Transform can = hubRoot.Find($"SanctuaryCanopy_{i}");
                if (can != null) { can.gameObject.SetActive(false); EditorUtility.SetDirty(can.gameObject); }
            }
        }

        private static bool RebuildHubPortal(
            Transform hubRoot,
            Transform dressT,
            PortalSpec spec,
            PolishAssets a,
            List<ArenaBox> arenaBoxes)
        {
            Transform portal = hubRoot.Find(spec.PortalObjName);
            if (portal == null) return false;

            // 1. Remove ALL leftover boxy greybox portal beams, pillars, flat neon floor slab & old floating title
            string[] legacyParts = { "PortalPillarL", "PortalPillarR", "PortalTopBeam", "PortalFloorGlow", "PortalTitle", "RunestoneStele", "PortalRuneAccent", "PortalFrontStep" };
            foreach (string partName in legacyParts)
            {
                Transform child = portal.Find(partName);
                if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            // 2. Normalize dais height to human-scale 0.26 m & add aligned BoxCollider + ArenaBox!
            const float daisHeight = 0.26f;
            Transform dais = !string.IsNullOrEmpty(spec.DaisObjName) ? hubRoot.Find(spec.DaisObjName) : portal.Find("DaisBase");
            Vector3 portalPos = portal.position;
            Quaternion portalRot = portal.rotation;
            Vector3 portalFwd = portalRot * Vector3.forward;
            Vector3 portalRight = portalRot * Vector3.right;

            if (dais != null)
            {
                SetRendererMaterial(dais, a.HubGoldMat);
                // Measure current renderer bounds height to scale cleanly to 0.26 m sitting on y=0
                MeshRenderer dmr = dais.GetComponent<MeshRenderer>();
                if (dmr != null && dmr.bounds.size.y > 0.01f)
                {
                    float curH = dmr.bounds.size.y;
                    Vector3 ls = dais.localScale;
                    float scaleRatio = daisHeight / curH;
                    dais.localScale = new Vector3(ls.x, ls.y * scaleRatio, ls.z);
                    Vector3 wp = dais.position;
                    dais.position = new Vector3(wp.x, daisHeight * 0.5f, wp.z);
                }

                // Ensure active collider on the dais!
                Collider existingCol = dais.GetComponent<Collider>();
                if (existingCol == null)
                    dais.gameObject.AddComponent<BoxCollider>();
                else
                    existingCol.enabled = true;

                // Sync Physics & add ArenaBox matching exact world bounds of the dais
                UnityEngine.Physics.SyncTransforms();
                MeshRenderer updatedMr = dais.GetComponent<MeshRenderer>();
                if (updatedMr != null)
                {
                    Bounds b = updatedMr.bounds;
                    arenaBoxes.Add(MakeBox(b.min.x, 0f, b.min.z, b.max.x, daisHeight, b.max.z));
                }
                EditorUtility.SetDirty(dais);
            }

            // Keep portal anchor cleanly on top of the dais (preserves JungleHubController proximity trigger!)
            portal.position = new Vector3(portalPos.x, daisHeight, portalPos.z);
            Vector3 baseOnDais = portal.position;

            // Keep any Stand NPC seated flush on top of the 0.26 m dais
            if (!string.IsNullOrEmpty(spec.NpcObjName))
            {
                Transform npc = portal.Find(spec.NpcObjName);
                if (npc != null)
                {
                    Vector3 np = npc.position;
                    npc.position = new Vector3(np.x, daisHeight, np.z);
                    EditorUtility.SetDirty(npc);
                }
            }

            // 3. Place a natural 0.13 m carved stone front step flush against the dais front edge (with BoxCollider + ArenaBox!)
            float daisHalfDepth = 3.25f;
            if (dais != null)
            {
                MeshRenderer dmr2 = dais.GetComponent<MeshRenderer>();
                if (dmr2 != null)
                {
                    // Project dais extents onto portal forward axis for flush step placement on rotated portals too
                    Vector3 ext = dmr2.bounds.extents;
                    float projFwd = Mathf.Abs(portalFwd.x) * ext.x + Mathf.Abs(portalFwd.z) * ext.z;
                    daisHalfDepth = Mathf.Clamp(projFwd * 0.88f, 2.8f, 4.1f);
                }
            }
            Vector3 stepCenter = baseOnDais - portalFwd * (daisHalfDepth + 0.42f) + new Vector3(0f, -daisHeight + 0.065f, 0f);
            GameObject stepGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stepGo.name = "PortalFrontStep";
            stepGo.transform.SetParent(portal, true);
            stepGo.transform.position = stepCenter;
            stepGo.transform.rotation = portalRot;
            stepGo.transform.localScale = new Vector3(3.8f, 0.13f, 0.95f);
            stepGo.GetComponent<Renderer>().sharedMaterial = a.HubStoneMat;
            UnityEngine.Physics.SyncTransforms();
            Bounds sb = stepGo.GetComponent<Renderer>().bounds;
            arenaBoxes.Add(MakeBox(sb.min.x, 0f, sb.min.z, sb.max.x, 0.13f, sb.max.z));

            // 4. Sculpted Ruins Door Arch normalized to human character scale (~1.7 m characters -> ~3.47 m archway opening!)
            // Native Door.prefab AP4_A3_Door1 opening height = 5.11 m -> 5.11 * 0.68 = 3.47 m!
            Vector3 archPos = baseOnDais + portalFwd * 0.55f + new Vector3(0f, -0.02f, 0f);
            PlaceDecor(a.DoorArch, dressT, archPos, portalRot * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.72f, 0.68f, 0.72f));

            // 5. Subtle glowing carved rune energy threshold tucked strictly INSIDE the vertical stone jambs (never poking above curve!)
            Material runeGlowMat = CreateRuneGlowMaterial($"Mat_RuneGlow_{spec.CharTitle}", spec.AccentColor, 1.85f);
            var accentRoot = new GameObject("PortalRuneAccent");
            accentRoot.transform.SetParent(portal, false);
            accentRoot.transform.position = baseOnDais + portalFwd * 0.28f;
            accentRoot.transform.rotation = portalRot;

            // Delicate glowing rune sill inlaid flush on the dais threshold
            CreateNoColBox("RuneThresholdSill", accentRoot.transform, new Vector3(0f, 0.015f, 0f), new Vector3(2.38f, 0.03f, 0.16f), runeGlowMat);
            // Slender engraved vertical rune inlay strips stopping cleanly below the arch spring-line (height 1.72 m)
            CreateNoColBox("RuneJambStripL", accentRoot.transform, new Vector3(-1.19f, 0.90f, 0f), new Vector3(0.055f, 1.72f, 0.055f), runeGlowMat);
            CreateNoColBox("RuneJambStripR", accentRoot.transform, new Vector3(1.19f, 0.90f, 0f), new Vector3(0.055f, 1.72f, 0.055f), runeGlowMat);
            // Small glowing keystone diamond tucked cleanly into the upper arch keystone
            GameObject keystone = CreateNoColBox("RuneKeystoneGem", accentRoot.transform, new Vector3(0f, 3.22f, -0.06f), new Vector3(0.22f, 0.22f, 0.08f), runeGlowMat);
            keystone.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // 6. Dedicated Weathered Runestone Stele cleanly beside the right front entrance of the arch (never overlapping arch!)
            Vector3 stelePos = baseOnDais + portalRight * 3.10f - portalFwd * 1.35f;
            // Face gently toward the courtyard center / approaching player
            Vector3 toCenter = (new Vector3(0f, stelePos.y, 0f) - stelePos);
            toCenter.y = 0f;
            Quaternion steleRot = toCenter.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(-toCenter.normalized, Vector3.up) // TMP front faces -Z -> -toCenter points TMP toward center!
                : portalRot;
            BuildPortalRunestoneStele(portal, dressT, stelePos, steleRot, spec, a, runeGlowMat, arenaBoxes);

            // 7. Human-scaled flanking temple bushes (~0.95m tall) & flower patches + warm focal light
            PlaceDecor(a.Bushes[1], dressT, baseOnDais + portalRight * 4.55f + portalFwd * 0.4f + new Vector3(0f, -daisHeight, 0f), portalRot, Vector3.one * 0.72f);
            PlaceDecor(a.Bushes[2], dressT, baseOnDais - portalRight * 3.65f + portalFwd * 0.2f + new Vector3(0f, -daisHeight, 0f), portalRot * Quaternion.Euler(0f, 40f, 0f), Vector3.one * 0.76f);
            PlaceDecor(a.Flowers[0], dressT, baseOnDais - portalRight * 2.85f - portalFwd * 1.85f + new Vector3(0f, -daisHeight, 0f), portalRot, Vector3.one * 1.15f);

            CreateAccentLight(dressT, $"FocalLight_{spec.PortalObjName}", baseOnDais - portalFwd * 2.4f + Vector3.up * 3.1f, Hex("#FFF2D2"), 4.6f, 10.5f);
            EditorUtility.SetDirty(portal);
            return true;
        }

        private static void BuildPortalRunestoneStele(
            Transform portalParent,
            Transform dressT,
            Vector3 basePos,
            Quaternion rot,
            PortalSpec spec,
            PolishAssets a,
            Material runeGlowMat,
            List<ArenaBox> arenaBoxes)
        {
            var steleRoot = new GameObject("RunestoneStele");
            steleRoot.transform.SetParent(portalParent, true);
            steleRoot.transform.position = basePos;
            steleRoot.transform.rotation = rot;

            // Stepped mossy temple plinth
            GameObject plinth = CreateCollidingBox("StelePlinth", steleRoot.transform, new Vector3(0f, 0.14f, 0f), new Vector3(2.08f, 0.28f, 0.72f), a.HubStoneMat);
            UnityEngine.Physics.SyncTransforms();
            Bounds pb = plinth.GetComponent<Renderer>().bounds;
            arenaBoxes.Add(MakeBox(pb.min.x, 0f, pb.min.z, pb.max.x, pb.max.y, pb.max.z));

            // Main sculpted dark obsidian-jade monolith slab (generous clean framing for 3-word route titles!)
            CreateCollidingBox("SteleMonolithSlab", steleRoot.transform, new Vector3(0f, 1.30f, 0f), new Vector3(1.86f, 2.08f, 0.34f), a.RunestoneMat);

            // Carved stone side ribs & stepped temple capstone
            CreateNoColBox("SteleSideTrimL", steleRoot.transform, new Vector3(-0.96f, 1.30f, 0.02f), new Vector3(0.14f, 2.00f, 0.40f), a.HubWallMat);
            CreateNoColBox("SteleSideTrimR", steleRoot.transform, new Vector3(0.96f, 1.30f, 0.02f), new Vector3(0.14f, 2.00f, 0.40f), a.HubWallMat);
            CreateNoColBox("SteleCapstone", steleRoot.transform, new Vector3(0f, 2.40f, 0f), new Vector3(2.06f, 0.18f, 0.48f), a.HubWallMat);
            CreateNoColBox("SteleCrownStone", steleRoot.transform, new Vector3(0f, 2.54f, 0f), new Vector3(1.36f, 0.12f, 0.38f), a.HubGoldMat);

            // Delicate glowing carved rune border accents (with clean margin above & below text!)
            CreateNoColBox("SteleRuneBarTop", steleRoot.transform, new Vector3(0f, 2.18f, -0.175f), new Vector3(1.56f, 0.045f, 0.02f), runeGlowMat);
            CreateNoColBox("SteleRuneBarBottom", steleRoot.transform, new Vector3(0f, 0.42f, -0.175f), new Vector3(1.56f, 0.045f, 0.02f), runeGlowMat);

            // Engraved glowing Runestone TextMeshPro on the front (-Z) face of the slab
            var tmpGo = new GameObject("SteleInscription");
            tmpGo.transform.SetParent(steleRoot.transform, false);
            tmpGo.transform.localPosition = new Vector3(0f, 1.30f, -0.185f);
            tmpGo.transform.localRotation = Quaternion.identity;

            var tmp = tmpGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(1.68f, 1.56f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.fontSize = 1.62f;
            tmp.characterSpacing = 4.5f;
            tmp.lineSpacing = 8f;
            tmp.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
            if (a.EngravedRuneTmpMat != null)
                tmp.fontSharedMaterial = a.EngravedRuneTmpMat;
            tmp.text =
                $"<size=68%><color=#C9B37E>✦ SHRINE GATE ✦</color></size>\n" +
                $"<size=122%><color={spec.AccentHex}>{spec.CharTitle}</color></size>\n" +
                $"<size=52%><color=#8C7644>──────────</color></size>\n" +
                $"<size=78%><color=#F5ECD6>{spec.RouteName}</color></size>\n" +
                $"<size=56%><color=#B8D4BE>{spec.ArchetypeTag}</color></size>";

            // Sculpted moss/flower accent tucked right beside the stele plinth
            PlaceDecor(a.Flowers[2], dressT, steleRoot.transform.TransformPoint(new Vector3(0.75f, 0f, -0.35f)), rot, Vector3.one * 0.85f);
            PlaceDecor(a.Stones[2], dressT, steleRoot.transform.TransformPoint(new Vector3(-0.92f, 0.10f, 0.12f)), rot * Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.55f);
        }

        private static void RebuildRomanceRunestoneMonument(Transform hubRoot, Transform dressT, PolishAssets a, List<ArenaBox> arenaBoxes)
        {
            Transform kiosk = hubRoot.Find("RomanceBoardKiosk");
            if (kiosk == null) return;

            // Preserve RomanceBoardWorldReadout TextMeshPro reference (wired to JungleHubController!)
            Transform readoutTf = kiosk.Find("RomanceBoardWorldReadout");
            TextMeshPro worldTmp = readoutTf != null ? readoutTf.GetComponent<TextMeshPro>() : null;

            // Destroy flat black rectangle / yellow bar primitives and any prior monument children
            var toRemove = new List<GameObject>();
            for (int i = 0; i < kiosk.childCount; i++)
            {
                Transform c = kiosk.GetChild(i);
                if (c != readoutTf) toRemove.Add(c.gameObject);
            }
            foreach (GameObject go in toRemove)
                UnityEngine.Object.DestroyImmediate(go);

            // Base orientation of RomanceBoardKiosk (keep position/rotation intact so JungleHubController anchor matches!)
            Material goldRuneGlow = CreateRuneGlowMaterial("Mat_RuneGlow_SanctuaryGold", Hex("#F4C95D"), 1.65f);

            // 1. Tiered carved temple stepped plinth (with BoxCollider + ArenaBox!)
            GameObject basePlinth = CreateCollidingBox("MonumentPlinthLower", kiosk, new Vector3(0f, 0.16f, 0f), new Vector3(5.2f, 0.32f, 1.55f), a.HubStoneMat);
            CreateCollidingBox("MonumentPlinthUpper", kiosk, new Vector3(0f, 0.42f, 0f), new Vector3(4.5f, 0.22f, 1.15f), a.HubGoldMat);
            UnityEngine.Physics.SyncTransforms();
            Bounds pb = basePlinth.GetComponent<Renderer>().bounds;
            arenaBoxes.Add(MakeBox(pb.min.x, 0f, pb.min.z, pb.max.x, 0.53f, pb.max.z));

            // 2. Grand carved obsidian-jade Runestone Monolith Slab
            CreateCollidingBox("MonumentRunestoneSlab", kiosk, new Vector3(0f, 2.02f, 0f), new Vector3(3.85f, 2.98f, 0.46f), a.RunestoneMat);

            // 3. Flanked sculpted temple pillars (AP4_A3_LongStone1 stood upright!) & stepped carved temple pediment capstone
            PlaceDecor(a.LongStones[0], dressT, kiosk.TransformPoint(new Vector3(-2.12f, 1.98f, 0f)), kiosk.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.95f, 0.95f, 1.02f));
            PlaceDecor(a.LongStones[1], dressT, kiosk.TransformPoint(new Vector3(2.12f, 1.98f, 0f)), kiosk.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.95f, 0.95f, 1.02f));

            CreateNoColBox("MonumentLintelLower", kiosk, new Vector3(0f, 3.60f, 0f), new Vector3(4.75f, 0.26f, 0.74f), a.HubWallMat);
            CreateNoColBox("MonumentLintelCrown", kiosk, new Vector3(0f, 3.84f, 0f), new Vector3(3.55f, 0.22f, 0.58f), a.HubGoldMat);
            CreateNoColBox("MonumentApexKeystone", kiosk, new Vector3(0f, 4.08f, 0f), new Vector3(0.95f, 0.26f, 0.48f), a.RunestoneMat);

            // Subtle glowing carved gold rune accent lines (framing top & bottom of inscription tablet — NOT giant yellow bars!)
            CreateNoColBox("MonumentRuneLineTop", kiosk, new Vector3(0f, 3.32f, -0.24f), new Vector3(3.35f, 0.055f, 0.025f), goldRuneGlow);
            CreateNoColBox("MonumentRuneLineBottom", kiosk, new Vector3(0f, 0.74f, -0.24f), new Vector3(3.35f, 0.055f, 0.025f), goldRuneGlow);
            GameObject topDiamond = CreateNoColBox("MonumentApexGem", kiosk, new Vector3(0f, 4.08f, -0.25f), new Vector3(0.22f, 0.22f, 0.06f), goldRuneGlow);
            topDiamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // 4. Mossy stones, temple bushes (~0.9m) & flowering ferns framing the monument base naturally
            PlaceDecor(a.Stones[0], dressT, kiosk.TransformPoint(new Vector3(-2.65f, 0.22f, -0.25f)), kiosk.rotation * Quaternion.Euler(0f, 30f, 0f), Vector3.one * 0.85f);
            PlaceDecor(a.Stones[1], dressT, kiosk.TransformPoint(new Vector3(2.65f, 0.20f, -0.18f)), kiosk.rotation * Quaternion.Euler(0f, -40f, 0f), Vector3.one * 0.80f);
            PlaceDecor(a.Bushes[2], dressT, kiosk.TransformPoint(new Vector3(-3.05f, 0f, 0.75f)), kiosk.rotation * Quaternion.Euler(0f, 20f, 0f), Vector3.one * 0.72f);
            PlaceDecor(a.Bushes[1], dressT, kiosk.TransformPoint(new Vector3(3.05f, 0f, 0.85f)), kiosk.rotation * Quaternion.Euler(0f, -35f, 0f), Vector3.one * 0.65f);
            PlaceDecor(a.Flowers[0], dressT, kiosk.TransformPoint(new Vector3(-1.85f, 0.30f, -0.68f)), kiosk.rotation, Vector3.one * 0.95f);
            PlaceDecor(a.Flowers[1], dressT, kiosk.TransformPoint(new Vector3(1.90f, 0.30f, -0.66f)), kiosk.rotation, Vector3.one * 0.95f);
            // Draped moss foliage resting gracefully along the monument stone capstone
            PlaceDecor(a.Flowers[2], dressT, kiosk.TransformPoint(new Vector3(-1.55f, 3.72f, -0.18f)), kiosk.rotation * Quaternion.Euler(12f, 15f, 0f), Vector3.one * 0.95f);
            PlaceDecor(a.Flowers[2], dressT, kiosk.TransformPoint(new Vector3(1.55f, 3.72f, -0.18f)), kiosk.rotation * Quaternion.Euler(12f, -20f, 0f), Vector3.one * 0.90f);

            // 5. Re-mount & restyle RomanceBoardWorldReadout cleanly on the front face (-Z) of the monolith
            if (worldTmp == null)
            {
                var go = new GameObject("RomanceBoardWorldReadout");
                go.transform.SetParent(kiosk, false);
                worldTmp = go.AddComponent<TextMeshPro>();
            }
            worldTmp.transform.localPosition = new Vector3(0f, 2.04f, -0.26f);
            worldTmp.transform.localRotation = Quaternion.identity;
            worldTmp.transform.localScale = Vector3.one;
            worldTmp.rectTransform.sizeDelta = new Vector2(3.72f, 2.45f);
            worldTmp.alignment = TextAlignmentOptions.Center;
            worldTmp.textWrappingMode = TextWrappingModes.Normal;
            worldTmp.fontSize = 2.26f;
            worldTmp.characterSpacing = 2.2f;
            worldTmp.lineSpacing = 11f;
            worldTmp.fontStyle = FontStyles.Bold;
            if (a.EngravedRuneTmpMat != null)
                worldTmp.fontSharedMaterial = a.EngravedRuneTmpMat;

            // Populate formatted carved chronicle text immediately in Edit Mode
            var hubCtrl = UnityEngine.Object.FindAnyObjectByType<JungleHubController>();
            if (hubCtrl != null)
            {
                hubCtrl.RefreshWorldBoardText();
                EditorUtility.SetDirty(hubCtrl);
            }

            // Warm soft accent light angled cleanly onto the carved monolith
            CreateAccentLight(dressT, "FocalLight_RomanceBoard", kiosk.TransformPoint(new Vector3(0f, 3.4f, -2.8f)), Hex("#FFEAC2"), 3.8f, 11f);
            EditorUtility.SetDirty(kiosk);
        }

        private static void BuildRimmedWaterBasin(
            string name,
            Transform dressT,
            Vector3 center,
            float widthX,
            float lengthZ,
            PolishAssets a,
            List<ArenaBox> arenaBoxes)
        {
            var basin = new GameObject(name);
            basin.transform.SetParent(dressT, false);
            basin.transform.position = center;

            float rimH = 0.56f;
            float rimThick = 0.62f;
            float halfW = widthX * 0.5f;
            float halfL = lengthZ * 0.5f;

            // 1. Dark mossy recessed cobblestone basin bed (y = 0.02 -> 0.44m physical water depth!)
            GameObject bed = CreateNoColBox("PoolBed", basin.transform, new Vector3(0f, 0.02f, 0f), new Vector3(widthX + 0.1f, 0.04f, lengthZ + 0.1f), a.PoolBedMat);
            bed.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 2. 4-sided Sculpted Stone Rim Curbs (with real BoxColliders + ArenaBoxes so player can stand cleanly on the stone rim!)
            void AddCurbWall(string wallName, Vector3 localPos, Vector3 size)
            {
                GameObject curb = CreateCollidingBox(wallName, basin.transform, localPos, size, a.HubWallMat);
                UnityEngine.Physics.SyncTransforms();
                Bounds b = curb.GetComponent<Renderer>().bounds;
                arenaBoxes.Add(MakeBox(b.min.x, 0f, b.min.z, b.max.x, rimH, b.max.z));
            }

            AddCurbWall("Curb_North", new Vector3(0f, rimH * 0.5f, halfL + rimThick * 0.5f), new Vector3(widthX + rimThick * 2f, rimH, rimThick));
            AddCurbWall("Curb_South", new Vector3(0f, rimH * 0.5f, -halfL - rimThick * 0.5f), new Vector3(widthX + rimThick * 2f, rimH, rimThick));
            AddCurbWall("Curb_East", new Vector3(halfW + rimThick * 0.5f, rimH * 0.5f, 0f), new Vector3(rimThick, rimH, lengthZ));
            AddCurbWall("Curb_West", new Vector3(-halfW - rimThick * 0.5f, rimH * 0.5f, 0f), new Vector3(rimThick, rimH, lengthZ));

            // Sculpted AP4_A3_LongStone coping stones capping the curb rims + corner boulders
            float copingY = rimH + 0.04f;
            PlaceDecor(a.LongStones[0], basin.transform, center + new Vector3(0f, copingY, halfL + rimThick * 0.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.05f, 0.72f, (widthX + rimThick * 2f) / 3.0f));
            PlaceDecor(a.LongStones[1], basin.transform, center + new Vector3(0f, copingY, -halfL - rimThick * 0.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.05f, 0.72f, (widthX + rimThick * 2f) / 3.0f));
            PlaceDecor(a.LongStones[0], basin.transform, center + new Vector3(halfW + rimThick * 0.5f, copingY, 0f), Quaternion.identity, new Vector3(1.05f, 0.72f, lengthZ / 3.0f));
            PlaceDecor(a.LongStones[1], basin.transform, center + new Vector3(-halfW - rimThick * 0.5f, copingY, 0f), Quaternion.identity, new Vector3(1.05f, 0.72f, lengthZ / 3.0f));

            Vector3[] corners =
            {
                new Vector3(halfW + rimThick * 0.55f, 0.28f, halfL + rimThick * 0.55f),
                new Vector3(-halfW - rimThick * 0.55f, 0.28f, halfL + rimThick * 0.55f),
                new Vector3(halfW + rimThick * 0.55f, 0.28f, -halfL - rimThick * 0.55f),
                new Vector3(-halfW - rimThick * 0.55f, 0.28f, -halfL - rimThick * 0.55f)
            };
            for (int c = 0; c < corners.Length; c++)
                PlaceDecor(a.Stones[c % a.Stones.Length], basin.transform, center + corners[c], Quaternion.Euler(0f, c * 83f, 0f), new Vector3(1.25f, 0.75f, 1.25f));

            // 3. Submerged & half-emerged sculpted river rocks inside the basin (creates real shoreline foam rings & depth variation!)
            PlaceDecor(a.Stones[2], basin.transform, center + new Vector3(-halfW * 0.38f, 0.28f, halfL * 0.22f), Quaternion.Euler(8f, 35f, 0f), new Vector3(1.35f, 0.85f, 1.20f));
            PlaceDecor(a.Stones[3], basin.transform, center + new Vector3(halfW * 0.34f, 0.22f, -halfL * 0.20f), Quaternion.Euler(-5f, 120f, 0f), new Vector3(1.15f, 0.68f, 1.15f));
            PlaceDecor(a.Stones[4], basin.transform, center + new Vector3(0.25f, 0.11f, halfL * 0.35f), Quaternion.Euler(0f, 65f, 0f), new Vector3(1.05f, 0.42f, 0.95f));

            // 4. Subdivided Animated Water Surface seated cleanly inside the stone curb at y = 0.46 m (0.44 m physical depth!)
            PlaceSubdividedWater("WaterSurface", basin.transform, center + new Vector3(0f, 0.46f, 0f), new Vector3(widthX + 0.08f, 1f, lengthZ + 0.08f), a.HubWaterMat, a.WaterGridMesh);

            // 5. Lush temple foliage & flowers framed cleanly OUTSIDE the stone curb (>= 1.2 m clear of water -> ZERO clipping!)
            PlaceDecor(a.Bushes[2], basin.transform, center + new Vector3(halfW + rimThick + 1.15f, 0f, -halfL - 0.55f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.68f);
            PlaceDecor(a.Bushes[1], basin.transform, center + new Vector3(-halfW - rimThick - 1.05f, 0f, halfL + 0.45f), Quaternion.Euler(0f, 115f, 0f), Vector3.one * 0.62f);
            PlaceDecor(a.Flowers[0], basin.transform, center + new Vector3(halfW + rimThick + 0.75f, 0f, halfL * 0.35f), Quaternion.identity, Vector3.one * 1.10f);
            PlaceDecor(a.Flowers[1], basin.transform, center + new Vector3(-halfW - rimThick - 0.75f, 0f, -halfL * 0.35f), Quaternion.identity, Vector3.one * 1.10f);
        }

        private static void DressHubPerimeter(Transform dressT, PolishAssets a)
        {
            // Human-scaled sculpted ruin parapet walls lining the courtyard perimeter (~3.35 m tall, never stretched!)
            float[] edgeCoords = { -20f, -12f, -4f, 4f, 12f, 20f };
            for (int i = 0; i < edgeCoords.Length; i++)
            {
                float c = edgeCoords[i];
                GameObject wall = a.StoneWalls[i % a.StoneWalls.Length];
                Vector3 wallScale = new Vector3(1.15f, 1.08f, 1.25f);
                PlaceDecor(wall, dressT, new Vector3(c, 0.05f, 25.6f), Quaternion.Euler(0f, 90f, 0f), wallScale);
                PlaceDecor(wall, dressT, new Vector3(c, 0.05f, -25.6f), Quaternion.Euler(0f, 90f, 0f), wallScale);
                PlaceDecor(wall, dressT, new Vector3(-25.6f, 0.05f, c), Quaternion.identity, wallScale);
                PlaceDecor(wall, dressT, new Vector3(25.6f, 0.05f, c), Quaternion.identity, wallScale);
            }

            // Lush tropical canopy trees & sculpted boulders framing the sanctuary skyline outside [-26, 26]
            Vector3[] treeSpots = {
                new Vector3(-29f, -0.5f, 27f), new Vector3(-16f, -0.5f, 30f), new Vector3(16f, -0.5f, 30f), new Vector3(29f, -0.5f, 27f),
                new Vector3(-30f, -0.5f, 12f), new Vector3(-30f, -0.5f, -12f), new Vector3(30f, -0.5f, 12f), new Vector3(30f, -0.5f, -12f),
                new Vector3(-28f, -0.5f, -28f), new Vector3(0f, -0.5f, -31f), new Vector3(28f, -0.5f, -28f), new Vector3(0f, -0.5f, 32f)
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                float s = 1.25f + (i % 3) * 0.22f;
                PlaceDecor(a.Trees[i % a.Trees.Length], dressT, treeSpots[i], Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * s);
                PlaceDecor(a.Stones[i % a.Stones.Length], dressT, treeSpots[i] + new Vector3(0f, 0.3f, 0f), Quaternion.Euler(0f, i * 63f, 0f), new Vector3(3.8f, 2.5f, 3.8f));
            }

            // Gentle sunlit Wind VFX petals, leaves & breeze ribbons
            PlaceWindVfx(a.WindPetals, dressT, new Vector3(0f, 4.2f, 4f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 1.1f);
            PlaceWindVfx(a.WindLeaves, dressT, new Vector3(-12f, 5.0f, 10f), Quaternion.Euler(0f, -20f, 0f), Vector3.one * 1.0f);
            PlaceWindVfx(a.WindFlowSlow, dressT, new Vector3(0f, 6.0f, 8f), Quaternion.Euler(0f, 15f, 0f), Vector3.one * 1.25f);
        }

        private static void SyncHubArenaGeometry(GameObject hubRoot, List<ArenaBox> extraBoxes)
        {
            var prov = hubRoot.GetComponent<ArenaGeometryProvider>();
            if (prov == null || prov.Geometry == null) return;

            var g = prov.Geometry;
            var rebuiltBoxes = new List<ArenaBox>
            {
                // Courtyard Floor
                MakeBox(-26f, -2f, -26f, 26f, 0f, 26f),
                // Normalized 3.2 m Perimeter Walls
                MakeBox(-26f, 0f, 24.5f, 26f, 3.2f, 26f),
                MakeBox(-26f, 0f, -26f, 26f, 3.2f, -24.5f),
                MakeBox(-26f, 0f, -26f, -24.5f, 3.2f, 26f),
                MakeBox(24.5f, 0f, -26f, 26f, 3.2f, 26f),
                // Warmup Deck (unchanged)
                MakeBox(15f, 0f, -6f, 22f, 2.2f, 6f)
            };

            // Add all 4 normalized portal daises, front steps, runestone plinths, Romance Monument plinth & water pool curbs
            rebuiltBoxes.AddRange(extraBoxes);

            g.Boxes = rebuiltBoxes;
            EditorUtility.SetDirty(prov);
        }

        // =========================================================================
        // 4. ROUTE SCENES: WATER UPGRADE, WALKABLE COLLIDERS & CAMERA DEPTH/OPAQUE
        // =========================================================================

        private static int PolishRouteScene(string scenePath, PolishAssets a, Material waterMat, ref int watersUpgraded)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EnableSceneCamerasDepthOpaque();

            int collidersAdded = 0;

            // 1. Upgrade existing water planes to subdivided grid + add dark seabed beneath for real depth gradient!
            GameObject dressRoot = GameObject.Find(DressingRootName);
            if (dressRoot != null)
            {
                var waterPlanes = new List<MeshRenderer>();
                foreach (MeshRenderer mr in dressRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name.Contains("Water") && !mr.name.Contains("Bed") && !mr.name.EndsWith("_Seabed") && !mr.name.EndsWith("_FoamRock"))
                        waterPlanes.Add(mr);
                }

                // Clean old seabed helpers on re-run
                var oldBeds = new List<GameObject>();
                foreach (Transform t in dressRoot.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith("_Seabed") || t.name.EndsWith("_FoamRock"))
                        oldBeds.Add(t.gameObject);
                foreach (GameObject ob in oldBeds)
                    UnityEngine.Object.DestroyImmediate(ob);

                foreach (MeshRenderer mr in waterPlanes)
                {
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && a.WaterGridMesh != null)
                        mf.sharedMesh = a.WaterGridMesh;
                    mr.sharedMaterial = waterMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    watersUpgraded++;

                    // Add dark seabed 4.2m underneath so URP depth texture returns real deep turquoise gradient
                    Vector3 wp = mr.transform.position;
                    Vector3 ws = mr.transform.lossyScale;
                    PlaceDarkSeabed(mr.name + "_Seabed", dressRoot.transform, wp + Vector3.down * 4.2f, new Vector3(ws.x * 10.5f, 0.2f, ws.z * 10.5f), a.PoolBedMat);

                    // Add a couple of sculpted emergent rocks along the side flanks of the river/basin for crisp foam rings
                    for (int r = 0; r < 3; r++)
                    {
                        float side = (r % 2 == 0) ? 1f : -1f;
                        float zOff = (r - 1) * (ws.z * 2.2f);
                        Vector3 rPos = wp + new Vector3(side * (16f + r * 4f), -0.65f, zOff);
                        PlaceDecor(a.Stones[r % a.Stones.Length], dressRoot.transform, rPos, Quaternion.Euler(0f, r * 73f, 0f), new Vector3(4.5f, 3.2f, 4.5f), nameOverride: mr.name + "_FoamRock");
                    }
                }
            }

            // 2. Audit & add aligned Unity BoxColliders to walkable ground pads & gate floor strips missing colliders
            //    (Does NOT modify ArenaGeometryProvider -> verified 120 Hz route physics stays 100% intact!)
            foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (dressRoot != null && mr.transform.IsChildOf(dressRoot.transform))
                    continue;

                string n = mr.gameObject.name;
                bool isWalkableGround = n.Contains("Pad") || n.Contains("FloorStrip") || n.Contains("Floor") ||
                                        n.Contains("Ground") || n.Contains("Dais") || n.Contains("Step") ||
                                        n.Contains("Deck") || n.Contains("Platform") || n.Contains("Chute") || n.Contains("Ramp");
                if (!isWalkableGround) continue;

                if (mr.GetComponent<Collider>() == null && mr.GetComponentInParent<Collider>() == null)
                {
                    mr.gameObject.AddComponent<BoxCollider>();
                    EditorUtility.SetDirty(mr.gameObject);
                    collidersAdded++;
                }
            }

            // 3. Harmonize route HUD/Date panels with temple-gold & obsidian stone theme
            RestyleSceneHudToTempleTheme();

            // Guarantee ZERO AudioSources
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(aud);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return collidersAdded;
        }

        // =========================================================================
        // 5. COHESIVE JUNGLE-GOLD & OBSIDIAN STONE HUD / OVERLAY RESTYLING
        // =========================================================================

        private static void RestyleSceneHudToTempleTheme()
        {
            Color obsidianPanel = new Color(0.08f, 0.11f, 0.10f, 0.92f);
            Color obsidianCard = new Color(0.11f, 0.15f, 0.13f, 0.94f);
            Color templeGold = new Color(0.94f, 0.78f, 0.30f, 1f);
            Color warmParchment = new Color(0.96f, 0.93f, 0.85f, 1f);

            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
            {
                if (canvas.renderMode == RenderMode.WorldSpace) continue;

                foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
                {
                    string n = img.gameObject.name;
                    if (n.Contains("RomanceBoardOverlay") || n.Contains("VNOverlay") || n.Contains("EndingCard") ||
                        n.Contains("CharacterCard") || n.Contains("SpeedometerCard") || n.Contains("HubHeader") ||
                        n.Contains("InteractPrompt") || n.Contains("ControlsStrip") || n.Contains("TimerCard") ||
                        n.Contains("DialogueBox") || n.Contains("PauseOverlay"))
                    {
                        if (img.color.a > 0.5f && img.color.r < 0.22f && img.color.g < 0.25f && img.color.b < 0.30f)
                        {
                            img.color = obsidianPanel;
                            EditorUtility.SetDirty(img);
                        }
                    }
                    else if (n.StartsWith("Card_"))
                    {
                        img.color = obsidianCard;
                        var outline = img.GetComponent<Outline>();
                        if (outline == null) outline = img.gameObject.AddComponent<Outline>();
                        outline.effectColor = new Color(0.84f, 0.68f, 0.26f, 0.55f);
                        outline.effectDistance = new Vector2(2f, -2f);
                        EditorUtility.SetDirty(img);
                    }
                    else if (n.Contains("BoardTopStripe") || n.Contains("HubStripe"))
                    {
                        img.color = templeGold;
                        EditorUtility.SetDirty(img);
                    }
                }

                // Harmonize Romance Board header & Hub title text with warm carved temple gold
                foreach (TMP_Text txt in canvas.GetComponentsInChildren<TMP_Text>(true))
                {
                    string n = txt.gameObject.name;
                    if (n == "HubTitle")
                    {
                        txt.text = "✦  JUNGLE SANCTUARY  ·  HUB COURTYARD  ✦";
                        txt.color = warmParchment;
                        EditorUtility.SetDirty(txt);
                    }
                    else if (n == "BoardHeader")
                    {
                        txt.text = "✦  SANCTUARY ROMANCE CHRONICLE  ·  ALL 4 ROUTES  ✦";
                        txt.color = templeGold;
                        EditorUtility.SetDirty(txt);
                    }
                }
            }
        }

        // =========================================================================
        // 6. PROCEDURAL SEAMLESS COBBLESTONE + TANGENT-SPACE NORMAL GENERATOR
        // =========================================================================

        private static void GenerateCobblestoneTextures(
            string albedoPath,
            string normalPath,
            int size,
            Color baseStone,
            Color warmStone,
            Color mortarCol,
            int rows,
            int cols,
            float bevelWidth,
            int seed,
            float normalStrength,
            bool carvedInnerGroove = false)
        {
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            // Precompute per-brick deterministic properties (tiling seamlessly in [0..rows-1, 0..cols-1])
            float[,] brickTint = new float[rows, cols];
            float[,] brickHeight = new float[rows, cols];
            float[,] brickOffset = new float[rows, cols];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int h = HashInt(r * 73 + c * 19 + seed);
                    brickTint[r, c] = ((h & 255) / 255f);
                    brickHeight[r, c] = 0.78f + (((h >> 8) & 255) / 255f) * 0.22f;
                    brickOffset[r, c] = (((h >> 16) & 255) / 255f - 0.5f) * 0.14f;
                }
            }

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                float fy = v * rows;
                int row = Mathf.FloorToInt(fy) % rows;
                float ly = fy - Mathf.Floor(fy);

                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float stagger = (row % 2 == 1) ? 0.5f : 0f;
                    float fx = (u * cols + stagger) % cols;
                    int col = Mathf.FloorToInt(fx) % cols;
                    float lx = fx - Mathf.Floor(fx);

                    // Subtle organic stone edge wobble using periodic trig (100% seamless!)
                    float wobbleX = Mathf.Sin(v * Mathf.PI * 6f + seed) * 0.012f + Mathf.Sin(v * Mathf.PI * 14f) * 0.005f;
                    float wobbleY = Mathf.Cos(u * Mathf.PI * 6f + seed * 0.7f) * 0.012f + Mathf.Cos(u * Mathf.PI * 14f) * 0.005f;

                    float dx = Mathf.Min(lx + wobbleX, 1f - lx - wobbleX);
                    float dy = Mathf.Min(ly + wobbleY, 1f - ly - wobbleY);
                    float edgeDist = Mathf.Min(dx, dy);

                    // Crisp carved bevel profile: deep recessed mortar -> steep stone edge bevel -> slightly domed face
                    float mortarGap = bevelWidth * 0.34f;
                    float bevel = Mathf.Clamp01((edgeDist - mortarGap) / (bevelWidth * 0.78f));
                    bevel = bevel * bevel * (3f - 2f * bevel);

                    // Seamless multi-frequency surface rock grain
                    float grain = PeriodicNoise(u, v, 8, seed) * 0.55f +
                                  PeriodicNoise(u, v, 16, seed + 17) * 0.30f +
                                  PeriodicNoise(u, v, 32, seed + 41) * 0.15f;

                    float hVal = bevel * brickHeight[row, col] + (grain - 0.5f) * (0.08f + 0.08f * bevel);

                    // Optional Mayan/temple engraved inner frame groove for carved gold/runestone slabs
                    if (carvedInnerGroove && bevel > 0.85f)
                    {
                        float grooveBand = Mathf.Abs(edgeDist - bevelWidth * 1.85f);
                        float grooveMask = 1f - Mathf.Clamp01(grooveBand / 0.018f);
                        hVal -= grooveMask * 0.16f;
                    }

                    heights[y * size + x] = Mathf.Clamp01(hVal);

                    // Stone albedo: subtle per-block warm/cool shift + micro-grain + darker crevice mortar
                    Color stoneCol = Color.Lerp(baseStone, warmStone, brickTint[row, col]);
                    stoneCol *= 0.88f + grain * 0.24f;
                    // Slight warm edge highlight right along stone chamfer
                    float chamferHighlight = Mathf.Clamp01(bevel * (1f - bevel) * 4f) * 0.09f;
                    stoneCol += new Color(chamferHighlight, chamferHighlight * 0.95f, chamferHighlight * 0.82f, 0f);
                    Color finalCol = Color.Lerp(mortarCol * (0.85f + grain * 0.3f), stoneCol, Mathf.SmoothStep(0.05f, 0.55f, bevel));
                    finalCol.a = 1f;
                    colors[y * size + x] = finalCol;
                }
            }

            // Write Albedo PNG
            var albTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            albTex.SetPixels(colors);
            albTex.Apply();
            File.WriteAllBytes(albedoPath, albTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(albTex);

            // Compute seamless Sobel tangent-space normal map from heightfield (OpenGL +Y up convention)
            Color[] normals = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;

                    float tl = heights[yp * size + xm];
                    float t  = heights[yp * size + x];
                    float tr = heights[yp * size + xp];
                    float l  = heights[y  * size + xm];
                    float r  = heights[y  * size + xp];
                    float bl = heights[ym * size + xm];
                    float b  = heights[ym * size + x];
                    float br = heights[ym * size + xp];

                    float dX = (tr + 2f * r + br) - (tl + 2f * l + bl);
                    float dY = (tl + 2f * t + tr) - (bl + 2f * b + br);

                    Vector3 n = new Vector3(-dX * normalStrength, -dY * normalStrength, 1f).normalized;
                    normals[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            var normTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            normTex.SetPixels(normals);
            normTex.Apply();
            File.WriteAllBytes(normalPath, normTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(normTex);
        }

        private static int HashInt(int x)
        {
            x = ((x >> 16) ^ x) * 0x45d9f3b;
            x = ((x >> 16) ^ x) * 0x45d9f3b;
            x = (x >> 16) ^ x;
            return x & 0x7fffffff;
        }

        private static float PeriodicNoise(float u, float v, int period, int seed)
        {
            float fx = u * period;
            float fy = v * period;
            int x0 = Mathf.FloorToInt(fx) % period;
            int y0 = Mathf.FloorToInt(fy) % period;
            int x1 = (x0 + 1) % period;
            int y1 = (y0 + 1) % period;
            float tx = fx - Mathf.Floor(fx);
            float ty = fy - Mathf.Floor(fy);
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float v00 = (HashInt(x0 * 374761 + y0 * 668265 + seed) & 1023) / 1023f;
            float v10 = (HashInt(x1 * 374761 + y0 * 668265 + seed) & 1023) / 1023f;
            float v01 = (HashInt(x0 * 374761 + y1 * 668265 + seed) & 1023) / 1023f;
            float v11 = (HashInt(x1 * 374761 + y1 * 668265 + seed) & 1023) / 1023f;

            return Mathf.Lerp(Mathf.Lerp(v00, v10, tx), Mathf.Lerp(v01, v11, tx), ty);
        }

        private static Texture2D ConfigureTextureImporter(string path, bool isNormal)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !isNormal;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // =========================================================================
        // 7. MESH, MATERIAL & SCENE HELPERS
        // =========================================================================

        private static Mesh CreateOrUpdateWaterGridMesh(int segments, float size)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(WaterGridMeshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "Mesh_WaterSurfaceGrid";

            int vertsPerSide = segments + 1;
            var verts = new Vector3[vertsPerSide * vertsPerSide];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segments * segments * 6];

            float half = size * 0.5f;
            for (int z = 0; z < vertsPerSide; z++)
            {
                float vz = (float)z / segments;
                for (int x = 0; x < vertsPerSide; x++)
                {
                    float vx = (float)x / segments;
                    int idx = z * vertsPerSide + x;
                    verts[idx] = new Vector3(-half + vx * size, 0f, -half + vz * size);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int ti = 0;
            for (int z = 0; z < segments; z++)
            {
                for (int x = 0; x < segments; x++)
                {
                    int bl = z * vertsPerSide + x;
                    int br = bl + 1;
                    int tl = bl + vertsPerSide;
                    int tr = tl + 1;
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, WaterGridMeshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material CreateOrUpdateStoneMaterial(
            string path,
            Shader sh,
            Texture2D albedo,
            Texture2D normal,
            Color baseTint,
            Color shadowTint,
            float bumpScale,
            float tileScale,
            float smoothness,
            Color mossCol,
            float mossStrength,
            float rimStrength)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;

            m.SetTexture("_BaseMap", albedo);
            m.SetTexture("_BumpMap", normal);
            m.SetColor("_BaseColor", baseTint);
            m.SetColor("_ShadowTint", shadowTint);
            m.SetFloat("_BumpScale", bumpScale);
            m.SetFloat("_TileScale", tileScale);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_TriplanarSharpness", 5.5f);
            m.SetColor("_TopMossColor", mossCol);
            m.SetFloat("_TopMossStrength", mossStrength);
            m.SetColor("_RimColor", new Color(1.0f, 0.94f, 0.80f, 1f));
            m.SetFloat("_RimStrength", rimStrength);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material UpdateWaterMaterial(
            string path,
            Color shallow, Color deep, Color foam, Color caustics, Color spec,
            float depthMax, float foamDist, float foamCutoff,
            float refract, float waveScale, float waveSpeed, float waveAmp,
            float causticsScale, float causticsStr, float normalStr, float glow)
        {
            Shader sh = Shader.Find("JungleMomentum/StylizedTropicalWaterURP");
            if (sh == null) throw new InvalidOperationException("Missing shader JungleMomentum/StylizedTropicalWaterURP");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;

            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_DeepColor", deep);
            m.SetColor("_FoamColor", foam);
            m.SetColor("_CausticsColor", caustics);
            m.SetColor("_SpecularColor", spec);
            m.SetFloat("_DepthMaxDistance", depthMax);
            m.SetFloat("_FoamDistance", foamDist);
            m.SetFloat("_FoamCutoff", foamCutoff);
            m.SetFloat("_RefractionStrength", refract);
            m.SetFloat("_WaveScale", waveScale);
            m.SetFloat("_WaveSpeed", waveSpeed);
            m.SetFloat("_WaveAmplitude", waveAmp);
            m.SetFloat("_CausticsScale", causticsScale);
            m.SetFloat("_CausticsStrength", causticsStr);
            m.SetFloat("_FoamThreshold", 0.85f);
            m.SetFloat("_SpecSharpness", 0.992f);
            m.SetFloat("_NormalStrength", normalStr);
            m.SetFloat("_EmissionBoost", glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateRuneGlowMaterial(string name, Color color, float emissionMult)
        {
            string path = $"{EnvMatsDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;

            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.72f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emissionMult);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateEngravedRuneTmpMaterial()
        {
            var baseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (baseFont == null || baseFont.material == null) return null;

            string path = $"{EnvMatsDir}/Mat_TMP_EngravedRunestone.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(baseFont.material);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = baseFont.material.shader;
                if (baseFont.material.HasProperty("_MainTex"))
                    m.SetTexture("_MainTex", baseFont.material.GetTexture("_MainTex"));
            }

            // Crisp chiseled dark bevel outline + subtle warm under-etching glow on dark obsidian stone
            m.EnableKeyword("OUTLINE_ON");
            m.EnableKeyword("UNDERLAY_ON");
            if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", new Color(0.04f, 0.06f, 0.05f, 1f));
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0.16f);
            if (m.HasProperty("_FaceDilate")) m.SetFloat("_FaceDilate", 0.08f);
            if (m.HasProperty("_UnderlayColor")) m.SetColor("_UnderlayColor", new Color(0.02f, 0.03f, 0.02f, 0.85f));
            if (m.HasProperty("_UnderlayOffsetX")) m.SetFloat("_UnderlayOffsetX", 0.35f);
            if (m.HasProperty("_UnderlayOffsetY")) m.SetFloat("_UnderlayOffsetY", -0.45f);
            if (m.HasProperty("_UnderlayDilate")) m.SetFloat("_UnderlayDilate", 0.25f);
            if (m.HasProperty("_UnderlaySoftness")) m.SetFloat("_UnderlaySoftness", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject CreateCollidingBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateNoColBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            GameObject go = CreateCollidingBox(name, parent, localPos, size, mat);
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            return go;
        }

        private static void PlaceSubdividedWater(string name, Transform parent, Vector3 pos, Vector3 worldSize, Material waterMat, Mesh gridMesh)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(worldSize.x * 0.1f, 1f, worldSize.z * 0.1f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = gridMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void PlaceDarkSeabed(string name, Transform parent, Vector3 pos, Vector3 size, Material bedMat)
        {
            GameObject go = CreateNoColBox(name, parent, Vector3.zero, size, bedMat);
            go.transform.position = pos;
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void PlaceDecor(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, string nameOverride = null)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            if (!string.IsNullOrEmpty(nameOverride)) inst.name = nameOverride;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;

            foreach (Collider col in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            foreach (AudioSource aud in inst.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(aud);
        }

        private static void PlaceWindVfx(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            foreach (AudioSource aud in inst.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(aud);
        }

        private static void CreateAccentLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void SetRendererMaterial(Transform t, Material mat)
        {
            var r = t.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
                EditorUtility.SetDirty(r);
            }
        }

        private static void EnsureCollider(GameObject go)
        {
            if (go.GetComponent<Collider>() == null)
            {
                go.AddComponent<BoxCollider>();
                EditorUtility.SetDirty(go);
            }
        }

        private static GameObject LoadPrefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        private static ArenaBox MakeBox(float minX, float minY, float minZ, float maxX, float maxY, float maxZ)
        {
            return new ArenaBox
            {
                MinX = minX, MinY = minY, MinZ = minZ,
                MaxX = maxX, MaxY = maxY, MaxZ = maxZ
            };
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
