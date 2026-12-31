using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class CaptureReviewShots
{
    private const string OutDir = "Screenshots/ConventCliffs_Review";

    public static string CaptureAllFive()
    {
        Directory.CreateDirectory(OutDir);

        // Open Convent Cliffs
        EditorSceneManager.OpenScene("Assets/_JungleMomentum/Scenes/Route_Solana_ConventCliffs.unity", OpenSceneMode.Single);
        Camera mainCam = Camera.main;
        if (mainCam == null) mainCam = Object.FindAnyObjectByType<Camera>();

        Vector3 origPos = mainCam.transform.position;
        Quaternion origRot = mainCam.transform.rotation;
        float origFov = mainCam.fieldOfView;
        float origFar = mainCam.farClipPlane;
        mainCam.farClipPlane = 4500f;

        // 1. GAME VIEW from Act 1 Grassy Cliff Overlook looking across valley, lake, bridge, Convent & layered mountains!
        RenderCamToPng(mainCam,
            new Vector3(3.5f, 77.6f, 3.5f),
            Quaternion.LookRotation((new Vector3(225f, 12f, 165f) - new Vector3(3.5f, 77.6f, 3.5f)).normalized, Vector3.up),
            62f, OutDir + "/Shot1_Overlook_GameView.png", 1600, 900);

        // 2. ELEVATED SCENE VIEW showing full mountain-ringed terrain valley and grounded curved route!
        RenderCamToPng(mainCam,
            new Vector3(-25f, 178f, -35f),
            Quaternion.LookRotation((new Vector3(235f, 16f, 195f) - new Vector3(-25f, 178f, -35f)).normalized, Vector3.up),
            58f, OutDir + "/Shot2_ValleyOverview_Elevated.png", 1600, 900);

        // 3. GAME VIEW on the Hillside Chute / Waterfall Gorge!
        RenderCamToPng(mainCam,
            new Vector3(58f, 38.5f, 176f),
            Quaternion.LookRotation((new Vector3(42f, 18f, 276f) - new Vector3(58f, 38.5f, 176f)).normalized, Vector3.up),
            62f, OutDir + "/Shot3_HillsideWaterfallGorge_GameView.png", 1600, 900);

        // 4. GAME VIEW crossing the Low Arched Stone Bridge toward the Convent Sanctuary!
        RenderCamToPng(mainCam,
            new Vector3(160f, 14.5f, 181f),
            Quaternion.LookRotation((new Vector3(315f, 24f, 172f) - new Vector3(160f, 14.5f, 181f)).normalized, Vector3.up),
            58f, OutDir + "/Shot4_StoneBridgeToConvent_GameView.png", 1600, 900);

        // Restore camera transform cleanly without dirtying scene
        mainCam.transform.SetPositionAndRotation(origPos, origRot);
        mainCam.fieldOfView = origFov;
        mainCam.farClipPlane = origFar;

        // 5. GAME VIEW of cleaned-up JungleHub.unity!
        EditorSceneManager.OpenScene("Assets/_JungleMomentum/Scenes/JungleHub.unity", OpenSceneMode.Single);
        Camera hubCam = Camera.main;
        if (hubCam == null) hubCam = Object.FindAnyObjectByType<Camera>();
        Vector3 hOrigPos = hubCam.transform.position;
        Quaternion hOrigRot = hubCam.transform.rotation;
        float hOrigFov = hubCam.fieldOfView;

        RenderCamToPng(hubCam,
            new Vector3(0f, 3.2f, -15.5f),
            Quaternion.LookRotation((new Vector3(0f, 4.0f, 35f) - new Vector3(0f, 3.2f, -15.5f)).normalized, Vector3.up),
            60f, OutDir + "/Shot5_JungleHub_GameView.png", 1600, 900);

        hubCam.transform.SetPositionAndRotation(hOrigPos, hOrigRot);
        hubCam.fieldOfView = hOrigFov;

        return "Captured all 5 review PNGs under " + Path.GetFullPath(OutDir);
    }

    private static void RenderCamToPng(Camera cam, Vector3 pos, Quaternion rot, float fov, string path, int w, int h)
    {
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.fieldOfView = fov;

        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;

        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();

        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        Object.DestroyImmediate(rt);

        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
