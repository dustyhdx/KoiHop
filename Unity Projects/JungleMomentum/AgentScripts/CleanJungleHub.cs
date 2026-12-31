using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using JungleMomentum.Physics;
using JungleMomentum.Player;
using JungleMomentum.UI;

public static class CleanJungleHub
{
    private const string HubScenePath = "Assets/_JungleMomentum/Scenes/JungleHub.unity";
    private const string PrefabRoot = "Assets/_JungleMomentum/Prefabs/ImportedURP";
    private const string MatRoot = "Assets/_JungleMomentum/Art/Materials/ImportedURP";

    public static string CleanAndDressHub()
    {
        Scene hub = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
        int deletedCount = 0;

        // 1. Delete ALL AI-slop Hub clutter: Romance Chronicle kiosk, 4 Shrine Gates, neon banners,
        //    floating diamonds/altars, T-posing shrine NPCs, hot-pink warmup poles, and floating grey ocean cubes!
        string[] exactOrPrefixDeletes =
        {
            "RomanceBoardKiosk",
            "SolanaRoutePortal",
            "KoraRoutePortal",
            "VexaRoutePortal",
            "LumiRoutePortal",
            "SolanaStandDais",
            "HubWarmupPole",
            "CentralRunwayInlay",
            "FocalLight_",
            "HubRelicAltar_",
            "HubPortalBanner_",
            "HubHorizon_",
            "HubStoneLantern_",
            "HubDriftingCloud_",
            "AP4_A3_LongStone",
            "HubCourtyard_CleanDressing",
            "HubVista_NaturalCoast"
        };

        var toDestroy = new List<GameObject>();
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t == null) continue;
            string n = t.name;

            bool match = false;
            foreach (string key in exactOrPrefixDeletes)
            {
                if (n.Equals(key, StringComparison.OrdinalIgnoreCase) || n.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    match = true;
                    break;
                }
            }
            // Also delete old shrine Door arches & floating ocean Doors inside Phase5_EnvironmentDressing
            if (!match && n == "Door" && t.parent != null && t.parent.name == "Phase5_EnvironmentDressing")
                match = true;
            // Also delete any HubCharacterStandNpc anywhere in the Hub
            if (!match && t.GetComponent<HubCharacterStandNpc>() != null)
                match = true;

