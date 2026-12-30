using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    [Serializable]
    public struct RomanceBoardCardElements
    {
        public string characterId;
        public string routeId;
        public string routeDisplayName;
        public int parTimeMs;
        public int styleTarget;
        public TMP_Text rankBadgeText;
        public UnityEngine.UI.Image rankBadgeBg;
        public TMP_Text heartsText;
        public TMP_Text statsText;
        public TMP_Text endingText;
        public UnityEngine.UI.Button playButton;
    }

    /// <summary>
    /// Skewed ZZZ-styled Romance Board overlay + courtyard interaction prompt in JungleHub.
    /// Displays saved PB, Best Style Score, Chemistry Rank, Best Ending, and Hearts Earned for all
    /// 4 characters (Solana, Kora, Vexa, Lumi) with direct route launch buttons.
    /// </summary>
    public class RomanceBoardHud : MonoBehaviour
    {
        [Header("Prompt")]
        [SerializeField] private GameObject interactPromptRoot;
        [SerializeField] private TMP_Text interactPromptText;

        [Header("Romance Board Overlay")]
        [SerializeField] private GameObject boardOverlayRoot;
        [SerializeField] private TMP_Text totalHeartsText;
        [SerializeField] private RomanceBoardCardElements[] characterCards = Array.Empty<RomanceBoardCardElements>();
        [SerializeField] private UnityEngine.UI.Button closeBoardButton;

        // Legacy Phase 3 single-card fields kept for safe fallback
        [SerializeField] private TMP_Text solanaRankBadgeText;
        [SerializeField] private UnityEngine.UI.Image solanaRankBadgeBg;
        [SerializeField] private TMP_Text solanaHeartsText;
        [SerializeField] private TMP_Text solanaStatsText;
        [SerializeField] private TMP_Text solanaEndingText;
        [SerializeField] private UnityEngine.UI.Button playSolanaButton;

        private JungleHubController _controller;

        private static readonly Color RankSColor = new Color(1.00f, 0.82f, 0.00f, 1f);
        private static readonly Color RankAColor = new Color(0.00f, 0.90f, 1.00f, 1f);
        private static readonly Color RankBColor = new Color(0.83f, 1.00f, 0.00f, 1f);
        private static readonly Color RankCColor = new Color(0.58f, 0.64f, 0.72f, 1f);

        public void BindElements(
            GameObject promptRoot,
            TMP_Text promptTxt,
            GameObject boardRoot,
            TMP_Text totalHeartsTxt,
            TMP_Text solanaRankTxt,
            UnityEngine.UI.Image solanaRankBg,
            TMP_Text solanaHeartsTxt,
            TMP_Text solanaStatsTxt,
            TMP_Text solanaEndingTxt,
            UnityEngine.UI.Button playBtn,
            UnityEngine.UI.Button closeBtn)
        {
            interactPromptRoot = promptRoot;
            interactPromptText = promptTxt;
            boardOverlayRoot = boardRoot;
            totalHeartsText = totalHeartsTxt;
            solanaRankBadgeText = solanaRankTxt;
            solanaRankBadgeBg = solanaRankBg;
            solanaHeartsText = solanaHeartsTxt;
            solanaStatsText = solanaStatsTxt;
            solanaEndingText = solanaEndingTxt;
            playSolanaButton = playBtn;
            closeBoardButton = closeBtn;
        }

        public void BindAllCastElements(
            GameObject promptRoot,
            TMP_Text promptTxt,
            GameObject boardRoot,
            TMP_Text totalHeartsTxt,
            RomanceBoardCardElements[] cards,
            UnityEngine.UI.Button closeBtn)
        {
            interactPromptRoot = promptRoot;
            interactPromptText = promptTxt;
            boardOverlayRoot = boardRoot;
            totalHeartsText = totalHeartsTxt;
            characterCards = cards ?? Array.Empty<RomanceBoardCardElements>();
            closeBoardButton = closeBtn;
        }

        public void BindController(JungleHubController controller)
        {
            _controller = controller;

            if (characterCards != null && characterCards.Length > 0)
            {
                for (int i = 0; i < characterCards.Length; i++)
                {
                    RomanceBoardCardElements card = characterCards[i];
                    if (card.playButton == null) continue;
                    string charId = card.characterId;
                    card.playButton.onClick.RemoveAllListeners();
                    card.playButton.onClick.AddListener(() => _controller?.EnterRouteByCharacterId(charId));
                }
            }
            else if (playSolanaButton != null)
            {
                playSolanaButton.onClick.RemoveAllListeners();
                playSolanaButton.onClick.AddListener(() => _controller?.EnterSolanaRoute());
            }

            if (closeBoardButton != null)
            {
                closeBoardButton.onClick.RemoveAllListeners();
                closeBoardButton.onClick.AddListener(() => _controller?.CloseRomanceBoard());
            }
        }

        public void SetInteractPrompt(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (interactPromptRoot != null && interactPromptRoot.activeSelf != show)
                interactPromptRoot.SetActive(show);
            if (show && interactPromptText != null)
                interactPromptText.text = text;
        }

        public void SetBoardVisible(bool visible)
        {
            if (boardOverlayRoot != null)
                boardOverlayRoot.SetActive(visible);
        }

        public void RefreshFromSaveData()
        {
            int totalHearts = SaveDataManager.GetTotalHearts();

            if (totalHeartsText != null)
                totalHeartsText.text = $"TOTAL HEARTS:  <color=#FF3B7F>{totalHearts} / 12 ♥</color>";

            if (characterCards != null && characterCards.Length > 0)
            {
                for (int i = 0; i < characterCards.Length; i++)
                {
                    RefreshCard(characterCards[i]);
                }
                return;
            }

            // Legacy fallback
            RefreshCard(new RomanceBoardCardElements
            {
                characterId = "solana",
                routeId = "cascading-temple-chutes",
                routeDisplayName = "CASCADING TEMPLE CHUTES",
                parTimeMs = 28000,
                styleTarget = 1200,
                rankBadgeText = solanaRankBadgeText,
                rankBadgeBg = solanaRankBadgeBg,
                heartsText = solanaHeartsText,
                statsText = solanaStatsText,
                endingText = solanaEndingText,
                playButton = playSolanaButton
            });
        }

        private static void RefreshCard(RomanceBoardCardElements card)
        {
            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(card.characterId, card.routeId);
            bool hasCleared = rec.HasCleared || rec.bestTimeMs > 0;
            ChemistryRank rank = SaveDataManager.ParseRank(rec.bestRank);

            if (card.rankBadgeText != null)
                card.rankBadgeText.text = hasCleared ? rank.ToString() : "—";

            if (card.rankBadgeBg != null)
                card.rankBadgeBg.color = hasCleared ? GetRankColor(rank) : new Color(0.24f, 0.28f, 0.34f, 1f);

            if (card.heartsText != null)
                card.heartsText.text = DateSceneHud.FormatHeartsRichText(rec.bestHearts, 3);

            if (card.statsText != null)
            {
                string pb = rec.bestTimeMs > 0 ? RouteRunManager.FormatTimeMs(rec.bestTimeMs) : "--:--.---";
                string par = RouteRunManager.FormatTimeMs(card.parTimeMs > 0 ? card.parTimeMs : 28000);
                int target = card.styleTarget > 0 ? card.styleTarget : 1200;
                card.statsText.text =
                    $"ROUTE: {card.routeDisplayName}\n" +
                    $"PB: <color=#FFFFFF>{pb}</color> (PAR {par})  |  STYLE: <color=#FFD000>{rec.bestStyleScore}/{target}</color>";
            }

            if (card.endingText != null)
            {
                string endTitle = !string.IsNullOrEmpty(rec.bestEndingTitle)
                    ? rec.bestEndingTitle.ToUpperInvariant()
                    : "AWAITING FIRST DATE";
                card.endingText.text = $"BEST ENDING: <color=#FFD000>{endTitle}</color>";
            }
        }

        private static Color GetRankColor(ChemistryRank rank)
        {
            return rank switch
            {
                ChemistryRank.S => RankSColor,
                ChemistryRank.A => RankAColor,
                ChemistryRank.B => RankBColor,
                _ => RankCColor
            };
        }
    }
}
