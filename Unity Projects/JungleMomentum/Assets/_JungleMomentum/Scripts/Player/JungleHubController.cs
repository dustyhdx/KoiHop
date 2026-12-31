using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;
using JungleMomentum.UI;

namespace JungleMomentum.Player
{
    public enum HubZoneKind
    {
        None,
        SolanaPortal,
        KoraPortal,
        VexaPortal,
        LumiPortal,
        RomanceBoard
    }

    /// <summary>
    /// Manages the walkable Jungle Hub coastal courtyard:
    /// - TAB Smartphone is the sole launchpad for routes, character profiles, Date replays, and settings
    ///   (zero shrine portals, zero Romance Chronicle stone kiosk, zero T-posing NPCs).
    /// - Sanitizes Wipeout Layer 8 (WipeoutForeground) / Layer 9 (WipeoutGraphic) and URP overlay
    ///   camera stack cleanly whenever returning to JungleHub.
    /// </summary>
    public class JungleHubController : MonoBehaviour
    {
        public const string SolanaRouteSceneName = "Route_Solana_ConventCliffs";
        public const string KoraRouteSceneName = "Route_Kora_EmeraldCanopy";
        public const string VexaRouteSceneName = "Route_Vexa_SunkenMonolith";
        public const string LumiRouteSceneName = "Route_Lumi_SpireAscent";

        [Header("References")]
        [SerializeField] private JunglePlayerController player;
        [SerializeField] private RomanceBoardHud romanceBoardHud;
        [SerializeField] private SmartphoneHud smartphoneHud;

        private bool _boardOpen;

        public HubZoneKind ActiveZone => HubZoneKind.None;
        public bool IsBoardOpen => _boardOpen;

        // Compatibility shims for historical builder scripts (portal/kiosk anchors intentionally ignored)
        public void Configure(
            JunglePlayerController controller,
            Transform portalAnchor,
            Transform boardAnchor,
            TextMeshPro boardWorldTmp,
            RomanceBoardHud boardHud)
        {
            player = controller;
            romanceBoardHud = boardHud;
        }

        public void ConfigureAllPortals(
            JunglePlayerController controller,
            Transform solanaPortal,
            Transform koraPortal,
            Transform vexaPortal,
            Transform lumiPortal,
            Transform boardAnchor,
            TextMeshPro boardWorldTmp,
            RomanceBoardHud boardHud)
        {
            player = controller;
            romanceBoardHud = boardHud;
        }

        public void BindSmartphone(SmartphoneHud phone)
        {
            smartphoneHud = phone;
        }

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<JunglePlayerController>();
            if (smartphoneHud == null) smartphoneHud = FindAnyObjectByType<SmartphoneHud>();
            if (romanceBoardHud == null) romanceBoardHud = FindAnyObjectByType<RomanceBoardHud>();

            SanitizeWipeoutStateOnHubReturn();
        }

        private void Start()
        {
            SanitizeWipeoutStateOnHubReturn();

            SaveDataManager.Load(forceReload: true);
            if (smartphoneHud != null)
            {
                smartphoneHud.BindController(this);
                smartphoneHud.SetInteractPrompt(string.Empty);
                smartphoneHud.SetVisible(false);
                smartphoneHud.RefreshFromSaveData();
            }
            if (romanceBoardHud != null)
            {
                romanceBoardHud.BindController(this);
                romanceBoardHud.SetInteractPrompt(string.Empty);
                romanceBoardHud.SetBoardVisible(false);
                romanceBoardHud.RefreshFromSaveData();
            }
        }

        /// <summary>
        /// Ensures ZZZ Wipeout Layer 8 (WipeoutForeground) / Layer 9 (WipeoutGraphic), URP camera stacks,
        /// timeScale, and VRM renderer layers are 100% clean upon returning to JungleHub.
        /// </summary>
        public void SanitizeWipeoutStateOnHubReturn()
        {
            ZzzWipeoutRenderState.Reset();
            Time.timeScale = 1f;

            int fgLayer = DateSceneController.WipeoutForegroundLayer;
            int gfxLayer = DateSceneController.WipeoutGraphicLayer;

            // Remove any leftover Wipeout overlay cameras / canvas objects
            foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam == null) continue;
                if (cam.name == "WipeoutGraphicOverlayCam" || cam.name == "WipeoutCharOverlayCam")
                {
                    Destroy(cam.gameObject);
                    continue;
                }

