using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using JungleMomentum.Data;
using JungleMomentum.UI;

namespace JungleMomentum.Player
{
    public enum DateSequencePhase
    {
        Inactive,
        SlowMoBlend,
        OpenerDialogue,
        WaitingForChoice,
        EndingDialogue,
        EndingCard
    }

    /// <summary>
    /// Orchestrates Solana's post-finish 1-second slow-mo DATE CLEAR! camera blend,
    /// front-3/4 Date Camera framing, live VRM 1.0 facial expressions, Visual Novel dialogue choices,
    /// ending persistence via SaveDataManager, and clean Return-to-Hub / Run-Again transitions.
    /// </summary>
    public class DateSceneController : MonoBehaviour
    {
        private const string HubSceneName = "JungleHub";
        private const float SlowMoDurationSec = 1.0f;
        private const float SlowMoTimeScale = 0.22f;

        [Header("References")]
        [SerializeField] private JunglePlayerController player;
        [SerializeField] private VrmCharacterRig vrmRig;
        [SerializeField] private RouteRunManager runManager;
        [SerializeField] private CinemachineBrain cinemachineBrain;
        [SerializeField] private CinemachineCamera dateCamera;
        [SerializeField] private Transform dateCameraAnchor;
        [SerializeField] private DateSceneHud dateHud;
        [SerializeField] private GameObject[] gameplayHudElements;

        private DateSequencePhase _phase = DateSequencePhase.Inactive;
        private float _slowMoElapsedUnscaled;
        private float _savedDefaultBlendTime = 0.12f;

        private ChemistryRank _runRank = ChemistryRank.C;
        private int _runTimeMs;
        private int _runStyleScore;
        private bool _runIsNewRecord;
        private string _characterId = "solana";
        private string _routeId = "cascading-temple-chutes";

        private DateDialogueBeat[] _activeBeats = Array.Empty<DateDialogueBeat>();
        private int _beatIndex;
        private DateChoiceOption[] _choices = Array.Empty<DateChoiceOption>();
        private DateEndingDefinition _selectedEnding;

        public DateSequencePhase Phase => _phase;
        public ChemistryRank CurrentRunRank => _runRank;
        public DateEndingDefinition SelectedEnding => _selectedEnding;

        public void Configure(
            JunglePlayerController controller,
            VrmCharacterRig rig,
            RouteRunManager manager,
            CinemachineBrain brain,
            CinemachineCamera cam,
            Transform camAnchor,
            DateSceneHud hud,
            GameObject[] hudToHide)
        {
            player = controller;
            vrmRig = rig;
            runManager = manager;
            cinemachineBrain = brain;
            dateCamera = cam;
            dateCameraAnchor = camAnchor;
            dateHud = hud;
            gameplayHudElements = hudToHide;
        }

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<JunglePlayerController>();
            if (vrmRig == null) vrmRig = FindAnyObjectByType<VrmCharacterRig>();
            if (runManager == null) runManager = FindAnyObjectByType<RouteRunManager>();
            if (cinemachineBrain == null) cinemachineBrain = FindAnyObjectByType<CinemachineBrain>();
            if (dateHud == null) dateHud = FindAnyObjectByType<DateSceneHud>();

            if (cinemachineBrain != null)
                _savedDefaultBlendTime = cinemachineBrain.DefaultBlend.Time;

            if (dateCamera != null)
                dateCamera.Priority = 5;

            if (dateHud != null)
            {
                dateHud.BindController(this);
                dateHud.HideAll();
            }
        }

        private void OnEnable()
        {
            if (runManager != null)
                runManager.RunCompleted += OnRunCompleted;
        }

