using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    [Serializable]
    public struct SmartphoneContactMeta
    {
        public string characterId;
        public string displayName;
        public string archetypeSubtitle;
        public string routeId;
        public string routeDisplayName;
        public Color accentColor;
        public string tag1;
        public string tag2;
        public string proText;
        public string conText;
        public Sprite[] galleryPhotos;
        public string[] photoCaptions;
    }

    [Serializable]
    public struct SmartphoneGridCardRefs
    {
        public string characterId;
        public UnityEngine.UI.Button cardButton;
        public UnityEngine.UI.Image portraitImage;
        public UnityEngine.UI.Image accentBar;
        public TMP_Text nameText;
        public TMP_Text subtitleText;
        public TMP_Text heartsText;
        public TMP_Text rankBadgeText;
        public UnityEngine.UI.Image rankBadgeBg;
    }

    /// <summary>
    /// Diegetic stylized in-game Smartphone UI for Jungle Hub (toggled with TAB or Hub Runestone):
    /// - Contacts / Gallery Grid featuring real in-engine Poiyomi-lit portraits of Solana, Kora, Vexa, and Lumi
    /// - Character Profile View with selectable in-engine photo gallery, 3-Heart mastery, Best Time / Top Style Rank,
    ///   human-readable Playstyle tags + 2 short Pro/Con rows (zero raw physics constants), and bold "Start Date" button
    /// - Integrated Settings App (First-Person FOV slider, Camera Sensitivity slider, optional F3 Debug HUD toggle)
    /// </summary>
    public class SmartphoneHud : MonoBehaviour
    {
        [Header("Hub Interaction Prompt")]
        [SerializeField] private GameObject interactPromptRoot;
        [SerializeField] private TMP_Text interactPromptText;

        [Header("Phone Shell & Animation")]
        [SerializeField] private GameObject phoneOverlayRoot;
        [SerializeField] private CanvasGroup phoneCanvasGroup;
        [SerializeField] private RectTransform phoneFrameRect;
        [SerializeField] private TMP_Text statusHeartsText;
        [SerializeField] private UnityEngine.UI.Button backdropCloseButton;

        [Header("Pages")]
        [SerializeField] private GameObject contactsPageRoot;
        [SerializeField] private GameObject profilePageRoot;
        [SerializeField] private GameObject settingsPageRoot;

        [Header("Contacts Grid")]
        [SerializeField] private SmartphoneContactMeta[] contacts = Array.Empty<SmartphoneContactMeta>();
        [SerializeField] private SmartphoneGridCardRefs[] gridCards = Array.Empty<SmartphoneGridCardRefs>();

        [Header("Character Profile View")]
        [SerializeField] private UnityEngine.UI.Button profileBackButton;
        [SerializeField] private TMP_Text profileHeaderNameText;
        [SerializeField] private TMP_Text profileRouteLabelText;
        [SerializeField] private UnityEngine.UI.Image profileAccentDot;
        [SerializeField] private UnityEngine.UI.Image heroPhotoImage;
        [SerializeField] private TMP_Text heroPhotoCaptionText;
        [SerializeField] private GameObject photoLockOverlay;
        [SerializeField] private TMP_Text photoLockLabelText;
        [SerializeField] private UnityEngine.UI.Button[] galleryThumbButtons;
        [SerializeField] private UnityEngine.UI.Image[] galleryThumbImages;
        [SerializeField] private UnityEngine.UI.Image[] galleryThumbOutlines;
        [SerializeField] private TMP_Text profileHeartsText;
        [SerializeField] private TMP_Text profileBestTimeText;
        [SerializeField] private TMP_Text profileTopStyleText;
        [SerializeField] private TMP_Text profileTag1Text;
        [SerializeField] private TMP_Text profileTag2Text;
        [SerializeField] private TMP_Text profileTag3Text;
        [SerializeField] private UnityEngine.UI.Image profileTag1Bg;
        [SerializeField] private UnityEngine.UI.Image profileTag2Bg;
        [SerializeField] private UnityEngine.UI.Image profileTag3Bg;
        [SerializeField] private GameObject profileProConCardRoot;
        [SerializeField] private TMP_Text profileProText;
        [SerializeField] private TMP_Text profileConText;
        [SerializeField] private GameObject profileBioCardRoot;
        [SerializeField] private TMP_Text profileBioText;
        [SerializeField] private GameObject replayDatesRowRoot;
        [SerializeField] private UnityEngine.UI.Button[] replayDateButtons;
        [SerializeField] private UnityEngine.UI.Image[] replayDateButtonBgs;
        [SerializeField] private TMP_Text[] replayDateLabels;
        [SerializeField] private UnityEngine.UI.Button startDateButton;
        [SerializeField] private UnityEngine.UI.Image startDateButtonBg;
        [SerializeField] private TMP_Text startDateButtonLabel;

        [Header("Settings App")]
        [SerializeField] private UnityEngine.UI.Slider settingsFovSlider;
        [SerializeField] private TMP_Text settingsFovValueText;
        [SerializeField] private UnityEngine.UI.Slider settingsSensSlider;
        [SerializeField] private TMP_Text settingsSensValueText;
        [SerializeField] private UnityEngine.UI.Button settingsDebugToggleButton;
        [SerializeField] private UnityEngine.UI.Image settingsDebugToggleBg;
        [SerializeField] private TMP_Text settingsDebugToggleText;
        [SerializeField] private UnityEngine.UI.Button settingsImpactFlashButton;
        [SerializeField] private UnityEngine.UI.Image settingsImpactFlashBg;
        [SerializeField] private TMP_Text settingsImpactFlashText;
        [SerializeField] private UnityEngine.UI.Button settingsCamRollButton;
        [SerializeField] private UnityEngine.UI.Image settingsCamRollBg;
        [SerializeField] private TMP_Text settingsCamRollText;

        [Header("Bottom Navigation Dock")]
        [SerializeField] private UnityEngine.UI.Button navContactsButton;
        [SerializeField] private UnityEngine.UI.Image navContactsHighlight;
        [SerializeField] private UnityEngine.UI.Button navSettingsButton;
        [SerializeField] private UnityEngine.UI.Image navSettingsHighlight;
        [SerializeField] private UnityEngine.UI.Button navCloseButton;

        private JungleHubController _hubController;
        private JunglePlayerController _player;
        private string _selectedCharId = "solana";
        private int _selectedPhotoIdx;
        private bool _isOpen;
        private float _openAnim01;
        private bool _suppressCallbacks;

        public bool IsOpen => _isOpen;
        public string SelectedCharacterId => _selectedCharId;
        public string CurrentProfileBio => profileBioText != null && profileBioCardRoot != null && profileBioCardRoot.activeSelf ? profileBioText.text : string.Empty;
        public string[] CurrentProfileTags
        {
            get
            {
                var list = new System.Collections.Generic.List<string>(3);
                if (profileTag1Text != null && profileTag1Text.gameObject.activeInHierarchy) list.Add(profileTag1Text.text);
                if (profileTag2Text != null && profileTag2Text.gameObject.activeInHierarchy) list.Add(profileTag2Text.text);
                if (profileTag3Text != null && profileTag3Text.gameObject.activeInHierarchy) list.Add(profileTag3Text.text);
                return list.ToArray();
            }
        }

        private static readonly Color TabActiveBg = new Color(0.95f, 0.78f, 0.32f, 0.22f);
        private static readonly Color TabInactiveBg = new Color(1f, 1f, 1f, 0.04f);
        private static readonly Color ToggleOnColor = new Color(0.32f, 0.84f, 0.56f, 0.92f);
        private static readonly Color ToggleOffColor = new Color(0.24f, 0.28f, 0.36f, 0.92f);

        public void BindAll(
            GameObject promptRoot,
            TMP_Text promptTxt,
            GameObject overlayRoot,
            CanvasGroup cg,
            RectTransform frameRect,
            TMP_Text statusHearts,
            UnityEngine.UI.Button backdropBtn,
            GameObject contactsPage,
            GameObject profilePage,
            GameObject settingsPage,
            SmartphoneContactMeta[] contactMetas,
            SmartphoneGridCardRefs[] cardRefs,
            UnityEngine.UI.Button backBtn,
            TMP_Text profName,
            TMP_Text profRoute,
            UnityEngine.UI.Image profAccent,
            UnityEngine.UI.Image heroImg,
            TMP_Text heroCaption,
            GameObject lockObj,
            TMP_Text lockLbl,
            UnityEngine.UI.Button[] thumbBtns,
            UnityEngine.UI.Image[] thumbImgs,
            UnityEngine.UI.Image[] thumbBorders,
            TMP_Text profHearts,
            TMP_Text profBestTime,
            TMP_Text profTopStyle,
            TMP_Text tag1Txt,
            TMP_Text tag2Txt,
            UnityEngine.UI.Image tag1Bg,
            UnityEngine.UI.Image tag2Bg,
            TMP_Text proTxt,
            TMP_Text conTxt,
            UnityEngine.UI.Button startBtn,
            UnityEngine.UI.Image startBg,
            TMP_Text startLbl,
            UnityEngine.UI.Slider fovSlider,
            TMP_Text fovVal,
            UnityEngine.UI.Slider sensSlider,
            TMP_Text sensVal,
            UnityEngine.UI.Button debugBtn,
            UnityEngine.UI.Image debugBg,
            TMP_Text debugTxt,
            UnityEngine.UI.Button navCastBtn,
            UnityEngine.UI.Image navCastHl,
            UnityEngine.UI.Button navSetBtn,
            UnityEngine.UI.Image navSetHl,
            UnityEngine.UI.Button navCloseBtn)
        {
            interactPromptRoot = promptRoot;
            interactPromptText = promptTxt;
            phoneOverlayRoot = overlayRoot;
            phoneCanvasGroup = cg;
            phoneFrameRect = frameRect;
            statusHeartsText = statusHearts;
            backdropCloseButton = backdropBtn;
            contactsPageRoot = contactsPage;
            profilePageRoot = profilePage;
            settingsPageRoot = settingsPage;
            contacts = contactMetas ?? Array.Empty<SmartphoneContactMeta>();
            gridCards = cardRefs ?? Array.Empty<SmartphoneGridCardRefs>();
            profileBackButton = backBtn;
            profileHeaderNameText = profName;
            profileRouteLabelText = profRoute;
            profileAccentDot = profAccent;
            heroPhotoImage = heroImg;
            heroPhotoCaptionText = heroCaption;
            photoLockOverlay = lockObj;
            photoLockLabelText = lockLbl;
            galleryThumbButtons = thumbBtns;
            galleryThumbImages = thumbImgs;
            galleryThumbOutlines = thumbBorders;
            profileHeartsText = profHearts;
            profileBestTimeText = profBestTime;
            profileTopStyleText = profTopStyle;
            profileTag1Text = tag1Txt;
            profileTag2Text = tag2Txt;
            profileTag1Bg = tag1Bg;
            profileTag2Bg = tag2Bg;
            profileProText = proTxt;
            profileConText = conTxt;
            startDateButton = startBtn;
            startDateButtonBg = startBg;
            startDateButtonLabel = startLbl;
            settingsFovSlider = fovSlider;
            settingsFovValueText = fovVal;
            settingsSensSlider = sensSlider;
            settingsSensValueText = sensVal;
            settingsDebugToggleButton = debugBtn;
            settingsDebugToggleBg = debugBg;
            settingsDebugToggleText = debugTxt;
            navContactsButton = navCastBtn;
            navContactsHighlight = navCastHl;
            navSettingsButton = navSetBtn;
            navSettingsHighlight = navSetHl;
            navCloseButton = navCloseBtn;
        }

        private void Awake()
        {
            _player = FindAnyObjectByType<JunglePlayerController>();
            SaveDataManager.SettingsChanged += SyncSettingsControls;
            WireButtons();
            if (phoneOverlayRoot != null)
                phoneOverlayRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            SaveDataManager.SettingsChanged -= SyncSettingsControls;
        }

        public void BindController(JungleHubController hubController)
        {
            _hubController = hubController;
            if (_player == null) _player = FindAnyObjectByType<JunglePlayerController>();
            WireButtons();
        }

        private void WireButtons()
        {
            if (backdropCloseButton != null)
            {
                backdropCloseButton.onClick.RemoveAllListeners();
                backdropCloseButton.onClick.AddListener(() => _hubController?.CloseRomanceBoard());
            }

            if (gridCards != null)
            {
                for (int i = 0; i < gridCards.Length; i++)
                {
                    if (gridCards[i].cardButton == null) continue;
                    string cid = gridCards[i].characterId;
                    gridCards[i].cardButton.onClick.RemoveAllListeners();
                    gridCards[i].cardButton.onClick.AddListener(() => OpenCharacterProfile(cid));
                }
            }

            if (profileBackButton != null)
            {
                profileBackButton.onClick.RemoveAllListeners();
                profileBackButton.onClick.AddListener(ShowContactsPage);
            }

            if (galleryThumbButtons != null)
            {
                for (int i = 0; i < galleryThumbButtons.Length; i++)
                {
                    if (galleryThumbButtons[i] == null) continue;
                    int idx = i;
                    galleryThumbButtons[i].onClick.RemoveAllListeners();
                    galleryThumbButtons[i].onClick.AddListener(() => SelectGalleryPhoto(idx));
                }
            }

            if (startDateButton != null)
            {
                startDateButton.onClick.RemoveAllListeners();
                startDateButton.onClick.AddListener(() => _hubController?.EnterRouteByCharacterId(_selectedCharId));
            }

            if (replayDateButtons != null)
            {
                for (int i = 0; i < replayDateButtons.Length; i++)
                {
                    if (replayDateButtons[i] == null) continue;
                    int dateNum = i + 1;
                    replayDateButtons[i].onClick.RemoveAllListeners();
                    replayDateButtons[i].onClick.AddListener(() => ReplaySelectedDate(dateNum));
                }
            }

            if (navContactsButton != null)
            {
                navContactsButton.onClick.RemoveAllListeners();
                navContactsButton.onClick.AddListener(ShowContactsPage);
            }

            if (navSettingsButton != null)
            {
                navSettingsButton.onClick.RemoveAllListeners();
                navSettingsButton.onClick.AddListener(ShowSettingsPage);
            }

            if (navCloseButton != null)
            {
                navCloseButton.onClick.RemoveAllListeners();
                navCloseButton.onClick.AddListener(() => _hubController?.CloseRomanceBoard());
            }

            if (settingsFovSlider != null)
            {
                settingsFovSlider.minValue = SaveDataManager.MinFirstPersonFov;
                settingsFovSlider.maxValue = SaveDataManager.MaxFirstPersonFov;
                settingsFovSlider.wholeNumbers = true;
                settingsFovSlider.onValueChanged.RemoveAllListeners();
                settingsFovSlider.onValueChanged.AddListener(v =>
                {
                    if (_suppressCallbacks) return;
                    if (_player != null) _player.SetFirstPersonFov(v);
                    else SaveDataManager.SetFirstPersonFov(v);
                    if (settingsFovValueText != null) settingsFovValueText.text = $"{Mathf.RoundToInt(v)}°";
                });
            }

            if (settingsSensSlider != null)
            {
                settingsSensSlider.minValue = SaveDataManager.MinMouseSensitivity;
                settingsSensSlider.maxValue = SaveDataManager.MaxMouseSensitivity;
                settingsSensSlider.wholeNumbers = false;
                settingsSensSlider.onValueChanged.RemoveAllListeners();
                settingsSensSlider.onValueChanged.AddListener(v =>
                {
                    if (_suppressCallbacks) return;
                    if (_player != null) _player.SetMouseSensitivity(v);
                    else SaveDataManager.SetMouseSensitivity(v);
                    if (settingsSensValueText != null) settingsSensValueText.text = $"{v:0.0}×";
                });
            }

            if (settingsDebugToggleButton != null)
            {
                settingsDebugToggleButton.onClick.RemoveAllListeners();
                settingsDebugToggleButton.onClick.AddListener(() =>
                {
                    bool next = !SaveDataManager.GetShowDebugHud();
                    SaveDataManager.SetShowDebugHud(next);
                    SyncSettingsControls();
                });
            }

            if (settingsImpactFlashButton != null)
            {
                settingsImpactFlashButton.onClick.RemoveAllListeners();
                settingsImpactFlashButton.onClick.AddListener(() =>
                {
                    bool next = !SaveDataManager.GetImpactFlashesEnabled();
                    SaveDataManager.SetImpactFlashesEnabled(next);
                    SyncSettingsControls();
                });
            }

            if (settingsCamRollButton != null)
            {
                settingsCamRollButton.onClick.RemoveAllListeners();
                settingsCamRollButton.onClick.AddListener(() =>
                {
                    bool next = !SaveDataManager.GetDynamicCameraRollEnabled();
                    SaveDataManager.SetDynamicCameraRollEnabled(next);
                    SyncSettingsControls();
                });
            }
        }

        public void BindSection4SettingsToggles(
            UnityEngine.UI.Button impactBtn,
            UnityEngine.UI.Image impactBg,
            TMP_Text impactTxt,
            UnityEngine.UI.Button rollBtn,
            UnityEngine.UI.Image rollBg,
            TMP_Text rollTxt)
        {
            settingsImpactFlashButton = impactBtn;
            settingsImpactFlashBg = impactBg;
            settingsImpactFlashText = impactTxt;
            settingsCamRollButton = rollBtn;
            settingsCamRollBg = rollBg;
            settingsCamRollText = rollTxt;
            WireButtons();
            SyncSettingsControls();
        }

        public void BindDatingScriptProfileExtras(
            TMP_Text tag3Txt,
            UnityEngine.UI.Image tag3Bg,
            GameObject proConRoot,
            GameObject bioCardRoot,
            TMP_Text bioTxt,
            GameObject replayRowRoot,
            UnityEngine.UI.Button[] replayBtns,
            UnityEngine.UI.Image[] replayBgs,
            TMP_Text[] replayLbls)
        {
            profileTag3Text = tag3Txt;
            profileTag3Bg = tag3Bg;
            profileProConCardRoot = proConRoot;
            profileBioCardRoot = bioCardRoot;
            profileBioText = bioTxt;
            replayDatesRowRoot = replayRowRoot;
            replayDateButtons = replayBtns;
            replayDateButtonBgs = replayBgs;
            replayDateLabels = replayLbls;
            WireButtons();
        }

        public void ReplaySelectedDate(int dateNumber)
        {
            SmartphoneContactMeta meta = FindContactMeta(_selectedCharId);
            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(meta.characterId, meta.routeId);
            if (dateNumber < 1 || dateNumber > rec.bestHearts) return;
            if (!DateDialogueData.HasScriptedDates(meta.characterId)) return;

            _hubController?.ReplayDateByCharacterId(meta.characterId, dateNumber);
        }

        public void SetInteractPrompt(string text)
        {
            bool show = !string.IsNullOrEmpty(text) && !_isOpen;
            if (interactPromptRoot != null && interactPromptRoot.activeSelf != show)
                interactPromptRoot.SetActive(show);
            if (show && interactPromptText != null)
                interactPromptText.text = text;
        }

        public void SetVisible(bool visible)
        {
            _isOpen = visible;
            if (phoneOverlayRoot != null)
                phoneOverlayRoot.SetActive(visible);

            if (visible)
            {
                _openAnim01 = 0f;
                RefreshFromSaveData();
                ShowContactsPage();
                SyncSettingsControls();
            }
        }

        public void ShowContactsPage()
        {
            if (contactsPageRoot != null) contactsPageRoot.SetActive(true);
            if (profilePageRoot != null) profilePageRoot.SetActive(false);
            if (settingsPageRoot != null) settingsPageRoot.SetActive(false);
            UpdateNavHighlights(settingsActive: false);
            RefreshFromSaveData();
        }

        public void OpenCharacterProfile(string characterId)
        {
            _selectedCharId = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            _selectedPhotoIdx = 0;

            if (contactsPageRoot != null) contactsPageRoot.SetActive(false);
            if (profilePageRoot != null) profilePageRoot.SetActive(true);
            if (settingsPageRoot != null) settingsPageRoot.SetActive(false);
            UpdateNavHighlights(settingsActive: false);
            RefreshProfilePage();
        }

        public void ShowSettingsPage()
        {
            if (contactsPageRoot != null) contactsPageRoot.SetActive(false);
            if (profilePageRoot != null) profilePageRoot.SetActive(false);
            if (settingsPageRoot != null) settingsPageRoot.SetActive(true);
            UpdateNavHighlights(settingsActive: true);
            SyncSettingsControls();
        }

        public void SelectGalleryPhoto(int index)
        {
            SmartphoneContactMeta meta = FindContactMeta(_selectedCharId);
            if (meta.galleryPhotos == null || meta.galleryPhotos.Length == 0) return;
            _selectedPhotoIdx = Mathf.Clamp(index, 0, meta.galleryPhotos.Length - 1);
            RefreshProfileGalleryVisuals(meta);
        }

        public void RefreshFromSaveData()
        {
            int totalHearts = SaveDataManager.GetTotalHearts();
            if (statusHeartsText != null)
                statusHeartsText.text = $"<color=#FF5B8E>♥</color> {totalHearts}/12";

            if (gridCards != null)
            {
                for (int i = 0; i < gridCards.Length; i++)
                {
                    SmartphoneGridCardRefs card = gridCards[i];
                    SmartphoneContactMeta meta = FindContactMeta(card.characterId);
                    CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(meta.characterId, meta.routeId);
                    bool cleared = rec.HasCleared || rec.bestTimeMs > 0;

                    if (card.portraitImage != null && meta.galleryPhotos != null && meta.galleryPhotos.Length > 0 && meta.galleryPhotos[0] != null)
                    {
                        card.portraitImage.sprite = meta.galleryPhotos[0];
                        card.portraitImage.preserveAspect = false;
                    }
                    if (card.accentBar != null)
                        card.accentBar.color = meta.accentColor;
                    if (card.nameText != null)
                        card.nameText.text = meta.displayName;
                    if (card.subtitleText != null)
                        card.subtitleText.text = meta.archetypeSubtitle;
                    if (card.heartsText != null)
                        card.heartsText.text = DateSceneHud.FormatHeartsRichText(rec.bestHearts, 3);
                    if (card.rankBadgeText != null)
                    {
                        card.rankBadgeText.text = cleared ? rec.bestRank : "NEW";
                        ChemistryRank cr = SaveDataManager.ParseRank(rec.bestRank);
                        bool brightBg = cleared && (cr == ChemistryRank.S || cr == ChemistryRank.A || cr == ChemistryRank.B);
                        card.rankBadgeText.color = brightBg ? new Color(0.07f, 0.09f, 0.14f, 1f) : new Color(0.95f, 0.94f, 0.90f, 1f);
                    }
                    if (card.rankBadgeBg != null)
                        card.rankBadgeBg.color = cleared ? GetChemistryColor(SaveDataManager.ParseRank(rec.bestRank)) : new Color(0.14f, 0.18f, 0.26f, 0.92f);
                }
            }

            if (profilePageRoot != null && profilePageRoot.activeSelf)
                RefreshProfilePage();
        }

        private void RefreshProfilePage()
        {
            SmartphoneContactMeta meta = FindContactMeta(_selectedCharId);
            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(meta.characterId, meta.routeId);
            bool cleared = rec.HasCleared || rec.bestTimeMs > 0;

            bool hasScript = DateDialogueData.TryGetScriptedCharacter(meta.characterId, out DatingCharacterScript parsedScript) &&
                             parsedScript != null && parsedScript.Profile != null;

            string displayName = hasScript && !string.IsNullOrWhiteSpace(parsedScript.Profile.Name)
                ? parsedScript.Profile.Name
                : meta.displayName;

            if (profileHeaderNameText != null)
                profileHeaderNameText.text = displayName;
            if (profileRouteLabelText != null)
                profileRouteLabelText.text = meta.routeDisplayName;
            if (profileAccentDot != null)
                profileAccentDot.color = meta.accentColor;

            if (profileHeartsText != null)
                profileHeartsText.text = DateSceneHud.FormatHeartsRichText(rec.bestHearts, 3);

            if (profileBestTimeText != null)
                profileBestTimeText.text = rec.bestTimeMs > 0 ? RouteRunManager.FormatTimeMs(rec.bestTimeMs) : "--:--.---";

            if (profileTopStyleText != null)
            {
                StyleRank topStyle = SaveDataManager.ParseStyleRank(rec.bestStyleRank);
                profileTopStyleText.text = cleared ? topStyle.ToString() : "—";
                profileTopStyleText.color = cleared ? RouteHud.GetStyleRankColor(topStyle) : new Color(0.60f, 0.65f, 0.74f, 1f);
            }

            Color softTagBg = new Color(meta.accentColor.r, meta.accentColor.g, meta.accentColor.b, 0.16f);
            bool useThreeTags = hasScript && parsedScript.Profile.Tags != null && parsedScript.Profile.Tags.Count >= 3;

            if (useThreeTags)
            {
                if (profileTag1Text != null) profileTag1Text.text = parsedScript.Profile.Tags[0];
                if (profileTag2Text != null) profileTag2Text.text = parsedScript.Profile.Tags[1];
                if (profileTag3Text != null) profileTag3Text.text = parsedScript.Profile.Tags[2];
                LayoutProfileTagPills(threeTagMode: true);
            }
            else
            {
                if (profileTag1Text != null) profileTag1Text.text = meta.tag1;
                if (profileTag2Text != null) profileTag2Text.text = meta.tag2;
                LayoutProfileTagPills(threeTagMode: false);
            }

            if (profileTag1Bg != null) profileTag1Bg.color = softTagBg;
            if (profileTag2Bg != null) profileTag2Bg.color = softTagBg;
            if (profileTag3Bg != null) profileTag3Bg.color = softTagBg;

            // Bio Card (parsed .txt script) vs Legacy Pro/Con Card (fallback for Kora/Vexa/Lumi until their .txt scripts exist)
            bool showBio = hasScript && !string.IsNullOrWhiteSpace(parsedScript.Profile.Bio);
            if (profileBioCardRoot != null) profileBioCardRoot.SetActive(showBio);
            if (profileProConCardRoot != null) profileProConCardRoot.SetActive(!showBio);

            if (showBio)
            {
                if (profileBioText != null)
                    profileBioText.text = $"\"{parsedScript.Profile.Bio}\"";
            }
            else
            {
                if (profileProText != null) profileProText.text = meta.proText;
                if (profileConText != null) profileConText.text = meta.conText;
            }

            // Unlocked Date Replay row (Date 1 / Date 2 / Date 3) for scripted characters
            bool hasScriptedDates = hasScript && parsedScript.Dates != null && parsedScript.Dates.Count > 0;
            if (replayDatesRowRoot != null)
                replayDatesRowRoot.SetActive(hasScriptedDates);

            if (hasScriptedDates && replayDateButtons != null)
            {
                for (int i = 0; i < replayDateButtons.Length; i++)
                {
                    int dateNum = i + 1;
                    bool existsInScript = dateNum <= parsedScript.Dates.Count;
                    if (replayDateButtons[i] != null)
                        replayDateButtons[i].gameObject.SetActive(existsInScript);
                    if (!existsInScript) continue;

                    bool unlocked = rec.bestHearts >= dateNum;
                    if (replayDateButtons[i] != null)
                        replayDateButtons[i].interactable = unlocked;

                    if (replayDateButtonBgs != null && i < replayDateButtonBgs.Length && replayDateButtonBgs[i] != null)
                    {
                        replayDateButtonBgs[i].color = unlocked
                            ? new Color(meta.accentColor.r, meta.accentColor.g, meta.accentColor.b, 0.24f)
                            : new Color(1f, 1f, 1f, 0.05f);
                    }

                    if (replayDateLabels != null && i < replayDateLabels.Length && replayDateLabels[i] != null)
                    {
                        replayDateLabels[i].text = unlocked
                            ? $"<color=#FF5B8E>♥</color> Date {dateNum}"
                            : $"Date {dateNum}";
                        replayDateLabels[i].color = unlocked
                            ? new Color(0.97f, 0.96f, 0.94f, 1f)
                            : new Color(0.50f, 0.56f, 0.66f, 0.72f);
                    }
                }
            }

            if (startDateButtonBg != null)
                startDateButtonBg.color = meta.accentColor;
            if (startDateButtonLabel != null)
            {
                startDateButtonLabel.text = $"Start Date  ·  {displayName}";
                float luma = meta.accentColor.r * 0.299f + meta.accentColor.g * 0.587f + meta.accentColor.b * 0.114f;
                startDateButtonLabel.color = luma > 0.58f ? new Color(0.08f, 0.10f, 0.14f, 1f) : Color.white;
            }

            RefreshProfileGalleryVisuals(meta);
        }

        private void LayoutProfileTagPills(bool threeTagMode)
        {
            if (profileTag3Bg != null)
                profileTag3Bg.gameObject.SetActive(threeTagMode);

            if (profileTag1Bg == null || profileTag2Bg == null) return;
            RectTransform rt1 = profileTag1Bg.rectTransform;
            RectTransform rt2 = profileTag2Bg.rectTransform;
            float y = rt1.anchoredPosition.y;

            if (threeTagMode && profileTag3Bg != null)
            {
                RectTransform rt3 = profileTag3Bg.rectTransform;
                rt1.anchorMin = rt1.anchorMax = new Vector2(0.5f, 1f);
                rt1.pivot = new Vector2(0.5f, 1f);
                rt1.anchoredPosition = new Vector2(-131f, y);
                rt1.sizeDelta = new Vector2(122f, 28f);

                rt2.anchorMin = rt2.anchorMax = new Vector2(0.5f, 1f);
                rt2.pivot = new Vector2(0.5f, 1f);
                rt2.anchoredPosition = new Vector2(0f, y);
                rt2.sizeDelta = new Vector2(122f, 28f);

                rt3.anchorMin = rt3.anchorMax = new Vector2(0.5f, 1f);
                rt3.pivot = new Vector2(0.5f, 1f);
                rt3.anchoredPosition = new Vector2(131f, y);
                rt3.sizeDelta = new Vector2(122f, 28f);

                ResizeTagText(profileTag1Text, 114f, 11.5f);
                ResizeTagText(profileTag2Text, 114f, 11.5f);
                ResizeTagText(profileTag3Text, 114f, 11.5f);
            }
            else
            {
                rt1.anchorMin = rt1.anchorMax = new Vector2(0f, 1f);
                rt1.pivot = new Vector2(0f, 1f);
                rt1.anchoredPosition = new Vector2(2f, y);
                rt1.sizeDelta = new Vector2(186f, 28f);

                rt2.anchorMin = rt2.anchorMax = new Vector2(1f, 1f);
                rt2.pivot = new Vector2(1f, 1f);
                rt2.anchoredPosition = new Vector2(-2f, y);
                rt2.sizeDelta = new Vector2(186f, 28f);

                ResizeTagText(profileTag1Text, 174f, 13f);
                ResizeTagText(profileTag2Text, 174f, 13f);
            }
        }

        private static void ResizeTagText(TMP_Text txt, float width, float maxSize)
        {
            if (txt == null) return;
            txt.rectTransform.sizeDelta = new Vector2(width, 24f);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 9.5f;
            txt.fontSizeMax = maxSize;
        }

        private void RefreshProfileGalleryVisuals(SmartphoneContactMeta meta)
        {
            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(meta.characterId, meta.routeId);
            bool unlockedBonusPhoto = rec.bestHearts >= 1 || rec.dateCount > 0;

            if (galleryThumbImages != null && meta.galleryPhotos != null)
            {
                for (int i = 0; i < galleryThumbImages.Length; i++)
                {
                    bool hasPhoto = i < meta.galleryPhotos.Length && meta.galleryPhotos[i] != null;
                    if (galleryThumbButtons != null && i < galleryThumbButtons.Length && galleryThumbButtons[i] != null)
                        galleryThumbButtons[i].gameObject.SetActive(hasPhoto);

                    if (hasPhoto && galleryThumbImages[i] != null)
                    {
                        galleryThumbImages[i].sprite = meta.galleryPhotos[i];
                        bool locked = i == 2 && !unlockedBonusPhoto;
                        galleryThumbImages[i].color = locked ? new Color(0.35f, 0.38f, 0.45f, 1f) : Color.white;
                    }

                    if (galleryThumbOutlines != null && i < galleryThumbOutlines.Length && galleryThumbOutlines[i] != null)
                    {
                        galleryThumbOutlines[i].color = i == _selectedPhotoIdx
                            ? meta.accentColor
                            : new Color(1f, 1f, 1f, 0.14f);
                    }
                }
            }

            if (heroPhotoImage != null && meta.galleryPhotos != null && _selectedPhotoIdx < meta.galleryPhotos.Length)
            {
                heroPhotoImage.sprite = meta.galleryPhotos[_selectedPhotoIdx];
                bool isLocked = _selectedPhotoIdx == 2 && !unlockedBonusPhoto;
                heroPhotoImage.color = isLocked ? new Color(0.28f, 0.32f, 0.40f, 1f) : Color.white;
                if (photoLockOverlay != null) photoLockOverlay.SetActive(isLocked);
                if (photoLockLabelText != null && isLocked)
                    photoLockLabelText.text = "Complete 1 Date to Unlock Snapshot";
            }

            if (heroPhotoCaptionText != null && meta.photoCaptions != null && _selectedPhotoIdx < meta.photoCaptions.Length)
            {
                heroPhotoCaptionText.text = meta.photoCaptions[_selectedPhotoIdx];
            }
        }

        private void SyncSettingsControls()
        {
            _suppressCallbacks = true;
            float fov = SaveDataManager.GetFirstPersonFov();
            if (settingsFovSlider != null) settingsFovSlider.value = fov;
            if (settingsFovValueText != null) settingsFovValueText.text = $"{Mathf.RoundToInt(fov)}°";

            float sens = SaveDataManager.GetMouseSensitivity();
            if (settingsSensSlider != null) settingsSensSlider.value = sens;
            if (settingsSensValueText != null) settingsSensValueText.text = $"{sens:0.0}×";

            bool debugOn = SaveDataManager.GetShowDebugHud();
            if (settingsDebugToggleBg != null) settingsDebugToggleBg.color = debugOn ? ToggleOnColor : ToggleOffColor;
            if (settingsDebugToggleText != null) settingsDebugToggleText.text = debugOn ? "ON" : "OFF";

            bool flashOn = SaveDataManager.GetImpactFlashesEnabled();
            if (settingsImpactFlashBg != null) settingsImpactFlashBg.color = flashOn ? ToggleOnColor : ToggleOffColor;
            if (settingsImpactFlashText != null) settingsImpactFlashText.text = flashOn ? "ON" : "OFF";

            bool rollOn = SaveDataManager.GetDynamicCameraRollEnabled();
            if (settingsCamRollBg != null) settingsCamRollBg.color = rollOn ? ToggleOnColor : ToggleOffColor;
            if (settingsCamRollText != null) settingsCamRollText.text = rollOn ? "ON" : "OFF";
            _suppressCallbacks = false;
        }

        private void UpdateNavHighlights(bool settingsActive)
        {
            if (navContactsHighlight != null) navContactsHighlight.color = settingsActive ? TabInactiveBg : TabActiveBg;
            if (navSettingsHighlight != null) navSettingsHighlight.color = settingsActive ? TabActiveBg : TabInactiveBg;
        }

        private void Update()
        {
            if (!_isOpen) return;

            if (_openAnim01 < 1f)
            {
                _openAnim01 = Mathf.MoveTowards(_openAnim01, 1f, Time.unscaledDeltaTime * 6.5f);
                float ease = 1f - Mathf.Pow(1f - _openAnim01, 3f);
                if (phoneCanvasGroup != null) phoneCanvasGroup.alpha = ease;
                if (phoneFrameRect != null)
                {
                    phoneFrameRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-36f, 0f, ease));
                    phoneFrameRect.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.0f, ease);
                }
            }
        }

        private SmartphoneContactMeta FindContactMeta(string charId)
        {
            if (contacts != null)
            {
                for (int i = 0; i < contacts.Length; i++)
                {
                    if (string.Equals(contacts[i].characterId, charId, StringComparison.OrdinalIgnoreCase))
                        return contacts[i];
                }
                if (contacts.Length > 0) return contacts[0];
            }

            return new SmartphoneContactMeta
            {
                characterId = "solana",
                displayName = "Solana",
                archetypeSubtitle = "Slide & Bounce",
                routeId = "cascading-temple-chutes",
                routeDisplayName = "Cascading Temple Chutes",
                accentColor = new Color(0.96f, 0.80f, 0.30f, 1f),
                tag1 = "Slide Specialist",
                tag2 = "Slam-Bounce",
                proText = "Glued downhill slides & huge rebound bounces",
                conText = "Heavier recovery on steep uphill climbs"
            };
        }

        private static Color GetChemistryColor(ChemistryRank rank)
        {
            return rank switch
            {
                ChemistryRank.S => new Color(0.98f, 0.80f, 0.26f, 0.96f),
                ChemistryRank.A => new Color(0.24f, 0.86f, 0.96f, 0.96f),
                ChemistryRank.B => new Color(0.64f, 0.92f, 0.34f, 0.96f),
                _ => new Color(0.46f, 0.52f, 0.62f, 0.92f)
            };
        }
    }
}
