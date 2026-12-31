using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    /// <summary>
    /// 120 Hz fixed-timestep player controller driving KinetaPhysics + DualMassSystem,
    /// smooth 360-degree free-orbit third-person Cinemachine camera + V realistic forehead-anchored
    /// first-person POV with persistent FOV setting, and live character profile swapping.
    /// </summary>
    [DefaultExecutionOrder(-20)]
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
        [Range(60f, 115f)] [SerializeField] private float firstPersonFov = 95f;
        [SerializeField] private float thirdPersonFovBoostScale = 0.55f;
        [SerializeField] private float firstPersonSwayScale = 0.055f;
        [SerializeField] private float thirdPersonFollowSmoothXZ = 18f;
        [SerializeField] private float thirdPersonFollowSmoothY = 14f;
        [SerializeField] private float thirdPersonOrbitSmooth = 22f;

        // Micro ground-vibration camera shake / rebound punch (Slam-Bounce tactile feel)
        private float _vibTime;
        private float _vibDuration;
        private float _vibAmplitude;
        private float _vibRebound;
        private float _vibSeed;
        private float _fovBreathPhase;
        private float _whipRollPulse;
        private float _smoothedDutchDeg;
        private bool _dynamicCameraRollEnabled = true;

        private PlayerPhysicsState _state;
        private readonly DualMassSystem _dualMass = new DualMassSystem();
        private PhysicsModifiers _cachedModifiers = PhysicsModifiers.Default;

        private Vector3 _prevSimPos;
        private Vector3 _currSimPos;

        private float _yawRad;
        private float _pitchRad;

        private Vector3 _tpSmoothedPivotPos;
        private Quaternion _tpSmoothedPivotRot = Quaternion.identity;
        private bool _tpCameraInitialized;

        private bool _isFirstPerson;
        private bool _isPaused;
        private bool _controlLocked;
        private int _profileIndex;
        private CharacterPhysicsProfile _stagedDateProfile;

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
        public CharacterCastRigManager CastRigManager => castRigManager;
        public bool IsFirstPerson => _isFirstPerson;
        public bool IsPaused => _isPaused;
        public bool IsControlLocked => _controlLocked;
        public string LastTechniqueBanner => _techniqueBannerTimer > 0f ? _lastTechniqueBanner : string.Empty;
        public float TechniqueBannerAlpha => Mathf.Clamp01(_techniqueBannerTimer / 0.35f);
        public float HorizontalSpeed => KinetaPhysics.HorizontalSpeed(_state.Velocity);
        public float FirstPersonFov => firstPersonFov;
        public float MouseSensitivity => mouseSensitivity;

        public void SetFirstPersonFov(float fov)
        {
            firstPersonFov = Mathf.Clamp(fov, SaveDataManager.MinFirstPersonFov, SaveDataManager.MaxFirstPersonFov);
            SaveDataManager.SetFirstPersonFov(firstPersonFov);
            UpdateCameraLenses();
        }

        public void SetMouseSensitivity(float sens)
        {
            mouseSensitivity = Mathf.Clamp(sens, SaveDataManager.MinMouseSensitivity, SaveDataManager.MaxMouseSensitivity);
            SaveDataManager.SetMouseSensitivity(mouseSensitivity);
        }

        /// <summary>
        /// Triggers a crisp, tactile, restrained ground-vibration micro-shake and vertical rebound punch
        /// scaled proportionally to impact velocity and character GluteMass.
        /// </summary>
        public void TriggerImpactVibration(float impactSpeed, float glutealMass, bool isSlamBounce)
        {
            float speedScale = Mathf.Clamp01(Mathf.InverseLerp(8f, 24f, impactSpeed));
            float massScale = Mathf.Lerp(0.55f, 1.30f, Mathf.Clamp01((glutealMass - 0.5f) / 1.5f));
            float typeBoost = isSlamBounce ? 1.0f : 0.62f;
            float amp = (0.022f + 0.045f * speedScale) * massScale * typeBoost;
            float rebound = (0.032f + 0.055f * speedScale) * massScale * (isSlamBounce ? 1.15f : 0.72f);

            if (amp >= _vibAmplitude * 0.65f)
            {
                _vibTime = 0f;
                _vibDuration = isSlamBounce ? 0.22f : 0.16f;
                _vibAmplitude = Mathf.Clamp(amp, 0.015f, 0.095f);
                _vibRebound = Mathf.Clamp(rebound, 0.02f, 0.12f);
                _vibSeed = UnityEngine.Random.Range(0f, 100f);
            }
        }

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

            EnsureCameraRigReferences();

            if (activeProfile == null && availableProfiles != null && availableProfiles.Length > 0)
                activeProfile = availableProfiles[0];

            if (castRigManager == null)
                castRigManager = GetComponent<CharacterCastRigManager>();

            firstPersonFov = SaveDataManager.GetFirstPersonFov();
            mouseSensitivity = SaveDataManager.GetMouseSensitivity();
            _dynamicCameraRollEnabled = SaveDataManager.GetDynamicCameraRollEnabled();
            SaveDataManager.SettingsChanged += OnSavedSettingsChanged;

            ConfigureCinemachineDefaults();

            SyncProfileIndex();
            ActivateCastRigForCurrentProfile();
            ResetToSpawn();
            ApplyCameraMode(false);
            SetPaused(false);
        }

        private void OnDestroy()
        {
            SaveDataManager.SettingsChanged -= OnSavedSettingsChanged;
        }

        private void OnSavedSettingsChanged()
        {
            firstPersonFov = SaveDataManager.GetFirstPersonFov();
            mouseSensitivity = SaveDataManager.GetMouseSensitivity();
            _dynamicCameraRollEnabled = SaveDataManager.GetDynamicCameraRollEnabled();
            UpdateCameraLenses();
        }

        private void EnsureCameraRigReferences()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            if (cameraPivot == null)
                cameraPivot = transform.Find("CameraPivot");

            if (firstPersonAnchor == null)
                firstPersonAnchor = transform.Find("FirstPersonAnchor");

            if (thirdPersonCamera == null || firstPersonCamera == null)
            {
                foreach (CinemachineCamera cm in FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
                {
                    if (cm == null) continue;
                    if (thirdPersonCamera == null && cm.name.IndexOf("ThirdPerson", StringComparison.OrdinalIgnoreCase) >= 0)
                        thirdPersonCamera = cm;
                    else if (firstPersonCamera == null && cm.name.IndexOf("FirstPerson", StringComparison.OrdinalIgnoreCase) >= 0)
                        firstPersonCamera = cm;
                }
            }

            if (thirdPersonCamera != null && cameraPivot != null)
            {
                if (thirdPersonCamera.Follow == null)
                    thirdPersonCamera.Follow = cameraPivot;
                if (thirdPersonCamera.LookAt == cameraPivot)
                    thirdPersonCamera.LookAt = null;
            }

            if (firstPersonCamera != null && firstPersonAnchor != null)
            {
                if (firstPersonCamera.Follow == null)
                    firstPersonCamera.Follow = firstPersonAnchor;
                firstPersonCamera.LookAt = null;
            }
        }

        private void ConfigureCinemachineDefaults()
        {
            if (thirdPersonCamera != null)
            {
                LensSettings lens = thirdPersonCamera.Lens;
                lens.NearClipPlane = 0.06f;
                thirdPersonCamera.Lens = lens;

                var tpf = thirdPersonCamera.GetComponent<CinemachineThirdPersonFollow>();
                if (tpf != null)
                {
                    tpf.Damping = new Vector3(0.08f, 0.12f, 0.08f);
                }
            }

            if (firstPersonCamera != null)
            {
                LensSettings lens = firstPersonCamera.Lens;
                lens.NearClipPlane = 0.06f;
                firstPersonCamera.Lens = lens;
            }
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
            _tpCameraInitialized = false;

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
            _stagedDateProfile = null;
            activeProfile = profile;
            SyncProfileIndex();
            _cachedModifiers = activeProfile.ComputeModifiers();

            DualMassSettings dmSettings = BuildDualMassSettings();
            _dualMass.Reset(_state.Velocity, _state.Grounded, in dmSettings);

            float preservedBodyYawDeg = (!_isFirstPerson && visualRig != null) ? visualRig.CurrentModelYawDeg : (_yawRad * Mathf.Rad2Deg);
            ActivateCastRigForCurrentProfile(preservedBodyYawDeg);

            if (visualRig != null)
            {
                visualRig.ApplyProfile(activeProfile, preservedBodyYawDeg);
                visualRig.SetFirstPersonHeadHidden(_isFirstPerson);
            }

            ProfileChanged?.Invoke(activeProfile);
            ShowTechnique($"{activeProfile.displayName.ToUpperInvariant()} · {activeProfile.GetDistributionLabel().ToUpperInvariant()}");
        }

        private void ActivateCastRigForCurrentProfile(float? overrideBodyYawDeg = null)
        {
            if (castRigManager == null) return;
            float targetBodyYaw = overrideBodyYawDeg ?? (_yawRad * Mathf.Rad2Deg);
            VrmCharacterRig switched = castRigManager.ActivateForProfile(activeProfile, targetBodyYaw, _isFirstPerson);
            if (switched != null)
                visualRig = switched;
        }

        /// <summary>
        /// Stages the specified heroine's VRM rig cleanly (deactivating any other active cast rig)
        /// for Date Scene handoff without leaving ghost models behind.
        /// </summary>
        public VrmCharacterRig StageHeroineRig(string characterId)
        {
            if (castRigManager == null)
                return visualRig as VrmCharacterRig;

            float targetBodyYaw = visualRig != null ? visualRig.CurrentModelYawDeg : (_yawRad * Mathf.Rad2Deg);
            VrmCharacterRig staged = castRigManager.ActivateByCharacterId(characterId, targetBodyYaw, false, out CharacterPhysicsProfile matchedProfile);
            if (staged != null)
            {
                visualRig = staged;
                _stagedDateProfile = matchedProfile;
            }
            return staged;
        }

        /// <summary>
        /// Restores the active gameplay profile's VRM rig cleanly after a Date Scene if a different heroine was staged.
        /// </summary>
        public void RestoreActiveProfileRig()
        {
            _stagedDateProfile = null;
            float targetBodyYaw = visualRig != null ? visualRig.CurrentModelYawDeg : (_yawRad * Mathf.Rad2Deg);
            ActivateCastRigForCurrentProfile(targetBodyYaw);
            if (visualRig != null && activeProfile != null)
            {
                visualRig.ApplyProfile(activeProfile, targetBodyYaw);
                visualRig.SetFirstPersonHeadHidden(_isFirstPerson);
            }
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
                // Pause / cursor lock toggle (ignore clicks over interactive Pause UI like the FOV slider!)
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    SetPaused(!_isPaused);
                }
                else if (_isPaused && mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                    if (!overUi)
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

            // Mouse orbit / look input applied immediately in Update (camera follow & orbit smooth in LateUpdate)
            if (!_controlLocked && !_isPaused && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float degPerCount = mouseSensitivity * 0.022f;
                _yawRad += delta.x * degPerCount * Mathf.Deg2Rad;
                float minPitch = _isFirstPerson ? -89f : -72f;
                float maxPitch = _isFirstPerson ? 89f : 78f;
                _pitchRad = Mathf.Clamp(
                    _pitchRad + delta.y * degPerCount * Mathf.Deg2Rad,
                    minPitch * Mathf.Deg2Rad,
                    maxPitch * Mathf.Deg2Rad);

                _state.Yaw = _yawRad;
                _state.Pitch = _pitchRad;
            }

            // Visual transform interpolates position only (120 Hz sim -> display refresh rate)
            float alpha = Time.fixedDeltaTime > 1e-6f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;
            transform.position = _controlLocked ? _currSimPos : Vector3.Lerp(_prevSimPos, _currSimPos, alpha);

            if (visualRig != null)
            {
                CharacterPhysicsProfile rigProfile = _stagedDateProfile != null ? _stagedDateProfile : activeProfile;
                visualRig.UpdateRig(
                    in _state,
                    _dualMass,
                    rigProfile,
                    _cachedModifiers.ModelTurnRateRadPerSec,
                    _isFirstPerson,
                    Time.deltaTime);
            }
        }

        private void LateUpdate()
        {
            // Runs at execution order -20: AFTER VrmCharacterRig.LateUpdate (-50) poses Head/Eye bones,
            // and BEFORE CinemachineBrain.LateUpdate (0) samples CameraPivot / FirstPersonAnchor!
            UpdateCameraRig();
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
            {
                GameplayAudioEvents.RaisePoleLaunched(_state.Position, _state.LastPoleId);
                if (visualRig != null)
                    visualRig.NotifyPoleLaunch(KinetaPhysics.HorizontalSpeed(_state.Velocity));
            }
            if (dmEvents.InertiaWhipTriggered)
            {
                GameplayAudioEvents.RaiseInertiaWhipped(_state.Position);
                Vector3 r = KinetaPhysics.RightFromYaw(_state.Yaw);
                float latSign = Vector3.Dot(_state.Velocity, r) >= 0f ? 1f : -1f;
                _whipRollPulse = Mathf.Clamp(latSign * 4.8f, -5.5f, 5.5f);
                if (visualRig != null)
                    visualRig.NotifyInertiaWhip(latSign);
            }
            if (dmEvents.SlamBounceTriggered)
                GameplayAudioEvents.RaiseSlamBounced(_state.Position, moveEvents.ImpactSpeed);

            if (moveEvents.Landed && moveEvents.ImpactSpeed >= DualMassSystem.SlamImpactMinSpeed && visualRig != null)
            {
                visualRig.NotifySlamImpact(moveEvents.ImpactSpeed);
                float gMass = activeProfile != null ? activeProfile.glutealMass : 1.0f;
                TriggerImpactVibration(moveEvents.ImpactSpeed, gMass, isSlamBounce: false);
            }

            if (dmEvents.SlamBounceTriggered)
            {
                ShowTechnique("SLAM-BOUNCE!");
                float gMass = activeProfile != null ? activeProfile.glutealMass : 1.0f;
                float effSpeed = Mathf.Max(moveEvents.ImpactSpeed, 15.5f);
                TriggerImpactVibration(effSpeed, gMass, isSlamBounce: true);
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
            EnsureCameraRigReferences();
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

            UpdateCameraRig();
        }

        private void UpdateCameraRig()
        {
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            Vector3 right = KinetaPhysics.RightFromYaw(_yawRad);
            Vector3 fwdHoriz = KinetaPhysics.ForwardFromYaw(_yawRad);
            Vector3 leanWorldOffset = right * _state.LeanOffset;
            Quaternion targetLookRot = Quaternion.Euler(-_pitchRad * Mathf.Rad2Deg, _yawRad * Mathf.Rad2Deg, 0f);

            // Micro ground-vibration & rebound camera offset (subtle, damped, tactile)
            Vector3 vibWorldOffset = Vector3.zero;
            float vibPitchDeg = 0f;
            if (_vibDuration > 0f && _vibTime < _vibDuration)
            {
                _vibTime += dt;
                float u = Mathf.Clamp01(_vibTime / _vibDuration);
                float env = Mathf.Pow(1f - u, 2.2f);
                // Crisp downward dip then soft elastic upward rebound
                float dipWave = -Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 3.8f) + Mathf.Sin(u * Mathf.PI * 2.1f) * 0.25f * env;
                float microX = Mathf.Sin((u * 34f) + _vibSeed) * _vibAmplitude * 0.45f * env;
                float microY = (dipWave * _vibRebound) + Mathf.Cos((u * 42f) + _vibSeed * 1.3f) * _vibAmplitude * 0.55f * env;
                vibWorldOffset = right * microX + Vector3.up * microY;
                vibPitchDeg = dipWave * _vibRebound * 10.5f;
                if (_vibTime >= _vibDuration)
                    _vibAmplitude = 0f;
            }

            Quaternion vibRot = Quaternion.Euler(vibPitchDeg, 0f, 0f);

            // 1. Smooth 360-degree Free-Orbit Third-Person Pivot
            if (cameraPivot != null)
            {
                // Keep 3rd-person pivot elevated cleanly during slide/crouch and low-angle orbits so the camera never clips the floor
                float basePivotY = Mathf.Max(_state.EyeHeight * 0.94f, _state.IsCrouching || _state.IsSliding ? 1.15f : _state.EyeHeight * 0.94f);
                float estCamDrop = Mathf.Max(0f, Mathf.Sin(_pitchRad) * 3.55f);
                float requiredPivotY = estCamDrop + 0.48f;
                float finalPivotY = _state.Grounded ? Mathf.Max(basePivotY, requiredPivotY) : basePivotY;

                Vector3 targetPivotPos = transform.position + new Vector3(0f, finalPivotY, 0f) + leanWorldOffset;
                if (!_tpCameraInitialized)
                {
                    _tpSmoothedPivotPos = targetPivotPos;
                    _tpSmoothedPivotRot = targetLookRot;
                    _tpCameraInitialized = true;
                }
                else
                {
                    float txz = 1f - Mathf.Exp(-thirdPersonFollowSmoothXZ * dt);
                    float ty = 1f - Mathf.Exp(-thirdPersonFollowSmoothY * dt);
                    float trot = 1f - Mathf.Exp(-thirdPersonOrbitSmooth * dt);
                    _tpSmoothedPivotPos = new Vector3(
                        Mathf.Lerp(_tpSmoothedPivotPos.x, targetPivotPos.x, txz),
                        Mathf.Lerp(_tpSmoothedPivotPos.y, targetPivotPos.y, ty),
                        Mathf.Lerp(_tpSmoothedPivotPos.z, targetPivotPos.z, txz));
                    _tpSmoothedPivotRot = Quaternion.Slerp(_tpSmoothedPivotRot, targetLookRot, trot);
                }

                cameraPivot.position = _tpSmoothedPivotPos + vibWorldOffset;
                cameraPivot.rotation = _tpSmoothedPivotRot * vibRot;
            }

            // 2. Forehead-Anchored First-Person Anchor (re-bound live to active heroine's head height on 4-heroine swap,
            //    raw unsmoothed mouse look + clamped Dual-Mass inertia sway + forward clearance)
            //    Gracefully suppress shake/roll in First-Person when Dynamic Camera Motion is off for comfort.
            if (firstPersonAnchor != null)
            {
                Vector3 rawSway = _dualMass.UpperBody.Offset * firstPersonSwayScale;
                float latSway = Mathf.Clamp(Vector3.Dot(rawSway, right), -0.035f, 0.035f);
                float vertSway = Mathf.Clamp(rawSway.y, -0.035f, 0.035f);
                Vector3 clampedSway = right * latSway + Vector3.up * vertSway;
                Vector3 forwardClearance = fwdHoriz * 0.20f;
                float fpVibScale = _dynamicCameraRollEnabled ? 0.35f : 0f;

                float anchorY = transform.position.y + _state.EyeHeight;
                if (visualRig != null && visualRig.TryGetFirstPersonEyeAnchor(out Vector3 fpForeheadPos, out _, out _))
                {
                    float relY = fpForeheadPos.y - transform.position.y;
                    if (relY >= 0.45f && relY <= 2.15f)
                        anchorY = fpForeheadPos.y;
                }

                firstPersonAnchor.position = new Vector3(transform.position.x, anchorY, transform.position.z) + leanWorldOffset + forwardClearance + clampedSway + vibWorldOffset * fpVibScale;
                firstPersonAnchor.rotation = targetLookRot * (_dynamicCameraRollEnabled ? Quaternion.Slerp(Quaternion.identity, vibRot, 0.35f) : Quaternion.identity);
            }

            UpdateCameraLenses();
        }

        private void UpdateCameraLenses()
        {
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            float aspect = mainCamera != null && mainCamera.aspect > 0.1f ? mainCamera.aspect : (16f / 9f);
            float speed = HorizontalSpeed;
            float highSpeedNorm = Mathf.InverseLerp(18f, 30f, speed);
            _fovBreathPhase += dt * Mathf.Lerp(1.6f, 2.8f, highSpeedNorm);
            float organicBreath = highSpeedNorm > 0.01f
                ? (Mathf.Sin(_fovBreathPhase) * 0.65f + 1.85f) * highSpeedNorm
                : 0f;

            // Subtle dynamic Dutch angle roll (softly capped to ±5.5 deg) during Wall-Runs & hard Inertia Whips!
            // Gracefully disabled in First-Person for motion comfort, and toggleable via Smartphone Settings.
            _whipRollPulse = Mathf.Lerp(_whipRollPulse, 0f, 1f - Mathf.Exp(-7.5f * dt));
            float wallDutch = _state.IsWallRunning ? Mathf.Clamp(_state.WallSide * 4.4f, -4.5f, 4.5f) : 0f;
            float rawDutch = Mathf.Clamp(wallDutch + _whipRollPulse + Mathf.Clamp(_state.CameraRollDeg * 0.35f, -3.5f, 3.5f), -5.5f, 5.5f);
            float targetTpDutch = _dynamicCameraRollEnabled ? rawDutch : 0f;
            _smoothedDutchDeg = Mathf.Lerp(_smoothedDutchDeg, targetTpDutch, 1f - Mathf.Exp(-10f * dt));

            float rawFovBoost = _state.SprintBlend * KinetaPhysics.SprintFovBoostMax + _state.FovPulse + organicBreath;
            float tpHFov = Mathf.Clamp(horizontalFov + rawFovBoost * thirdPersonFovBoostScale, 88f, 122f);
            float fpHFov = Mathf.Clamp(firstPersonFov + rawFovBoost * 0.85f, 60f, 126f);

            float tpVFov = Camera.HorizontalToVerticalFieldOfView(tpHFov, aspect);
            float fpVFov = Camera.HorizontalToVerticalFieldOfView(fpHFov, aspect);

            if (thirdPersonCamera != null)
            {
                LensSettings lens = thirdPersonCamera.Lens;
                lens.FieldOfView = tpVFov;
                lens.Dutch = _smoothedDutchDeg;
                thirdPersonCamera.Lens = lens;
            }

            if (firstPersonCamera != null)
            {
                LensSettings lens = firstPersonCamera.Lens;
                lens.FieldOfView = fpVFov;
                // Keep First-Person completely horizon-level (0 Dutch) for clean comfort!
                lens.Dutch = 0f;
                firstPersonCamera.Lens = lens;
            }
        }

        private DualMassSettings BuildDualMassSettings()
        {
            if (activeProfile == null)
                return DualMassSettings.UnmodifiedZeroFeedback;

            return activeProfile.ToDualMassSettings();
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