        private void OnDisable()
        {
            if (runManager != null)
                runManager.RunCompleted -= OnRunCompleted;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        private void OnRunCompleted(RouteRunManager manager)
        {
            if (_phase != DateSequencePhase.Inactive) return;

            _characterId = manager.Route != null && !string.IsNullOrEmpty(manager.Route.characterId)
                ? manager.Route.characterId
                : "solana";
            _routeId = manager.Route != null && !string.IsNullOrEmpty(manager.Route.routeId)
                ? manager.Route.routeId
                : "cascading-temple-chutes";

            BeginDateSequence(manager.CurrentRank, manager.ElapsedMs, manager.StyleScore, manager.IsNewRecord);
        }

        private VrmCharacterRig ActiveRig => (player != null && player.ActiveVrmRig != null) ? player.ActiveVrmRig : vrmRig;

        public void BeginDateSequence(ChemistryRank rank, int elapsedMs, int styleScore, bool isNewRecord)
        {
            _runRank = rank;
            _runTimeMs = elapsedMs;
            _runStyleScore = styleScore;
            _runIsNewRecord = isNewRecord;
            _phase = DateSequencePhase.SlowMoBlend;
            _slowMoElapsedUnscaled = 0f;

            GameplayAudioEvents.RaiseDateSceneStarted(_characterId, _runRank);

            if (player != null)
            {
                if (player.IsFirstPerson)
                    player.ToggleCameraMode();
                player.SetControlLocked(true, unlockCursor: false);
            }

            VrmCharacterRig rig = ActiveRig;
            if (rig != null)
            {
                rig.SetDateScenePose(true);
                rig.SetExpression(GetInitialReactionMood(_characterId, rank), GetInitialReactionWeight(_characterId, rank));
            }

            PositionDateCameraAnchor();

            if (cinemachineBrain != null)
            {
                _savedDefaultBlendTime = cinemachineBrain.DefaultBlend.Time;
                cinemachineBrain.IgnoreTimeScale = true;
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.90f);
            }

            if (dateCamera != null)
                dateCamera.Priority = 35;

            Time.timeScale = SlowMoTimeScale;

            SetGameplayHudVisible(false);
            if (dateHud != null)
                dateHud.ShowDateClearBanner(_runRank, _runTimeMs, _runStyleScore, _runIsNewRecord, _characterId);
        }

