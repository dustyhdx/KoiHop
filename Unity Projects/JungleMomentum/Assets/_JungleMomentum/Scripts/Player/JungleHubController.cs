using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
    /// Manages the walkable Jungle Hub courtyard: proximity interaction prompts for all 4 character
    /// route portals (Solana, Kora, Vexa, Lumi) and the Romance Board kiosk, live world-space board readout,
    /// and clean scene transitions with FMOD-ready C# events.
    /// </summary>
    public class JungleHubController : MonoBehaviour
    {
        public const string SolanaRouteSceneName = "Route_Solana_TempleChutes";
        public const string KoraRouteSceneName = "Route_Kora_EmeraldCanopy";
        public const string VexaRouteSceneName = "Route_Vexa_SunkenMonolith";
        public const string LumiRouteSceneName = "Route_Lumi_SpireAscent";

        [Header("References")]
        [SerializeField] private JunglePlayerController player;
        [SerializeField] private Transform solanaPortalAnchor;
        [SerializeField] private Transform koraPortalAnchor;
        [SerializeField] private Transform vexaPortalAnchor;
        [SerializeField] private Transform lumiPortalAnchor;
        [SerializeField] private Transform romanceBoardAnchor;
        [SerializeField] private float interactRadius = 4.4f;
        [SerializeField] private TextMeshPro worldBoardSummaryText;
        [SerializeField] private RomanceBoardHud romanceBoardHud;
        [SerializeField] private SmartphoneHud smartphoneHud;

        private HubZoneKind _activeZone = HubZoneKind.None;
        private bool _boardOpen;

        public HubZoneKind ActiveZone => _activeZone;
        public bool IsBoardOpen => _boardOpen;

        public void Configure(
            JunglePlayerController controller,
            Transform portalAnchor,
            Transform boardAnchor,
            TextMeshPro boardWorldTmp,
            RomanceBoardHud boardHud)
        {
            player = controller;
            solanaPortalAnchor = portalAnchor;
            romanceBoardAnchor = boardAnchor;
            worldBoardSummaryText = boardWorldTmp;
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
            solanaPortalAnchor = solanaPortal;
            koraPortalAnchor = koraPortal;
            vexaPortalAnchor = vexaPortal;
            lumiPortalAnchor = lumiPortal;
            romanceBoardAnchor = boardAnchor;
            worldBoardSummaryText = boardWorldTmp;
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
        }

        private void Start()
        {
            SaveDataManager.Load(forceReload: true);
            if (smartphoneHud != null)
            {
                smartphoneHud.BindController(this);
                smartphoneHud.SetVisible(false);
                smartphoneHud.RefreshFromSaveData();
            }
            if (romanceBoardHud != null)
            {
                romanceBoardHud.BindController(this);
                romanceBoardHud.SetBoardVisible(false);
                romanceBoardHud.RefreshFromSaveData();
            }
            RefreshWorldBoardText();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;

            if (_boardOpen)
            {
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                {
                    CloseRomanceBoard();
                }
                return;
            }

            UpdateProximityZone();

            if (kb != null && (player == null || !player.IsPaused))
            {
                if (kb.tabKey.wasPressedThisFrame)
                {
                    OpenRomanceBoard();
                    return;
                }

                if (kb.eKey.wasPressedThisFrame)
                {
                    switch (_activeZone)
                    {
                        case HubZoneKind.SolanaPortal:
                            EnterSolanaRoute();
                            break;
                        case HubZoneKind.KoraPortal:
                            EnterKoraRoute();
                            break;
                        case HubZoneKind.VexaPortal:
                            EnterVexaRoute();
                            break;
                        case HubZoneKind.LumiPortal:
                            EnterLumiRoute();
                            break;
                        case HubZoneKind.RomanceBoard:
                            OpenRomanceBoard();
                            break;
                    }
                }
            }
        }

        private void UpdateProximityZone()
        {
            _activeZone = HubZoneKind.None;
            if (player == null) return;

            Vector3 pPos = player.transform.position;
            float bestDist = interactRadius;

            void CheckZone(Transform anchor, HubZoneKind kind)
            {
                if (anchor == null) return;
                float d = Vector3.Distance(pPos, anchor.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    _activeZone = kind;
                }
            }

            CheckZone(solanaPortalAnchor, HubZoneKind.SolanaPortal);
            CheckZone(koraPortalAnchor, HubZoneKind.KoraPortal);
            CheckZone(vexaPortalAnchor, HubZoneKind.VexaPortal);
            CheckZone(lumiPortalAnchor, HubZoneKind.LumiPortal);
            CheckZone(romanceBoardAnchor, HubZoneKind.RomanceBoard);

            string prompt = _activeZone switch
            {
                HubZoneKind.SolanaPortal => "[E]  Start Date  ·  Solana (Temple Chutes)",
                HubZoneKind.KoraPortal => "[E]  Start Date  ·  Kora (Emerald Canopy)",
                HubZoneKind.VexaPortal => "[E]  Start Date  ·  Vexa (Monolith Abyss)",
                HubZoneKind.LumiPortal => "[E]  Start Date  ·  Lumi (Spire Ascent)",
                HubZoneKind.RomanceBoard => "[E]  Open Sanctuary Phone  ·  [TAB]",
                _ => string.Empty
            };

            if (smartphoneHud != null)
                smartphoneHud.SetInteractPrompt(prompt);
            else if (romanceBoardHud != null)
                romanceBoardHud.SetInteractPrompt(prompt);
        }

        public void OpenRomanceBoard()
        {
            _boardOpen = true;
            SaveDataManager.Load(forceReload: true);
            RefreshWorldBoardText();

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
            if (worldBoardSummaryText == null) return;

            int totalHearts = SaveDataManager.GetTotalHearts();
            string LineFor(string id, string routeId, string label, string hex)
            {
                CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(id, routeId);
                string pb = rec.bestTimeMs > 0 ? RouteRunManager.FormatTimeMs(rec.bestTimeMs) : "--:--.---";
                string r = rec.HasCleared ? rec.bestRank : "—";
                string h = DateSceneHud.FormatHeartsRichText(rec.bestHearts, 3);
                return $"<color={hex}>◈ {label}</color>  <color=#C9B37E>[{r}]</color>  <color=#F2E8CF>{pb}</color>  {h}";
            }

            worldBoardSummaryText.text =
                $"<color=#F4C95D>✦  ROMANCE CHRONICLE  ✦</color>\n" +
                $"<size=62%><color=#A9D8B8>SANCTUARY HEARTS</color>  <color=#FF5B93>{totalHearts} / 12 ♥</color></size>\n" +
                $"<size=56%><color=#8C7644>────────────────────</color></size>\n" +
                $"<size=62%>{LineFor("solana", "cascading-temple-chutes", "SOLANA", "#FFD55A")}\n" +
                $"{LineFor("kora", "emerald-canopy-run", "KORA  ", "#4FF0FF")}\n" +
                $"{LineFor("vexa", "sunken-monolith-abyss", "VEXA  ", "#FF66A8")}\n" +
                $"{LineFor("lumi", "spire-vine-ascent", "LUMI  ", "#D6FF4F")}</size>\n" +
                $"<size=52%><color=#C9B37E>PRESS [E] OR [TAB] TO INSPECT</color></size>";
        }
    }
}
