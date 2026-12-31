using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UniGLTF.SpringBoneJobs;
using UniGLTF.SpringBoneJobs.Blittables;
using UniVRM10;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Binds a UniVRM 1.0 Vrm10Instance + Humanoid rig + SpringBones to JunglePlayerController & DualMassSystem.
    /// Drives natural idle, continuous velocity-driven jump arcs (Rising -> Apex -> Falling -> Landing compression),
    /// aerodynamic slides, seated Slam-Bounce ground-contact compression, curved multi-segment veil cloth sway,
    /// tuned skirt & rear-hair SpringBone constraints, MToon10 _SpringLoad rim feedback,
    /// leak-proof 1st-person head/veil hiding, and VRM 1.0 facial expressions.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class VrmCharacterRig : CharacterVisualRigBase
    {
        public const int FirstPersonHiddenLayer = 7;
        private const int PlayerDefaultLayer = 2;

        [Header("VRM 1.0 Rig")]
        [SerializeField] private Transform yawRoot;
        [SerializeField] private Transform squashStretchPivot;
        [SerializeField] private Vrm10Instance vrmInstance;
        [SerializeField] private Animator humanoidAnimator;

        [Header("First-Person Hidden Renderers (ShadowsOnly + FirstPersonHidden Layer)")]
        [SerializeField] private Renderer[] headAndHairRenderers;

        [Header("Veil / Tail Cloth Bone Chains & VFX")]
        [SerializeField] private Transform[] veilChainBones;
        [SerializeField] private Transform[] tailChainBones;
        [SerializeField] private Transform shockwaveRing;
        [SerializeField] private Renderer shockwaveRenderer;

        private CharacterPhysicsProfile _profile;
        private float _modelYawDeg;
        private float _prevModelYawDeg;
        private float _yawAngVelDeg;
        private float _stridePhase;
        private float _idleTime;
        private float _airTime;
        private float _crouchBlend;
        private float _slideBlend;
        private float _airBlend;
        private float _sprintBlend;
        private float _wallRunBlend;
        private float _stopSettleBlend;
        private float _slamImpactBlend;
        private float _slamImpactHoldTimer;
        private float _slamSquashImpulse;
        private float _reboundStretchPulse;
        private float _landingCompressTimer;
        private float _landingCompressBlend;
        private float _shockwaveTimer;
        private bool _isFirstPerson;
        private bool _isDatePoseMode;
        private bool _isWipeoutFrozen;
        private bool _wasGrounded = true;
        private int _jumpLeadSign = 1; // +1 = left leg leads, -1 = right leg leads

        // Section 3: 2D-on-3D Animation Principles (visual-only anticipation, pose holds, micro eye liveliness)
        private float _sprintAnticLean;
        private float _whipLeanLag;
        private float _poseHoldTimer;
        private float _postHoldSnapBoostTimer;
        private float _poleStretchPulse;
        private float _blinkCountdown = 3.2f;
        private float _blinkPhase;
        private float _impactBlinkTimer;
        private Vector2 _eyeReboundOffsetDeg;
        private Vector2 _eyeReboundVelDeg;
        private Quaternion _lEyeBindRot = Quaternion.identity;
        private Quaternion _rEyeBindRot = Quaternion.identity;
        private VrmExpressionMood _currentMood = VrmExpressionMood.Neutral;
        private float _currentMoodWeight;
        private DateExpressionTag _currentDateExpression = DateExpressionTag.Neutral;
        private float _dateTalkHeadPulse;
        private float _dateGestureSign = 1f;

        // Smooth VRM 1.0 expression blending + Date Scene micro-posture & gaze cues
        private float _targetNeutralW, _currNeutralW;
        private float _targetHappyW, _currHappyW;
        private float _targetAngryW, _currAngryW;
        private float _targetSadW, _currSadW;
        private float _targetRelaxedW, _currRelaxedW;
        private float _targetSurprisedW, _currSurprisedW;
        private float _targetBlushW, _currBlushW;
        private Vector3 _dateHeadEulerTarget;
        private Vector3 _dateHeadEulerCurrent;
        private Vector2 _dateEyeGazeTargetDeg;
        private Vector2 _dateEyeGazeCurrentDeg;
        private bool _hasCustomBlushPreset;
        private ExpressionKey _customBlushKey;
        private SkinnedMeshRenderer _faceMeshRenderer;
        private int _faceBlushBlendShapeIndex = -1;
        private bool _blushLookupDone;
        private VrmLipSyncDriver _lipSyncDriver;

        public DateExpressionTag CurrentDateExpression => _currentDateExpression;
        public Vector3 CurrentDateHeadEuler => _dateHeadEulerCurrent;
        public Vector2 CurrentDateEyeGazeDeg => _dateEyeGazeCurrentDeg;
        public VrmLipSyncDriver LipSyncDriver => EnsureLipSyncDriver();
        public string CharacterId
        {
            get
            {
                if (_profile != null && !string.IsNullOrEmpty(_profile.characterId))
                    return DatingScriptParser.NormalizeCharacterId(_profile.characterId);
                string hint = vrmInstance != null ? vrmInstance.name : gameObject.name;
                string lower = string.IsNullOrEmpty(hint) ? string.Empty : hint.ToLowerInvariant();
                if (lower.Contains("kora")) return "kora";
                if (lower.Contains("vexa")) return "vexa";
                if (lower.Contains("lumi")) return "lumi";
                return "solana";
            }
        }

        // Smoothly slerped live bone rotations so transitions between run, rising, apex, falling, and landing never snap
        private bool _poseInitialized;
        private Vector3 _smoothedHipsPos;
        private Quaternion _smoothedHipsRot;
        private Quaternion _smoothedSpineRot;
        private Quaternion _smoothedChestRot;
        private Quaternion _smoothedUpperChestRot;
        private Quaternion _smoothedNeckRot;
        private Quaternion _smoothedHeadRot;
        private Quaternion _smoothedLUpperArmRot;
        private Quaternion _smoothedRUpperArmRot;
        private Quaternion _smoothedLLowerArmRot;
        private Quaternion _smoothedRLowerArmRot;
        private Quaternion _smoothedLHandRot;
        private Quaternion _smoothedRHandRot;
        private Quaternion _smoothedLUpperLegRot;
        private Quaternion _smoothedRUpperLegRot;
        private Quaternion _smoothedLLowerLegRot;
        private Quaternion _smoothedRLowerLegRot;
        private Quaternion _smoothedLFootRot;
        private Quaternion _smoothedRFootRot;

        // Wrist & finger dynamics
        private float _prevLeftPitchX;
        private float _prevRightPitchX;
        private float _leftWristLag;
        private float _rightWristLag;
        private float _fistBlend;
        private float _squatOpenHandBlend;

        // Cached humanoid bone transforms + bind local poses
        private Transform _hips;
        private Transform _spine;
        private Transform _chest;
        private Transform _upperChest;
        private Transform _neck;
        private Transform _head;
        private Transform _leftShoulder;
        private Transform _rightShoulder;
        private Transform _leftUpperArm;
        private Transform _rightUpperArm;
        private Transform _leftLowerArm;
        private Transform _rightLowerArm;
        private Transform _leftHand;
        private Transform _rightHand;
        private Transform _leftUpperLeg;
        private Transform _rightUpperLeg;
        private Transform _leftLowerLeg;
        private Transform _rightLowerLeg;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private Transform _leftEye;
        private Transform _rightEye;

        // 15 finger bones per hand: [finger 0..4 (Thumb,Index,Middle,Ring,Little) * 3 (Prox,Inter,Distal)]
        private readonly Transform[] _leftFingerBones = new Transform[15];
        private readonly Transform[] _rightFingerBones = new Transform[15];
        private readonly Quaternion[] _leftFingerBinds = new Quaternion[15];
        private readonly Quaternion[] _rightFingerBinds = new Quaternion[15];

        private static readonly HumanBodyBones[] LeftFingerHumanBones =
        {
            HumanBodyBones.LeftThumbProximal,  HumanBodyBones.LeftThumbIntermediate,  HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal,  HumanBodyBones.LeftIndexIntermediate,  HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal,   HumanBodyBones.LeftRingIntermediate,   HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
        };

        private static readonly HumanBodyBones[] RightFingerHumanBones =
        {
            HumanBodyBones.RightThumbProximal,  HumanBodyBones.RightThumbIntermediate,  HumanBodyBones.RightThumbDistal,
            HumanBodyBones.RightIndexProximal,  HumanBodyBones.RightIndexIntermediate,  HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal,   HumanBodyBones.RightRingIntermediate,   HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
        };

        private static readonly float[] FingerCascade = { 1.0f, 0.86f, 1.00f, 1.12f, 1.22f };

        private Vector3 _hipsBindPos;
        private Quaternion _hipsBindRot;
        private Quaternion _spineBindRot;
        private Quaternion _chestBindRot;
        private Quaternion _upperChestBindRot;
        private Quaternion _neckBindRot;
        private Quaternion _headBindRot;
        private Quaternion _lShoulderBindRot;
        private Quaternion _rShoulderBindRot;
        private Quaternion _lUpperArmBindRot;
        private Quaternion _rUpperArmBindRot;
        private Quaternion _lLowerArmBindRot;
        private Quaternion _rLowerArmBindRot;
        private Quaternion _lHandBindRot;
        private Quaternion _rHandBindRot;
        private Quaternion _lUpperLegBindRot;
        private Quaternion _rUpperLegBindRot;
        private Quaternion _lLowerLegBindRot;
        private Quaternion _rLowerLegBindRot;
        private Quaternion _lFootBindRot;
        private Quaternion _rFootBindRot;
        private Quaternion _lFootBindInRoot = Quaternion.identity;
        private Quaternion _rFootBindInRoot = Quaternion.identity;
        private float _footBindRootY = 0.08f;
        private Quaternion[] _veilBindRots;
        private float[] _veilBonePitch;
        private float[] _veilBoneRoll;
        private Quaternion[] _tailBindRots;
        private float[] _tailBonePitch;
        private float[] _tailBoneYaw;
        private bool _bonesCached;
        private bool _springBonesConfigured;
        private bool _springBoneReconstructed;
        private Mesh _runtimeSkirtBodyMesh;

        private readonly List<Renderer> _allHeadAreaRenderers = new List<Renderer>();

        private PlayerPhysicsState _latestState;
        private Vector3 _latestUpperLocal;
        private Vector3 _latestLowerLocal;
        private Vector3 _latestLowerVelLocal;
        private Vector3 _latestSecUpperLocal;
        private Vector3 _latestSecLowerLocal;
        private Vector3 _upperEventKick;
        private Vector3 _lowerEventKick;
        private float _whipEventKick;
        private float _latestSpringLoad;
        private float _headLookYawDeg;
        private float _headLookPitchDeg;
        private float _latestSpeed;
        private float _latestSquashScaleY = 1f;

        private struct TrackedSpringJoint
        {
            public Transform Transform;
            public float BaseStiffness;
            public float BaseDrag;
            public float BaseGravity;
            public float Radius;
            public float SideSign;     // -1 left, +1 right, 0 center
            public float JointFactor;  // 0 root -> 1 tip
            public float ConeLimitRad; // > 0 enables Cone angle limit
            public quaternion LimitOffset;
        }

        private readonly List<TrackedSpringJoint> _bustJoints = new List<TrackedSpringJoint>();
        private readonly List<TrackedSpringJoint> _skirtJoints = new List<TrackedSpringJoint>();
        private readonly List<TrackedSpringJoint> _hairJoints = new List<TrackedSpringJoint>();
        private readonly List<TrackedSpringJoint> _clothJoints = new List<TrackedSpringJoint>();

        private readonly List<Material> _mtoonMaterials = new List<Material>();
        private readonly List<Material> _poiyomiMaterials = new List<Material>();
        private MaterialPropertyBlock _shockBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimFresnelPowerId = Shader.PropertyToID("_RimFresnelPower");
        private static readonly int RimLiftId = Shader.PropertyToID("_RimLift");
        private static readonly int PoiRimLightColorId = Shader.PropertyToID("_RimLightColor");
        private static readonly int PoiRimStrengthId = Shader.PropertyToID("_RimStrength");
        private static readonly int PoiRimWidthId = Shader.PropertyToID("_RimWidth");
        private static readonly int PoiRimBrightnessId = Shader.PropertyToID("_RimBrightness");

        public Transform HeadBone => _head;
        public Transform YawRoot => yawRoot;
        public Vrm10Instance VrmInstance => vrmInstance;

        private void Awake()
        {
            _shockBlock = new MaterialPropertyBlock();
            if (shockwaveRing != null)
                shockwaveRing.gameObject.SetActive(false);

            CacheBonesAndMaterials();
            EnsureLipSyncDriver();
        }

        public VrmLipSyncDriver EnsureLipSyncDriver(string characterIdOverride = null)
        {
            if (_lipSyncDriver == null)
                _lipSyncDriver = GetComponent<VrmLipSyncDriver>();
            if (_lipSyncDriver == null)
                _lipSyncDriver = gameObject.AddComponent<VrmLipSyncDriver>();

            _lipSyncDriver.BindRig(this, characterIdOverride ?? CharacterId);
            return _lipSyncDriver;
        }

        private void Start()
        {
            ConfigureVrmSpringBones();
        }

        private void OnDestroy()
        {
            if (_runtimeSkirtBodyMesh != null)
            {
                Destroy(_runtimeSkirtBodyMesh);
                _runtimeSkirtBodyMesh = null;
            }
        }

        public void BindVrm(
            Transform yawRootTf,
            Transform squashPivotTf,
            Vrm10Instance instance,
            Renderer[] fpHeadRenderers,
            Transform[] veilBones,
            Transform shockRingTf,
            Renderer shockRingRend,
            Transform[] tailBones = null)
        {
            yawRoot = yawRootTf;
            squashStretchPivot = squashPivotTf;
            vrmInstance = instance;
            humanoidAnimator = instance != null ? instance.GetComponent<Animator>() : null;
            headAndHairRenderers = fpHeadRenderers;
            veilChainBones = veilBones;
            tailChainBones = tailBones;
            shockwaveRing = shockRingTf;
            shockwaveRenderer = shockRingRend;
            _bonesCached = false;
            _springBonesConfigured = false;
            _springBoneReconstructed = false;
            _poseInitialized = false;
            CacheBonesAndMaterials();
        }

        public override float CurrentModelYawDeg => _modelYawDeg;

        public override void ApplyProfile(CharacterPhysicsProfile profile, float initialYawDeg)
        {
            _profile = profile;
            _modelYawDeg = initialYawDeg;
            _prevModelYawDeg = initialYawDeg;
            CacheBonesAndMaterials();
            if (_lipSyncDriver != null)
                _lipSyncDriver.BindRig(this, CharacterId);
            if (_springBonesConfigured)
                RefreshTrackedSpringJointProfile();
            if (Application.isPlaying && _profile != null)
                UpdateMToonRim(0.15f, _profile.accentColor);
        }

        /// <summary>
        /// Clears transient motion pulses, pose-holds, and Wipeout/Date flags when swapping active VRM rigs
        /// so the newly activated heroine snaps cleanly to the current facing with zero stale deformation.
        /// </summary>
        public void ResetTransientStateOnSwap(float initialYawDeg)
        {
            _modelYawDeg = initialYawDeg;
            _prevModelYawDeg = initialYawDeg;
            _yawAngVelDeg = 0f;
            _slamImpactHoldTimer = 0f;
            _slamImpactBlend = 0f;
            _slamSquashImpulse = 0f;
            _reboundStretchPulse = 0f;
            _poleStretchPulse = 0f;
            _landingCompressTimer = 0f;
            _landingCompressBlend = 0f;
            _sprintAnticLean = 0f;
            _whipLeanLag = 0f;
            _poseHoldTimer = 0f;
            _postHoldSnapBoostTimer = 0f;
            _upperEventKick = Vector3.zero;
            _lowerEventKick = Vector3.zero;
            _whipEventKick = 0f;
            _isWipeoutFrozen = false;
            _poseInitialized = false;

            if (yawRoot != null)
                yawRoot.localRotation = Quaternion.Euler(0f, initialYawDeg, 0f);
            if (squashStretchPivot != null)
            {
                squashStretchPivot.localScale = Vector3.one;
                squashStretchPivot.localPosition = Vector3.zero;
            }

            CacheBonesAndMaterials();
        }

        public void SetDateScenePose(bool active)
        {
            _isDatePoseMode = active;
            if (active)
            {
                _isWipeoutFrozen = false;
                SetFirstPersonHeadHidden(false);
                _slamImpactHoldTimer = 0f;
                _slamImpactBlend = 0f;
                _slideBlend = 0f;
                _airBlend = 0f;
                _poseHoldTimer = 0f;
                EnsureBlushSupportCached();
                EnsureLipSyncDriver();
            }
            else
            {
                _lipSyncDriver?.StopAndZeroImmediate();
                _dateHeadEulerTarget = Vector3.zero;
                _dateEyeGazeTargetDeg = Vector2.zero;
                _targetNeutralW = 0f;
                _targetHappyW = 0f;
                _targetAngryW = 0f;
                _targetSadW = 0f;
                _targetRelaxedW = 0f;
                _targetSurprisedW = 0f;
                _targetBlushW = 0f;
                _currentDateExpression = DateExpressionTag.Neutral;
                ApplyExpressionWeightsImmediate();
            }
        }

        /// <summary>
        /// Triggers a gentle expressive head-tilt/breathing nod when advancing Date Scene dialogue beats.
        /// </summary>
        public void PulseDateGesture(float strength = 1f)
        {
            _dateTalkHeadPulse = Mathf.Clamp(strength, 0.35f, 1.35f);
            _dateGestureSign = -_dateGestureSign;
        }

        /// <summary>
        /// Freezes the rig's visual pose cleanly for the ZZZ-style Wipeout finish freeze frame
        /// without affecting any simulation state.
        /// </summary>
        public void SetWipeoutPoseFrozen(bool frozen)
        {
            _isWipeoutFrozen = frozen;
            if (frozen)
            {
                SetFirstPersonHeadHidden(false);
                _impactBlinkTimer = 0f;
                _lipSyncDriver?.StopAndZeroImmediate();
            }
        }

        public override void SetFirstPersonHeadHidden(bool hidden)
        {
            _isFirstPerson = hidden;
            if (!_bonesCached) CacheBonesAndMaterials();

            ShadowCastingMode mode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            int targetLayer = hidden ? FirstPersonHiddenLayer : PlayerDefaultLayer;

            for (int i = 0; i < _allHeadAreaRenderers.Count; i++)
            {
                Renderer r = _allHeadAreaRenderers[i];
                if (r == null) continue;
                r.shadowCastingMode = mode;
                r.gameObject.layer = targetLayer;
            }

            if (_head != null)
            {
                _head.localScale = hidden ? new Vector3(0.001f, 0.001f, 0.001f) : Vector3.one;
            }

            if (vrmInstance != null)
            {
                vrmInstance.transform.localPosition = hidden ? new Vector3(0f, 0f, -0.22f) : Vector3.zero;
            }
        }

        public override bool TryGetFirstPersonEyeAnchor(out Vector3 eyePos, out Vector3 headUp, out Vector3 headForward)
        {
            if (!_bonesCached) CacheBonesAndMaterials();

            if (_head != null)
            {
                headUp = _head.up.sqrMagnitude > 1e-4f ? _head.up.normalized : Vector3.up;
                headForward = _head.forward.sqrMagnitude > 1e-4f
                    ? _head.forward.normalized
                    : (yawRoot != null ? yawRoot.forward : transform.forward);

                // When _head is scaled down to 0.001 in First-Person, eye bones collapse onto _head.position;
                // compute true forehead anchor from _head.position + anatomical eye/forehead vertical offset.
                if (_isFirstPerson || _head.localScale.x < 0.5f || _leftEye == null || _rightEye == null)
                {
                    eyePos = _head.position + headUp * 0.11f + headForward * 0.06f;
                }
                else
                {
                    eyePos = 0.5f * (_leftEye.position + _rightEye.position) + headUp * 0.045f + headForward * 0.05f;
                }
                return true;
            }

            if (_leftEye != null && _rightEye != null)
            {
                eyePos = 0.5f * (_leftEye.position + _rightEye.position);
                headUp = Vector3.up;
                headForward = yawRoot != null ? yawRoot.forward : transform.forward;
                return true;
            }

            return base.TryGetFirstPersonEyeAnchor(out eyePos, out headUp, out headForward);
        }

        public override void NotifySlamImpact(float impactSpeed)
        {
            _slamImpactHoldTimer = 0.24f;
            _slamImpactBlend = 1f;
            _slamSquashImpulse = Mathf.Clamp(impactSpeed / 18f, 0.55f, 1.0f);
            _reboundStretchPulse = 0f;

            float uNorm = _profile != null ? Mathf.Clamp01((_profile.upperTorsoMass - 0.5f) / 1.5f) : 0.5f;
            float lNorm = _profile != null ? Mathf.Clamp01((_profile.glutealMass - 0.5f) / 1.5f) : 0.5f;
            float impactScale = Mathf.Clamp(impactSpeed / 14f, 0.65f, 1.55f);
            _upperEventKick += Vector3.down * (1.15f * impactScale * Mathf.Lerp(0.25f, 1.45f, uNorm));
            _lowerEventKick += Vector3.down * (1.25f * impactScale * Mathf.Lerp(0.25f, 1.50f, lNorm));
            // Brief impact squint/blink + downward eye settle rebound
            _impactBlinkTimer = Mathf.Max(_impactBlinkTimer, 0.14f);
            _eyeReboundVelDeg += new Vector2(0f, -38f * Mathf.Clamp01(impactSpeed / 18f));
        }

        public override void NotifyJumpImpulse(bool isSlamBounce, float slamStrength)
        {
            float uNorm = _profile != null ? Mathf.Clamp01((_profile.upperTorsoMass - 0.5f) / 1.5f) : 0.5f;
            float lNorm = _profile != null ? Mathf.Clamp01((_profile.glutealMass - 0.5f) / 1.5f) : 0.5f;
            float boost = isSlamBounce ? (1.45f + 0.55f * slamStrength) : 1.0f;
            _upperEventKick += Vector3.down * (0.95f * boost * Mathf.Lerp(0.22f, 1.45f, uNorm));
            _lowerEventKick += Vector3.down * (0.85f * boost * Mathf.Lerp(0.22f, 1.45f, lNorm));
            if (isSlamBounce)
            {
                // Crisp vertical elongation + 2-3 frame visual pose-hold feel on big Slam-Bounce release
                _reboundStretchPulse = Mathf.Max(_reboundStretchPulse, 0.125f);
                _poseHoldTimer = Mathf.Max(_poseHoldTimer, 0.046f);
                _postHoldSnapBoostTimer = 0.20f;
                _impactBlinkTimer = Mathf.Max(_impactBlinkTimer, 0.12f);
                _eyeReboundVelDeg += new Vector2(0f, 44f);
            }
            else
            {
                // Restrained stretch on regular jump launch
                _reboundStretchPulse = Mathf.Max(_reboundStretchPulse, 0.075f);
            }
        }

        public override void NotifyPoleLaunch(float launchSpeed)
        {
            float uNorm = _profile != null ? Mathf.Clamp01((_profile.upperTorsoMass - 0.5f) / 1.5f) : 0.5f;
            float lNorm = _profile != null ? Mathf.Clamp01((_profile.glutealMass - 0.5f) / 1.5f) : 0.5f;
            _upperEventKick += new Vector3(0f, -0.75f, -0.95f) * Mathf.Lerp(0.25f, 1.35f, uNorm);
            _lowerEventKick += new Vector3(0f, -0.65f, -0.85f) * Mathf.Lerp(0.25f, 1.35f, lNorm);
            // Crisp elongation + 3-frame heroic pose hold + micro eye settle rebound on Speed Pole slingshot!
            _poleStretchPulse = Mathf.Max(_poleStretchPulse, 0.13f);
            _poseHoldTimer = Mathf.Max(_poseHoldTimer, 0.052f);
            _postHoldSnapBoostTimer = 0.22f;
            _impactBlinkTimer = Mathf.Max(_impactBlinkTimer, 0.15f);
            _eyeReboundVelDeg += new Vector2(UnityEngine.Random.Range(-14f, 14f), 48f);
        }

        public override void NotifyLandImpulse(float impactSpeed)
        {
            float uNorm = _profile != null ? Mathf.Clamp01((_profile.upperTorsoMass - 0.5f) / 1.5f) : 0.5f;
            float lNorm = _profile != null ? Mathf.Clamp01((_profile.glutealMass - 0.5f) / 1.5f) : 0.5f;
            float imp = Mathf.Clamp(impactSpeed / 13f, 0.35f, 1.45f);
            _upperEventKick += Vector3.down * (0.90f * imp * Mathf.Lerp(0.22f, 1.40f, uNorm));
            _lowerEventKick += Vector3.down * (0.95f * imp * Mathf.Lerp(0.22f, 1.45f, lNorm));
            if (impactSpeed >= 10f)
                _eyeReboundVelDeg += new Vector2(0f, -24f);
        }

        public override void NotifySprintChanged(bool sprintStarted)
        {
            float uNorm = _profile != null ? Mathf.Clamp01((_profile.upperTorsoMass - 0.5f) / 1.5f) : 0.5f;
            float lNorm = _profile != null ? Mathf.Clamp01((_profile.glutealMass - 0.5f) / 1.5f) : 0.5f;
            float dirZ = sprintStarted ? -0.75f : 0.70f;
            float dirY = sprintStarted ? 0.35f : -0.35f;
            _upperEventKick += new Vector3(0f, dirY, dirZ) * Mathf.Lerp(0.20f, 1.35f, uNorm);
            _lowerEventKick += new Vector3(0f, dirY * 0.8f, dirZ * 0.9f) * Mathf.Lerp(0.20f, 1.35f, lNorm);
            // Snappy 2D anticipation / check-lean lag on sudden Shift sprint starts & stops
            _sprintAnticLean = sprintStarted ? 1.0f : -0.82f;
        }

        public override void NotifyInertiaWhip(float lateralSign)
        {
            float uNorm = _profile != null ? Mathf.Clamp01((_profile.upperTorsoMass - 0.5f) / 1.5f) : 0.5f;
            float lNorm = _profile != null ? Mathf.Clamp01((_profile.glutealMass - 0.5f) / 1.5f) : 0.5f;
            _whipEventKick = Mathf.Clamp(-lateralSign * 1.25f, -1.5f, 1.5f);
            _whipLeanLag = Mathf.Clamp(lateralSign * 1.15f, -1.35f, 1.35f);
            _upperEventKick += new Vector3(-lateralSign * 1.20f, 0.45f, 0f) * Mathf.Lerp(0.25f, 1.45f, uNorm);
            _lowerEventKick += new Vector3(-lateralSign * 1.05f, 0.35f, 0f) * Mathf.Lerp(0.25f, 1.45f, lNorm);
            _eyeReboundVelDeg += new Vector2(lateralSign * 32f, 0f);
        }

        public override void TriggerSlamShockwave(Vector3 worldPos, Color accentColor)
        {
            // Flat circular ring decal intentionally retired in favor of KineticVfxController's
            // layered air-pressure shimmer waves, ground-skimming dust, and micro camera vibration.
            if (shockwaveRing != null && shockwaveRing.gameObject.activeSelf)
                shockwaveRing.gameObject.SetActive(false);
            _shockwaveTimer = 0f;
        }

        public override void SetExpression(VrmExpressionMood mood, float weight = 1f)
        {
            _currentMood = mood;
            _currentMoodWeight = Mathf.Clamp01(weight);

            _targetNeutralW = 0f;
            _targetHappyW = 0f;
            _targetAngryW = 0f;
            _targetSadW = 0f;
            _targetRelaxedW = 0f;
            _targetSurprisedW = 0f;
            _targetBlushW = 0f;
            _dateHeadEulerTarget = Vector3.zero;
            _dateEyeGazeTargetDeg = Vector2.zero;

            switch (mood)
            {
                case VrmExpressionMood.Happy:
                    _targetHappyW = _currentMoodWeight;
                    _currentDateExpression = DateExpressionTag.Smile;
                    break;
                case VrmExpressionMood.Surprised:
                    _targetSurprisedW = _currentMoodWeight;
                    _currentDateExpression = DateExpressionTag.Surprised;
                    break;
                case VrmExpressionMood.Annoyed:
                    _targetAngryW = _currentMoodWeight;
                    _currentDateExpression = DateExpressionTag.Annoyed;
                    break;
                default:
                    _targetNeutralW = _currentMoodWeight;
                    _currentDateExpression = DateExpressionTag.Neutral;
                    break;
            }

            if (!_isDatePoseMode)
            {
                ApplyExpressionWeightsImmediate();
            }
        }

        /// <summary>
        /// Maps all 8 dating-script expression tags onto VRM 1.0 Runtime Expressions with smooth blending
        /// and subtle micro-posture head-tilt + eye-gaze cues so every tag reads clearly on the character's face.
        /// </summary>
        public override void SetDateExpression(DateExpressionTag tag, float intensity = 1f, bool immediate = false)
        {
            EnsureBlushSupportCached();
            float k = Mathf.Clamp01(intensity);
            _currentDateExpression = tag;

            _targetNeutralW = 0f;
            _targetHappyW = 0f;
            _targetAngryW = 0f;
            _targetSadW = 0f;
            _targetRelaxedW = 0f;
            _targetSurprisedW = 0f;
            _targetBlushW = 0f;
            _dateHeadEulerTarget = Vector3.zero;
            _dateEyeGazeTargetDeg = Vector2.zero;

            switch (tag)
            {
                case DateExpressionTag.Smile:
                    _targetHappyW = 0.68f * k;
                    _targetRelaxedW = 0.18f * k;
                    _dateHeadEulerTarget = new Vector3(-1.8f, 0f, 1.8f);
                    _dateEyeGazeTargetDeg = Vector2.zero;
                    _currentMood = VrmExpressionMood.Happy;
                    _currentMoodWeight = _targetHappyW;
                    break;

                case DateExpressionTag.Smirk:
                    // Subtle half-happy + confident slight head tilt & sidelong gaze
                    _targetHappyW = 0.36f * k;
                    _targetRelaxedW = 0.16f * k;
                    _dateHeadEulerTarget = new Vector3(-2.2f, -4.5f, 4.8f);
                    _dateEyeGazeTargetDeg = new Vector2(3.0f, 0.5f);
                    _currentMood = VrmExpressionMood.Happy;
                    _currentMoodWeight = _targetHappyW;
                    break;

                case DateExpressionTag.Annoyed:
                    // Mild angry / narrowed gaze + stern slight chin tuck
                    _targetAngryW = 0.58f * k;
                    _dateHeadEulerTarget = new Vector3(2.8f, 3.0f, -2.5f);
                    _dateEyeGazeTargetDeg = new Vector2(-2.2f, -1.0f);
                    _currentMood = VrmExpressionMood.Annoyed;
                    _currentMoodWeight = _targetAngryW;
                    break;

                case DateExpressionTag.Blush:
                    // Soft shy expression: trigger blush blendshape/preset if available + warm flustered look-away head tilt & gaze
                    _targetBlushW = 0.85f * k;
                    _targetRelaxedW = 0.42f * k;
                    _targetSurprisedW = 0.24f * k;
                    _targetHappyW = 0.18f * k;
                    _dateHeadEulerTarget = new Vector3(4.5f, 8.5f, -5.8f);
                    _dateEyeGazeTargetDeg = new Vector2(-6.5f, -3.5f);
                    _currentMood = VrmExpressionMood.Surprised;
                    _currentMoodWeight = 0.35f * k;
                    break;

                case DateExpressionTag.Surprised:
                    _targetSurprisedW = 0.74f * k;
                    _dateHeadEulerTarget = new Vector3(-2.8f, 0f, 0f);
                    _dateEyeGazeTargetDeg = new Vector2(0f, 1.0f);
                    _currentMood = VrmExpressionMood.Surprised;
                    _currentMoodWeight = _targetSurprisedW;
                    break;

                case DateExpressionTag.Soft:
                    // Warm relaxed expression + gentle affectionate head tilt
                    _targetRelaxedW = 0.68f * k;
                    _targetHappyW = 0.24f * k;
                    _dateHeadEulerTarget = new Vector3(2.2f, -2.0f, 5.5f);
                    _dateEyeGazeTargetDeg = new Vector2(1.2f, -0.5f);
                    _currentMood = VrmExpressionMood.Happy;
                    _currentMoodWeight = 0.35f * k;
                    break;

                case DateExpressionTag.Spacey:
                    // Distant/unfocused gaze + gentle upward/side glance
                    _targetRelaxedW = 0.34f * k;
                    _targetNeutralW = 0.28f * k;
                    _dateHeadEulerTarget = new Vector3(-4.8f, -9.5f, -3.2f);
                    _dateEyeGazeTargetDeg = new Vector2(6.8f, 4.2f);
                    _currentMood = VrmExpressionMood.Neutral;
                    _currentMoodWeight = _targetNeutralW;
                    break;

                default: // DateExpressionTag.Neutral
                    _targetNeutralW = 0.25f * k;
                    _targetRelaxedW = 0.14f * k;
                    _dateHeadEulerTarget = Vector3.zero;
                    _dateEyeGazeTargetDeg = Vector2.zero;
                    _currentMood = VrmExpressionMood.Neutral;
                    _currentMoodWeight = _targetNeutralW;
                    break;
            }

            if (immediate || !_isDatePoseMode)
            {
                ApplyExpressionWeightsImmediate();
            }
        }

        private void EnsureBlushSupportCached()
        {
            if (_blushLookupDone || vrmInstance == null) return;
            _blushLookupDone = true;
            _hasCustomBlushPreset = false;
            _faceBlushBlendShapeIndex = -1;

            if (vrmInstance.Vrm != null && vrmInstance.Vrm.Expression != null && vrmInstance.Vrm.Expression.CustomClips != null)
            {
                var customClips = vrmInstance.Vrm.Expression.CustomClips;
                for (int i = 0; i < customClips.Count; i++)
                {
                    var c = customClips[i];
                    if (c == null || string.IsNullOrEmpty(c.name)) continue;
                    string lower = c.name.ToLowerInvariant();
                    if (lower.Contains("blush") || lower.Contains("cheek") || lower.Contains("shy"))
                    {
                        _customBlushKey = ExpressionKey.CreateCustom(c.name);
                        _hasCustomBlushPreset = true;
                        break;
                    }
                }
            }

            SkinnedMeshRenderer[] smrs = vrmInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null || smrs[i].sharedMesh == null) continue;
                if (smrs[i].name.IndexOf("Face", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _faceMeshRenderer = smrs[i];
                    Mesh m = smrs[i].sharedMesh;
                    for (int b = 0; b < m.blendShapeCount; b++)
                    {
                        string bn = m.GetBlendShapeName(b).ToLowerInvariant();
                        if (bn.Contains("blush") || bn.Contains("cheek") || bn.Contains("tereru"))
                        {
                            _faceBlushBlendShapeIndex = b;
                            break;
                        }
                    }
                    break;
                }
            }
        }

        private void ApplyExpressionWeightsImmediate()
        {
            _currNeutralW = _targetNeutralW;
            _currHappyW = _targetHappyW;
            _currAngryW = _targetAngryW;
            _currSadW = _targetSadW;
            _currRelaxedW = _targetRelaxedW;
            _currSurprisedW = _targetSurprisedW;
            _currBlushW = _targetBlushW;
            _dateHeadEulerCurrent = _isDatePoseMode ? _dateHeadEulerTarget : Vector3.zero;
            _dateEyeGazeCurrentDeg = _isDatePoseMode ? _dateEyeGazeTargetDeg : Vector2.zero;
            PushExpressionWeightsToVrm();
        }

        private void UpdateExpressionBlending(float dt)
        {
            float blendT = 1f - Mathf.Exp(-8.5f * dt);
            _currNeutralW = Mathf.Lerp(_currNeutralW, _targetNeutralW, blendT);
            _currHappyW = Mathf.Lerp(_currHappyW, _targetHappyW, blendT);
            _currAngryW = Mathf.Lerp(_currAngryW, _targetAngryW, blendT);
            _currSadW = Mathf.Lerp(_currSadW, _targetSadW, blendT);
            _currRelaxedW = Mathf.Lerp(_currRelaxedW, _targetRelaxedW, blendT);
            _currSurprisedW = Mathf.Lerp(_currSurprisedW, _targetSurprisedW, blendT);
            _currBlushW = Mathf.Lerp(_currBlushW, _targetBlushW, blendT);

            Vector3 headTarget = _isDatePoseMode ? _dateHeadEulerTarget : Vector3.zero;
            Vector2 eyeTarget = _isDatePoseMode ? _dateEyeGazeTargetDeg : Vector2.zero;
            float postureT = 1f - Mathf.Exp(-6.5f * dt);
            _dateHeadEulerCurrent = Vector3.Lerp(_dateHeadEulerCurrent, headTarget, postureT);
            _dateEyeGazeCurrentDeg = Vector2.Lerp(_dateEyeGazeCurrentDeg, eyeTarget, postureT);

            PushExpressionWeightsToVrm();
        }

        private void PushExpressionWeightsToVrm()
        {
            if (vrmInstance == null || vrmInstance.Runtime == null || vrmInstance.Runtime.Expression == null)
                return;

            var expr = vrmInstance.Runtime.Expression;
            expr.SetWeight(ExpressionKey.Neutral, _currNeutralW);
            expr.SetWeight(ExpressionKey.Happy, _currHappyW);
            expr.SetWeight(ExpressionKey.Angry, _currAngryW);
            expr.SetWeight(ExpressionKey.Sad, _currSadW);
            expr.SetWeight(ExpressionKey.Relaxed, _currRelaxedW);
            expr.SetWeight(ExpressionKey.Surprised, _currSurprisedW);

            if (_hasCustomBlushPreset)
            {
                expr.SetWeight(_customBlushKey, _currBlushW);
            }
            else if (_faceMeshRenderer != null && _faceBlushBlendShapeIndex >= 0)
            {
                _faceMeshRenderer.SetBlendShapeWeight(_faceBlushBlendShapeIndex, _currBlushW * 100f);
            }
        }

        public override void UpdateRig(
            in PlayerPhysicsState state,
            DualMassSystem dualMass,
            CharacterPhysicsProfile profile,
            float turnRateRadPerSec,
            bool isFirstPerson,
            float dt)
        {
            if (profile != null && profile != _profile)
                ApplyProfile(profile, state.Yaw * Mathf.Rad2Deg);

            if (!_bonesCached)
                CacheBonesAndMaterials();
            if ((!_springBonesConfigured || !_springBoneReconstructed) && Application.isPlaying)
                ConfigureVrmSpringBones();

            _isFirstPerson = isFirstPerson && !_isDatePoseMode;
            _latestState = state;
            _latestSpeed = _isDatePoseMode ? 0f : KinetaPhysics.HorizontalSpeed(state.Velocity);
            float unscaledDt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            float animDt = _isDatePoseMode ? unscaledDt : dt;
            _idleTime += animDt;

            if (_isDatePoseMode)
            {
                // Poised standing stance for Date Scene close-up
                _airBlend = Mathf.Lerp(_airBlend, 0f, 1f - Mathf.Exp(-10f * animDt));
                _slideBlend = Mathf.Lerp(_slideBlend, 0f, 1f - Mathf.Exp(-10f * animDt));
                _crouchBlend = Mathf.Lerp(_crouchBlend, 0f, 1f - Mathf.Exp(-10f * animDt));
                _slamImpactBlend = Mathf.Lerp(_slamImpactBlend, 0f, 1f - Mathf.Exp(-10f * animDt));
                _landingCompressBlend = Mathf.Lerp(_landingCompressBlend, 0f, 1f - Mathf.Exp(-10f * animDt));
                _sprintBlend = 0f;
                _wallRunBlend = 0f;
                _stopSettleBlend = 1f;
                _latestUpperLocal = Vector3.zero;
                _latestLowerLocal = Vector3.zero;
                _latestLowerVelLocal = Vector3.zero;
                _latestSpringLoad = 0.15f;
                _latestSquashScaleY = 1f;
                if (squashStretchPivot != null)
                {
                    squashStretchPivot.localScale = Vector3.one;
                    squashStretchPivot.localPosition = Vector3.zero;
                }
                if (yawRoot != null)
                {
                    yawRoot.localRotation = Quaternion.Euler(0f, _modelYawDeg, 0f);
                }
                UpdateMToonRim(0.15f, profile != null ? profile.accentColor : new Color(1f, 0.82f, 0f, 1f));
                return;
            }

            // Detect takeoff & landing transitions for alternating jump lead leg, rebound stretch, and landing compression
            if (_wasGrounded && !state.Grounded)
            {
                _jumpLeadSign = -_jumpLeadSign;
                if (_slamImpactBlend > 0.18f || _slamImpactHoldTimer > 0f)
                {
                    // Snappy spring-out stretch when launching out of the deep Slam-Bounce squat into the jump arc
                    _reboundStretchPulse = 0.15f;
                }
                _slamImpactHoldTimer = 0f;
                _airTime = 0f;
            }
            else if (!_wasGrounded && state.Grounded)
            {
                _landingCompressTimer = 0.14f;
                _airTime = 0f;
            }

            if (!state.Grounded)
                _airTime += dt;
            else
                _airTime = 0f;

            _wasGrounded = state.Grounded;

            // Slam-Bounce deep-squat impact hold timer & snappy squash/rebound pulses (strictly separate from Ground Slide)
            bool slamWindow = dualMass != null && dualMass.IsSlamWindowActive && state.Grounded && !state.IsSliding;
            if (slamWindow)
            {
                _slamImpactHoldTimer = Mathf.Max(_slamImpactHoldTimer, 0.16f);
                _slamSquashImpulse = Mathf.Max(_slamSquashImpulse, 0.72f);
            }
            else
            {
                _slamImpactHoldTimer = Mathf.Max(0f, _slamImpactHoldTimer - dt);
            }

            if (!state.Grounded || state.IsSliding)
                _slamImpactHoldTimer = 0f;

            _slamSquashImpulse = Mathf.MoveTowards(_slamSquashImpulse, 0f, dt * 4.5f);
            _reboundStretchPulse = Mathf.Lerp(_reboundStretchPulse, 0f, 1f - Mathf.Exp(-14f * dt));
            _poleStretchPulse = Mathf.Lerp(_poleStretchPulse, 0f, 1f - Mathf.Exp(-11f * dt));
            _landingCompressTimer = Mathf.Max(0f, _landingCompressTimer - dt);
            _sprintAnticLean = Mathf.Lerp(_sprintAnticLean, 0f, 1f - Mathf.Exp(-10.5f * dt));
            _whipLeanLag = Mathf.Lerp(_whipLeanLag, 0f, 1f - Mathf.Exp(-9.5f * dt));
            _poseHoldTimer = Mathf.Max(0f, _poseHoldTimer - Time.unscaledDeltaTime);
            _postHoldSnapBoostTimer = Mathf.Max(0f, _postHoldSnapBoostTimer - dt);

            // 1. Model yaw facing:
            //    - 1st-Person or Wall-Run: align smoothly with look heading.
            //    - 3rd-Person moving (WASD): turn smoothly toward camera-relative movement velocity while camera orbits freely 360 deg.
            //    - 3rd-Person idle: hold current facing so player can freely orbit 360 deg around front, sides & back!
            _prevModelYawDeg = _modelYawDeg;
            if (isFirstPerson || state.IsWallRunning)
            {
                float targetYawDeg = state.Yaw * Mathf.Rad2Deg;
                _modelYawDeg = Mathf.MoveTowardsAngle(_modelYawDeg, targetYawDeg, turnRateRadPerSec * Mathf.Rad2Deg * dt);
            }
            else if (_latestSpeed > 0.35f)
            {
                float velYawDeg = Mathf.Atan2(state.Velocity.x, state.Velocity.z) * Mathf.Rad2Deg;
                float smoothRate = Mathf.Clamp(turnRateRadPerSec * 0.92f, 8.0f, 15.0f);
                _modelYawDeg = Mathf.LerpAngle(_modelYawDeg, velYawDeg, 1f - Mathf.Exp(-smoothRate * dt));
            }
            _yawAngVelDeg = dt > 1e-4f ? Mathf.DeltaAngle(_prevModelYawDeg, _modelYawDeg) / dt : 0f;

            if (yawRoot != null)
            {
                // Keep VRM root completely upright (roll = 0) during normal running/strafing;
                // only wall-runs bank the character onto the wall surface.
                float wallRoll = state.IsWallRunning ? state.WallSide * 16f : 0f;
                yawRoot.localRotation = Quaternion.Euler(0f, _modelYawDeg, wallRoll);
            }

            // 2. Smooth parkour state blends
            float exp = 1f - Mathf.Exp(-12f * dt);
            float fastExp = 1f - Mathf.Exp(-22f * dt);
            float slamReleaseExp = !state.Grounded ? (1f - Mathf.Exp(-26f * dt)) : fastExp;
            _crouchBlend = Mathf.Lerp(_crouchBlend, state.IsCrouching && !state.IsSliding ? 1f : 0f, exp);
            _slideBlend = Mathf.Lerp(_slideBlend, state.IsSliding ? 1f : 0f, 1f - Mathf.Exp(-16f * dt));
            _airBlend = Mathf.Lerp(_airBlend, !state.Grounded && !state.IsWallRunning ? 1f : 0f, exp);
            _wallRunBlend = Mathf.Lerp(_wallRunBlend, state.IsWallRunning ? 1f : 0f, exp);
            _sprintBlend = Mathf.Lerp(_sprintBlend, state.SprintBlend, 1f - Mathf.Exp(-12f * dt));
            _stopSettleBlend = dualMass != null ? dualMass.StopSettleBlend : 0f;
            _slamImpactBlend = Mathf.Lerp(_slamImpactBlend, _slamImpactHoldTimer > 0f ? 1f : 0f, slamReleaseExp);
            _landingCompressBlend = Mathf.Lerp(_landingCompressBlend, (_landingCompressTimer > 0f && _slamImpactHoldTimer <= 0f && !state.IsSliding) ? 1f : 0f, fastExp);

            if (state.Grounded && !state.IsSliding && _latestSpeed > 0.35f && _slamImpactBlend < 0.35f)
            {
                float cadenceMult = Mathf.Lerp(1.35f, 1.56f, _sprintBlend);
                _stridePhase += dt * Mathf.Clamp(_latestSpeed * cadenceMult, 3.2f, 20f);
            }
            else if (state.IsWallRunning)
            {
                _stridePhase += dt * 15f;
            }

            // 3. Volume-preserving squash-and-stretch on SquashStretchPivot ONLY (never on Hips/Leg collider bones!)
            //    Restrained, appealing 2D-on-3D squash on Slam-Bounce compression & subtle elongation on Jump / Slam-Bounce / Pole launch
            float verticalSpring = dualMass != null ? dualMass.CombinedVerticalOffset : 0f;
            float slamSquash = -0.115f * _slamImpactBlend * Mathf.Lerp(0.65f, 1.0f, _slamSquashImpulse);
            float launchStretch = Mathf.Max(_reboundStretchPulse, _poleStretchPulse);
            float s = Mathf.Clamp(verticalSpring * 0.16f + slamSquash + launchStretch, -0.14f, 0.135f);
            float scaleY = 1f + s;
            float scaleXZ = 1f / Mathf.Sqrt(Mathf.Max(0.60f, scaleY));
            _latestSquashScaleY = scaleY;

            if (squashStretchPivot != null)
            {
                squashStretchPivot.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
                squashStretchPivot.localPosition = Vector3.zero;
            }

            // 4. Local-space spring offsets projected onto character's ACTUAL body heading (_modelYawDeg)
            //    so secondary bounce & hip swing stay symmetric even when orbiting 360 deg around the front!
            Quaternion invHeadingRot = Quaternion.Euler(0f, -_modelYawDeg, 0f);
            _latestUpperLocal = dualMass != null ? invHeadingRot * dualMass.UpperBody.Offset : Vector3.zero;
            _latestLowerLocal = dualMass != null ? invHeadingRot * dualMass.LowerBody.Offset : Vector3.zero;
            _latestLowerVelLocal = dualMass != null ? invHeadingRot * dualMass.LowerBody.Vel : Vector3.zero;
            _latestSecUpperLocal = dualMass != null ? invHeadingRot * dualMass.SecondaryUpperOffset : Vector3.zero;
            _latestSecLowerLocal = dualMass != null ? invHeadingRot * dualMass.SecondaryLowerOffset : Vector3.zero;
            _latestSpringLoad = dualMass != null ? dualMass.SpringLoad : 0f;

            // Smooth exponential decay on event-driven secondary impulse kicks (extra fast settle at idle)
            float kickDecay = 1f - Mathf.Exp(-Mathf.Lerp(9.5f, 18.0f, _stopSettleBlend) * dt);
            _upperEventKick = Vector3.Lerp(_upperEventKick, Vector3.zero, kickDecay);
            _lowerEventKick = Vector3.Lerp(_lowerEventKick, Vector3.zero, kickDecay);
            _whipEventKick = Mathf.Lerp(_whipEventKick, 0f, kickDecay);
            if (_upperEventKick.sqrMagnitude < 1e-5f) _upperEventKick = Vector3.zero;
            if (_lowerEventKick.sqrMagnitude < 1e-5f) _lowerEventKick = Vector3.zero;

            // 5. MToon10 Fresnel rim feedback driven by _SpringLoad
            UpdateMToonRim(_latestSpringLoad, profile != null ? profile.accentColor : new Color(1f, 0.82f, 0f, 1f));

            // 6. Slam-Bounce shockwave ring animation
            if (_shockwaveTimer > 0f && shockwaveRing != null)
            {
                _shockwaveTimer = Mathf.Max(0f, _shockwaveTimer - dt);
                float t = 1f - (_shockwaveTimer / 0.42f);
                float radius = Mathf.Lerp(0.6f, 5.8f, 1f - Mathf.Pow(1f - t, 3f));
                shockwaveRing.localScale = new Vector3(radius, 0.04f, radius);
                UpdateShockwaveVisual(profile != null ? profile.accentColor : Color.yellow, t);
                if (_shockwaveTimer <= 0f)
                    shockwaveRing.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (!_bonesCached || _hips == null) return;

            float unscaledDt = Mathf.Max(0.001f, Time.unscaledDeltaTime);
            float dt = _isDatePoseMode ? unscaledDt : Mathf.Max(0.001f, Time.deltaTime);

            // Smooth VRM 1.0 facial expression weights + micro eye/blink liveliness
            UpdateExpressionBlending(unscaledDt);
            UpdateMicroEyeAndBlinkLiveliness(unscaledDt);

            // ZZZ Wipeout Freeze Frame: hold exact heroic silhouette cleanly without mutating bones
            if (_isWipeoutFrozen)
            {
                if (squashStretchPivot != null)
                    squashStretchPivot.localScale = Vector3.one;
                return;
            }

            // Dynamic 2-3 frame visual pose-hold on big Slam-Bounce release / Speed Pole slingshot takeoff
            if (_poseHoldTimer > 0f && _poseInitialized && !_isDatePoseMode)
            {
                ApplySmoothedBonePose();
                return;
            }

            float upperMass = _profile != null ? _profile.upperTorsoMass : 1f;
            float gluteMass = _profile != null ? _profile.glutealMass : 1f;
            float visualScale = (_profile != null && _profile.distribution == PhysicsDistributionType.Minimal) ? 0.45f : 1f;

            float runFactor = (_latestState.Grounded && !_latestState.IsSliding && !_isDatePoseMode)
                ? Mathf.Clamp01(_latestSpeed / KinetaPhysics.BaseWalkSpeed) * (1f - _slamImpactBlend)
                : _wallRunBlend;
            float swing = Mathf.Sin(_stridePhase) * runFactor;
            float strideBob = Mathf.Abs(Mathf.Cos(_stridePhase)) * 0.035f * runFactor;
            float idleBreath = Mathf.Sin(_idleTime * 2.1f) * (1f - Mathf.Clamp01(runFactor + _slideBlend + _airBlend + _slamImpactBlend));

            // --- CONTINUOUS VELOCITY-DRIVEN JUMP ARC WEIGHTS (Rising -> Apex -> Falling) ---
            float vy = _latestState.Velocity.y;
            float riseW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 4.5f, vy));
            float fallW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.5f, -5.5f, vy));
            float apexW = Mathf.Clamp01(1f - riseW - fallW);

            // Subtle continuous mid-air micro-motion so she never looks stiff or frozen
            float speedNorm = Mathf.Clamp01(_latestSpeed / 20f);
            float airWave = Mathf.Sin(_airTime * (4.8f + speedNorm * 2.2f)) * (2.6f + speedNorm * 2.2f) * _airBlend;
            float airSway = Mathf.Cos(_airTime * 3.4f) * (2.2f + speedNorm * 1.8f) * _airBlend;

            // Deep wide athletic squat weight — exclusively for Slam-Bounce ground impact (never Ground Slide)
            float deepSquatW = _slamImpactBlend;

            // --- GROUNDED & PROPORTIONATE BOTTOM-HALF HIP SWING + UPRIGHT COUNTER-BALANCED TORSO ---
            // Keep hip offset within a natural anime range (±0.05-0.08m) and hip roll within ±8-12°
            // so legs remain cleanly underneath her center of gravity while strafing.
            float gluteScale = Mathf.Clamp((gluteMass - 0.35f) / 1.65f, 0.14f, 1.0f) * visualScale;
            float hipSwingActive = (1f - deepSquatW * 0.85f) * (1f - _slideBlend * 0.85f) * (1f - _wallRunBlend * 0.65f) * (_isDatePoseMode ? 0f : 1f);
            float rawLowerLat = _latestLowerLocal.x * 1.40f + _latestLowerVelLocal.x * (0.028f * (1f - _stopSettleBlend * 0.85f));
            if (_latestState.Grounded && _latestSpeed < 1.2f)
            {
                float settleGate = Mathf.SmoothStep(0.02f, 0.14f, Mathf.Abs(rawLowerLat));
                rawLowerLat *= Mathf.Lerp(1f, settleGate, _stopSettleBlend);
            }
            float lowerSwing = (float)System.Math.Tanh(rawLowerLat * (0.75f + 0.45f * gluteScale)) * gluteScale * hipSwingActive;
            float lowerSwingAbs = Mathf.Abs(lowerSwing);

            // --- HIPS ---
            float crouchDrop = _crouchBlend * 0.24f + _landingCompressBlend * 0.11f;
            float gluteNorm = Mathf.Clamp01((gluteMass - 0.5f) / 1.5f);
            float secLowerBounceY = Mathf.Clamp((_latestSecLowerLocal.y * 0.032f + _lowerEventKick.y * 0.012f) * Mathf.Lerp(0.18f, 1.0f, gluteNorm), -0.028f, 0.028f) * (1f - _stopSettleBlend * 0.75f);
            float springDropY = _latestLowerLocal.y * (0.045f + 0.045f * gluteMass) * visualScale + secLowerBounceY;
            float standRunHipsY = Mathf.Max(_hipsBindPos.y * 0.56f, _hipsBindPos.y - crouchDrop + strideBob + springDropY + lowerSwingAbs * 0.008f);
            // Seated glutes-on-ground Ground Slide (C) hip height (scales slightly with gluteMass so glutes rest directly on y = 0)
            float seatedSlideHipsY = Mathf.Lerp(0.085f, 0.115f, Mathf.Clamp01((gluteMass - 0.6f) / 1.4f));
            float groundedHipsY = Mathf.Lerp(standRunHipsY, seatedSlideHipsY, _slideBlend);
            // Deep athletic squat hip height exclusively for Slam-Bounce (exact foot-to-floor y=0 planting pass fine-tunes this below)
            float squatHipsY = _hipsBindPos.y * 0.40f;
            float targetHipsY = Mathf.Lerp(groundedHipsY, squatHipsY, deepSquatW);

            // Proportionate anime lateral hip offset (±0.05–0.075 m max); pull hips slightly back in Slam-Bounce squat so knees & boots balance over CoM
            float lowerLat = Mathf.Clamp(lowerSwing * 0.072f, -0.078f, 0.078f);
            float lowerFwd = _latestLowerLocal.z * (0.030f + 0.028f * gluteMass) * visualScale * (1f - deepSquatW * 0.65f) * (1f - _slideBlend * 0.85f);
            float squatHipBackZ = -0.10f * deepSquatW;

            Vector3 desiredHipsPos = new Vector3(
                _hipsBindPos.x + lowerLat,
                targetHipsY,
                _hipsBindPos.z + lowerFwd + squatHipBackZ);

            float jumpHipsPitch = (riseW * 6f + apexW * 2f + fallW * 8f) * _airBlend;
            float baseHipsPitch =
                -_slideBlend * 8f +
                _crouchBlend * 12f +
                _landingCompressBlend * 8f +
                jumpHipsPitch +
                _latestLowerLocal.z * 10f * gluteMass * visualScale * (1f - _slideBlend);
            // Upright athletic pelvis hinge in Slam-Bounce squat (+6 deg), distinct from seated leaned-back Ground Slide (-8 deg hips / ~22-24 deg total)
            float hipsPitch = Mathf.Lerp(baseHipsPitch, 6f, deepSquatW);

            // Proportionate hip Z-roll (±8–11.5° max) and subtle Y-yaw (±8–9.5°)
            float hipsSwingRoll = Mathf.Clamp(lowerSwing * 10.5f, -11.5f, 11.5f);
            float hipsSwingYaw = Mathf.Clamp(lowerSwing * 9.0f, -10.0f, 10.0f);
            float hipsRoll = hipsSwingRoll + airSway * 0.30f;
            Quaternion desiredHipsRot = _hipsBindRot * Quaternion.Euler(hipsPitch, hipsSwingYaw, hipsRoll);

            // --- SPINE / CHEST / NECK / HEAD ---
            float jumpSpinePitch = (riseW * 7f + apexW * 3f + fallW * 11f) * _airBlend;
            float jumpChestPitch = (riseW * -3f + apexW * 1f + fallW * 5f) * _airBlend;
            float jumpCounterTwist = (-_jumpLeadSign * (riseW * 11f + apexW * 5f + fallW * 3f) + airSway * 0.8f) * _airBlend;

            float walkForwardPitch = runFactor * Mathf.Clamp(_latestSpeed * 0.55f, 0f, 5.5f);
            float sprintForwardPitch = runFactor * Mathf.Clamp(_latestSpeed * 0.95f, 0f, 14.5f) + 4.5f * runFactor;
            float runForwardPitch = Mathf.Lerp(walkForwardPitch, sprintForwardPitch, _sprintBlend);
            float upperPitch = _latestUpperLocal.z * 16f * upperMass * visualScale * (1f - deepSquatW * 0.65f) * (1f - _slideBlend * 0.8f);

            // Counter-balance hip swing across Spine (52%), Chest (36%), UpperChest (12%) so upper body stays level & upright
            float spineCounterRoll = -hipsSwingRoll * 0.52f;
            float chestCounterRoll = -hipsSwingRoll * 0.36f;
            float upperChestCounterRoll = -hipsSwingRoll * 0.12f;

            float spineCounterYaw = -hipsSwingYaw * 0.48f;
            float chestCounterYaw = -hipsSwingYaw * 0.36f;
            float upperChestCounterYaw = -hipsSwingYaw * 0.16f;

            // Subtle upper-mass-only sway for top-heavy profiles (e.g. Kora) without tilting bottom-heavy profiles
            float topHeavyExtra = Mathf.Clamp01((upperMass - gluteMass) * 0.65f) * visualScale;
            float topHeavyRoll = -_latestUpperLocal.x * 8f * topHeavyExtra;

            // Ground Slide leans torso cleanly back ~22-24 deg total (-8 Hips, -7 Spine, -5 Chest)
            // Layer snappy anticipation/lean lag on sprint starts/stops and sharp Inertia Whip turns
            float sprintAnticPitch = _sprintAnticLean * 6.5f * (1f - _slideBlend) * (1f - deepSquatW);
            float whipRoll = _whipLeanLag * 7.2f * (1f - deepSquatW);
            float whipYaw = _whipLeanLag * 10.5f * (1f - deepSquatW);
            float idleWeightShift = (1f - Mathf.Clamp01(runFactor + _slideBlend + _airBlend + deepSquatW)) * Mathf.Sin(_idleTime * 0.95f) * 1.4f;

            float baseSpinePitch = runForwardPitch * 0.55f + sprintAnticPitch * 0.55f + jumpSpinePitch - _slideBlend * 7f + _crouchBlend * 12f + _landingCompressBlend * 9f + upperPitch * 0.5f + idleBreath * 1.0f;
            float baseChestPitch = runForwardPitch * 0.45f + sprintAnticPitch * 0.45f + jumpChestPitch - _slideBlend * 5f + upperPitch * 0.5f + idleBreath * 0.8f;
            float baseUpperChestPitch = upperPitch * 0.25f;

            // Slam-Bounce deep squat keeps spine/chest upright with slight athletic forward lean (~14-16 deg total world lean)
            float spinePitch = Mathf.Lerp(baseSpinePitch, 9f, deepSquatW);
            float chestPitch = Mathf.Lerp(baseChestPitch, 6f, deepSquatW);
            float upperChestPitch = Mathf.Lerp(baseUpperChestPitch, 2f, deepSquatW);

            Quaternion desiredSpineRot = _spineBindRot * Quaternion.Euler(
                spinePitch,
                jumpCounterTwist * 0.35f + spineCounterYaw + whipYaw * 0.45f,
                spineCounterRoll + topHeavyRoll * 0.5f + whipRoll * 0.5f + idleWeightShift * 0.6f);

            Quaternion desiredChestRot = _chestBindRot * Quaternion.Euler(
                chestPitch,
                jumpCounterTwist * 0.65f + chestCounterYaw + whipYaw * 0.55f,
                chestCounterRoll + topHeavyRoll * 0.5f + whipRoll * 0.5f - idleWeightShift * 0.4f);

            // Subtle profile-scaled upper-chest secondary rebound (excites bust SpringBones organically without stiffness)
            float upperNorm = Mathf.Clamp01((upperMass - 0.5f) / 1.5f);
            float secUpperPitch = Mathf.Clamp((_latestSecUpperLocal.z * 7.5f - _latestSecUpperLocal.y * 5.0f + _upperEventKick.z * 2.5f) * Mathf.Lerp(0.15f, 1.0f, upperNorm), -5.5f, 5.5f) * (1f - _stopSettleBlend * 0.8f);
            float secUpperRoll = Mathf.Clamp((-_latestSecUpperLocal.x * 6.5f + _upperEventKick.x * 2.0f) * Mathf.Lerp(0.15f, 1.0f, upperNorm), -4.5f, 4.5f) * (1f - _stopSettleBlend * 0.8f);

            Quaternion desiredUpperChestRot = _upperChestBindRot * Quaternion.Euler(
                upperChestPitch + secUpperPitch,
                jumpCounterTwist * 0.35f + upperChestCounterYaw,
                upperChestCounterRoll + secUpperRoll);

            // Natural anatomical Head & Neck look tracking (±55 deg yaw, ±25 deg pitch):
            // - Within ±75 deg of body facing: smoothly tracks camera look direction.
            // - Orbiting past the shoulder (>75 deg to inspect from the front): smoothly blends toward a natural
            //   forward/camera-glance angle instead of twisting the neck unnaturally!
            // - Layered cleanly over walk/sprint/slide/Slam-Bounce counter-pitch.
            float targetLookYaw = 0f;
            float targetLookPitch = 0f;
            if (!_isDatePoseMode && !_isFirstPerson)
            {
                float camYawDeg = _latestState.Yaw * Mathf.Rad2Deg;
                float relYaw = Mathf.DeltaAngle(_modelYawDeg, camYawDeg);
                float absRel = Mathf.Abs(relYaw);
                float rawCamPitch = Mathf.Clamp(-_latestState.Pitch * Mathf.Rad2Deg * 0.65f, -25f, 25f);

                float trackYaw = Mathf.Clamp(relYaw, -55f, 55f);
                // When camera orbits in front of her, gently glance toward the camera within comfortable ±24 deg limits
                float camToBodyFrontYaw = Mathf.DeltaAngle(_modelYawDeg, camYawDeg + 180f);
                float frontGlanceYaw = Mathf.Clamp(camToBodyFrontYaw * 0.55f, -24f, 24f);
                float frontGlancePitch = Mathf.Clamp(-rawCamPitch * 0.35f, -10f, 10f);

                float frontOrbitBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(72f, 118f, absRel));
                targetLookYaw = Mathf.Lerp(trackYaw, frontGlanceYaw, frontOrbitBlend);
                targetLookPitch = Mathf.Lerp(rawCamPitch, frontGlancePitch, frontOrbitBlend);
            }
            else if (_isFirstPerson)
            {
                targetLookYaw = 0f;
                targetLookPitch = Mathf.Clamp(-_latestState.Pitch * Mathf.Rad2Deg * 0.25f, -12f, 12f);
            }

            float headTrackT = 1f - Mathf.Exp(-9.5f * dt);
            _headLookYawDeg = Mathf.Lerp(_headLookYawDeg, targetLookYaw, headTrackT);
            _headLookPitchDeg = Mathf.Lerp(_headLookPitchDeg, targetLookPitch, headTrackT);

            _dateTalkHeadPulse = Mathf.Lerp(_dateTalkHeadPulse, 0f, 1f - Mathf.Exp(-4.2f * dt));
            float dateHeadTilt = _isDatePoseMode
                ? (Mathf.Sin(_idleTime * 1.35f) * 2.4f + _dateTalkHeadPulse * 4.2f * _dateGestureSign)
                : 0f;
            float dateHeadNod = _isDatePoseMode
                ? (Mathf.Sin(_idleTime * 2.1f) * 1.2f + _dateTalkHeadPulse * 3.4f)
                : 0f;
            float neckCounterPitch = -9.5f * deepSquatW + 9f * _slideBlend + dateHeadNod * 0.35f + _dateHeadEulerCurrent.x * 0.30f;
            float headCounterPitch = -13.5f * deepSquatW + 12f * _slideBlend + dateHeadNod * 0.65f + _dateHeadEulerCurrent.x * 0.70f;
            Quaternion desiredNeckRot = _neckBindRot * Quaternion.Euler(
                neckCounterPitch + _headLookPitchDeg * 0.35f,
                _headLookYawDeg * 0.35f + _dateHeadEulerCurrent.y * 0.30f,
                dateHeadTilt * 0.25f + _dateHeadEulerCurrent.z * 0.30f);
            Quaternion desiredHeadRot = _headBindRot * Quaternion.Euler(
                headCounterPitch + _headLookPitchDeg * 0.65f,
                _headLookYawDeg * 0.65f + _dateHeadEulerCurrent.y * 0.70f,
                dateHeadTilt - topHeavyRoll * 0.5f + _dateHeadEulerCurrent.z * 0.70f);

            // --- NATURAL RELAXED IDLE & DYNAMIC PARKOUR ARMS (WITH OUTWARD TORSO/SKIRT CLEARANCE) ---
            // Keep shoulders relaxed & poised (no inward downward slump) so arms hang cleanly outside ribcage, hips & wide skirts.
            float skirtClearance = Mathf.Clamp01(gluteMass - 1.0f);
            float shoulderOpenZ = 1.0f + skirtClearance * 1.5f + deepSquatW * 1.5f; // ~1.0-2.5 deg normal, subtle lift in squat
            if (_leftShoulder != null)
                _leftShoulder.localRotation = _lShoulderBindRot * Quaternion.Euler(0f, 0f, -shoulderOpenZ);
            if (_rightShoulder != null)
                _rightShoulder.localRotation = _rShoulderBindRot * Quaternion.Euler(0f, 0f, shoulderOpenZ);

            // Upper-arm dropZ sits cleanly in ~62-67 deg at idle/walk (~61-65 deg while sprinting)
            float idleDropBase = 67.0f - skirtClearance * 4.0f; // ~63.0 deg (Solana) to ~67.0 deg (Kora/Lumi)
            float leftDropZ = idleDropBase + idleBreath * 1.1f;
            float rightDropZ = idleDropBase + idleBreath * 1.1f;
            float leftPitchX = -3f;
            float rightPitchX = -3f;
            float leftElbowFlex = 18f;
            float rightElbowFlex = 18f;

            // 1) Walking / Base Run (relaxed arms cleanly outside hips/skirt with light natural swing)
            //    -> Holding Sprint (Shift): smoothly transitions into an athletic bent-elbow arm pump (~61-65 deg dropZ)
            if (runFactor > 0.01f)
            {
                float walkDrop = 66.5f - skirtClearance * 4.0f;    // ~62.5-66.5 deg
                float sprintDrop = 64.5f - skirtClearance * 3.5f;  // ~61.0-64.5 deg
                float targetDrop = Mathf.Lerp(walkDrop, sprintDrop, _sprintBlend);

                float walkSwingX = swing * 20f - 2f;
                float sprintSwingX = swing * 46f - 10f;
                float targetLeftPitch = Mathf.Lerp(walkSwingX, sprintSwingX, _sprintBlend);
                float targetRightPitch = Mathf.Lerp(-swing * 20f - 2f, -swing * 46f - 10f, _sprintBlend);

                float walkElbowBase = 20f;
                float sprintElbowBase = 64f;
                float targetBaseElbow = Mathf.Lerp(walkElbowBase, sprintElbowBase, _sprintBlend);
                float elbowSwingGain = Mathf.Lerp(10f, 20f, _sprintBlend);

                leftDropZ = Mathf.Lerp(leftDropZ, targetDrop, runFactor);
                rightDropZ = Mathf.Lerp(rightDropZ, targetDrop, runFactor);
                leftPitchX = Mathf.Lerp(leftPitchX, targetLeftPitch, runFactor);
                rightPitchX = Mathf.Lerp(rightPitchX, targetRightPitch, runFactor);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, targetBaseElbow + Mathf.Max(0f, -swing) * elbowSwingGain, runFactor);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, targetBaseElbow + Mathf.Max(0f, swing) * elbowSwingGain, runFactor);
            }

            // 2) Seated Ground Slide (C): arms held out & slightly back for balance, cleanly above the floor and outside the skirt
            if (_slideBlend > 0.01f)
            {
                leftDropZ = Mathf.Lerp(leftDropZ, 38f, _slideBlend);
                rightDropZ = Mathf.Lerp(rightDropZ, 38f, _slideBlend);
                leftPitchX = Mathf.Lerp(leftPitchX, 22f, _slideBlend);
                rightPitchX = Mathf.Lerp(rightPitchX, 22f, _slideBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, 26f, _slideBlend);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, 26f, _slideBlend);
            }

            // 3) Velocity-driven Jump Arc Arms (Rising pump -> Apex wide balance -> Falling lift + micro-motion)
            if (_airBlend > 0.01f)
            {
                // Rising targets (opposite-phase athletic drive)
                float lRisePitch = _jumpLeadSign > 0 ? 45f : -58f;
                float rRisePitch = _jumpLeadSign > 0 ? -58f : 45f;
                float lRiseDrop = _jumpLeadSign > 0 ? 58f : 60f;
                float rRiseDrop = _jumpLeadSign > 0 ? 60f : 58f;
                float lRiseElbow = _jumpLeadSign > 0 ? 48f : 92f;
                float rRiseElbow = _jumpLeadSign > 0 ? 92f : 48f;

                // Apex targets (fluid hang & wider mid-air balance)
                float lApexPitch = _jumpLeadSign > 0 ? 16f : -22f;
                float rApexPitch = _jumpLeadSign > 0 ? -22f : 16f;
                float lApexDrop = 48f;
                float rApexDrop = 48f;
                float lApexElbow = 54f;
                float rApexElbow = 54f;

                // Falling targets (arms lifted slightly out/forward for descent balance)
                float lFallPitch = -14f + airWave * 0.9f;
                float rFallPitch = -14f - airWave * 0.9f;
                float lFallDrop = 40f + airSway * 0.8f;
                float rFallDrop = 40f - airSway * 0.8f;
                float lFallElbow = 40f;
                float rFallElbow = 40f;

                float airLPitch = lRisePitch * riseW + lApexPitch * apexW + lFallPitch * fallW + airWave * 0.5f;
                float airRPitch = rRisePitch * riseW + rApexPitch * apexW + rFallPitch * fallW - airWave * 0.5f;
                float airLDrop = lRiseDrop * riseW + lApexDrop * apexW + lFallDrop * fallW;
                float airRDrop = rRiseDrop * riseW + rApexDrop * apexW + rFallDrop * fallW;
                float airLElbow = lRiseElbow * riseW + lApexElbow * apexW + lFallElbow * fallW;
                float airRElbow = rRiseElbow * riseW + rApexElbow * apexW + rFallElbow * fallW;

                leftDropZ = Mathf.Lerp(leftDropZ, airLDrop, _airBlend);
                rightDropZ = Mathf.Lerp(rightDropZ, airRDrop, _airBlend);
                leftPitchX = Mathf.Lerp(leftPitchX, airLPitch, _airBlend);
                rightPitchX = Mathf.Lerp(rightPitchX, airRPitch, _airBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, airLElbow, _airBlend);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, airRElbow, _airBlend);
            }

            // 4) Wall-Run
            if (_wallRunBlend > 0.01f)
            {
                bool wallOnRight = _latestState.WallSide >= 0;
                if (wallOnRight)
                {
                    rightDropZ = Mathf.Lerp(rightDropZ, 68f, _wallRunBlend);
                    leftDropZ = Mathf.Lerp(leftDropZ, 48f, _wallRunBlend);
                    rightElbowFlex = Mathf.Lerp(rightElbowFlex, 82f, _wallRunBlend);
                    leftElbowFlex = Mathf.Lerp(leftElbowFlex, 34f, _wallRunBlend);
                }
                else
                {
                    leftDropZ = Mathf.Lerp(leftDropZ, 68f, _wallRunBlend);
                    rightDropZ = Mathf.Lerp(rightDropZ, 48f, _wallRunBlend);
                    leftElbowFlex = Mathf.Lerp(leftElbowFlex, 82f, _wallRunBlend);
                    rightElbowFlex = Mathf.Lerp(rightElbowFlex, 34f, _wallRunBlend);
                }
            }

            // 6) Landing compression arms
            if (_landingCompressBlend > 0.01f)
            {
                leftDropZ = Mathf.Lerp(leftDropZ, 56f, _landingCompressBlend);
                rightDropZ = Mathf.Lerp(rightDropZ, 56f, _landingCompressBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, 42f, _landingCompressBlend);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, 42f, _landingCompressBlend);
            }

            // 7) Deep Wide Athletic Squat Balance Arms (Exclusively Slam-Bounce impact)
            //    Extend both arms outward & slightly downward past the wide knees with soft elbow bend and clean skirt/knee clearance
            if (deepSquatW > 0.01f)
            {
                leftDropZ = Mathf.Lerp(leftDropZ, 52f, deepSquatW);
                rightDropZ = Mathf.Lerp(rightDropZ, 52f, deepSquatW);
                leftPitchX = Mathf.Lerp(leftPitchX, -32f, deepSquatW);
                rightPitchX = Mathf.Lerp(rightPitchX, -32f, deepSquatW);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, 32f, deepSquatW);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, 32f, deepSquatW);
            }

            // Subtle outward backswing & lateral hip-sway clearance so elbows/forearms/hands never pass through hips or skirts
            float leftBackLift = Mathf.Max(0f, leftPitchX) * (0.16f + skirtClearance * 0.06f);
            float rightBackLift = Mathf.Max(0f, rightPitchX) * (0.16f + skirtClearance * 0.06f);
            float leftHipClear = Mathf.Max(0f, -lowerSwing) * (4.5f + skirtClearance * 2.5f);
            float rightHipClear = Mathf.Max(0f, lowerSwing) * (4.5f + skirtClearance * 2.5f);

            leftDropZ = Mathf.Clamp(leftDropZ - leftBackLift - leftHipClear, 36f, 67.5f);
            rightDropZ = Mathf.Clamp(rightDropZ - rightBackLift - rightHipClear, 36f, 67.5f);

            // Subtle outward yaw flare & gentle forearm clearance so hands hang cleanly outside wide tiered skirts & splayed knees
            float leftOutYaw = Mathf.Lerp(-Mathf.Max(0f, leftPitchX) * (0.14f + skirtClearance * 0.06f), -8f, deepSquatW);
            float rightOutYaw = Mathf.Lerp(Mathf.Max(0f, rightPitchX) * (0.14f + skirtClearance * 0.06f), 8f, deepSquatW);
            float skirtForearmOut = skirtClearance * (1f - _sprintBlend * 0.55f) * 2.5f;
            float leftForearmOut = Mathf.Lerp(skirtForearmOut + Mathf.Max(0f, leftPitchX) * 0.08f, 3.0f, deepSquatW);
            float rightForearmOut = Mathf.Lerp(skirtForearmOut + Mathf.Max(0f, rightPitchX) * 0.08f, 3.0f, deepSquatW);

            Quaternion desiredLUpperArmRot = _lUpperArmBindRot * Quaternion.Euler(leftPitchX, leftOutYaw, leftDropZ);
            Quaternion desiredRUpperArmRot = _rUpperArmBindRot * Quaternion.Euler(rightPitchX, rightOutYaw, -rightDropZ);
            Quaternion desiredLLowerArmRot = _lLowerArmBindRot * Quaternion.Euler(0f, leftElbowFlex, -leftForearmOut);
            Quaternion desiredRLowerArmRot = _rLowerArmBindRot * Quaternion.Euler(0f, -rightElbowFlex, rightForearmOut);

            // --- SOFT WRIST FOLLOW-THROUGH & RELAXED / ATHLETIC / SQUAT-BALANCE HAND POSING ---
            float leftArmVel = _poseInitialized && dt > 1e-4f ? (leftPitchX - _prevLeftPitchX) / dt : 0f;
            float rightArmVel = _poseInitialized && dt > 1e-4f ? (rightPitchX - _prevRightPitchX) / dt : 0f;
            _prevLeftPitchX = leftPitchX;
            _prevRightPitchX = rightPitchX;

            float targetLWristLag = Mathf.Clamp(-leftArmVel * 0.055f, -14f, 14f) * (1f - deepSquatW * 0.7f);
            float targetRWristLag = Mathf.Clamp(-rightArmVel * 0.055f, -14f, 14f) * (1f - deepSquatW * 0.7f);
            float wristFollowT = 1f - Mathf.Exp(-12f * dt);
            _leftWristLag = Mathf.Lerp(_leftWristLag, targetLWristLag, wristFollowT);
            _rightWristLag = Mathf.Lerp(_rightWristLag, targetRWristLag, wristFollowT);

            // Normal resting/sprint wrist softness -> deep squat open palms angled outward & slightly upward for balance
            float baseHandCupZ = Mathf.Lerp(2.0f, 1.0f, _sprintBlend) + idleBreath * 1.0f;
            float baseHandTwistX = Mathf.Lerp(-6f, 8f, _sprintBlend);
            float handCupZ = Mathf.Lerp(baseHandCupZ, -24f, deepSquatW);
            float handTwistX = Mathf.Lerp(baseHandTwistX, -48f, deepSquatW);
            Quaternion desiredLHandRot = _lHandBindRot * Quaternion.Euler(handTwistX, _leftWristLag, handCupZ);
            Quaternion desiredRHandRot = _rHandBindRot * Quaternion.Euler(handTwistX, -_rightWristLag, -handCupZ);

            // --- LEGS: Run / Sprint Stride -> Seated Ground Slide (C) -> Continuous Jump Arc -> Landing -> Deep Wide Athletic Squat (Slam-Bounce only) ---
            float strideAmp = Mathf.Lerp(40f, 48f, _sprintBlend);
            float lHipX = -swing * strideAmp - _crouchBlend * 38f - _landingCompressBlend * 18f;
            float rHipX = swing * strideAmp - _crouchBlend * 38f - _landingCompressBlend * 18f;
            float lKneeX = Mathf.Max(0f, swing * (strideAmp + 4f)) + _crouchBlend * 62f + _landingCompressBlend * 34f;
            float rKneeX = Mathf.Max(0f, -swing * (strideAmp + 4f)) + _crouchBlend * 62f + _landingCompressBlend * 34f;
            float lHipYaw = 0f;
            float rHipYaw = 0f;

            // Seated Ground Slide (C): both legs extended forward along the floor with slight natural knee bend (boots skimming cleanly above y = 0)
            if (_slideBlend > 0.01f)
            {
                lHipX = Mathf.Lerp(lHipX, -96f, _slideBlend);
                rHipX = Mathf.Lerp(rHipX, -95f, _slideBlend);
                lKneeX = Mathf.Lerp(lKneeX, 11f, _slideBlend);
                rKneeX = Mathf.Lerp(rKneeX, 13f, _slideBlend);
                lHipYaw = Mathf.Lerp(lHipYaw, -5f, _slideBlend);
                rHipYaw = Mathf.Lerp(rHipYaw, 5f, _slideBlend);
            }

            if (_airBlend > 0.01f)
            {
                // Rising: strong athletic bounding stride
                float lRiseHip = _jumpLeadSign > 0 ? -60f : 40f;
                float rRiseHip = _jumpLeadSign > 0 ? 40f : -60f;
                float lRiseKnee = _jumpLeadSign > 0 ? 86f : 90f;
                float rRiseKnee = _jumpLeadSign > 0 ? 90f : 86f;

                // Apex: fluid floating relaxation
                float lApexHip = _jumpLeadSign > 0 ? -36f : 18f;
                float rApexHip = _jumpLeadSign > 0 ? 18f : -36f;
                float lApexKnee = _jumpLeadSign > 0 ? 60f : 66f;
                float rApexKnee = _jumpLeadSign > 0 ? 66f : 60f;

                // Falling: reaching downward cleanly to anticipate landing + subtle micro-sway
                float lFallHip = (_jumpLeadSign > 0 ? -24f : -10f) + airWave * 0.7f;
                float rFallHip = (_jumpLeadSign > 0 ? -10f : -24f) - airWave * 0.7f;
                float lFallKnee = (_jumpLeadSign > 0 ? 34f : 26f) + Mathf.Abs(airWave) * 0.5f;
                float rFallKnee = (_jumpLeadSign > 0 ? 26f : 34f) + Mathf.Abs(airWave) * 0.5f;

                float jumpLHip = lRiseHip * riseW + lApexHip * apexW + lFallHip * fallW + airWave * 0.4f;
                float jumpRHip = rRiseHip * riseW + rApexHip * apexW + rFallHip * fallW - airWave * 0.4f;
                float jumpLKnee = lRiseKnee * riseW + lApexKnee * apexW + lFallKnee * fallW;
                float jumpRKnee = rRiseKnee * riseW + rApexKnee * apexW + rFallKnee * fallW;

                lHipX = Mathf.Lerp(lHipX, jumpLHip, _airBlend);
                rHipX = Mathf.Lerp(rHipX, jumpRHip, _airBlend);
                lKneeX = Mathf.Lerp(lKneeX, jumpLKnee, _airBlend);
                rKneeX = Mathf.Lerp(rKneeX, jumpRKnee, _airBlend);
            }

            // Keep legs cleanly upright beneath center of gravity on grounded strafes (counter-rolling the
            // proportionate ±10.5° hip roll so boots plant vertically under her), with subtle trailing bias in air.
            float thighSwingGain = Mathf.Lerp(-9.5f, 3.5f, _airBlend);
            float lHipRollZ = lowerSwing * thighSwingGain - lowerSwingAbs * 1.0f;
            float rHipRollZ = lowerSwing * thighSwingGain + lowerSwingAbs * 1.0f;
            float swingKneeFlex = lowerSwingAbs * (1f - _airBlend) * 3.0f;
            lKneeX += swingKneeFlex;
            rKneeX += swingKneeFlex;

            // Deep Wide Athletic Squat (Slam-Bounce impact & Slide-compress):
            // Thighs flexed sharply up (-112 deg in Hips space), splayed wide (±36 deg abduction/turnout),
            // deep 124 deg knee bend so knees sit wide to the sides and shins plant feet directly beneath hips on y = 0.
            if (deepSquatW > 0.01f)
            {
                lHipX = Mathf.Lerp(lHipX, -112f, deepSquatW);
                rHipX = Mathf.Lerp(rHipX, -112f, deepSquatW);
                lKneeX = Mathf.Lerp(lKneeX, 124f, deepSquatW);
                rKneeX = Mathf.Lerp(rKneeX, 124f, deepSquatW);
                lHipYaw = Mathf.Lerp(lHipYaw, -36f, deepSquatW);
                rHipYaw = Mathf.Lerp(rHipYaw, 36f, deepSquatW);
                lHipRollZ = Mathf.Lerp(lHipRollZ, 0f, deepSquatW);
                rHipRollZ = Mathf.Lerp(rHipRollZ, 0f, deepSquatW);
            }

            Quaternion desiredLUpperLegRot = _lUpperLegBindRot * Quaternion.Euler(lHipX, lHipYaw, lHipRollZ);
            Quaternion desiredRUpperLegRot = _rUpperLegBindRot * Quaternion.Euler(rHipX, rHipYaw, rHipRollZ);
            Quaternion desiredLLowerLegRot = _lLowerLegBindRot * Quaternion.Euler(lKneeX, 0f, 0f);
            Quaternion desiredRLowerLegRot = _rLowerLegBindRot * Quaternion.Euler(rKneeX, 0f, 0f);

            // --- SMOOTH QUATERNION SLERP ACROSS POSE TRANSITIONS ---
            // Keep Hips/Torso tracking responsive yet smoothly damped; after a pose-hold or on landing,
            // snap decisively into a balanced confident stance rather than mushy floaty interpolation!
            float snapBoost = _postHoldSnapBoostTimer > 0f || _landingCompressBlend > 0.25f ? 32f : 19f;
            float limbSlerpRate = deepSquatW > 0.35f ? 28f : snapBoost;
            float hipSlerpRate = deepSquatW > 0.35f ? 26f : Mathf.Max(20f, snapBoost * 0.9f);
            float slerpT = _poseInitialized ? (1f - Mathf.Exp(-limbSlerpRate * dt)) : 1f;
            float hipT = _poseInitialized ? (1f - Mathf.Exp(-hipSlerpRate * dt)) : 1f;
            _poseInitialized = true;

            _smoothedHipsPos = Vector3.Lerp(_smoothedHipsPos, desiredHipsPos, hipT);
            _smoothedHipsRot = Quaternion.Slerp(_smoothedHipsRot, desiredHipsRot, hipT);
            _smoothedSpineRot = Quaternion.Slerp(_smoothedSpineRot, desiredSpineRot, hipT);
            _smoothedChestRot = Quaternion.Slerp(_smoothedChestRot, desiredChestRot, hipT);
            _smoothedUpperChestRot = Quaternion.Slerp(_smoothedUpperChestRot, desiredUpperChestRot, hipT);
            _smoothedNeckRot = Quaternion.Slerp(_smoothedNeckRot, desiredNeckRot, hipT);
            _smoothedHeadRot = Quaternion.Slerp(_smoothedHeadRot, desiredHeadRot, hipT);
            _smoothedLUpperArmRot = Quaternion.Slerp(_smoothedLUpperArmRot, desiredLUpperArmRot, slerpT);
            _smoothedRUpperArmRot = Quaternion.Slerp(_smoothedRUpperArmRot, desiredRUpperArmRot, slerpT);
            _smoothedLLowerArmRot = Quaternion.Slerp(_smoothedLLowerArmRot, desiredLLowerArmRot, slerpT);
            _smoothedRLowerArmRot = Quaternion.Slerp(_smoothedRLowerArmRot, desiredRLowerArmRot, slerpT);
            _smoothedLHandRot = Quaternion.Slerp(_smoothedLHandRot, desiredLHandRot, slerpT);
            _smoothedRHandRot = Quaternion.Slerp(_smoothedRHandRot, desiredRHandRot, slerpT);
            _smoothedLUpperLegRot = Quaternion.Slerp(_smoothedLUpperLegRot, desiredLUpperLegRot, slerpT);
            _smoothedRUpperLegRot = Quaternion.Slerp(_smoothedRUpperLegRot, desiredRUpperLegRot, slerpT);
            _smoothedLLowerLegRot = Quaternion.Slerp(_smoothedLLowerLegRot, desiredLLowerLegRot, slerpT);
            _smoothedRLowerLegRot = Quaternion.Slerp(_smoothedRLowerLegRot, desiredRLowerLegRot, slerpT);

            ApplySmoothedBonePose();

            // --- FLAT PLANTED FEET WITH OUTWARD TOE TURNOUT & EXACT y = 0 FLOOR CONTACT ---
            if (_leftFoot != null && _rightFoot != null)
            {
                Quaternion rootRot = vrmInstance != null ? vrmInstance.transform.rotation : (yawRoot != null ? yawRoot.rotation : transform.rotation);
                Quaternion desiredLFoot = _lFootBindRot;
                Quaternion desiredRFoot = _rFootBindRot;

                if (deepSquatW > 0.005f && _leftLowerLeg != null && _rightLowerLeg != null)
                {
                    Quaternion flatLWorld = rootRot * Quaternion.Euler(0f, -34f, 0f) * _lFootBindInRoot;
                    Quaternion flatRWorld = rootRot * Quaternion.Euler(0f, 34f, 0f) * _rFootBindInRoot;
                    Quaternion flatLLocal = Quaternion.Inverse(_leftLowerLeg.rotation) * flatLWorld;
                    Quaternion flatRLocal = Quaternion.Inverse(_rightLowerLeg.rotation) * flatRWorld;
                    desiredLFoot = Quaternion.Slerp(_lFootBindRot, flatLLocal, deepSquatW);
                    desiredRFoot = Quaternion.Slerp(_rFootBindRot, flatRLocal, deepSquatW);
                }

                _smoothedLFootRot = Quaternion.Slerp(_smoothedLFootRot, desiredLFoot, slerpT);
                _smoothedRFootRot = Quaternion.Slerp(_smoothedRFootRot, desiredRFoot, slerpT);
                _leftFoot.localRotation = _smoothedLFootRot;
                _rightFoot.localRotation = _smoothedRFootRot;

                // Keep boot/shoe soles planted flush on y = 0 across all 4 cast heights & squash scales (zero floor sink or float)
                if (deepSquatW > 0.01f && vrmInstance != null)
                {
                    float rootY = vrmInstance.transform.position.y;
                    float targetFootWorldY = rootY + _footBindRootY * vrmInstance.transform.lossyScale.y;
                    float minFootY = Mathf.Min(_leftFoot.position.y, _rightFoot.position.y);
                    float deltaWorldY = targetFootWorldY - minFootY;
                    float parentScaleY = _hips.parent != null ? Mathf.Max(0.25f, _hips.parent.lossyScale.y) : 1f;
                    _hips.localPosition = _smoothedHipsPos + new Vector3(0f, (deltaWorldY / parentScaleY) * deepSquatW, 0f);
                }
            }

            // --- RELAXED RESTING FINGER CURL -> LOOSE ATHLETIC SPRINT FIST / OPEN SQUAT BALANCE PALMS ---
            UpdateFingerPoses(dt, idleBreath, deepSquatW);

            // --- MULTI-SEGMENT DRAPED VEIL & TAIL CLOTH SWAY ---
            UpdateVeilClothChain(dt);
            UpdateTailClothChain(dt);

            // --- PROFILE-SCALED ZZZ DYNAMIC SPRINGBONE JIGGLE, EVENT IMPULSES & STOP-ADAPTIVE DAMPING ---
            UpdateDynamicSpringBones(runFactor, swing);
        }

        private void ApplySmoothedBonePose()
        {
            _hips.localPosition = _smoothedHipsPos;
            _hips.localRotation = _smoothedHipsRot;
            if (_spine != null) _spine.localRotation = _smoothedSpineRot;
            if (_chest != null) _chest.localRotation = _smoothedChestRot;
            if (_upperChest != null) _upperChest.localRotation = _smoothedUpperChestRot;
            if (_neck != null) _neck.localRotation = _smoothedNeckRot;
            if (_head != null)
            {
                _head.localRotation = _smoothedHeadRot;
                _head.localScale = _isFirstPerson ? new Vector3(0.001f, 0.001f, 0.001f) : Vector3.one;
            }
            if (_leftUpperArm != null) _leftUpperArm.localRotation = _smoothedLUpperArmRot;
            if (_rightUpperArm != null) _rightUpperArm.localRotation = _smoothedRUpperArmRot;
            if (_leftLowerArm != null) _leftLowerArm.localRotation = _smoothedLLowerArmRot;
            if (_rightLowerArm != null) _rightLowerArm.localRotation = _smoothedRLowerArmRot;
            if (_leftHand != null) _leftHand.localRotation = _smoothedLHandRot;
            if (_rightHand != null) _rightHand.localRotation = _smoothedRHandRot;
            if (_leftUpperLeg != null) _leftUpperLeg.localRotation = _smoothedLUpperLegRot;
            if (_rightUpperLeg != null) _rightUpperLeg.localRotation = _smoothedRUpperLegRot;
            if (_leftLowerLeg != null) _leftLowerLeg.localRotation = _smoothedLLowerLegRot;
            if (_rightLowerLeg != null) _rightLowerLeg.localRotation = _smoothedRLowerLegRot;
        }

        private void UpdateMicroEyeAndBlinkLiveliness(float dt)
        {
            // 1. Damped micro eye/pupil settle rebound on extreme Slam-Bounce / Speed Pole launches
            if (_leftEye != null || _rightEye != null)
            {
                const float eyeK = 220f;
                const float eyeDamp = 18f;
                Vector2 acc = -eyeK * _eyeReboundOffsetDeg - eyeDamp * _eyeReboundVelDeg;
                _eyeReboundVelDeg += acc * dt;
                _eyeReboundOffsetDeg = Vector2.ClampMagnitude(_eyeReboundOffsetDeg + _eyeReboundVelDeg * dt, 4.0f);

                Vector2 totalEyeDeg = _eyeReboundOffsetDeg + (_isDatePoseMode ? _dateEyeGazeCurrentDeg : Vector2.zero);
                totalEyeDeg.x = Mathf.Clamp(totalEyeDeg.x, -9.0f, 9.0f);
                totalEyeDeg.y = Mathf.Clamp(totalEyeDeg.y, -6.5f, 6.5f);
                Quaternion eyeDelta = Quaternion.Euler(-totalEyeDeg.y, totalEyeDeg.x, 0f);
                if (_leftEye != null) _leftEye.localRotation = _lEyeBindRot * eyeDelta;
                if (_rightEye != null) _rightEye.localRotation = _rEyeBindRot * eyeDelta;
            }

            // 2. Smooth periodic eye blinks + brief impact squint/blink reaction (non-destructive over active mood!)
            if (vrmInstance == null || vrmInstance.Runtime == null || vrmInstance.Runtime.Expression == null)
                return;

            float blinkWeight = 0f;
            if (_impactBlinkTimer > 0f)
            {
                _impactBlinkTimer = Mathf.Max(0f, _impactBlinkTimer - dt);
                float u = Mathf.Clamp01(_impactBlinkTimer / 0.14f);
                blinkWeight = Mathf.Sin(u * Mathf.PI) * 0.72f;
            }
            else if (!_isWipeoutFrozen)
            {
                if (_blinkPhase > 0f)
                {
                    _blinkPhase += dt / 0.15f;
                    if (_blinkPhase >= 1f)
                    {
                        _blinkPhase = 0f;
                        _blinkCountdown = UnityEngine.Random.Range(3.2f, 5.6f);
                    }
                    else
                    {
                        blinkWeight = Mathf.Sin(_blinkPhase * Mathf.PI);
                    }
                }
                else
                {
                    _blinkCountdown -= dt;
                    if (_blinkCountdown <= 0f)
                        _blinkPhase = 0.001f;
                }
            }

            // Attenuate blink slightly if smiling deeply so eyes don't double-close awkwardly
            if (_currentMood == VrmExpressionMood.Happy && _currentMoodWeight > 0.5f)
                blinkWeight *= 0.45f;

            vrmInstance.Runtime.Expression.SetWeight(ExpressionKey.Blink, Mathf.Clamp01(blinkWeight));
        }

        private void UpdateFingerPoses(float dt, float idleBreath, float deepSquatW)
        {
            float targetFist = _isDatePoseMode ? 0f : Mathf.Clamp01(_sprintBlend) * (1f - deepSquatW);
            _fistBlend = Mathf.Lerp(_fistBlend, targetFist, 1f - Mathf.Exp(-11f * dt));
            _squatOpenHandBlend = Mathf.Lerp(_squatOpenHandBlend, _isDatePoseMode ? 0f : deepSquatW, 1f - Mathf.Exp(-16f * dt));

            // Base curl angles: relaxed idle/walk (Prox 20-28, Inter 25-35, Distal 15-20) -> loose sprint fist -> open squat balance palms
            float breathCurl = idleBreath * 1.6f * (1f - _fistBlend) * (1f - _squatOpenHandBlend);
            float baseProx = Mathf.Lerp(Mathf.Lerp(23.5f, 58f, _fistBlend), 10f, _squatOpenHandBlend) + breathCurl;
            float baseInter = Mathf.Lerp(Mathf.Lerp(29.5f, 70f, _fistBlend), 12f, _squatOpenHandBlend) + breathCurl;
            float baseDistal = Mathf.Lerp(Mathf.Lerp(17.5f, 44f, _fistBlend), 8f, _squatOpenHandBlend);

            // Relaxed inward thumb opposition -> loose fist wrap -> softly opened squat balance thumb
            float thumbProxY = Mathf.Lerp(Mathf.Lerp(14f, 26f, _fistBlend), 8f, _squatOpenHandBlend);
            float thumbProxZ = Mathf.Lerp(Mathf.Lerp(26f, 44f, _fistBlend), 14f, _squatOpenHandBlend);
            float thumbInterZ = Mathf.Lerp(Mathf.Lerp(16f, 34f, _fistBlend), 10f, _squatOpenHandBlend);
            float thumbDistalZ = Mathf.Lerp(Mathf.Lerp(12f, 24f, _fistBlend), 8f, _squatOpenHandBlend);

            ApplyHandFingers(_leftFingerBones, _leftFingerBinds, isLeft: true, baseProx, baseInter, baseDistal, thumbProxY, thumbProxZ, thumbInterZ, thumbDistalZ);
            ApplyHandFingers(_rightFingerBones, _rightFingerBinds, isLeft: false, baseProx, baseInter, baseDistal, thumbProxY, thumbProxZ, thumbInterZ, thumbDistalZ);
        }

        private static void ApplyHandFingers(
            Transform[] bones,
            Quaternion[] binds,
            bool isLeft,
            float baseProx,
            float baseInter,
            float baseDistal,
            float thumbProxY,
            float thumbProxZ,
            float thumbInterZ,
            float thumbDistalZ)
        {
            float sign = isLeft ? 1f : -1f;

            // Thumb (indices 0, 1, 2): tucks cleanly inward alongside index finger (+sign*Z) & curves toward palm (+sign*Y)
            if (bones[0] != null) bones[0].localRotation = binds[0] * Quaternion.Euler(0f, sign * thumbProxY, sign * thumbProxZ);
            if (bones[1] != null) bones[1].localRotation = binds[1] * Quaternion.Euler(0f, sign * thumbProxY * 0.6f, sign * thumbInterZ);
            if (bones[2] != null) bones[2].localRotation = binds[2] * Quaternion.Euler(0f, 0f, sign * thumbDistalZ);

            // Index (1), Middle (2), Ring (3), Little (4): curl inward toward palm around +/-Z with natural cascade
            for (int f = 1; f < 5; f++)
            {
                float cascade = FingerCascade[f];
                int idx = f * 3;
                if (bones[idx] != null)
                    bones[idx].localRotation = binds[idx] * Quaternion.Euler(0f, 0f, sign * baseProx * cascade);
                if (bones[idx + 1] != null)
                    bones[idx + 1].localRotation = binds[idx + 1] * Quaternion.Euler(0f, 0f, sign * baseInter * cascade);
                if (bones[idx + 2] != null)
                    bones[idx + 2].localRotation = binds[idx + 2] * Quaternion.Euler(0f, 0f, sign * baseDistal * cascade);
            }
        }

        private void ConfigureVrmSpringBones()
        {
            if (vrmInstance == null || vrmInstance.SpringBone == null || !_bonesCached)
                return;

            // Step 1: Configure colliders and joint settings once
            if (!_springBonesConfigured)
            {
                _springBonesConfigured = true;
                _bustJoints.Clear();
                _skirtJoints.Clear();
                _hairJoints.Clear();
                _clothJoints.Clear();

                float upperMass = _profile != null ? _profile.upperTorsoMass : 1.0f;
                float gluteMass = _profile != null ? _profile.glutealMass : 1.0f;
                float upperNorm = Mathf.Clamp01((upperMass - 0.5f) / 1.5f);
                float gluteNorm = Mathf.Clamp01((gluteMass - 0.5f) / 1.5f);

                var skirtColliderGroups = new List<VRM10SpringBoneColliderGroup>();
                VRM10SpringBoneColliderGroup chestAntiClipGroup = null;

                // 0. UpperChest anti-clipping collider group for Bust SpringBones (prevents inward torso/clothing clipping!)
                Transform chestHost = _upperChest != null ? _upperChest : _chest;
                if (chestHost != null)
                {
                    chestAntiClipGroup = chestHost.gameObject.AddComponent<VRM10SpringBoneColliderGroup>();
                    chestAntiClipGroup.Name = "BustAntiClipChestColliders";
                    // Seated strictly behind the anterior ribcage plane so bust joints NEVER collide at rest,
                    // while still blocking inward collapse into the torso/clothing on heavy Slam-Bounce impacts.
                    chestAntiClipGroup.Colliders = new List<VRM10SpringBoneCollider>
                    {
                        AddSphereCollider(chestHost, new Vector3(0f, -0.022f, -0.036f), 0.068f),
                        AddSphereCollider(chestHost, new Vector3(-0.050f, -0.028f, -0.034f), 0.042f),
                        AddSphereCollider(chestHost, new Vector3(0.050f, -0.028f, -0.034f), 0.042f)
                    };
                    if (!vrmInstance.SpringBone.ColliderGroups.Contains(chestAntiClipGroup))
                        vrmInstance.SpringBone.ColliderGroups.Add(chestAntiClipGroup);
                }

                // 1. Pelvis & rear-offset glute colliders on Hips (derived from actual UpperLeg positions)
                if (_hips != null)
                {
                    Vector3 lHipLocal = _leftUpperLeg != null ? _hips.InverseTransformPoint(_leftUpperLeg.position) : new Vector3(-0.075f, -0.04f, 0f);
                    Vector3 rHipLocal = _rightUpperLeg != null ? _hips.InverseTransformPoint(_rightUpperLeg.position) : new Vector3(0.075f, -0.04f, 0f);

                    var hipsGroup = _hips.gameObject.AddComponent<VRM10SpringBoneColliderGroup>();
                    hipsGroup.Name = "SkirtHipsAndGluteColliders";
                    hipsGroup.Colliders = new List<VRM10SpringBoneCollider>
                    {
                        // Centered pelvis/crotch midline blocker capsule spanning between the upper thighs
                        AddCapsuleCollider(_hips, new Vector3(0.000f, -0.020f, -0.015f), new Vector3(0.000f, -0.185f, -0.022f), 0.084f),
                        // Smooth rear-offset glute spheres so the rear skirt drapes cleanly over buttocks
                        AddSphereCollider(_hips, new Vector3(lHipLocal.x * 0.90f, lHipLocal.y - 0.045f, -0.068f), 0.076f),
                        AddSphereCollider(_hips, new Vector3(rHipLocal.x * 0.90f, rHipLocal.y - 0.045f, -0.068f), 0.076f)
                    };
                    skirtColliderGroups.Add(hipsGroup);
                }

                // 2. Thigh Capsule colliders aligned directly along actual LeftLowerLeg / RightLowerLeg bone axes
                if (_leftUpperLeg != null)
                {
                    Vector3 lBoneVec = _leftLowerLeg != null
                        ? _leftUpperLeg.InverseTransformPoint(_leftLowerLeg.position)
                        : new Vector3(0f, -0.388f, 0f);
                    var leftGroup = _leftUpperLeg.gameObject.AddComponent<VRM10SpringBoneColliderGroup>();
                    leftGroup.Name = "SkirtLeftThighCapsule";
                    leftGroup.Colliders = new List<VRM10SpringBoneCollider>
                    {
                        AddCapsuleCollider(_leftUpperLeg, Vector3.zero, lBoneVec * 0.86f, 0.078f)
                    };
                    skirtColliderGroups.Add(leftGroup);
                }

                if (_rightUpperLeg != null)
                {
                    Vector3 rBoneVec = _rightLowerLeg != null
                        ? _rightUpperLeg.InverseTransformPoint(_rightLowerLeg.position)
                        : new Vector3(0f, -0.388f, 0f);
                    var rightGroup = _rightUpperLeg.gameObject.AddComponent<VRM10SpringBoneColliderGroup>();
                    rightGroup.Name = "SkirtRightThighCapsule";
                    rightGroup.Colliders = new List<VRM10SpringBoneCollider>
                    {
                        AddCapsuleCollider(_rightUpperLeg, Vector3.zero, rBoneVec * 0.86f, 0.078f)
                    };
                    skirtColliderGroups.Add(rightGroup);
                }

                foreach (var cg in skirtColliderGroups)
                {
                    if (!vrmInstance.SpringBone.ColliderGroups.Contains(cg))
                        vrmInstance.SpringBone.ColliderGroups.Add(cg);
                }

                bool hasLegacyCoatSkirt = false;
                var springsToRemove = new List<Vrm10InstanceSpringBone.Spring>();

                foreach (var spring in vrmInstance.SpringBone.Springs)
                {
                    if (spring == null || spring.Joints == null || spring.Joints.Count == 0) continue;

                    bool isBust = spring.Name != null && (spring.Name.IndexOf("Bust", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                          spring.Name.IndexOf("Breast", System.StringComparison.OrdinalIgnoreCase) >= 0);
                    bool isSkirt = false;
                    bool isHair = spring.Name != null && spring.Name.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    for (int i = 0; i < spring.Joints.Count; i++)
                    {
                        var j = spring.Joints[i];
                        if (j == null) continue;
                        if (j.name.IndexOf("Bust", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            j.name.IndexOf("Breast", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            isBust = true;
                            break;
                        }
                        if (j.name.IndexOf("Skirt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            j.name.IndexOf("Coat", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            isSkirt = true;
                            break;
                        }
                        if (j.name.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0)
                            isHair = true;
                    }

                    // --- A) BUST SPRINGBONES (J_Sec_L_Bust1/2, J_Sec_R_Bust1/2): Profile-scaled from TorsoMass! ---
                    // Kora (1.9): pronounced lively bounce | Vexa (1.8): expressive high-energy bounce |
                    // Solana (0.7): controlled upper | Lumi (0.6): tight sporty minimal overshoot
                    if (isBust)
                    {
                        if (chestAntiClipGroup != null && !spring.ColliderGroups.Contains(chestAntiClipGroup))
                            spring.ColliderGroups.Add(chestAntiClipGroup);

                        float sideSign = 0f;
                        string rName = spring.Joints[0] != null ? spring.Joints[0].name : string.Empty;
                        if (rName.IndexOf("_L_", System.StringComparison.OrdinalIgnoreCase) >= 0) sideSign = -1f;
                        else if (rName.IndexOf("_R_", System.StringComparison.OrdinalIgnoreCase) >= 0) sideSign = 1f;

                        float rootStiff = Mathf.Lerp(1.55f, 0.40f, upperNorm);
                        float midStiff = Mathf.Lerp(1.38f, 0.30f, upperNorm);
                        float baseDrag = Mathf.Lerp(0.76f, 0.23f, upperNorm);
                        float baseGrav = Mathf.Lerp(0.02f, 0.14f, upperNorm);
                        float coneDeg = Mathf.Lerp(7.5f, 22.0f, upperNorm);

                        int activeCount = Mathf.Max(1, spring.Joints.Count - 1);
                        for (int i = 0; i < spring.Joints.Count; i++)
                        {
                            VRM10SpringBoneJoint j = spring.Joints[i];
                            if (j == null) continue;
                            bool isEnd = i == spring.Joints.Count - 1 && j.name.EndsWith("_end");
                            float jf = activeCount > 1 ? Mathf.Clamp01((float)i / (activeCount - 1)) : 0f;
                            float stiff = isEnd ? 1.0f : Mathf.Lerp(rootStiff, midStiff, jf);
                            float drag = isEnd ? 0.50f : Mathf.Clamp(baseDrag - jf * 0.02f, 0.18f, 0.85f);
                            float grav = isEnd ? 0f : baseGrav * (1f + jf * 0.15f);
                            float coneRad = isEnd ? 0f : coneDeg * Mathf.Deg2Rad;

                            j.m_stiffnessForce = stiff;
                            j.m_dragForce = drag;
                            j.m_gravityPower = grav;
                            j.m_gravityDir = Vector3.down;
                            j.m_anglelimitType = isEnd ? AnglelimitTypes.None : AnglelimitTypes.Cone;
                            j.m_pitch = coneRad;
                            j.m_yaw = coneRad;

                            if (!isEnd)
                            {
                                _bustJoints.Add(new TrackedSpringJoint
                                {
                                    Transform = j.transform,
                                    BaseStiffness = stiff,
                                    BaseDrag = drag,
                                    BaseGravity = grav,
                                    Radius = j.m_jointRadius,
                                    SideSign = sideSign,
                                    JointFactor = jf,
                                    ConeLimitRad = coneRad,
                                    LimitOffset = j.m_limitSpaceOffset
                                });
                            }
                        }
                        continue;
                    }

                    // --- B) HAIR SPRINGBONES: Profile-scaled lively flow + clean stop settle ---
                    if (isHair && !isSkirt)
                    {
                        bool isRearHair = false;
                        if (_head != null)
                        {
                            VRM10SpringBoneJoint jFirst = spring.Joints[0];
                            VRM10SpringBoneJoint jLast = spring.Joints[spring.Joints.Count - 1];
                            float zFirst = jFirst != null ? _head.InverseTransformPoint(jFirst.transform.position).z : 0f;
                            float zLast = jLast != null ? _head.InverseTransformPoint(jLast.transform.position).z : 0f;
                            isRearHair = zFirst < -0.02f || zLast < -0.04f;
                        }

                        float hairEnergy = Mathf.Max(upperNorm, gluteNorm);
                        for (int i = 0; i < spring.Joints.Count; i++)
                        {
                            VRM10SpringBoneJoint j = spring.Joints[i];
                            if (j == null) continue;
                            bool isEnd = i == spring.Joints.Count - 1 && j.name.EndsWith("_end");
                            if (isRearHair)
                            {
                                j.m_stiffnessForce = Mathf.Lerp(2.35f, 1.55f, hairEnergy);
                                j.m_dragForce = Mathf.Lerp(0.76f, 0.56f, hairEnergy);
                                j.m_gravityPower = Mathf.Lerp(0.45f, 0.62f, hairEnergy);
                                j.m_gravityDir = Vector3.down;
                            }
                            else
                            {
                                j.m_stiffnessForce = Mathf.Lerp(1.35f, 0.95f, hairEnergy);
                                j.m_dragForce = Mathf.Lerp(0.64f, 0.46f, hairEnergy);
                                j.m_gravityPower = Mathf.Lerp(0.28f, 0.42f, hairEnergy);
                                j.m_gravityDir = Vector3.down;
                            }

                            if (!isEnd)
                            {
                                _hairJoints.Add(new TrackedSpringJoint
                                {
                                    Transform = j.transform,
                                    BaseStiffness = j.m_stiffnessForce,
                                    BaseDrag = j.m_dragForce,
                                    BaseGravity = j.m_gravityPower,
                                    Radius = j.m_jointRadius,
                                    SideSign = 0f,
                                    JointFactor = spring.Joints.Count > 1 ? (float)i / (spring.Joints.Count - 1) : 0f,
                                    ConeLimitRad = 0f,
                                    LimitOffset = j.m_limitSpaceOffset
                                });
                            }
                        }
                        continue;
                    }

                    // --- C) OTHER CLOTHING (Vexa sleeves, hood, hood strings): Crisp balanced flow ---
                    if (!isSkirt)
                    {
                        float clothEnergy = Mathf.Max(upperNorm, gluteNorm);
                        for (int i = 0; i < spring.Joints.Count; i++)
                        {
                            VRM10SpringBoneJoint j = spring.Joints[i];
                            if (j == null) continue;
                            bool isEnd = i == spring.Joints.Count - 1 && j.name.EndsWith("_end");
                            j.m_stiffnessForce = Mathf.Lerp(0.95f, 0.45f, clothEnergy);
                            j.m_dragForce = Mathf.Lerp(0.76f, 0.56f, clothEnergy);
                            j.m_gravityPower = Mathf.Lerp(0.35f, 0.55f, clothEnergy);
                            j.m_gravityDir = Vector3.down;
                            if (!isEnd)
                            {
                                _clothJoints.Add(new TrackedSpringJoint
                                {
                                    Transform = j.transform,
                                    BaseStiffness = j.m_stiffnessForce,
                                    BaseDrag = j.m_dragForce,
                                    BaseGravity = j.m_gravityPower,
                                    Radius = j.m_jointRadius,
                                    SideSign = 0f,
                                    JointFactor = spring.Joints.Count > 1 ? (float)i / (spring.Joints.Count - 1) : 0f,
                                    ConeLimitRad = 0f,
                                    LimitOffset = j.m_limitSpaceOffset
                                });
                            }
                        }
                        continue;
                    }

                    // --- D) SKIRT / COAT-SKIRT SPRINGBONES: Profile-scaled from GluteMass! ---
                    // Detect VRoid long-coat ankle-height CoatSkirt chains (y < -0.35 in Hips space) vs real waist skirt chains
                    VRM10SpringBoneJoint rootJoint = spring.Joints[0];
                    bool isAnkleCoatTail = rootJoint != null && _hips != null &&
                                           _hips.InverseTransformPoint(rootJoint.transform.position).y < -0.35f;
                    if (isAnkleCoatTail)
                    {
                        hasLegacyCoatSkirt = true;
                        if (rootJoint.transform.parent != _hips)
                            rootJoint.transform.SetParent(_hips, true);
                        springsToRemove.Add(spring);
                        continue;
                    }

                    // Normal waist-level skirt springs (higher gluteMass -> weightier bounce; lower -> crisp sporty restraint)
                    if (rootJoint != null && _hips != null && rootJoint.transform.parent != _hips)
                        rootJoint.transform.SetParent(_hips, true);

                    for (int i = 0; i < spring.Joints.Count; i++)
                    {
                        VRM10SpringBoneJoint j = spring.Joints[i];
                        if (j == null) continue;
                        bool isEnd = i == spring.Joints.Count - 1 && j.name.EndsWith("_end");
                        float jf = spring.Joints.Count > 1 ? (float)i / (spring.Joints.Count - 1) : 0f;
                        j.m_stiffnessForce = Mathf.Lerp(Mathf.Lerp(0.62f, 0.22f, gluteNorm), Mathf.Lerp(0.42f, 0.08f, gluteNorm), jf);
                        j.m_dragForce = Mathf.Lerp(0.82f, 0.64f, gluteNorm);
                        j.m_gravityPower = Mathf.Lerp(0.85f, 1.10f, gluteNorm);
                        j.m_gravityDir = Vector3.down;
                        j.m_jointRadius = 0.028f;

                        if (!isEnd)
                        {
                            _skirtJoints.Add(new TrackedSpringJoint
                            {
                                Transform = j.transform,
                                BaseStiffness = j.m_stiffnessForce,
                                BaseDrag = j.m_dragForce,
                                BaseGravity = j.m_gravityPower,
                                Radius = j.m_jointRadius,
                                SideSign = 0f,
                                JointFactor = jf,
                                ConeLimitRad = 0f,
                                LimitOffset = j.m_limitSpaceOffset
                            });
                        }
                    }

                    spring.ColliderGroups.Clear();
                    foreach (var cg in skirtColliderGroups)
                        spring.ColliderGroups.Add(cg);
                }

                // If Solana's tiered skirt was rigid-skinned to UpperLegs (with only unused ankle-height CoatSkirt chains),
                // replace those ankle tails with 8 waist-height radial VRM10SpringBone chains skinned directly to her skirt
                // and bound to the bone-axis thigh Capsules + pelvis/glute colliders!
                if (hasLegacyCoatSkirt && _hips != null)
                {
                    foreach (var oldSp in springsToRemove)
                        vrmInstance.SpringBone.Springs.Remove(oldSp);

                    BuildWaistSkirtSpringBones(skirtColliderGroups);
                }
            }

            // Step 2: Reconstruct FastSpringBoneBuffer and retry until it returns true
            // (Vrm10Instance's async initialization may hold m_building=true on frame 0!)
            if (!_springBoneReconstructed && vrmInstance.Runtime != null && vrmInstance.Runtime.SpringBone != null)
            {
                if (vrmInstance.Runtime.SpringBone.ReconstructSpringBone())
                {
                    _springBoneReconstructed = true;
                }
            }
        }

        private void BuildWaistSkirtSpringBones(List<VRM10SpringBoneColliderGroup> skirtColliderGroups)
        {
            SkinnedMeshRenderer bodySmr = null;
            foreach (var r in vrmInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "Body") { bodySmr = r; break; }
            }
            if (bodySmr == null || bodySmr.sharedMesh == null || _hips == null) return;

            Mesh srcMesh = bodySmr.sharedMesh;
            Material[] mats = bodySmr.sharedMaterials;
            int topsSubmesh = -1;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                string mName = s < mats.Length && mats[s] != null ? mats[s].name : string.Empty;
                if (mName.IndexOf("Tops", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    topsSubmesh = s;
                    break;
                }
            }
            if (topsSubmesh < 0) return;

            // Identify bone indices for Hips and arm bones so we never touch sleeves
            Transform[] origBones = bodySmr.bones;
            int hipsBoneIdx = -1;
            var armBoneIndices = new HashSet<int>();
            for (int b = 0; b < origBones.Length; b++)
            {
                if (origBones[b] == null) continue;
                if (origBones[b] == _hips) hipsBoneIdx = b;
                string bn = origBones[b].name;
                if (bn.IndexOf("Arm", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    bn.IndexOf("Hand", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    bn.IndexOf("Shoulder", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    armBoneIndices.Add(b);
                }
            }
            if (hipsBoneIdx < 0) return;

            // Build 8 radial 3-joint VRM10SpringBone chains around the waistline (0..315 deg)
            const int chainCount = 8;
            var newBones = new List<Transform>(origBones);
            var newBindposes = new List<Matrix4x4>(srcMesh.bindposes);
            var chainJoint0Idx = new int[chainCount];
            var chainJoint1Idx = new int[chainCount];

            for (int c = 0; c < chainCount; c++)
            {
                float ang = (c * 360f / chainCount) * Mathf.Deg2Rad;
                float sinA = Mathf.Sin(ang);
                float cosA = Mathf.Cos(ang);

                // Waist root -> mid-tier -> hem tip matching the actual tiered skirt height (y = +0.015 to -0.205)
                Vector3 p0 = new Vector3(sinA * 0.115f, 0.015f, cosA * 0.105f);
                Vector3 p1 = new Vector3(sinA * 0.195f, -0.095f, cosA * 0.185f);
                Vector3 p2 = new Vector3(sinA * 0.255f, -0.205f, cosA * 0.245f);

                var j0Go = new GameObject($"J_Sec_SkirtRing_{c:00}_Root");
                j0Go.layer = _hips.gameObject.layer;
                j0Go.transform.SetParent(_hips, false);
                j0Go.transform.localPosition = p0;
                j0Go.transform.localRotation = Quaternion.identity;

                var j1Go = new GameObject($"J_Sec_SkirtRing_{c:00}_Mid");
                j1Go.layer = _hips.gameObject.layer;
                j1Go.transform.SetParent(j0Go.transform, false);
                j1Go.transform.localPosition = p1 - p0;
                j1Go.transform.localRotation = Quaternion.identity;

                var j2Go = new GameObject($"J_Sec_SkirtRing_{c:00}_HemEnd");
                j2Go.layer = _hips.gameObject.layer;
                j2Go.transform.SetParent(j1Go.transform, false);
                j2Go.transform.localPosition = p2 - p1;
                j2Go.transform.localRotation = Quaternion.identity;

                // Add VRM10SpringBoneJoint components with smooth, laterally-damped cloth physics
                var sj0 = j0Go.AddComponent<VRM10SpringBoneJoint>();
                sj0.m_stiffnessForce = 0.24f;
                sj0.m_dragForce = 0.72f;
                sj0.m_gravityPower = 1.08f;
                sj0.m_gravityDir = Vector3.down;
                sj0.m_jointRadius = 0.032f;

                var sj1 = j1Go.AddComponent<VRM10SpringBoneJoint>();
                sj1.m_stiffnessForce = 0.14f;
                sj1.m_dragForce = 0.72f;
                sj1.m_gravityPower = 1.08f;
                sj1.m_gravityDir = Vector3.down;
                sj1.m_jointRadius = 0.032f;

                var sj2 = j2Go.AddComponent<VRM10SpringBoneJoint>();
                sj2.m_stiffnessForce = 0.08f;
                sj2.m_dragForce = 0.72f;
                sj2.m_gravityPower = 1.08f;
                sj2.m_gravityDir = Vector3.down;
                sj2.m_jointRadius = 0.032f;

                var spring = new Vrm10InstanceSpringBone.Spring($"SolanaSkirt_{c:00}");
                spring.Joints.Add(sj0);
                spring.Joints.Add(sj1);
                spring.Joints.Add(sj2);
                foreach (var cg in skirtColliderGroups)
                    spring.ColliderGroups.Add(cg);
                vrmInstance.SpringBone.Springs.Add(spring);

                _skirtJoints.Add(new TrackedSpringJoint { Transform = j0Go.transform, BaseStiffness = sj0.m_stiffnessForce, BaseDrag = sj0.m_dragForce, BaseGravity = sj0.m_gravityPower, Radius = sj0.m_jointRadius, JointFactor = 0.0f });
                _skirtJoints.Add(new TrackedSpringJoint { Transform = j1Go.transform, BaseStiffness = sj1.m_stiffnessForce, BaseDrag = sj1.m_dragForce, BaseGravity = sj1.m_gravityPower, Radius = sj1.m_jointRadius, JointFactor = 0.5f });
                _skirtJoints.Add(new TrackedSpringJoint { Transform = j2Go.transform, BaseStiffness = sj2.m_stiffnessForce, BaseDrag = sj2.m_dragForce, BaseGravity = sj2.m_gravityPower, Radius = sj2.m_jointRadius, JointFactor = 1.0f });

                chainJoint0Idx[c] = newBones.Count;
                newBones.Add(j0Go.transform);
                newBindposes.Add(j0Go.transform.worldToLocalMatrix * bodySmr.transform.localToWorldMatrix);

                chainJoint1Idx[c] = newBones.Count;
                newBones.Add(j1Go.transform);
                newBindposes.Add(j1Go.transform.worldToLocalMatrix * bodySmr.transform.localToWorldMatrix);
            }

            // Clone Body mesh at runtime and smoothly transfer ONLY the tiered skirt vertices (y < 0.025 in Hips space)
            _runtimeSkirtBodyMesh = Instantiate(srcMesh);
            _runtimeSkirtBodyMesh.name = srcMesh.name + "_FluidSkirt";

            Vector3[] verts = _runtimeSkirtBodyMesh.vertices;
            BoneWeight[] weights = _runtimeSkirtBodyMesh.boneWeights;
            int[] topsTris = _runtimeSkirtBodyMesh.GetTriangles(topsSubmesh);
            var topsVerts = new HashSet<int>(topsTris);

            foreach (int vi in topsVerts)
            {
                // Skip arm/sleeve vertices
                BoneWeight bw = weights[vi];
                if ((bw.weight0 > 0.15f && armBoneIndices.Contains(bw.boneIndex0)) ||
                    (bw.weight1 > 0.15f && armBoneIndices.Contains(bw.boneIndex1)))
                    continue;

                Vector3 worldP = bodySmr.transform.TransformPoint(verts[vi]);
                Vector3 hl = _hips.InverseTransformPoint(worldP);
                if (hl.y >= 0.025f) continue;

                // Smooth waist-to-hem blend: 0 at waist (+0.025) -> 1 at lower skirt (-0.15)
                float t = Mathf.Clamp01((0.025f - hl.y) / 0.175f);

                float ang = Mathf.Atan2(hl.x, hl.z);
                if (ang < 0f) ang += Mathf.PI * 2f;
                float sectorF = (ang / (Mathf.PI * 2f)) * chainCount;
                int c0 = Mathf.FloorToInt(sectorF) % chainCount;
                int c1 = (c0 + 1) % chainCount;
                float frac = sectorF - Mathf.Floor(sectorF);
                float wB = 0.5f - 0.5f * Mathf.Cos(frac * Mathf.PI);
                float wA = 1f - wB;

                if (t < 0.35f)
                {
                    // Upper waist transition: smooth blend from Hips to the 2 nearest waist SpringBone roots
                    float skirtW = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                    float hipsW = 1f - skirtW;
                    weights[vi] = new BoneWeight
                    {
                        boneIndex0 = hipsBoneIdx,
                        weight0 = hipsW,
                        boneIndex1 = chainJoint0Idx[c0],
                        weight1 = skirtW * wA,
                        boneIndex2 = chainJoint0Idx[c1],
                        weight2 = skirtW * wB,
                        boneIndex3 = 0,
                        weight3 = 0f
                    };
                }
                else
                {
                    // Mid-tier to hem: smooth blend across 2 nearest radial chains (Root -> Mid bend)
                    float lowerW = Mathf.SmoothStep(0.35f, 0.90f, t);
                    float upperW = 1f - lowerW;
                    weights[vi] = new BoneWeight
                    {
                        boneIndex0 = chainJoint0Idx[c0],
                        weight0 = upperW * wA,
                        boneIndex1 = chainJoint0Idx[c1],
                        weight1 = upperW * wB,
                        boneIndex2 = chainJoint1Idx[c0],
                        weight2 = lowerW * wA,
                        boneIndex3 = chainJoint1Idx[c1],
                        weight3 = lowerW * wB
                    };
                }
            }

            _runtimeSkirtBodyMesh.boneWeights = weights;
            _runtimeSkirtBodyMesh.bindposes = newBindposes.ToArray();
            bodySmr.bones = newBones.ToArray();
            bodySmr.sharedMesh = _runtimeSkirtBodyMesh;
        }

        private void RefreshTrackedSpringJointProfile()
        {
            float upperMass = _profile != null ? _profile.upperTorsoMass : 1.0f;
            float gluteMass = _profile != null ? _profile.glutealMass : 1.0f;
            float upperNorm = Mathf.Clamp01((upperMass - 0.5f) / 1.5f);
            float gluteNorm = Mathf.Clamp01((gluteMass - 0.5f) / 1.5f);

            float rootStiff = Mathf.Lerp(1.55f, 0.40f, upperNorm);
            float midStiff = Mathf.Lerp(1.38f, 0.30f, upperNorm);
            float baseDrag = Mathf.Lerp(0.76f, 0.23f, upperNorm);
            float baseGrav = Mathf.Lerp(0.02f, 0.14f, upperNorm);
            float coneRad = Mathf.Lerp(7.5f, 22.0f, upperNorm) * Mathf.Deg2Rad;

            for (int i = 0; i < _bustJoints.Count; i++)
            {
                TrackedSpringJoint j = _bustJoints[i];
                j.BaseStiffness = Mathf.Lerp(rootStiff, midStiff, j.JointFactor);
                j.BaseDrag = Mathf.Clamp(baseDrag - j.JointFactor * 0.02f, 0.18f, 0.85f);
                j.BaseGravity = baseGrav * (1f + j.JointFactor * 0.15f);
                j.ConeLimitRad = coneRad;
                _bustJoints[i] = j;
            }

            float skirtStiffRoot = Mathf.Lerp(0.46f, 0.22f, gluteNorm);
            float skirtStiffMid = Mathf.Lerp(0.30f, 0.13f, gluteNorm);
            float skirtDrag = Mathf.Lerp(0.76f, 0.56f, gluteNorm);
            float skirtGrav = Mathf.Lerp(0.95f, 1.18f, gluteNorm);

            for (int i = 0; i < _skirtJoints.Count; i++)
            {
                TrackedSpringJoint j = _skirtJoints[i];
                j.BaseStiffness = Mathf.Lerp(skirtStiffRoot, skirtStiffMid, j.JointFactor);
                j.BaseDrag = skirtDrag;
                j.BaseGravity = skirtGrav;
                _skirtJoints[i] = j;
            }
        }

        private void UpdateDynamicSpringBones(float runFactor, float swing)
        {
            if (!_springBoneReconstructed || vrmInstance == null || vrmInstance.Runtime == null || vrmInstance.Runtime.SpringBone == null)
                return;

            var sbRuntime = vrmInstance.Runtime.SpringBone;
            float upperMass = _profile != null ? _profile.upperTorsoMass : 1.0f;
            float gluteMass = _profile != null ? _profile.glutealMass : 1.0f;
            float upperNorm = Mathf.Clamp01((upperMass - 0.5f) / 1.5f);
            float gluteNorm = Mathf.Clamp01((gluteMass - 0.5f) / 1.5f);

            // Stop-adaptive settle factor: smoothly ramps drag/stiffness up when idle so all secondary bones rest with 0 jitter
            float idleSettle = _isDatePoseMode ? 1f : _stopSettleBlend;
            float motionActive = 1f - idleSettle * 0.92f;
            Quaternion headingRot = yawRoot != null ? yawRoot.rotation : Quaternion.Euler(0f, _modelYawDeg, 0f);

            // 1. Live Bust SpringBone jiggle & event rebound (J_Sec_L_Bust1/2, J_Sec_R_Bust1/2)
            //    Combines 120 Hz SecondaryUpper oscillator + event impulses + rhythmic stride vertical/anti-phase bounce
            float strideBounceY = -Mathf.Cos(_stridePhase * 2f) * runFactor * (0.28f + 0.62f * _sprintBlend);
            float strideRollLat = swing * runFactor * (0.18f + 0.25f * _sprintBlend);
            float upperAmp = Mathf.Lerp(0.14f, 1.35f, upperNorm) * motionActive;

            Vector3 localBustDrive = new Vector3(
                (_latestSecUpperLocal.x * 1.15f + _upperEventKick.x * 0.55f + strideRollLat) * upperAmp,
                (_latestSecUpperLocal.y * 1.45f + _upperEventKick.y * 0.65f + strideBounceY * 0.55f) * upperAmp,
                (_latestSecUpperLocal.z * 0.85f + _upperEventKick.z * 0.45f) * upperAmp);
            localBustDrive = Vector3.ClampMagnitude(localBustDrive, 1.55f);

            for (int i = 0; i < _bustJoints.Count; i++)
            {
                TrackedSpringJoint j = _bustJoints[i];
                if (j.Transform == null) continue;

                // Subtle anti-phase L/R micro-bounce during sprints & whips for unmistakable ZZZ liveliness
                Vector3 perSideLocal = localBustDrive;
                perSideLocal.y += j.SideSign * strideRollLat * 0.26f * upperAmp;
                Vector3 worldForce = Vector3.down * j.BaseGravity + (headingRot * perSideLocal) * (1f + j.JointFactor * 0.22f);

                float power = worldForce.magnitude;
                Vector3 dir = power > 1e-4f ? (worldForce / power) : Vector3.down;
                power = Mathf.Clamp(power, 0f, 1.65f);

                // Stop-adaptive stiffness & drag ramp -> crisp zero-jitter idle settle, lively motion rebound
                float liveStiff = j.BaseStiffness * Mathf.Lerp(1f, 1.55f, idleSettle);
                float liveDrag = Mathf.Lerp(j.BaseDrag, Mathf.Max(j.BaseDrag, 0.94f), idleSettle);

                sbRuntime.SetJointLevel(j.Transform, new BlittableJointMutable(
                    stiffnessForce: liveStiff,
                    gravityPower: power,
                    gravityDir: new float3(dir.x, dir.y, dir.z),
                    dragForce: liveDrag,
                    radius: j.Radius,
                    angleLimitType: j.ConeLimitRad > 0f ? (float)AnglelimitTypes.Cone : 0f,
                    angleLimit1: j.ConeLimitRad,
                    angleLimit2: j.ConeLimitRad,
                    angleLimitOffset: j.LimitOffset));
            }

            // 2. Skirt & lower-body clothing bounce + stop-adaptive settle
            float lowerAmp = Mathf.Lerp(0.15f, 1.15f, gluteNorm) * motionActive;
            float skirtBounceY = Mathf.Clamp((_latestSecLowerLocal.y * 0.75f + _lowerEventKick.y * 0.45f) * lowerAmp, -0.85f, 0.95f);
            Vector3 skirtWorldForce = Vector3.down * (1f - Mathf.Clamp(skirtBounceY * 0.45f, -0.35f, 0.45f));
            for (int i = 0; i < _skirtJoints.Count; i++)
            {
                TrackedSpringJoint j = _skirtJoints[i];
                if (j.Transform == null) continue;

                float liveStiff = j.BaseStiffness * Mathf.Lerp(1f, 1.38f, idleSettle);
                float liveDrag = Mathf.Lerp(j.BaseDrag, Mathf.Max(j.BaseDrag, 0.91f), idleSettle);
                float liveGrav = Mathf.Clamp(j.BaseGravity * skirtWorldForce.magnitude, 0.45f, 1.55f);

                sbRuntime.SetJointLevel(j.Transform, new BlittableJointMutable(
                    stiffnessForce: liveStiff,
                    gravityPower: liveGrav,
                    gravityDir: new float3(0f, -1f, 0f),
                    dragForce: liveDrag,
                    radius: j.Radius));
            }

            // 3. Hair & secondary clothing stop-adaptive settle (lively during sprints/whips, dead-calm at idle)
            for (int i = 0; i < _hairJoints.Count; i++)
            {
                TrackedSpringJoint j = _hairJoints[i];
                if (j.Transform == null) continue;
                float liveStiff = j.BaseStiffness * Mathf.Lerp(1f, 1.25f, idleSettle);
                float liveDrag = Mathf.Lerp(j.BaseDrag, Mathf.Max(j.BaseDrag, 0.88f), idleSettle);
                sbRuntime.SetJointLevel(j.Transform, new BlittableJointMutable(
                    stiffnessForce: liveStiff,
                    gravityPower: j.BaseGravity,
                    gravityDir: new float3(0f, -1f, 0f),
                    dragForce: liveDrag,
                    radius: j.Radius));
            }

            for (int i = 0; i < _clothJoints.Count; i++)
            {
                TrackedSpringJoint j = _clothJoints[i];
                if (j.Transform == null) continue;
                float liveStiff = j.BaseStiffness * Mathf.Lerp(1f, 1.30f, idleSettle);
                float liveDrag = Mathf.Lerp(j.BaseDrag, Mathf.Max(j.BaseDrag, 0.89f), idleSettle);
                sbRuntime.SetJointLevel(j.Transform, new BlittableJointMutable(
                    stiffnessForce: liveStiff,
                    gravityPower: j.BaseGravity,
                    gravityDir: new float3(0f, -1f, 0f),
                    dragForce: liveDrag,
                    radius: j.Radius));
            }

            // 4. Subtle model-level wind & whip/landing impulse for cohesive hair + cloth aerodynamics
            float speedWind = Mathf.Clamp01(_latestSpeed / 22f) * motionActive;
            Vector3 localWind = new Vector3(
                _whipEventKick * 0.45f * Mathf.Lerp(0.3f, 1.0f, Mathf.Max(upperNorm, gluteNorm)),
                Mathf.Clamp(_lowerEventKick.y * 0.18f, -0.35f, 0.35f),
                -speedWind * 0.42f);
            Vector3 worldWind = headingRot * localWind;
            sbRuntime.SetModelLevel(vrmInstance.transform, new BlittableModelLevel(
                new float3(worldWind.x, worldWind.y, worldWind.z),
                stopSpringBoneWriteback: false,
                supportsScalingAtRuntime: false));
        }

        private static VRM10SpringBoneCollider AddSphereCollider(Transform bone, Vector3 offset, float radius)
        {
            var col = bone.gameObject.AddComponent<VRM10SpringBoneCollider>();
            col.ColliderType = VRM10SpringBoneColliderTypes.Sphere;
            col.Offset = offset;
            col.Radius = radius;
            return col;
        }

        private static VRM10SpringBoneCollider AddCapsuleCollider(Transform bone, Vector3 offset, Vector3 tail, float radius)
        {
            var col = bone.gameObject.AddComponent<VRM10SpringBoneCollider>();
            col.ColliderType = VRM10SpringBoneColliderTypes.Capsule;
            col.Offset = offset;
            col.Tail = tail;
            col.Radius = radius;
            return col;
        }

        private void UpdateVeilClothChain(float dt)
        {
            if (veilChainBones == null || _veilBindRots == null || _veilBonePitch == null) return;

            float speedFactor = Mathf.Clamp01(_latestSpeed / 22f);
            float baseFlowPitch = _isDatePoseMode
                ? 2.0f
                : Mathf.Lerp(2f, 22f, speedFactor) + Mathf.Clamp(-_latestState.Velocity.y * 0.85f, -6f, 16f);
            float baseTurnRoll = _isDatePoseMode
                ? 0f
                : Mathf.Clamp(-_yawAngVelDeg * 0.06f, -14f, 14f) - _latestUpperLocal.x * 10f;
            float waveFreq = 3.8f + _latestSpeed * 0.35f;
            float waveAmp = _isDatePoseMode ? 1.4f : Mathf.Lerp(1.2f, 6.5f, speedFactor);

            for (int i = 0; i < veilChainBones.Length && i < _veilBindRots.Length; i++)
            {
                Transform bone = veilChainBones[i];
                if (bone == null) continue;

                float segWeight = i == 0 ? 0.0f : (0.35f + 0.28f * i);
                float wave = Mathf.Sin(_idleTime * waveFreq - i * 0.95f) * waveAmp * segWeight;
                float targetPitch = Mathf.Clamp(baseFlowPitch * segWeight + wave, -12f, 28f);
                float targetRoll = Mathf.Clamp(baseTurnRoll * segWeight + Mathf.Cos(_idleTime * waveFreq * 0.7f - i * 0.8f) * waveAmp * 0.35f * segWeight, -18f, 18f);

                float followRate = Mathf.Max(5f, 16f - i * 2.2f);
                float t = 1f - Mathf.Exp(-followRate * dt);
                _veilBonePitch[i] = Mathf.Lerp(_veilBonePitch[i], targetPitch, t);
                _veilBoneRoll[i] = Mathf.Lerp(_veilBoneRoll[i], targetRoll, t);

                bone.localRotation = _veilBindRots[i] * Quaternion.Euler(_veilBonePitch[i], 0f, _veilBoneRoll[i]);
            }
        }

        private void UpdateTailClothChain(float dt)
        {
            if (tailChainBones == null || _tailBindRots == null || _tailBonePitch == null) return;

            float speedFactor = Mathf.Clamp01(_latestSpeed / 18f);
            float wagFreq = _isDatePoseMode ? 2.4f : (3.2f + _latestSpeed * 0.28f);
            float wagAmp = _isDatePoseMode ? 9.0f : Mathf.Lerp(8.5f, 16.0f, speedFactor);
            float turnYaw = _isDatePoseMode
                ? 0f
                : Mathf.Clamp(-_yawAngVelDeg * 0.08f, -22f, 22f) - _latestLowerLocal.x * 18f;
            float liftPitch = _isDatePoseMode
                ? 0f
                : Mathf.Lerp(0f, 16f, speedFactor) + Mathf.Clamp(-_latestState.Velocity.y * 1.1f, -10f, 18f);

            for (int i = 0; i < tailChainBones.Length && i < _tailBindRots.Length; i++)
            {
                Transform bone = tailChainBones[i];
                if (bone == null) continue;

                float segWeight = 0.45f + 0.35f * i;
                float wag = Mathf.Sin(_idleTime * wagFreq - i * 0.85f) * wagAmp * segWeight;
                float targetYaw = Mathf.Clamp(turnYaw * segWeight + wag, -34f, 34f);
                float targetPitch = Mathf.Clamp(liftPitch * segWeight + Mathf.Cos(_idleTime * wagFreq * 0.6f - i * 0.7f) * 3.5f * segWeight, -20f, 26f);

                float followRate = Mathf.Max(5f, 14f - i * 2.0f);
                float t = 1f - Mathf.Exp(-followRate * dt);
                _tailBonePitch[i] = Mathf.Lerp(_tailBonePitch[i], targetPitch, t);
                _tailBoneYaw[i] = Mathf.Lerp(_tailBoneYaw[i], targetYaw, t);

                bone.localRotation = _tailBindRots[i] * Quaternion.Euler(_tailBonePitch[i], _tailBoneYaw[i], 0f);
            }
        }

        /// <summary>
        /// Ensures Solana's nun headband & draped veil sit flush on her head matching her finalized
        /// JungleHub alignment even inside Route_Solana_TempleChutes (gameplay & Date Scene) without
        /// modifying or regenerating any locked scene or mesh assets.
        /// </summary>
        private void SyncSolanaVeilAlignment()
        {
            if (_head == null) return;
            Transform veilRoot = _head.Find("Solana_NunVeil");
            if (veilRoot == null) return;

            Transform headband = veilRoot.Find("VeilHeadband");
            Transform veilBone0 = veilRoot.Find("VeilBone_0");
            Transform veilCloth = veilRoot.Find("SolanaVeilCloth");

            // Only sync when still at the unaligned Phase 2 default (0,0,0), preserving any already-aligned Hub values
            if (headband != null && headband.localPosition.sqrMagnitude < 1e-5f)
            {
                veilRoot.localPosition = new Vector3(0f, 0f, -0.017f);
                veilRoot.localRotation = Quaternion.identity;
                veilRoot.localScale = Vector3.one;

                headband.localPosition = new Vector3(0f, -0.039f, 0.045f);
                headband.localRotation = Quaternion.Euler(335.19f, 0f, 0f);
                headband.localScale = Vector3.one;

                if (veilBone0 != null)
                {
                    veilBone0.localPosition = new Vector3(0f, 0.230f, -0.030f);
                    veilBone0.localRotation = Quaternion.Euler(13.90f, 0f, 0f);
                    veilBone0.localScale = new Vector3(1.03f, 1.47f, 0.52f);
                }

                if (veilCloth != null)
                {
                    veilCloth.localPosition = new Vector3(0f, 0.080f, 0f);
                    veilCloth.localRotation = Quaternion.identity;
                    veilCloth.localScale = Vector3.one;
                }
            }
        }

        private void CacheBonesAndMaterials()
        {
            if (humanoidAnimator == null && vrmInstance != null)
                humanoidAnimator = vrmInstance.GetComponent<Animator>();

            if (humanoidAnimator != null && humanoidAnimator.isHuman && !_bonesCached)
            {
                _hips = humanoidAnimator.GetBoneTransform(HumanBodyBones.Hips);
                _spine = humanoidAnimator.GetBoneTransform(HumanBodyBones.Spine);
                _chest = humanoidAnimator.GetBoneTransform(HumanBodyBones.Chest);
                _upperChest = humanoidAnimator.GetBoneTransform(HumanBodyBones.UpperChest);
                _neck = humanoidAnimator.GetBoneTransform(HumanBodyBones.Neck);
                _head = humanoidAnimator.GetBoneTransform(HumanBodyBones.Head);
                _leftShoulder = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftShoulder);
                _rightShoulder = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightShoulder);
                _leftUpperArm = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _rightUpperArm = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _leftLowerArm = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _rightLowerArm = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _leftHand = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
                _rightHand = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                _leftUpperLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _rightUpperLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _leftLowerLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _rightLowerLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                _leftFoot = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightFoot);
                _leftEye = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftEye);
                _rightEye = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightEye);

                for (int i = 0; i < 15; i++)
                {
                    _leftFingerBones[i] = humanoidAnimator.GetBoneTransform(LeftFingerHumanBones[i]);
                    _leftFingerBinds[i] = _leftFingerBones[i] != null ? _leftFingerBones[i].localRotation : Quaternion.identity;
                    _rightFingerBones[i] = humanoidAnimator.GetBoneTransform(RightFingerHumanBones[i]);
                    _rightFingerBinds[i] = _rightFingerBones[i] != null ? _rightFingerBones[i].localRotation : Quaternion.identity;
                }

                if (_hips != null) { _hipsBindPos = _hips.localPosition; _hipsBindRot = _hips.localRotation; }
                if (_spine != null) _spineBindRot = _spine.localRotation;
                if (_chest != null) _chestBindRot = _chest.localRotation;
                if (_upperChest != null) _upperChestBindRot = _upperChest.localRotation;
                if (_neck != null) _neckBindRot = _neck.localRotation;
                if (_head != null) _headBindRot = _head.localRotation;
                if (_leftShoulder != null) _lShoulderBindRot = _leftShoulder.localRotation;
                if (_rightShoulder != null) _rShoulderBindRot = _rightShoulder.localRotation;
                if (_leftUpperArm != null) _lUpperArmBindRot = _leftUpperArm.localRotation;
                if (_rightUpperArm != null) _rUpperArmBindRot = _rightUpperArm.localRotation;
                if (_leftLowerArm != null) _lLowerArmBindRot = _leftLowerArm.localRotation;
                if (_rightLowerArm != null) _rLowerArmBindRot = _rightLowerArm.localRotation;
                if (_leftHand != null) _lHandBindRot = _leftHand.localRotation;
                if (_rightHand != null) _rHandBindRot = _rightHand.localRotation;
                if (_leftUpperLeg != null) _lUpperLegBindRot = _leftUpperLeg.localRotation;
                if (_rightUpperLeg != null) _rUpperLegBindRot = _rightUpperLeg.localRotation;
                if (_leftLowerLeg != null) _lLowerLegBindRot = _leftLowerLeg.localRotation;
                if (_rightLowerLeg != null) _rLowerLegBindRot = _rightLowerLeg.localRotation;
                if (_leftFoot != null)
                {
                    _lFootBindRot = _leftFoot.localRotation;
                    if (vrmInstance != null)
                    {
                        _lFootBindInRoot = Quaternion.Inverse(vrmInstance.transform.rotation) * _leftFoot.rotation;
                        _footBindRootY = Mathf.Max(0.03f, vrmInstance.transform.InverseTransformPoint(_leftFoot.position).y);
                    }
                }
                if (_rightFoot != null)
                {
                    _rFootBindRot = _rightFoot.localRotation;
                    if (vrmInstance != null)
                        _rFootBindInRoot = Quaternion.Inverse(vrmInstance.transform.rotation) * _rightFoot.rotation;
                }
                if (_leftEye != null) _lEyeBindRot = _leftEye.localRotation;
                if (_rightEye != null) _rEyeBindRot = _rightEye.localRotation;

                SyncSolanaVeilAlignment();

                if (veilChainBones != null)
                {
                    _veilBindRots = new Quaternion[veilChainBones.Length];
                    _veilBonePitch = new float[veilChainBones.Length];
                    _veilBoneRoll = new float[veilChainBones.Length];
                    for (int i = 0; i < veilChainBones.Length; i++)
                        _veilBindRots[i] = veilChainBones[i] != null ? veilChainBones[i].localRotation : Quaternion.identity;
                }

                if (tailChainBones != null)
                {
                    _tailBindRots = new Quaternion[tailChainBones.Length];
                    _tailBonePitch = new float[tailChainBones.Length];
                    _tailBoneYaw = new float[tailChainBones.Length];
                    for (int i = 0; i < tailChainBones.Length; i++)
                        _tailBindRots[i] = tailChainBones[i] != null ? tailChainBones[i].localRotation : Quaternion.identity;
                }

                _allHeadAreaRenderers.Clear();
                if (headAndHairRenderers != null)
                {
                    foreach (Renderer r in headAndHairRenderers)
                        if (r != null && !_allHeadAreaRenderers.Contains(r))
                            _allHeadAreaRenderers.Add(r);
                }
                if (_head != null)
                {
                    foreach (Renderer r in _head.GetComponentsInChildren<Renderer>(true))
                        if (r != null && !_allHeadAreaRenderers.Contains(r))
                            _allHeadAreaRenderers.Add(r);
                }
                if (vrmInstance != null)
                {
                    foreach (Renderer r in vrmInstance.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        // Prevent low-pose frustum culling (e.g. Face mesh culling during low seated slides / deep squats)
                        if (r is SkinnedMeshRenderer smr)
                            smr.updateWhenOffscreen = true;
                        if (_allHeadAreaRenderers.Contains(r)) continue;
                        string n = r.name.ToLowerInvariant();
                        if (n.Contains("face") || n.Contains("hair") || n.Contains("brow") || n.Contains("lash") ||
                            n.Contains("veil") || n.Contains("headband") || n.Contains("horn") || n.Contains("ear") ||
                            n.Contains("glass") || n.Contains("crown") || n.Contains("hat"))
                            _allHeadAreaRenderers.Add(r);
                    }
                }

                _bonesCached = true;
            }

            if (Application.isPlaying && _mtoonMaterials.Count == 0 && _poiyomiMaterials.Count == 0 && vrmInstance != null)
            {
                Renderer[] allRends = vrmInstance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < allRends.Length; i++)
                {
                    Material[] mats = allRends[i].materials;
                    for (int j = 0; j < mats.Length; j++)
                    {
                        if (mats[j] == null || mats[j].shader == null) continue;
                        string sn = mats[j].shader.name;
                        if (sn.Contains("Poiyomi"))
                        {
                            // Keep eye/lash/brow decals clean without rim washout; drive dynamic rim on body, outfit & hair
                            string mn = mats[j].name.ToLowerInvariant();
                            if (!mn.Contains("eye") && !mn.Contains("brow") && !mn.Contains("lash") && !mn.Contains("mouth"))
                                _poiyomiMaterials.Add(mats[j]);
                        }
                        else if (sn.Contains("MToon10"))
                        {
                            _mtoonMaterials.Add(mats[j]);
                        }
                    }
                }
            }
        }

        private void UpdateMToonRim(float springLoad, Color accentColor)
        {
            float speedFactor = Mathf.Clamp01(_latestSpeed / 22f);
            float rimDrive = Mathf.Clamp01(springLoad * 0.80f + speedFactor * 0.35f);

            if (_poiyomiMaterials.Count > 0)
            {
                Color baseRim = Color.Lerp(new Color(0.95f, 0.96f, 1.0f, 1f), accentColor, Mathf.Lerp(0.30f, 0.92f, rimDrive));
                float rimStrength = Mathf.Lerp(0.28f, 0.95f, rimDrive);
                float rimWidth = Mathf.Lerp(0.42f, 0.68f, rimDrive);
                float rimBright = Mathf.Lerp(1.05f, 1.65f, rimDrive);

                for (int i = 0; i < _poiyomiMaterials.Count; i++)
                {
                    Material m = _poiyomiMaterials[i];
                    if (m == null) continue;
                    if (m.HasProperty(PoiRimLightColorId)) m.SetColor(PoiRimLightColorId, baseRim);
                    if (m.HasProperty(PoiRimStrengthId)) m.SetFloat(PoiRimStrengthId, rimStrength);
                    if (m.HasProperty(PoiRimWidthId)) m.SetFloat(PoiRimWidthId, rimWidth);
                    if (m.HasProperty(PoiRimBrightnessId)) m.SetFloat(PoiRimBrightnessId, rimBright);
                }
            }

            if (_mtoonMaterials.Count == 0) return;

            Color rimCol = accentColor * Mathf.Lerp(0.08f, 1.35f, springLoad);
            float rimPower = Mathf.Lerp(5.0f, 2.2f, springLoad);
            float rimLift = Mathf.Lerp(0.0f, 0.25f, springLoad);

            for (int i = 0; i < _mtoonMaterials.Count; i++)
            {
                Material m = _mtoonMaterials[i];
                if (m == null) continue;
                if (m.HasProperty(RimColorId)) m.SetColor(RimColorId, rimCol);
                if (m.HasProperty(RimFresnelPowerId)) m.SetFloat(RimFresnelPowerId, rimPower);
                if (m.HasProperty(RimLiftId)) m.SetFloat(RimLiftId, rimLift);
            }
        }

        private void UpdateShockwaveVisual(Color accent, float normalizedTime)
        {
            if (shockwaveRenderer == null) return;
            if (_shockBlock == null) _shockBlock = new MaterialPropertyBlock();

            float alpha = Mathf.Clamp01(1f - normalizedTime);
            Color c = new Color(accent.r, accent.g, accent.b, alpha);
            shockwaveRenderer.GetPropertyBlock(_shockBlock);
            _shockBlock.SetColor(BaseColorId, c);
            _shockBlock.SetColor(ColorId, c);
            _shockBlock.SetColor(EmissionColorId, accent * (2.5f * alpha));
            shockwaveRenderer.SetPropertyBlock(_shockBlock);
        }
    }
}
