using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Cinemachine;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.UI;

namespace JungleMomentum.Player
{
    public enum DateSequencePhase
    {
        Inactive,
        WipeoutFreeze,
        OpenerDialogue,
        WaitingForChoice,
        EndingDialogue,
        EndingCard
    }

    /// <summary>
    /// Orchestrates the ZZZ-style "Wipeout" route finisher freeze frame (custom 3-layer URP render ordering:
    /// desaturated/halftone background -> bold slanted graphic Route Clear & Character Title -> crisp foreground
    /// Poiyomi character) transitioning into lively multi-layered Date Scenes with expressive camera cuts
    /// ("facial appreciation" close-ups alongside medium framing, smooth blinks & head-tilt gestures).
    /// Zero AudioSources (100% FMOD-ready C# events).
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class DateSceneController : MonoBehaviour
    {
        private const string HubSceneName = "JungleHub";
        private const float WipeoutDurationSec = 1.85f;
        public const int WipeoutForegroundLayer = 8;
        public const int WipeoutGraphicLayer = 9;

        private enum DateCameraShotKind
        {
            MediumPortrait,
            FaceCloseUp,
            LowHeroAngle,
            ChoiceWide
        }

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
        private float _wipeoutElapsedUnscaled;
        private float _savedDefaultBlendTime = 0.12f;
        private float _savedDateCamFov = 42f;

        private ChemistryRank _runRank = ChemistryRank.C;
        private int _runTimeMs;
        private int _runStyleScore;
        private bool _runIsNewRecord;
        private string _characterId = "solana";
        private string _routeId = "cascading-temple-chutes";
        private bool _stagedDifferentHeroineForDate;

        private DateDialogueBeat[] _activeBeats = Array.Empty<DateDialogueBeat>();
        private int _beatIndex;
        private DateChoiceOption[] _choices = Array.Empty<DateChoiceOption>();
        private DateEndingDefinition _selectedEnding;

        // Scripted plain-text Date playback state (Resources/Dialogue/{id}_dating_script.txt)
        private bool _isScriptedDateMode;
        private bool _isReplaySession;
        private DateScriptChapter _activeScriptChapter;
        private int _scriptNodeIndex = -1;
        private DateScriptNode _currentScriptChoiceNode;

        // Expressive Date Scene camera cut state
        private DateCameraShotKind _activeShot = DateCameraShotKind.MediumPortrait;
        private float _shotElapsed;
        private Vector3 _smoothedAnchorPos;
        private Quaternion _smoothedAnchorRot = Quaternion.identity;
        private float _smoothedDateFov = 42f;
        private bool _dateAnchorInitialized;

        // Wipeout 3-layer URP overlay stack state
        private Camera _mainCam;
        private int _savedMainCullingMask;
        private bool _wipeoutStackActive;
        private Camera _wipeoutGraphicCam;
        private Camera _wipeoutCharCam;
        private Canvas _wipeoutGraphicCanvas;
        private RectTransform _wipeoutSlashContainer;
        private TMP_Text _wipeoutBigTitle;
        private TMP_Text _wipeoutCharName;
        private TMP_Text _wipeoutRankBadge;
        private TMP_Text _wipeoutStatsLine;
        private UnityEngine.UI.Image _wipeoutAccentBand;
        private UnityEngine.UI.Image _wipeoutHalftoneStrip;
        private readonly List<(GameObject go, int layer)> _savedCharLayers = new List<(GameObject, int)>();

        public DateSequencePhase Phase => _phase;
        public ChemistryRank CurrentRunRank => _runRank;
        public DateEndingDefinition SelectedEnding => _selectedEnding;
        public bool IsScriptedDateMode => _isScriptedDateMode;
        public bool IsReplaySession => _isReplaySession;
        public DateScriptChapter ActiveScriptChapter => _activeScriptChapter;
        public int CurrentScriptNodeIndex => _scriptNodeIndex;
        public DateScriptNode CurrentScriptNode =>
            _isScriptedDateMode && _activeScriptChapter != null &&
            _scriptNodeIndex >= 0 && _scriptNodeIndex < _activeScriptChapter.Nodes.Count
                ? _activeScriptChapter.Nodes[_scriptNodeIndex]
                : null;
        public string ActiveCameraShotName => _activeShot.ToString();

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
            EnsureDateCameraBinding();

            if (cinemachineBrain != null)
                _savedDefaultBlendTime = cinemachineBrain.DefaultBlend.Time;

            if (dateCamera != null)
            {
                dateCamera.Priority = 5;
                _savedDateCamFov = dateCamera.Lens.FieldOfView;
            }

            if (dateHud != null)
            {
                dateHud.BindController(this);
                dateHud.HideAll();
            }

            ZzzWipeoutRenderState.Reset();
        }

