using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// uGUI + TextMeshPro skewed HUD overlay for route runs:
    /// millisecond timer, Personal Best & Par, section/checkpoint progress, live split deltas,
    /// Style Score meter, Chemistry Rank (C/B/A/S), and Route Clear card.
    /// </summary>
    public class RouteHud : MonoBehaviour
    {
        [SerializeField] private RouteRunManager runManager;

        [Header("Top-Center Timer Card")]
        [SerializeField] private TMP_Text sectionLabelText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text pbAndParText;
        [SerializeField] private TMP_Text splitDeltaText;

        [Header("Top-Right Style & Chemistry Card")]
        [SerializeField] private TMP_Text styleScoreText;
        [SerializeField] private UnityEngine.UI.Image styleProgressBar;
        [SerializeField] private TMP_Text rankBadgeText;
        [SerializeField] private UnityEngine.UI.Image rankBadgeBg;
        [SerializeField] private TMP_Text styleFeedText;

        [Header("Finish Summary Card")]
        [SerializeField] private bool suppressFinishCardForDateScene = true;
        [SerializeField] private GameObject finishCardRoot;
        [SerializeField] private TMP_Text finishTitleText;
        [SerializeField] private TMP_Text finishStatsText;
        [SerializeField] private TMP_Text finishRankText;

        private static readonly Color AheadGreen = new Color(0.50f, 1.00f, 0.25f, 1f);
        private static readonly Color BehindRed = new Color(1.00f, 0.28f, 0.36f, 1f);
        private static readonly Color NeutralGold = new Color(1.00f, 0.82f, 0.00f, 1f);

        private static readonly Color RankSColor = new Color(1.00f, 0.82f, 0.00f, 1f);
        private static readonly Color RankAColor = new Color(0.00f, 0.90f, 1.00f, 1f);
        private static readonly Color RankBColor = new Color(0.83f, 1.00f, 0.00f, 1f);
        private static readonly Color RankCColor = new Color(0.58f, 0.64f, 0.72f, 1f);

        private void Awake()
        {
            if (runManager == null)
                runManager = FindAnyObjectByType<RouteRunManager>();
        }

        public void BindElements(
            RouteRunManager manager,
            TMP_Text sectionTxt,
            TMP_Text timerTxt,
            TMP_Text pbParTxt,
            TMP_Text splitTxt,
            TMP_Text styleTxt,
            UnityEngine.UI.Image styleBar,
            TMP_Text rankTxt,
            UnityEngine.UI.Image rankBg,
            TMP_Text feedTxt,
            GameObject finishRoot,
            TMP_Text finishTitle,
            TMP_Text finishStats,
            TMP_Text finishRank)
        {
            runManager = manager;
            sectionLabelText = sectionTxt;
            timerText = timerTxt;
            pbAndParText = pbParTxt;
            splitDeltaText = splitTxt;
            styleScoreText = styleTxt;
            styleProgressBar = styleBar;
            rankBadgeText = rankTxt;
            rankBadgeBg = rankBg;
            styleFeedText = feedTxt;
            finishCardRoot = finishRoot;
            finishTitleText = finishTitle;
            finishStatsText = finishStats;
            finishRankText = finishRank;
        }

        private void LateUpdate()
        {
            if (runManager == null) return;

            if (sectionLabelText != null)
            {
                string cpTag = $"CP {runManager.NextCheckpointIndex}/{runManager.TotalCheckpoints}";
                sectionLabelText.text = $"{runManager.ActiveSectionName.ToUpperInvariant()}   |   {cpTag}";
            }

            if (timerText != null)
                timerText.text = RouteRunManager.FormatTimeMs(runManager.ElapsedMs);

            if (pbAndParText != null)
            {
                string pbStr = runManager.HasPb ? RouteRunManager.FormatTimeMs(runManager.BestTimeMs) : "--:--.---";
                string parStr = RouteRunManager.FormatTimeMs(runManager.ParTimeMs);
                pbAndParText.text = $"PB {pbStr}   |   PAR {parStr}";
            }

            if (splitDeltaText != null)
            {
                SplitFlashData flash = runManager.LastSplitFlash;
                bool show = flash.RemainingSeconds > 0f;
                splitDeltaText.gameObject.SetActive(show);
                if (show)
                {
                    if (flash.HasDelta)
                    {
                        splitDeltaText.text = $"{flash.Label}  {RouteRunManager.FormatTimeMs(flash.TimeMs)}   {RouteRunManager.FormatDeltaMs(flash.DeltaMs)}";
                        splitDeltaText.color = flash.DeltaMs <= 0 ? AheadGreen : BehindRed;
                    }
                    else
                    {
                        splitDeltaText.text = $"{flash.Label}  {RouteRunManager.FormatTimeMs(flash.TimeMs)}";
                        splitDeltaText.color = NeutralGold;
                    }
                }
            }

            if (styleScoreText != null)
                styleScoreText.text = $"STYLE  {runManager.StyleScore} / {runManager.StyleTarget}";

            if (styleProgressBar != null)
                styleProgressBar.fillAmount = Mathf.Clamp01((float)runManager.StyleScore / runManager.StyleTarget);

            ChemistryRank rank = runManager.CurrentRank;
            if (rankBadgeText != null)
                rankBadgeText.text = rank.ToString();

            if (rankBadgeBg != null)
                rankBadgeBg.color = GetRankColor(rank);

            if (styleFeedText != null)
            {
                string feed = runManager.LastStyleFeed;
                bool showFeed = !string.IsNullOrEmpty(feed);
                styleFeedText.gameObject.SetActive(showFeed);
                if (showFeed)
                {
                    styleFeedText.text = feed;
                    Color c = NeutralGold;
                    c.a = runManager.StyleFeedAlpha;
                    styleFeedText.color = c;
                }
            }

            bool finished = runManager.RunState == RouteRunState.Finished && !suppressFinishCardForDateScene;
            if (finishCardRoot != null)
            {
                if (finishCardRoot.activeSelf != finished)
                    finishCardRoot.SetActive(finished);

                if (finished)
                {
                    if (finishTitleText != null)
                        finishTitleText.text = runManager.IsNewRecord ? "ROUTE CLEAR! · NEW PB!" : "ROUTE CLEAR!";

                    if (finishRankText != null)
                    {
                        finishRankText.text = rank.ToString();
                        finishRankText.color = GetRankColor(rank);
                    }

                    if (finishStatsText != null)
                    {
                        string t = RouteRunManager.FormatTimeMs(runManager.ElapsedMs);
                        string pb = runManager.HasPb ? RouteRunManager.FormatTimeMs(runManager.BestTimeMs) : t;
                        finishStatsText.text =
                            $"TIME:  {t}   (PAR {RouteRunManager.FormatTimeMs(runManager.ParTimeMs)})\n" +
                            $"BEST:  {pb}\n" +
                            $"STYLE: {runManager.StyleScore} / {runManager.StyleTarget}   |   CHEMISTRY RANK: {rank}\n" +
                            "Press [R] to Run Again";
                    }
                }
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
