using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// Skewed ZZZ-styled Visual Novel Date Overlay + 1-second DATE CLEAR! banner.
    /// Drives dialogue beats, 3 choice buttons, and Ending Card with hearts & Hub/Retry actions.
    /// </summary>
    public class DateSceneHud : MonoBehaviour
    {
        [Header("DATE CLEAR! Slow-Mo Banner")]
        [SerializeField] private GameObject dateClearBannerRoot;
        [SerializeField] private TMP_Text dateClearTitleText;
        [SerializeField] private TMP_Text dateClearRankText;
        [SerializeField] private TMP_Text dateClearSubText;

        [Header("VN Dialogue Overlay")]
        [SerializeField] private GameObject vnOverlayRoot;
        [SerializeField] private TMP_Text speakerNameText;
        [SerializeField] private TMP_Text runSummaryBadgeText;
        [SerializeField] private TMP_Text dialogueBodyText;
        [SerializeField] private TMP_Text continueHintText;
        [SerializeField] private UnityEngine.UI.Button advanceDialogueButton;

        [Header("Choice Buttons")]
        [SerializeField] private GameObject choicesContainer;
        [SerializeField] private UnityEngine.UI.Button[] choiceButtons;
        [SerializeField] private TMP_Text[] choiceLabelTexts;
        [SerializeField] private TMP_Text[] choiceSubTexts;

        [Header("Ending Summary Card")]
        [SerializeField] private GameObject endingCardRoot;
        [SerializeField] private TMP_Text endingTitleText;
        [SerializeField] private TMP_Text endingSubtitleText;
        [SerializeField] private TMP_Text endingHeartsText;
        [SerializeField] private TMP_Text endingStatsText;
        [SerializeField] private UnityEngine.UI.Button returnHubButton;
        [SerializeField] private UnityEngine.UI.Button runAgainButton;

        private DateSceneController _controller;

        private static readonly Color RankSColor = new Color(1.00f, 0.82f, 0.00f, 1f);
        private static readonly Color RankAColor = new Color(0.00f, 0.90f, 1.00f, 1f);
        private static readonly Color RankBColor = new Color(0.83f, 1.00f, 0.00f, 1f);
        private static readonly Color RankCColor = new Color(0.65f, 0.72f, 0.80f, 1f);

        public void BindElements(
            GameObject clearBannerRoot,
            TMP_Text clearTitle,
            TMP_Text clearRank,
            TMP_Text clearSub,
            GameObject vnRoot,
            TMP_Text speakerTxt,
            TMP_Text runBadgeTxt,
            TMP_Text bodyTxt,
            TMP_Text hintTxt,
            UnityEngine.UI.Button advanceBtn,
            GameObject choiceRoot,
            UnityEngine.UI.Button[] choiceBtns,
            TMP_Text[] choiceLabels,
            TMP_Text[] choiceSubs,
            GameObject endRoot,
            TMP_Text endTitle,
            TMP_Text endSub,
            TMP_Text endHearts,
            TMP_Text endStats,
            UnityEngine.UI.Button hubBtn,
            UnityEngine.UI.Button retryBtn)
        {
            dateClearBannerRoot = clearBannerRoot;
            dateClearTitleText = clearTitle;
            dateClearRankText = clearRank;
            dateClearSubText = clearSub;
            vnOverlayRoot = vnRoot;
            speakerNameText = speakerTxt;
            runSummaryBadgeText = runBadgeTxt;
            dialogueBodyText = bodyTxt;
            continueHintText = hintTxt;
            advanceDialogueButton = advanceBtn;
            choicesContainer = choiceRoot;
            choiceButtons = choiceBtns;
            choiceLabelTexts = choiceLabels;
            choiceSubTexts = choiceSubs;
            endingCardRoot = endRoot;
            endingTitleText = endTitle;
            endingSubtitleText = endSub;
            endingHeartsText = endHearts;
            endingStatsText = endStats;
            returnHubButton = hubBtn;
            runAgainButton = retryBtn;
        }

        public void BindController(DateSceneController controller)
        {
            _controller = controller;

            if (advanceDialogueButton != null)
            {
                advanceDialogueButton.onClick.RemoveAllListeners();
                advanceDialogueButton.onClick.AddListener(() => _controller?.AdvanceDialogue());
            }

            if (choiceButtons != null)
            {
                for (int i = 0; i < choiceButtons.Length; i++)
                {
                    int idx = i;
                    if (choiceButtons[i] != null)
                    {
                        choiceButtons[i].onClick.RemoveAllListeners();
                        choiceButtons[i].onClick.AddListener(() => _controller?.SelectChoice(idx));
                    }
                }
            }

            if (returnHubButton != null)
            {
                returnHubButton.onClick.RemoveAllListeners();
                returnHubButton.onClick.AddListener(() => _controller?.ReturnToHub());
            }

            if (runAgainButton != null)
            {
                runAgainButton.onClick.RemoveAllListeners();
                runAgainButton.onClick.AddListener(() => _controller?.RestartRoute());
            }
        }

        public void HideAll()
        {
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(false);
        }

        public void ShowDateClearBanner(ChemistryRank rank, int elapsedMs, int styleScore, bool isNewRecord, string characterId = "solana")
        {
            HideAll();
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(true);

            string charLabel = DateDialogueData.GetDisplayName(characterId);
            if (dateClearTitleText != null)
                dateClearTitleText.text = isNewRecord ? "DATE CLEAR!  ·  NEW PB!" : "DATE CLEAR!";

            if (dateClearRankText != null)
            {
                dateClearRankText.text = rank.ToString();
                dateClearRankText.color = GetRankColor(rank);
            }

            if (dateClearSubText != null)
                dateClearSubText.text = $"TIME {RouteRunManager.FormatTimeMs(elapsedMs)}   |   STYLE {styleScore}   |   {charLabel}";
        }

        public void ShowDialogueBeat(DateDialogueBeat beat, ChemistryRank rank, int elapsedMs, int styleScore)
        {
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(true);

            if (speakerNameText != null)
                speakerNameText.text = beat.Speaker;

            if (runSummaryBadgeText != null)
                runSummaryBadgeText.text = $"RANK {rank}   |   {RouteRunManager.FormatTimeMs(elapsedMs)}   |   STYLE {styleScore}";

            if (dialogueBodyText != null)
                dialogueBodyText.text = beat.Line;

            if (continueHintText != null)
            {
                continueHintText.gameObject.SetActive(true);
                continueHintText.text = "CLICK OR PRESS [SPACE] TO CONTINUE  ▸";
            }
        }

        public void ShowChoices(DateChoiceOption[] choices)
        {
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(true);
            if (choicesContainer != null) choicesContainer.SetActive(true);
            if (continueHintText != null) continueHintText.gameObject.SetActive(false);

            if (choiceButtons == null || choices == null) return;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool active = i < choices.Length;
                if (choiceButtons[i] != null)
                    choiceButtons[i].gameObject.SetActive(active);

                if (active)
                {
                    if (choiceLabelTexts != null && i < choiceLabelTexts.Length && choiceLabelTexts[i] != null)
                        choiceLabelTexts[i].text = $"[{i + 1}]  {choices[i].Label}";
                    if (choiceSubTexts != null && i < choiceSubTexts.Length && choiceSubTexts[i] != null)
                        choiceSubTexts[i].text = choices[i].SubLabel;
                }
            }
        }

        public void ShowEndingCard(DateEndingDefinition ending, ChemistryRank rank, int elapsedMs, int styleScore, bool isNewRecord)
        {
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(true);

            if (endingTitleText != null)
                endingTitleText.text = ending.Title.ToUpperInvariant();

            if (endingSubtitleText != null)
                endingSubtitleText.text = ending.Subtitle;

            if (endingHeartsText != null)
                endingHeartsText.text = FormatHeartsRichText(ending.Hearts, 3);

            if (endingStatsText != null)
            {
                string pbTag = isNewRecord ? "  <color=#80FF40>NEW PB!</color>" : string.Empty;
                endingStatsText.text =
                    $"CHEMISTRY RANK: <color=#FFD000>{rank}</color>   |   HEARTS EARNED: <color=#FF4D88>{ending.Hearts} / 3</color>\n" +
                    $"TIME: {RouteRunManager.FormatTimeMs(elapsedMs)}{pbTag}   |   STYLE: {styleScore}\n" +
                    "PROGRESS SAVED TO ROMANCE BOARD";
            }
        }

        public static string FormatHeartsRichText(int filled, int total)
        {
            int clamped = Mathf.Clamp(filled, 0, total);
            string s = string.Empty;
            for (int i = 0; i < total; i++)
            {
                if (i > 0) s += "  ";
                s += i < clamped ? "<color=#FF3B7F>♥</color>" : "<color=#334155>♥</color>";
            }
            return s;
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
