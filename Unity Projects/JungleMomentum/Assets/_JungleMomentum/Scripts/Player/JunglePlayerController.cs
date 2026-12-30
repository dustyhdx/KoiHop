using System;
using UnityEngine;
using UnityEngine.InputSystem;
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
        [SerializeField] private GreyboxProxyRig proxyRig;

        [Header("Camera Rig")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Transform firstPersonAnchor;
        [SerializeField] private CinemachineCamera thirdPersonCamera;
        [SerializeField] private CinemachineCamera firstPersonCamera;

        [Header("Input & Camera Settings")]
        [Range(0.3f, 6.0f)] [SerializeField] private float mouseSensitivity = 1.8f;
        [Range(90f, 115f)] [SerializeField] private float horizontalFov = 103f;
        [SerializeField] private float thirdPersonDashFovScale = 0.45f;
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
        private int _profileIndex;

        // Edge-triggered inputs captured in Update() and consumed on the next 120 Hz FixedUpdate()
        private bool _pendingJumpPress;
        private bool _pendingCrouchPress;
        private bool _pendingDashPress;
        private bool _pendingInteractPress;

        // Latest events for HUD & audio hooks
        private string _lastTechniqueBanner = string.Empty;
        private float _techniqueBannerTimer;

        public PlayerPhysicsState State => _state;
        public DualMassSystem DualMass => _dualMass;
        public CharacterPhysicsProfile ActiveProfile => activeProfile;
        public bool IsFirstPerson => _isFirstPerson;
        public bool IsPaused => _isPaused;
        public string LastTechniqueBanner => _techniqueBannerTimer > 0f ? _lastTechniqueBanner : string.Empty;
        public float TechniqueBannerAlpha => Mathf.Clamp01(_techniqueBannerTimer / 0.35f);
        public float HorizontalSpeed => KinetaPhysics.HorizontalSpeed(_state.Velocity);

        public event Action<CharacterPhysicsProfile> ProfileChanged;
        public event Action<string> TechniqueTriggered;

        private void Awake()
        {
            Time.fixedDeltaTime = KinetaPhysics.FixedTimestep;

            if (arenaProvider == null)
                arenaProvider = FindAnyObjectByType<ArenaGeometryProvider>();

            if (mainCamera == null)
                mainCamera = Camera.main;

            if (activeProfile == null && availableProfiles != null && availableProfiles.Length > 0)
                activeProfile = availableProfiles[0];

            SyncProfileIndex();
            ResetToSpawn();
            ApplyCameraMode(false);
            SetPaused(false);
        }

        public void ConfigureReferences(
            ArenaGeometryProvider provider,
            CharacterPhysicsProfile defaultProfile,
            CharacterPhysicsProfile[] profiles,
            GreyboxProxyRig rig,
            Camera cam,
            Transform camPivot,
            Transform fpAnchor,
            CinemachineCamera thirdCam,
            CinemachineCamera firstCam)
        {
            arenaProvider = provider;
            activeProfile = defaultProfile;
            availableProfiles = profiles;
            proxyRig = rig;
            mainCamera = cam;
            cameraPivot = camPivot;
            firstPersonAnchor = fpAnchor;
            thirdPersonCamera = thirdCam;
            firstPersonCamera = firstCam;
        }

        public void ResetToSpawn()
        {
            Vector3 spawnPos = arenaProvider != null ? arenaProvider.SpawnPosition : new Vector3(0f, 0f, -40f);
            float spawnYaw = arenaProvider != null ? arenaProvider.SpawnYawRad : 0f;

            _state = KinetaPhysics.CreateInitialPlayerState(spawnPos, spawnYaw);
            _yawRad = spawnYaw;
            _pitchRad = 0f;
            _prevSimPos = spawnPos;
            _currSimPos = spawnPos;
            transform.position = spawnPos;

            DualMassSettings dmSettings = BuildDualMassSettings();
            _cachedModifiers = activeProfile != null ? activeProfile.ComputeModifiers() : PhysicsModifiers.Default;
            _dualMass.Reset(Vector3.zero, true, in dmSettings);

            if (proxyRig != null && activeProfile != null)
            {
                proxyRig.ApplyProfile(activeProfile, _yawRad * Mathf.Rad2Deg);
                proxyRig.SetFirstPersonHeadHidden(_isFirstPerson);
            }

            ClearPendingInputs();
        }

        public void SelectProfile(CharacterPhysicsProfile profile)
        {
            if (profile == null) return;
            activeProfile = profile;
            SyncProfileIndex();
            _cachedModifiers = activeProfile.ComputeModifiers();

            DualMassSettings dmSettings = BuildDualMassSettings();
            _dualMass.Reset(_state.Velocity, _state.Grounded, in dmSettings);

            if (proxyRig != null)
            {
                proxyRig.ApplyProfile(activeProfile, _yawRad * Mathf.Rad2Deg);
                proxyRig.SetFirstPersonHeadHidden(_isFirstPerson);
            }

            ProfileChanged?.Invoke(activeProfile);
            ShowTechnique($"{activeProfile.displayName.ToUpperInvariant()} · {activeProfile.GetDistributionLabel().ToUpperInvariant()}");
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
            _isPaused = paused;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (_techniqueBannerTimer > 0f)
                _techniqueBannerTimer = Mathf.Max(0f, _techniqueBannerTimer - Time.unscaledDeltaTime);

            // Pause / cursor lock toggle
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                SetPaused(!_isPaused);
            }
            else if (_isPaused && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetPaused(false);
            }

            // Always allow camera toggle, reset, and character swaps while unpaused
            if (!_isPaused && kb != null)
            {
                if (kb.vKey.wasPressedThisFrame)
                    ToggleCameraMode();

                if (kb.rKey.wasPressedThisFrame)
                {
                    ResetToSpawn();
                    ShowTechnique("RESET");
                }

                if (kb.hKey.wasPressedThisFrame)
                {
                    ResetToSpawn();
                    ShowTechnique("HUB SPAWN");
                }

                if (kb.digit1Key.wasPressedThisFrame) SelectProfileByIndex(0);
                else if (kb.digit2Key.wasPressedThisFrame) SelectProfileByIndex(1);
                else if (kb.digit3Key.wasPressedThisFrame) SelectProfileByIndex(2);
                else if (kb.digit4Key.wasPressedThisFrame) SelectProfileByIndex(3);

                // Capture edge inputs in Update so no tap is missed between 120 Hz fixed steps
                if (kb.spaceKey.wasPressedThisFrame) _pendingJumpPress = true;
                if (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame) _pendingCrouchPress = true;
                if (kb.leftShiftKey.wasPressedThisFrame) _pendingDashPress = true;
                if (kb.eKey.wasPressedThisFrame) _pendingInteractPress = true;
            }

            // Raw mouse look applied immediately in Update with ZERO smoothing
            if (!_isPaused && mouse != null)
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
            transform.position = Vector3.Lerp(_prevSimPos, _currSimPos, alpha);

            UpdateCameraRig();

            if (proxyRig != null)
            {
                proxyRig.UpdateRig(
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
            if (_isPaused)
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

            if (dmEvents.SlamBounceTriggered)
            {
                ShowTechnique("SLAM-BOUNCE!");
                if (proxyRig != null)
                {
                    Color accent = activeProfile != null ? activeProfile.accentColor : Color.yellow;
                    proxyRig.TriggerSlamShockwave(_state.Position, accent);
                }
            }
            else if (dmEvents.InertiaWhipTriggered)
            {
                ShowTechnique("INERTIA WHIP!");
            }
            else if (dmEvents.DashCancelTriggered)
            {
                ShowTechnique("DASH-CANCEL!");
            }
            else if (moveEvents.PoleSlingshot)
            {
                ShowTechnique("POLE SLINGSHOT!");
            }
            else if (moveEvents.WallJumped)
            {
                ShowTechnique("WALL-KICK!");
            }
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
                DashJustPressed = _pendingDashPress,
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
            _pendingDashPress = false;
            _pendingInteractPress = false;
        }

        private void ApplyCameraMode(bool firstPerson)
        {
            _isFirstPerson = firstPerson;
            if (thirdPersonCamera != null)
                thirdPersonCamera.Priority = firstPerson ? 10 : 20;
            if (firstPersonCamera != null)
                firstPersonCamera.Priority = firstPerson ? 20 : 10;

            if (proxyRig != null)
                proxyRig.SetFirstPersonHeadHidden(firstPerson);
        }

        private void UpdateCameraRig()
        {
            Vector3 right = KinetaPhysics.RightFromYaw(_yawRad);
            Vector3 leanWorldOffset = right * _state.LeanOffset;

            if (cameraPivot != null)
            {
                cameraPivot.position = transform.position + new Vector3(0f, _state.EyeHeight, 0f) + leanWorldOffset;
                cameraPivot.rotation = Quaternion.Euler(-_pitchRad * Mathf.Rad2Deg, _yawRad * Mathf.Rad2Deg, 0f);
            }

            if (firstPersonAnchor != null)
            {
                Vector3 swayWorld = _dualMass.UpperBody.Offset * firstPersonSwayScale;
                firstPersonAnchor.position = transform.position + new Vector3(0f, _state.EyeHeight, 0f) + leanWorldOffset + swayWorld;
                firstPersonAnchor.rotation = Quaternion.Euler(-_pitchRad * Mathf.Rad2Deg, _yawRad * Mathf.Rad2Deg, 0f);
            }

            float aspect = mainCamera != null && mainCamera.aspect > 0.1f ? mainCamera.aspect : (16f / 9f);
            float fovPulse = _isFirstPerson ? _state.DashFovPulse : _state.DashFovPulse * thirdPersonDashFovScale;
            float targetHFov = Mathf.Clamp(horizontalFov + fovPulse, 90f, 130f);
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