        private void Start()
        {
            if (runManager != null && runManager.Route != null)
            {
                if (!string.IsNullOrEmpty(runManager.Route.characterId))
                    _characterId = runManager.Route.characterId;
                if (!string.IsNullOrEmpty(runManager.Route.routeId))
                    _routeId = runManager.Route.routeId;
            }

            if (DateDialogueData.TryConsumeHubDateReplay(_characterId, out int replayDateNum))
            {
                BeginScriptedDateDirectly(replayDateNum, isReplay: true);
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
            DateAudioEvents.RaiseVoiceCueStopped(_characterId);
            TeardownWipeoutRenderStack();
            ZzzWipeoutRenderState.Reset();
        }

        private void OnDestroy()
        {
            DateAudioEvents.RaiseVoiceCueStopped(_characterId);
            Time.timeScale = 1f;
            TeardownWipeoutRenderStack();
            ZzzWipeoutRenderState.Reset();
            if (_wipeoutGraphicCanvas != null) Destroy(_wipeoutGraphicCanvas.gameObject);
            if (_wipeoutGraphicCam != null) Destroy(_wipeoutGraphicCam.gameObject);
            if (_wipeoutCharCam != null) Destroy(_wipeoutCharCam.gameObject);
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
            _phase = DateSequencePhase.WipeoutFreeze;
            _wipeoutElapsedUnscaled = 0f;
            _dateAnchorInitialized = false;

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
                rig.SetExpression(GetInitialReactionMood(_characterId, rank), GetInitialReactionWeight(_characterId, rank));
                rig.SetWipeoutPoseFrozen(true);
            }

            EnsureDateCameraBinding();

            // Trigger optional 1-2 frame monochrome peak impact flash when entering Wipeout freeze!
            var kvfx = player != null ? player.GetComponent<KineticVfxController>() : FindAnyObjectByType<KineticVfxController>();
            if (kvfx != null)
                kvfx.TriggerPeakImpactFlash(durationSec: 0.048f, invertContrast: true);

            // Snap low-focal-length dynamic hero Wipeout framing immediately
            PositionWipeoutCameraAnchor(0f);

            if (cinemachineBrain != null)
            {
                _savedDefaultBlendTime = cinemachineBrain.DefaultBlend.Time;
                cinemachineBrain.IgnoreTimeScale = true;
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            }

            if (dateCamera != null)
            {
                LensSettings lens = dateCamera.Lens;
                lens.FieldOfView = 35f;
                lens.Dutch = -4.5f;
                dateCamera.Lens = lens;
                dateCamera.Priority = 40;
            }

            // Freeze simulation cleanly for ZZZ Wipeout pose hold
            Time.timeScale = 0f;

            SetGameplayHudVisible(false);
            if (dateHud != null)
                dateHud.HideAll();

            // Activate 3-layer URP custom render ordering:
            // Layer 1 (Base Cam + URP Render Graph): Desaturated / halftone background
            // Layer 2 (Overlay Cam 1): Bold slanted DATE CLEAR! / Character Title + comic halftone accents
            // Layer 3 (Overlay Cam 2): Crisp full-color foreground Poiyomi character
            ActivateWipeoutRenderStack(rig);
        }

