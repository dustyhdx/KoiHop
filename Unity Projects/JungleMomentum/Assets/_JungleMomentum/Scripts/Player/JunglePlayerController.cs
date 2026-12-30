using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    /// <summary>
    /// 120 Hz fixed-timestep player controller driving KinetaPhysics + DualMassSystem,
    /// raw unsmoothed mouse look in Update, visual-only position interpolation,
    /// third-person Cinemachine default + V first-person toggle, and live character profile swapping.
    /// </summary>
    public class JunglePlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ArenaGeometryProvider arenaProvider;
        [SerializeField] private CharacterPhysicsProfile activeProfile;
        [SerializeField] private CharacterPhysicsProfile[] availableProfiles;
        [SerializeField] private CharacterVisualRigBase visualRig;
        [SerializeField] private CharacterCastRigManager castRigManager;

        [Header("Camera Rig")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Transform firstPersonAnchor;
        [SerializeField] private CinemachineCamera thirdPersonCamera;
        [SerializeField] private CinemachineCamera firstPersonCamera;

        [Header("Input & Camera Settings")]
        [Range(0.3f, 6.0f)] [SerializeField] private float mouseSensitivity = 1.8f;
        [Range(90f, 115f)] [SerializeField] private float horizontalFov = 103f;
        [SerializeField] private float thirdPersonFovBoostScale = 0.55f;
        [SerializeField] private float firstPersonSwayScale = 0.055f;

        private PlayerPhysicsState _state;
        private readonly DualMassSystem _dualMass = new DualMassSystem();
        private PhysicsModifiers _cachedModifiers = PhysicsModifiers.Default;

        private Vector3 _prevSimPos;
        private Vector3 _currSimPos;

        private float _yawRad;
        private float _pitchRad;

        private bool _isFirstPerson;
        private bool _isPaused;
        private bool _controlLocked;
        private int _profileIndex;

        // Edge-triggered inputs captured in Update() and consumed on the next 120 Hz FixedUpdate()
        private bool _pendingJumpPress;
        private bool _pendingCrouchPress;
        private bool _pendingInteractPress;

        // Latest events for HUD & audio hooks
        private string _lastTechniqueBanner = string.Empty;
        private float _techniqueBannerTimer;

        public PlayerPhysicsState State => _state;
        public DualMassSystem DualMass => _dualMass;
        public CharacterPhysicsProfile ActiveProfile => activeProfile;
        public CharacterVisualRigBase ActiveVisualRig => visualRig;
        public VrmCharacterRig ActiveVrmRig => visualRig as VrmCharacterRig;
        public bool IsFirstPerson => _isFirstPerson;
        public bool IsPaused => _isPaused;
        public bool IsControlLocked => _controlLocked;
        public string LastTechniqueBanner => _techniqueBannerTimer > 0f ? _lastTechniqueBanner : string.Empty;
        public float TechniqueBannerAlpha => Mathf.Clamp01(_techniqueBannerTimer / 0.35f);
        public float HorizontalSpeed => KinetaPhysics.HorizontalSpeed(_state.Velocity);

        public event Action<CharacterPhysicsProfile> ProfileChanged;
        public event Action<string> TechniqueTriggered;
        public event Action<PlayerPhysicsState, MovementEvents, DualMassEvents, float> PhysicsStepped;
        public event Action RestartRequested;
        public event Action HubRequested;

        private void Awake()
        {
            Time.fixedDeltaTime = KinetaPhysics.FixedTimestep;

            if (arenaProvider == null)
                arenaProvider = FindAnyObjectByType<ArenaGeometryProvider>();

            if (mainCamera == null)
                mainCamera = Camera.main;

            if (activeProfile == null && availableProfiles != null && availableProfiles.Length > 0)
                activeProfile = availableProfiles[0];

            if (castRigManager == null)
                castRigManager = GetComponent<CharacterCastRigManager>();

            SyncProfileIndex();
            ActivateCastRigForCurrentProfile();
            ResetToSpawn();
            ApplyCameraMode(false);
            SetPaused(false);
        }

        public void ConfigureReferences(
            ArenaGeometryProvider provider,
            CharacterPhysicsProfile defaultProfile,
            CharacterPhysicsProfile[] profiles,
            CharacterVisualRigBase rig,
            Camera cam,
            Transform camPivot,
            Transform fpAnchor,
            CinemachineCamera thirdCam,
            CinemachineCamera firstCam)
        {
            arenaProvider = provider;
            activeProfile = defaultProfile;
            availableProfiles = profiles;
            visualRig = rig;
            mainCamera = cam;
            cameraPivot = camPivot;
            firstPersonAnchor = fpAnchor;
            thirdPersonCamera = thirdCam;
            firstPersonCamera = firstCam;
        }

        public void TeleportAndReset(Vector3 spawnPos, float spawnYawRad)
        {
            _state = KinetaPhysics.CreateInitialPlayerState(spawnPos, spawnYawRad);
            _yawRad = spawnYawRad;
            _pitchRad = 0f;
            _prevSimPos = spawnPos;
            _currSimPos = spawnPos;
            transform.position = spawnPos;

            DualMassSettings dmSettings = BuildDualMassSettings();
            _cachedModifiers = activeProfile != null ? activeProfile.ComputeModifiers() : PhysicsModifiers.Default;
            _dualMass.Reset(Vector3.zero, true, in dmSettings);

            if (visualRig != null && activeProfile != null)
            {
                visualRig.ApplyProfile(activeProfile, _yawRad * Mathf.Rad2Deg);
                visualRig.SetFirstPersonHeadHidden(_isFirstPerson);
            }

            ClearPendingInputs();
        }

        public void ResetToSpawn()
        {
            Vector3 spawnPos = arenaProvider != null ? arenaProvider.SpawnPosition : new Vector3(0f, 0f, -40f);
            float spawnYaw = arenaProvider != null ? arenaProvider.SpawnYawRad : 0f;
            TeleportAndReset(spawnPos, spawnYaw);
        }

        public void SelectProfile(CharacterPhysicsProfile profile)
        {
            if (profile == null) return;
            activeProfile = profile;
            SyncProfileIndex();
            _cachedModifiers = activeProfile.ComputeModifiers();

            DualMassSettings dmSettings = BuildDualMassSettings();
            _dualMass.Reset(_state.Velocity, _state.Grounded, in dmSettings);

            ActivateCastRigForCurrentProfile();

            if (visualRig != null)
            {
                visualRig.ApplyProfile(activeProfile, _yawRad * Mathf.Rad2Deg);
                visualRig.SetFirstPersonHeadHidden(_isFirstPerson);
            }

            ProfileChanged?.Invoke(activeProfile);
            ShowTechnique($"{activeProfile.displayName.ToUpperInvariant()} · {activeProfile.GetDistributionLabel().ToUpperInvariant()}");
        }

        private void ActivateCastRigForCurrentProfile()
        {
            if (castRigManager == null) return;
            VrmCharacterRig switched = castRigManager.ActivateForProfile(activeProfile, _yawRad * Mathf.Rad2Deg, _isFirstPerson);
            if (switched != null)
                visualRig = switched;
        }

        public void SelectProfileByIndex(int index)
        {
            if (availableProfiles == null || index < 0 || index >= availableProfiles.Length) return;
            if (availableProfiles[index] != null)
                SelectProfile(availableProfiles[index]);
        }

        public void ToggleCameraMode()
        {
            ApplyCameraMode(!_isFirstPerson);
        }

        public void SetPaused(bool paused)
        {
            if (_controlLocked) return;
            _isPaused = paused;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        public void SetControlLocked(bool locked, bool unlockCursor = true)
        {
            _controlLocked = locked;
            if (locked)
            {
                _isPaused = false;
                ClearPendingInputs();
                Cursor.lockState = unlockCursor ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = unlockCursor;
            }
            else
            {
                _isPaused = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (_techniqueBannerTimer > 0f)
                _techniqueBannerTimer = Mathf.Max(0f, _techniqueBannerTimer - Time.unscaledDeltaTime);

            if (!_controlLocked)
            {
                // Pause / cursor lock toggle
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    SetPaused(!_isPaused);
                }
                else if (_isPaused && mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    SetPaused(false);
                }
            }

            // Always allow camera toggle, reset, and character swaps while unpaused & unlocked
            if (!_controlLocked && !_isPaused && kb != null)
            {
                if (kb.vKey.wasPressedThisFrame)
                    ToggleCameraMode();

                if (kb.rKey.wasPressedThisFrame)
                {
                    if (RestartRequested != null)
                        RestartRequested.Invoke();
                    else
                        ResetToSpawn();
                    ShowTechnique("RESET");
                }

                if (kb.hKey.wasPressedThisFrame)
                {
                    if (HubRequested != null)
                    {
                        HubRequested.Invoke();
                    }
                    else
                    {
                        string currentScene = SceneManager.GetActiveScene().name;
                        if (!string.Equals(currentScene, "JungleHub", StringComparison.OrdinalIgnoreCase) &&
                            Application.CanStreamedLevelBeLoaded("JungleHub"))
                        {
                            GameplayAudioEvents.RaiseHubTransitionRequested(currentScene, "JungleHub");
                            SceneManager.LoadScene("JungleHub");
                        }
                        else
                        {
                            ResetToSpawn();
                            ShowTechnique("HUB SPAWN");
                        }
                    }
                }

                if (kb.digit1Key.wasPressedThisFrame) SelectProfileByIndex(0);
                else if (kb.digit2Key.wasPressedThisFrame) SelectProfileByIndex(1);
                else if (kb.digit3Key.wasPressedThisFrame) SelectProfileByIndex(2);
                else if (kb.digit4Key.wasPressedThisFrame) SelectProfileByIndex(3);

                // Capture edge inputs in Update so no tap is missed between 120 Hz fixed steps
                if (kb.spaceKey.wasPressedThisFrame) _pendingJumpPress = true;
                if (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame) _pendingCrouchPress = true;
                if (kb.eKey.wasPressedThisFrame) _pendingInteractPress = true;
            }

            // Raw mouse look applied immediately in Update with ZERO smoothing
            if (!_controlLocked && !_isPaused && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float degPerCount = mouseSensitivity * 0.022f;
                _yawRad += delta.x * degPerCount * Mathf.Deg2Rad;
                _pitchRad = Mathf.Clamp(
                    _pitchRad + delta.y * degPerCount * Mathf.Deg2Rad,
                    -89f * Mathf.Deg2Rad,
                    89f * Mathf.Deg2Rad);

                _state.Yaw = _yawRad;
                _state.Pitch = _pitchRad;
            }

            // Visual transform interpolates position only (120 Hz sim -> display refresh rate)
            float alpha = Time.fixedDeltaTime > 1e-6f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;
            transform.position = _controlLocked ? _currSimPos : Vector3.Lerp(_prevSimPos, _currSimPos, alpha);

            UpdateCameraRig();

            if (visualRig != null)
            {
                visualRig.UpdateRig(
                    in _state,
                    _dualMass,
                    activeProfile,
                    _cachedModifiers.ModelTurnRateRadPerSec,
                    _isFirstPerson,
                    Time.deltaTime);
            }
        }

        private void FixedUpdate()
        {
            if (_isPaused || _controlLocked)
            {
                ClearPendingInputs();
                return;
            }

            if (Time.fixedDeltaTime != KinetaPhysics.FixedTimestep)
                Time.fixedDeltaTime = KinetaPhysics.FixedTimestep;

            _prevSimPos = _currSimPos;

            _state.Yaw = _yawRad;
            _state.Pitch = _pitchRad;

            MovementInput input = ReadMovementInput();
            ArenaGeometry arena = arenaProvider != null ? arenaProvider.Geometry : new ArenaGeometry();
            _cachedModifiers = activeProfile != null ? activeProfile.ComputeModifiers() : PhysicsModifiers.Default;

            float dt = Time.fixedDeltaTime;
            MovementEvents moveEvents = KinetaPhysics.Step(ref _state, in input, arena, dt, in _cachedModifiers);

            DualMassSettings dmSettings = BuildDualMassSettings();
            DualMassEvents dmEvents = _dualMass.Step(ref _state, in input, in moveEvents, in dmSettings, dt);

            _currSimPos = _state.Position;

            // Fire silent, FMOD-ready C# gameplay transition events + visual secondary-motion impulses
            if (moveEvents.Jumped)
            {
                GameplayAudioEvents.RaiseJumped(_state.Position, HorizontalSpeed);
                if (visualRig != null)
                    visualRig.NotifyJumpImpulse(dmEvents.SlamBounceTriggered, dmEvents.SlamBounceStrength);
            }
            if (moveEvents.Landed)
            {
                GameplayAudioEvents.RaiseLanded(_state.Position, moveEvents.ImpactSpeed);
                if (visualRig != null)
                    visualRig.NotifyLandImpulse(moveEvents.ImpactSpeed);
            }
            if (moveEvents.SprintStarted)
            {
                GameplayAudioEvents.RaiseSprintStarted(_state.Position);
                if (visualRig != null)
                    visualRig.NotifySprintChanged(true);
            }
            if (moveEvents.SprintStopped)
            {
                GameplayAudioEvents.RaiseSprintStopped(_state.Position);
                if (visualRig != null)
                    visualRig.NotifySprintChanged(false);
            }
            if (moveEvents.WallRunStarted)
                GameplayAudioEvents.RaiseWallRunStarted(_state.Position, _state.WallSide);
            if (moveEvents.WallJumped)
                GameplayAudioEvents.RaiseWallKicked(_state.Position, _state.WallSide);
            if (moveEvents.PoleSlingshot)
                GameplayAudioEvents.RaisePoleLaunched(_state.Position, _state.LastPoleId);
            if (dmEvents.InertiaWhipTriggered)
            {
                GameplayAudioEvents.RaiseInertiaWhipped(_state.Position);
                if (visualRig != null)
                {
                    Vector3 r = KinetaPhysics.RightFromYaw(_state.Yaw);
                    float latSign = Vector3.Dot(_state.Velocity, r) >= 0f ? 1f : -1f;
                    visualRig.NotifyInertiaWhip(latSign);
                }
            }
            if (dmEvents.SlamBounceTriggered)
                GameplayAudioEvents.RaiseSlamBounced(_state.Position, moveEvents.ImpactSpeed);

            if (moveEvents.Landed && moveEvents.ImpactSpeed >= DualMassSystem.SlamImpactMinSpeed && visualRig != null)
            {
                visualRig.NotifySlamImpact(moveEvents.ImpactSpeed);
                Color accent = activeProfile != null ? activeProfile.accentColor : Color.yellow;
                visualRig.TriggerSlamShockwave(_state.Position, accent);
            }

            if (dmEvents.SlamBounceTriggered)
            {
                ShowTechnique("SLAM-BOUNCE!");
                if (visualRig != null)
                {
                    Color accent = activeProfile != null ? activeProfile.accentColor : Color.yellow;
                    visualRig.TriggerSlamShockwave(_state.Position, accent);
                }
            }
            else if (dmEvents.InertiaWhipTriggered)
            {
                _state.FovPulse = Mathf.Max(_state.FovPulse, 6.5f);
                ShowTechnique("INERTIA WHIP!");
            }
            else if (moveEvents.PoleSlingshot)
            {
                ShowTechnique("POLE SLINGSHOT!");
            }
            else if (moveEvents.WallJumped)
            {
                ShowTechnique("WALL-KICK!");
            }

            PhysicsStepped?.Invoke(_state, moveEvents, dmEvents, dt);
        }

        private void LateUpdate()
        {
            // Keep camera pivot locked to the latest raw mouse look before Cinemachine resolves
            UpdateCameraRig();
        }

        private MovementInput ReadMovementInput()
        {
            Keyboard kb = Keyboard.current;
            float fwd = 0f;
            float right = 0f;
            bool jumpHeld = false;
            bool crouchHeld = false;
            bool sprintHeld = false;
            bool leanLeft = false;
            bool leanRight = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed) fwd += 1f;
                if (kb.sKey.isPressed) fwd -= 1f;
                if (kb.dKey.isPressed) right += 1f;
                if (kb.aKey.isPressed) right -= 1f;
                jumpHeld = kb.spaceKey.isPressed;
                crouchHeld = kb.cKey.isPressed || kb.leftCtrlKey.isPressed;
                sprintHeld = kb.leftShiftKey.isPressed;
                leanLeft = kb.qKey.isPressed;
                leanRight = kb.eKey.isPressed;
            }

            MovementInput input = new MovementInput
            {
                Forward = fwd,
                Right = right,
                JumpHeld = jumpHeld,
                JumpJustPressed = _pendingJumpPress,
                CrouchHeld = crouchHeld,
                CrouchJustPressed = _pendingCrouchPress,
                SprintHeld = sprintHeld,
                LeanLeft = leanLeft,
                LeanRight = leanRight,
                InteractJustPressed = _pendingInteractPress
            };

            ClearPendingInputs();
            return input;
        }

        private void ClearPendingInputs()
        {
            _pendingJumpPress = false;
            _pendingCrouchPress = false;
            _pendingInteractPress = false;
        }

        private void ApplyCameraMode(bool firstPerson)
        {
            _isFirstPerson = firstPerson;
            if (thirdPersonCamera != null)
                thirdPersonCamera.Priority = firstPerson ? 10 : 20;
            if (firstPersonCamera != null)
                firstPersonCamera.Priority = firstPerson ? 20 : 10;

            if (mainCamera != null)
            {
                int fpHiddenBit = 1 << VrmCharacterRig.FirstPersonHiddenLayer;
                if (firstPerson)
                    mainCamera.cullingMask &= ~fpHiddenBit;
                else
                    mainCamera.cullingMask |= fpHiddenBit;
            }

            if (visualRig != null)
                visualRig.SetFirstPersonHeadHidden(firstPerson);
        }

        private void UpdateCameraRig()
        {
            Vector3 right = KinetaPhysics.RightFromYaw(_yawRad);
            Vector3 leanWorldOffset = right * _state.LeanOffset;

            if (cameraPivot != null)
            {
                // Keep 3rd-person camera pivot cleanly elevated during crouch/slide and upward pitch so the boom never clips into the floor
                float basePivotY = Mathf.Max(_state.EyeHeight, _state.IsCrouching || _state.IsSliding ? 1.18f : _state.EyeHeight);
                float estCamDrop = Mathf.Max(0f, Mathf.Sin(_pitchRad) * 3.6f);
                float minFloorClearance = 0.45f;
                float requiredPivotY = estCamDrop + minFloorClearance;
                float finalPivotY = _state.Grounded ? Mathf.Max(basePivotY, requiredPivotY) : basePivotY;

                cameraPivot.position = transform.position + new Vector3(0f, finalPivotY, 0f) + leanWorldOffset;
                cameraPivot.rotation = Quaternion.Euler(-_pitchRad * Mathf.Rad2Deg, _yawRad * Mathf.Rad2Deg, 0f);
            }

            if (firstPersonAnchor != null)
            {
                Vector3 fwdHoriz = KinetaPhysics.ForwardFromYaw(_yawRad);
                Vector3 rawSway = _dualMass.UpperBody.Offset * firstPersonSwayScale;
                // Keep 1st-person inertia sway strictly lateral/vertical and clamped, with forward neck clearance so Dual-Mass bounce never clips head/neck
                float latSway = Mathf.Clamp(Vector3.Dot(rawSway, right), -0.035f, 0.035f);
                float vertSway = Mathf.Clamp(rawSway.y, -0.035f, 0.035f);
                Vector3 clampedSway = right * latSway + Vector3.up * vertSway;
                Vector3 forwardClearance = fwdHoriz * 0.20f;

                firstPersonAnchor.position = transform.position + new Vector3(0f, _state.EyeHeight, 0f) + leanWorldOffset + forwardClearance + clampedSway;
                firstPersonAnchor.rotation = Quaternion.Euler(-_pitchRad * Mathf.Rad2Deg, _yawRad * Mathf.Rad2Deg, 0f);
            }

            float aspect = mainCamera != null && mainCamera.aspect > 0.1f ? mainCamera.aspect : (16f / 9f);
            float rawFovBoost = _state.SprintBlend * KinetaPhysics.SprintFovBoostMax + _state.FovPulse;
            float fovBoost = _isFirstPerson ? rawFovBoost : rawFovBoost * thirdPersonFovBoostScale;
            float targetHFov = Mathf.Clamp(horizontalFov + fovBoost, 90f, 126f);
            float targetVFov = Camera.HorizontalToVerticalFieldOfView(targetHFov, aspect);

            if (thirdPersonCamera != null)
            {
                LensSettings lens = thirdPersonCamera.Lens;
                lens.FieldOfView = targetVFov;
                lens.Dutch = _state.CameraRollDeg;
                thirdPersonCamera.Lens = lens;
            }

            if (firstPersonCamera != null)
            {
                LensSettings lens = firstPersonCamera.Lens;
                lens.FieldOfView = targetVFov;
                lens.Dutch = _state.CameraRollDeg;
                firstPersonCamera.Lens = lens;
            }
        }

        private DualMassSettings BuildDualMassSettings()
        {
            if (activeProfile == null)
                return DualMassSettings.UnmodifiedZeroFeedback;

            return new DualMassSettings
            {
                UpperTorsoMass = activeProfile.upperTorsoMass,
                GlutealMass = activeProfile.glutealMass,
                Stiffness = activeProfile.stiffness,
                DampingRatio = activeProfile.dampingRatio,
                FeedbackStrength = activeProfile.feedbackStrength
            };
        }

        private void SyncProfileIndex()
        {
            if (availableProfiles == null || activeProfile == null) return;
            for (int i = 0; i < availableProfiles.Length; i++)
            {
                if (availableProfiles[i] == activeProfile)
                {
                    _profileIndex = i;
                    return;
                }
            }
        }

        private void ShowTechnique(string label)
        {
            _lastTechniqueBanner = label;
            _techniqueBannerTimer = 1.15f;
            TechniqueTriggered?.Invoke(label);
        }
    }
}
