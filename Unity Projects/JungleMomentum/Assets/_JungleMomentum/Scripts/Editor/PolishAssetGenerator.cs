using System;
using System.IO;
using UniVRM10;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using JungleMomentum.Player;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Generates crisp antialiased uGUI sprites (9-sliced rounded cards, pills, hairline borders,
    /// smooth radial rings, cinematic gradients), soft organic VFX textures (tapered wind wisps,
    /// ground-skimming dust puffs), and real in-engine Poiyomi-lit VRM 1.0 portrait snapshots of
    /// Solana, Kora, Vexa, and Lumi posed in sunlit Hub & signature biome backdrops.
    /// Respects all Hard Locks — never modifies any .vrm or Solana mesh asset.
    /// </summary>
    public static class PolishAssetGenerator
    {
        public const string UiArtDir = "Assets/_JungleMomentum/Art/UI";
        public const string PortraitsDir = UiArtDir + "/Portraits";
        public const string VfxArtDir = "Assets/_JungleMomentum/Art/VFX";

        private const string HubScenePath = "Assets/_JungleMomentum/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = "Assets/_JungleMomentum/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = "Assets/_JungleMomentum/Scenes/Route_Lumi_SpireAscent.unity";

        private static readonly HumanBodyBones[] LeftFingerIds =
        {
            HumanBodyBones.LeftThumbProximal,  HumanBodyBones.LeftThumbIntermediate,  HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal,  HumanBodyBones.LeftIndexIntermediate,  HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal,   HumanBodyBones.LeftRingIntermediate,   HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
        };

        private static readonly HumanBodyBones[] RightFingerIds =
        {
            HumanBodyBones.RightThumbProximal,  HumanBodyBones.RightThumbIntermediate,  HumanBodyBones.RightThumbDistal,
            HumanBodyBones.RightIndexProximal,  HumanBodyBones.RightIndexIntermediate,  HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal,   HumanBodyBones.RightRingIntermediate,   HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
        };

        private static readonly float[] FingerCascade = { 1.0f, 0.86f, 1.00f, 1.12f, 1.22f };

        [CliCommand("generate-polish-assets", "Generate crisp UI sprites, soft VFX textures, and real in-engine Poiyomi-lit portraits for all 4 girls", MainThreadRequired = true)]
        public static string GenerateAllAssets()
        {
            EnsureFolder(UiArtDir);
            EnsureFolder(PortraitsDir);
            EnsureFolder(VfxArtDir);

            GenerateUiSprites();
            GenerateVfxTextures();
            string portraitSummary = CaptureAllCharacterPortraits();

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return "Generated UI sprites, soft VFX textures, and in-engine portraits:\n" + portraitSummary;
        }

        public static void GenerateUiSprites()
        {
            EnsureFolder(UiArtDir);

            // 1. Rounded panel (128x128, radius 24, 9-slice border 36)
            SavePng(
                $"{UiArtDir}/UI_RoundedPanel_24.png",
                CreateRoundedRectTex(128, 128, 24f, 0f, filled: true),
                asSprite: true,
                border: new Vector4(36, 36, 36, 36));

            // 2. Rounded panel large radius for phone bezel (128x128, radius 34, 9-slice border 42)
            SavePng(
                $"{UiArtDir}/UI_PhoneBezel_34.png",
                CreateRoundedRectTex(128, 128, 34f, 0f, filled: true),
                asSprite: true,
                border: new Vector4(42, 42, 42, 42));

            // 3. Hairline rounded border (128x128, radius 24, stroke 2.5px, 9-slice border 36)
            SavePng(
                $"{UiArtDir}/UI_RoundedBorder_24.png",
                CreateRoundedRectTex(128, 128, 24f, 2.5f, filled: false),
                asSprite: true,
                border: new Vector4(36, 36, 36, 36));

            // 4. Pill / capsule (128x64, radius 31, 9-slice border 32,0,32,0)
            SavePng(
                $"{UiArtDir}/UI_RoundedPill.png",
                CreateRoundedRectTex(128, 64, 30f, 0f, filled: true),
                asSprite: true,
                border: new Vector4(32, 16, 32, 16));

            // 5. Hairline pill border
            SavePng(
                $"{UiArtDir}/UI_PillBorder.png",
                CreateRoundedRectTex(128, 64, 30f, 2.2f, filled: false),
                asSprite: true,
                border: new Vector4(32, 16, 32, 16));

            // 6. Crisp antialiased circle (128x128)
            SavePng(
                $"{UiArtDir}/UI_Circle.png",
                CreateCircleTex(128),
                asSprite: true,
                border: Vector4.zero);

            // 7. Crisp smooth radial ring for DMC Style badge (256x256, innerR 0.78, outerR 0.94)
            SavePng(
                $"{UiArtDir}/UI_StyleRing.png",
                CreateRingTex(256, 0.76f, 0.94f),
                asSprite: true,
                border: Vector4.zero);

            // 8. Thin radial background track ring
            SavePng(
                $"{UiArtDir}/UI_StyleRingTrack.png",
                CreateRingTex(256, 0.79f, 0.91f),
                asSprite: true,
                border: Vector4.zero);

            // 9. Smooth bottom-to-top dark gradient for portrait overlays & Date Scene framing
            SavePng(
                $"{UiArtDir}/UI_GradientBottom.png",
                CreateVerticalGradientTex(16, 256, bottomAlpha: 1f, topAlpha: 0f, power: 1.55f),
                asSprite: true,
                border: Vector4.zero);
        }

        public static void GenerateVfxTextures()
        {
            EnsureFolder(VfxArtDir);

            // 1. Ultra-soft organic tapered wind wisp (256x64): smooth feathered ribbon, zero sharp edges
            var wisp = new Texture2D(256, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                float ny = (y + 0.5f) / 64f * 2f - 1f; // -1..1
                for (int x = 0; x < 256; x++)
                {
                    float nx = (x + 0.5f) / 256f; // 0..1
                    // Organic asymmetric taper: soft leading head at ~0.72, long wispy fading tail toward 0
                    float lengthEnv = Mathf.Pow(Mathf.Sin(nx * Mathf.PI), 1.45f) * Mathf.SmoothStep(0f, 0.25f, nx) * Mathf.SmoothStep(1f, 0.72f, nx);
                    // Gentle wavy centerline so wisp curves organically
                    float waveOffset = Mathf.Sin(nx * Mathf.PI * 2.0f) * 0.14f;
                    float widthAtX = Mathf.Lerp(0.18f, 0.55f, Mathf.Sin(nx * Mathf.PI));
                    float dy = Mathf.Abs(ny - waveOffset) / Mathf.Max(0.05f, widthAtX);
                    float crossEnv = Mathf.Exp(-dy * dy * 2.8f);
                    float a = Mathf.Clamp01(lengthEnv * crossEnv * 1.15f);
                    wisp.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            wisp.Apply();
            SavePng($"{VfxArtDir}/VFX_WindWispSoft.png", wisp, asSprite: false, border: Vector4.zero);

            // 2. Soft sunlit ground dust puff (128x128): organic cloud falloff with subtle perlin breakup
            var dust = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 128f * 2f - 1f;
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x + 0.5f) / 128f * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float n1 = Mathf.PerlinNoise(nx * 2.4f + 5.1f, ny * 2.4f + 3.7f);
                    float n2 = Mathf.PerlinNoise(nx * 5.2f + 1.3f, ny * 5.2f + 9.4f);
                    float organic = Mathf.Lerp(0.68f, 1.12f, n1 * 0.65f + n2 * 0.35f);
                    float radial = Mathf.Clamp01(1f - r / (0.94f * organic));
                    float a = Mathf.Pow(radial, 1.75f) * 0.88f;
                    float shade = Mathf.Lerp(0.88f, 1.0f, radial * 0.6f + n1 * 0.4f);
                    dust.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            dust.Apply();
            SavePng($"{VfxArtDir}/VFX_DustPuffSoft.png", dust, asSprite: false, border: Vector4.zero);
        }

        public static string CaptureAllCharacterPortraits()
        {
            EnsureFolder(PortraitsDir);
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            var log = new System.Text.StringBuilder();

            try
            {
                // 1. Primary sunlit Jungle Hub portraits (01) from the live Poiyomi-lit Hub characters!
                EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
                CaptureHubPortrait("solana", "Solana", 0, new Vector3(0.0f, -0.02f, 0f), 14f, 1.24f, "Portrait_Solana_01.png", log);
                CaptureHubPortrait("kora", "NPC_KORA", 1, new Vector3(0.0f, 0.02f, 0f), -12f, 1.38f, "Portrait_Kora_01.png", log);
                CaptureHubPortrait("vexa", "NPC_VEXA", 2, new Vector3(0.0f, -0.02f, 0f), 16f, 1.26f, "Portrait_Vexa_01.png", log);
                CaptureHubPortrait("lumi", "NPC_LUMI", 3, new Vector3(0.0f, -0.01f, 0f), -14f, 1.22f, "Portrait_Lumi_01.png", log);

                // 2. Signature biome shots (02 = scenic 3/4 waist-up, 03 = warm close-up smile unlock photo)
                CaptureRouteBiomePortraits(SolanaRoutePath, "Solana", "solana", 1.56f, 1.12f, "Portrait_Solana_02.png", "Portrait_Solana_03.png", log);
                CaptureRouteBiomePortraits(KoraRoutePath, "Kora", "kora", 1.68f, 1.28f, "Portrait_Kora_02.png", "Portrait_Kora_03.png", log);
                CaptureRouteBiomePortraits(VexaRoutePath, "Vexa", "vexa", 1.58f, 1.14f, "Portrait_Vexa_02.png", "Portrait_Vexa_03.png", log);
                CaptureRouteBiomePortraits(LumiRoutePath, "Lumi", "lumi", 1.54f, 1.10f, "Portrait_Lumi_02.png", "Portrait_Lumi_03.png", log);
            }
            finally
            {
                string returnPath = string.IsNullOrEmpty(prevScenePath) ? HubScenePath : prevScenePath;
                EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
            }

            return log.ToString();
        }

        private static void CaptureHubPortrait(
            string charId,
            string npcHintName,
            int castIndex,
            Vector3 lookOffset,
            float yawOffsetDeg,
            float dist,
            string fileName,
            System.Text.StringBuilder log)
        {
            Vrm10Instance vrm = FindCharacterVrmInActiveScene(charId, npcHintName);
            if (vrm == null)
            {
                log.AppendLine($"[WARN] Could not find Vrm10Instance for {charId} in JungleHub.");
                return;
            }

            // Temporarily enable if inactive (e.g. player cast rig), pose naturally, render, then restore
            bool wasActive = vrm.gameObject.activeSelf;
            GameObject parentToRestore = null;
            bool parentWasActive = true;
            if (!vrm.gameObject.activeInHierarchy)
            {
                Transform cur = vrm.transform;
                while (cur != null && !cur.gameObject.activeSelf)
                {
                    parentToRestore = cur.gameObject;
                    parentWasActive = false;
                    cur.gameObject.SetActive(true);
                    cur = cur.parent;
                }
            }
            vrm.gameObject.SetActive(true);

            var savedPose = SnapshotHumanoidPose(vrm);
            try
            {
                ApplyNaturalPortraitPose(vrm, charId, variant: 0);
                RenderPortraitFromVrm(vrm, 512, 640, dist, 28f, yawOffsetDeg, -0.05f, lookOffset, $"{PortraitsDir}/{fileName}");
                log.AppendLine($"[OK] Captured {fileName} from {vrm.gameObject.name} in JungleHub");
            }
            finally
            {
                RestoreHumanoidPose(savedPose);
                vrm.gameObject.SetActive(wasActive);
                if (parentToRestore != null && !parentWasActive)
                    parentToRestore.SetActive(false);
            }
        }

        private static void CaptureRouteBiomePortraits(
            string scenePath,
            string displayName,
            string charId,
            float biomeDist,
            float closeupDist,
            string biomeFile,
            string closeupFile,
            System.Text.StringBuilder log)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Vrm10Instance vrm = FindCharacterVrmInActiveScene(charId, displayName);
            if (vrm == null)
            {
                log.AppendLine($"[WARN] Could not find Vrm10Instance for {charId} in {scenePath}");
                return;
            }

            bool wasActive = vrm.gameObject.activeSelf;
            vrm.gameObject.SetActive(true);
            var savedPose = SnapshotHumanoidPose(vrm);
            try
            {
                // Shot 02: Scenic 3/4 portrait with biome sky & ruins behind her
                ApplyNaturalPortraitPose(vrm, charId, variant: 1);
                RenderPortraitFromVrm(vrm, 512, 640, biomeDist, 32f, -22f, -0.08f, new Vector3(0f, -0.04f, 0f), $"{PortraitsDir}/{biomeFile}");
                log.AppendLine($"[OK] Captured {biomeFile} in {Path.GetFileNameWithoutExtension(scenePath)}");

                // Shot 03: Warm close-up smiling portrait (Heart-unlock photo)
                ApplyNaturalPortraitPose(vrm, charId, variant: 2);
                RenderPortraitFromVrm(vrm, 512, 640, closeupDist, 26f, 10f, -0.02f, new Vector3(0f, 0.01f, 0f), $"{PortraitsDir}/{closeupFile}");
                log.AppendLine($"[OK] Captured {closeupFile} in {Path.GetFileNameWithoutExtension(scenePath)}");
            }
            finally
            {
                RestoreHumanoidPose(savedPose);
                vrm.gameObject.SetActive(wasActive);
            }
        }

        private static Vrm10Instance FindCharacterVrmInActiveScene(string charId, string hintName)
        {
            Vrm10Instance[] all = UnityEngine.Object.FindObjectsByType<Vrm10Instance>(FindObjectsInactive.Include);

            // First prefer Hub Stand NPCs when in Hub (they stand in scenic sunlit spots!)
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                Transform p = all[i].transform.parent;
                if (p != null && p.name.IndexOf(hintName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return all[i];
            }

            // Next match active Vrm10Instance by character id in name or hierarchy
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].gameObject.activeInHierarchy) continue;
                if (HierarchyContains(all[i].transform, charId))
                    return all[i];
            }

            // Fallback: any Vrm10Instance matching charId
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (HierarchyContains(all[i].transform, charId))
                    return all[i];
            }

            return all.Length > 0 ? all[0] : null;
        }

        private static bool HierarchyContains(Transform t, string token)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (cur.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private struct PoseSnapshot
        {
            public Transform[] Bones;
            public Quaternion[] LocalRots;
            public SkinnedMeshRenderer FaceMesh;
            public float[] BlendWeights;
        }

        private static PoseSnapshot SnapshotHumanoidPose(Vrm10Instance vrm)
        {
            var snap = new PoseSnapshot();
            Animator anim = vrm.GetComponent<Animator>();
            if (anim != null && anim.isHuman)
            {
                var list = new System.Collections.Generic.List<Transform>();
                void Add(HumanBodyBones b) { Transform tf = anim.GetBoneTransform(b); if (tf != null) list.Add(tf); }
                Add(HumanBodyBones.Spine);
                Add(HumanBodyBones.Chest);
                Add(HumanBodyBones.UpperChest);
                Add(HumanBodyBones.Neck);
                Add(HumanBodyBones.Head);
                Add(HumanBodyBones.LeftShoulder);
                Add(HumanBodyBones.RightShoulder);
                Add(HumanBodyBones.LeftUpperArm);
                Add(HumanBodyBones.RightUpperArm);
                Add(HumanBodyBones.LeftLowerArm);
                Add(HumanBodyBones.RightLowerArm);
                Add(HumanBodyBones.LeftHand);
                Add(HumanBodyBones.RightHand);
                for (int i = 0; i < LeftFingerIds.Length; i++) Add(LeftFingerIds[i]);
                for (int i = 0; i < RightFingerIds.Length; i++) Add(RightFingerIds[i]);

                snap.Bones = list.ToArray();
                snap.LocalRots = new Quaternion[snap.Bones.Length];
                for (int i = 0; i < snap.Bones.Length; i++)
                    snap.LocalRots[i] = snap.Bones[i].localRotation;
            }

            // Find Face SkinnedMeshRenderer with blendshapes
            foreach (SkinnedMeshRenderer smr in vrm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 5 &&
                    smr.name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    snap.FaceMesh = smr;
                    snap.BlendWeights = new float[smr.sharedMesh.blendShapeCount];
                    for (int i = 0; i < snap.BlendWeights.Length; i++)
                        snap.BlendWeights[i] = smr.GetBlendShapeWeight(i);
                    break;
                }
            }
            return snap;
        }

        private static void RestoreHumanoidPose(PoseSnapshot snap)
        {
            if (snap.Bones != null)
            {
                for (int i = 0; i < snap.Bones.Length; i++)
                {
                    if (snap.Bones[i] != null)
                        snap.Bones[i].localRotation = snap.LocalRots[i];
                }
            }
            if (snap.FaceMesh != null && snap.BlendWeights != null)
            {
                for (int i = 0; i < snap.BlendWeights.Length; i++)
                    snap.FaceMesh.SetBlendShapeWeight(i, snap.BlendWeights[i]);
            }
        }

        private static void ApplyNaturalPortraitPose(Vrm10Instance vrm, string charId, int variant)
        {
            Animator anim = vrm.GetComponent<Animator>();
            if (anim == null || !anim.isHuman) return;

            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform lSh = anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
            Transform rSh = anim.GetBoneTransform(HumanBodyBones.RightShoulder);
            Transform lUp = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rUp = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform lLow = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform rLow = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);

            // Relax arms naturally down from T-pose (same proven angles as HubCharacterStandNpc)
            if (lSh != null) lSh.localRotation *= Quaternion.Euler(0f, 0f, -2f);
            if (rSh != null) rSh.localRotation *= Quaternion.Euler(0f, 0f, 2f);
            if (lUp != null) lUp.localRotation *= Quaternion.Euler(-4f, 0f, 67f);
            if (rUp != null) rUp.localRotation *= Quaternion.Euler(-4f, 0f, -67f);
            if (lLow != null) lLow.localRotation *= Quaternion.Euler(0f, 18f, -2f);
            if (rLow != null) rLow.localRotation *= Quaternion.Euler(0f, -18f, 2f);
            if (lHand != null) lHand.localRotation *= Quaternion.Euler(-6f, 0f, 3f);
            if (rHand != null) rHand.localRotation *= Quaternion.Euler(-6f, 0f, -3f);

            // Relaxed fingers
            ApplyRelaxedFingers(anim, LeftFingerIds, 1f);
            ApplyRelaxedFingers(anim, RightFingerIds, -1f);

            // Character-specific natural head tilt & subtle turn so each portrait feels alive and distinct
            float headTilt = charId switch
            {
                "solana" => variant == 2 ? 3.5f : -2.0f,
                "kora" => variant == 2 ? -5.0f : 4.5f,
                "vexa" => variant == 2 ? 4.0f : -4.5f,
                "lumi" => variant == 2 ? -6.0f : 5.0f,
                _ => 0f
            };
            float headYaw = variant == 1 ? 10f : (variant == 2 ? -5f : -6f);
            float chestYaw = variant == 1 ? 8f : -4f;

            if (spine != null) spine.localRotation *= Quaternion.Euler(1.5f, 0f, 0f);
            if (chest != null) chest.localRotation *= Quaternion.Euler(0f, chestYaw, 0f);
            if (head != null) head.localRotation *= Quaternion.Euler(-2.5f, headYaw, headTilt);

            // Subtle facial smile / character expression via Face SkinnedMeshRenderer blendshapes (no double-stacking!)
            foreach (SkinnedMeshRenderer smr in vrm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null || smr.sharedMesh.blendShapeCount <= 5) continue;
                if (smr.name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) < 0) continue;

                Mesh m = smr.sharedMesh;
                bool setMouth = false;
                bool setEye = false;
                for (int i = 0; i < m.blendShapeCount; i++)
                {
                    string bn = m.GetBlendShapeName(i);
                    if (!setMouth && bn.IndexOf("Fcl_MTH_Fun", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        float w = variant == 2
                            ? (charId == "solana" ? 34f : 58f)
                            : (charId == "lumi" ? 42f : (charId == "kora" ? 28f : (charId == "solana" ? 18f : 24f)));
                        smr.SetBlendShapeWeight(i, w);
                        setMouth = true;
                    }
                    else if (!setEye && variant == 2 && charId != "solana" &&
                             bn.IndexOf("Fcl_EYE_Joy", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        smr.SetBlendShapeWeight(i, charId == "lumi" ? 32f : 20f);
                        setEye = true;
                    }
                }
                break;
            }
        }

        private static void ApplyRelaxedFingers(Animator anim, HumanBodyBones[] ids, float sign)
        {
            Transform b0 = anim.GetBoneTransform(ids[0]);
            Transform b1 = anim.GetBoneTransform(ids[1]);
            Transform b2 = anim.GetBoneTransform(ids[2]);
            if (b0 != null) b0.localRotation *= Quaternion.Euler(0f, sign * 14f, sign * 26f);
            if (b1 != null) b1.localRotation *= Quaternion.Euler(0f, sign * 8f, sign * 16f);
            if (b2 != null) b2.localRotation *= Quaternion.Euler(0f, 0f, sign * 12f);
            for (int f = 1; f < 5; f++)
            {
                float c = FingerCascade[f];
                int idx = f * 3;
                Transform p = anim.GetBoneTransform(ids[idx]);
                Transform m = anim.GetBoneTransform(ids[idx + 1]);
                Transform d = anim.GetBoneTransform(ids[idx + 2]);
                if (p != null) p.localRotation *= Quaternion.Euler(0f, 0f, sign * 24f * c);
                if (m != null) m.localRotation *= Quaternion.Euler(0f, 0f, sign * 30f * c);
                if (d != null) d.localRotation *= Quaternion.Euler(0f, 0f, sign * 18f * c);
            }
        }

        private static void RenderPortraitFromVrm(
            Vrm10Instance vrm,
            int width,
            int height,
            float distance,
            float fov,
            float yawOffsetDeg,
            float pitchOffsetY,
            Vector3 lookOffset,
            string assetPath)
        {
            Animator anim = vrm.GetComponent<Animator>();
            Transform head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;

            Vector3 fwd = vrm.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 headPos = head != null ? head.position + Vector3.up * 0.04f : vrm.transform.position + Vector3.up * 1.48f;
            Vector3 target = headPos + Vector3.up * pitchOffsetY + lookOffset;

            Vector3 camDir = Quaternion.Euler(0f, yawOffsetDeg, 0f) * fwd;
            Vector3 camPos = target + camDir * distance + Vector3.up * 0.05f;

            // Create temporary URP portrait camera using pure scene Poiyomi lighting (no harsh front blow-out fill!)
            var camGo = new GameObject("_TempPortraitCamera");
            RenderTexture rt = null;
            try
            {
                camGo.transform.position = camPos;
                camGo.transform.rotation = Quaternion.LookRotation((target - camPos).normalized, Vector3.up);

                Camera cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 400f;
                cam.allowHDR = true;
                cam.allowMSAA = true;
                cam.cullingMask = ~0;

                var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
                urpData.renderPostProcessing = true;
                urpData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.antiAliasing = 4;
                rt.Create();

                cam.targetTexture = rt;
                cam.Render();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                SavePng(assetPath, tex, asSprite: true, border: Vector4.zero);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                Camera tmpCam = camGo != null ? camGo.GetComponent<Camera>() : null;
                if (tmpCam != null)
                    tmpCam.targetTexture = null;
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static Texture2D CreateRoundedRectTex(int width, int height, float radius, float strokeWidth, bool filled)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(halfW, halfH) - 1f);

            for (int y = 0; y < height; y++)
            {
                float py = (y + 0.5f) - halfH;
                for (int x = 0; x < width; x++)
                {
                    float px = (x + 0.5f) - halfW;
                    float qx = Mathf.Abs(px) - (halfW - r - 1f);
                    float qy = Mathf.Abs(py) - (halfH - r - 1f);
                    float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float sdf = outDist + inDist - r;

                    float alpha;
                    if (filled)
                    {
                        alpha = Mathf.Clamp01(0.5f - sdf);
                    }
                    else
                    {
                        // True hollow inner stroke for sdf in [-strokeWidth, 0]
                        float outer = Mathf.Clamp01(0.5f - sdf);
                        float inner = Mathf.Clamp01(0.5f - (sdf + strokeWidth));
                        alpha = Mathf.Clamp01(outer * (1f - inner));
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateCircleTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float radius = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateRingTex(int size, float innerRatio, float outerRatio)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float innerR = half * innerRatio;
            float outerR = half * outerRatio;
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float aOut = Mathf.Clamp01(0.5f - (dist - outerR));
                    float aIn = Mathf.Clamp01(0.5f - (innerR - dist));
                    float a = Mathf.Clamp01(aOut * aIn);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateVerticalGradientTex(int width, int height, float bottomAlpha, float topAlpha, float power)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / (height - 1);
                float a = Mathf.Lerp(bottomAlpha, topAlpha, Mathf.Pow(t, power));
                Color c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < width; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        private static void SavePng(string assetPath, Texture2D tex, bool asSprite, Vector4 border)
        {
            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = asSprite ? TextureImporterType.Sprite : TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = !asSprite;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                if (asSprite)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spriteBorder = border;
                }
                importer.SaveAndReimport();
            }
        }

        private static void EnsureFolder(string assetDir)
        {
            string[] parts = assetDir.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
