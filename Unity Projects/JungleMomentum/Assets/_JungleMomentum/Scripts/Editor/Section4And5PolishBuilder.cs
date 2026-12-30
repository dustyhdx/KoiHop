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
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Section 4 & Section 5 Editor Builders:
    /// - [install-section4-wipeout]: Registers WipeoutForeground (8) & WipeoutGraphic (9) layers,
    ///   creates Mat_ZzzWipeoutAndImpact.mat, attaches ZzzWipeoutAndImpactFeature onto PC_Renderer.asset
    ///   (and Mobile_Renderer.asset), and adds Impact Flashes + Dynamic Camera Roll toggles inside the
    ///   JungleHub Smartphone Settings App.
    /// - [build-section5-sanctuaries]: Adds tasteful human-scale temple sanctuary storytelling props
    ///   (mossy stone lanterns, hanging cloth banners, carved relics, flowering shrubs, water-edge details)
    ///   EXCLUSIVELY inside JungleHub.unity and the 4 Finish Sanctuary alcoves (0 props in running lanes,
    ///   0 colliders added, 0 AudioSources), plus adds soft comic-panel / halftone framing accents behind
    ///   the Smartphone-style Date Scene dialogue card across all 4 routes.
    /// </summary>
    public static class Section4And5PolishBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string VfxDir = RootDir + "/Art/VFX";
        private const string UiDir = RootDir + "/Art/UI";
        private const string LivingMatsDir = RootDir + "/Art/Materials/LivingWorld";
        private const string EnvMatsDir = RootDir + "/Art/Materials/Phase5Env";
        private const string HubMatsDir = RootDir + "/Art/Materials/Hub";
        private const string MeshDir = RootDir + "/Art/Meshes/Environment";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private const string SanctuaryRootName = "Section5_SanctuaryStorytelling";

        // =========================================================================
        // SECTION 4: WIPEOUT URP FEATURE + LAYERS + SMARTPHONE SETTINGS TOGGLES
        // =========================================================================

        [CliCommand("install-section4-wipeout", "Register Wipeout layers, attach ZzzWipeoutAndImpactFeature to PC_Renderer.asset, and add Impact Flashes & Dynamic Camera Roll toggles to Smartphone Settings", MainThreadRequired = true)]
        public static string InstallSection4Wipeout()
        {
            EnsureTagManagerLayer(DateSceneController.WipeoutForegroundLayer, "WipeoutForeground");
            EnsureTagManagerLayer(DateSceneController.WipeoutGraphicLayer, "WipeoutGraphic");

            // 1. Create or update Mat_ZzzWipeoutAndImpact.mat
            Shader sh = Shader.Find("JungleMomentum/ZzzWipeoutAndImpactURP");
            if (sh == null)
                throw new InvalidOperationException("Missing shader 'JungleMomentum/ZzzWipeoutAndImpactURP'.");

            string matPath = VfxDir + "/Mat_ZzzWipeoutAndImpact.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = sh;
            }
            mat.SetFloat("_WipeoutWeight", 0f);
            mat.SetFloat("_ImpactWeight", 0f);
            EditorUtility.SetDirty(mat);

            // 2. Register ZzzWipeoutAndImpactFeature on PC_Renderer.asset & Mobile_Renderer.asset
            int renderersUpdated = 0;
            string[] rendererPaths = { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" };
            foreach (string rPath in rendererPaths)
            {
                var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rPath);
                if (rendererData == null) continue;

                ZzzWipeoutAndImpactFeature existingFeature = null;
                foreach (var f in rendererData.rendererFeatures)
                {
                    if (f is ZzzWipeoutAndImpactFeature zf)
                    {
                        existingFeature = zf;
                        break;
                    }
                }

                if (existingFeature == null)
                {
                    existingFeature = ScriptableObject.CreateInstance<ZzzWipeoutAndImpactFeature>();
                    existingFeature.name = "ZzzWipeoutAndImpactFeature";
                    existingFeature.SetMaterial(mat);
                    AssetDatabase.AddObjectToAsset(existingFeature, rendererData);

                    var so = new SerializedObject(rendererData);
                    var featuresProp = so.FindProperty("m_RendererFeatures");
                    var mapProp = so.FindProperty("m_RendererFeatureMap");
                    int idx = featuresProp.arraySize;
                    featuresProp.InsertArrayElementAtIndex(idx);
                    featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = existingFeature;
                    if (mapProp != null && mapProp.isArray)
                    {
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existingFeature, out _, out long localId);
                        mapProp.InsertArrayElementAtIndex(idx);
                        mapProp.GetArrayElementAtIndex(idx).longValue = localId;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    existingFeature.SetMaterial(mat);
                    EditorUtility.SetDirty(existingFeature);
                }

                rendererData.SetDirty();
                EditorUtility.SetDirty(rendererData);
                renderersUpdated++;
            }

            // 3. Add Impact Flashes + Dynamic Camera Roll toggles inside JungleHub Smartphone Settings App
            bool phoneUpdated = AddSettingsTogglesToHubSmartphone();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string report = $"Section 4 Wipeout & Impact Flash install complete: layers=(8:WipeoutForeground, 9:WipeoutGraphic), renderersUpdated={renderersUpdated}, smartphoneSettingsUpdated={phoneUpdated}.";
            Debug.Log(report);
            return report;
        }

        private static bool AddSettingsTogglesToHubSmartphone()
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            var phone = UnityEngine.Object.FindAnyObjectByType<SmartphoneHud>();
            if (phone == null) return false;

            var so = new SerializedObject(phone);
            GameObject settingsPage = so.FindProperty("settingsPageRoot")?.objectReferenceValue as GameObject;
            if (settingsPage == null) return false;

            Transform sp = settingsPage.transform;
            Sprite roundedPanel = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedPanel_24.png");
            Sprite roundedBorder = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedBorder_24.png");
            Sprite pill = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedPill.png");

            // Remove prior Section 4 toggle card on re-runs
            Transform oldCard = sp.Find("VisualFeelTogglesCard");
            if (oldCard != null) UnityEngine.Object.DestroyImmediate(oldCard.gameObject);

            // Compact existing ControlsRefCard slightly downward so our Visual Feel toggles sit cleanly above it
            Transform devCard = sp.Find("DebugHudCard");
            Transform ctrlCard = sp.Find("ControlsRefCard");
            if (devCard != null)
            {
                var rt = devCard.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, -256f);
                rt.sizeDelta = new Vector2(384f, 64f);
            }

            // Create clean Visual Feel card (Impact Flashes + Dynamic Camera Roll) right below DebugHudCard
            RectTransform feelCard = CreateCard(sp, "VisualFeelTogglesCard",
                new Vector2(0f, -330f), new Vector2(384f, 118f),
                new Color(0.10f, 0.13f, 0.19f, 0.92f), roundedPanel, roundedBorder);

            (UnityEngine.UI.Button impactBtn, UnityEngine.UI.Image impactBg, TMP_Text impactTxt) =
                CreateToggleRow(feelCard, "ImpactFlashesRow", "Impact Flashes", "1-2f flash on SSS, max poles & Wipeout",
                    -28f, pill);

            (UnityEngine.UI.Button rollBtn, UnityEngine.UI.Image rollBg, TMP_Text rollTxt) =
                CreateToggleRow(feelCard, "DynamicCamRollRow", "Dynamic Camera Roll", "Subtle 3rd-person wall-run & whip tilt",
                    -84f, pill);

            if (ctrlCard != null)
            {
                var rt = ctrlCard.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, -458f);
                rt.sizeDelta = new Vector2(384f, 146f);
                TMP_Text body = ctrlCard.Find("CtrlBody")?.GetComponent<TMP_Text>();
                if (body != null)
                {
                    body.fontSize = 11.5f;
                    body.lineSpacing = 6f;
                    body.rectTransform.sizeDelta = new Vector2(348f, 108f);
                    body.rectTransform.anchoredPosition = new Vector2(18f, -34f);
                }
            }

            phone.BindSection4SettingsToggles(impactBtn, impactBg, impactTxt, rollBtn, rollBg, rollTxt);
            EditorUtility.SetDirty(phone);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            return true;
        }

        // =========================================================================
        // SECTION 5: HUB & FINISH SANCTUARY STORYTELLING + DATE SCENE HALFTONE UI
        // =========================================================================

        [CliCommand("build-section5-sanctuaries", "Add human-scale Sanctuary storytelling props exclusively to JungleHub and the 4 Finish Sanctuaries (zero mid-lane props, zero colliders, zero AudioSources), plus soft comic-panel halftone framing accents behind Date Scene dialogue cards", MainThreadRequired = true)]
        public static string BuildSection5Sanctuaries()
        {
            Sprite halftoneSprite = GenerateHalftoneOverlaySprite();
            Material stoneMat = AssetDatabase.LoadAssetAtPath<Material>(HubMatsDir + "/Mat_HubStone.mat");
            Material goldMat = AssetDatabase.LoadAssetAtPath<Material>(HubMatsDir + "/Mat_HubGold.mat");
            Material lanternGlow = CreateWarmLanternMat();
            Mesh ribbonMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/Mesh_SwayRibbon.asset");

            Material bannerSolana = AssetDatabase.LoadAssetAtPath<Material>(LivingMatsDir + "/Mat_Living_BannerSolana.mat");
            Material bannerKora = AssetDatabase.LoadAssetAtPath<Material>(LivingMatsDir + "/Mat_Living_BannerKora.mat");
            Material bannerVexa = AssetDatabase.LoadAssetAtPath<Material>(LivingMatsDir + "/Mat_Living_BannerVexa.mat");
            Material bannerLumi = AssetDatabase.LoadAssetAtPath<Material>(LivingMatsDir + "/Mat_Living_BannerLumi.mat");

            GameObject[] flowers =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower3Patch.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower4Patch.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Foliage1Patch.prefab")
            };
            GameObject bushLow = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushLow.prefab");
            GameObject smallStone = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone2.prefab");

            var sb = new System.Text.StringBuilder();

            // 1. JungleHub: Human-scale courtyard storytelling props (stone lanterns, hanging banners, relics, basin lily pads/reeds & flowers)
            sb.AppendLine(DressJungleHubSanctuary(stoneMat, goldMat, lanternGlow, ribbonMesh,
                new[] { bannerSolana, bannerKora, bannerVexa, bannerLumi }, flowers, bushLow, smallStone));

            // 2. All 4 Finish Sanctuaries + Multi-Layered Comic Halftone Framing behind Date Scene Dialogue Cards
            sb.AppendLine(DressFinishSanctuaryAndDateUi(SolanaRoutePath, "solana", Hex("#FFD046"), stoneMat, goldMat, lanternGlow, ribbonMesh, bannerSolana, flowers, bushLow, smallStone, halftoneSprite));
            sb.AppendLine(DressFinishSanctuaryAndDateUi(KoraRoutePath, "kora", Hex("#2CE8F5"), stoneMat, goldMat, lanternGlow, ribbonMesh, bannerKora, flowers, bushLow, smallStone, halftoneSprite));
            sb.AppendLine(DressFinishSanctuaryAndDateUi(VexaRoutePath, "vexa", Hex("#FF4D94"), stoneMat, goldMat, lanternGlow, ribbonMesh, bannerVexa, flowers, bushLow, smallStone, halftoneSprite));
            sb.AppendLine(DressFinishSanctuaryAndDateUi(LumiRoutePath, "lumi", Hex("#C6FF33"), stoneMat, goldMat, lanternGlow, ribbonMesh, bannerLumi, flowers, bushLow, smallStone, halftoneSprite));

            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string report = "=== SECTION 5: SANCTUARY STORYTELLING & DATE SCENE POLISH COMPLETE ===\n" + sb;
            Debug.Log(report);
            return report;
        }

        private static string DressJungleHubSanctuary(
            Material stoneMat,
            Material goldMat,
            Material lanternGlow,
            Mesh ribbonMesh,
            Material[] charBanners,
            GameObject[] flowers,
            GameObject bushLow,
            GameObject smallStone)
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);

            GameObject old = GameObject.Find(SanctuaryRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(SanctuaryRootName);
            Transform t = root.transform;

            int props = 0;

            // A. Mossy Stone Temple Lanterns lining the central promenade & flanking both reflecting basins
            Vector3[] lanternPositions =
            {
                new Vector3(-5.2f, 0f, -11.5f),
                new Vector3( 5.2f, 0f, -11.5f),
                new Vector3(-5.2f, 0f,  -2.5f),
                new Vector3( 5.2f, 0f,  -2.5f),
                new Vector3(-5.2f, 0f,   7.5f),
                new Vector3( 5.2f, 0f,   7.5f),
                new Vector3( 6.0f, 0f, -16.2f), // West edge of East Basin
                new Vector3(14.0f, 0f, -16.2f), // East edge of East Basin
                new Vector3(-10.2f, 0f, -18.2f), // East edge of West Basin
                new Vector3(-17.4f, 0f, -18.2f)  // West edge of West Basin
            };
            for (int i = 0; i < lanternPositions.Length; i++)
            {
                BuildStoneLantern(t, $"HubStoneLantern_{i}", lanternPositions[i], stoneMat, goldMat, lanternGlow, withPointLight: i % 2 == 0);
                props++;
            }

            // B. Carved Temple Relic Pedestals & Glowing Bowls in quiet sanctuary corners (outside walk lanes)
            Vector3[] relicPositions =
            {
                new Vector3(-16.5f, 0f,  14.5f),
                new Vector3( 16.5f, 0f,  14.5f),
                new Vector3(-18.0f, 0f,  -2.0f),
                new Vector3( 18.0f, 0f,  -2.0f)
            };
            for (int i = 0; i < relicPositions.Length; i++)
            {
                BuildCarvedRelicAltar(t, $"HubRelicAltar_{i}", relicPositions[i], stoneMat, goldMat, lanternGlow);
                props++;
            }

            // C. Wind-swaying sanctuary cloth banners mounted on slender timber/stone standards near the 4 portals
            Transform hubRoot = GameObject.Find("JungleHubSanctuary")?.transform;
            string[] portalNames = { "SolanaRoutePortal", "KoraRoutePortal", "VexaRoutePortal", "LumiRoutePortal" };
            if (hubRoot != null && ribbonMesh != null)
            {
                for (int p = 0; p < portalNames.Length; p++)
                {
                    Transform portal = hubRoot.Find(portalNames[p]);
                    if (portal == null) continue;
                    Vector3 right = portal.rotation * Vector3.right;
                    Vector3 fwd = portal.rotation * Vector3.forward;
                    Vector3 baseP = new Vector3(portal.position.x, 0f, portal.position.z);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 polePos = baseP + right * (side * 3.85f) + fwd * 0.95f;
                        BuildBannerStandard(t, $"HubPortalBanner_{p}_{side}", polePos, portal.rotation, stoneMat, goldMat, ribbonMesh, charBanners[p]);
                        props++;
                    }
                }
            }

            // D. Water-edge storytelling details around East & West reflecting basins (mossy edge rocks, small plants, floating lily pads!)
            Material lilyMat = CreateSimplePropMat("Mat_Sanctuary_LilyPad", Hex("#2F8A4C"), 0.14f);
            Material lotusMat = CreateSimplePropMat("Mat_Sanctuary_LotusBloom", Hex("#FFE8F0"), 0.18f);
            AddWaterBasinDetails(t, "EastBasinDetails", new Vector3(10.0f, 0f, -16.2f), 3.4f, 2.3f, lilyMat, lotusMat, flowers, smallStone, ref props);
            AddWaterBasinDetails(t, "WestBasinDetails", new Vector3(-13.8f, 0f, -18.2f), 3.0f, 2.0f, lilyMat, lotusMat, flowers, smallStone, ref props);

            // E. Small lush flower clusters & low shrubs tucked cleanly at corners & lantern bases
            Vector3[] floraSpots =
            {
                new Vector3(-6.1f, 0f, -11.8f), new Vector3(6.1f, 0f, -11.8f),
                new Vector3(-6.1f, 0f,   7.8f), new Vector3(6.1f, 0f,   7.8f),
                new Vector3(-15.2f, 0f, 13.5f), new Vector3(15.2f, 0f, 13.5f)
            };
            for (int i = 0; i < floraSpots.Length; i++)
            {
                PlaceNoColPrefab(flowers[i % flowers.Length], t, floraSpots[i], Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * 0.95f);
                if (i % 2 == 0)
                    PlaceNoColPrefab(bushLow, t, floraSpots[i] + new Vector3((i % 4 == 0 ? -0.9f : 0.9f), 0f, 0.5f), Quaternion.Euler(0f, i * 33f, 0f), Vector3.one * 0.62f);
                props++;
            }

            StripAllCollidersAndAudio(root);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            return $"[JungleHub] Sanctuary storytelling props added: {props} (0 colliders, 0 AudioSources)";
        }

        private static string DressFinishSanctuaryAndDateUi(
            string scenePath,
            string charKey,
            Color accentColor,
            Material stoneMat,
            Material goldMat,
            Material lanternGlow,
            Mesh ribbonMesh,
            Material bannerMat,
            GameObject[] flowers,
            GameObject bushLow,
            GameObject smallStone,
            Sprite halftoneSprite)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = Path.GetFileNameWithoutExtension(scenePath);

            GameObject old = GameObject.Find(SanctuaryRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var prov = UnityEngine.Object.FindAnyObjectByType<ArenaGeometryProvider>();
            if (prov == null || prov.Geometry == null || prov.Geometry.Boxes.Count == 0)
                return $"[{sceneName}] Skipped (no ArenaGeometryProvider)";

            // Locate the Finish Sanctuary terrace (last walkable box in the route!)
            ArenaBox finishBox = prov.Geometry.Boxes[prov.Geometry.Boxes.Count - 1];
            float y = finishBox.MaxY;
            float cx = 0.5f * (finishBox.MinX + finishBox.MaxX);
            float minZ = finishBox.MinZ;
            float maxZ = finishBox.MaxZ;
            float halfW = (finishBox.MaxX - finishBox.MinX) * 0.5f;
            float outerX = Mathf.Max(7.8f, halfW - 1.4f);

            var root = new GameObject(SanctuaryRootName);
            Transform t = root.transform;
            int props = 0;

            // Place tasteful human-scale sanctuary props strictly along the outer alcove perimeter
            // (X = ±outerX and behind the finish arch at Z = maxZ - 6..maxZ - 2) so the landing/finish gate
            // approach stays 100% open & readable, while Date Scene shots are richly framed!
            for (int side = -1; side <= 1; side += 2)
            {
                // 3 warm mossy stone lanterns flanking the sanctuary alcove edges
                BuildStoneLantern(t, $"FinishLantern_Front_{side}", new Vector3(cx + side * outerX, y, minZ + 6.5f), stoneMat, goldMat, lanternGlow, withPointLight: false);
                BuildStoneLantern(t, $"FinishLantern_Mid_{side}", new Vector3(cx + side * outerX, y, minZ + 20f), stoneMat, goldMat, lanternGlow, withPointLight: true);
                BuildStoneLantern(t, $"FinishLantern_Rear_{side}", new Vector3(cx + side * (outerX - 1.5f), y, maxZ - 5.5f), stoneMat, goldMat, lanternGlow, withPointLight: false);
                props += 3;

                // Fluttering character-themed cloth banners framing the finish alcove
                if (ribbonMesh != null && bannerMat != null)
                {
                    BuildBannerStandard(t, $"FinishBanner_A_{side}", new Vector3(cx + side * (outerX + 0.3f), y, minZ + 14.5f), Quaternion.Euler(0f, side * -18f, 0f), stoneMat, goldMat, ribbonMesh, bannerMat);
                    BuildBannerStandard(t, $"FinishBanner_B_{side}", new Vector3(cx + side * (outerX - 0.6f), y, maxZ - 9.5f), Quaternion.Euler(0f, side * -32f, 0f), stoneMat, goldMat, ribbonMesh, bannerMat);
                    props += 2;
                }

                // Carved sanctuary relic pedestal behind the finish arch
                BuildCarvedRelicAltar(t, $"FinishRelic_{side}", new Vector3(cx + side * 5.2f, y, maxZ - 4.2f), stoneMat, goldMat, lanternGlow);
                props++;

                // Small lush plants & mossy accent stones along outer rim
                if (charKey != "vexa")
                {
                    PlaceNoColPrefab(flowers[side > 0 ? 0 : 1], t, new Vector3(cx + side * (outerX - 0.8f), y, minZ + 17.5f), Quaternion.Euler(0f, side * 35f, 0f), Vector3.one * 1.15f);
                    PlaceNoColPrefab(bushLow, t, new Vector3(cx + side * (outerX - 0.4f), y, maxZ - 7.0f), Quaternion.Euler(0f, side * 60f, 0f), Vector3.one * 0.78f);
                    props += 2;
                }
                else
                {
                    PlaceNoColPrefab(smallStone, t, new Vector3(cx + side * (outerX - 0.6f), y + 0.25f, maxZ - 7.0f), Quaternion.Euler(0f, side * 42f, 0f), Vector3.one * 0.65f);
                    props++;
                }
            }

            // Central ceremonial stone offering basin behind the finish altar (nice Date Scene backdrop!)
            BuildCarvedRelicAltar(t, "FinishCenterShrine", new Vector3(cx, y, maxZ - 2.8f), stoneMat, goldMat, lanternGlow);
            props++;

            StripAllCollidersAndAudio(root);

            // Enhance DateSceneHud with soft comic-panel / halftone framing accents behind the dialogue card!
            bool dateUiUpdated = AddDateSceneComicHalftoneAccents(accentColor, halftoneSprite);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            return $"[{sceneName}] Finish Sanctuary props={props} (alcove-only, 0 colliders, 0 AudioSources), dateComicFraming={dateUiUpdated}";
        }

        private static bool AddDateSceneComicHalftoneAccents(Color accentColor, Sprite halftoneSprite)
        {
            var dateHud = UnityEngine.Object.FindAnyObjectByType<DateSceneHud>();
            if (dateHud == null) return false;

            var so = new SerializedObject(dateHud);
            GameObject vnOverlay = so.FindProperty("vnOverlayRoot")?.objectReferenceValue as GameObject;
            if (vnOverlay == null) return false;

            Transform canvasRoot = vnOverlay.transform.parent;
            Transform old = canvasRoot.Find("DateComicHalftoneAccent");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            // Place right behind DateDialogueFrame in sibling order so it frames the Smartphone-style dialogue card cleanly
            var rootGo = new GameObject("DateComicHalftoneAccent");
            rootGo.transform.SetParent(canvasRoot, false);
            int vnSibling = vnOverlay.transform.GetSiblingIndex();
            rootGo.transform.SetSiblingIndex(Mathf.Max(0, vnSibling));

            var rt = rootGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 18f);
            rt.sizeDelta = new Vector2(1240f, 206f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -1.6f);

            // Soft graphic comic-panel offset backing plate
            var backGo = new GameObject("ComicPanelBackplate");
            backGo.transform.SetParent(rt, false);
            var backRt = backGo.AddComponent<RectTransform>();
            backRt.anchorMin = Vector2.zero;
            backRt.anchorMax = Vector2.one;
            backRt.offsetMin = new Vector2(12f, 4f);
            backRt.offsetMax = new Vector2(-12f, -14f);
            var backImg = backGo.AddComponent<UnityEngine.UI.Image>();
            backImg.color = new Color(0.04f, 0.06f, 0.10f, 0.42f);
            backImg.raycastTarget = false;

            // Tiled soft comic halftone dots accent strip peeking cleanly behind dialogue edges
            var dotsGo = new GameObject("ComicHalftoneDots");
            dotsGo.transform.SetParent(rt, false);
            var dotsRt = dotsGo.AddComponent<RectTransform>();
            dotsRt.anchorMin = Vector2.zero;
            dotsRt.anchorMax = Vector2.one;
            dotsRt.offsetMin = Vector2.zero;
            dotsRt.offsetMax = Vector2.zero;
            var dotsImg = dotsGo.AddComponent<UnityEngine.UI.Image>();
            dotsImg.sprite = halftoneSprite;
            dotsImg.type = UnityEngine.UI.Image.Type.Tiled;
            dotsImg.pixelsPerUnitMultiplier = 1.6f;
            dotsImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.24f);
            dotsImg.raycastTarget = false;

            rootGo.SetActive(false);
            dateHud.BindComicPanelAccents(rootGo, dotsImg);
            EditorUtility.SetDirty(dateHud);
            return true;
        }

        // =========================================================================
        // HUMAN-SCALE SANCTUARY PROP BUILDERS (ZERO COLLIDERS, ZERO AUDIOSOURCES)
        // =========================================================================

        private static void BuildStoneLantern(Transform parent, string name, Vector3 basePos, Material stoneMat, Material goldMat, Material glowMat, bool withPointLight)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;

            CreatePropBox(root.transform, "Plinth", new Vector3(0f, 0.12f, 0f), new Vector3(0.68f, 0.24f, 0.68f), stoneMat);
            CreatePropBox(root.transform, "Post", new Vector3(0f, 0.72f, 0f), new Vector3(0.26f, 0.96f, 0.26f), stoneMat);
            CreatePropBox(root.transform, "FireboxBase", new Vector3(0f, 1.26f, 0f), new Vector3(0.56f, 0.12f, 0.56f), goldMat);
            CreatePropBox(root.transform, "FlameCore", new Vector3(0f, 1.48f, 0f), new Vector3(0.28f, 0.32f, 0.28f), glowMat);
            CreatePropBox(root.transform, "RoofLower", new Vector3(0f, 1.72f, 0f), new Vector3(0.76f, 0.14f, 0.76f), stoneMat);
            CreatePropBox(root.transform, "RoofFinial", new Vector3(0f, 1.88f, 0f), new Vector3(0.32f, 0.18f, 0.32f), goldMat);

            if (withPointLight)
            {
                var lGo = new GameObject("WarmLanternLight");
                lGo.transform.SetParent(root.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 1.56f, 0f);
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = Hex("#FFD68A");
                l.intensity = 2.6f;
                l.range = 7.5f;
                l.shadows = LightShadows.None;
            }
        }

        private static void BuildCarvedRelicAltar(Transform parent, string name, Vector3 basePos, Material stoneMat, Material goldMat, Material glowMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;

            CreatePropBox(root.transform, "BaseStep", new Vector3(0f, 0.14f, 0f), new Vector3(1.18f, 0.28f, 1.18f), stoneMat);
            CreatePropBox(root.transform, "Pedestal", new Vector3(0f, 0.64f, 0f), new Vector3(0.72f, 0.76f, 0.72f), stoneMat);
            CreatePropBox(root.transform, "CarvedRim", new Vector3(0f, 1.06f, 0f), new Vector3(0.92f, 0.12f, 0.92f), goldMat);
            GameObject relic = CreatePropBox(root.transform, "RelicCrystal", new Vector3(0f, 1.38f, 0f), new Vector3(0.28f, 0.28f, 0.28f), glowMat);
            relic.transform.localRotation = Quaternion.Euler(35f, 45f, 35f);
        }

        private static void BuildBannerStandard(Transform parent, string name, Vector3 basePos, Quaternion rot, Material stoneMat, Material goldMat, Mesh ribbonMesh, Material bannerMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.rotation = rot;

            CreatePropBox(root.transform, "PoleBase", new Vector3(0f, 0.15f, 0f), new Vector3(0.46f, 0.30f, 0.46f), stoneMat);
            CreatePropBox(root.transform, "PoleShaft", new Vector3(0f, 2.05f, 0f), new Vector3(0.11f, 3.80f, 0.11f), stoneMat);
            CreatePropBox(root.transform, "Crossbar", new Vector3(0f, 3.82f, 0f), new Vector3(0.96f, 0.09f, 0.09f), goldMat);

            var cloth = new GameObject("HangingCloth");
            cloth.transform.SetParent(root.transform, false);
            cloth.transform.localPosition = new Vector3(0f, 3.78f, -0.05f);
            cloth.transform.localScale = new Vector3(0.82f, 2.45f, 1f);
            cloth.AddComponent<MeshFilter>().sharedMesh = ribbonMesh;
            var mr = cloth.AddComponent<MeshRenderer>();
            mr.sharedMaterial = bannerMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void AddWaterBasinDetails(
            Transform parent, string name, Vector3 center, float rx, float rz,
            Material lilyMat, Material lotusMat, GameObject[] flowers, GameObject smallStone, ref int props)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = center;

            // Floating stylized lily pads + lotus blooms resting cleanly on the water surface (y = 0.04)
            Vector2[] padOffsets =
            {
                new Vector2(-rx * 0.48f, -rz * 0.32f),
                new Vector2( rx * 0.42f,  rz * 0.28f),
                new Vector2(-rx * 0.15f,  rz * 0.44f),
                new Vector2( rx * 0.22f, -rz * 0.42f)
            };
            for (int i = 0; i < padOffsets.Length; i++)
            {
                GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.name = $"LilyPad_{i}";
                pad.transform.SetParent(root.transform, false);
                pad.transform.localPosition = new Vector3(padOffsets[i].x, 0.04f, padOffsets[i].y);
                pad.transform.localScale = new Vector3(0.52f + (i % 2) * 0.18f, 0.015f, 0.48f + (i % 2) * 0.16f);
                UnityEngine.Object.DestroyImmediate(pad.GetComponent<Collider>());
                pad.GetComponent<Renderer>().sharedMaterial = lilyMat;
                pad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                if (i % 2 == 0)
                {
                    GameObject bloom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bloom.name = $"LotusBloom_{i}";
                    bloom.transform.SetParent(root.transform, false);
                    bloom.transform.localPosition = new Vector3(padOffsets[i].x, 0.09f, padOffsets[i].y);
                    bloom.transform.localScale = new Vector3(0.18f, 0.10f, 0.18f);
                    UnityEngine.Object.DestroyImmediate(bloom.GetComponent<Collider>());
                    bloom.GetComponent<Renderer>().sharedMaterial = lotusMat;
                    bloom.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                props++;
            }

            // Corner mossy basin edge flowers & small rocks tucked right outside the stone curb
            PlaceNoColPrefab(flowers[0], root.transform, center + new Vector3(-rx - 0.55f, 0f, -rz - 0.35f), Quaternion.Euler(0f, 22f, 0f), Vector3.one * 0.85f);
            PlaceNoColPrefab(flowers[1], root.transform, center + new Vector3(rx + 0.55f, 0f, rz + 0.35f), Quaternion.Euler(0f, 115f, 0f), Vector3.one * 0.85f);
            PlaceNoColPrefab(smallStone, root.transform, center + new Vector3(rx + 0.45f, 0.14f, -rz - 0.45f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 0.42f);
            props += 3;
        }

        // =========================================================================
        // UI, TEXTURE & LAYER HELPERS
        // =========================================================================

        private static Sprite GenerateHalftoneOverlaySprite()
        {
            string assetPath = UiDir + "/UI_ComicHalftoneTile.png";
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Staggered comic dot grid (2 dots per 32x32 tile)
                    float d1 = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                    float d2 = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(24f, 24f));
                    float d = Mathf.Min(d1, d2);
                    float a = 1f - Mathf.SmoothStep(3.2f, 4.6f, d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material CreateWarmLanternMat()
        {
            string path = LivingMatsDir + "/Mat_Sanctuary_LanternFlame.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            Color warm = Hex("#FFCC5C");
            m.SetColor("_BaseColor", warm);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", warm * 2.6f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateSimplePropMat(string name, Color col, float smoothness)
        {
            string path = $"{LivingMatsDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject CreatePropBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<Renderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void PlaceNoColPrefab(GameObject prefab, Transform parent, Vector3 worldPos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            inst.transform.position = worldPos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            StripAllCollidersAndAudio(inst);
        }

        private static void StripAllCollidersAndAudio(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (AudioSource a in go.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(a);
        }

        private static void EnsureTagManagerLayer(int layerIndex, string layerName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty layersProp = so.FindProperty("layers");
            if (layersProp == null || layerIndex >= layersProp.arraySize) return;
            SerializedProperty elem = layersProp.GetArrayElementAtIndex(layerIndex);
            if (elem.stringValue != layerName)
            {
                elem.stringValue = layerName;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static RectTransform CreateCard(Transform parent, string name, Vector2 pos, Vector2 size, Color col, Sprite bg, Sprite border)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = bg;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = col;
            img.raycastTarget = false;

            var bGo = new GameObject("Rim");
            bGo.transform.SetParent(rt, false);
            var bRt = bGo.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            var bImg = bGo.AddComponent<UnityEngine.UI.Image>();
            bImg.sprite = border;
            bImg.type = UnityEngine.UI.Image.Type.Sliced;
            bImg.color = new Color(0.97f, 0.94f, 0.88f, 0.16f);
            bImg.raycastTarget = false;
            return rt;
        }

        private static (UnityEngine.UI.Button, UnityEngine.UI.Image, TMP_Text) CreateToggleRow(
            RectTransform parent, string name, string title, string subtitle, float yOffset, Sprite pillSprite)
        {
            var rowGo = new GameObject(name);
            rowGo.transform.SetParent(parent, false);
            var rRt = rowGo.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(0.5f, 0.5f);
            rRt.anchoredPosition = new Vector2(0f, yOffset);
            rRt.sizeDelta = new Vector2(0f, 48f);

            AddRowText(rRt, "Title", title, 14.5f, FontStyles.Bold, new Color(0.97f, 0.96f, 0.95f, 1f), new Vector2(18f, 9f), new Vector2(256f, 20f));
            AddRowText(rRt, "Sub", subtitle, 11.2f, FontStyles.Normal, new Color(0.64f, 0.69f, 0.78f, 1f), new Vector2(18f, -11f), new Vector2(268f, 18f));

            var btnGo = new GameObject("ToggleBtn");
            btnGo.transform.SetParent(rRt, false);
            var bRt = btnGo.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(-46f, 0f);
            bRt.sizeDelta = new Vector2(64f, 30f);

            var img = btnGo.AddComponent<UnityEngine.UI.Image>();
            img.sprite = pillSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = new Color(0.32f, 0.84f, 0.56f, 0.92f);

            var btn = btnGo.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(bRt, false);
            var lRt = lblGo.AddComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;
            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "ON";
            tmp.fontSize = 12.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            return (btn, img, tmp);
        }

        private static void AddRowText(Transform parent, string name, string text, float size, FontStyles style, Color col, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.color = col;
            tmp.raycastTarget = false;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
    }
}
