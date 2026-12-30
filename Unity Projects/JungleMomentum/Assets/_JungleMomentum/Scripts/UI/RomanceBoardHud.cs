using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// Skewed ZZZ-styled Romance Board overlay + courtyard interaction prompt in JungleHub.
    /// Displays saved PB, Best Style Score, Chemistry Rank, Best Ending, and Hearts Earned for Solana,
    /// plus upcoming Phase 4 cast cards (Kora, Vexa, Lumi).
    /// </summary>
    public class RomanceBoardHud : MonoBehaviour
    {
        [Header("Prompt")]
        [SerializeField] private GameObject interactPromptRoot;
        [SerializeField] private TMP_Text interactPromptText;

        [Header("Romance Board Overlay")]
        [SerializeField] private GameObject boardOverlayRoot;
        [SerializeField] private TMP_Text totalHeartsText;
        [SerializeField] private TMP_Text solanaRankBadgeText;
        [SerializeField] private UnityEngine.UI.Image solanaRankBadgeBg;
        [SerializeField] private TMP_Text solanaHeartsText;
        [SerializeField] private TMP_Text solanaStatsText;
        [SerializeField] private TMP_Text solanaEndingText;
        [SerializeField] private UnityEngine.UI.Button playSolanaButton;
        [SerializeField] private UnityEngine.UI.Button closeBoardButton;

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

        public void BindController(JungleHubController controller)
        {
            _controller = controller;

            if (playSolanaButton != null)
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
            CharacterProgressRecord solana = SaveDataManager.GetOrCreateRecord("solana", "cascading-temple-chutes");
            int totalHearts = SaveDataManager.GetTotalHearts();

            if (totalHeartsText != null)
                totalHeartsText.text = $"TOTAL HEARTS:  <color=#FF3B7F>{totalHearts} / 12 ♥</color>";

            bool hasCleared = solana.HasCleared || solana.bestTimeMs > 0;
            ChemistryRank rank = SaveDataManager.ParseRank(solana.bestRank);

            if (solanaRankBadgeText != null)
                solanaRankBadgeText.text = hasCleared ? rank.ToString() : "—";

            if (solanaRankBadgeBg != null)
                solanaRankBadgeBg.color = hasCleared ? GetRankColor(rank) : new Color(0.24f, 0.28f, 0.34f, 1f);

            if (solanaHeartsText != null)
                solanaHeartsText.text = DateSceneHud.FormatHeartsRichText(solana.bestHearts, 3);

            if (solanaStatsText != null)
            {
                string pb = solana.bestTimeMs > 0 ? RouteRunManager.FormatTimeMs(solana.bestTimeMs) : "--:--.---";
                solanaStatsText.text =
                    $"ROUTE: CASCADING TEMPLE CHUTES\n" +
                    $"BEST TIME (PB):  <color=#FFFFFF>{pb}</color>   (PAR 00:28.000)\n" +
                    $"BEST STYLE:      <color=#FFD000>{solana.bestStyleScore} / 1200</color>   |   CLEARS: {solana.clearCount}";
            }

            if (solanaEndingText != null)
            {
                string endTitle = !string.IsNullOrEmpty(solana.bestEndingTitle)
                    ? solana.bestEndingTitle.ToUpperInvariant()
                    : "NO DATE ENDING RECORDED YET";
                solanaEndingText.text = $"BEST ENDING:  <color=#FFD000>{endTitle}</color>";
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
