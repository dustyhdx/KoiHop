using System;
using System.Collections.Generic;
using TMPro;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Restores and polishes the Finish Goals & Date Scene triggers in Vexa's, Kora's, and Lumi's
    /// signature routes WITHOUT touching Route_Solana_TempleChutes.unity or any locked .vrm / Solana mesh assets.
    /// - Removes any obstructing Phase 5 props (e.g., overgrown tree canopy blocking Kora's finish gate,
    ///   misaligned Door arches standing in front of FinishGateArch).
    /// - Replaces boxy finish arch primitives with sculpted ruin arch framing + glowing character-accent
    ///   rune portal energy & warm sanctuary lighting so every finish gate is unmistakable from afar.
    /// - Expands finishGate TriggerCenter/HalfExtents across the entire finish sanctuary platform (keeping
    ///   the exact front threshold intact for verify-routes parity) so players can never overshoot it.
    /// - Audits and ensures RouteRunManager & DateSceneController references are cleanly wired with 0 AudioSources.
    /// </summary>
    public static class FixRouteFinishGoalsBuilder
    {
        private const string EnvMatsDir = "Assets/_JungleMomentum/Art/Materials/Phase5Env";
        private const string VexaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string KoraRoutePath = "Assets/_JungleMomentum/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string LumiRoutePath = "Assets/_JungleMomentum/Scenes/Route_Lumi_SpireAscent.unity";

        [CliCommand("fix-route-finishes", "Restore & frame Finish Goals + Date triggers in Vexa, Kora, and Lumi routes (leaves Solana route untouched)", MainThreadRequired = true)]
        public static string FixAllThreeRoutes()
        {
            var reports = new List<string>
            {
                FixSingleRoute(
                    VexaRoutePath,
                    routeLabel: "VEXA · SUNKEN MONOLITH",
                    deckTopY: 11.0f,
                    gateZ: 270.0f,
                    altarEndZ: 286.0f,
                    archOpeningWidth: 6.4f,
                    primaryHex: "#FF2A85",
                    secondaryHex: "#FFD046",
                    clearTreeRadius: 18f),

                FixSingleRoute(
                    KoraRoutePath,
                    routeLabel: "KORA · EMERALD CANOPY",
                    deckTopY: 16.0f,
                    gateZ: 262.0f,
                    altarEndZ: 278.0f,
                    archOpeningWidth: 6.6f,
                    primaryHex: "#00E5FF",
                    secondaryHex: "#FFD046",
                    clearTreeRadius: 21f),

                FixSingleRoute(
                    LumiRoutePath,
                    routeLabel: "LUMI · SPIRE VINE",
                    deckTopY: 42.0f,
                    gateZ: 246.0f,
                    altarEndZ: 262.0f,
                    archOpeningWidth: 6.4f,
                    primaryHex: "#C6FF33",
                    secondaryHex: "#FFD046",
                    clearTreeRadius: 18f)
            };

            EditorSceneManager.OpenScene("Assets/_JungleMomentum/Scenes/JungleHub.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return string.Join("\n", reports);
        }

        private static string FixSingleRoute(
            string scenePath,
            string routeLabel,
            float deckTopY,
            float gateZ,
            float altarEndZ,
            float archOpeningWidth,
            string primaryHex,
            string secondaryHex,
            float clearTreeRadius)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            Color primaryCol = Hex(primaryHex);
            Color secondaryCol = Hex(secondaryHex);

            // 1. Expand FinishGate trigger backward across the entire finish sanctuary platform
            //    while keeping the exact front threshold (gateZ - 4.0) intact for verify-routes!
            var rm = UnityEngine.Object.FindAnyObjectByType<RouteRunManager>();
            var dc = UnityEngine.Object.FindAnyObjectByType<DateSceneController>();
            var player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();

            float frontZ = gateZ - 4.0f;
            float backZ = altarEndZ + 1.5f;
            float triggerCenterZ = 0.5f * (frontZ + backZ);
            float triggerHalfZ = 0.5f * (backZ - frontZ);

            if (rm != null && rm.Route != null)
            {
                rm.Route.finishGate.TriggerCenter = new Vector3(0f, deckTopY + 4.5f, triggerCenterZ);
                rm.Route.finishGate.TriggerHalfExtents = new Vector3(9.5f, 7.0f, triggerHalfZ);
                EditorUtility.SetDirty(rm);
            }

            // Ensure DateSceneController references are cleanly wired
            if (dc != null && rm != null && player != null)
            {
                var so = new SerializedObject(dc);
                if (so.FindProperty("runManager").objectReferenceValue == null)
                    so.FindProperty("runManager").objectReferenceValue = rm;
                if (so.FindProperty("player").objectReferenceValue == null)
                    so.FindProperty("player").objectReferenceValue = player;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dc);
            }

            // 1b. Safety check: ensure every playable route geometry mesh (like K3_FinishCanopy!) has MeshRenderer enabled!
            int reenabledMeshes = 0;
            GameObject dressRootCheck = GameObject.Find("Phase5_EnvironmentDressing");
            foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (mr == null || mr.enabled) continue;
                if (dressRootCheck != null && mr.transform.IsChildOf(dressRootCheck.transform)) continue;
                string rn = mr.gameObject.name;
                if (mr.GetComponent<Collider>() != null || rn.StartsWith("K") || rn.StartsWith("V") || rn.StartsWith("L") || rn.Contains("Finish") || rn.Contains("Deck") || rn.Contains("Canopy"))
                {
                    if (rn.StartsWith("TreeCanopy_") || rn.StartsWith("CanopyTop_") || rn.StartsWith("FoliageBlock_"))
                        continue;
                    mr.enabled = true;
                    EditorUtility.SetDirty(mr);
                    reenabledMeshes++;
                }
            }

            // 2. Clear any Phase 5 trees/bushes/misaligned Door arches obstructing the finish gate & sanctuary!
            int clearedProps = 0;
            GameObject dressRoot = GameObject.Find("Phase5_EnvironmentDressing");
            if (dressRoot != null)
            {
                var toRemove = new List<GameObject>();
                for (int i = 0; i < dressRoot.transform.childCount; i++)
                {
                    Transform c = dressRoot.transform.GetChild(i);
                    string n = c.name;

                    // Remove any prior misaligned finish Door arch near gateZ (we place an aligned one below)
                    if (n == "Door" && Mathf.Abs(c.position.z - gateZ) < 12f && Mathf.Abs(c.position.x) < 6f)
                    {
                        toRemove.Add(c.gameObject);
                        continue;
                    }
                    if (n == "FinishSanctuaryDressing")
                    {
                        toRemove.Add(c.gameObject);
                        continue;
                    }

                    // Push any obstructing trees or huge bushes away from the finish sanctuary corridor (e.g. Kora's tree!)
                    if (n.StartsWith("F1_Tree") || n.StartsWith("F1_Bush"))
                    {
                        Vector3 cp = c.position;
                        if (cp.z >= gateZ - 26f && cp.z <= altarEndZ + 14f && Mathf.Abs(cp.x) < clearTreeRadius)
                        {
                            // Shift safely outward to frame the sides of the sanctuary without ever blocking the gate!
                            float side = cp.x >= 0f ? 1f : -1f;
                            c.position = new Vector3(side * (clearTreeRadius + 3.5f), cp.y, cp.z);
                            EditorUtility.SetDirty(c);
                            clearedProps++;
                        }
                    }
                }
                foreach (GameObject go in toRemove)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    clearedProps++;
                }
            }

            // 3. Upgrade FinishGateArch visuals: clean sculpted ruin arch + glowing character-accent rune portal energy!
            GameObject finGate = GameObject.Find("FinishGateArch");
            if (finGate != null)
            {
                // Hide bulky boxy greybox pillars/top beam so the sculpted ruin arch + glowing rune frame shine cleanly
                foreach (string oldPart in new[] { "PillarL", "PillarR", "TopBeam" })
                {
                    Transform p = finGate.transform.Find(oldPart);
                    if (p != null)
                    {
                        p.gameObject.SetActive(false);
                        EditorUtility.SetDirty(p.gameObject);
                    }
                }

                // Keep FloorStrip active & glowing as the bright sanctuary threshold
                Transform floorStrip = finGate.transform.Find("FloorStrip");
                Material primaryGlow = CreateEmissiveMat($"Mat_FinishRune_{routeLabel.Split(' ')[0]}_Primary", primaryCol, 2.8f);
                Material secondaryGlow = CreateEmissiveMat($"Mat_FinishRune_{routeLabel.Split(' ')[0]}_Gold", secondaryCol, 2.4f);
                Material veilMat = CreatePortalVeilMat($"Mat_FinishPortalVeil_{routeLabel.Split(' ')[0]}", primaryCol, secondaryCol);

                if (floorStrip != null)
                {
                    var mr = floorStrip.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = primaryGlow;
                    EditorUtility.SetDirty(floorStrip.gameObject);
                }

                // Rebuild crisp glowing rune portal framing & sanctuary beacons inside FinishSanctuaryDressing
                Transform dressParent = dressRoot != null ? dressRoot.transform : finGate.transform;
                var sanct = new GameObject("FinishSanctuaryDressing");
                sanct.transform.SetParent(dressParent, false);
                sanct.transform.position = new Vector3(0f, deckTopY, gateZ);

                // A. Sculpted Ruins Door.prefab aligned directly on the FinishGate threshold (z = gateZ, zero colliders!)
                //    Native Door.prefab opening: width 4.02m, height 5.11m -> scale (1.45, 1.40, 1.55) gives grand 6.2m x 7.1m opening!
                GameObject doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/Door.prefab");
                if (doorPrefab != null)
                {
                    GameObject archInst = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab, sanct.transform);
                    archInst.name = "FinishSculptedArch";
                    archInst.transform.localPosition = new Vector3(0f, -0.08f, 0f);
                    archInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    archInst.transform.localScale = new Vector3(1.45f, 1.40f, 1.55f);
                    foreach (Collider c in archInst.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);
                }

                // B. Glowing character-accent + gold rune jamb strips (stopping cleanly below arch curve), threshold bar & keystone
                float halfW = archOpeningWidth * 0.42f;
                CreateGlowBox("FinishThresholdBar", sanct.transform, new Vector3(0f, 0.04f, -0.35f), new Vector3(archOpeningWidth, 0.08f, 0.45f), primaryGlow);
                CreateGlowBox("FinishThresholdGoldTrim", sanct.transform, new Vector3(0f, 0.05f, 0.25f), new Vector3(archOpeningWidth * 0.92f, 0.06f, 0.18f), secondaryGlow);
                CreateGlowBox("FinishRuneJambL", sanct.transform, new Vector3(-halfW, 1.88f, -0.18f), new Vector3(0.14f, 3.65f, 0.14f), primaryGlow);
                CreateGlowBox("FinishRuneJambR", sanct.transform, new Vector3(halfW, 1.88f, -0.18f), new Vector3(0.14f, 3.65f, 0.14f), primaryGlow);

                // Glowing diamond keystone emblem perched cleanly in the upper arch crown
                GameObject keystone = CreateGlowBox("FinishKeystoneDiamond", sanct.transform, new Vector3(0f, 6.65f, -0.28f), new Vector3(0.75f, 0.75f, 0.22f), secondaryGlow);
                keystone.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

                // Subtle translucent rune energy curtain tucked neatly INSIDE the stone opening (never peeking past arch stones!)
                GameObject veil = CreateGlowBox("FinishEnergyCurtain", sanct.transform, new Vector3(0f, 2.15f, 0.35f), new Vector3(halfW * 1.80f, 4.15f, 0.05f), veilMat);
                veil.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // Flanking vertical light beacon pylons on the front corners of the finish altar
                CreateGlowBox("SanctuaryBeaconL", sanct.transform, new Vector3(-7.4f, 3.2f, -9.5f), new Vector3(0.28f, 6.4f, 0.28f), primaryGlow);
                CreateGlowBox("SanctuaryBeaconR", sanct.transform, new Vector3(7.4f, 3.2f, -9.5f), new Vector3(0.28f, 6.4f, 0.28f), primaryGlow);
                CreateGlowBox("SanctuaryBeaconCapL", sanct.transform, new Vector3(-7.4f, 6.6f, -9.5f), new Vector3(0.55f, 0.55f, 0.55f), secondaryGlow);
                CreateGlowBox("SanctuaryBeaconCapR", sanct.transform, new Vector3(7.4f, 6.6f, -9.5f), new Vector3(0.55f, 0.55f, 0.55f), secondaryGlow);

                // C. Crisp glowing engraved FINISH SANCTUARY world-space banner cleanly ABOVE the top stone ring (zero overlap!)
                var titleGo = new GameObject("FinishSanctuaryBanner");
                titleGo.transform.SetParent(sanct.transform, false);
                titleGo.transform.localPosition = new Vector3(0f, 10.35f, -0.35f);
                titleGo.transform.localRotation = Quaternion.identity;
                var tmp = titleGo.AddComponent<TextMeshPro>();
                tmp.rectTransform.sizeDelta = new Vector2(12f, 2.2f);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 7.2f;
                tmp.characterSpacing = 5f;
                tmp.fontStyle = FontStyles.Bold;
                Material engravedMat = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_TMP_EngravedRunestone.mat");
                if (engravedMat != null) tmp.fontSharedMaterial = engravedMat;
                tmp.text = $"<color={secondaryHex}>✦  FINISH SANCTUARY  ✦</color>\n<size=58%><color={primaryHex}>{routeLabel}</color></size>";

                // D. Warm + character-accent sanctuary focal lights illuminating the altar deck & arch cleanly!
                CreatePointLight(sanct.transform, "FinishLight_Center", new Vector3(0f, 4.8f, -3.5f), Color.Lerp(primaryCol, Color.white, 0.45f), 14f, 26f);
                CreatePointLight(sanct.transform, "FinishLight_WarmAltar", new Vector3(0f, 3.5f, 4.5f), Hex("#FFE8B8"), 10f, 22f);
            }

            // Guarantee ZERO AudioSources
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(aud);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            return $"[FIXED] {System.IO.Path.GetFileName(scenePath)}: finishGate z=[{frontZ:F1}..{backZ:F1}] (y=[{deckTopY - 2.5f:F1}..{deckTopY + 11.5f:F1} +16m air]), clearedProps={clearedProps}, reenabledMeshes={reenabledMeshes}, sculpted glowing Finish Sanctuary installed.";
        }

        private static GameObject CreateGlowBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            return go;
        }

        private static void CreatePointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static Material CreateEmissiveMat(string name, Color col, float emMult)
        {
            string path = $"{EnvMatsDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", 0.75f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", col * emMult);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreatePortalVeilMat(string name, Color primary, Color secondary)
        {
            string path = $"{EnvMatsDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;

            // Configure URP Transparent surface cleanly
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;

            Color blended = Color.Lerp(primary, secondary, 0.25f);
            blended.a = 0.16f;
            m.SetColor("_BaseColor", blended);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
