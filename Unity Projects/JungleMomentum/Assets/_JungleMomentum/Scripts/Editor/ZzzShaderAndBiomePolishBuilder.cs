using System;
using System.Collections.Generic;
using System.IO;
using Thry.ThryEditor;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using JungleMomentum.Player;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Section 1: Shader-Level ZZZ NPR Polish (Poiyomi Toon URP — No Mesh Edits) + Unified Per-Biome World Tone.
    /// - Generates crisp 2-3 band PNG color ramps per character palette & surface type (Skin, Hair, Cloth, Metal, Eye).
    /// - Unlocks Poiyomi .mat assets cleanly, applies shadow-free anime face lighting (material-only View Direction
    ///   lighting, zero .vrm vertex edits), dual-frequency anisotropic hair highlights, jewel-like eye pop,
    ///   distance-scaled clean outlines, and directional rim contrast.
    /// - Tags runtime-driven rim properties as animated so VrmCharacterRig spring-load rim works after locking.
    /// - Builds dedicated per-biome URP VolumeProfiles, harmonizes directional sunlight/ambient/skybox/fog across
    ///   JungleHub + all 4 routes, and reduces overly glossy/plastic environment reflections.
    /// - Re-locks all Poiyomi materials via Thry ShaderOptimizer so standalone builds stay 100% pink-free.
    /// </summary>
    public static class ZzzShaderAndBiomePolishBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string RampsDir = RootDir + "/Art/Textures/Ramps";
        private const string LightingDir = RootDir + "/Art/Lighting";
        private const string CharMatsDir = RootDir + "/Art/Materials/Characters";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private enum SurfaceType
        {
            FaceSkin,
            BodySkin,
            EyeIris,
            EyeWhite,
            EyeHighlight,
            FaceOverlay,
            Hair,
            Cloth,
            MetalAccent
        }

        private struct RampBand
        {
            public float Pos;
            public Color Col;
            public RampBand(float pos, Color col) { Pos = pos; Col = col; }
        }

        private struct CharacterPalette
        {
            public string Key;
            public Color RimAccent;
            public Color OutlineHair;
            public Color OutlineCloth;
            public Texture2D HairRamp;
            public Texture2D ClothRamp;
        }

        private struct BiomeToneSpec
        {
            public string ScenePath;
            public string ProfileFileName;
            public string SkyMatName;
            public Vector3 SunEuler;
            public Color SunColor;
            public float SunIntensity;
            public Color SkyAmbient;
            public Color EquatorAmbient;
            public Color GroundAmbient;
            public Color FogColor;
            public float FogDensity;
            // Skybox overrides
            public Color SkyZenith;
            public Color SkyMid;
            public Color SkyHorizon;
            public Color SkyGround;
            public Color SkySunCore;
            public Color SkySunHalo;
            public Color SkyCloudColor;
            public float SkyCloudOpacity;
            public float SkyCloudSpeed;
            // URP Volume overrides
            public float PostExposure;
            public float Contrast;
            public float Saturation;
            public Color ColorFilter;
            public Color SplitShadows;
            public Color SplitHighlights;
            public float SplitBalance;
            public float BloomThreshold;
            public float BloomIntensity;
            public float BloomScatter;
            public Color VignetteColor;
            public float VignetteIntensity;
        }

        [MenuItem("Jungle Momentum/Section 1/Apply ZZZ Poiyomi NPR & Biome Tone Polish")]
        public static void RunMenu() => ApplySection1();

        [CliCommand("polish-section1-shaders", "Apply Section 1 ZZZ Poiyomi NPR material polish (per-character ramps, shadow-free face lighting, dual-band hair, eye pop, clean outlines, rim contrast), per-biome URP Volume & lighting harmony, matte environment balance, and re-lock all Poiyomi materials", MainThreadRequired = true)]
        public static string ApplySection1()
        {
            EnsureFolder(RampsDir);
            EnsureFolder(LightingDir);

            // 1. Author crisp 2-3 band PNG color ramp textures per character & surface type
            Texture2D faceSkinRamp = CreateRampTexture("Ramp_FaceSkin_Warm",
                new RampBand(0.00f, Hex("#F4C8C0")),
                new RampBand(0.24f, Hex("#F6CEC6")),
                new RampBand(0.42f, Hex("#FCE4DC")),
                new RampBand(0.56f, Hex("#FFFDFB")),
                new RampBand(1.00f, Hex("#FFFFFF")));

            Texture2D bodySkinRamp = CreateRampTexture("Ramp_BodySkin_Warm",
                new RampBand(0.00f, Hex("#DFB4BC")),
                new RampBand(0.20f, Hex("#E3B9C0")),
                new RampBand(0.26f, Hex("#F3C7C0")),
                new RampBand(0.47f, Hex("#F5CBC3")),
                new RampBand(0.54f, Hex("#FFFDFB")),
                new RampBand(1.00f, Hex("#FFFFFF")));

            Texture2D eyeRamp = CreateRampTexture("Ramp_Eye_Illustrative",
                new RampBand(0.00f, Hex("#DCE3F5")),
                new RampBand(0.32f, Hex("#E8EEFA")),
                new RampBand(0.52f, Hex("#FFFFFF")),
                new RampBand(1.00f, Hex("#FFFFFF")));

            Texture2D metalRamp = CreateRampTexture("Ramp_MetalAccent_Graphic",
                new RampBand(0.00f, Hex("#4C5470")),
                new RampBand(0.23f, Hex("#525B78")),
                new RampBand(0.27f, Hex("#9BA5BE")),
                new RampBand(0.53f, Hex("#A8B2CA")),
                new RampBand(0.56f, Hex("#FFFFFF")),
                new RampBand(1.00f, Hex("#FFFFFF")));

            var palettes = new Dictionary<string, CharacterPalette>(StringComparer.OrdinalIgnoreCase)
            {
                ["solana"] = new CharacterPalette
                {
                    Key = "solana",
                    RimAccent = Hex("#FFD44D"),
                    OutlineHair = Hex("#38344A"),
                    OutlineCloth = Hex("#1A1C2A"),
                    HairRamp = CreateRampTexture("Ramp_Solana_Hair",
                        new RampBand(0.00f, Hex("#7C82AD")),
                        new RampBand(0.20f, Hex("#8389B5")),
                        new RampBand(0.25f, Hex("#AEB3D6")),
                        new RampBand(0.47f, Hex("#B6BBE0")),
                        new RampBand(0.52f, Hex("#FFFFFF")),
                        new RampBand(1.00f, Hex("#FFFFFF"))),
                    ClothRamp = CreateRampTexture("Ramp_Solana_Cloth",
                        new RampBand(0.00f, Hex("#5B6588")),
                        new RampBand(0.20f, Hex("#626C90")),
                        new RampBand(0.25f, Hex("#8A95B8")),
                        new RampBand(0.48f, Hex("#939EC0")),
                        new RampBand(0.52f, Hex("#FFFDF8")),
                        new RampBand(1.00f, Hex("#FFFFFF")))
                },
                ["kora"] = new CharacterPalette
                {
                    Key = "kora",
                    RimAccent = Hex("#38EBFF"),
                    OutlineHair = Hex("#362430"),
                    OutlineCloth = Hex("#1B242B"),
                    HairRamp = CreateRampTexture("Ramp_Kora_Hair",
                        new RampBand(0.00f, Hex("#6B4E62")),
                        new RampBand(0.20f, Hex("#73556A")),
                        new RampBand(0.25f, Hex("#9E7F8E")),
                        new RampBand(0.47f, Hex("#A88A98")),
                        new RampBand(0.52f, Hex("#FFFBF6")),
                        new RampBand(1.00f, Hex("#FFFFFF"))),
                    ClothRamp = CreateRampTexture("Ramp_Kora_Cloth",
                        new RampBand(0.00f, Hex("#58617D")),
                        new RampBand(0.20f, Hex("#606A86")),
                        new RampBand(0.25f, Hex("#869CAE")),
                        new RampBand(0.48f, Hex("#8FA4B6")),
                        new RampBand(0.52f, Hex("#FFFDF6")),
                        new RampBand(1.00f, Hex("#FFFFFF")))
                },
                ["vexa"] = new CharacterPalette
                {
                    Key = "vexa",
                    RimAccent = Hex("#FF4796"),
                    OutlineHair = Hex("#421E3A"),
                    OutlineCloth = Hex("#22162A"),
                    HairRamp = CreateRampTexture("Ramp_Vexa_Hair",
                        new RampBand(0.00f, Hex("#733D6B")),
                        new RampBand(0.20f, Hex("#7C4473")),
                        new RampBand(0.25f, Hex("#B86C96")),
                        new RampBand(0.47f, Hex("#C477A2")),
                        new RampBand(0.52f, Hex("#FFF8FA")),
                        new RampBand(1.00f, Hex("#FFFFFF"))),
                    ClothRamp = CreateRampTexture("Ramp_Vexa_Cloth",
                        new RampBand(0.00f, Hex("#5B4774")),
                        new RampBand(0.20f, Hex("#634F7C")),
                        new RampBand(0.25f, Hex("#9074A4")),
                        new RampBand(0.48f, Hex("#9B7FAF")),
                        new RampBand(0.52f, Hex("#FFF9FB")),
                        new RampBand(1.00f, Hex("#FFFFFF")))
                },
                ["lumi"] = new CharacterPalette
                {
                    Key = "lumi",
                    RimAccent = Hex("#D6FF3D"),
                    OutlineHair = Hex("#42202E"),
                    OutlineCloth = Hex("#19262E"),
                    HairRamp = CreateRampTexture("Ramp_Lumi_Hair",
                        new RampBand(0.00f, Hex("#74415E")),
                        new RampBand(0.20f, Hex("#7D4966")),
                        new RampBand(0.25f, Hex("#AF6E82")),
                        new RampBand(0.47f, Hex("#BA788C")),
                        new RampBand(0.52f, Hex("#FFF9F5")),
                        new RampBand(1.00f, Hex("#FFFFFF"))),
                    ClothRamp = CreateRampTexture("Ramp_Lumi_Cloth",
                        new RampBand(0.00f, Hex("#526884")),
                        new RampBand(0.20f, Hex("#5A718E")),
                        new RampBand(0.25f, Hex("#829DB6")),
                        new RampBand(0.48f, Hex("#8CA8C0")),
                        new RampBand(0.52f, Hex("#FBFDF9")),
                        new RampBand(1.00f, Hex("#FFFFFF")))
                }
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 2. Collect all Poiyomi materials across Characters + Accessories
            List<Material> allPoiMats = CollectAllPoiyomiMaterials();
            if (allPoiMats.Count == 0)
                throw new InvalidOperationException("No Poiyomi materials found under Assets/_JungleMomentum/Art/Materials.");

            // Unlock all Poiyomi materials cleanly so we edit the live '.poiyomi/Poiyomi Toon URP' shader
            ShaderOptimizer.UnlockMaterials(allPoiMats, ShaderOptimizer.ProgressBar.None);
            AssetDatabase.SaveAssets();

            Shader poiShader = Shader.Find(".poiyomi/Poiyomi Toon URP");
            if (poiShader == null)
                throw new InvalidOperationException("Could not find '.poiyomi/Poiyomi Toon URP' shader.");

            Texture2D hairMatcap = LoadFirstHairMatcap();

            // 3. Apply refined ZZZ NPR shader configuration to every Poiyomi material
            int polishedCount = 0;
            foreach (Material mat in allPoiMats)
            {
                if (mat == null) continue;
                if (mat.shader != poiShader)
                    mat.shader = poiShader;

                string charKey = DetectCharacterKey(mat);
                if (!palettes.TryGetValue(charKey, out CharacterPalette pal))
                    pal = palettes["solana"];

                SurfaceType surface = ClassifySurface(mat.name);
                ApplyZzzPoiyomiPreset(mat, surface, pal, faceSkinRamp, bodySkinRamp, eyeRamp, metalRamp, hairMatcap);
                EditorUtility.SetDirty(mat);
                polishedCount++;
            }

            AssetDatabase.SaveAssets();

            // 4. Re-lock ALL Poiyomi materials via Thry ShaderOptimizer
            ShaderOptimizer.LockMaterials(allPoiMats, ShaderOptimizer.ProgressBar.None);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int lockedCheck = 0;
            int unlockedCheck = 0;
            foreach (Material mat in allPoiMats)
            {
                if (mat == null || mat.shader == null) continue;
                bool isLocked = mat.shader.name.StartsWith("Hidden/Locked/", StringComparison.OrdinalIgnoreCase)
                                || (mat.HasProperty("_ShaderOptimizerEnabled") && Mathf.RoundToInt(mat.GetFloat("_ShaderOptimizerEnabled")) == 1);
                if (isLocked) lockedCheck++; else unlockedCheck++;
            }

            // 5. De-plasticize environment materials so stones, bark & foliage read matte-illustrated beside Poiyomi characters
            int envMatsRefined = HarmonizeEnvironmentMaterialSmoothness();

            // 6. Harmonize per-biome lighting, skyboxes, fog, and dedicated URP Global Volume profiles across all 5 scenes
            var biomeSpecs = BuildBiomeToneSpecs();
            foreach (BiomeToneSpec spec in biomeSpecs)
            {
                ApplyBiomeToneToScene(spec);
            }

            // Return cleanly to JungleHub
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string report =
                $"Section 1 ZZZ Poiyomi NPR & Biome Tone Polish complete!\n" +
                $"- Authored 12 crisp 2-3 band PNG color ramps in {RampsDir}\n" +
                $"- Polished Poiyomi materials: {polishedCount} (Locked={lockedCheck}, Unlocked={unlockedCheck})\n" +
                $"- Shadow-free anime face lighting (View Direction + zero cast shadows, no .vrm edits), dual-frequency anisotropic hair highlights, jewel-like eye pop, distance-scaled outlines, and animated spring-load directional rims applied.\n" +
                $"- Environment materials matte-balanced: {envMatsRefined}\n" +
                $"- Dedicated per-biome URP VolumeProfiles, Skyboxes, Directional Sunlight & Fog harmonized across JungleHub + all 4 routes.";
            Debug.Log(report);
            return report;
        }

        [CliCommand("lock-all-poiyomi", "Lock all Poiyomi materials across the project and report exact locked/unlocked counts", MainThreadRequired = true)]
        public static string LockAllPoiyomiMaterialsCommand()
        {
            List<Material> allPoiMats = CollectAllPoiyomiMaterials();
            // Also scan all 5 scenes for any referenced Poiyomi material outside Art/Materials
            var extraSet = new HashSet<Material>(allPoiMats);
            string[] scenes = { HubScenePath, SolanaRoutePath, KoraRoutePath, VexaRoutePath, LumiRoutePath };
            string origScene = SceneManager.GetActiveScene().path;

            foreach (string sp in scenes)
            {
                EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m != null && IsPoiyomiMaterial(m) && AssetDatabase.Contains(m))
                            extraSet.Add(m);
                    }
                }
            }

            if (!string.IsNullOrEmpty(origScene) && File.Exists(origScene))
                EditorSceneManager.OpenScene(origScene, OpenSceneMode.Single);

            var finalList = new List<Material>(extraSet);
            var toLock = new List<Material>();
            foreach (Material m in finalList)
            {
                if (!IsMaterialLocked(m))
                    toLock.Add(m);
            }

            if (toLock.Count > 0)
            {
                ShaderOptimizer.LockMaterials(toLock, ShaderOptimizer.ProgressBar.None);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            int locked = 0;
            int unlocked = 0;
            var unlockedNames = new List<string>();
            foreach (Material m in finalList)
            {
                if (IsMaterialLocked(m)) locked++;
                else { unlocked++; unlockedNames.Add(AssetDatabase.GetAssetPath(m)); }
            }

            string msg = $"Poiyomi Lock Audit: Total={finalList.Count}, Locked={locked}, Unlocked={unlocked}";
            if (unlockedNames.Count > 0)
                msg += "\nUnlocked: " + string.Join(", ", unlockedNames);
            Debug.Log(msg);
            if (unlocked > 0)
                throw new InvalidOperationException(msg);
            return msg;
        }

        // =========================================================================
        // POIYOMI MATERIAL CONFIGURATION
        // =========================================================================

        private static void ApplyZzzPoiyomiPreset(
            Material mat,
            SurfaceType surface,
            CharacterPalette pal,
            Texture2D faceSkinRamp,
            Texture2D bodySkinRamp,
            Texture2D eyeRamp,
            Texture2D metalRamp,
            Texture2D hairMatcap)
        {
            // Keep existing _MainTex, _Color, _BumpMap, _Cull, _Mode, _Cutoff, renderQueue intact!
            // Reset shading keywords cleanly
            mat.DisableKeyword("_LIGHTINGMODE_MULTILAYER_MATH");
            mat.DisableKeyword("_LIGHTINGMODE_WRAPPED");
            mat.DisableKeyword("_LIGHTINGMODE_SKIN");
            mat.DisableKeyword("_LIGHTINGMODE_SHADEMAP");
            mat.DisableKeyword("_LIGHTINGMODE_FLAT");
            mat.DisableKeyword("_LIGHTINGMODE_REALISTIC");
            mat.DisableKeyword("_LIGHTINGMODE_CLOTH");
            mat.DisableKeyword("_LIGHTINGMODE_SDF");
            mat.DisableKeyword("POI_ANISOTROPICS");
            mat.DisableKeyword("POI_STYLIZED_StylizedSpecular");
            mat.DisableKeyword("_STYLIZEDREFLECTIONMODE_LILTOON");
            mat.DisableKeyword("POI_MATCAP0");
            mat.DisableKeyword("_EMISSION");

            // Enable TextureRamp 2-3 band shading across all surfaces
            mat.SetFloat("_ShadingEnabled", 1f);
            mat.EnableKeyword("VIGNETTE_MASKED");
            mat.SetFloat("_LightingMode", 0f);
            mat.EnableKeyword("_LIGHTINGMODE_TEXTURERAMP");
            mat.SetFloat("_ToonRampCount", 1f);
            mat.SetFloat("_ShadowOffset", 0f);
            mat.SetColor("_LightingShadowColor", Color.white);

            // Global color-preserving lighting caps
            mat.SetFloat("_LightingColorMode", 0f);
            mat.SetFloat("_LightingMapMode", 0f);
            mat.SetFloat("_LightingCapEnabled", 1f);
            mat.SetFloat("_LightingCap", 1.18f);
            mat.SetFloat("_LightingCapLuminance", 0.35f);
            mat.SetFloat("_LightingAdditiveEnable", 1f);
            mat.SetFloat("_LightingAdditiveLimited", 1f);
            mat.SetFloat("_LightingAdditiveLimit", 1.0f);
            mat.SetFloat("_LightingCleanCastedShadows", 1f);
            mat.SetFloat("_LightingShadowSoftness", 0.25f);

            // Reset optional modules before per-surface config
            mat.SetFloat("_EnableAniso", 0f);
            mat.SetFloat("_MatcapEnable", 0f);
            mat.SetFloat("_StylizedSpecular", 0f);
            mat.SetFloat("_EnableEmission", 0f);
            mat.SetFloat("_EnableRimLighting", 0f);
            mat.SetFloat("_EnableOutlines", 0f);
            mat.SetFloat("_EnableOutlinesRenderFeature", 0f);
            mat.SetShaderPassEnabled("Outline", false);
            mat.SetFloat("_LightingDirectionMode", 0f); // Default Poi Custom (tracks world sun)
            mat.SetFloat("_LightingViewDirOffsetPitch", 0f);
            mat.SetFloat("_LightingViewDirOffsetYaw", 0f);

            switch (surface)
            {
                case SurfaceType.FaceSkin:
                    // Shadow-free anime face lighting (material-only: View Direction + soft warm face ramp, zero self-shadows!)
                    mat.SetTexture("_ToonRamp", faceSkinRamp);
                    mat.SetFloat("_ShadowOffset", 0.14f);
                    mat.SetFloat("_LightingDirectionMode", 5f); // View Direction
                    mat.SetFloat("_LightingViewDirOffsetPitch", 14f);
                    mat.SetFloat("_LightingViewDirOffsetYaw", -16f);
                    mat.SetFloat("_LightingCastedShadows", 0f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.80f);
                    mat.SetFloat("_BumpScale", 0f);

                    ConfigureDirectionalRim(mat, Color.Lerp(Color.white, pal.RimAccent, 0.18f), strength: 0.12f, width: 0.28f, blur: 0.44f, brightness: 1.04f, shadowMaskStr: 0.30f);
                    ConfigureCleanOutline(mat, width: 0.08f, color: Hex("#5E3A36"), tintMix: 0.65f, fixWidth: 0.42f, maxDist: 7.5f, distanceFade: true);
                    break;

                case SurfaceType.BodySkin:
                    mat.SetTexture("_ToonRamp", bodySkinRamp);
                    mat.SetFloat("_ShadowOffset", 0.06f);
                    mat.SetFloat("_LightingCastedShadows", 0.22f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0.20f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.66f);
                    if (mat.GetTexture("_BumpMap") != null) mat.SetFloat("_BumpScale", 0.35f);

                    ConfigureDirectionalRim(mat, Color.Lerp(Color.white, pal.RimAccent, 0.24f), strength: 0.18f, width: 0.34f, blur: 0.34f, brightness: 1.06f, shadowMaskStr: 0.45f);
                    ConfigureCleanOutline(mat, width: 0.15f, color: Hex("#543436"), tintMix: 0.60f, fixWidth: 0.48f, maxDist: 10f, distanceFade: false);
                    break;

                case SurfaceType.EyeIris:
                    // Jewel-like anime iris catching bright illustrative light from every angle
                    mat.SetTexture("_ToonRamp", eyeRamp);
                    mat.SetFloat("_ShadowOffset", 0.20f);
                    mat.SetFloat("_LightingDirectionMode", 5f);
                    mat.SetFloat("_LightingViewDirOffsetPitch", 10f);
                    mat.SetFloat("_LightingViewDirOffsetYaw", -12f);
                    mat.SetFloat("_LightingCastedShadows", 0f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.90f);

                    // Subtle inner iris glow + crisp illustrative specular catchlight
                    mat.SetFloat("_EnableEmission", 1f);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetFloat("_EmissionBaseColorAsMap", 1f);
                    mat.SetColor("_EmissionColor", Color.white);
                    mat.SetFloat("_EmissionStrength", 0.09f);

                    mat.SetFloat("_StylizedSpecular", 1f);
                    mat.EnableKeyword("POI_STYLIZED_StylizedSpecular");
                    mat.SetFloat("_StylizedReflectionMode", 0f);
                    mat.EnableKeyword("_STYLIZEDREFLECTIONMODE_UNITYCHAN");
                    mat.SetFloat("_Is_SpecularToHighColor", 0f);
                    mat.SetFloat("_Is_BlendAddToHiColor", 1f); // Add
                    mat.SetColor("_HighColor", new Color(1f, 0.99f, 0.97f, 1f));
                    mat.SetFloat("_StylizedSpecularStrength", 0.42f);
                    mat.SetFloat("_HighColor_Power", 0.15f);
                    mat.SetFloat("_StylizedSpecularFeather", 0.04f);
                    mat.SetFloat("_Layer1Strength", 0.85f);
                    mat.SetFloat("_StylizedSpecularIgnoreShadow", 1f);
                    mat.SetFloat("_SSIgnoreCastedShadows", 1f);
                    break;

                case SurfaceType.EyeWhite:
                    mat.SetTexture("_ToonRamp", eyeRamp);
                    mat.SetFloat("_ShadowOffset", 0.25f);
                    mat.SetFloat("_LightingDirectionMode", 5f);
                    mat.SetFloat("_LightingViewDirOffsetPitch", 10f);
                    mat.SetFloat("_LightingViewDirOffsetYaw", -10f);
                    mat.SetFloat("_LightingCastedShadows", 0f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.93f);
                    break;

                case SurfaceType.EyeHighlight:
                    mat.SetTexture("_ToonRamp", eyeRamp);
                    mat.SetFloat("_LightingDirectionMode", 5f);
                    mat.SetFloat("_LightingCastedShadows", 0f);
                    mat.SetFloat("_LightingMinLightBrightness", 1.0f);
                    mat.SetFloat("_EnableEmission", 1f);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetFloat("_EmissionBaseColorAsMap", 1f);
                    mat.SetColor("_EmissionColor", Color.white);
                    mat.SetFloat("_EmissionStrength", 0.36f);
                    break;

                case SurfaceType.FaceOverlay:
                    // Crisp brows, eyelashes, eyeline, mouth — shadow-free & never outlined
                    mat.SetTexture("_ToonRamp", faceSkinRamp);
                    mat.SetFloat("_ShadowOffset", 0.12f);
                    mat.SetFloat("_LightingDirectionMode", 5f);
                    mat.SetFloat("_LightingViewDirOffsetPitch", 14f);
                    mat.SetFloat("_LightingViewDirOffsetYaw", -16f);
                    mat.SetFloat("_LightingCastedShadows", 0f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.78f);
                    break;

                case SurfaceType.Hair:
                    mat.SetTexture("_ToonRamp", pal.HairRamp);
                    mat.SetFloat("_ShadowOffset", 0.02f);
                    mat.SetFloat("_LightingCastedShadows", 0.36f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0.25f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.48f);

                    // Dual-frequency anisotropic anime hair highlights:
                    // Band 0 = sharp high-frequency primary illustration halo
                    // Band 1 = wider low-frequency secondary sheen band tinted gently toward character accent
                    mat.SetFloat("_EnableAniso", 1f);
                    mat.EnableKeyword("POI_ANISOTROPICS");
                    mat.SetFloat("_AnisoAdd", 0.80f);
                    mat.SetFloat("_AnisoHideInShadow", 0.42f);
                    mat.SetFloat("_AnisoUseLightColor", 0.65f);
                    mat.SetFloat("_AnisoUseBaseColor", 0.32f);

                    mat.SetFloat("_Aniso0Power", 0.44f);
                    mat.SetFloat("_Aniso0Strength", 0.62f);
                    mat.SetFloat("_Aniso0Offset", 0.08f);
                    mat.SetColor("_Aniso0Tint", new Color(1f, 0.99f, 0.96f, 1f));
                    mat.SetFloat("_Aniso0ToonMode", 1f);
                    mat.SetFloat("_Aniso0Edge", 0.58f);
                    mat.SetFloat("_Aniso0Blur", 0.04f);

                    mat.SetFloat("_Aniso1Power", 0.16f);
                    mat.SetFloat("_Aniso1Strength", 0.28f);
                    mat.SetFloat("_Aniso1Offset", -0.15f);
                    mat.SetColor("_Aniso1Tint", Color.Lerp(Color.white, pal.RimAccent, 0.30f));
                    mat.SetFloat("_Aniso1ToonMode", 1f);
                    mat.SetFloat("_Aniso1Edge", 0.50f);
                    mat.SetFloat("_Aniso1Blur", 0.16f);

                    if (hairMatcap != null)
                    {
                        mat.SetFloat("_MatcapEnable", 1f);
                        mat.EnableKeyword("POI_MATCAP0");
                        mat.SetTexture("_Matcap", hairMatcap);
                        mat.SetColor("_MatcapColor", new Color(1f, 0.99f, 0.97f, 1f));
                        mat.SetFloat("_MatcapReplace", 0f);
                        mat.SetFloat("_MatcapAdd", 0.12f);
                        mat.SetFloat("_MatcapIntensity", 0.48f);
                        mat.SetFloat("_MatcapBaseColorMix", 0.42f);
                    }

                    ConfigureDirectionalRim(mat, Color.Lerp(Color.white, pal.RimAccent, 0.30f), strength: 0.24f, width: 0.35f, blur: 0.26f, brightness: 1.12f, shadowMaskStr: 0.50f);
                    ConfigureCleanOutline(mat, width: 0.18f, color: pal.OutlineHair, tintMix: 0.78f, fixWidth: 0.50f, maxDist: 11f, distanceFade: false);
                    break;

                case SurfaceType.MetalAccent:
                    // Sharp graphic highlights for gold cross, headband gold, cowbell, buckles, glossy footwear trim
                    mat.SetTexture("_ToonRamp", metalRamp);
                    mat.SetFloat("_ShadowOffset", 0.00f);
                    mat.SetFloat("_LightingCastedShadows", 0.42f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0.30f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.42f);

                    mat.SetFloat("_StylizedSpecular", 1f);
                    mat.EnableKeyword("POI_STYLIZED_StylizedSpecular");
                    mat.SetFloat("_StylizedReflectionMode", 0f);
                    mat.EnableKeyword("_STYLIZEDREFLECTIONMODE_UNITYCHAN");
                    mat.SetFloat("_Is_SpecularToHighColor", 0f);
                    mat.SetFloat("_Is_BlendAddToHiColor", 1f); // Add
                    mat.SetColor("_HighColor", Color.Lerp(Color.white, pal.RimAccent, 0.32f));
                    mat.SetFloat("_StylizedSpecularStrength", 0.78f);
                    mat.SetFloat("_UseLightColor", 1f);
                    mat.SetFloat("_HighColor_Power", 0.25f);
                    mat.SetFloat("_StylizedSpecularFeather", 0.035f);
                    mat.SetFloat("_Layer1Strength", 0.90f);
                    mat.SetFloat("_Layer2Size", 0.42f);
                    mat.SetFloat("_StylizedSpecular2Feather", 0.12f);
                    mat.SetFloat("_Layer2Strength", 0.28f);

                    ConfigureDirectionalRim(mat, Color.Lerp(Color.white, pal.RimAccent, 0.40f), strength: 0.30f, width: 0.36f, blur: 0.20f, brightness: 1.18f, shadowMaskStr: 0.55f);
                    ConfigureCleanOutline(mat, width: 0.16f, color: pal.OutlineCloth, tintMix: 0.55f, fixWidth: 0.48f, maxDist: 10f, distanceFade: false);
                    break;

                default: // SurfaceType.Cloth
                    // Matte-stylized cloth with clean cool-shifted shadows (zero muddy grey!)
                    mat.SetTexture("_ToonRamp", pal.ClothRamp);
                    mat.SetFloat("_ShadowOffset", 0.00f);
                    mat.SetFloat("_LightingCastedShadows", 0.44f);
                    mat.SetFloat("_LightingIndirectUsesNormals", 0.22f);
                    mat.SetFloat("_LightingMinLightBrightness", 0.44f);

                    bool isVeil = mat.name.IndexOf("veil", StringComparison.OrdinalIgnoreCase) >= 0;
                    ConfigureDirectionalRim(mat, Color.Lerp(Color.white, pal.RimAccent, 0.28f),
                        strength: isVeil ? 0.16f : 0.24f,
                        width: isVeil ? 0.28f : 0.36f,
                        blur: 0.28f,
                        brightness: 1.10f,
                        shadowMaskStr: 0.52f);
                    ConfigureCleanOutline(mat, width: isVeil ? 0.18f : 0.23f, color: pal.OutlineCloth, tintMix: 0.58f, fixWidth: 0.52f, maxDist: 12f, distanceFade: false);
                    break;
            }
        }

        private static void ConfigureDirectionalRim(
            Material mat,
            Color rimColor,
            float strength,
            float width,
            float blur,
            float brightness,
            float shadowMaskStr)
        {
            mat.SetFloat("_EnableRimLighting", 1f);
            mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            mat.SetFloat("_RimStyle", 0f);
            mat.EnableKeyword("_RIMSTYLE_POIYOMI");
            mat.SetColor("_RimLightColor", rimColor);
            mat.SetFloat("_RimPoiBlendMode", 0f); // Add
            mat.SetFloat("_RimBlendStrength", 1f);
            mat.SetFloat("_RimBaseColorMix", 0.14f);
            mat.SetFloat("_RimBrightness", brightness);
            mat.SetFloat("_RimStrength", strength);
            mat.SetFloat("_RimWidth", width);
            mat.SetFloat("_RimBlur", blur);
            mat.SetFloat("_RimPower", 1.15f);

            // Directional light-side rim masking so rim highlights read cleanly against shadowed temple walls
            mat.SetFloat("_RimShadowToggle", 1f);
            mat.SetFloat("_RimShadowMaskRampType", 0f);
            mat.SetFloat("_RimShadowMaskInvert", 0f);
            mat.SetFloat("_RimShadowMaskStrength", shadowMaskStr);
            mat.SetFloat("_RimShadowWidth", 0.18f);

            // Tag runtime-driven rim properties as animated so VrmCharacterRig._SpringLoad rim boost persists after locking!
            mat.SetOverrideTag("_RimLightColorAnimated", "1");
            mat.SetOverrideTag("_RimStrengthAnimated", "1");
            mat.SetOverrideTag("_RimWidthAnimated", "1");
            mat.SetOverrideTag("_RimBrightnessAnimated", "1");
        }

        private static void ConfigureCleanOutline(
            Material mat,
            float width,
            Color color,
            float tintMix,
            float fixWidth,
            float maxDist,
            bool distanceFade)
        {
            mat.SetFloat("_EnableOutlines", 1f);
            mat.SetFloat("_EnableOutlinesRenderFeature", 0f);
            mat.SetShaderPassEnabled("Outline", true);
            mat.SetFloat("_OutlineExpansionMode", 1f);
            mat.SetFloat("_OutlineSpace", 0f);
            mat.SetFloat("_LineWidth", width);
            mat.SetColor("_LineColor", color);
            mat.SetFloat("_OutlineTintMix", tintMix);
            mat.SetFloat("_OutlineFixedSize", 1f);
            mat.SetFloat("_OutlineFixWidth", fixWidth);
            mat.SetFloat("_OutlinesMaxDistance", maxDist);
            mat.SetFloat("_OutlineLit", 1f);
            mat.SetFloat("_OutlineShadowStrength", 0.15f);

            if (distanceFade)
            {
                mat.SetFloat("_OutlineAlphaDistanceFade", 1f);
                mat.SetFloat("_OutlineAlphaDistanceFadeType", 1f);
                mat.SetFloat("_OutlineAlphaDistanceFadeMin", 5.5f);
                mat.SetFloat("_OutlineAlphaDistanceFadeMax", 16.0f);
                mat.SetFloat("_OutlineAlphaDistanceFadeMinAlpha", 1.0f);
                mat.SetFloat("_OutlineAlphaDistanceFadeMaxAlpha", 0.20f);
            }
            else
            {
                mat.SetFloat("_OutlineAlphaDistanceFade", 0f);
            }
        }

        private static SurfaceType ClassifySurface(string matName)
        {
            string n = matName.ToLowerInvariant();
            if (n.Contains("eyehighlight")) return SurfaceType.EyeHighlight;
            if (n.Contains("eyeiris")) return SurfaceType.EyeIris;
            if (n.Contains("eyewhite")) return SurfaceType.EyeWhite;
            if (n.Contains("facebrow") || n.Contains("eyelash") || n.Contains("eyeline") || n.Contains("facemouth"))
                return SurfaceType.FaceOverlay;
            if (n.Contains("face_00_skin") || (n.Contains("face") && n.Contains("skin")))
                return SurfaceType.FaceSkin;
            if ((n.Contains("body") && n.Contains("skin")) || n.Contains("innerear") || n.Contains("koracream") || n.Contains("koraespresso"))
                return SurfaceType.BodySkin;
            if (n.Contains("hair"))
                return SurfaceType.Hair;
            if (n.Contains("crossgold") || n.Contains("goldbell") || n.Contains("headbandgold") ||
                n.Contains("hornpale") || n.Contains("shoes") || n.Contains("accentlime") ||
                n.Contains("accessory_tie"))
                return SurfaceType.MetalAccent;
            return SurfaceType.Cloth;
        }

        private static string DetectCharacterKey(Material mat)
        {
            string path = AssetDatabase.GetAssetPath(mat).ToLowerInvariant();
            string name = mat.name.ToLowerInvariant();
            if (path.Contains("/kora/") || name.Contains("kora")) return "kora";
            if (path.Contains("/vexa/") || name.Contains("vexa")) return "vexa";
            if (path.Contains("/lumi/") || name.Contains("lumi")) return "lumi";
            return "solana";
        }

        // =========================================================================
        // RAMP TEXTURE GENERATION
        // =========================================================================

        private static Texture2D CreateRampTexture(string fileName, params RampBand[] bands)
        {
            const int width = 512;
            const int height = 4;
            string assetPath = $"{RampsDir}/{fileName}.png";

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                Color col = EvaluateRamp(bands, u);
                for (int y = 0; y < height; y++)
                    tex.SetPixel(x, y, col);
            }
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Color EvaluateRamp(RampBand[] bands, float u)
        {
            if (bands == null || bands.Length == 0) return Color.white;
            if (u <= bands[0].Pos) return bands[0].Col;
            for (int i = 0; i < bands.Length - 1; i++)
            {
                if (u <= bands[i + 1].Pos)
                {
                    float span = Mathf.Max(1e-5f, bands[i + 1].Pos - bands[i].Pos);
                    float t = Mathf.Clamp01((u - bands[i].Pos) / span);
                    t = t * t * (3f - 2f * t);
                    return Color.Lerp(bands[i].Col, bands[i + 1].Col, t);
                }
            }
            return bands[bands.Length - 1].Col;
        }

        // =========================================================================
        // MATTE ENVIRONMENT HARMONIZATION & PER-BIOME TONE
        // =========================================================================

        private static int HarmonizeEnvironmentMaterialSmoothness()
        {
            int count = 0;
            string[] searchDirs =
            {
                RootDir + "/Art/Materials/Hub",
                RootDir + "/Art/Materials/Temple",
                RootDir + "/Art/Materials/Phase4",
                RootDir + "/Art/Materials/Phase5Env",
                "Assets/AssetPacks-FS/Ruins1_AP4/Materials",
                "Assets/AssetPacks-FS/StarterNaturePack"
            };

            foreach (string dir in searchDirs)
            {
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null || m.shader == null) continue;
                    if (IsPoiyomiMaterial(m)) continue;

                    string sh = m.shader.name;
                    string n = m.name.ToLowerInvariant();
                    // Never disturb water, sky, shockwave, or glowing portal/finish/pole materials
                    if (sh.Contains("Water") || sh.Contains("Sky") || n.Contains("water") || n.Contains("veil") ||
                        n.Contains("glow") || n.Contains("finish") || n.Contains("pole") || n.Contains("gate") ||
                        n.Contains("shockwave") || n.Contains("portal"))
                        continue;

                    bool modified = false;
                    if (sh.Contains("StylizedTempleStoneURP"))
                    {
                        bool isChute = n.Contains("chute") || n.Contains("slide") || n.Contains("ramp");
                        float maxSmooth = isChute ? 0.30f : 0.18f;
                        if (m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") > maxSmooth)
                        {
                            m.SetFloat("_Smoothness", maxSmooth);
                            modified = true;
                        }
                        if (m.HasProperty("_RimStrength"))
                        {
                            m.SetFloat("_RimStrength", isChute ? 0.11f : 0.07f);
                            modified = true;
                        }
                    }
                    else if (sh.Contains("Universal Render Pipeline/Lit") || sh.Contains("Simple Lit"))
                    {
                        if (m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") > 0.22f)
                        {
                            m.SetFloat("_Smoothness", 0.18f);
                            modified = true;
                        }
                        if (m.HasProperty("_SpecularHighlights") && (n.Contains("leaf") || n.Contains("leaves") || n.Contains("bush") || n.Contains("grass") || n.Contains("bark") || n.Contains("trunk") || n.Contains("tree")))
                        {
                            m.SetFloat("_Smoothness", 0.08f);
                            modified = true;
                        }
                    }

                    if (modified)
                    {
                        EditorUtility.SetDirty(m);
                        count++;
                    }
                }
            }

            return count;
        }

        private static BiomeToneSpec[] BuildBiomeToneSpecs()
        {
            return new[]
            {
                new BiomeToneSpec
                {
                    ScenePath = HubScenePath,
                    ProfileFileName = "Vol_JungleHub",
                    SkyMatName = "Sky_JungleHub",
                    SunEuler = new Vector3(44f, -32f, 0f),
                    SunColor = Hex("#FFF3D8"),
                    SunIntensity = 1.44f,
                    SkyAmbient = Hex("#6CB4E2"),
                    EquatorAmbient = Hex("#4B746B"),
                    GroundAmbient = Hex("#2E3B35"),
                    FogColor = Hex("#8AD0DC"),
                    FogDensity = 0.0014f,
                    SkyZenith = Hex("#1A6CD8"),
                    SkyMid = Hex("#5CC0FF"),
                    SkyHorizon = Hex("#FFE9BF"),
                    SkyGround = Hex("#2F6470"),
                    SkySunCore = Hex("#FFFBE6"),
                    SkySunHalo = Hex("#FFBE62"),
                    SkyCloudColor = Hex("#FFFBF2"),
                    SkyCloudOpacity = 0.62f,
                    SkyCloudSpeed = 0.011f,
                    PostExposure = 0.05f,
                    Contrast = 9f,
                    Saturation = 13f,
                    ColorFilter = Hex("#FFFDF8"),
                    SplitShadows = Hex("#4E6B94"),
                    SplitHighlights = Hex("#FFE8BE"),
                    SplitBalance = 8f,
                    BloomThreshold = 1.08f,
                    BloomIntensity = 0.42f,
                    BloomScatter = 0.64f,
                    VignetteColor = Hex("#101A28"),
                    VignetteIntensity = 0.13f
                },
                new BiomeToneSpec
                {
                    ScenePath = SolanaRoutePath,
                    ProfileFileName = "Vol_SolanaTemple",
                    SkyMatName = "Sky_SolanaTemple",
                    SunEuler = new Vector3(40f, -24f, 0f),
                    SunColor = Hex("#FFEBC0"),
                    SunIntensity = 1.50f,
                    SkyAmbient = Hex("#72B2E0"),
                    EquatorAmbient = Hex("#567460"),
                    GroundAmbient = Hex("#32392E"),
                    FogColor = Hex("#A4D8D2"),
                    FogDensity = 0.00070f,
                    SkyZenith = Hex("#1D64CC"),
                    SkyMid = Hex("#5FB8FA"),
                    SkyHorizon = Hex("#FFE1A6"),
                    SkyGround = Hex("#2E5E62"),
                    SkySunCore = Hex("#FFF8D4"),
                    SkySunHalo = Hex("#FFB24A"),
                    SkyCloudColor = Hex("#FFF8EC"),
                    SkyCloudOpacity = 0.60f,
                    SkyCloudSpeed = 0.013f,
                    PostExposure = 0.06f,
                    Contrast = 11f,
                    Saturation = 15f,
                    ColorFilter = Hex("#FFFDF6"),
                    SplitShadows = Hex("#46698F"),
                    SplitHighlights = Hex("#FFE2A6"),
                    SplitBalance = 12f,
                    BloomThreshold = 1.06f,
                    BloomIntensity = 0.46f,
                    BloomScatter = 0.66f,
                    VignetteColor = Hex("#121A24"),
                    VignetteIntensity = 0.14f
                },
                new BiomeToneSpec
                {
                    ScenePath = KoraRoutePath,
                    ProfileFileName = "Vol_KoraCanopy",
                    SkyMatName = "Sky_KoraCanopy",
                    SunEuler = new Vector3(46f, -38f, 0f),
                    SunColor = Hex("#FFF7DC"),
                    SunIntensity = 1.48f,
                    SkyAmbient = Hex("#62C8E4"),
                    EquatorAmbient = Hex("#428068"),
                    GroundAmbient = Hex("#21443A"),
                    FogColor = Hex("#88DDD8"),
                    FogDensity = 0.00066f,
                    SkyZenith = Hex("#147AD8"),
                    SkyMid = Hex("#4AD4F4"),
                    SkyHorizon = Hex("#CEFFF0"),
                    SkyGround = Hex("#206058"),
                    SkySunCore = Hex("#FFFCEA"),
                    SkySunHalo = Hex("#88EEFF"),
                    SkyCloudColor = Hex("#F5FFFD"),
                    SkyCloudOpacity = 0.66f,
                    SkyCloudSpeed = 0.014f,
                    PostExposure = 0.05f,
                    Contrast = 10f,
                    Saturation = 15f,
                    ColorFilter = Hex("#FAFFFD"),
                    SplitShadows = Hex("#2E6D7C"),
                    SplitHighlights = Hex("#FFF2C8"),
                    SplitBalance = 6f,
                    BloomThreshold = 1.08f,
                    BloomIntensity = 0.44f,
                    BloomScatter = 0.64f,
                    VignetteColor = Hex("#0C1E22"),
                    VignetteIntensity = 0.13f
                },
                new BiomeToneSpec
                {
                    ScenePath = VexaRoutePath,
                    ProfileFileName = "Vol_VexaAbyss",
                    SkyMatName = "Sky_VexaAbyss",
                    SunEuler = new Vector3(36f, -46f, 0f),
                    SunColor = Hex("#FFD6C6"),
                    SunIntensity = 1.42f,
                    SkyAmbient = Hex("#625496"),
                    EquatorAmbient = Hex("#463558"),
                    GroundAmbient = Hex("#1C2234"),
                    FogColor = Hex("#403462"),
                    FogDensity = 0.00078f,
                    SkyZenith = Hex("#1A1846"),
                    SkyMid = Hex("#4A3480"),
                    SkyHorizon = Hex("#E87498"),
                    SkyGround = Hex("#141E36"),
                    SkySunCore = Hex("#FFE8D6"),
                    SkySunHalo = Hex("#FF629A"),
                    SkyCloudColor = Hex("#F5CCE0"),
                    SkyCloudOpacity = 0.46f,
                    SkyCloudSpeed = 0.010f,
                    PostExposure = 0.10f,
                    Contrast = 12f,
                    Saturation = 16f,
                    ColorFilter = Hex("#FFF8FC"),
                    SplitShadows = Hex("#383E78"),
                    SplitHighlights = Hex("#FFD2C4"),
                    SplitBalance = -6f,
                    BloomThreshold = 1.02f,
                    BloomIntensity = 0.54f,
                    BloomScatter = 0.68f,
                    VignetteColor = Hex("#140E26"),
                    VignetteIntensity = 0.16f
                },
                new BiomeToneSpec
                {
                    ScenePath = LumiRoutePath,
                    ProfileFileName = "Vol_LumiSpire",
                    SkyMatName = "Sky_LumiSpire",
                    SunEuler = new Vector3(50f, -22f, 0f),
                    SunColor = Hex("#FFFBE8"),
                    SunIntensity = 1.50f,
                    SkyAmbient = Hex("#78C8FA"),
                    EquatorAmbient = Hex("#567E6C"),
                    GroundAmbient = Hex("#324840"),
                    FogColor = Hex("#B2E4F6"),
                    FogDensity = 0.00056f,
                    SkyZenith = Hex("#1878E6"),
                    SkyMid = Hex("#6ECDFF"),
                    SkyHorizon = Hex("#ECFAFF"),
                    SkyGround = Hex("#3C706A"),
                    SkySunCore = Hex("#FFFFF0"),
                    SkySunHalo = Hex("#E2F8A8"),
                    SkyCloudColor = Hex("#FFFFFF"),
                    SkyCloudOpacity = 0.68f,
                    SkyCloudSpeed = 0.016f,
                    PostExposure = 0.04f,
                    Contrast = 9f,
                    Saturation = 14f,
                    ColorFilter = Hex("#FCFFFA"),
                    SplitShadows = Hex("#44789C"),
                    SplitHighlights = Hex("#FFF7D4"),
                    SplitBalance = 10f,
                    BloomThreshold = 1.10f,
                    BloomIntensity = 0.42f,
                    BloomScatter = 0.62f,
                    VignetteColor = Hex("#0E1D28"),
                    VignetteIntensity = 0.12f
                }
            };
        }

        private static void ApplyBiomeToneToScene(BiomeToneSpec spec)
        {
            VolumeProfile volProfile = CreateOrUpdateBiomeVolumeProfile(spec);
            Material skyMat = UpdateBiomeSkyMaterial(spec);

            EditorSceneManager.OpenScene(spec.ScenePath, OpenSceneMode.Single);

            // Directional Sun Light
            Light dirLight = null;
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { dirLight = l; break; }
            }
            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.Euler(spec.SunEuler);
                dirLight.color = spec.SunColor;
                dirLight.intensity = spec.SunIntensity;
                dirLight.shadows = LightShadows.Soft;
                dirLight.shadowStrength = 0.72f;
                dirLight.shadowBias = 0.04f;
                dirLight.shadowNormalBias = 0.35f;
                EditorUtility.SetDirty(dirLight);
            }

            // Skybox, Ambient Tri-Light & Atmospheric Fog
            if (skyMat != null)
                RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = spec.SkyAmbient;
            RenderSettings.ambientEquatorColor = spec.EquatorAmbient;
            RenderSettings.ambientGroundColor = spec.GroundAmbient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = spec.FogColor;
            RenderSettings.fogDensity = spec.FogDensity;

            // Global URP Volume
            Volume globalVol = null;
            foreach (Volume v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v.isGlobal) { globalVol = v; break; }
            }
            if (globalVol == null)
            {
                var go = new GameObject("Phase5_ZZZGlobalVolume");
                globalVol = go.AddComponent<Volume>();
                globalVol.isGlobal = true;
            }
            globalVol.sharedProfile = volProfile;
            globalVol.priority = 10f;
            globalVol.weight = 1f;
            EditorUtility.SetDirty(globalVol);

            // Ensure every camera has Post-Processing & Default volume mask enabled
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.volumeLayerMask |= (1 << globalVol.gameObject.layer);
                EditorUtility.SetDirty(camData);
            }

            // Re-wire KineticVfxController globalVolume reference cleanly
            var kvfx = UnityEngine.Object.FindAnyObjectByType<KineticVfxController>();
            if (kvfx != null)
            {
                var so = new SerializedObject(kvfx);
                SerializedProperty vp = so.FindProperty("globalVolume");
                if (vp != null)
                {
                    vp.objectReferenceValue = globalVol;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(kvfx);
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        private static VolumeProfile CreateOrUpdateBiomeVolumeProfile(BiomeToneSpec spec)
        {
            string path = $"{LightingDir}/{spec.ProfileFileName}.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            if (!profile.TryGet(out Tonemapping tonemap)) tonemap = profile.Add<Tonemapping>(true);
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.Neutral; // Preserves crisp ZZZ cel hues without ACES color skew

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = spec.PostExposure;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = spec.Contrast;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = spec.Saturation;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = spec.ColorFilter;

            if (!profile.TryGet(out SplitToning split)) split = profile.Add<SplitToning>(true);
            split.active = true;
            split.shadows.overrideState = true;
            split.shadows.value = spec.SplitShadows;
            split.highlights.overrideState = true;
            split.highlights.value = spec.SplitHighlights;
            split.balance.overrideState = true;
            split.balance.value = spec.SplitBalance;

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = spec.BloomThreshold;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = spec.BloomIntensity;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = spec.BloomScatter;

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.color.overrideState = true;
            vig.color.value = spec.VignetteColor;
            vig.intensity.overrideState = true;
            vig.intensity.value = spec.VignetteIntensity;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.50f;

            if (!profile.TryGet(out ChromaticAberration chrom)) chrom = profile.Add<ChromaticAberration>(true);
            chrom.active = true;
            chrom.intensity.overrideState = true;
            chrom.intensity.value = 0f;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static Material UpdateBiomeSkyMaterial(BiomeToneSpec spec)
        {
            string path = $"{LightingDir}/{spec.SkyMatName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) return null;

            mat.SetColor("_ZenithColor", spec.SkyZenith);
            mat.SetColor("_MidSkyColor", spec.SkyMid);
            mat.SetColor("_HorizonColor", spec.SkyHorizon);
            mat.SetColor("_GroundColor", spec.SkyGround);
            mat.SetColor("_SunColor", spec.SkySunCore);
            mat.SetColor("_SunHaloColor", spec.SkySunHalo);
            mat.SetColor("_CloudColor", spec.SkyCloudColor);
            mat.SetFloat("_CloudOpacity", spec.SkyCloudOpacity);
            mat.SetFloat("_CloudSpeed", spec.SkyCloudSpeed);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static List<Material> CollectAllPoiyomiMaterials()
        {
            var result = new List<Material>();
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { RootDir + "/Art/Materials" });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null && IsPoiyomiMaterial(m))
                    result.Add(m);
            }
            return result;
        }

        private static bool IsPoiyomiMaterial(Material m)
        {
            if (m == null || m.shader == null) return false;
            string s = m.shader.name;
            if (s.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (m.HasProperty("_ShaderOptimizerEnabled")) return true;
            string orig = m.GetTag("OriginalShader", false, "");
            return orig.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsMaterialLocked(Material m)
        {
            if (m == null || m.shader == null) return false;
            if (m.shader.name.StartsWith("Hidden/Locked/", StringComparison.OrdinalIgnoreCase)) return true;
            return m.HasProperty("_ShaderOptimizerEnabled") && Mathf.RoundToInt(m.GetFloat("_ShaderOptimizerEnabled")) == 1;
        }

        private static Texture2D LoadFirstHairMatcap()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_PoiyomiShaders" });
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.IndexOf("matcap", StringComparison.OrdinalIgnoreCase) >= 0 && p.IndexOf("hair", StringComparison.OrdinalIgnoreCase) >= 0)
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.IndexOf("matcap", StringComparison.OrdinalIgnoreCase) >= 0)
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        private static void EnsureFolder(string assetFolder)
        {
            string[] parts = assetFolder.Split('/');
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
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
