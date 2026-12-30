using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// Clean, minimal, human-crafted gameplay HUD:
    /// - Compact speed readout (smooth momentum bar + crisp speed numeral + subtle state pill)
    /// - Minimal top-left character & corner ESC/TAB hint pill
    /// - Build-friendly Pause overlay with cleanly integrated First-Person FOV & Sensitivity sliders
    /// - Optional F3 developer telemetry overlay (hidden by default — zero raw K/D floats during normal play)
    /// </summary>
    public class SpeedometerHud : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private JunglePlayerController player;

        [Header("Speedometer & State")]
        [SerializeField] private TMP_Text speedValueText;
        [SerializeField] private TMP_Text peakSpeedText;
        [SerializeField] private TMP_Text stateBadgeText;
        [SerializeField] private UnityEngine.UI.Image stateBadgeBg;
        [SerializeField] private UnityEngine.UI.Image sprintFillBar;
        [SerializeField] private UnityEngine.UI.Image upperSpringBar;
        [SerializeField] private UnityEngine.UI.Image lowerSpringBar;
        [SerializeField] private UnityEngine.UI.Image speedAccentStripe;

        [Header("Minimal Corner Identity")]
        [SerializeField] private TMP_Text characterNameText;
        [SerializeField] private UnityEngine.UI.Image characterAccentStripe;

        [Header("Optional F3 Developer Telemetry")]
        [SerializeField] private GameObject debugTelemetryRoot;
        [SerializeField] private TMP_Text characterStatsText;
        [SerializeField] private TMP_Text cameraModeText;

        [Header("Center & Prompts")]
        [SerializeField] private TMP_Text polePromptText;
        [SerializeField] private TMP_Text techniqueBannerText;

        [Header("Pause Overlay & Integrated Settings")]
        [SerializeField] private GameObject pauseOverlay;
        [SerializeField] private UnityEngine.UI.Slider pauseFovSlider;
        [SerializeField] private TMP_Text pauseFovValueText;
        [SerializeField] private UnityEngine.UI.Slider pauseSensSlider;
        [SerializeField] private TMP_Text pauseSensValueText;
        [SerializeField] private UnityEngine.UI.Button pauseResumeButton;
        [SerializeField] private UnityEngine.UI.Button pauseHubButton;

        private bool _showDebugTelemetry;
        private bool _suppressSliderCallbacks;
        private float _displayedSpeed;

        private static readonly Color WarmIvory = new Color(0.95f, 0.93f, 0.88f, 0.92f);
        private static readonly Color StateSlideColor = new Color(0.92f, 0.68f, 0.24f, 0.92f);
        private static readonly Color StateWallColor = new Color(0.24f, 0.82f, 0.90f, 0.92f);
        private static readonly Color StateAirColor = new Color(0.42f, 0.70f, 0.98f, 0.88f);
        private static readonly Color StateSlingshotColor = new Color(0.76f, 0.94f, 0.28f, 0.95f);

        private void Awake()
        {
            if (player == null)
                player = FindAnyObjectByType<JunglePlayerController>();

            _showDebugTelemetry = SaveDataManager.GetShowDebugHud();
            SaveDataManager.SettingsChanged += SyncFromSavedSettings;

            BindPauseInteractiveControls();
            SyncFromSavedSettings();
            ApplyDebugVisibility();
        }

        private void OnDestroy()
        {
            SaveDataManager.SettingsChanged -= SyncFromSavedSettings;
        }

        public void BindElements(
            JunglePlayerController controller,
            TMP_Text speedTxt,
            TMP_Text peakTxt,
            TMP_Text stateTxt,
            UnityEngine.UI.Image stateBg,
            UnityEngine.UI.Image sprintBar,
            UnityEngine.UI.Image upperBar,
            UnityEngine.UI.Image lowerBar,
            UnityEngine.UI.Image speedStripe,
            TMP_Text charNameTxt,
            TMP_Text charStatsTxt,
            TMP_Text camModeTxt,
            UnityEngine.UI.Image charStripe,
            TMP_Text poleTxt,
            TMP_Text techTxt,
            GameObject pauseObj)
        {
            player = controller;
            speedValueText = speedTxt;
            peakSpeedText = peakTxt;
            stateBadgeText = stateTxt;
            stateBadgeBg = stateBg;
            sprintFillBar = sprintBar;
            upperSpringBar = upperBar;
            lowerSpringBar = lowerBar;
            speedAccentStripe = speedStripe;
            characterNameText = charNameTxt;
            characterStatsText = charStatsTxt;
            cameraModeText = camModeTxt;
            characterAccentStripe = charStripe;
            polePromptText = poleTxt;
            techniqueBannerText = techTxt;
            pauseOverlay = pauseObj;
        }

        public void BindMinimalExtras(
            GameObject debugRoot,
            UnityEngine.UI.Slider fovSlider,
            TMP_Text fovValText,
            UnityEngine.UI.Slider sensSlider,
            TMP_Text sensValText,
            UnityEngine.UI.Button resumeBtn,
            UnityEngine.UI.Button hubBtn)
        {
            debugTelemetryRoot = debugRoot;
            pauseFovSlider = fovSlider;
            pauseFovValueText = fovValText;
            pauseSensSlider = sensSlider;
            pauseSensValueText = sensValText;
            pauseResumeButton = resumeBtn;
            pauseHubButton = hubBtn;
        }

        private void BindPauseInteractiveControls()
        {
            if (pauseFovSlider != null)
            {
                pauseFovSlider.minValue = SaveDataManager.MinFirstPersonFov;
                pauseFovSlider.maxValue = SaveDataManager.MaxFirstPersonFov;
                pauseFovSlider.wholeNumbers = true;
                pauseFovSlider.onValueChanged.RemoveAllListeners();
                pauseFovSlider.onValueChanged.AddListener(OnPauseFovChanged);
            }

            if (pauseSensSlider != null)
            {
                pauseSensSlider.minValue = SaveDataManager.MinMouseSensitivity;
                pauseSensSlider.maxValue = SaveDataManager.MaxMouseSensitivity;
                pauseSensSlider.wholeNumbers = false;
                pauseSensSlider.onValueChanged.RemoveAllListeners();
                pauseSensSlider.onValueChanged.AddListener(OnPauseSensChanged);
            }

            if (pauseResumeButton != null)
            {
                pauseResumeButton.onClick.RemoveAllListeners();
                pauseResumeButton.onClick.AddListener(() => player?.SetPaused(false));
            }

            if (pauseHubButton != null)
            {
                pauseHubButton.onClick.RemoveAllListeners();
                pauseHubButton.onClick.AddListener(() =>
                {
                    if (player != null) player.SetPaused(false);
                    string cur = SceneManager.GetActiveScene().name;
                    if (!string.Equals(cur, "JungleHub", System.StringComparison.OrdinalIgnoreCase) &&
                        Application.CanStreamedLevelBeLoaded("JungleHub"))
                    {
                        GameplayAudioEvents.RaiseHubTransitionRequested(cur, "JungleHub");
                        SceneManager.LoadScene("JungleHub");
                    }
                });
            }
        }

        private void OnPauseFovChanged(float val)
        {
            if (_suppressSliderCallbacks) return;
            if (player != null)
                player.SetFirstPersonFov(val);
            else
                SaveDataManager.SetFirstPersonFov(val);

            if (pauseFovValueText != null)
                pauseFovValueText.text = $"{Mathf.RoundToInt(val)}°";
        }

        private void OnPauseSensChanged(float val)
        {
            if (_suppressSliderCallbacks) return;
            if (player != null)
                player.SetMouseSensitivity(val);
            else
                SaveDataManager.SetMouseSensitivity(val);

            if (pauseSensValueText != null)
                pauseSensValueText.text = $"{val:0.0}×";
        }

        private void SyncFromSavedSettings()
        {
            _showDebugTelemetry = SaveDataManager.GetShowDebugHud();
            ApplyDebugVisibility();

            _suppressSliderCallbacks = true;
            float fov = SaveDataManager.GetFirstPersonFov();
            if (pauseFovSlider != null) pauseFovSlider.value = fov;
            if (pauseFovValueText != null) pauseFovValueText.text = $"{Mathf.RoundToInt(fov)}°";

            float sens = SaveDataManager.GetMouseSensitivity();
            if (pauseSensSlider != null) pauseSensSlider.value = sens;
            if (pauseSensValueText != null) pauseSensValueText.text = $"{sens:0.0}×";
            _suppressSliderCallbacks = false;
        }

        private void ApplyDebugVisibility()
        {
            if (debugTelemetryRoot != null && debugTelemetryRoot.activeSelf != _showDebugTelemetry)
                debugTelemetryRoot.SetActive(_showDebugTelemetry);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame)
            {
                _showDebugTelemetry = !_showDebugTelemetry;
                SaveDataManager.SetShowDebugHud(_showDebugTelemetry);
                ApplyDebugVisibility();
            }
        }

        private void LateUpdate()
        {
            if (player == null) return;

            PlayerPhysicsState s = player.State;
            DualMassSystem dm = player.DualMass;
            CharacterPhysicsProfile profile = player.ActiveProfile;
            Color accent = profile != null ? profile.accentColor : new Color(0.95f, 0.78f, 0.30f, 1f);

            // Smooth subtle speed numeral & momentum bar
            float rawSpeed = KinetaPhysics.HorizontalSpeed(s.Velocity);
            _displayedSpeed = Mathf.Lerp(_displayedSpeed, rawSpeed, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (rawSpeed < 0.05f && _displayedSpeed < 0.05f) _displayedSpeed = 0f;

            if (speedValueText != null)
                speedValueText.text = $"{_displayedSpeed:0.0}";

            if (sprintFillBar != null)
            {
                float paceRatio = Mathf.Clamp01(rawSpeed / 30.0f);
                sprintFillBar.fillAmount = paceRatio;
                float boostMix = Mathf.InverseLerp(8.5f, 22.0f, rawSpeed);
                sprintFillBar.color = Color.Lerp(WarmIvory, accent, boostMix);
            }

            if (speedAccentStripe != null)
                speedAccentStripe.color = accent;

            if (characterAccentStripe != null)
                characterAccentStripe.color = accent;

            // Minimal state chip: only pops cleanly during expressive states (Slide / WallRun / Slingshot / Air)
            MovementStateKind kind = s.GetMovementStateKind();
            bool showStatePill = kind == MovementStateKind.Slide ||
                                 kind == MovementStateKind.WallRun ||
                                 kind == MovementStateKind.Slingshot ||
                                 (kind == MovementStateKind.Air && rawSpeed > 5.0f);
            if (stateBadgeBg != null && stateBadgeBg.gameObject.activeSelf != showStatePill)
                stateBadgeBg.gameObject.SetActive(showStatePill);

            if (showStatePill)
            {
                if (stateBadgeText != null)
                {
                    stateBadgeText.text = kind switch
                    {
                        MovementStateKind.WallRun => "WALL-RUN",
                        MovementStateKind.Slingshot => "SLINGSHOT",
                        MovementStateKind.Slide => "SLIDE",
                        _ => "AIR"
                    };
                }
                if (stateBadgeBg != null)
                    stateBadgeBg.color = GetSubtleStateColor(kind);
            }

            if (profile != null && characterNameText != null)
            {
                characterNameText.text = profile.displayName;
            }

            // Optional F3 developer telemetry (strictly hidden unless toggled!)
            if (_showDebugTelemetry)
            {
                if (peakSpeedText != null)
                    peakSpeedText.text = $"PEAK {s.PeakSpeed:00.0} m/s  |  VEL {rawSpeed:00.0}";

                if (upperSpringBar != null && dm != null)
                    upperSpringBar.fillAmount = Mathf.Clamp01(dm.UpperBody.Offset.magnitude);

                if (lowerSpringBar != null && dm != null)
                    lowerSpringBar.fillAmount = Mathf.Clamp01(dm.LowerBody.Offset.magnitude);

                if (profile != null && characterStatsText != null)
                    characterStatsText.text = $"{profile.GetDistributionLabel().ToUpperInvariant()}  |  TORSO {profile.upperTorsoMass:0.0}  GLUTE {profile.glutealMass:0.0}  K {profile.stiffness:0}  D {profile.dampingRatio:0.00}";

                if (cameraModeText != null)
                    cameraModeText.text = player.IsFirstPerson ? "CAM: 1ST PERSON [V]  |  [1-4] CAST" : "CAM: 3RD PERSON [V]  |  [1-4] CAST";
            }

            if (polePromptText != null)
            {
                bool nearPole = !string.IsNullOrEmpty(s.NearPoleId);
                GameObject poleObj = polePromptText.transform.parent != null && polePromptText.transform.parent.name == "PolePrompt"
                    ? polePromptText.transform.parent.gameObject
                    : polePromptText.gameObject;
                if (poleObj.activeSelf != nearPole)
                    poleObj.SetActive(nearPole);
            }

            if (techniqueBannerText != null)
            {
                string banner = player.LastTechniqueBanner;
                bool active = !string.IsNullOrEmpty(banner);
                if (techniqueBannerText.gameObject.activeSelf != active)
                    techniqueBannerText.gameObject.SetActive(active);
                if (active)
                {
                    techniqueBannerText.text = banner;
                    Color c = Color.Lerp(WarmIvory, accent, 0.55f);
                    c.a = player.TechniqueBannerAlpha;
                    techniqueBannerText.color = c;
                }
            }

            bool showPause = player.IsPaused && !player.IsControlLocked;
            if (pauseOverlay != null && pauseOverlay.activeSelf != showPause)
            {
                pauseOverlay.SetActive(showPause);
                if (showPause)
                    SyncFromSavedSettings();
            }
        }

        private static Color GetSubtleStateColor(MovementStateKind kind)
        {
            return kind switch
            {
                MovementStateKind.Slide => StateSlideColor,
                MovementStateKind.WallRun => StateWallColor,
                MovementStateKind.Slingshot => StateSlingshotColor,
                _ => StateAirColor
            };
        }
    }
}
