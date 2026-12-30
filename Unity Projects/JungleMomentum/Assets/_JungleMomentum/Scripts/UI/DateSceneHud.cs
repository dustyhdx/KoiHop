using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// Modern-anime / smartphone-inspired Date Scene presentation:
    /// - Clean translucent Date Clear ribbon
    /// - Date Title & Location header pill (e.g., "DATE 1 · FOUR O'CLOCK")
    /// - Intimate frosted-glass dialogue frame with TMP rich-text typewriter reveal (supports inline & standalone
    ///   *italic* stage cues, extended 18-25+ beat passages, and distinct heroine vs "You" speaker pills)
    /// - Adaptive 2-option and 3-option choice pill layouts with [1]/[2]/[3] badges
    /// - Refined Ending & Photo-Unlock card with 3-Heart award and Return-to-Hub / Run-Again actions
    /// </summary>
    public class DateSceneHud : MonoBehaviour
    {
        private const float TypewriterCharsPerSec = 58f;

        [Header("DATE CLEAR! Slow-Mo Banner")]
        [SerializeField] private GameObject dateClearBannerRoot;
        [SerializeField] private TMP_Text dateClearTitleText;
        [SerializeField] private TMP_Text dateClearRankText;
        [SerializeField] private TMP_Text dateClearSubText;

        [Header("Date Chapter Header")]
        [SerializeField] private GameObject dateHeaderRoot;
        [SerializeField] private UnityEngine.UI.Image dateHeaderAccentDot;
        [SerializeField] private TMP_Text dateHeaderTitleText;
        [SerializeField] private TMP_Text dateHeaderSubtitleText;

        [Header("Framing & Dialogue Overlay")]
        [SerializeField] private GameObject framingVignetteRoot;
        [SerializeField] private GameObject comicPanelAccentRoot;
        [SerializeField] private UnityEngine.UI.Image comicHalftoneAccentImage;
        [SerializeField] private GameObject vnOverlayRoot;
        [SerializeField] private UnityEngine.UI.Image speakerPillBg;
        [SerializeField] private TMP_Text speakerNameText;
        [SerializeField] private TMP_Text runSummaryBadgeText;
        [SerializeField] private TMP_Text dialogueBodyText;
        [SerializeField] private TMP_Text continueHintText;
        [SerializeField] private UnityEngine.UI.Button advanceDialogueButton;

        [Header("Choice Pills")]
        [SerializeField] private GameObject choicesContainer;
        [SerializeField] private UnityEngine.UI.Button[] choiceButtons;
        [SerializeField] private TMP_Text[] choiceLabelTexts;
        [SerializeField] private TMP_Text[] choiceSubTexts;

        [Header("Ending & Photo-Unlock Card")]
        [SerializeField] private GameObject endingCardRoot;
        [SerializeField] private TMP_Text endingTitleText;
        [SerializeField] private TMP_Text endingSubtitleText;
        [SerializeField] private TMP_Text endingHeartsText;
        [SerializeField] private TMP_Text endingStatsText;
        [SerializeField] private GameObject photoUnlockBanner;
        [SerializeField] private TMP_Text photoUnlockText;
        [SerializeField] private UnityEngine.UI.Button returnHubButton;
        [SerializeField] private UnityEngine.UI.Button runAgainButton;

        private DateSceneController _controller;
        private string _activeCharId = "solana";
        private bool _isTyping;
        private float _typewriterProgress;
        private int _totalVisibleCharacters;

        public bool IsTyping => _isTyping;
        public string CurrentSpeakerDisplay => speakerNameText != null ? speakerNameText.text : string.Empty;
        public string CurrentDialogueText => dialogueBodyText != null ? dialogueBodyText.text : string.Empty;
        public string CurrentHeaderTitle => dateHeaderTitleText != null ? dateHeaderTitleText.text : string.Empty;

        private static readonly Color RankSColor = new Color(0.98f, 0.80f, 0.28f, 1f);
        private static readonly Color RankAColor = new Color(0.24f, 0.86f, 0.96f, 1f);
        private static readonly Color RankBColor = new Color(0.64f, 0.92f, 0.34f, 1f);
        private static readonly Color RankCColor = new Color(0.70f, 0.76f, 0.84f, 1f);
        private static readonly Color PlayerSpeakerPillColor = new Color(0.16f, 0.21f, 0.30f, 0.96f);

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

        public void BindModernExtras(
            GameObject vignetteRoot,
            UnityEngine.UI.Image speakerBg,
            GameObject photoBanner,
            TMP_Text photoTxt)
        {
            framingVignetteRoot = vignetteRoot;
            speakerPillBg = speakerBg;
            photoUnlockBanner = photoBanner;
            photoUnlockText = photoTxt;
        }

        public void BindDateHeader(
            GameObject headerRoot,
            UnityEngine.UI.Image accentDot,
            TMP_Text headerTitle,
            TMP_Text headerSubtitle)
        {
            dateHeaderRoot = headerRoot;
            dateHeaderAccentDot = accentDot;
            dateHeaderTitleText = headerTitle;
            dateHeaderSubtitleText = headerSubtitle;
        }

        public void BindComicPanelAccents(GameObject comicRoot, UnityEngine.UI.Image halftoneImg)
        {
            comicPanelAccentRoot = comicRoot;
            comicHalftoneAccentImage = halftoneImg;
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

        private void Update()
        {
            if (!_isTyping || dialogueBodyText == null) return;

            _typewriterProgress += Time.unscaledDeltaTime * TypewriterCharsPerSec;
            int visible = Mathf.Clamp(Mathf.FloorToInt(_typewriterProgress), 0, _totalVisibleCharacters);
            dialogueBodyText.maxVisibleCharacters = visible;

            if (visible >= _totalVisibleCharacters)
            {
                CompleteTypewriterImmediately();
            }
        }

        public void CompleteTypewriterImmediately()
        {
            _isTyping = false;
            if (dialogueBodyText != null)
            {
                dialogueBodyText.maxVisibleCharacters = int.MaxValue;
            }
            if (continueHintText != null && (choicesContainer == null || !choicesContainer.activeSelf))
            {
                continueHintText.gameObject.SetActive(true);
                continueHintText.text = "Continue  ▸";
            }
        }

        public void HideAll()
        {
            _isTyping = false;
            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(false);
            if (comicPanelAccentRoot != null) comicPanelAccentRoot.SetActive(false);
            if (dateHeaderRoot != null) dateHeaderRoot.SetActive(false);
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(false);
        }

        public void ShowDateClearBanner(ChemistryRank rank, int elapsedMs, int styleScore, bool isNewRecord, string characterId = "solana")
        {
            _activeCharId = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            HideAll();
            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(true);
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(true);

            string charLabel = FormatTitleCase(DateDialogueData.GetDisplayName(_activeCharId));
            if (dateClearTitleText != null)
                dateClearTitleText.text = isNewRecord ? "Date Clear  ·  New Personal Best" : "Date Clear";

            if (dateClearRankText != null)
            {
                dateClearRankText.text = rank.ToString();
                dateClearRankText.color = GetRankColor(rank);
            }

            if (dateClearSubText != null)
                dateClearSubText.text = $"{charLabel}   ·   {RouteRunManager.FormatTimeMs(elapsedMs)}   ·   Style {styleScore:N0}";
        }

        /// <summary>
        /// Displays a beat from a parsed plain-text dating script (with Date header, TMP rich-text stage cues,
        /// distinct You vs heroine speaker styling, and smooth typewriter reveal).
        /// </summary>
        public void ShowScriptedBeat(
            DateScriptNode node,
            DateScriptChapter chapter,
            string characterId,
            ChemistryRank rank,
            int elapsedMs,
            int styleScore,
            bool isReplay)
        {
            if (node == null) return;
            if (!string.IsNullOrEmpty(characterId))
                _activeCharId = characterId.ToLowerInvariant();

            EnsureDateHeaderRuntime();
            EnsureExtendedDialogueTextSettings();

            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(true);
            if (comicPanelAccentRoot != null) comicPanelAccentRoot.SetActive(true);
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(true);

            Color acc = DateDialogueData.GetAccentColor(_activeCharId);
            if (comicHalftoneAccentImage != null)
                comicHalftoneAccentImage.color = new Color(acc.r, acc.g, acc.b, 0.24f);

            UpdateDateHeaderDisplay(chapter, acc);

            // Speaker pill styling: distinct calm slate pill for "You", character accent pill for heroine
            string speakerDisplay = node.IsPlayerLine ? "You" : FormatTitleCase(node.Speaker);
            if (speakerNameText != null)
                speakerNameText.text = speakerDisplay;

            if (speakerPillBg != null)
            {
                if (node.IsPlayerLine)
                {
                    speakerPillBg.color = PlayerSpeakerPillColor;
                    if (speakerNameText != null)
                        speakerNameText.color = new Color(0.95f, 0.96f, 0.99f, 1f);
                }
                else
                {
                    speakerPillBg.color = acc;
                    if (speakerNameText != null)
                    {
                        float luma = acc.r * 0.299f + acc.g * 0.587f + acc.b * 0.114f;
                        speakerNameText.color = luma > 0.58f ? new Color(0.08f, 0.10f, 0.14f, 1f) : Color.white;
                    }
                }
            }

            if (runSummaryBadgeText != null)
            {
                if (chapter != null)
                {
                    runSummaryBadgeText.text = isReplay
                        ? $"REPLAY  ·  {chapter.HeaderDisplay}"
                        : $"{chapter.HeaderDisplay}  ·  Rank {rank}";
                }
                else
                {
                    runSummaryBadgeText.text = $"Rank {rank}  ·  {RouteRunManager.FormatTimeMs(elapsedMs)}  ·  {styleScore:N0} Style";
                }
            }

            BeginTypewriter(node.FormattedRichText);
        }

        /// <summary>
        /// Displays a 2-option or 3-option branching choice prompt from a parsed plain-text dating script.
        /// </summary>
        public void ShowScriptedChoices(List<DateScriptChoiceOption> options, DateScriptChapter chapter)
        {
            CompleteTypewriterImmediately();
            EnsureDateHeaderRuntime();

            Color acc = DateDialogueData.GetAccentColor(_activeCharId);
            UpdateDateHeaderDisplay(chapter, acc);

            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(true);
            if (comicPanelAccentRoot != null) comicPanelAccentRoot.SetActive(true);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(true);
            if (choicesContainer != null) choicesContainer.SetActive(true);
            if (continueHintText != null) continueHintText.gameObject.SetActive(false);

            if (choiceButtons == null || options == null) return;

            int count = Mathf.Min(options.Count, choiceButtons.Length);
            LayoutChoicePillsForCount(count);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool active = i < count;
                if (choiceButtons[i] != null)
                    choiceButtons[i].gameObject.SetActive(active);

                if (active)
                {
                    DateScriptChoiceOption opt = options[i];
                    if (choiceLabelTexts != null && i < choiceLabelTexts.Length && choiceLabelTexts[i] != null)
                    {
                        TMP_Text lbl = choiceLabelTexts[i];
                        lbl.textWrappingMode = TextWrappingModes.Normal;
                        lbl.enableAutoSizing = true;
                        lbl.fontSizeMin = 13.5f;
                        lbl.fontSizeMax = 16.5f;
                        lbl.richText = true;
                        lbl.text = opt.FormattedRichText;
                    }
                    if (choiceSubTexts != null && i < choiceSubTexts.Length && choiceSubTexts[i] != null)
                    {
                        string kindTag = opt.IsActionChoice ? "ACTION" : $"OPTION {opt.Key}";
                        choiceSubTexts[i].text = $"[{i + 1}]  {kindTag}";
                    }
                }
            }
        }

        public void ShowDialogueBeat(DateDialogueBeat beat, ChemistryRank rank, int elapsedMs, int styleScore, string characterId = null)
        {
            if (!string.IsNullOrEmpty(characterId))
                _activeCharId = characterId.ToLowerInvariant();

            EnsureExtendedDialogueTextSettings();

            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(true);
            if (comicPanelAccentRoot != null) comicPanelAccentRoot.SetActive(true);
            if (dateHeaderRoot != null) dateHeaderRoot.SetActive(false);
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(true);

            Color acc = DateDialogueData.GetAccentColor(_activeCharId);
            if (comicHalftoneAccentImage != null)
                comicHalftoneAccentImage.color = new Color(acc.r, acc.g, acc.b, 0.24f);

            if (speakerNameText != null)
                speakerNameText.text = FormatTitleCase(beat.Speaker);

            if (speakerPillBg != null)
            {
                speakerPillBg.color = acc;
                if (speakerNameText != null)
                {
                    float luma = acc.r * 0.299f + acc.g * 0.587f + acc.b * 0.114f;
                    speakerNameText.color = luma > 0.58f ? new Color(0.08f, 0.10f, 0.14f, 1f) : Color.white;
                }
            }

            if (runSummaryBadgeText != null)
                runSummaryBadgeText.text = $"Rank {rank}  ·  {RouteRunManager.FormatTimeMs(elapsedMs)}  ·  {styleScore:N0} Style";

            BeginTypewriter(beat.Line);
        }

        public void ShowChoices(DateChoiceOption[] choices)
        {
            CompleteTypewriterImmediately();

            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(true);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(true);
            if (choicesContainer != null) choicesContainer.SetActive(true);
            if (continueHintText != null) continueHintText.gameObject.SetActive(false);

            if (choiceButtons == null || choices == null) return;
            int count = Mathf.Min(choices.Length, choiceButtons.Length);
            LayoutChoicePillsForCount(count);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool active = i < count;
                if (choiceButtons[i] != null)
                    choiceButtons[i].gameObject.SetActive(active);

                if (active)
                {
                    if (choiceLabelTexts != null && i < choiceLabelTexts.Length && choiceLabelTexts[i] != null)
                    {
                        choiceLabelTexts[i].enableAutoSizing = true;
                        choiceLabelTexts[i].fontSizeMin = 13.5f;
                        choiceLabelTexts[i].fontSizeMax = 16f;
                        choiceLabelTexts[i].text = choices[i].Label;
                    }
                    if (choiceSubTexts != null && i < choiceSubTexts.Length && choiceSubTexts[i] != null)
                        choiceSubTexts[i].text = $"[{i + 1}]  {FormatTitleCase(choices[i].SubLabel)}";
                }
            }
        }

        public void ShowEndingCard(
            DateEndingDefinition ending,
            ChemistryRank rank,
            int elapsedMs,
            int styleScore,
            bool isNewRecord,
            bool isReplay = false)
        {
            _isTyping = false;
            if (framingVignetteRoot != null) framingVignetteRoot.SetActive(true);
            if (comicPanelAccentRoot != null) comicPanelAccentRoot.SetActive(false);
            if (dateHeaderRoot != null) dateHeaderRoot.SetActive(false);
            if (dateClearBannerRoot != null) dateClearBannerRoot.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(false);
            if (vnOverlayRoot != null) vnOverlayRoot.SetActive(false);
            if (endingCardRoot != null) endingCardRoot.SetActive(true);

            if (endingTitleText != null)
                endingTitleText.text = ending.Title;

            if (endingSubtitleText != null)
                endingSubtitleText.text = FormatTitleCase(ending.Subtitle);

            if (endingHeartsText != null)
                endingHeartsText.text = FormatHeartsRichText(ending.Hearts, 3);

            if (photoUnlockBanner != null)
            {
                bool unlocked = ending.Hearts >= 1;
                photoUnlockBanner.SetActive(unlocked);
                if (unlocked && photoUnlockText != null)
                {
                    string girl = FormatTitleCase(DateDialogueData.GetDisplayName(_activeCharId));
                    photoUnlockText.text = isReplay
                        ? $"★  {girl} · Date Replay Complete"
                        : $"★  {girl}'s Gallery Snapshot Unlocked on Phone";
                }
            }

            if (endingStatsText != null)
            {
                if (isReplay)
                {
                    endingStatsText.text =
                        $"Hub Date Replay Complete\n" +
                        $"Heart Chapter <color=#FF5B8E>{ending.Hearts} / 3</color>";
                }
                else
                {
                    string pbTag = isNewRecord ? "  <color=#6BEBA3>NEW PB</color>" : string.Empty;
                    endingStatsText.text =
                        $"Rank <color=#F9D258>{rank}</color>   ·   Time {RouteRunManager.FormatTimeMs(elapsedMs)}{pbTag}\n" +
                        $"Style {styleScore:N0}   ·   Hearts Earned <color=#FF5B8E>{ending.Hearts} / 3</color>";
                }
            }
        }

        private void BeginTypewriter(string richText)
        {
            if (dialogueBodyText == null) return;

            dialogueBodyText.richText = true;
            dialogueBodyText.text = richText ?? string.Empty;
            dialogueBodyText.maxVisibleCharacters = int.MaxValue;
            dialogueBodyText.ForceMeshUpdate();

            _totalVisibleCharacters = dialogueBodyText.textInfo.characterCount;
            if (_totalVisibleCharacters <= 0)
            {
                _isTyping = false;
                dialogueBodyText.maxVisibleCharacters = int.MaxValue;
                if (continueHintText != null)
                {
                    continueHintText.gameObject.SetActive(true);
                    continueHintText.text = "Continue  ▸";
                }
                return;
            }

            _typewriterProgress = 0f;
            _isTyping = true;
            dialogueBodyText.maxVisibleCharacters = 0;

            if (continueHintText != null)
            {
                continueHintText.gameObject.SetActive(true);
                continueHintText.text = "Skip  ▸";
            }
        }

        private void LayoutChoicePillsForCount(int count)
        {
            if (choiceButtons == null || count <= 0) return;
            const float spacing = 104f;
            float topOffset = (count - 1) * 0.5f * spacing;

            for (int i = 0; i < count && i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null) continue;
                var rt = choiceButtons[i].GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchoredPosition = new Vector2(0f, topOffset - i * spacing);
                    if (rt.sizeDelta.y < 90f)
                        rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 568f), 92f);
                }
            }
        }

        private void EnsureExtendedDialogueTextSettings()
        {
            if (dialogueBodyText == null) return;
            dialogueBodyText.richText = true;
            dialogueBodyText.textWrappingMode = TextWrappingModes.Normal;
            dialogueBodyText.overflowMode = TextOverflowModes.Overflow;
            dialogueBodyText.enableAutoSizing = true;
            dialogueBodyText.fontSizeMin = 17.5f;
            dialogueBodyText.fontSizeMax = 22.5f;
            dialogueBodyText.lineSpacing = 6f;

            // Ensure generous room inside the dialogue card for multi-part action + dialogue beats
            if (vnOverlayRoot != null)
            {
                var cardRt = vnOverlayRoot.GetComponent<RectTransform>();
                if (cardRt != null && cardRt.sizeDelta.y < 186f)
                {
                    cardRt.sizeDelta = new Vector2(Mathf.Max(cardRt.sizeDelta.x, 1160f), 192f);
                }
            }
            var bodyRt = dialogueBodyText.rectTransform;
            if (bodyRt != null && bodyRt.sizeDelta.y < 126f)
            {
                bodyRt.anchoredPosition = new Vector2(36f, -32f);
                bodyRt.sizeDelta = new Vector2(1088f, 128f);
            }
        }

        private void UpdateDateHeaderDisplay(DateScriptChapter chapter, Color accent)
        {
            if (dateHeaderRoot == null) return;
            if (chapter == null)
            {
                dateHeaderRoot.SetActive(false);
                return;
            }

            dateHeaderRoot.SetActive(true);
            if (dateHeaderAccentDot != null)
                dateHeaderAccentDot.color = accent;
            if (dateHeaderTitleText != null)
                dateHeaderTitleText.text = chapter.HeaderDisplay;

            bool hasSub = !string.IsNullOrWhiteSpace(chapter.Subtitle);
            if (dateHeaderSubtitleText != null)
            {
                dateHeaderSubtitleText.gameObject.SetActive(hasSub);
                if (hasSub)
                    dateHeaderSubtitleText.text = chapter.Subtitle;
            }
        }

        private void EnsureDateHeaderRuntime()
        {
            if (dateHeaderRoot != null || vnOverlayRoot == null) return;

            Transform canvasRoot = vnOverlayRoot.transform.parent;
            if (canvasRoot == null) return;

            Transform existing = canvasRoot.Find("DateChapterHeader");
            if (existing != null)
            {
                dateHeaderRoot = existing.gameObject;
                dateHeaderAccentDot = existing.Find("AccentDot")?.GetComponent<UnityEngine.UI.Image>();
                dateHeaderTitleText = existing.Find("HeaderTitle")?.GetComponent<TMP_Text>();
                dateHeaderSubtitleText = existing.Find("HeaderSubtitle")?.GetComponent<TMP_Text>();
                return;
            }

            var headerGo = new GameObject("DateChapterHeader");
            headerGo.transform.SetParent(canvasRoot, false);
            var hRt = headerGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(0f, 1f);
            hRt.pivot = new Vector2(0f, 1f);
            hRt.anchoredPosition = new Vector2(36f, -26f);
            hRt.sizeDelta = new Vector2(580f, 68f);

            var bg = headerGo.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.86f);
            bg.raycastTarget = false;

            var dotGo = new GameObject("AccentDot");
            dotGo.transform.SetParent(hRt, false);
            var dRt = dotGo.AddComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(0f, 1f);
            dRt.pivot = new Vector2(0f, 0.5f);
            dRt.anchoredPosition = new Vector2(18f, -22f);
            dRt.sizeDelta = new Vector2(10f, 10f);
            dateHeaderAccentDot = dotGo.AddComponent<UnityEngine.UI.Image>();
            dateHeaderAccentDot.color = RankSColor;
            dateHeaderAccentDot.raycastTarget = false;

            var titleGo = new GameObject("HeaderTitle");
            titleGo.transform.SetParent(hRt, false);
            var tRt = titleGo.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(38f, -10f);
            tRt.sizeDelta = new Vector2(-52f, 24f);
            dateHeaderTitleText = titleGo.AddComponent<TextMeshProUGUI>();
            dateHeaderTitleText.fontSize = 16f;
            dateHeaderTitleText.fontStyle = FontStyles.Bold;
            dateHeaderTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            dateHeaderTitleText.color = new Color(0.97f, 0.96f, 0.94f, 1f);
            dateHeaderTitleText.characterSpacing = 3f;
            dateHeaderTitleText.raycastTarget = false;

            var subGo = new GameObject("HeaderSubtitle");
            subGo.transform.SetParent(hRt, false);
            var sRt = subGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0f, 1f);
            sRt.anchoredPosition = new Vector2(38f, -35f);
            sRt.sizeDelta = new Vector2(-52f, 28f);
            dateHeaderSubtitleText = subGo.AddComponent<TextMeshProUGUI>();
            dateHeaderSubtitleText.fontSize = 12f;
            dateHeaderSubtitleText.fontStyle = FontStyles.Italic;
            dateHeaderSubtitleText.alignment = TextAlignmentOptions.TopLeft;
            dateHeaderSubtitleText.color = new Color(0.74f, 0.80f, 0.89f, 0.92f);
            dateHeaderSubtitleText.textWrappingMode = TextWrappingModes.Normal;
            dateHeaderSubtitleText.enableAutoSizing = true;
            dateHeaderSubtitleText.fontSizeMin = 10f;
            dateHeaderSubtitleText.fontSizeMax = 12f;
            dateHeaderSubtitleText.raycastTarget = false;

            dateHeaderRoot = headerGo;
            dateHeaderRoot.SetActive(false);
        }

        public static string FormatHeartsRichText(int filled, int total)
        {
            int clamped = Mathf.Clamp(filled, 0, total);
            string s = string.Empty;
            for (int i = 0; i < total; i++)
            {
                if (i > 0) s += " ";
                s += i < clamped ? "<color=#FF5B8E>♥</color>" : "<color=#3E485C>♥</color>";
            }
            return s;
        }

        private static string FormatTitleCase(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            char[] chars = s.ToLowerInvariant().ToCharArray();
            bool capNext = true;
            for (int i = 0; i < chars.Length; i++)
            {
                if (capNext && char.IsLetter(chars[i]))
                {
                    chars[i] = char.ToUpperInvariant(chars[i]);
                    capNext = false;
                }
                else if (chars[i] == ' ' || chars[i] == '-' || chars[i] == '·' || chars[i] == '/')
                {
                    capNext = true;
                }
            }
            return new string(chars);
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