            if (match) toDestroy.Add(t.gameObject);
        }

        foreach (GameObject go in toDestroy)
        {
            if (go != null)
            {
                UnityEngine.Object.DestroyImmediate(go);
                deletedCount++;
            }
        }

        // 2. Clean up courtyard materials (no neon trim on floor/walls/warmup deck; warm natural stone!)
        Material matCobble = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/URP_Trail_Cobblestone.mat");
        Material matStoneWall = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/URP_AP4_Atlas1.mat");
        Material matWater = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/URP_Water_CiderLake.mat");
        Material matSky = AssetDatabase.LoadAssetAtPath<Material>("Assets/_JungleMomentum/Art/Lighting/Sky_SolanaConventCliffs_GoldenHour.mat");

        GameObject sanct = GameObject.Find("JungleHubSanctuary");
        if (sanct != null)
        {
            SetRendererMat(sanct.transform.Find("HubCourtyardFloor"), matCobble);
            SetRendererMat(sanct.transform.Find("WallNorth"), matStoneWall);
            SetRendererMat(sanct.transform.Find("WallSouth"), matStoneWall);
            SetRendererMat(sanct.transform.Find("WallWest"), matStoneWall);
            SetRendererMat(sanct.transform.Find("WallEast"), matStoneWall);
            SetRendererMat(sanct.transform.Find("WarmupDeck"), matCobble);
            SetRendererMat(sanct.transform.Find("WarmupRampSouth"), matCobble);
            SetRendererMat(sanct.transform.Find("WarmupRampNorth"), matCobble);
        }

        // Upgrade ocean surface in Hub to sunlit golden-hour water
        GameObject ocean = GameObject.Find("HubVista_VastOcean");
        if (ocean != null && matWater != null)
        {
            var r = ocean.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = matWater;
            ocean.transform.localScale = new Vector3(1400f, 1f, 1400f);
        }

        // Remove any old sparse trees under Phase5_EnvironmentDressing so we can place rich natural groves cleanly
        GameObject envOld = GameObject.Find("Phase5_EnvironmentDressing");
        if (envOld != null)
        {
            var oldTrees = new List<GameObject>();
            for (int i = 0; i < envOld.transform.childCount; i++)
            {
                Transform ch = envOld.transform.GetChild(i);
                if (ch.name.StartsWith("F1_Tree")) oldTrees.Add(ch.gameObject);
            }
            foreach (GameObject ot in oldTrees) UnityEngine.Object.DestroyImmediate(ot);
        }

        // 3. Rebuild ArenaGeometryProvider cleanly (ZERO phantom shrine/kiosk colliders, 0 Jump Pads, 0 hot-pink poles!)
        var provider = UnityEngine.Object.FindAnyObjectByType<ArenaGeometryProvider>();
        if (provider != null)
        {
            var arena = new ArenaGeometry
            {
                BoundsHalfSize = 25.0f,
                HasFloorPlane = true,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -24.5f, MaxX = 24.5f, MinZ = -24.5f, MaxZ = 24.5f }
            };

            // Courtyard floor + 4 perimeter low parapets
            arena.Boxes.Add(new ArenaBox { Id = "HubCourtyardFloor", MinX = -26f, MaxX = 26f, MinY = -2f, MaxY = 0f, MinZ = -26f, MaxZ = 26f });
            arena.Boxes.Add(new ArenaBox { Id = "WallNorth", MinX = -26f, MaxX = 26f, MinY = 0f, MaxY = 0.7f, MinZ = 24.5f, MaxZ = 26f });
            arena.Boxes.Add(new ArenaBox { Id = "WallSouth", MinX = -26f, MaxX = 26f, MinY = 0f, MaxY = 0.7f, MinZ = -26f, MaxZ = -24.5f });
            arena.Boxes.Add(new ArenaBox { Id = "WallWest", MinX = -26f, MaxX = -24.5f, MinY = 0f, MaxY = 0.7f, MinZ = -26f, MaxZ = 26f });
            arena.Boxes.Add(new ArenaBox { Id = "WallEast", MinX = 24.5f, MaxX = 26f, MinY = 0f, MaxY = 0.7f, MinZ = -26f, MaxZ = 26f });

            // Natural stone warmup terrace & ramps on east edge (visuals exist cleanly!)
            arena.Boxes.Add(new ArenaBox { Id = "WarmupDeck", MinX = 15f, MaxX = 22f, MinY = 0f, MaxY = 2.2f, MinZ = -6f, MaxZ = 6f });
            arena.Ramps.Add(new ArenaRamp { Id = "WarmupRampSouth", MinX = 15f, MaxX = 22f, MinZ = -12f, MaxZ = -6f, BaseY = 0f, TopY = 2.2f, RiseDir = RampRiseDir.PosZ });
            arena.Ramps.Add(new ArenaRamp { Id = "WarmupRampNorth", MinX = 15f, MaxX = 22f, MinZ = 6f, MaxZ = 12f, BaseY = 0f, TopY = 2.2f, RiseDir = RampRiseDir.NegZ });

            // East & West reflecting sanctuary basins (low stone rims)
            arena.Boxes.Add(new ArenaBox { Id = "EastBasinN", MinX = 5.6f, MaxX = 14.4f, MinY = 0f, MaxY = 0.6f, MinZ = -13.5f, MaxZ = -12.9f });
            arena.Boxes.Add(new ArenaBox { Id = "EastBasinS", MinX = 5.6f, MaxX = 14.4f, MinY = 0f, MaxY = 0.6f, MinZ = -19.5f, MaxZ = -18.9f });
            arena.Boxes.Add(new ArenaBox { Id = "EastBasinE", MinX = 13.8f, MaxX = 14.4f, MinY = 0f, MaxY = 0.6f, MinZ = -18.9f, MaxZ = -13.5f });
            arena.Boxes.Add(new ArenaBox { Id = "EastBasinW", MinX = 5.6f, MaxX = 6.2f, MinY = 0f, MaxY = 0.6f, MinZ = -18.9f, MaxZ = -13.5f });

            arena.Boxes.Add(new ArenaBox { Id = "WestBasinN", MinX = -17.8f, MaxX = -9.8f, MinY = 0f, MaxY = 0.6f, MinZ = -15.8f, MaxZ = -15.2f });
            arena.Boxes.Add(new ArenaBox { Id = "WestBasinS", MinX = -17.8f, MaxX = -9.8f, MinY = 0f, MaxY = 0.6f, MinZ = -21.2f, MaxZ = -20.6f });
            arena.Boxes.Add(new ArenaBox { Id = "WestBasinE", MinX = -10.4f, MaxX = -9.8f, MinY = 0f, MaxY = 0.6f, MinZ = -20.6f, MaxZ = -15.8f });
            arena.Boxes.Add(new ArenaBox { Id = "WestBasinW", MinX = -17.8f, MaxX = -17.2f, MinY = 0f, MaxY = 0.6f, MinZ = -20.6f, MaxZ = -15.8f });

            provider.SetArenaData(arena, new Vector3(0f, 0f, -10f), 0f);
            EditorUtility.SetDirty(provider);
        }

        // 4. Cleanly rebind JungleHubController
        var hubCtrl = UnityEngine.Object.FindAnyObjectByType<JungleHubController>();
        if (hubCtrl != null)
        {
            var so = new SerializedObject(hubCtrl);
            var player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();
            var phone = UnityEngine.Object.FindAnyObjectByType<SmartphoneHud>();
            if (so.FindProperty("player") != null) so.FindProperty("player").objectReferenceValue = player;
            if (so.FindProperty("smartphoneHud") != null) so.FindProperty("smartphoneHud").objectReferenceValue = phone;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hubCtrl);
        }

        // 5. Dress Hub Courtyard Edge with Natural Weathered Stone Parapets & Real ImportedURP Coastal Cliffs, Pines, Broadleaf Groves & Distant Layered Mountain Islands!
        var dressRoot = new GameObject("HubVista_NaturalCoast");
        var rng = new System.Random(2026);
        int placed = 0;

        // Weathered AP4 stone wall parapets & stone corner piers framing the courtyard cleanly
        for (int i = -2; i <= 2; i++)
        {
            float off = i * 9.5f;
            if (Mathf.Abs(i) >= 1) // Leave scenic open north overlook vista!
            {
                Place("Ruins_Arches_Towers/URP_Ruin_StoneWall3", dressRoot.transform, new Vector3(off, -0.1f, 25.0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.1f, 0.95f, 2.2f), ref placed);
            }
            Place("Ruins_Arches_Towers/URP_Ruin_StoneWall3", dressRoot.transform, new Vector3(off, -0.1f, -25.0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.1f, 0.95f, 2.2f), ref placed);
            Place("Ruins_Arches_Towers/URP_Ruin_StoneWall3", dressRoot.transform, new Vector3(-25.0f, -0.1f, off), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.1f, 0.95f, 2.2f), ref placed);
            Place("Ruins_Arches_Towers/URP_Ruin_StoneWall3", dressRoot.transform, new Vector3(25.0f, -0.1f, off), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.1f, 0.95f, 2.2f), ref placed);
        }

        // Charming stone well & weathered stone benches/blocks in quiet courtyard corners (zero neon!)
        Place("Props/URP_Prop_Well", dressRoot.transform, new Vector3(-16.5f, 0f, 15.5f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.15f, ref placed);
        Place("Ruins_Arches_Towers/URP_Ruin_StoneBlock1", dressRoot.transform, new Vector3(-21f, 0f, 20f), Quaternion.Euler(0f, 45f, 0f), Vector3.one * 2.1f, ref placed);
        Place("Ruins_Arches_Towers/URP_Ruin_StoneBlock4", dressRoot.transform, new Vector3(21f, 0f, 20f), Quaternion.Euler(0f, -35f, 0f), Vector3.one * 2.2f, ref placed);

        // Grounded coastal rock foundation hugging ALL 4 sides of the Hub courtyard platform down into the sea!
        for (int a = 0; a < 20; a++)
        {
            float ang = a * (360f / 20f) * Mathf.Deg2Rad;
            float rad = 32f + (float)(rng.NextDouble() * 5.0);
            Vector3 p = new Vector3(Mathf.Cos(ang) * rad, -9.2f, Mathf.Sin(ang) * rad);
            string cliffPrefab = (a % 2 == 0) ? "CliffWalls_Rocks/URP_Cliff_BroadFace_A" : "CliffWalls_Rocks/URP_Cliff_BroadFace_B";
            float s = 0.9f + (float)(rng.NextDouble() * 0.45);
            Place(cliffPrefab, dressRoot.transform, p, Quaternion.Euler(0f, a * 29f, 0f), new Vector3(s * 1.2f, s * 0.95f, s * 1.1f), ref placed);
        }

        // Lush coastal pine & broadleaf groves hugging the courtyard perimeter cliffs (clustered naturally!)
        Vector3[] groveAnchors =
        {
            new Vector3(-31f, -2.5f, 22f), new Vector3(-35f, -3.0f, 10f), new Vector3(-32f, -2.5f, -12f),
            new Vector3(-28f, -2.5f, -30f), new Vector3(28f, -2.5f, -30f), new Vector3(33f, -2.5f, -10f),
            new Vector3(34f, -2.5f, 16f), new Vector3(28f, -2.5f, 28f), new Vector3(-24f, -2.5f, 30f),
            new Vector3(0f, -3.5f, -34f)
        };
        string[] treeChoices =
        {
            "Trees_Bushes_Grass_Flowers/URP_Tree_PineGreen",
            "Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafGreen",
            "Trees_Bushes_Grass_Flowers/URP_Tree_Coastal1",
            "Trees_Bushes_Grass_Flowers/URP_Tree_Coastal2",
            "Trees_Bushes_Grass_Flowers/URP_Tree_OakBroadleaf"
        };
        for (int i = 0; i < groveAnchors.Length; i++)
        {
            Vector3 baseP = groveAnchors[i];
            for (int k = 0; k < 3; k++)
            {
                Vector3 jitter = new Vector3((float)(rng.NextDouble() - 0.5) * 9f, (float)(rng.NextDouble() - 0.5) * 1.2f, (float)(rng.NextDouble() - 0.5) * 9f);
                string tp = treeChoices[(i + k) % treeChoices.Length];
                float sc = 1.15f + (float)(rng.NextDouble() * 0.55);
                Place(tp, dressRoot.transform, baseP + jitter, Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * sc, ref placed);
            }
            Place("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalHigh", dressRoot.transform, baseP + new Vector3(2.5f, 1.5f, -1.5f), Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * 1.5f, ref placed);
        }

        // Wildflowers & soft bushes tucked along courtyard stone parapet corners
        Vector3[] flowerSpots =
        {
            new Vector3(-22f, 0f, 22f), new Vector3(22f, 0f, 22f), new Vector3(-22f, 0f, -22f), new Vector3(22f, 0f, -22f),
            new Vector3(-23f, 0f, 8f), new Vector3(-23f, 0f, -6f), new Vector3(23f, 0f, 14f), new Vector3(23f, 0f, -14f),
            new Vector3(-12f, 0f, 23f), new Vector3(12f, 0f, 23f)
        };
        for (int i = 0; i < flowerSpots.Length; i++)
        {
            Place("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalLow", dressRoot.transform, flowerSpots[i], Quaternion.Euler(0f, i * 53f, 0f), Vector3.one * 0.95f, ref placed);
            Place(i % 2 == 0 ? "Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch1" : "Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch2",
                dressRoot.transform, flowerSpots[i] + new Vector3(0.9f, 0.02f, -0.7f), Quaternion.Euler(0f, i * 80f, 0f), Vector3.one * 1.4f, ref placed);
            Place("Trees_Bushes_Grass_Flowers/URP_Grass_Tuft", dressRoot.transform, flowerSpots[i] + new Vector3(-0.7f, 0.02f, 0.6f), Quaternion.Euler(0f, i * 40f, 0f), Vector3.one * 0.9f, ref placed);
        }

        // Layered 360° distant alpine mountain islands & mid-distance tree-crowned coastal hills (ZERO grey cubes, ZERO empty horizon!)
        for (int i = 0; i < 16; i++)
        {
            float ang = (i * 22.5f + 7f) * Mathf.Deg2Rad;
            float dist = 310f + (i % 3) * 55f;
            Vector3 mp = new Vector3(Mathf.Cos(ang) * dist, -18f, Mathf.Sin(ang) * dist);
            string mPrefab = (i % 2 == 0) ? "Mountains_Peaks/URP_Mountain_BroadPeak_A" : "Mountains_Peaks/URP_Mountain_BroadPeak_B";
            float sx = 1.05f + (i % 3) * 0.25f;
            float sy = 0.72f + (i % 4) * 0.18f;
            Place(mPrefab, dressRoot.transform, mp, Quaternion.Euler(0f, i * 37f, 0f), new Vector3(sx, sy, sx * 0.9f), ref placed);

            // Add pine cluster on closer mid-ground island flanks
            if (i % 2 == 0)
            {
                Vector3 inshore = new Vector3(Mathf.Cos(ang) * 145f, -10f, Mathf.Sin(ang) * 145f);
                Place("Mountains_Peaks/URP_Mountain_HeadlandMassif", dressRoot.transform, inshore, Quaternion.Euler(0f, i * 61f, 0f), new Vector3(0.95f, 0.72f, 0.95f), ref placed);
                Place("Trees_Bushes_Grass_Flowers/URP_Tree_PineGreen", dressRoot.transform, inshore + new Vector3(0f, 15f, 0f), Quaternion.Euler(0f, i * 25f, 0f), Vector3.one * 2.1f, ref placed);
                Place("Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafGreen", dressRoot.transform, inshore + new Vector3(8f, 12f, 6f), Quaternion.Euler(0f, i * 85f, 0f), Vector3.one * 1.8f, ref placed);
            }
        }
        // Far outer misty mountain silhouette ring (470-550m)
        for (int i = 0; i < 14; i++)
        {
            float ang = (i * (360f / 14f) + 12f) * Mathf.Deg2Rad;
            float dist = 470f + (i % 2) * 65f;
            Vector3 fp = new Vector3(Mathf.Cos(ang) * dist, -14f, Mathf.Sin(ang) * dist);
            Place("Mountains_Peaks/URP_Mountain_DistantRidge", dressRoot.transform, fp, Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f), new Vector3(1.55f, 1.35f, 1.3f), ref placed);
        }

        // Scenic boats gently moored on the sunlit bay
        Place("Props/URP_Prop_SmallBoat", dressRoot.transform, new Vector3(-52f, -8.2f, 48f), Quaternion.Euler(0f, 38f, 0f), Vector3.one * 2.4f, ref placed);
        Place("Props/URP_Prop_SmallBoat", dressRoot.transform, new Vector3(58f, -8.2f, 64f), Quaternion.Euler(0f, -45f, 0f), Vector3.one * 2.4f, ref placed);

        // 6. Warm Golden-Hour Lighting & Misty Atmosphere for JungleHub
        if (matSky != null) RenderSettings.skybox = matSky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#8BAED8");
        RenderSettings.ambientEquatorColor = Hex("#D6C6B8");
        RenderSettings.ambientGroundColor = Hex("#525468");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = Hex("#B8BCD0");
        RenderSettings.fogDensity = 0.00145f;

        GameObject sunGo = GameObject.Find("SunLight");
        if (sunGo != null)
        {
            sunGo.transform.rotation = Quaternion.Euler(21f, 38f, 0f);
            Light sun = sunGo.GetComponent<Light>();
            if (sun != null)
            {
                sun.color = Hex("#FFDF9E");
                sun.intensity = 2.15f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.72f;
            }
        }

        // Strip any AudioSources anywhere in Hub
        int audStripped = 0;
        foreach (AudioSource a in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
        {
            UnityEngine.Object.DestroyImmediate(a);
            audStripped++;
        }

        EditorSceneManager.MarkSceneDirty(hub);
        EditorSceneManager.SaveScene(hub, HubScenePath);
        AssetDatabase.SaveAssets();

        return $"JungleHub cleaned! DeletedClutter={deletedCount}, PlacedImportedURP={placed}, AudioStripped={audStripped}";
    }

    private static void SetRendererMat(Transform t, Material mat)
    {
        if (t == null || mat == null) return;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterial = mat;
    }

    private static void Place(string relPath, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, ref int count)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/{relPath}.prefab");
        if (prefab == null) return;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.transform.position = pos;
        inst.transform.rotation = rot;
        inst.transform.localScale = scale;
        count++;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
