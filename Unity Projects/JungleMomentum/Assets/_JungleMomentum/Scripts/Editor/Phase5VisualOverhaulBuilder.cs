using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniVRM10;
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

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Phase 5: Poiyomi Toon URP & ZZZ Visual Fidelity Overhaul Builder.
    /// - Migrates all 4 VRM 1.0 characters (Solana, Kora, Vexa, Lumi) to dedicated Poiyomi Toon URP materials
    ///   across JungleHub + all 4 signature routes + Hub Stand NPCs + Date Scenes (without modifying locked .vrm files).
    /// - Runs Accessory Sanity Check: removes old procedural attachments that overlap the updated VRoid assets
    ///   (Kora_GoldCowbell, Vexa_ExplorerHeadband) while preserving Solana's aligned veil/headband/cross.
    /// - Skins playable parkour materials with cohesive stylized ruin/wood/moss textures for high-speed readability.
    /// - Dresses all 5 scenes using imported Ruins1_AP4, StarterNaturePack foliage/trees, Vefects Wind VFX URP,
    ///   and custom StylizedTropicalWaterURP planes (with all decorative colliders stripped so physics & routes are 100% preserved).
    /// - Configures ZZZ directional sunlight, custom StylizedAnimeSkyURP skyboxes, URP Global Volume (ACES, bloom,
    ///   color grading, speed vignette/chromatic pulses), and KineticVfxController with 0 AudioSources.
    /// </summary>
    public static class Phase5VisualOverhaulBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string CharMatsRoot = RootDir + "/Art/Materials/Characters";
        private const string EnvMatsDir = RootDir + "/Art/Materials/Phase5Env";
        private const string LightingDir = RootDir + "/Art/Lighting";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private const string DressingRootName = "Phase5_EnvironmentDressing";
        private const string GlobalVolName = "Phase5_ZZZGlobalVolume";

        private enum CharSurfaceKind
        {
            FaceSkin,
            BodySkin,
            EyeIris,
            EyeHighlight,
            EyeWhite,
            FaceOverlay,
            Hair,
            Cloth
        }

        private struct CharacterPoiyomiSet
        {
            public string Key;
            public string DisplayName;
            public string VrmPath;
            public Color HairShadowTint;
            public Color RimAccent;
            public Dictionary<string, Material> MaterialMap;
        }

        private struct PackAssets
        {
            public GameObject DoorArch;
            public GameObject[] StoneWalls;
            public GameObject[] Stones;
            public GameObject[] LongStones;
            public GameObject[] Trees;
            public GameObject[] Bushes;
            public GameObject[] GrassAndFlowers;
            public GameObject WindFlowSlow;
            public GameObject WindFlowFast;
            public GameObject WindTrailFast;
            public GameObject WindLeaves;
            public GameObject WindPetals;
            public GameObject WindDust;

            public Texture2D RuinStoneTex1;
            public Texture2D RuinStoneNorm1;
            public Texture2D RuinStoneTex2;
            public Texture2D RuinStoneNorm2;
            public Texture2D BarkTex;
            public Texture2D BarkNorm;
            public Texture2D GrassTex;
            public Texture2D GrassNorm;
            public Texture2D GroundTex;
            public Texture2D GroundNorm;
            public Texture2D HairMatcap;
        }

        [MenuItem("Jungle Momentum/Phase 5/Apply Poiyomi URP & ZZZ Visual Overhaul")]
        public static void BuildMenu()
        {
            BuildPhase5();
        }

        [CliCommand("build-phase5", "Apply Phase 5 Poiyomi Toon URP character migration, accessory cleanup, stylized environment overhaul, ZZZ lighting/post-processing, and kinetic VFX across all 5 scenes", MainThreadRequired = true)]
        public static string BuildPhase5()
        {
            EnsureFolder(CharMatsRoot);
            EnsureFolder(EnvMatsDir);
            EnsureFolder(LightingDir);

            Shader poiShader = Shader.Find(".poiyomi/Poiyomi Toon URP");
            if (poiShader == null)
                throw new InvalidOperationException("Could not find shader '.poiyomi/Poiyomi Toon URP'. Verify Poiyomi Toon URP is imported.");

            PackAssets packs = LoadPackAssets();

            // 1. Upgrade shadow distance on PC URP asset so distant parkour ruins cast crisp shadows
            UpgradeUrpShadowDistance();

            // 2. Build dedicated Poiyomi Toon URP materials for all 4 characters + custom accessories
            var charSets = new Dictionary<string, CharacterPoiyomiSet>(StringComparer.OrdinalIgnoreCase);
            charSets["solana"] = BuildCharacterPoiyomiMaterials("solana", "Solana", RootDir + "/Art/Characters/Solana/Solana.vrm", new Color(0.86f, 0.74f, 0.56f, 1f), Hex("#FFD000"), poiShader, packs.HairMatcap);
            charSets["kora"] = BuildCharacterPoiyomiMaterials("kora", "Kora", RootDir + "/Art/Characters/Kora/Kora.vrm", new Color(0.72f, 0.62f, 0.68f, 1f), Hex("#00E5FF"), poiShader, packs.HairMatcap);
            charSets["vexa"] = BuildCharacterPoiyomiMaterials("vexa", "Vexa", RootDir + "/Art/Characters/Vexa/Vexa.vrm", new Color(0.82f, 0.60f, 0.78f, 1f), Hex("#FF2A85"), poiShader, packs.HairMatcap);
            charSets["lumi"] = BuildCharacterPoiyomiMaterials("lumi", "Lumi", RootDir + "/Art/Characters/Lumi/Lumi.vrm", new Color(0.76f, 0.54f, 0.64f, 1f), Hex("#D4FF00"), poiShader, packs.HairMatcap);

            // Upgrade Solana veil/cross & Kora horn/ear/tail accessory materials to Poiyomi Toon URP
            UpgradeAccessoryMaterialsToPoiyomi(poiShader);

            // 3. Skin existing playable parkour materials with cohesive stylized ruin/wood/moss textures
            SkinPlayableParkourMaterials(packs);

            // 4. Create Stylized Tropical Water materials & per-biome Anime Skyboxes + shared ZZZ Global Volume Profile
            Material hubWaterMat = CreateWaterMaterial("Mat_Water_HubSanctuary", Hex("#1DE4E8"), Hex("#066A8E"), Hex("#E8FFFF"), Hex("#FFF7D6"), 0.14f, 0.35f, 0.04f, 0.16f);
            Material solanaWaterMat = CreateWaterMaterial("Mat_Water_SolanaCascade", Hex("#18EAE6"), Hex("#055E88"), Hex("#EEFFFF"), Hex("#FFEFA8"), 0.075f, 0.55f, 0.16f, 0.22f);
            Material koraWaterMat = CreateWaterMaterial("Mat_Water_KoraCanopy", Hex("#12E2C4"), Hex("#045A7A"), Hex("#E4FFF9"), Hex("#E8FFF8"), 0.055f, 0.45f, 0.20f, 0.20f);
            Material vexaWaterMat = CreateWaterMaterial("Mat_Water_VexaAbyss", Hex("#10D8E8"), Hex("#06264E"), Hex("#B8F6FF"), Hex("#FF8EC6"), 0.065f, 0.40f, 0.18f, 0.35f);

            Material hubSky = CreateSkyMaterial("Sky_JungleHub", Hex("#1B6AD6"), Hex("#57B8FF"), Hex("#FFE6B8"), Hex("#2B5C66"), Hex("#FFFBE0"), Hex("#FFB95A"), 0.045f, Hex("#FFF9F0"), 0.58f);
            Material solanaSky = CreateSkyMaterial("Sky_SolanaTemple", Hex("#1F65CE"), Hex("#5DB2F6"), Hex("#FFDFA4"), Hex("#2A5558"), Hex("#FFF7CC"), Hex("#FFAC42"), 0.052f, Hex("#FFF6E8"), 0.55f);
            Material koraSky = CreateSkyMaterial("Sky_KoraCanopy", Hex("#1478D8"), Hex("#48D0F2"), Hex("#C8FFF0"), Hex("#1E5A52"), Hex("#FFFCE8"), Hex("#7CEBFF"), 0.044f, Hex("#F4FFFD"), 0.62f);
            Material vexaSky = CreateSkyMaterial("Sky_VexaAbyss", Hex("#1A1742"), Hex("#483078"), Hex("#E86A8C"), Hex("#12182B"), Hex("#FFE6D2"), Hex("#FF5C94"), 0.055f, Hex("#F5C4D8"), 0.42f);
            Material lumiSky = CreateSkyMaterial("Sky_LumiSpire", Hex("#1B7AE6"), Hex("#6CCBFF"), Hex("#E8F9FF"), Hex("#3A6D68"), Hex("#FFFFEE"), Hex("#DDF7A0"), 0.040f, Hex("#FFFFFF"), 0.65f);

            VolumeProfile zzzVolProfile = CreateOrUpdateZzzVolumeProfile();

            // 5. Overhaul all 5 scenes cleanly IN-PLACE (preserving all route colliders, triggers & locked assets!)
            int totalMigratedRenderers = 0;
            int totalRemovedOverlaps = 0;

            // Scene 1: Jungle Hub
            OverhaulScene(
                HubScenePath, charSets, packs, hubSky, zzzVolProfile,
                sunRot: new Vector3(44f, -32f, 0f), sunColor: Hex("#FFF2D4"), sunIntensity: 1.48f,
                skyAmb: Hex("#64A8D8"), eqAmb: Hex("#466D64"), grdAmb: Hex("#283430"),
                fogColor: Hex("#7FC8D6"), fogDensity: 0.0028f,
                dressAction: root => DressJungleHub(root, packs, hubWaterMat),
                ref totalMigratedRenderers, ref totalRemovedOverlaps);

            // Scene 2: Solana — Cascading Temple Chutes
            OverhaulScene(
                SolanaRoutePath, charSets, packs, solanaSky, zzzVolProfile,
                sunRot: new Vector3(42f, -26f, 0f), sunColor: Hex("#FFE9BA"), sunIntensity: 1.55f,
                skyAmb: Hex("#6EA8D6"), eqAmb: Hex("#506C5A"), grdAmb: Hex("#2C322A"),
                fogColor: Hex("#9AD0CA"), fogDensity: 0.0022f,
                dressAction: root => DressSolanaRoute(root, packs, solanaWaterMat),
                ref totalMigratedRenderers, ref totalRemovedOverlaps);

            // Scene 3: Kora — Emerald Canopy Run
            OverhaulScene(
                KoraRoutePath, charSets, packs, koraSky, zzzVolProfile,
                sunRot: new Vector3(48f, -38f, 0f), sunColor: Hex("#FFF8DE"), sunIntensity: 1.52f,
                skyAmb: Hex("#5CC2E0"), eqAmb: Hex("#3D7A62"), grdAmb: Hex("#1E4036"),
                fogColor: Hex("#7ED8D4"), fogDensity: 0.0020f,
                dressAction: root => DressKoraRoute(root, packs, koraWaterMat),
                ref totalMigratedRenderers, ref totalRemovedOverlaps);

            // Scene 4: Vexa — Sunken Monolith Abyss
            OverhaulScene(
                VexaRoutePath, charSets, packs, vexaSky, zzzVolProfile,
                sunRot: new Vector3(36f, -48f, 0f), sunColor: Hex("#FFD0BA"), sunIntensity: 1.42f,
                skyAmb: Hex("#564A88"), eqAmb: Hex("#3D2E4C"), grdAmb: Hex("#1A1C2C"),
                fogColor: Hex("#362C52"), fogDensity: 0.0026f,
                dressAction: root => DressVexaRoute(root, packs, vexaWaterMat),
                ref totalMigratedRenderers, ref totalRemovedOverlaps);

            // Scene 5: Lumi — Spire Vine Ascent
            OverhaulScene(
                LumiRoutePath, charSets, packs, lumiSky, zzzVolProfile,
                sunRot: new Vector3(52f, -22f, 0f), sunColor: Hex("#FFFAE6"), sunIntensity: 1.58f,
                skyAmb: Hex("#74C4F8"), eqAmb: Hex("#527A66"), grdAmb: Hex("#2E443C"),
                fogColor: Hex("#A6DEF0"), fogDensity: 0.0018f,
                dressAction: root => DressLumiRoute(root, packs),
                ref totalMigratedRenderers, ref totalRemovedOverlaps);

            // Return cleanly to JungleHub in Edit Mode
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Phase 5 Visual Overhaul complete!\n" +
                $"- Poiyomi Toon URP materials generated for Solana ({charSets["solana"].MaterialMap.Count}), Kora ({charSets["kora"].MaterialMap.Count}), Vexa ({charSets["vexa"].MaterialMap.Count}), Lumi ({charSets["lumi"].MaterialMap.Count})\n" +
                $"- Character renderers migrated across all 5 scenes: {totalMigratedRenderers}\n" +
                $"- Overlapping procedural accessories removed: {totalRemovedOverlaps} (Kora_GoldCowbell & Vexa_ExplorerHeadband; Solana veil/headband/cross preserved)\n" +
                $"- Stylized URP Water, Anime Skyboxes, Global Volume (ACES/Bloom/ColorGrading/Vignette/Chromatic), KineticVfxController, and non-colliding set dressing applied to JungleHub + all 4 routes.\n" +
                $"- All locked .vrm files, SolanaHeadbandMesh/SolanaVeilMesh, and 120 Hz route colliders preserved untouched.";
            Debug.Log(summary);
            return summary;
        }

        // =========================================================================
        // 1. POIYOMI TOON URP CHARACTER MATERIAL MIGRATION
        // =========================================================================

        private static CharacterPoiyomiSet BuildCharacterPoiyomiMaterials(
            string key,
            string displayName,
            string vrmPath,
            Color hairShadowTint,
            Color rimAccent,
            Shader poiShader,
            Texture2D hairMatcap)
        {
            string outDir = $"{CharMatsRoot}/{displayName}";
            EnsureFolder(outDir);

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            GameObject vrmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(vrmPath);
            if (vrmPrefab == null)
                throw new InvalidOperationException($"Missing VRM prefab at {vrmPath}");

            foreach (Renderer r in vrmPrefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material src in r.sharedMaterials)
                {
                    if (src == null) continue;
                    string baseName = CleanMatKey(src.name);
                    if (map.ContainsKey(baseName)) continue;

                    string safeFile = SanitizeFileName($"Poi_{displayName}_{baseName}") + ".mat";
                    string matPath = $"{outDir}/{safeFile}";

                    Material dst = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (dst == null)
                    {
                        dst = new Material(poiShader);
                        AssetDatabase.CreateAsset(dst, matPath);
                    }
                    else
                    {
                        dst.shader = poiShader;
                    }

                    ConfigurePoiyomiCharacterMaterial(dst, src, baseName, hairShadowTint, rimAccent, hairMatcap);
                    EditorUtility.SetDirty(dst);
                    map[baseName] = dst;
                }
            }

            return new CharacterPoiyomiSet
            {
                Key = key,
                DisplayName = displayName,
                VrmPath = vrmPath,
                HairShadowTint = hairShadowTint,
                RimAccent = rimAccent,
                MaterialMap = map
            };
        }

        private static CharSurfaceKind ClassifyCharMaterial(string matName)
        {
            string n = matName.ToLowerInvariant();
            if (n.Contains("eyehighlight")) return CharSurfaceKind.EyeHighlight;
            if (n.Contains("eyeiris")) return CharSurfaceKind.EyeIris;
            if (n.Contains("eyewhite")) return CharSurfaceKind.EyeWhite;
            if (n.Contains("facebrow") || n.Contains("eyelash") || n.Contains("eyeline") || n.Contains("facemouth"))
                return CharSurfaceKind.FaceOverlay;
            if (n.Contains("face_00_skin") || (n.Contains("face") && n.Contains("skin")))
                return CharSurfaceKind.FaceSkin;
            if (n.Contains("body") && n.Contains("skin"))
                return CharSurfaceKind.BodySkin;
            if (n.Contains("hair"))
                return CharSurfaceKind.Hair;
            return CharSurfaceKind.Cloth;
        }

        private static void ConfigurePoiyomiCharacterMaterial(
            Material dst,
            Material src,
            string baseName,
            Color hairShadowTint,
            Color rimAccent,
            Texture2D hairMatcap)
        {
            CharSurfaceKind kind = ClassifyCharMaterial(baseName);

            // Preserve original albedo texture, tint, normal map, cull mode & alpha transparency
            Texture mainTex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            Texture bumpMap = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
            Color baseCol = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            float cutoff = src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f;
            int alphaMode = src.HasProperty("_AlphaMode") ? Mathf.RoundToInt(src.GetFloat("_AlphaMode")) : 1;
            int cullMode = src.HasProperty("_M_CullMode")
                ? Mathf.RoundToInt(src.GetFloat("_M_CullMode"))
                : (src.HasProperty("_Cull") ? Mathf.RoundToInt(src.GetFloat("_Cull")) : 2);

            // Clear old keywords cleanly
            dst.shaderKeywords = Array.Empty<string>();

            if (mainTex != null) dst.SetTexture("_MainTex", mainTex);
            dst.SetColor("_Color", baseCol);
            if (bumpMap != null && !bumpMap.name.Contains("NoneNormal"))
            {
                dst.SetTexture("_BumpMap", bumpMap);
                dst.SetFloat("_BumpScale", kind == CharSurfaceKind.FaceSkin ? 0.35f : 0.75f);
            }
            else
            {
                dst.SetTexture("_BumpMap", null);
                dst.SetFloat("_BumpScale", 0f);
            }
            dst.SetFloat("_Cull", cullMode);

            // Set exact Poiyomi 10 URP Rendering Preset (_Mode) preserving VRoid renderQueue layering!
            if (alphaMode == 2 || src.renderQueue >= 2900)
            {
                // Fade / Transparent (EyeIris 2997, EyeHighlight 2998, FaceBrow 2999, FaceEyelash 3000, FaceEyeline 2997)
                ApplyPoiRenderingPreset(dst, 2, src.renderQueue, 0.002f);
            }
            else if (alphaMode == 1)
            {
                // Cutout (FaceSkin, BodySkin, Hair, Cloth, EyeWhite)
                ApplyPoiRenderingPreset(dst, 1, src.renderQueue, Mathf.Clamp(cutoff, 0.25f, 0.65f));
            }
            else
            {
                // Opaque
                ApplyPoiRenderingPreset(dst, 0, 2000, 0f);
            }

            // Enable Poiyomi Multilayer Math 2-3 band cel shading
            dst.SetFloat("_ShadingEnabled", 1f);
            dst.SetFloat("_LightingMode", 1f);
            dst.EnableKeyword("_LIGHTINGMODE_MULTILAYER_MATH");
            dst.SetFloat("_LightingCapEnabled", 1f);
            dst.SetFloat("_LightingCap", 1.15f);
            dst.SetFloat("_LightingIgnoreAmbientColor", 0.35f);
            dst.SetFloat("_ShadowStrength", 1f);
            dst.SetFloat("_LightingAdditiveEnable", 1f);
            dst.SetFloat("_LightingAdditiveLimit", 1.0f);

            // Defaults (overridden per surface kind below)
            dst.SetFloat("_EnableAniso", 0f);
            dst.SetFloat("_MatcapEnable", 0f);
            dst.SetFloat("_EnableEmission", 0f);
            dst.SetFloat("_EnableRimLighting", 0f);
            dst.SetFloat("_EnableOutlines", 0f);
            dst.SetFloat("_EnableOutlinesRenderFeature", 0f);
            dst.SetShaderPassEnabled("Outline", false);

            switch (kind)
            {
                case CharSurfaceKind.FaceSkin:
                    // Soft, warm, lively ZZZ anime face shading — NO grey tint or harsh shadow bands!
                    dst.SetColor("_ShadowColor", new Color(0.99f, 0.85f, 0.82f, 1f));
                    dst.SetFloat("_ShadowBorder", 0.30f);
                    dst.SetFloat("_ShadowBlur", 0.36f);
                    dst.SetFloat("_ShadowReceive", 0f);
                    dst.SetFloat("_LightingCastedShadows", 0f);
                    dst.SetColor("_Shadow2ndColor", new Color(0.94f, 0.78f, 0.79f, 1f));
                    dst.SetFloat("_Shadow2ndBorder", 0.06f);
                    dst.SetFloat("_Shadow2ndBlur", 0.28f);
                    dst.SetColor("_ShadowBorderColor", new Color(1.0f, 0.64f, 0.56f, 1f));
                    dst.SetFloat("_ShadowBorderRange", 0.04f);
                    dst.SetFloat("_LightingMinLightBrightness", 0.74f);
                    dst.SetFloat("_LightingIgnoreAmbientColor", 0.70f);
                    EnablePoiRim(dst, Color.Lerp(Color.white, rimAccent, 0.18f), 0.12f, 0.32f, 0.42f, 1.04f);
                    EnablePoiOutline(dst, 0.12f, new Color(0.42f, 0.26f, 0.24f, 1f), 0.55f);
                    break;

                case CharSurfaceKind.BodySkin:
                    // Warm peach 2-band cel shading with soft subsurface tint at shadow border
                    dst.SetColor("_ShadowColor", new Color(0.97f, 0.82f, 0.80f, 1f));
                    dst.SetFloat("_ShadowBorder", 0.42f);
                    dst.SetFloat("_ShadowBlur", 0.14f);
                    dst.SetFloat("_ShadowReceive", 0.25f);
                    dst.SetFloat("_LightingCastedShadows", 0.25f);
                    dst.SetColor("_Shadow2ndColor", new Color(0.89f, 0.72f, 0.75f, 1f));
                    dst.SetFloat("_Shadow2ndBorder", 0.14f);
                    dst.SetFloat("_Shadow2ndBlur", 0.14f);
                    dst.SetColor("_ShadowBorderColor", new Color(1.0f, 0.56f, 0.48f, 1f));
                    dst.SetFloat("_ShadowBorderRange", 0.05f);
                    dst.SetFloat("_LightingMinLightBrightness", 0.64f);
                    dst.SetFloat("_LightingIgnoreAmbientColor", 0.65f);
                    EnablePoiRim(dst, Color.Lerp(Color.white, rimAccent, 0.22f), 0.18f, 0.36f, 0.35f, 1.05f);
                    EnablePoiOutline(dst, 0.20f, new Color(0.38f, 0.24f, 0.24f, 1f), 0.55f);
                    break;

                case CharSurfaceKind.EyeIris:
                case CharSurfaceKind.EyeWhite:
                    // Bright, crystal-clear anime eyes
                    dst.SetColor("_ShadowColor", new Color(0.88f, 0.90f, 0.97f, 1f));
                    dst.SetFloat("_ShadowBorder", 0.18f);
                    dst.SetFloat("_ShadowBlur", 0.35f);
                    dst.SetFloat("_ShadowReceive", 0f);
                    dst.SetFloat("_LightingCastedShadows", 0f);
                    dst.SetColor("_Shadow2ndColor", new Color(0.84f, 0.86f, 0.94f, 1f));
                    dst.SetFloat("_Shadow2ndBorder", 0.02f);
                    dst.SetFloat("_LightingMinLightBrightness", 0.88f);
                    break;

                case CharSurfaceKind.EyeHighlight:
                    // Sparkling bright eye highlights
                    dst.SetColor("_ShadowColor", Color.white);
                    dst.SetFloat("_LightingMinLightBrightness", 1.0f);
                    dst.SetFloat("_ShadowReceive", 0f);
                    dst.SetFloat("_LightingCastedShadows", 0f);
                    dst.SetFloat("_EnableEmission", 1f);
                    dst.EnableKeyword("_EMISSION");
                    dst.SetFloat("_EmissionBaseColorAsMap", 1f);
                    dst.SetColor("_EmissionColor", Color.white);
                    dst.SetFloat("_EmissionStrength", 0.22f);
                    break;

                case CharSurfaceKind.FaceOverlay:
                    // Crisp brows, eyelashes, eyeline, mouth — exact alpha sorting, no outlines
                    dst.SetColor("_ShadowColor", new Color(0.88f, 0.80f, 0.84f, 1f));
                    dst.SetFloat("_ShadowBorder", 0.25f);
                    dst.SetFloat("_ShadowBlur", 0.25f);
                    dst.SetFloat("_ShadowReceive", 0f);
                    dst.SetFloat("_LightingCastedShadows", 0f);
                    dst.SetFloat("_LightingMinLightBrightness", 0.72f);
                    break;

                case CharSurfaceKind.Hair:
                    // Crisp 2-band ZZZ hair cel shading + anisotropic anime hair halo specular + subtle matcap + colored rim + crisp outline
                    dst.SetColor("_ShadowColor", hairShadowTint);
                    dst.SetFloat("_ShadowBorder", 0.48f);
                    dst.SetFloat("_ShadowBlur", 0.07f);
                    dst.SetFloat("_ShadowReceive", 0.45f);
                    dst.SetFloat("_LightingCastedShadows", 0.45f);
                    dst.SetColor("_Shadow2ndColor", hairShadowTint * 0.84f);
                    dst.SetFloat("_Shadow2ndBorder", 0.18f);
                    dst.SetFloat("_Shadow2ndBlur", 0.09f);
                    dst.SetColor("_ShadowBorderColor", Color.Lerp(hairShadowTint, new Color(1f, 0.55f, 0.45f, 1f), 0.35f));
                    dst.SetFloat("_ShadowBorderRange", 0.04f);
                    dst.SetFloat("_LightingMinLightBrightness", 0.44f);

                    // Crisp anisotropic anime hair specular band
                    dst.SetFloat("_EnableAniso", 1f);
                    dst.EnableKeyword("POI_ANISOTROPICS");
                    dst.SetFloat("_AnisoAdd", 0.75f);
                    dst.SetFloat("_AnisoHideInShadow", 0.65f);
                    dst.SetFloat("_AnisoUseLightColor", 0.75f);
                    dst.SetFloat("_AnisoUseBaseColor", 0.35f);
                    dst.SetFloat("_Aniso0Power", 0.38f);
                    dst.SetFloat("_Aniso0Strength", 0.52f);
                    dst.SetFloat("_Aniso0Offset", 0.06f);
                    dst.SetColor("_Aniso0Tint", new Color(1f, 0.99f, 0.96f, 1f));
                    dst.SetFloat("_Aniso0ToonMode", 1f);
                    dst.SetFloat("_Aniso0Edge", 0.56f);
                    dst.SetFloat("_Aniso0Blur", 0.08f);
                    dst.SetFloat("_Aniso1Power", 0.18f);
                    dst.SetFloat("_Aniso1Strength", 0.24f);
                    dst.SetFloat("_Aniso1Offset", -0.14f);
                    dst.SetColor("_Aniso1Tint", Color.Lerp(Color.white, rimAccent, 0.25f));
                    dst.SetFloat("_Aniso1ToonMode", 1f);
                    dst.SetFloat("_Aniso1Edge", 0.62f);
                    dst.SetFloat("_Aniso1Blur", 0.10f);

                    if (hairMatcap != null)
                    {
                        dst.SetFloat("_MatcapEnable", 1f);
                        dst.EnableKeyword("POI_MATCAP0");
                        dst.SetTexture("_Matcap", hairMatcap);
                        dst.SetColor("_MatcapColor", new Color(1f, 0.98f, 0.96f, 1f));
                        dst.SetFloat("_MatcapReplace", 0f);
                        dst.SetFloat("_MatcapAdd", 0.14f);
                        dst.SetFloat("_MatcapIntensity", 0.55f);
                        dst.SetFloat("_MatcapBaseColorMix", 0.45f);
                    }

                    EnablePoiRim(dst, Color.Lerp(Color.white, rimAccent, 0.26f), 0.22f, 0.38f, 0.30f, 1.10f);
                    EnablePoiOutline(dst, 0.20f, new Color(0.24f, 0.18f, 0.24f, 1f), 0.82f);
                    break;

                default: // Cloth / Outfit / Shoes / Accessories
                    // Crisp 2-3 band cel shading with rich cool-tinted shadows (zero muddy grey!)
                    dst.SetColor("_ShadowColor", new Color(0.76f, 0.78f, 0.90f, 1f));
                    dst.SetFloat("_ShadowBorder", 0.50f);
                    dst.SetFloat("_ShadowBlur", 0.06f);
                    dst.SetFloat("_ShadowReceive", 0.50f);
                    dst.SetFloat("_LightingCastedShadows", 0.50f);
                    dst.SetColor("_Shadow2ndColor", new Color(0.60f, 0.63f, 0.79f, 1f));
                    dst.SetFloat("_Shadow2ndBorder", 0.19f);
                    dst.SetFloat("_Shadow2ndBlur", 0.08f);
                    dst.SetColor("_ShadowBorderColor", Color.Lerp(new Color(0.55f, 0.65f, 0.95f, 1f), rimAccent, 0.22f));
                    dst.SetFloat("_ShadowBorderRange", 0.03f);
                    dst.SetFloat("_LightingMinLightBrightness", 0.42f);
                    EnablePoiRim(dst, Color.Lerp(Color.white, rimAccent, 0.26f), 0.22f, 0.38f, 0.32f, 1.08f);
                    EnablePoiOutline(dst, 0.28f, new Color(0.14f, 0.14f, 0.20f, 1f), 0.62f);
                    break;
            }
        }

        private static void ApplyPoiRenderingPreset(Material mat, int mode, int renderQueue, float cutoff)
        {
            mat.SetFloat("_Mode", mode);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_BlendOp", 0f);
            mat.SetFloat("_BlendOpAlpha", 4f);
            mat.SetFloat("_SrcBlendAlpha", 1f);
            mat.SetFloat("_DstBlendAlpha", 1f);
            mat.SetFloat("_AddSrcBlend", mode == 2 ? 5f : 1f);
            mat.SetFloat("_AddDstBlend", 1f);
            mat.SetFloat("_AddSrcBlendAlpha", 0f);
            mat.SetFloat("_AddDstBlendAlpha", 1f);
            mat.SetFloat("_AlphaToCoverage", 0f);
            mat.SetFloat("_ZTest", 4f);
            mat.SetFloat("_AlphaPremultiply", 0f);

            if (mode == 0) // Opaque
            {
                mat.SetFloat("_AlphaForceOpaque", 1f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.SetFloat("_SrcBlend", 1f);
                mat.SetFloat("_DstBlend", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetFloat("_OutlineSrcBlend", 1f);
                mat.SetFloat("_OutlineDstBlend", 0f);
            }
            else if (mode == 1) // Cutout
            {
                mat.SetFloat("_AlphaForceOpaque", 0f);
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.SetFloat("_SrcBlend", 1f);
                mat.SetFloat("_DstBlend", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetFloat("_OutlineSrcBlend", 1f);
                mat.SetFloat("_OutlineDstBlend", 0f);
            }
            else // Fade / Transparent
            {
                mat.SetFloat("_AlphaForceOpaque", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetFloat("_SrcBlend", 5f);
                mat.SetFloat("_DstBlend", 10f);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_OutlineSrcBlend", 5f);
                mat.SetFloat("_OutlineDstBlend", 10f);
            }

            mat.renderQueue = renderQueue;
        }

        private static void EnablePoiRim(Material mat, Color rimColor, float strength, float width, float blur, float brightness)
        {
            mat.SetFloat("_EnableRimLighting", 1f);
            mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            mat.SetFloat("_RimStyle", 0f);
            mat.EnableKeyword("_RIMSTYLE_POIYOMI");
            mat.SetColor("_RimLightColor", rimColor);
            mat.SetFloat("_RimStrength", strength);
            mat.SetFloat("_RimWidth", width);
            mat.SetFloat("_RimBlur", blur);
            mat.SetFloat("_RimBrightness", brightness);
            mat.SetFloat("_RimBlendStrength", 1f);
            mat.SetFloat("_RimBaseColorMix", 0.15f);
        }

        private static void EnablePoiOutline(Material mat, float width, Color lineColor, float tintMix)
        {
            mat.SetFloat("_EnableOutlines", 1f);
            mat.SetFloat("_EnableOutlinesRenderFeature", 0f);
            mat.SetShaderPassEnabled("Outline", true);
            mat.SetFloat("_LineWidth", width);
            mat.SetColor("_LineColor", lineColor);
            mat.SetFloat("_OutlineTintMix", tintMix);
            mat.SetFloat("_OutlineFixedSize", 1f);
            mat.SetFloat("_OutlineFixWidth", 0.55f);
            mat.SetFloat("_OutlinesMaxDistance", 12f);
            mat.SetFloat("_OutlineLit", 1f);
            mat.SetFloat("_OutlineClipAtZeroWidth", 1f);
        }

        private static void UpgradeAccessoryMaterialsToPoiyomi(Shader poiShader)
        {
            // Upgrade Solana veil/headband/cross & Kora horn/ear/tail MToon10 accessory materials to Poiyomi Toon URP
            string[] dirs = { RootDir + "/Art/Materials/Phase4", RootDir + "/Art/Materials/Solana", RootDir + "/Art/Materials/Temple" };
            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { d }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null || m.shader == null) continue;
                    string n = m.name.ToLowerInvariant();
                    bool isCharAccessory =
                        n.Contains("veil") || n.Contains("cross") ||
                        n.Contains("kora") && (n.Contains("horn") || n.Contains("cream") || n.Contains("espresso") || n.Contains("ear") || n.Contains("gold")) ||
                        m.shader.name.Contains("MToon10");

                    if (!isCharAccessory) continue;

                    Color baseCol = m.HasProperty("_Color") ? m.GetColor("_Color") : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                    // Preserve Solana's sleek obsidian black veil color & white trim explicitly
                    if (n.Contains("veil") && (n.Contains("black") || n.Contains("cloth")))
                        baseCol = Hex("#181A22");
                    else if (n.Contains("veil") && (n.Contains("white") || n.Contains("band") || n.Contains("trim")))
                        baseCol = Hex("#F5F4F0");
                    else if (n.Contains("cross"))
                        baseCol = Hex("#FFD000");

                    Texture mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                    m.shader = poiShader;
                    m.shaderKeywords = Array.Empty<string>();
                    if (mainTex != null) m.SetTexture("_MainTex", mainTex);
                    m.SetColor("_Color", baseCol);
                    m.SetFloat("_Cull", n.Contains("veil") ? 0f : 2f);
                    ApplyPoiRenderingPreset(m, 0, 2000, 0f);

                    m.SetFloat("_ShadingEnabled", 1f);
                    m.SetFloat("_LightingMode", 1f);
                    m.EnableKeyword("_LIGHTINGMODE_MULTILAYER_MATH");
                    m.SetColor("_ShadowColor", new Color(0.74f, 0.76f, 0.88f, 1f));
                    m.SetFloat("_ShadowBorder", 0.48f);
                    m.SetFloat("_ShadowBlur", 0.08f);
                    m.SetColor("_Shadow2ndColor", new Color(0.58f, 0.60f, 0.76f, 1f));
                    m.SetFloat("_Shadow2ndBorder", 0.18f);
                    m.SetFloat("_LightingMinLightBrightness", 0.36f);
                    EnablePoiRim(m, new Color(1f, 0.96f, 0.84f, 1f), n.Contains("veil") ? 0.14f : 0.22f, n.Contains("veil") ? 0.26f : 0.38f, 0.34f, 1.05f);
                    EnablePoiOutline(m, n.Contains("cross") ? 0.14f : 0.22f, new Color(0.12f, 0.12f, 0.18f, 1f), 0.60f);
                    EditorUtility.SetDirty(m);
                }
            }
        }

        private static int ApplyPoiyomiAndSanitizeAccessoriesInScene(
            Dictionary<string, CharacterPoiyomiSet> charSets,
            out int removedOverlaps)
        {
            int migrated = 0;
            removedOverlaps = 0;

            // 1. Player VrmCharacterRigs
            foreach (VrmCharacterRig rig in UnityEngine.Object.FindObjectsByType<VrmCharacterRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string key = GuessCharacterKey(rig.name);
                if (!charSets.TryGetValue(key, out CharacterPoiyomiSet set)) continue;

                // Accessory Sanity Check: remove overlapping procedural attachments on Kora & Vexa
                removedOverlaps += RemoveOverlappingAttachments(rig.transform, key);

                if (rig.VrmInstance != null)
                    migrated += ApplyPoiyomiMaterialsToVrmRoot(rig.VrmInstance.transform, set.MaterialMap);
            }

            // 2. Hub Stand NPCs
            foreach (HubCharacterStandNpc npc in UnityEngine.Object.FindObjectsByType<HubCharacterStandNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string key = GuessCharacterKey(npc.name);
                if (!charSets.TryGetValue(key, out CharacterPoiyomiSet set)) continue;

                removedOverlaps += RemoveOverlappingAttachments(npc.transform, key);

                Vrm10Instance vrm = npc.GetComponentInChildren<Vrm10Instance>(true);
                if (vrm != null)
                    migrated += ApplyPoiyomiMaterialsToVrmRoot(vrm.transform, set.MaterialMap);
            }

            return migrated;
        }

        private static int RemoveOverlappingAttachments(Transform root, string charKey)
        {
            int removed = 0;
            var toDestroy = new List<GameObject>();

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string n = t.name;
                // Kora's updated VRoid model includes a built-in collar/leash strap — remove overlapping procedural gold cowbell
                if (charKey == "kora" && n == "Kora_GoldCowbell")
                    toDestroy.Add(t.gameObject);
                // Vexa's updated pink twin-tail VRoid model has clean crown bangs — remove old blocky procedural headband
                if (charKey == "vexa" && n == "Vexa_ExplorerHeadband")
                    toDestroy.Add(t.gameObject);
            }

            foreach (GameObject go in toDestroy)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    removed++;
                }
            }
            return removed;
        }

        private static int ApplyPoiyomiMaterialsToVrmRoot(Transform vrmRoot, Dictionary<string, Material> matMap)
        {
            int count = 0;
            foreach (SkinnedMeshRenderer smr in vrmRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Skip Solana's veil SkinnedMeshRenderer (handled separately via UpgradeAccessoryMaterialsToPoiyomi)
                if (smr.name.Contains("SolanaVeil")) continue;

                Material[] mats = smr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string key = CleanMatKey(mats[i].name);
                    if (matMap.TryGetValue(key, out Material poiMat))
                    {
                        mats[i] = poiMat;
                        changed = true;
                    }
                    else
                    {
                        // Also match stripped Poi_<Name>_ prefix on re-runs
                        foreach (var kv in matMap)
                        {
                            if (key.EndsWith(kv.Key, StringComparison.OrdinalIgnoreCase))
                            {
                                mats[i] = kv.Value;
                                changed = true;
                                break;
                            }
                        }
                    }
                }
                if (changed)
                {
                    smr.sharedMaterials = mats;
                    smr.updateWhenOffscreen = true;
                    EditorUtility.SetDirty(smr);
                    count++;
                }
            }
            return count;
        }

        // =========================================================================
        // 2. STYLIZED PLAYABLE PARKOUR MATERIAL SKINNING
        // =========================================================================

        private static void SkinPlayableParkourMaterials(PackAssets packs)
        {
            // Skin existing URP Lit parkour surface materials with real stylized stone/wood/grass textures
            // while preserving high-contrast readable color coding & bright emissive accents!
            string[] dirs = {
                RootDir + "/Art/Materials/Hub",
                RootDir + "/Art/Materials/Temple",
                RootDir + "/Art/Materials/Phase4"
            };

            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { d }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null || m.shader == null) continue;
                    if (!m.shader.name.Contains("Universal Render Pipeline/Lit")) continue;

                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("board"))
                    {
                        // Matte slate on Romance Board so overhead accent light creates ZERO specular glare over text!
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
                        EditorUtility.SetDirty(m);
                        continue;
                    }
                    if (n.Contains("shockwave") || n.Contains("portal") || n.Contains("pole") || n.Contains("pad") || n.Contains("gate") || n.Contains("finish"))
                    {
                        // Crisp glowing emissive tech/temple accents
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.65f);
                        EditorUtility.SetDirty(m);
                        continue;
                    }

                    if (n.Contains("stone") || n.Contains("deck") || n.Contains("obsidian") || n.Contains("monolith") || n.Contains("slate") || n.Contains("column") || n.Contains("pillar") || n.Contains("templewall"))
                    {
                        ApplyStylizedTexture(m, packs.RuinStoneTex1, packs.RuinStoneNorm1, new Vector2(0.18f, 0.18f), 0.25f, 0.65f);
                        // Brighten overly dark flat grey decks slightly so stone detail reads crisply
                        if (m.HasProperty("_BaseColor"))
                        {
                            Color c = m.GetColor("_BaseColor");
                            Color lifted = Color.Lerp(c, new Color(0.76f, 0.78f, 0.80f, 1f), 0.35f);
                            m.SetColor("_BaseColor", lifted);
                        }
                    }
                    else if (n.Contains("chute") || n.Contains("ramp") || n.Contains("slide"))
                    {
                        ApplyStylizedTexture(m, packs.RuinStoneTex2, packs.RuinStoneNorm2, new Vector2(0.14f, 0.14f), 0.50f, 0.45f);
                    }
                    else if (n.Contains("wall") || n.Contains("lintel"))
                    {
                        ApplyStylizedTexture(m, packs.RuinStoneTex2, packs.RuinStoneNorm2, new Vector2(0.22f, 0.22f), 0.42f, 0.55f);
                    }
                    else if (n.Contains("bark") || n.Contains("trunk"))
                    {
                        ApplyStylizedTexture(m, packs.BarkTex, packs.BarkNorm, new Vector2(0.25f, 0.25f), 0.18f, 0.70f);
                    }
                    else if (n.Contains("moss") || n.Contains("foliage") || n.Contains("leaves") || n.Contains("canopy"))
                    {
                        ApplyStylizedTexture(m, packs.GrassTex, packs.GrassNorm, new Vector2(0.25f, 0.25f), 0.18f, 0.50f);
                    }

                    EditorUtility.SetDirty(m);
                }
            }
        }

        private static void ApplyStylizedTexture(Material m, Texture2D albedo, Texture2D normal, Vector2 tiling, float smoothness, float bumpScale)
        {
            if (albedo != null && m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", albedo);
                m.SetTextureScale("_BaseMap", tiling);
            }
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", tiling);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        }

        // =========================================================================
        // 3. SCENE OVERHAUL DRIVER (LIGHTING, SKYBOX, VOLUME, VFX, SET DRESSING)
        // =========================================================================

        private static void OverhaulScene(
            string scenePath,
            Dictionary<string, CharacterPoiyomiSet> charSets,
            PackAssets packs,
            Material skyboxMat,
            VolumeProfile volProfile,
            Vector3 sunRot,
            Color sunColor,
            float sunIntensity,
            Color skyAmb,
            Color eqAmb,
            Color grdAmb,
            Color fogColor,
            float fogDensity,
            Action<Transform> dressAction,
            ref int totalMigratedRenderers,
            ref int totalRemovedOverlaps)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // A. Character Poiyomi URP Migration + Overlapping Accessory Cleanup
            totalMigratedRenderers += ApplyPoiyomiAndSanitizeAccessoriesInScene(charSets, out int removed);
            totalRemovedOverlaps += removed;

            // B. ZZZ Lighting, Skybox & Depth Fog
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmb;
            RenderSettings.ambientEquatorColor = eqAmb;
            RenderSettings.ambientGroundColor = grdAmb;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            Light sun = FindMainDirectionalLight();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(sunRot);
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.72f;
                sun.shadowBias = 0.04f;
                sun.shadowNormalBias = 0.35f;
                EditorUtility.SetDirty(sun);
            }

            // C. Enable URP Post-Processing on Main Camera & Add Global Volume
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urpCam == null) urpCam = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urpCam.renderPostProcessing = true;
                urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                EditorUtility.SetDirty(urpCam);
            }

            GameObject oldVol = GameObject.Find(GlobalVolName);
            if (oldVol != null) UnityEngine.Object.DestroyImmediate(oldVol);
            var volGo = new GameObject(GlobalVolName);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = volProfile;

            // D. Attach Lightweight Kinetic VFX Controller to JunglePlayer (0 AudioSources)
            var player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();
            if (player != null)
            {
                var kvfx = player.GetComponent<KineticVfxController>();
                if (kvfx == null) kvfx = player.gameObject.AddComponent<KineticVfxController>();
                var so = new SerializedObject(kvfx);
                so.FindProperty("player").objectReferenceValue = player;
                so.FindProperty("globalVolume").objectReferenceValue = vol;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(player.gameObject);
            }

            // Hide legacy grey-box primitive green canopy cubes (non-colliding decorative blocks) so imported lush trees shine!
            foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null) continue;
                string rn = mr.name;
                if (rn.StartsWith("SanctuaryCanopy_") || rn.StartsWith("TreeCanopy_") || rn.StartsWith("CanopyTop_") || rn.StartsWith("FoliageBlock_") || rn.Contains("Canopy"))
                {
                    // Never hide actual playable decks, pads, or finish platforms (e.g. StartCanopyDeck, K1_CanopyLaunchPad, K3_FinishCanopy)
                    if (mr.GetComponent<Collider>() != null || rn.Contains("Deck") || rn.Contains("Slope") || rn.Contains("Wall") || rn.Contains("Portal") || rn.Contains("Gate") || rn.Contains("Finish") || rn.Contains("Pad"))
                        continue;
                    mr.enabled = false;
                    EditorUtility.SetDirty(mr);
                }
            }

            // E. Idempotent Hybrid Environment Set Dressing (all colliders stripped!)
            GameObject oldDress = GameObject.Find(DressingRootName);
            if (oldDress != null) UnityEngine.Object.DestroyImmediate(oldDress);
            var dressRoot = new GameObject(DressingRootName);
            dressAction?.Invoke(dressRoot.transform);

            // Safety check: guarantee ZERO AudioSources anywhere in scene!
            foreach (AudioSource a in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(a);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        // =========================================================================
        // 4. BIOME SET DRESSING (ZERO COLLIDERS ON DECORATIVE PROPS!)
        // =========================================================================

        private static void DressJungleHub(Transform root, PackAssets p, Material waterMat)
        {
            // 1. Monumental carved stone arches framing the 4 glowing character portals!
            var portalNames = new[] { "SolanaRoutePortal", "KoraRoutePortal", "VexaRoutePortal", "LumiRoutePortal" };
            foreach (string pn in portalNames)
            {
                GameObject portal = GameObject.Find(pn);
                if (portal == null) continue;
                Vector3 pos = portal.transform.position;
                Quaternion rot = portal.transform.rotation;
                // Door.prefab spans along Z (width 9m) with thin thickness along X (0.7m), rotated +90 Y to frame the portal!
                PlaceDecor(p.DoorArch, root, pos + (rot * Vector3.forward) * 0.45f + new Vector3(0f, -0.35f, 0f), rot * Quaternion.Euler(0f, 90f, 0f), new Vector3(1.1f, 1.05f, 0.85f));
                // Flanking temple bushes & flower patches beside each portal
                Vector3 right = rot * Vector3.right;
                PlaceDecor(p.Bushes[0], root, pos + right * 4.4f + new Vector3(0f, -0.3f, 0.2f), rot, Vector3.one * 1.15f);
                PlaceDecor(p.Bushes[1], root, pos - right * 4.4f + new Vector3(0f, -0.3f, 0.2f), rot, Vector3.one * 1.15f);
                // Crisp warm focal light illuminating each portal & character stand!
                CreateAccentLight(root, $"FocalLight_{pn}", pos + (rot * Vector3.back) * 2.8f + Vector3.up * 3.6f, Hex("#FFF4DC"), 5.5f, 11f);
            }

            // Soft overhead highlight on Romance Board kiosk (high & matte — zero glare!)
            GameObject board = GameObject.Find("RomanceBoardKiosk");
            if (board != null)
            {
                Vector3 bp = board.transform.position;
                CreateAccentLight(root, "FocalLight_RomanceBoard", bp + new Vector3(2.8f, 5.2f, -2.2f), Hex("#FFECC4"), 3.5f, 12f);
                PlaceDecor(p.Bushes[2], root, bp + new Vector3(-2.6f, 0f, 1.4f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.1f);
                PlaceDecor(p.GrassAndFlowers[0], root, bp + new Vector3(2.2f, 0f, 1.8f), Quaternion.identity, Vector3.one * 1.4f);
            }

            // Replace the 4 corner SanctuaryColumn tops with lush stylized tree crowns!
            Vector3[] cornerCols = { new Vector3(-22f, 12.5f, 22f), new Vector3(22f, 12.5f, 22f), new Vector3(-22f, 12.5f, -22f), new Vector3(22f, 12.5f, -22f) };
            for (int c = 0; c < cornerCols.Length; c++)
                PlaceDecor(p.Bushes[c % p.Bushes.Length], root, cornerCols[c], Quaternion.Euler(0f, c * 90f, 0f), new Vector3(3.2f, 2.2f, 3.2f));

            // 2. Sculpted ruin wall colonnade & lush tropical canopy framing the courtyard perimeter (outside [-25,25])
            float[] edgeCoords = { -20f, -10f, 0f, 10f, 20f };
            for (int i = 0; i < edgeCoords.Length; i++)
            {
                float c = edgeCoords[i];
                GameObject wall = p.StoneWalls[i % p.StoneWalls.Length];
                // North & South outer temple wall ruins
                PlaceDecor(wall, root, new Vector3(c, 0.2f, 26.2f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.5f, 1.8f, 2.2f));
                PlaceDecor(wall, root, new Vector3(c, 0.2f, -26.2f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.5f, 1.8f, 2.2f));
                // West & East outer temple wall ruins
                PlaceDecor(wall, root, new Vector3(-26.2f, 0.2f, c), Quaternion.identity, new Vector3(1.5f, 1.8f, 2.2f));
                PlaceDecor(wall, root, new Vector3(26.2f, 0.2f, c), Quaternion.identity, new Vector3(1.5f, 1.8f, 2.2f));
            }

            // Lush stylized tropical trees & sculpted corner rocks framing the perimeter sky silhouette
            Vector3[] treeSpots = {
                new Vector3(-29f, -0.5f, 27f), new Vector3(-16f, -0.5f, 30f), new Vector3(16f, -0.5f, 30f), new Vector3(29f, -0.5f, 27f),
                new Vector3(-30f, -0.5f, 12f), new Vector3(-30f, -0.5f, -12f), new Vector3(30f, -0.5f, 12f), new Vector3(30f, -0.5f, -12f),
                new Vector3(-28f, -0.5f, -28f), new Vector3(0f, -0.5f, -31f), new Vector3(28f, -0.5f, -28f), new Vector3(0f, -0.5f, 32f)
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                float s = 1.45f + (i % 3) * 0.25f;
                PlaceDecor(p.Trees[i % p.Trees.Length], root, treeSpots[i], Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * s);
                PlaceDecor(p.Stones[i % p.Stones.Length], root, treeSpots[i] + new Vector3(0f, 0.4f, 0f), Quaternion.Euler(0f, i * 63f, 0f), new Vector3(5.5f, 3.5f, 5.5f));
            }

            // Stylized turquoise temple reflecting pools inset cleanly along perimeter & flanking the central runway
            PlaceWaterPlane("HubWater_OuterMoat", root, new Vector3(0f, -1.6f, 0f), new Vector3(180f, 1f, 180f), waterMat);
            PlaceWaterPlane("HubPool_West", root, new Vector3(-19.5f, 0.04f, -11.0f), new Vector3(7.5f, 1f, 14.0f), waterMat);
            PlaceWaterPlane("HubPool_East", root, new Vector3(9.5f, 0.04f, -15.5f), new Vector3(9.0f, 1f, 7.5f), waterMat);

            // Stone border curbs & lush bushes around the reflecting pools
            PlaceDecor(p.LongStones[0], root, new Vector3(-15.8f, 0.1f, -11.0f), Quaternion.identity, new Vector3(1.2f, 1.2f, 4.8f));
            PlaceDecor(p.Bushes[0], root, new Vector3(-22.8f, 0f, -16.5f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.4f);
            PlaceDecor(p.Bushes[1], root, new Vector3(-22.8f, 0f, -5.0f), Quaternion.Euler(0f, 140f, 0f), Vector3.one * 1.3f);
            PlaceDecor(p.Bushes[2], root, new Vector3(14.0f, 0f, -18.5f), Quaternion.Euler(0f, 70f, 0f), Vector3.one * 1.35f);

            // Gentle sunlit temple Wind VFX petals, leaves & slow breeze ribbons
            PlaceWindVfx(p.WindPetals, root, new Vector3(0f, 4.5f, 4f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 1.2f);
            PlaceWindVfx(p.WindLeaves, root, new Vector3(-12f, 5.5f, 10f), Quaternion.Euler(0f, -20f, 0f), Vector3.one * 1.1f);
            PlaceWindVfx(p.WindFlowSlow, root, new Vector3(0f, 6.5f, 8f), Quaternion.Euler(0f, 15f, 0f), Vector3.one * 1.4f);
        }

        private static void DressSolanaRoute(Transform root, PackAssets p, Material waterMat)
        {
            // Golden sunlit Mayan/jungle temple ruins framing Cascading Temple Chutes (z = -12..276, y = 32 -> -6 -> 4)
            // 1. Cascading turquoise water pools beneath every plunge & gorge!
            PlaceWaterPlane("SolanaWater_S1Basin", root, new Vector3(0f, 6.5f, 52f), new Vector3(140f, 1f, 95f), waterMat);
            PlaceWaterPlane("SolanaWater_S2Gorge", root, new Vector3(0f, -1.5f, 156f), new Vector3(150f, 1f, 95f), waterMat);
            PlaceWaterPlane("SolanaWater_S3Abyss", root, new Vector3(0f, -13.5f, 245f), new Vector3(180f, 1f, 130f), waterMat);

            // 2. Monumental carved Door arches framing Start, Checkpoints, and Finish Altar (zero collider interference!)
            Vector3[] archPositions = {
                new Vector3(0f, 31.6f, -1.5f),
                new Vector3(0f, 15.8f, 82f),
                new Vector3(0f, 7.6f, 177f),
                new Vector3(0f, -0.4f, 214f),
                new Vector3(0f, 3.6f, 260f)
            };
            foreach (Vector3 ap in archPositions)
                PlaceDecor(p.DoorArch, root, ap, Quaternion.Euler(0f, 90f, 0f), new Vector3(1.6f, 1.45f, 1.65f));

            // 3. Flanking ruined stone walls, sculpted mossy rock cliffs & lush jungle canopy trees along the full descent
            for (int i = 0; i < 16; i++)
            {
                float z = -8f + i * 18.5f;
                float yApprox = Mathf.Lerp(30f, -6f, Mathf.Clamp01(z / 240f));
                if (z > 246f) yApprox = 2f;

                float sideDist = 17.5f + (i % 3) * 4.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 rockPos = new Vector3(side * sideDist, yApprox - 4.0f, z);
                    PlaceDecor(p.Stones[(i + (side > 0 ? 3 : 0)) % p.Stones.Length], root, rockPos, Quaternion.Euler(0f, i * 41f + side * 30f, 0f), new Vector3(8.5f, 10f, 8.5f));
                    PlaceDecor(p.Trees[(i + (side > 0 ? 1 : 0)) % p.Trees.Length], root, rockPos + new Vector3(side * 3.2f, 2.5f, 0f), Quaternion.Euler(0f, i * 55f, 0f), Vector3.one * (1.35f + (i % 2) * 0.35f));
                    if (i % 2 == 0)
                        PlaceDecor(p.StoneWalls[i % p.StoneWalls.Length], root, new Vector3(side * 11.5f, yApprox - 0.5f, z + 4f), Quaternion.Euler(0f, side * 8f, 0f), new Vector3(1.5f, 2.0f, 2.2f));
                }
            }

            // 4. Warm sunlit jungle Wind VFX along chutes & drops
            PlaceWindVfx(p.WindLeaves, root, new Vector3(0f, 28f, 20f), Quaternion.identity, Vector3.one * 1.4f);
            PlaceWindVfx(p.WindFlowFast, root, new Vector3(0f, 14f, 110f), Quaternion.Euler(14f, 0f, 0f), Vector3.one * 1.5f);
            PlaceWindVfx(p.WindFlowSlow, root, new Vector3(0f, 8f, 155f), Quaternion.identity, Vector3.one * 1.6f);
            PlaceWindVfx(p.WindPetals, root, new Vector3(0f, 6f, 260f), Quaternion.identity, Vector3.one * 1.5f);
        }

        private static void DressKoraRoute(Transform root, PackAssets p, Material waterMat)
        {
            // High-altitude sunlit Emerald Canopy Run (z = -12..282, y = 34 -> 10 -> 16)
            // 1. Sparkling emerald-turquoise jungle river far below the canopy
            PlaceWaterPlane("KoraWater_JungleRiver", root, new Vector3(0f, -6f, 135f), new Vector3(260f, 1f, 380f), waterMat);

            // 2. Giant emergent rainforest canopy trees & floating sculpted rock islands flanking every air-carve gap!
            for (int i = 0; i < 20; i++)
            {
                float z = -10f + i * 15.5f;
                float yDeck = Mathf.Lerp(33f, 12f, Mathf.Clamp01(z / 230f));
                if (z > 245f) yDeck = 16f;

                float xOut = 19.5f + (i % 3) * 6.0f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 islandPos = new Vector3(side * xOut, yDeck - 6.0f + (i % 2) * 2.0f, z);
                    // Floating sculpted rock island
                    PlaceDecor(p.Stones[(i * 2 + (side > 0 ? 1 : 0)) % p.Stones.Length], root, islandPos, Quaternion.Euler(0f, i * 52f, 0f), new Vector3(9.5f, 7.5f, 9.5f));
                    // Sunlit canopy tree crowning the island
                    PlaceDecor(p.Trees[(i + (side > 0 ? 2 : 0)) % p.Trees.Length], root, islandPos + new Vector3(0f, 2.0f, 0f), Quaternion.Euler(0f, i * 37f, 0f), Vector3.one * (1.45f + (i % 3) * 0.28f));
                    PlaceDecor(p.Bushes[i % p.Bushes.Length], root, islandPos + new Vector3(-side * 2.0f, 2.2f, 1.5f), Quaternion.identity, Vector3.one * 1.4f);
                }

                // Under-canopy treetop sea rising beneath the open gaps so high-altitude feeling is unmistakable!
                if (i % 2 == 1)
                    PlaceDecor(p.Trees[i % p.Trees.Length], root, new Vector3(((i % 4) - 1.5f) * 7f, yDeck - 18f, z), Quaternion.Euler(0f, i * 71f, 0f), Vector3.one * 2.6f);
            }

            // Monumental stone arches framing Start, CP2, and Finish Crown
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 33.6f, -1.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.6f, 1.4f, 1.85f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 20.6f, 171f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.6f, 1.4f, 1.85f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 15.6f, 260f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.6f, 1.45f, 1.90f));

            // 3. Fast URP Wind VFX ribbons & trails streaking along Inertia Whip gaps & Speed Pole chains!
            PlaceWindVfx(p.WindFlowFast, root, new Vector3(0f, 29f, 53f), Quaternion.identity, Vector3.one * 1.8f);
            PlaceWindVfx(p.WindTrailFast, root, new Vector3(0f, 25f, 144f), Quaternion.identity, Vector3.one * 2.0f);
            PlaceWindVfx(p.WindFlowFast, root, new Vector3(0f, 18f, 236f), Quaternion.Euler(-12f, 0f, 0f), Vector3.one * 2.0f);
            PlaceWindVfx(p.WindLeaves, root, new Vector3(0f, 24f, 100f), Quaternion.identity, Vector3.one * 1.6f);
            PlaceWindVfx(p.WindLeaves, root, new Vector3(0f, 20f, 200f), Quaternion.identity, Vector3.one * 1.6f);
        }

        private static void DressVexaRoute(Transform root, PackAssets p, Material waterMat)
        {
            // Dramatic deep chasm — Sunken Monolith Abyss (z = -12..286, y = 36 -> 22 -> 3 -> 11)
            // 1. Glowing turquoise abyssal water deep in the sunken chasm
            PlaceWaterPlane("VexaWater_AbyssFloor", root, new Vector3(0f, -8.5f, 140f), new Vector3(240f, 1f, 380f), waterMat);

            // 2. Towering sculpted chasm cliffs & ruined monolith buttresses framing both walls of the abyss!
            for (int i = 0; i < 18; i++)
            {
                float z = -10f + i * 17.5f;
                float yDeck = Mathf.Lerp(34f, 4f, Mathf.Clamp01(z / 235f));
                if (z > 250f) yDeck = 11f;

                for (int side = -1; side <= 1; side += 2)
                {
                    float cliffX = side * (22.0f + (i % 3) * 5.0f);
                    // Sculpted monolith cliff pillar framing the chasm wide-open
                    PlaceDecor(p.Stones[(i + (side > 0 ? 4 : 0)) % p.Stones.Length], root, new Vector3(cliffX, yDeck - 6f, z), Quaternion.Euler(0f, i * 29f + side * 15f, 0f), new Vector3(9.5f, 18f, 9.5f));
                    // Ancient ruined stone wall tiers embedded in the cliff faces
                    PlaceDecor(p.StoneWalls[i % p.StoneWalls.Length], root, new Vector3(side * 14.5f, yDeck + 0.5f, z + 3f), Quaternion.Euler(0f, side * 10f, 0f), new Vector3(1.8f, 2.6f, 2.4f));
                    // Cliffside hanging moss/bushes
                    if (i % 2 == 0)
                        PlaceDecor(p.Bushes[i % p.Bushes.Length], root, new Vector3(side * 13.5f, yDeck + 0.2f, z - 2f), Quaternion.Euler(0f, i * 45f, 0f), Vector3.one * 1.5f);
                }
            }

            // Monumental abyssal arches at Start, CP1, CP2, and the Grand Monolith Finish Altar
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 35.6f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.8f, 1.6f, 1.75f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 28.6f, 74f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.8f, 1.6f, 1.80f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 21.6f, 170f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.8f, 1.6f, 1.85f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 10.6f, 266f), Quaternion.Euler(0f, 90f, 0f), new Vector3(2.0f, 1.8f, 2.05f));

            // 3. Dramatic abyssal Wind VFX dust specs & fast wind flows
            PlaceWindVfx(p.WindDust, root, new Vector3(0f, 30f, 50f), Quaternion.identity, Vector3.one * 1.8f);
            PlaceWindVfx(p.WindFlowFast, root, new Vector3(0f, 25f, 142f), Quaternion.identity, Vector3.one * 1.8f);
            PlaceWindVfx(p.WindDust, root, new Vector3(0f, 10f, 240f), Quaternion.identity, Vector3.one * 2.0f);
            PlaceWindVfx(p.WindTrailFast, root, new Vector3(0f, 14f, 264f), Quaternion.identity, Vector3.one * 1.6f);
        }

        private static void DressLumiRoute(Transform root, PackAssets p)
        {
            // Bright airy vertical Spire Vine Ascent (z = -12..262, climbing steeply from y = 4 -> 18 -> 30 -> 42!)
            // 1. Ascending sculpted stone spire buttresses, cliffside foliage & sky-high trees
            for (int i = 0; i < 16; i++)
            {
                float z = -8f + i * 17.5f;
                float yDeck = Mathf.Lerp(4f, 42f, Mathf.Clamp01(z / 248f));

                for (int side = -1; side <= 1; side += 2)
                {
                    float xOut = side * (13.0f + (i % 3) * 4.0f);
                    Vector3 ledgePos = new Vector3(xOut, yDeck - 4.5f, z);
                    PlaceDecor(p.Stones[(i + (side > 0 ? 2 : 0)) % p.Stones.Length], root, ledgePos, Quaternion.Euler(0f, i * 38f, 0f), new Vector3(11f, 18f, 11f));
                    PlaceDecor(p.StoneWalls[i % p.StoneWalls.Length], root, new Vector3(side * 10.2f, yDeck - 1.0f, z + 3f), Quaternion.Euler(0f, side * 12f, 0f), new Vector3(1.6f, 2.4f, 2.2f));
                    PlaceDecor(p.Trees[(i + (side > 0 ? 1 : 0)) % p.Trees.Length], root, ledgePos + new Vector3(side * 2.2f, 3.0f, 0f), Quaternion.Euler(0f, i * 51f, 0f), Vector3.one * (1.35f + (i % 2) * 0.3f));
                    PlaceDecor(p.Bushes[i % p.Bushes.Length], root, new Vector3(side * 9.5f, yDeck + 0.2f, z - 2f), Quaternion.identity, Vector3.one * 1.3f);
                }
            }

            // 2. Monumental open-sky stone arches framing each ascending tier & the summit finish!
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 3.6f, 1.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.5f, 1.4f, 1.6f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 17.6f, 77f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.5f, 1.45f, 1.65f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 29.6f, 163f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.5f, 1.45f, 1.65f));
            PlaceDecor(p.DoorArch, root, new Vector3(0f, 41.6f, 245f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.7f, 1.65f, 1.85f));

            // 3. Upward-angled Wind VFX updrafts & floating petals rising along the spire!
            PlaceWindVfx(p.WindFlowFast, root, new Vector3(0f, 16f, 58f), Quaternion.Euler(-42f, 0f, 0f), Vector3.one * 1.7f);
            PlaceWindVfx(p.WindTrailFast, root, new Vector3(0f, 29f, 143f), Quaternion.Euler(-42f, 0f, 0f), Vector3.one * 1.8f);
            PlaceWindVfx(p.WindFlowFast, root, new Vector3(0f, 39f, 222f), Quaternion.Euler(-38f, 0f, 0f), Vector3.one * 1.9f);
            PlaceWindVfx(p.WindPetals, root, new Vector3(0f, 45f, 248f), Quaternion.identity, Vector3.one * 1.6f);
        }

        // =========================================================================
        // 5. HELPERS: WATER, SKYBOX, VOLUME, PREFAB PLACEMENT (NO COLLIDERS!)
        // =========================================================================

        private static void PlaceDecor(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;

            // CRITICAL GUARDRAIL: strip every collider from decorative set-dressing prefabs
            // so nothing can ever snag the player or alter verified 120 Hz parkour routes!
            foreach (Collider col in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            foreach (AudioSource audio in inst.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(audio);
        }

        private static void PlaceWindVfx(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            foreach (AudioSource audio in inst.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(audio);
        }

        private static void PlaceWaterPlane(string name, Transform parent, Vector3 pos, Vector3 scale, Material waterMat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            // Unity built-in Plane is 10x10 units
            go.transform.localScale = new Vector3(scale.x * 0.1f, 1f, scale.z * 0.1f);
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = waterMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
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

        private static Material CreateWaterMaterial(string name, Color shallow, Color deep, Color foam, Color spec, float waveScale, float waveSpeed, float waveAmp, float glow)
        {
            Shader sh = Shader.Find("JungleMomentum/StylizedTropicalWaterURP");
            if (sh == null) throw new InvalidOperationException("Missing shader JungleMomentum/StylizedTropicalWaterURP");
            string path = $"{EnvMatsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;

            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_DeepColor", deep);
            m.SetColor("_FoamColor", foam);
            m.SetColor("_SpecularColor", spec);
            m.SetFloat("_WaveScale", waveScale);
            m.SetFloat("_WaveSpeed", waveSpeed);
            m.SetFloat("_WaveAmplitude", waveAmp);
            m.SetFloat("_FoamThreshold", 0.77f);
            m.SetFloat("_SpecSharpness", 0.93f);
            m.SetFloat("_EmissionBoost", glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateSkyMaterial(string name, Color zenith, Color mid, Color horizon, Color ground, Color sunCol, Color haloCol, float sunSize, Color cloudCol, float cloudOp)
        {
            Shader sh = Shader.Find("JungleMomentum/StylizedAnimeSkyURP");
            if (sh == null) throw new InvalidOperationException("Missing shader JungleMomentum/StylizedAnimeSkyURP");
            string path = $"{LightingDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;

            m.SetColor("_ZenithColor", zenith);
            m.SetColor("_MidSkyColor", mid);
            m.SetColor("_HorizonColor", horizon);
            m.SetColor("_GroundColor", ground);
            m.SetColor("_SunColor", sunCol);
            m.SetColor("_SunHaloColor", haloCol);
            m.SetFloat("_SunSize", sunSize);
            m.SetColor("_CloudColor", cloudCol);
            m.SetFloat("_CloudOpacity", cloudOp);
            m.SetFloat("_CloudSpeed", 0.012f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static VolumeProfile CreateOrUpdateZzzVolumeProfile()
        {
            string path = $"{LightingDir}/ZZZ_GlobalVolumeProfile.asset";
            // Recreate cleanly so every VolumeComponent sub-asset is properly persisted via AddObjectToAsset (zero MissingReferenceException)
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
                AssetDatabase.DeleteAsset(path);

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            T AddPersisted<T>() where T : VolumeComponent
            {
                T comp = profile.Add<T>(true);
                comp.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
                AssetDatabase.AddObjectToAsset(comp, profile);
                return comp;
            }

            Tonemapping tone = AddPersisted<Tonemapping>();
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            Bloom bloom = AddPersisted<Bloom>();
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.08f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.60f;
            bloom.clamp.overrideState = true;
            bloom.clamp.value = 8f;

            ColorAdjustments colorAdj = AddPersisted<ColorAdjustments>();
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 10f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 14f;

            Vignette vig = AddPersisted<Vignette>();
            vig.active = true;
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.16f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.42f;
            vig.color.overrideState = true;
            vig.color.value = new Color(0.05f, 0.08f, 0.14f, 1f);

            ChromaticAberration chrom = AddPersisted<ChromaticAberration>();
            chrom.active = true;
            chrom.intensity.overrideState = true;
            chrom.intensity.value = 0.0f; // Pulsed live on Inertia Whip / Slam-Bounce / high speed by KineticVfxController

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void UpgradeUrpShadowDistance()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rp != null && rp.shadowDistance < 110f)
            {
                rp.shadowDistance = 120f;
                EditorUtility.SetDirty(rp);
            }
        }

        private static PackAssets LoadPackAssets()
        {
            return new PackAssets
            {
                DoorArch = LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/Door.prefab"),
                StoneWalls = new[] {
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall1.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall2.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall5.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall6.prefab")
                },
                Stones = new[] {
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone1.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone2.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone3.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone5.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone6.prefab")
                },
                LongStones = new[] {
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone1.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone2.prefab")
                },
                Trees = new[] {
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree1.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree2.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree4.prefab")
                },
                Bushes = new[] {
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushHigh.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushMid.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushLow.prefab")
                },
                GrassAndFlowers = new[] {
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower3Patch.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower4Patch.prefab"),
                    LoadPrefab("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Foliage1Patch.prefab")
                },
                WindFlowSlow = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_01.prefab"),
                WindFlowFast = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_02_Fast.prefab"),
                WindTrailFast = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_Trails_02_Fast.prefab"),
                WindLeaves = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Tree_Leaves_01_Colored.prefab"),
                WindPetals = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Flower_Petals_01_Colored.prefab"),
                WindDust = LoadPrefab("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Dust_Specs_01.prefab"),

                RuinStoneTex1 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas1/AP4_Atlas_1_BaseColor(Alpha-Smoothness).png"),
                RuinStoneNorm1 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas1/AP4_Atlas_1_Normal_OpenGL.png"),
                RuinStoneTex2 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas2/AP4_Atlas_2_BaseColor(Alpha-Smoothness).png"),
                RuinStoneNorm2 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas2/AP4_Atlas_2_Normal_OpenGL.png"),
                BarkTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Textures/Bark1/bark1_baseColor.png"),
                BarkNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Textures/Bark1/bark1_normal_GL.png"),
                GrassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/grass/grass_baseColor.png"),
                GrassNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/grass/grass_normal.png"),
                GroundTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_baseColor.png"),
                GroundNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_normal_GL.png"),
                HairMatcap = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_PoiyomiShaders/Textures/Matcaps/T_Matcap_MC (1).png")
            };
        }

        private static GameObject LoadPrefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static Light FindMainDirectionalLight()
        {
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            var go = new GameObject("SunLight");
            Light dl = go.AddComponent<Light>();
            dl.type = LightType.Directional;
            return dl;
        }

        private static string GuessCharacterKey(string objName)
        {
            string n = objName.ToLowerInvariant();
            if (n.Contains("solana")) return "solana";
            if (n.Contains("kora")) return "kora";
            if (n.Contains("vexa")) return "vexa";
            if (n.Contains("lumi")) return "lumi";
            return "";
        }

        private static string CleanMatKey(string name)
        {
            return name.Replace(" (Instance)", "").Trim();
        }

        private static string SanitizeFileName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            return s.Replace(" ", "_");
        }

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

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