        private void Update()
        {
            if (_phase == DateSequencePhase.Inactive) return;

            if (_phase == DateSequencePhase.WipeoutFreeze)
            {
                _wipeoutElapsedUnscaled += Time.unscaledDeltaTime;
                float norm = Mathf.Clamp01(_wipeoutElapsedUnscaled / WipeoutDurationSec);
                PositionWipeoutCameraAnchor(norm);
                AnimateWipeoutGraphic(norm);

                if (_wipeoutElapsedUnscaled >= WipeoutDurationSec)
                {
                    EnterOpenerDialogue();
                }
                return;
            }

            _shotElapsed += Time.unscaledDeltaTime;
            PositionDateCameraAnchor(Time.unscaledDeltaTime);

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

        private void LateUpdate()
        {
            if (_wipeoutStackActive && _mainCam != null)
            {
                // Only sync the 3D foreground character overlay camera to Main Camera;
                // _wipeoutGraphicCam stays rock-steady orthographic at (0,-5000,0) so the bold slanted
                // DATE CLEAR! graphic fills the viewport upright & razor-sharp behind the foreground character!
                SyncOverlayCamera(_wipeoutCharCam, _mainCam);
            }
        }

        /// <summary>
        /// Launches a specific parsed plain-text Date chapter (1..3) directly without running the parkour route
        /// or Wipeout freeze—used for Smartphone Hub Date Replays and automated Play Mode verification.
        /// </summary>
        public bool BeginScriptedDateDirectly(int dateNumber, bool isReplay = true)
        {
            if (runManager != null && runManager.Route != null)
            {
                if (!string.IsNullOrEmpty(runManager.Route.characterId))
                    _characterId = runManager.Route.characterId;
                if (!string.IsNullOrEmpty(runManager.Route.routeId))
                    _routeId = runManager.Route.routeId;
            }

            DateScriptChapter chapter = DateDialogueData.GetScriptedDateByNumber(_characterId, dateNumber);
            if (chapter == null || chapter.Nodes == null || chapter.Nodes.Count == 0)
            {
                Debug.LogWarning($"[DateSceneController] No scripted Date {dateNumber} available for '{_characterId}'.");
                return false;
            }

            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(_characterId, _routeId);
            _runRank = rec.HasCleared ? SaveDataManager.ParseRank(rec.bestRank) : ChemistryRank.S;
            _runTimeMs = rec.bestTimeMs > 0 ? rec.bestTimeMs : 0;
            _runStyleScore = rec.bestStyleScore;
            _runIsNewRecord = false;
            _isReplaySession = isReplay;
            _isScriptedDateMode = true;
            _activeScriptChapter = chapter;
            _scriptNodeIndex = 0;
            _currentScriptChoiceNode = null;
            _dateAnchorInitialized = false;

            TeardownWipeoutRenderStack();
            ZzzWipeoutRenderState.Reset();
            Time.timeScale = 1f;

            EnsureDateCameraBinding();

            // Position the heroine cleanly on the Finish Sanctuary terrace so replayed Dates have the same scenic framing
            PositionPlayerAtFinishSanctuary();

            FmodDateAudioBridge.EnsureActive();
            GameplayAudioEvents.RaiseDateSceneStarted(_characterId, _runRank);

            if (player != null)
            {
                if (player.IsFirstPerson)
                    player.ToggleCameraMode();
                player.SetControlLocked(true, unlockCursor: true);
            }

            VrmCharacterRig rig = EnsureRouteHeroineStagedForDate();
            if (rig != null)
            {
                rig.SetWipeoutPoseFrozen(false);
                rig.SetDateScenePose(true);
                rig.EnsureLipSyncDriver(_characterId);
            }

            if (cinemachineBrain != null)
            {
                _savedDefaultBlendTime = cinemachineBrain.DefaultBlend.Time;
                cinemachineBrain.IgnoreTimeScale = true;
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            }

            if (dateCamera != null)
            {
                LensSettings lens = dateCamera.Lens;
                lens.Dutch = 0f;
                lens.FieldOfView = 40f;
                dateCamera.Lens = lens;
                dateCamera.Priority = 40;
            }

            SetGameplayHudVisible(false);
            if (dateHud != null)
                dateHud.HideAll();

            _phase = DateSequencePhase.OpenerDialogue;
            PresentCurrentScriptNode();
            PositionDateCameraAnchor(1f);
            return true;
        }

        private void EnsureDateCameraBinding()
        {
            if (dateCamera == null)
            {
                foreach (CinemachineCamera cam in FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
                {
                    if (cam != null && cam.name.IndexOf("Date", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        dateCamera = cam;
                        break;
                    }
                }
            }

            if (dateCameraAnchor == null)
            {
                GameObject anchorGo = GameObject.Find("DateCameraAnchor");
                if (anchorGo != null)
                    dateCameraAnchor = anchorGo.transform;
            }

            if (dateCamera != null && dateCameraAnchor != null)
            {
                dateCamera.Follow = dateCameraAnchor;
                dateCamera.LookAt = null;
            }
        }

        private void PositionPlayerAtFinishSanctuary()
        {
            if (player == null) return;

            Vector3 sanctuaryPos;
            float facingYawRad;

            GameObject sanctObj = GameObject.Find("FinishSanctuaryDressing");
            var prov = FindAnyObjectByType<ArenaGeometryProvider>();

            if (sanctObj != null)
            {
                Transform st = sanctObj.transform;
                Vector3 fwd = st.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                fwd.Normalize();

                // Stage heroine cleanly on the open sunlit sanctuary terrace (+8m past the Finish Arch,
                // directly under FinishLight_Altar) facing outward toward the open terrace so the Finish Arch
                // & sunlit sanctuary frame cleanly behind her with zero pillar or underside obstructions.
                Vector3 candidate = st.position + fwd * 8.0f;
                float groundY = st.position.y;
                if (TrySampleSolidFinishFloorY(prov, candidate.x, candidate.z, st.position.y, out float sampledY))
                    groundY = sampledY;

                sanctuaryPos = new Vector3(candidate.x, groundY, candidate.z);
                facingYawRad = Mathf.Atan2(fwd.x, fwd.z);
            }
            else if (prov != null && prov.Geometry != null && prov.Geometry.Boxes.Count > 0)
            {
                ArenaBox finishBox = prov.Geometry.Boxes[prov.Geometry.Boxes.Count - 1];
                float cx = 0.5f * (finishBox.MinX + finishBox.MaxX);
                float cz = 0.5f * (finishBox.MinZ + finishBox.MaxZ);
                float yawRad = finishBox.YawDeg * Mathf.Deg2Rad;
                Vector3 boxFwd = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                float offset = Mathf.Clamp((finishBox.MaxZ - finishBox.MinZ) * 0.12f, 2f, 8f);
                sanctuaryPos = new Vector3(cx + boxFwd.x * offset, finishBox.MaxY, cz + boxFwd.z * offset);
                facingYawRad = yawRad;
            }
            else
            {
                return;
            }

            player.TeleportAndReset(sanctuaryPos, facingYawRad);
        }

        private static bool TrySampleSolidFinishFloorY(
            ArenaGeometryProvider prov,
            float x,
            float z,
            float referenceY,
            out float bestY)
        {
            bestY = referenceY;
            if (prov == null || prov.Geometry == null || prov.Geometry.Boxes == null)
                return false;

            bool found = false;
            float bestDiff = float.PositiveInfinity;
            var boxes = prov.Geometry.Boxes;
            for (int i = 0; i < boxes.Count; i++)
            {
                ArenaBox b = boxes[i];
                if (b.WallRunnable) continue;

                bool inside;
                if (Mathf.Abs(b.YawDeg) < 0.001f)
                {
                    inside = x >= b.MinX && x <= b.MaxX && z >= b.MinZ && z <= b.MaxZ;
                }
                else
                {
                    float bcx = 0.5f * (b.MinX + b.MaxX);
                    float bcz = 0.5f * (b.MinZ + b.MaxZ);
                    float hx = 0.5f * (b.MaxX - b.MinX);
                    float hz = 0.5f * (b.MaxZ - b.MinZ);
                    float rad = b.YawDeg * Mathf.Deg2Rad;
                    KinetaPhysics.WorldToLocalXZ(x, z, bcx, bcz, Mathf.Cos(rad), Mathf.Sin(rad), out float lx, out float lz);
                    inside = Mathf.Abs(lx) <= hx && Mathf.Abs(lz) <= hz;
                }

                if (!inside) continue;
                float diff = Mathf.Abs(b.MaxY - referenceY);
                if (diff < 6f && diff < bestDiff)
                {
                    bestDiff = diff;
                    bestY = b.MaxY;
                    found = true;
                }
            }
            return found;
        }

        private void EnterOpenerDialogue()
        {
            TeardownWipeoutRenderStack();
            ZzzWipeoutRenderState.WipeoutWeight = 0f;
            ZzzWipeoutRenderState.ImpactFlashWeight = 0f;
            EnsureDateCameraBinding();

            Time.timeScale = 1f;
            if (player != null)
            {
                PositionPlayerAtFinishSanctuary();
                player.SetControlLocked(true, unlockCursor: true);
            }

            VrmCharacterRig preRig = ActiveRig;
            if (preRig != null)
                preRig.SetWipeoutPoseFrozen(false);

            FmodDateAudioBridge.EnsureActive();

            VrmCharacterRig rig = EnsureRouteHeroineStagedForDate();
            if (rig != null)
            {
                rig.SetWipeoutPoseFrozen(false);
                rig.SetDateScenePose(true);
                rig.EnsureLipSyncDriver(_characterId);
            }

            if (cinemachineBrain != null)
            {
                cinemachineBrain.IgnoreTimeScale = true;
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.55f);
            }

            if (dateCamera != null)
            {
                LensSettings lens = dateCamera.Lens;
                lens.Dutch = 0f;
                lens.FieldOfView = 42f;
                dateCamera.Lens = lens;
            }

            _isReplaySession = false;
            _dateAnchorInitialized = false;

            // Heart progression mapping for characters with rewritten plain-text dating scripts:
            // 0 Hearts -> Date 1, 1 Heart -> Date 2, 2+ Hearts -> Date 3 (capping/replaying Date 3 once maxed).
            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(_characterId, _routeId);
            DateScriptChapter scriptedChapter = DateDialogueData.GetNextScriptedDateForHearts(_characterId, rec.bestHearts);
            if (scriptedChapter != null && scriptedChapter.Nodes != null && scriptedChapter.Nodes.Count > 0)
            {
                _isScriptedDateMode = true;
                _activeScriptChapter = scriptedChapter;
                _scriptNodeIndex = 0;
                _currentScriptChoiceNode = null;
                _phase = DateSequencePhase.OpenerDialogue;
                PresentCurrentScriptNode();
                return;
            }

            // Graceful fallback for characters without .txt scripts yet (Kora, Vexa, Lumi)
            _isScriptedDateMode = false;
            _activeScriptChapter = null;
            _scriptNodeIndex = -1;
            _currentScriptChoiceNode = null;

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

            // First click/key while typewriter is actively revealing finishes the line cleanly instead of skipping it
            if (dateHud != null && dateHud.IsTyping)
            {
                dateHud.CompleteTypewriterImmediately();
                return;
            }

            if (_isScriptedDateMode)
            {
                DateAudioEvents.RaiseVoiceCueStopped(_characterId);

                DateScriptNode current = CurrentScriptNode;
                if (current == null || current.NextNodeIndex < 0)
                {
                    CompleteScriptedDate();
                    return;
                }

                _scriptNodeIndex = current.NextNodeIndex;
                PresentCurrentScriptNode();
                return;
            }

            DateAudioEvents.RaiseVoiceCueStopped(_characterId);

            _beatIndex++;
            if (_beatIndex < _activeBeats.Length)
            {
                PresentCurrentBeat();
                return;
            }

            if (_phase == DateSequencePhase.OpenerDialogue)
            {
                _phase = DateSequencePhase.WaitingForChoice;
                SetDateCameraShot(DateCameraShotKind.ChoiceWide);
                if (dateHud != null)
                    dateHud.ShowChoices(_choices);
            }
            else if (_phase == DateSequencePhase.EndingDialogue)
            {
                _phase = DateSequencePhase.EndingCard;
                SetDateCameraShot(DateCameraShotKind.ChoiceWide);
                if (dateHud != null)
                    dateHud.ShowEndingCard(_selectedEnding, _runRank, _runTimeMs, _runStyleScore, _runIsNewRecord);
            }
        }

        public void SelectChoice(int choiceIndex)
        {
            if (_phase != DateSequencePhase.WaitingForChoice) return;

            if (_isScriptedDateMode)
            {
                if (_currentScriptChoiceNode == null || _currentScriptChoiceNode.Options == null) return;
                if (choiceIndex < 0 || choiceIndex >= _currentScriptChoiceNode.Options.Count) return;

                DateScriptChoiceOption chosenOpt = _currentScriptChoiceNode.Options[choiceIndex];
                int chapterHearts = _activeScriptChapter != null ? _activeScriptChapter.HeartNumber : 1;
                GameplayAudioEvents.RaiseDateChoiceSelected(_characterId, choiceIndex, chosenOpt.BranchId, chapterHearts);

                _currentScriptChoiceNode = null;
                if (chosenOpt.TargetNodeIndex >= 0)
                {
                    _scriptNodeIndex = chosenOpt.TargetNodeIndex;
                    PresentCurrentScriptNode();
                }
                else
                {
                    CompleteScriptedDate();
                }
                return;
            }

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

        private void PresentCurrentScriptNode()
        {
            if (_activeScriptChapter == null || _scriptNodeIndex < 0 || _scriptNodeIndex >= _activeScriptChapter.Nodes.Count)
            {
                CompleteScriptedDate();
                return;
            }

            DateScriptNode node = _activeScriptChapter.Nodes[_scriptNodeIndex];
            if (node.Kind == DateScriptNodeKind.Choice)
            {
                DateAudioEvents.RaiseVoiceCueStopped(_characterId);
                _phase = DateSequencePhase.WaitingForChoice;
                _currentScriptChoiceNode = node;
                SetDateCameraShot(DateCameraShotKind.ChoiceWide);
                if (dateHud != null)
                    dateHud.ShowScriptedChoices(node.Options, _activeScriptChapter);
                return;
            }

            _phase = DateSequencePhase.OpenerDialogue;

            // Stop any prior line immediately before evaluating the new beat (prevents overlap on fast skips)
            DateAudioEvents.RaiseVoiceCueStopped(_characterId);

            // Crucial rule: even on "You:" lines, [Expression: ...] and [Camera: ...] still drive the
            // heroine's live VRM expression and camera framing while displaying "You" as the speaker!
            VrmCharacterRig rig = ActiveRig;
            if (rig != null)
            {
                rig.EnsureLipSyncDriver(_characterId);
                rig.SetDateExpression(node.Expression, 1f);
                float gestureStrength = node.IsPlayerLine
                    ? 0.45f
                    : (node.Expression == DateExpressionTag.Surprised || node.Expression == DateExpressionTag.Blush || node.Expression == DateExpressionTag.Smile
                        ? 1.05f
                        : 0.72f);
                rig.PulseDateGesture(gestureStrength);
            }

            DateCameraShotKind shot = node.Camera == DateCameraTag.CloseUp
                ? DateCameraShotKind.FaceCloseUp
                : DateCameraShotKind.MediumPortrait;
            SetDateCameraShot(shot);

            if (dateHud != null)
            {
                dateHud.ShowScriptedBeat(
                    node,
                    _activeScriptChapter,
                    _characterId,
                    _runRank,
                    _runTimeMs,
                    _runStyleScore,
                    _isReplaySession);
            }

            // Fire Japanese VO + VRM lip sync ONLY on heroine beats with a non-empty VoiceCueId
            // (never on You: lines or silent action beats)
            if (!node.IsPlayerLine && !node.IsActionOnly && !string.IsNullOrWhiteSpace(node.VoiceCueId))
            {
                DateAudioEvents.RaiseVoiceCueRequested(_characterId, node.VoiceCueId);
            }
        }

        private void CompleteScriptedDate()
        {
            DateAudioEvents.RaiseVoiceCueStopped(_characterId);
            DateScriptChapter chapter = _activeScriptChapter;
            int chapterDateNum = chapter != null ? chapter.DateNumber : 1;
            int chapterHearts = chapter != null ? Mathf.Clamp(chapter.HeartNumber, 1, 3) : 1;
            string chapterTitle = chapter != null && !string.IsNullOrEmpty(chapter.Title)
                ? chapter.Title
                : $"Date {chapterDateNum}";

            CharacterProgressRecord existing = SaveDataManager.GetOrCreateRecord(_characterId, _routeId);
            int targetBestHearts = Mathf.Max(existing.bestHearts, chapterHearts);
            string heroUpper = DateDialogueData.GetDisplayName(_characterId);

            _selectedEnding = new DateEndingDefinition
            {
                EndingId = $"{_characterId}-date-{chapterDateNum}",
                Title = chapterTitle,
                Subtitle = $"{heroUpper} · DATE {chapterDateNum} COMPLETE",
                Hearts = chapterHearts,
                Beats = Array.Empty<DateDialogueBeat>()
            };

            SaveDataManager.RecordDateEnding(
                _characterId,
                _routeId,
                _runRank,
                _selectedEnding.EndingId,
                _selectedEnding.Title,
                targetBestHearts);

            GameplayAudioEvents.RaiseDateEndingReached(_characterId, _selectedEnding.EndingId, chapterHearts);

            _phase = DateSequencePhase.EndingCard;
            SetDateCameraShot(DateCameraShotKind.ChoiceWide);
            if (dateHud != null)
                dateHud.ShowEndingCard(_selectedEnding, _runRank, _runTimeMs, _runStyleScore, _runIsNewRecord, _isReplaySession);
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
            DateAudioEvents.RaiseVoiceCueStopped(_characterId);
            TeardownWipeoutRenderStack();
            ZzzWipeoutRenderState.Reset();
            Time.timeScale = 1f;
            _phase = DateSequencePhase.Inactive;
            _isScriptedDateMode = false;
            _isReplaySession = false;
            _activeScriptChapter = null;
            _scriptNodeIndex = -1;
            _currentScriptChoiceNode = null;

            if (dateCamera != null)
            {
                LensSettings lens = dateCamera.Lens;
                lens.Dutch = 0f;
                lens.FieldOfView = _savedDateCamFov > 10f ? _savedDateCamFov : 42f;
                dateCamera.Lens = lens;
                dateCamera.Priority = 5;
            }

            if (cinemachineBrain != null)
            {
                cinemachineBrain.IgnoreTimeScale = false;
                cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _savedDefaultBlendTime);
            }

            VrmCharacterRig rig = ActiveRig;
            if (rig != null)
            {
                rig.SetWipeoutPoseFrozen(false);
                rig.SetDateScenePose(false);
                rig.SetExpression(VrmExpressionMood.Neutral, 0f);
            }

            if (_stagedDifferentHeroineForDate && restoreGameplayHud && player != null)
                player.RestoreActiveProfileRig();
            _stagedDifferentHeroineForDate = false;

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
            {
                rig.SetExpression(beat.Mood, beat.ExpressionWeight);
                rig.PulseDateGesture(beat.Mood == VrmExpressionMood.Surprised || beat.Mood == VrmExpressionMood.Happy ? 1.15f : 0.75f);
            }

            // Expressive multi-layered Date Scene camera cuts: alternate medium framing, "facial appreciation" close-up, and hero angle!
            DateCameraShotKind desiredShot = ChooseShotForBeat(beat, _beatIndex, _phase == DateSequencePhase.EndingDialogue);
            SetDateCameraShot(desiredShot);

            if (dateHud != null)
                dateHud.ShowDialogueBeat(beat, _runRank, _runTimeMs, _runStyleScore, _characterId);
        }

        private static DateCameraShotKind ChooseShotForBeat(DateDialogueBeat beat, int beatIdx, bool isEnding)
        {
            if (beat.Mood == VrmExpressionMood.Surprised || beat.Mood == VrmExpressionMood.Annoyed)
                return DateCameraShotKind.FaceCloseUp;
            if (isEnding && beatIdx % 2 == 1)
                return DateCameraShotKind.FaceCloseUp;
            if (beatIdx == 1 || (beat.Mood == VrmExpressionMood.Happy && beatIdx > 0))
                return DateCameraShotKind.FaceCloseUp;
            if (isEnding && beatIdx == 0)
                return DateCameraShotKind.LowHeroAngle;
            return DateCameraShotKind.MediumPortrait;
        }

        private void SetDateCameraShot(DateCameraShotKind shot)
        {
            _activeShot = shot;
            _shotElapsed = 0f;
        }

        // =========================================================================
        // WIPEOUT FRAMING & 3-LAYER URP CUSTOM RENDER ORDERING
        // =========================================================================

        private void PositionWipeoutCameraAnchor(float normTime)
        {
            if (dateCameraAnchor == null || player == null) return;

            VrmCharacterRig rig = ActiveRig;
            Transform facingRef = rig != null && rig.YawRoot != null ? rig.YawRoot : player.transform;
            Vector3 fwd = facingRef.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            Vector3 basePos = player.transform.position;
            Vector3 headPos = rig != null && rig.HeadBone != null
                ? rig.HeadBone.position
                : basePos + Vector3.up * 1.48f;
            Vector3 chestCenter = Vector3.Lerp(basePos + Vector3.up * 0.85f, headPos, 0.55f);

            // Subtle camera-parented "treadmill" orbit drift during the frozen Wipeout pose!
            float orbitDeg = Mathf.Lerp(-16f, -6f, normTime);
            Quaternion orbit = Quaternion.Euler(0f, orbitDeg, 0f);
            Vector3 camDir = orbit * (fwd * 0.90f + right * 0.44f).normalized;

            // Low-focal-length dynamic hero framing showcasing full clean silhouette + face
            float dist = Mathf.Lerp(2.35f, 2.55f, normTime);
            Vector3 camPos = chestCenter + camDir * dist - Vector3.up * 0.24f;
            Vector3 lookTarget = Vector3.Lerp(chestCenter, headPos, 0.35f) + right * 0.10f;

            dateCameraAnchor.position = camPos;
            dateCameraAnchor.rotation = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
        }

        private VrmCharacterRig EnsureRouteHeroineStagedForDate()
        {
            TeardownWipeoutRenderStack();
            if (player == null)
                return vrmRig;

            string activeId = player.ActiveProfile != null ? player.ActiveProfile.characterId : string.Empty;
            bool switchingHeroine = !string.Equals(activeId, _characterId, StringComparison.OrdinalIgnoreCase);

            VrmCharacterRig current = player.ActiveVrmRig;
            if (current != null)
            {
                current.SetWipeoutPoseFrozen(false);
                if (switchingHeroine)
                    current.SetDateScenePose(false);
            }

            VrmCharacterRig staged = player.StageHeroineRig(_characterId);
            if (staged != null)
            {
                vrmRig = staged;
                _stagedDifferentHeroineForDate = switchingHeroine;
                return staged;
            }

            _stagedDifferentHeroineForDate = false;
            return ActiveRig;
        }

        private void ActivateWipeoutRenderStack(VrmCharacterRig rig)
        {
            _mainCam = Camera.main;
            if (_mainCam == null) return;

            EnsureWipeoutOverlayRig();

            string wipeoutId = (player != null && player.ActiveProfile != null && !string.IsNullOrEmpty(player.ActiveProfile.characterId))
                ? player.ActiveProfile.characterId
                : _characterId;
            Color accent = DateDialogueData.GetAccentColor(wipeoutId);
            ZzzWipeoutRenderState.AccentColor = accent;
            ZzzWipeoutRenderState.WipeoutWeight = 1.0f;

            // Populate bold slanted Wipeout typography (single-line, zero wrap!)
            string charUpper = DateDialogueData.GetDisplayName(wipeoutId).ToUpperInvariant();
            if (_wipeoutBigTitle != null)
                _wipeoutBigTitle.text = _runIsNewRecord ? "DATE CLEAR! · NEW PB" : "DATE CLEAR!";
            if (_wipeoutCharName != null)
            {
                _wipeoutCharName.text = charUpper;
                _wipeoutCharName.color = accent;
            }
            if (_wipeoutRankBadge != null)
            {
                _wipeoutRankBadge.text = _runRank.ToString();
                _wipeoutRankBadge.color = accent;
            }
            if (_wipeoutStatsLine != null)
                _wipeoutStatsLine.text = $"{RouteRunManager.FormatTimeMs(_runTimeMs)}   //   STYLE {_runStyleScore:N0}";
            if (_wipeoutAccentBand != null)
                _wipeoutAccentBand.color = new Color(accent.r, accent.g, accent.b, 0.94f);
            if (_wipeoutHalftoneStrip != null)
                _wipeoutHalftoneStrip.color = new Color(accent.r, accent.g, accent.b, 0.22f);

            // Move active character renderers temporarily onto WipeoutForegroundLayer (layer 8)
            _savedCharLayers.Clear();
            if (rig != null)
            {
                foreach (Renderer r in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    // Skip hidden shockwave ring or non-character VFX
                    if (r.name.IndexOf("Shockwave", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    _savedCharLayers.Add((r.gameObject, r.gameObject.layer));
                    r.gameObject.layer = WipeoutForegroundLayer;
                }
            }

            // Exclude foreground character + graphic overlay layers from Main Base Camera
            _savedMainCullingMask = _mainCam.cullingMask;
            _mainCam.cullingMask &= ~((1 << WipeoutForegroundLayer) | (1 << WipeoutGraphicLayer));

            // Stack Overlay #1 (Graphic Text) -> Overlay #2 (Foreground Poiyomi Character) onto Main Camera
            var baseUrp = _mainCam.GetUniversalAdditionalCameraData();
            if (baseUrp != null)
            {
                if (!baseUrp.cameraStack.Contains(_wipeoutGraphicCam))
                    baseUrp.cameraStack.Add(_wipeoutGraphicCam);
                if (!baseUrp.cameraStack.Contains(_wipeoutCharCam))
                    baseUrp.cameraStack.Add(_wipeoutCharCam);
            }

            _wipeoutGraphicCam.enabled = true;
            _wipeoutCharCam.enabled = true;
            _wipeoutGraphicCanvas.gameObject.SetActive(true);
            SyncOverlayCamera(_wipeoutCharCam, _mainCam);
            _wipeoutStackActive = true;
            AnimateWipeoutGraphic(0f);
            Canvas.ForceUpdateCanvases();
        }

        private void TeardownWipeoutRenderStack()
        {
            if (!_wipeoutStackActive) return;
            _wipeoutStackActive = false;

            for (int i = 0; i < _savedCharLayers.Count; i++)
            {
                if (_savedCharLayers[i].go != null)
                    _savedCharLayers[i].go.layer = _savedCharLayers[i].layer;
            }
            _savedCharLayers.Clear();

            if (_mainCam != null)
            {
                _mainCam.cullingMask = _savedMainCullingMask;
                var baseUrp = _mainCam.GetUniversalAdditionalCameraData();
                if (baseUrp != null)
                {
                    if (_wipeoutGraphicCam != null) baseUrp.cameraStack.Remove(_wipeoutGraphicCam);
                    if (_wipeoutCharCam != null) baseUrp.cameraStack.Remove(_wipeoutCharCam);
                }
            }

            if (_wipeoutGraphicCam != null) _wipeoutGraphicCam.enabled = false;
            if (_wipeoutCharCam != null) _wipeoutCharCam.enabled = false;
            if (_wipeoutGraphicCanvas != null) _wipeoutGraphicCanvas.gameObject.SetActive(false);
        }

        private void EnsureWipeoutOverlayRig()
        {
            if (_wipeoutGraphicCam != null && _wipeoutCharCam != null && _wipeoutGraphicCanvas != null)
                return;

            // 1. Graphic Layer Overlay Camera (Layer 9: WipeoutGraphic — independent top-level orthographic camera so 2D graphic text fills screen cleanly!)
            var gCamGo = new GameObject("WipeoutGraphicOverlayCam");
            gCamGo.transform.position = new Vector3(0f, -5000f, 0f);
            gCamGo.transform.rotation = Quaternion.identity;
            _wipeoutGraphicCam = gCamGo.AddComponent<Camera>();
            _wipeoutGraphicCam.orthographic = true;
            _wipeoutGraphicCam.orthographicSize = 5f;
            _wipeoutGraphicCam.nearClipPlane = 0.1f;
            _wipeoutGraphicCam.farClipPlane = 20f;
            _wipeoutGraphicCam.cullingMask = 1 << WipeoutGraphicLayer;
            _wipeoutGraphicCam.clearFlags = CameraClearFlags.Depth;
            _wipeoutGraphicCam.depth = 50;
            var gUrp = gCamGo.AddComponent<UniversalAdditionalCameraData>();
            gUrp.renderType = CameraRenderType.Overlay;
            gUrp.renderPostProcessing = false;
            _wipeoutGraphicCam.enabled = false;

            // 2. Foreground Character Overlay Camera (Layer 8: WipeoutForeground)
            var cCamGo = new GameObject("WipeoutCharOverlayCam");
            _wipeoutCharCam = cCamGo.AddComponent<Camera>();
            _wipeoutCharCam.cullingMask = 1 << WipeoutForegroundLayer;
            _wipeoutCharCam.clearFlags = CameraClearFlags.Depth;
            _wipeoutCharCam.depth = 60;
            var cUrp = cCamGo.AddComponent<UniversalAdditionalCameraData>();
            cUrp.renderType = CameraRenderType.Overlay;
            cUrp.renderPostProcessing = true;
            _wipeoutCharCam.enabled = false;

            // 3. Bold Slanted ZZZ Graphic Canvas (independent top-level ScreenSpaceCamera Canvas — NEVER nested under RouteHUDCanvas!)
            var canvasGo = new GameObject("WipeoutGraphicCanvas");
            _wipeoutGraphicCanvas = canvasGo.AddComponent<Canvas>();
            _wipeoutGraphicCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            _wipeoutGraphicCanvas.worldCamera = _wipeoutGraphicCam;
            _wipeoutGraphicCanvas.planeDistance = 5.0f;
            _wipeoutGraphicCanvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Slanted graphic container (-7 deg ZZZ diagonal energy)
            var slashGo = new GameObject("WipeoutSlashRoot");
            slashGo.transform.SetParent(canvasGo.transform, false);
            _wipeoutSlashContainer = slashGo.AddComponent<RectTransform>();
            _wipeoutSlashContainer.anchorMin = Vector2.zero;
            _wipeoutSlashContainer.anchorMax = Vector2.one;
            _wipeoutSlashContainer.offsetMin = Vector2.zero;
            _wipeoutSlashContainer.offsetMax = Vector2.zero;
            _wipeoutSlashContainer.localRotation = Quaternion.Euler(0f, 0f, -6.5f);

            // Wide dark graphic slash band behind text
            var darkBandGo = new GameObject("DarkGraphicBand");
            darkBandGo.transform.SetParent(_wipeoutSlashContainer, false);
            var darkRect = darkBandGo.AddComponent<RectTransform>();
            darkRect.anchorMin = new Vector2(-0.15f, 0.30f);
            darkRect.anchorMax = new Vector2(1.15f, 0.68f);
            darkRect.offsetMin = Vector2.zero;
            darkRect.offsetMax = Vector2.zero;
            var darkImg = darkBandGo.AddComponent<UnityEngine.UI.Image>();
            darkImg.color = new Color(0.05f, 0.06f, 0.09f, 0.86f);
            darkImg.raycastTarget = false;

            // Vibrant accent halftone strip along upper edge
            var halfGo = new GameObject("HalftoneAccentStrip");
            halfGo.transform.SetParent(_wipeoutSlashContainer, false);
            var halfRect = halfGo.AddComponent<RectTransform>();
            halfRect.anchorMin = new Vector2(-0.15f, 0.68f);
            halfRect.anchorMax = new Vector2(1.15f, 0.74f);
            halfRect.offsetMin = Vector2.zero;
            halfRect.offsetMax = Vector2.zero;
            _wipeoutHalftoneStrip = halfGo.AddComponent<UnityEngine.UI.Image>();
            _wipeoutHalftoneStrip.color = new Color(1f, 0.82f, 0.2f, 0.24f);
            _wipeoutHalftoneStrip.raycastTarget = false;

            // Razor sharp accent rule along bottom edge of slash band
            var ruleGo = new GameObject("AccentRule");
            ruleGo.transform.SetParent(_wipeoutSlashContainer, false);
            var ruleRect = ruleGo.AddComponent<RectTransform>();
            ruleRect.anchorMin = new Vector2(-0.15f, 0.285f);
            ruleRect.anchorMax = new Vector2(1.15f, 0.302f);
            ruleRect.offsetMin = Vector2.zero;
            ruleRect.offsetMax = Vector2.zero;
            _wipeoutAccentBand = ruleGo.AddComponent<UnityEngine.UI.Image>();
            _wipeoutAccentBand.color = new Color(1f, 0.82f, 0.2f, 0.94f);
            _wipeoutAccentBand.raycastTarget = false;

            // Giant bold single-line background typography spanning cleanly behind the foreground character
            _wipeoutBigTitle = CreateWipeoutTmp(_wipeoutSlashContainer, "WipeoutBigTitle", "DATE CLEAR!",
                136f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
                new Color(0.97f, 0.97f, 0.99f, 0.96f),
                new Vector2(0f, 38f), new Vector2(2200f, 190f));
            _wipeoutBigTitle.textWrappingMode = TextWrappingModes.NoWrap;
            _wipeoutBigTitle.characterSpacing = 8f;

            // Bold character title & rank tucked cleanly on the right/left flanks
            _wipeoutCharName = CreateWipeoutTmp(_wipeoutSlashContainer, "WipeoutCharTitle", "SOLANA",
                68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft,
                new Color(1f, 0.82f, 0.2f, 1f),
                new Vector2(-420f, -108f), new Vector2(820f, 92f));
            _wipeoutCharName.characterSpacing = 10f;

            _wipeoutStatsLine = CreateWipeoutTmp(_wipeoutSlashContainer, "WipeoutStats", "00:54.210   //   STYLE 4,200",
                30f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft,
                new Color(0.84f, 0.88f, 0.95f, 0.92f),
                new Vector2(-420f, -162f), new Vector2(820f, 48f));
            _wipeoutStatsLine.characterSpacing = 4f;

            _wipeoutRankBadge = CreateWipeoutTmp(_wipeoutSlashContainer, "WipeoutRankBadge", "S",
                168f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
                new Color(1f, 0.82f, 0.2f, 1f),
                new Vector2(650f, -110f), new Vector2(280f, 210f));

            SetLayerRecursively(canvasGo, WipeoutGraphicLayer);
            canvasGo.SetActive(false);
        }

        private void AnimateWipeoutGraphic(float norm)
        {
            if (_wipeoutSlashContainer == null) return;
            // Snappy ZZZ slam-in during first 10% of freeze, then subtle continuous graphic drift
            float slam = 1f - Mathf.Pow(1f - Mathf.Clamp01(norm / 0.12f), 3f);
            float scale = Mathf.Lerp(1.22f, 1.0f, slam);
            float driftX = Mathf.Lerp(-18f, 18f, norm);
            _wipeoutSlashContainer.localScale = Vector3.one * scale;
            _wipeoutSlashContainer.anchoredPosition = new Vector2(driftX, 0f);
        }

        private static void SyncOverlayCamera(Camera overlay, Camera source)
        {
            if (overlay == null || source == null) return;
            overlay.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            overlay.fieldOfView = source.fieldOfView;
            overlay.nearClipPlane = source.nearClipPlane;
            overlay.farClipPlane = source.farClipPlane;
            overlay.aspect = source.aspect;
        }

        private static TMP_Text CreateWipeoutTmp(
            Transform parent, string name, string text, float size, FontStyles style,
            TextAlignmentOptions align, Color color, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
        }

        // =========================================================================
        // LIVELY MULTI-LAYERED DATE SCENE EXPRESSIVE CAMERA CUTS (SECTION 5)
        // =========================================================================

        private void PositionDateCameraAnchor(float dt)
        {
            if (dateCameraAnchor == null || player == null) return;

            EnsureDateCameraBinding();

            VrmCharacterRig rig = ActiveRig;
            Transform facingRef = rig != null && rig.YawRoot != null ? rig.YawRoot : player.transform;
            Vector3 fwd = facingRef.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            Vector3 fallbackHeadPos = player.transform.position + Vector3.up * 1.48f;
            Vector3 headPos = fallbackHeadPos;
            if (rig != null && rig.HeadBone != null)
            {
                Vector3 liveHead = rig.HeadBone.position;
                // Guard against stale single-frame bone positions immediately after TeleportAndReset
                if ((liveHead - player.transform.position).sqrMagnitude <= 6.25f &&
                    liveHead.y >= player.transform.position.y + 0.85f)
                {
                    headPos = liveHead;
                }
            }

            // Gentle cinematic breathing camera drift so Date Scenes feel alive rather than frozen
            float driftX = Mathf.Sin(_shotElapsed * 0.65f) * 0.035f;
            float driftY = Mathf.Cos(_shotElapsed * 0.48f) * 0.018f;

            Vector3 desiredPos;
            Vector3 lookTarget;
            float desiredFov;

            switch (_activeShot)
            {
                case DateCameraShotKind.FaceCloseUp:
                    // Expressive "facial appreciation" close-up showcasing eyes, hair highlights & micro expressions!
                    desiredPos = headPos + fwd * 1.02f + right * (0.24f + driftX) + Vector3.up * (0.01f + driftY);
                    lookTarget = headPos - Vector3.up * 0.05f - right * 0.14f;
                    desiredFov = 32f;
                    break;

                case DateCameraShotKind.LowHeroAngle:
                    // Confident slightly-low cinematic portrait framing
                    desiredPos = headPos + fwd * 1.42f - right * (0.26f - driftX) - Vector3.up * (0.14f - driftY);
                    lookTarget = headPos - Vector3.up * 0.08f + right * 0.14f;
                    desiredFov = 37f;
                    break;

                case DateCameraShotKind.ChoiceWide:
                    // Balanced left-third framing leaving clean breathing room on the right for choices / ending card
                    desiredPos = headPos + fwd * 1.66f + right * (0.48f + driftX) + Vector3.up * (0.02f + driftY);
                    lookTarget = headPos - Vector3.up * 0.12f - right * 0.36f;
                    desiredFov = 42f;
                    break;

                default: // DateCameraShotKind.MediumPortrait
                    desiredPos = headPos + fwd * 1.48f + right * (0.38f + driftX) + Vector3.up * (0.02f + driftY);
                    lookTarget = headPos - Vector3.up * 0.10f - right * 0.24f;
                    desiredFov = 40f;
                    break;
            }

            // Clear line-of-sight safeguard: keep Date camera in front of any solid collider so rock pillars or undersides never obstruct the heroine
            Vector3 toCam = desiredPos - lookTarget;
            float camDist = toCam.magnitude;
            if (camDist > 0.25f)
            {
                int envMask = ~(1 << 2 | 1 << VrmCharacterRig.FirstPersonHiddenLayer | 1 << WipeoutForegroundLayer | 1 << WipeoutGraphicLayer);
                if (UnityEngine.Physics.SphereCast(lookTarget, 0.14f, toCam / camDist, out RaycastHit hit, camDist - 0.10f, envMask, QueryTriggerInteraction.Ignore))
                {
                    desiredPos = lookTarget + (toCam / camDist) * Mathf.Max(0.75f, hit.distance - 0.10f);
                }
            }

            Quaternion desiredRot = Quaternion.LookRotation((lookTarget - desiredPos).normalized, Vector3.up);

            if (!_dateAnchorInitialized)
            {
                _smoothedAnchorPos = desiredPos;
                _smoothedAnchorRot = desiredRot;
                _smoothedDateFov = desiredFov;
                _dateAnchorInitialized = true;
            }
            else
            {
                float t = 1f - Mathf.Exp(-5.5f * Mathf.Max(0.001f, dt));
                _smoothedAnchorPos = Vector3.Lerp(_smoothedAnchorPos, desiredPos, t);
                _smoothedAnchorRot = Quaternion.Slerp(_smoothedAnchorRot, desiredRot, t);
                _smoothedDateFov = Mathf.Lerp(_smoothedDateFov, desiredFov, t);
            }

            dateCameraAnchor.position = _smoothedAnchorPos;
            dateCameraAnchor.rotation = _smoothedAnchorRot;

            if (dateCamera != null)
            {
                dateCamera.transform.SetPositionAndRotation(_smoothedAnchorPos, _smoothedAnchorRot);
                LensSettings lens = dateCamera.Lens;
                lens.FieldOfView = _smoothedDateFov;
                lens.Dutch = 0f;
                dateCamera.Lens = lens;
            }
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
                return rank == ChemistryRank.C ? VrmExpressionMood.Surprised : VrmExpressionMood.Happy;
            if (id == "kora")
                return rank == ChemistryRank.S ? VrmExpressionMood.Happy : VrmExpressionMood.Neutral;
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