        private void Update()
        {
            if (_phase == DateSequencePhase.Inactive) return;

            PositionDateCameraAnchor();

            if (_phase == DateSequencePhase.SlowMoBlend)
            {
                _slowMoElapsedUnscaled += Time.unscaledDeltaTime;
                if (_slowMoElapsedUnscaled >= SlowMoDurationSec)
                {
                    EnterOpenerDialogue();
                }
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_phase == DateSequencePhase.OpenerDialogue || _phase == DateSequencePhase.EndingDialogue)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
                    AdvanceDialogue();
            }
            else if (_phase == DateSequencePhase.WaitingForChoice)
            {
                if (kb.digit1Key.wasPressedThisFrame) SelectChoice(0);
                else if (kb.digit2Key.wasPressedThisFrame) SelectChoice(1);
                else if (kb.digit3Key.wasPressedThisFrame) SelectChoice(2);
            }
            else if (_phase == DateSequencePhase.EndingCard)
            {
                if (kb.rKey.wasPressedThisFrame) RestartRoute();
                else if (kb.hKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) ReturnToHub();
            }
        }

        private void EnterOpenerDialogue()
        {
            Time.timeScale = 1f;
            if (player != null)
                player.SetControlLocked(true, unlockCursor: true);

            _phase = DateSequencePhase.OpenerDialogue;
            _activeBeats = DateDialogueData.GetRankOpener(_characterId, _runRank, _runTimeMs, _runStyleScore);
            _choices = DateDialogueData.GetChoices(_characterId);
            _beatIndex = 0;

            PresentCurrentBeat();
        }

        public void AdvanceDialogue()
        {
            if (_phase != DateSequencePhase.OpenerDialogue && _phase != DateSequencePhase.EndingDialogue)
                return;

            _beatIndex++;
            if (_beatIndex < _activeBeats.Length)
            {
                PresentCurrentBeat();
                return;
            }

            if (_phase == DateSequencePhase.OpenerDialogue)
            {
                _phase = DateSequencePhase.WaitingForChoice;
                if (dateHud != null)
                    dateHud.ShowChoices(_choices);
            }
            else if (_phase == DateSequencePhase.EndingDialogue)
            {
                _phase = DateSequencePhase.EndingCard;
                if (dateHud != null)
                    dateHud.ShowEndingCard(_selectedEnding, _runRank, _runTimeMs, _runStyleScore, _runIsNewRecord);
            }
        }

        public void SelectChoice(int choiceIndex)
        {
            if (_phase != DateSequencePhase.WaitingForChoice) return;
            if (_choices == null || choiceIndex < 0 || choiceIndex >= _choices.Length) return;

            DateChoiceOption chosen = _choices[choiceIndex];
            _selectedEnding = DateDialogueData.EvaluateEnding(_characterId, _runRank, chosen.Quality);

            SaveDataManager.RecordDateEnding(
                _characterId,
                _routeId,
                _runRank,
                _selectedEnding.EndingId,
                _selectedEnding.Title,
                _selectedEnding.Hearts);

            GameplayAudioEvents.RaiseDateChoiceSelected(_characterId, choiceIndex, _selectedEnding.EndingId, _selectedEnding.Hearts);
            GameplayAudioEvents.RaiseDateEndingReached(_characterId, _selectedEnding.EndingId, _selectedEnding.Hearts);

            _phase = DateSequencePhase.EndingDialogue;
            _activeBeats = _selectedEnding.Beats;
            _beatIndex = 0;
            PresentCurrentBeat();
        }

        public void ReturnToHub()
        {
            string currentScene = SceneManager.GetActiveScene().name;
            GameplayAudioEvents.RaiseHubTransitionRequested(currentScene, HubSceneName);
            CleanupDateState(restoreGameplayHud: false);

            if (Application.CanStreamedLevelBeLoaded(HubSceneName))
            {
                SceneManager.LoadScene(HubSceneName);
            }
            else
            {
                Debug.LogWarning($"[DateSceneController] Scene '{HubSceneName}' is not in Build Settings.");
                RestartRoute();
            }
        }

        public void RestartRoute()
        {
            CleanupDateState(restoreGameplayHud: true);
            if (runManager != null)
                runManager.ResetRun(resetPlayerPosition: true);
            else if (player != null)
                player.ResetToSpawn();
        }

        private void CleanupDateState(bool restoreGameplayHud)
        {
            Time.timeScale = 1f;
            _phase = DateSequencePhase.Inactive;

            if (dateCamera != null)
                dateCamera.Priority = 5;

            if (cinemachineBrain != null)
            {
                cinemachineBrain.IgnoreTimeScale = false;
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _savedDefaultBlendTime);
            }

            VrmCharacterRig rig = ActiveRig;
            if (rig != null)
            {
                rig.SetDateScenePose(false);
                rig.SetExpression(VrmExpressionMood.Neutral, 0f);
            }

            if (dateHud != null)
                dateHud.HideAll();

            if (restoreGameplayHud)
                SetGameplayHudVisible(true);

            if (player != null)
                player.SetControlLocked(false, unlockCursor: false);
        }

        private void PresentCurrentBeat()
        {
            if (_activeBeats == null || _beatIndex < 0 || _beatIndex >= _activeBeats.Length) return;
            DateDialogueBeat beat = _activeBeats[_beatIndex];

            VrmCharacterRig rig = ActiveRig;
            if (rig != null)
                rig.SetExpression(beat.Mood, beat.ExpressionWeight);

            if (dateHud != null)
                dateHud.ShowDialogueBeat(beat, _runRank, _runTimeMs, _runStyleScore);
        }

        private void PositionDateCameraAnchor()
        {
            if (dateCameraAnchor == null || player == null) return;

            VrmCharacterRig rig = ActiveRig;
            Transform facingRef = rig != null && rig.YawRoot != null ? rig.YawRoot : player.transform;
            Vector3 fwd = facingRef.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            Vector3 headPos = rig != null && rig.HeadBone != null
                ? rig.HeadBone.position
                : player.transform.position + Vector3.up * 1.48f;

            // Front-3/4 portrait framing placing character cleanly on the left-third while choices/ending card sit on the right
            Vector3 camPos = headPos + fwd * 1.62f + right * 0.44f + Vector3.up * 0.02f;
            Vector3 lookTarget = headPos - Vector3.up * 0.12f - right * 0.34f;

            dateCameraAnchor.position = camPos;
            dateCameraAnchor.rotation = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
        }

        private void SetGameplayHudVisible(bool visible)
        {
            if (gameplayHudElements == null) return;
            for (int i = 0; i < gameplayHudElements.Length; i++)
            {
                if (gameplayHudElements[i] != null)
                    gameplayHudElements[i].SetActive(visible);
            }
        }

        private static VrmExpressionMood GetInitialReactionMood(string characterId, ChemistryRank rank)
        {
            string id = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            if (id == "vexa")
            {
                return rank switch
                {
                    ChemistryRank.S => VrmExpressionMood.Surprised,
                    ChemistryRank.A => VrmExpressionMood.Happy,
                    _ => VrmExpressionMood.Annoyed
                };
            }
            if (id == "lumi")
            {
                return rank == ChemistryRank.C ? VrmExpressionMood.Surprised : VrmExpressionMood.Happy;
            }
            if (id == "kora")
            {
                return rank == ChemistryRank.S ? VrmExpressionMood.Happy : VrmExpressionMood.Neutral;
            }
            return rank switch
            {
                ChemistryRank.S => VrmExpressionMood.Happy,
                ChemistryRank.A => VrmExpressionMood.Happy,
                ChemistryRank.C => VrmExpressionMood.Surprised,
                _ => VrmExpressionMood.Neutral
            };
        }

        private static float GetInitialReactionWeight(string characterId, ChemistryRank rank)
        {
            string id = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            if (id == "kora") return 0.35f;
            if (id == "vexa" || id == "lumi") return rank == ChemistryRank.S ? 0.68f : 0.55f;
            return rank == ChemistryRank.S ? 0.50f : 0.45f;
        }
    }
}
