using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// Clean, minimal route HUD overlay:
    /// - Compact top-center run timer with clean PB / Par tick & discrete 3-pip checkpoint indicator
    /// - Stylish animated DMC Style Rank badge (D -> SSS) tucked neatly on the right side with a
    ///   crisp radial draining ring and brief chained skill pop label (e.g. "Whip × Slam")
    /// </summary>
    public class RouteHud : MonoBehaviour
    {
        [SerializeField] private RouteRunManager runManager;

        [Header("Top-Center Compact Timer")]
        [SerializeField] private TMP_Text sectionLabelText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text pbAndParText;
        [SerializeField] private TMP_Text splitDeltaText;
        [SerializeField] private UnityEngine.UI.Image[] checkpointPips;

        [Header("Right-Side Animated DMC Style Badge")]
        [SerializeField] private CanvasGroup styleBadgeGroup;
        [SerializeField] private RectTransform styleBadgePunchRoot;
        [SerializeField] private TMP_Text styleScoreText;
        [SerializeField] private UnityEngine.UI.Image styleProgressBar;
        [SerializeField] private TMP_Text rankBadgeText;
        [SerializeField] private UnityEngine.UI.Image rankBadgeBg;
        [SerializeField] private TMP_Text styleFeedText;

        [Header("Finish Summary Card (Suppressed during Date Scene)")]
        [SerializeField] private bool suppressFinishCardForDateScene = true;
        [SerializeField] private GameObject finishCardRoot;
        [SerializeField] private TMP_Text finishTitleText;
        [SerializeField] private TMP_Text finishStatsText;
        [SerializeField] private TMP_Text finishRankText;

        private StyleRank _lastObservedRank = StyleRank.D;
        private string _prevShortSkill = string.Empty;
        private float _prevSkillTime = -10f;
        private string _skillPopLabel = string.Empty;
        private bool _skillPopStale;
        private float _skillPopTimer;
        private float _badgePopScale = 1f;
        private float _displayedRingFill;

        private static readonly Color AheadMint = new Color(0.42f, 0.92f, 0.64f, 1f);
        private static readonly Color BehindCoral = new Color(0.98f, 0.44f, 0.46f, 1f);
        private static readonly Color WarmGold = new Color(0.96f, 0.80f, 0.36f, 1f);
        private static readonly Color StaleAmber = new Color(0.96f, 0.56f, 0.32f, 1f);
        private static readonly Color PipCleared = new Color(0.96f, 0.80f, 0.36f, 0.95f);
        private static readonly Color PipPending = new Color(1f, 1f, 1f, 0.22f);

        private static readonly Color RankSSSColor = new Color(1.00f, 0.26f, 0.56f, 1f);
        private static readonly Color RankSSColor = new Color(1.00f, 0.56f, 0.20f, 1f);
        private static readonly Color RankSColor = new Color(0.98f, 0.80f, 0.26f, 1f);
        private static readonly Color RankAColor = new Color(0.24f, 0.86f, 0.96f, 1f);
        private static readonly Color RankBColor = new Color(0.64f, 0.92f, 0.34f, 1f);
        private static readonly Color RankCColor = new Color(0.76f, 0.82f, 0.88f, 1f);
        private static readonly Color RankDColor = new Color(0.54f, 0.60f, 0.68f, 1f);

        private void Awake()
        {
            if (runManager == null)
                runManager = FindAnyObjectByType<RouteRunManager>();
        }

        private void OnEnable()
        {
            if (runManager != null)
            {
                runManager.OnStyleSkillTriggered += HandleSkillTriggered;
                runManager.OnStyleRankChanged += HandleRankChanged;
            }
        }

        private void OnDisable()
        {
            if (runManager != null)
            {
                runManager.OnStyleSkillTriggered -= HandleSkillTriggered;
                runManager.OnStyleRankChanged -= HandleRankChanged;
            }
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

        public void BindMinimalExtras(
            CanvasGroup badgeGroup,
            RectTransform punchRoot,
            UnityEngine.UI.Image[] cpPips)
        {
            styleBadgeGroup = badgeGroup;
            styleBadgePunchRoot = punchRoot;
            checkpointPips = cpPips;
        }

        private void HandleSkillTriggered(StyleSkillEventArgs args)
        {
            string shortName = GetShortSkillName(args.Skill);
            float now = Time.unscaledTime;

            if (!args.IsStale && !string.IsNullOrEmpty(_prevShortSkill) &&
                _prevShortSkill != shortName && (now - _prevSkillTime) <= 3.6f)
            {
                _skillPopLabel = $"{_prevShortSkill} × {shortName}";
            }
            else
            {
                _skillPopLabel = args.IsStale ? $"{shortName} (Repeat)" : shortName;
            }

            _prevShortSkill = shortName;
            _prevSkillTime = now;
            _skillPopStale = args.IsStale;
            _skillPopTimer = 1.65f;
            _badgePopScale = Mathf.Max(_badgePopScale, args.IsStale ? 1.08f : 1.22f);
        }

        private void HandleRankChanged(StyleRank prev, StyleRank next, float meter)
        {
            if (next > prev)
                _badgePopScale = 1.38f;
            _lastObservedRank = next;
        }

        private void LateUpdate()
        {
            if (runManager == null) return;
            float udt = Time.unscaledDeltaTime;

            if (_skillPopTimer > 0f)
                _skillPopTimer = Mathf.Max(0f, _skillPopTimer - udt);

            _badgePopScale = Mathf.Lerp(_badgePopScale, 1.0f, 1f - Mathf.Exp(-12f * udt));

            // 1. Compact Run Timer + PB / Par tick + 3 discrete checkpoint pips
            if (timerText != null)
                timerText.text = RouteRunManager.FormatTimeMs(runManager.ElapsedMs);

            if (pbAndParText != null)
            {
                string pbStr = runManager.HasPb ? RouteRunManager.FormatTimeMs(runManager.BestTimeMs) : "--:--.--";
                string parStr = RouteRunManager.FormatTimeMs(runManager.ParTimeMs);
                string fallStr = runManager.FallOrRespawnCount > 0 ? $"  ·  <color=#FA7075>{runManager.FallOrRespawnCount} Fall</color>" : "";
                pbAndParText.text = $"PB {pbStr}   ·   PAR {parStr}{fallStr}";
            }

            if (checkpointPips != null)
            {
                int cleared = runManager.NextCheckpointIndex;
                for (int i = 0; i < checkpointPips.Length; i++)
                {
                    if (checkpointPips[i] != null)
                        checkpointPips[i].color = i < cleared ? PipCleared : PipPending;
                }
            }

            if (sectionLabelText != null)
                sectionLabelText.text = runManager.ActiveSectionName;

            if (splitDeltaText != null)
            {
                SplitFlashData flash = runManager.LastSplitFlash;
                bool show = flash.RemainingSeconds > 0f;
                if (splitDeltaText.gameObject.activeSelf != show)
                    splitDeltaText.gameObject.SetActive(show);
                if (show)
                {
                    if (flash.HasDelta)
                    {
                        splitDeltaText.text = $"{flash.Label}  {RouteRunManager.FormatDeltaMs(flash.DeltaMs)}";
                        splitDeltaText.color = flash.DeltaMs <= 0 ? AheadMint : BehindCoral;
                    }
                    else
                    {
                        splitDeltaText.text = $"{flash.Label}  {RouteRunManager.FormatTimeMs(flash.TimeMs)}";
                        splitDeltaText.color = WarmGold;
                    }
                }
            }

            // 2. Stylish Animated DMC Style Rank Badge (D -> SSS) + Crisp Draining Ring
            StyleRank liveRank = runManager.CurrentStyleRank;
            if (liveRank != _lastObservedRank)
            {
                if (liveRank > _lastObservedRank) _badgePopScale = 1.36f;
                _lastObservedRank = liveRank;
            }

            Color rankColor = GetStyleRankColor(liveRank);
            bool hasActiveStyle = runManager.StyleMeterValue > 1f || runManager.StyleComboCount > 0 || _skillPopTimer > 0f;

            if (styleBadgeGroup != null)
            {
                float targetAlpha = hasActiveStyle ? 1.0f : 0.42f;
                styleBadgeGroup.alpha = Mathf.Lerp(styleBadgeGroup.alpha, targetAlpha, 1f - Mathf.Exp(-8f * udt));
            }

            if (styleBadgePunchRoot != null)
            {
                styleBadgePunchRoot.localScale = Vector3.one * _badgePopScale;
            }

            if (styleProgressBar != null)
            {
                float targetFill = runManager.StyleRankTierProgress01;
                _displayedRingFill = Mathf.Lerp(_displayedRingFill, targetFill, 1f - Mathf.Exp(-14f * udt));
                styleProgressBar.fillAmount = _displayedRingFill;
                styleProgressBar.color = rankColor;
            }

            if (rankBadgeText != null)
            {
                rankBadgeText.text = liveRank.ToString();
                rankBadgeText.color = rankColor;
            }

            if (rankBadgeBg != null)
            {
                Color subtleTint = new Color(rankColor.r, rankColor.g, rankColor.b, hasActiveStyle ? 0.16f : 0.06f);
                rankBadgeBg.color = subtleTint;
            }

            if (styleScoreText != null)
            {
                if (runManager.StyleComboCount > 0)
                    styleScoreText.text = $"{runManager.StyleScore:N0}  ·  {runManager.StyleComboCount}×";
                else
                    styleScoreText.text = runManager.StyleScore > 0 ? $"{runManager.StyleScore:N0}" : "STYLE";
            }

            if (styleFeedText != null)
            {
                string labelToShow = _skillPopTimer > 0f ? _skillPopLabel : runManager.LastStyleFeed;
                bool showPop = !string.IsNullOrEmpty(labelToShow);
                GameObject popTarget = styleFeedText.transform.parent != null && styleFeedText.transform.parent.name == "SkillPopPill"
                    ? styleFeedText.transform.parent.gameObject
                    : styleFeedText.gameObject;
                if (popTarget.activeSelf != showPop)
                    popTarget.SetActive(showPop);
                if (styleFeedText.gameObject.activeSelf != showPop)
                    styleFeedText.gameObject.SetActive(showPop);

                if (showPop)
                {
                    styleFeedText.text = labelToShow;
                    Color popColor = _skillPopTimer > 0f
                        ? (_skillPopStale ? StaleAmber : Color.Lerp(Color.white, rankColor, 0.35f))
                        : (runManager.LastStyleFeedWasStale ? StaleAmber : WarmGold);
                    float alpha = _skillPopTimer > 0f
                        ? Mathf.Clamp01(_skillPopTimer / 0.35f)
                        : runManager.StyleFeedAlpha;
                    popColor.a = alpha;
                    styleFeedText.color = popColor;
                }
            }

            // 3. Optional Finish Summary Card (normally suppressed while Date Scene plays)
            bool finished = runManager.RunState == RouteRunState.Finished && !suppressFinishCardForDateScene;
            if (finishCardRoot != null && finishCardRoot.activeSelf != finished)
                finishCardRoot.SetActive(finished);
        }

        private static string GetShortSkillName(StyleSkillKind skill)
        {
            return skill switch
            {
                StyleSkillKind.SlamBounce => "Slam",
                StyleSkillKind.InertiaWhip => "Whip",
                StyleSkillKind.SlideBoost => "Slide",
                StyleSkillKind.WallRun => "Wall-Run",
                StyleSkillKind.WallKick => "Wall-Kick",
                StyleSkillKind.SpeedPole => "Pole",
                StyleSkillKind.AirCarve => "Carve",
                StyleSkillKind.CleanLanding => "Clean Land",
                _ => "Style"
            };
        }

        public static Color GetStyleRankColor(StyleRank rank)
        {
            return rank switch
            {
                StyleRank.SSS => RankSSSColor,
                StyleRank.SS => RankSSColor,
                StyleRank.S => RankSColor,
                StyleRank.A => RankAColor,
                StyleRank.B => RankBColor,
                StyleRank.C => RankCColor,
                _ => RankDColor
            };
        }
    }
}
