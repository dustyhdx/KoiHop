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
        RomanceBoard
    }

    /// <summary>
    /// Manages the walkable Jungle Hub courtyard: proximity interaction prompts for Solana's
    /// Cascading Temple Chutes portal and the Romance Board kiosk, live world-space board readout,
    /// and clean scene transitions with FMOD-ready C# events.
    /// </summary>
    public class JungleHubController : MonoBehaviour
    {
        public const string SolanaRouteSceneName = "Route_Solana_TempleChutes";

        [Header("References")]
        [SerializeField] private JunglePlayerController player;
        [SerializeField] private Transform solanaPortalAnchor;
        [SerializeField] private Transform romanceBoardAnchor;
        [SerializeField] private float interactRadius = 4.2f;
        [SerializeField] private TextMeshPro worldBoardSummaryText;
        [SerializeField] private RomanceBoardHud romanceBoardHud;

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

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<JunglePlayerController>();
            if (romanceBoardHud == null) romanceBoardHud = FindAnyObjectByType<RomanceBoardHud>();
        }

        private void Start()
        {
            SaveDataManager.Load(forceReload: true);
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
                    if (_activeZone == HubZoneKind.SolanaPortal)
                    {
                        EnterSolanaRoute();
                    }
                    else if (_activeZone == HubZoneKind.RomanceBoard)
                    {
                        OpenRomanceBoard();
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

            if (solanaPortalAnchor != null)
            {
                float d = Vector3.Distance(pPos, solanaPortalAnchor.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    _activeZone = HubZoneKind.SolanaPortal;
                }
            }

            if (romanceBoardAnchor != null)
            {
                float d = Vector3.Distance(pPos, romanceBoardAnchor.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    _activeZone = HubZoneKind.RomanceBoard;
                }
            }

            if (romanceBoardHud != null)
            {
                string prompt = _activeZone switch
                {
                    HubZoneKind.SolanaPortal => "[E] PLAY CASCADING TEMPLE CHUTES  ·  SOLANA",
                    HubZoneKind.RomanceBoard => "[E] OPEN ROMANCE BOARD",
                    _ => string.Empty
                };
                romanceBoardHud.SetInteractPrompt(prompt);
            }
        }

        public void OpenRomanceBoard()
        {
            _boardOpen = true;
            SaveDataManager.Load(forceReload: true);
            RefreshWorldBoardText();

            if (player != null)
                player.SetControlLocked(true, unlockCursor: true);

            if (romanceBoardHud != null)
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
            if (romanceBoardHud != null)
                romanceBoardHud.SetBoardVisible(false);

            if (player != null)
                player.SetControlLocked(false, unlockCursor: false);

            GameplayAudioEvents.RaiseRomanceBoardToggled(false);
        }

        public void EnterSolanaRoute()
        {
            string from = SceneManager.GetActiveScene().name;
            GameplayAudioEvents.RaiseHubTransitionRequested(from, SolanaRouteSceneName);
            _boardOpen = false;

            if (player != null)
                player.SetControlLocked(false, unlockCursor: false);

            if (Application.CanStreamedLevelBeLoaded(SolanaRouteSceneName))
            {
                SceneManager.LoadScene(SolanaRouteSceneName);
            }
            else
            {
                Debug.LogWarning($"[JungleHubController] Scene '{SolanaRouteSceneName}' is not in Build Settings.");
            }
        }

        public void RefreshWorldBoardText()
        {
            if (worldBoardSummaryText == null) return;

            CharacterProgressRecord solana = SaveDataManager.GetOrCreateRecord("solana", "cascading-temple-chutes");
            string pbStr = solana.bestTimeMs > 0 ? RouteRunManager.FormatTimeMs(solana.bestTimeMs) : "--:--.---";
            string rankStr = solana.HasCleared ? solana.bestRank : "—";
            string heartsStr = DateSceneHud.FormatHeartsRichText(solana.bestHearts, 3);
            string endingStr = !string.IsNullOrEmpty(solana.bestEndingTitle) ? solana.bestEndingTitle : "Awaiting First Date";

            worldBoardSummaryText.text =
                "<color=#FFD000>ROMANCE BOARD</color>\n" +
                $"SOLANA  |  RANK <color=#FFD000>{rankStr}</color>\n" +
                $"PB: {pbStr}   STYLE: {solana.bestStyleScore}\n" +
                $"HEARTS: {heartsStr}\n" +
                $"<size=78%><color=#CBD5E1>{endingStr}</color></size>";
        }
    }
}