                var urp = cam.GetUniversalAdditionalCameraData();
                if (urp != null && urp.cameraStack != null)
                {
                    for (int i = urp.cameraStack.Count - 1; i >= 0; i--)
                    {
                        Camera stacked = urp.cameraStack[i];
                        if (stacked == null || stacked.name == "WipeoutGraphicOverlayCam" || stacked.name == "WipeoutCharOverlayCam")
                            urp.cameraStack.RemoveAt(i);
                    }
                }
            }

            GameObject leftoverCanvas = GameObject.Find("WipeoutGraphicCanvas");
            if (leftoverCanvas != null)
                Destroy(leftoverCanvas);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                // Restore Layer 8/9 visibility exclusions back to clean default mask (keep default layers visible, exclude only FP-hidden if active)
                mainCam.cullingMask |= (1 << 0);
                mainCam.cullingMask &= ~(1 << gfxLayer);
                mainCam.cullingMask |= (1 << fgLayer);
            }

            // Guarantee no player VRM renderer remains stuck on Layer 8 or Layer 9
            if (player != null)
            {
                foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    int layer = r.gameObject.layer;
                    if (layer == fgLayer || layer == gfxLayer)
                        r.gameObject.layer = 0;
                }
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;

            if (_boardOpen)
            {
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
                {
                    CloseRomanceBoard();
                }
                return;
            }

            if (kb != null && (player == null || !player.IsPaused))
            {
                if (kb.tabKey.wasPressedThisFrame)
                {
                    OpenRomanceBoard();
                }
            }
        }

        public void OpenRomanceBoard()
        {
            _boardOpen = true;
            SaveDataManager.Load(forceReload: true);

            if (player != null)
                player.SetControlLocked(true, unlockCursor: true);

            if (smartphoneHud != null)
            {
                smartphoneHud.SetInteractPrompt(string.Empty);
                smartphoneHud.SetVisible(true);
            }
            else if (romanceBoardHud != null)
            {
                romanceBoardHud.RefreshFromSaveData();
                romanceBoardHud.SetInteractPrompt(string.Empty);
                romanceBoardHud.SetBoardVisible(true);
            }

            GameplayAudioEvents.RaiseRomanceBoardToggled(true);
        }

        public void CloseRomanceBoard()
        {
            _boardOpen = false;
            if (smartphoneHud != null)
                smartphoneHud.SetVisible(false);
            if (romanceBoardHud != null)
                romanceBoardHud.SetBoardVisible(false);

            if (player != null)
                player.SetControlLocked(false, unlockCursor: false);

            GameplayAudioEvents.RaiseRomanceBoardToggled(false);
        }

        public void EnterSolanaRoute() { DateDialogueData.ClearHubDateReplay(); EnterRouteBySceneName(SolanaRouteSceneName); }
        public void EnterKoraRoute() { DateDialogueData.ClearHubDateReplay(); EnterRouteBySceneName(KoraRouteSceneName); }
        public void EnterVexaRoute() { DateDialogueData.ClearHubDateReplay(); EnterRouteBySceneName(VexaRouteSceneName); }
        public void EnterLumiRoute() { DateDialogueData.ClearHubDateReplay(); EnterRouteBySceneName(LumiRouteSceneName); }

        public void EnterRouteByCharacterId(string characterId)
        {
            DateDialogueData.ClearHubDateReplay();
            LoadCharacterRouteScene(characterId);
        }

        /// <summary>
        /// Launches directly into a previously unlocked Date chapter (Date 1 / 2 / 3) from the Smartphone
        /// profile card in JungleHub without altering normal post-route Date Scene launches.
        /// </summary>
        public void ReplayDateByCharacterId(string characterId, int dateNumber)
        {
            DateDialogueData.QueueHubDateReplay(characterId, dateNumber);
            LoadCharacterRouteScene(characterId);
        }

        private void LoadCharacterRouteScene(string characterId)
        {
            string id = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            switch (id)
            {
                case "kora": EnterRouteBySceneName(KoraRouteSceneName); break;
                case "vexa": EnterRouteBySceneName(VexaRouteSceneName); break;
                case "lumi": EnterRouteBySceneName(LumiRouteSceneName); break;
                default: EnterRouteBySceneName(SolanaRouteSceneName); break;
            }
        }

        public void EnterRouteBySceneName(string sceneName)
        {
            string from = SceneManager.GetActiveScene().name;
            GameplayAudioEvents.RaiseHubTransitionRequested(from, sceneName);
            _boardOpen = false;

            if (player != null)
                player.SetControlLocked(false, unlockCursor: false);

            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
            }
            else
            {
                Debug.LogWarning($"[JungleHubController] Scene '{sceneName}' is not in Build Settings.");
            }
        }

        public void RefreshWorldBoardText()
        {
            // World-space Romance Chronicle kiosk permanently removed; TAB Smartphone is the sole launchpad.
        }
    }
}
