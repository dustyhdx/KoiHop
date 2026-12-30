using TMPro;
using UnityEngine;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;

namespace JungleMomentum.UI
{
    /// <summary>
    /// uGUI + TextMeshPro skewed HUD displaying live horizontal speed, peak speed,
    /// movement state, sprint pace bar, Dual-Mass spring load bars, active character profile,
    /// camera mode, near-pole slingshot prompt, technique callouts, and pause state.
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

        [Header("Character Card")]
        [SerializeField] private TMP_Text characterNameText;
        [SerializeField] private TMP_Text characterStatsText;
        [SerializeField] private TMP_Text cameraModeText;
        [SerializeField] private UnityEngine.UI.Image characterAccentStripe;

        [Header("Center & Prompts")]
        [SerializeField] private TMP_Text polePromptText;
        [SerializeField] private TMP_Text techniqueBannerText;
        [SerializeField] private GameObject pauseOverlay;

        private static readonly Color GroundColor = new Color(0.16f, 0.19f, 0.24f, 0.95f);
        private static readonly Color SprintColor = new Color(0.96f, 0.16f, 0.50f, 0.95f);
        private static readonly Color AirColor = new Color(0.14f, 0.42f, 0.78f, 0.95f);
        private static readonly Color SlideColor = new Color(0.95f, 0.62f, 0.05f, 0.95f);
        private static readonly Color WallRunColor = new Color(0.0f, 0.72f, 0.85f, 0.95f);
        private static readonly Color SlingshotColor = new Color(0.75f, 0.98f, 0.05f, 0.95f);

        private void Awake()
        {
            if (player == null)
                player = FindAnyObjectByType<JunglePlayerController>();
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

        private void LateUpdate()
        {
            if (player == null) return;

            PlayerPhysicsState s = player.State;
            DualMassSystem dm = player.DualMass;
            CharacterPhysicsProfile profile = player.ActiveProfile;
            Color accent = profile != null ? profile.accentColor : new Color(1f, 0.82f, 0f, 1f);

            float speed = KinetaPhysics.HorizontalSpeed(s.Velocity);
            if (speedValueText != null)
                speedValueText.text = $"{speed:00.0}";

            if (peakSpeedText != null)
                peakSpeedText.text = $"PEAK {s.PeakSpeed:00.0} m/s";

            MovementStateKind kind = s.GetMovementStateKind();
            if (stateBadgeText != null)
                stateBadgeText.text = kind.ToString().ToUpperInvariant();

            if (stateBadgeBg != null)
                stateBadgeBg.color = GetStateColor(kind);

            if (sprintFillBar != null)
            {
                float sprintTop = KinetaPhysics.BaseWalkSpeed * KinetaPhysics.SprintSpeedMultiplier;
                float paceRatio = Mathf.Clamp01(speed / sprintTop);
                sprintFillBar.fillAmount = paceRatio;
                sprintFillBar.color = s.IsSprinting || speed > KinetaPhysics.BaseWalkSpeed * 1.05f
                    ? accent
                    : new Color(0.45f, 0.52f, 0.62f, 0.85f);
            }

            if (upperSpringBar != null && dm != null)
                upperSpringBar.fillAmount = Mathf.Clamp01(dm.UpperBody.Offset.magnitude);

            if (lowerSpringBar != null && dm != null)
                lowerSpringBar.fillAmount = Mathf.Clamp01(dm.LowerBody.Offset.magnitude);

            if (speedAccentStripe != null)
                speedAccentStripe.color = accent;

            if (characterAccentStripe != null)
                characterAccentStripe.color = accent;

            if (profile != null)
            {
                if (characterNameText != null)
                    characterNameText.text = $"{profile.displayName.ToUpperInvariant()}  <size=68%><color=#CBD5E1>{profile.archetypeTitle.ToUpperInvariant()}</color></size>";

                if (characterStatsText != null)
                    characterStatsText.text = $"{profile.GetDistributionLabel().ToUpperInvariant()}  |  TORSO {profile.upperTorsoMass:0.0}  GLUTE {profile.glutealMass:0.0}  K {profile.stiffness:0}  D {profile.dampingRatio:0.00}";
            }

            if (cameraModeText != null)
                cameraModeText.text = player.IsFirstPerson ? "CAM: 1ST PERSON [V]  |  [1-4] CAST" : "CAM: 3RD PERSON [V]  |  [1-4] CAST";

            if (polePromptText != null)
            {
                bool nearPole = !string.IsNullOrEmpty(s.NearPoleId);
                polePromptText.gameObject.SetActive(nearPole);
                if (nearPole)
                    polePromptText.color = accent;
            }

            if (techniqueBannerText != null)
            {
                string banner = player.LastTechniqueBanner;
                bool active = !string.IsNullOrEmpty(banner);
                techniqueBannerText.gameObject.SetActive(active);
                if (active)
                {
                    techniqueBannerText.text = banner;
                    Color c = accent;
                    c.a = player.TechniqueBannerAlpha;
                    techniqueBannerText.color = c;
                }
            }

            bool showPause = player.IsPaused && !player.IsControlLocked;
            if (pauseOverlay != null && pauseOverlay.activeSelf != showPause)
                pauseOverlay.SetActive(showPause);
        }

        private static Color GetStateColor(MovementStateKind kind)
        {
            return kind switch
            {
                MovementStateKind.Sprint => SprintColor,
                MovementStateKind.Air => AirColor,
                MovementStateKind.Slide => SlideColor,
                MovementStateKind.WallRun => WallRunColor,
                MovementStateKind.Slingshot => SlingshotColor,
                _ => GroundColor
            };
        }
    }
}
