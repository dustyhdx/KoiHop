using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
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

        [Header("Veil Cloth Bone Chain & VFX")]
        [SerializeField] private Transform[] veilChainBones;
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
        private float _landingCompressTimer;
        private float _landingCompressBlend;
        private float _shockwaveTimer;
        private bool _isFirstPerson;
        private bool _isDatePoseMode;
        private bool _wasGrounded = true;
        private int _jumpLeadSign = 1; // +1 = left leg leads, -1 = right leg leads

        // Smoothly slerped live bone rotations so transitions between run, rising, apex, falling, and landing never snap
        private bool _poseInitialized;
        private Vector3 _smoothedHipsPos;
        private Quaternion _smoothedHipsRot;
        private Quaternion _smoothedSpineRot;
        private Quaternion _smoothedChestRot;
        private Quaternion _smoothedUpperChestRot;
        private Quaternion _smoothedHeadRot;
        private Quaternion _smoothedLUpperArmRot;
        private Quaternion _smoothedRUpperArmRot;
        private Quaternion _smoothedLLowerArmRot;
        private Quaternion _smoothedRLowerArmRot;
        private Quaternion _smoothedLUpperLegRot;
        private Quaternion _smoothedRUpperLegRot;
        private Quaternion _smoothedLLowerLegRot;
        private Quaternion _smoothedRLowerLegRot;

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
        private Transform _leftUpperLeg;
        private Transform _rightUpperLeg;
        private Transform _leftLowerLeg;
        private Transform _rightLowerLeg;

        private Vector3 _hipsBindPos;
        private Quaternion _hipsBindRot;
        private Quaternion _spineBindRot;
        private Quaternion _chestBindRot;
        private Quaternion _upperChestBindRot;
        private Quaternion _headBindRot;
        private Quaternion _lShoulderBindRot;
        private Quaternion _rShoulderBindRot;
        private Quaternion _lUpperArmBindRot;
        private Quaternion _rUpperArmBindRot;
        private Quaternion _lLowerArmBindRot;
        private Quaternion _rLowerArmBindRot;
        private Quaternion _lUpperLegBindRot;
        private Quaternion _rUpperLegBindRot;
        private Quaternion _lLowerLegBindRot;
        private Quaternion _rLowerLegBindRot;
        private Quaternion[] _veilBindRots;
        private float[] _veilBonePitch;
        private float[] _veilBoneRoll;
        private bool _bonesCached;
        private bool _springBonesConfigured;
        private bool _springBoneReconstructed;
        private Mesh _runtimeSkirtBodyMesh;

        private readonly List<Renderer> _allHeadAreaRenderers = new List<Renderer>();

        private PlayerPhysicsState _latestState;
        private Vector3 _latestUpperLocal;
        private Vector3 _latestLowerLocal;
        private Vector3 _latestLowerVelLocal;
        private float _latestSpringLoad;
        private float _latestSpeed;
        private float _latestSquashScaleY = 1f;

        private readonly List<Material> _mtoonMaterials = new List<Material>();
        private MaterialPropertyBlock _shockBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimFresnelPowerId = Shader.PropertyToID("_RimFresnelPower");
        private static readonly int RimLiftId = Shader.PropertyToID("_RimLift");

        public Transform HeadBone => _head;
        public Transform YawRoot => yawRoot;
        public Vrm10Instance VrmInstance => vrmInstance;

        private void Awake()
        {
            _shockBlock = new MaterialPropertyBlock();
            if (shockwaveRing != null)
                shockwaveRing.gameObject.SetActive(false);

            CacheBonesAndMaterials();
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
            Renderer shockRingRend)
        {
            yawRoot = yawRootTf;
            squashStretchPivot = squashPivotTf;
            vrmInstance = instance;
            humanoidAnimator = instance != null ? instance.GetComponent<Animator>() : null;
            headAndHairRenderers = fpHeadRenderers;
            veilChainBones = veilBones;
            shockwaveRing = shockRingTf;
            shockwaveRenderer = shockRingRend;
            _bonesCached = false;
            _springBonesConfigured = false;
            _springBoneReconstructed = false;
            _poseInitialized = false;
            CacheBonesAndMaterials();
        }

        public override void ApplyProfile(CharacterPhysicsProfile profile, float initialYawDeg)
        {
            _profile = profile;
            _modelYawDeg = initialYawDeg;
            _prevModelYawDeg = initialYawDeg;
            CacheBonesAndMaterials();
        }

        public void SetDateScenePose(bool active)
        {
            _isDatePoseMode = active;
            if (active)
            {
                SetFirstPersonHeadHidden(false);
                _slamImpactHoldTimer = 0f;
                _slamImpactBlend = 0f;
                _slideBlend = 0f;
                _airBlend = 0f;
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

        public override void NotifySlamImpact(float impactSpeed)
        {
            _slamImpactHoldTimer = 0.22f;
            _slamImpactBlend = 1f;
        }

        public override void TriggerSlamShockwave(Vector3 worldPos, Color accentColor)
        {
            if (shockwaveRing == null) return;
            shockwaveRing.gameObject.SetActive(true);
            shockwaveRing.position = worldPos + Vector3.up * 0.06f;
            shockwaveRing.localScale = new Vector3(0.6f, 0.04f, 0.6f);
            _shockwaveTimer = 0.42f;
            UpdateShockwaveVisual(accentColor, 0f);
        }

        public override void SetExpression(VrmExpressionMood mood, float weight = 1f)
        {
            if (vrmInstance == null || vrmInstance.Runtime == null || vrmInstance.Runtime.Expression == null)
                return;

            var expr = vrmInstance.Runtime.Expression;
            expr.SetWeight(ExpressionKey.Neutral, 0f);
            expr.SetWeight(ExpressionKey.Happy, 0f);
            expr.SetWeight(ExpressionKey.Surprised, 0f);
            expr.SetWeight(ExpressionKey.Angry, 0f);

            ExpressionKey key = mood switch
            {
                VrmExpressionMood.Happy => ExpressionKey.Happy,
                VrmExpressionMood.Surprised => ExpressionKey.Surprised,
                VrmExpressionMood.Annoyed => ExpressionKey.Angry,
                _ => ExpressionKey.Neutral
            };

            expr.SetWeight(key, Mathf.Clamp01(weight));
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

            // Detect takeoff & landing transitions for alternating jump lead leg and landing compression
            if (_wasGrounded && !state.Grounded)
            {
                _jumpLeadSign = -_jumpLeadSign;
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

            // Slam-Bounce seated impact hold timer
            bool slamWindow = dualMass != null && dualMass.IsSlamWindowActive && state.Grounded;
            if (slamWindow)
                _slamImpactHoldTimer = Mathf.Max(_slamImpactHoldTimer, 0.14f);
            else
                _slamImpactHoldTimer = Mathf.Max(0f, _slamImpactHoldTimer - dt);

            if (!state.Grounded)
                _slamImpactHoldTimer = 0f;

            _landingCompressTimer = Mathf.Max(0f, _landingCompressTimer - dt);

            // 1. Model yaw turns at 14/T rad/s (never smooths mouse look)
            float targetYawDeg = state.Yaw * Mathf.Rad2Deg;
            if (!isFirstPerson && _latestSpeed > 2.0f && !state.IsWallRunning)
            {
                float velYawDeg = Mathf.Atan2(state.Velocity.x, state.Velocity.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(targetYawDeg, velYawDeg)) < 75f)
                    targetYawDeg = Mathf.LerpAngle(targetYawDeg, velYawDeg, 0.35f);
            }
            _prevModelYawDeg = _modelYawDeg;
            _modelYawDeg = Mathf.MoveTowardsAngle(_modelYawDeg, targetYawDeg, turnRateRadPerSec * Mathf.Rad2Deg * dt);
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
            float fastExp = 1f - Mathf.Exp(-20f * dt);
            _crouchBlend = Mathf.Lerp(_crouchBlend, state.IsCrouching && !state.IsSliding ? 1f : 0f, exp);
            _slideBlend = Mathf.Lerp(_slideBlend, state.IsSliding ? 1f : 0f, exp);
            _airBlend = Mathf.Lerp(_airBlend, !state.Grounded && !state.IsWallRunning ? 1f : 0f, exp);
            _wallRunBlend = Mathf.Lerp(_wallRunBlend, state.IsWallRunning ? 1f : 0f, exp);
            _sprintBlend = Mathf.Lerp(_sprintBlend, state.SprintBlend, 1f - Mathf.Exp(-12f * dt));
            _stopSettleBlend = dualMass != null ? dualMass.StopSettleBlend : 0f;
            _slamImpactBlend = Mathf.Lerp(_slamImpactBlend, _slamImpactHoldTimer > 0f ? 1f : 0f, fastExp);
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
            float verticalSpring = dualMass != null ? dualMass.CombinedVerticalOffset : 0f;
            float s = Mathf.Clamp(verticalSpring * 0.25f, -0.28f, 0.28f);
            s *= Mathf.Lerp(1f, 0.35f, _slamImpactBlend);
            float scaleY = 1f + s;
            float scaleXZ = 1f / Mathf.Sqrt(Mathf.Max(0.45f, scaleY));
            _latestSquashScaleY = scaleY;

            if (squashStretchPivot != null)
            {
                squashStretchPivot.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
                squashStretchPivot.localPosition = Vector3.zero;
            }

            // 4. Local-space spring offsets & lower-body lateral velocity (projected onto player heading so left/right strafes are symmetric)
            Quaternion invHeadingRot = Quaternion.Euler(0f, -state.Yaw * Mathf.Rad2Deg, 0f);
            _latestUpperLocal = dualMass != null ? invHeadingRot * dualMass.UpperBody.Offset : Vector3.zero;
            _latestLowerLocal = dualMass != null ? invHeadingRot * dualMass.LowerBody.Offset : Vector3.zero;
            _latestLowerVelLocal = dualMass != null ? invHeadingRot * dualMass.LowerBody.Vel : Vector3.zero;
            _latestSpringLoad = dualMass != null ? dualMass.SpringLoad : 0f;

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

            float dt = _isDatePoseMode ? Mathf.Max(0.001f, Time.unscaledDeltaTime) : Mathf.Max(0.001f, Time.deltaTime);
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

            // --- GROUNDED & PROPORTIONATE BOTTOM-HALF HIP SWING + UPRIGHT COUNTER-BALANCED TORSO ---
            // Keep hip offset within a natural anime range (±0.05-0.08m) and hip roll within ±8-12°
            // so legs remain cleanly underneath her center of gravity while strafing.
            float gluteScale = Mathf.Clamp((gluteMass - 0.35f) / 1.65f, 0.14f, 1.0f) * visualScale;
            float hipSwingActive = (1f - _slamImpactBlend * 0.78f) * (1f - _wallRunBlend * 0.65f) * (_isDatePoseMode ? 0f : 1f);
            float rawLowerLat = _latestLowerLocal.x * 1.45f + _latestLowerVelLocal.x * (0.045f * (1f - _stopSettleBlend * 0.85f));
            if (_latestState.Grounded && _latestSpeed < 1.2f)
            {
                float settleGate = Mathf.SmoothStep(0.02f, 0.14f, Mathf.Abs(rawLowerLat));
                rawLowerLat *= Mathf.Lerp(1f, settleGate, _stopSettleBlend);
            }
            float lowerSwing = (float)System.Math.Tanh(rawLowerLat * (0.75f + 0.45f * gluteScale)) * gluteScale * hipSwingActive;
            float lowerSwingAbs = Mathf.Abs(lowerSwing);

            // --- HIPS ---
            float crouchDrop = _crouchBlend * 0.24f + _slideBlend * 0.34f + _landingCompressBlend * 0.11f;
            float springDropY = _latestLowerLocal.y * (0.045f + 0.045f * gluteMass) * visualScale;
            float standRunHipsY = Mathf.Max(_hipsBindPos.y * 0.58f, _hipsBindPos.y - crouchDrop + strideBob + springDropY + lowerSwingAbs * 0.008f);
            float seatedHipsY = 0.23f / Mathf.Max(0.65f, _latestSquashScaleY);
            float targetHipsY = Mathf.Lerp(standRunHipsY, seatedHipsY, _slamImpactBlend);

            // Proportionate anime lateral hip offset (±0.05–0.075 m max)
            float lowerLat = Mathf.Clamp(lowerSwing * 0.072f, -0.078f, 0.078f);
            float lowerFwd = _latestLowerLocal.z * (0.030f + 0.028f * gluteMass) * visualScale * (1f - _slamImpactBlend * 0.5f);

            Vector3 desiredHipsPos = new Vector3(
                _hipsBindPos.x + lowerLat,
                targetHipsY,
                _hipsBindPos.z + lowerFwd);

            float jumpHipsPitch = (riseW * 6f + apexW * 2f + fallW * 8f) * _airBlend;
            float hipsPitch =
                -_slideBlend * 22f +
                _crouchBlend * 12f +
                _landingCompressBlend * 8f +
                jumpHipsPitch -
                _slamImpactBlend * 14f +
                _latestLowerLocal.z * 10f * gluteMass * visualScale;

            // Proportionate hip Z-roll (±8–11.5° max) and subtle Y-yaw (±8–9.5°)
            float hipsSwingRoll = Mathf.Clamp(lowerSwing * 10.5f, -11.5f, 11.5f);
            float hipsSwingYaw = Mathf.Clamp(lowerSwing * 9.0f, -10.0f, 10.0f);
            float hipsRoll = hipsSwingRoll + airSway * 0.30f;
            Quaternion desiredHipsRot = _hipsBindRot * Quaternion.Euler(hipsPitch, hipsSwingYaw, hipsRoll);

            // --- SPINE / CHEST / HEAD (Equal-and-opposite counter-roll & counter-yaw so shoulders & head stay upright!) ---
            float jumpSpinePitch = (riseW * 7f + apexW * 3f + fallW * 11f) * _airBlend;
            float jumpChestPitch = (riseW * -3f + apexW * 1f + fallW * 5f) * _airBlend;
            float jumpCounterTwist = (-_jumpLeadSign * (riseW * 11f + apexW * 5f + fallW * 3f) + airSway * 0.8f) * _airBlend;

            float runForwardPitch = runFactor * Mathf.Clamp(_latestSpeed * 0.9f, 0f, 15f) + _sprintBlend * 7.5f * runFactor;
            float upperPitch = _latestUpperLocal.z * 16f * upperMass * visualScale;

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

            Quaternion desiredSpineRot = _spineBindRot * Quaternion.Euler(
                runForwardPitch * 0.55f + jumpSpinePitch - _slideBlend * 10f - _slamImpactBlend * 8f + _crouchBlend * 12f + _landingCompressBlend * 9f + upperPitch * 0.5f + idleBreath * 1.0f,
                jumpCounterTwist * 0.35f + spineCounterYaw,
                spineCounterRoll + topHeavyRoll * 0.5f);

            Quaternion desiredChestRot = _chestBindRot * Quaternion.Euler(
                runForwardPitch * 0.45f + jumpChestPitch - _slideBlend * 8f - _slamImpactBlend * 6f + upperPitch * 0.5f + idleBreath * 0.8f,
                jumpCounterTwist * 0.65f + chestCounterYaw,
                chestCounterRoll + topHeavyRoll * 0.5f);

            Quaternion desiredUpperChestRot = _upperChestBindRot * Quaternion.Euler(
                upperPitch * 0.25f,
                jumpCounterTwist * 0.35f + upperChestCounterYaw,
                upperChestCounterRoll);

            float lookPitch = _isDatePoseMode ? 0f : Mathf.Clamp(-_latestState.Pitch * Mathf.Rad2Deg * 0.35f, -25f, 25f);
            float dateHeadTilt = _isDatePoseMode ? Mathf.Sin(_idleTime * 1.3f) * 2.5f : 0f;
            // Stabilize head cleanly against any residual roll
            Quaternion desiredHeadRot = _headBindRot * Quaternion.Euler(lookPitch, 0f, dateHeadTilt - topHeavyRoll * 0.5f);

            // --- NATURAL RELAXED IDLE & DYNAMIC PARKOUR ARMS ---
            if (_leftShoulder != null)
                _leftShoulder.localRotation = _lShoulderBindRot * Quaternion.Euler(0f, 0f, 5f);
            if (_rightShoulder != null)
                _rightShoulder.localRotation = _rShoulderBindRot * Quaternion.Euler(0f, 0f, -5f);

            float leftDropZ = 78f + idleBreath * 1.2f;
            float rightDropZ = 78f + idleBreath * 1.2f;
            float leftPitchX = -4f;
            float rightPitchX = -4f;
            float leftElbowFlex = 18f;
            float rightElbowFlex = 18f;

            // 1) Running / sprinting / wall-running opposite-phase arm swing
            if (runFactor > 0.01f)
            {
                float sprintArmBoost = Mathf.Lerp(1.0f, 1.22f, _sprintBlend);
                float runSwingX = swing * 44f * sprintArmBoost;
                leftDropZ = Mathf.Lerp(leftDropZ, Mathf.Lerp(74f, 68f, _sprintBlend), runFactor);
                rightDropZ = Mathf.Lerp(rightDropZ, Mathf.Lerp(74f, 68f, _sprintBlend), runFactor);
                leftPitchX = Mathf.Lerp(leftPitchX, runSwingX - 4f - _sprintBlend * 6f, runFactor);
                rightPitchX = Mathf.Lerp(rightPitchX, -runSwingX - 4f - _sprintBlend * 6f, runFactor);
                float baseElbow = Mathf.Lerp(62f, 78f, _sprintBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, baseElbow + Mathf.Max(0f, -swing) * 24f, runFactor);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, baseElbow + Mathf.Max(0f, swing) * 24f, runFactor);
            }

            // 2) Sliding
            if (_slideBlend > 0.01f)
            {
                leftDropZ = Mathf.Lerp(leftDropZ, 54f, _slideBlend);
                rightDropZ = Mathf.Lerp(rightDropZ, 62f, _slideBlend);
                leftPitchX = Mathf.Lerp(leftPitchX, 34f, _slideBlend);
                rightPitchX = Mathf.Lerp(rightPitchX, -24f, _slideBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, 32f, _slideBlend);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, 52f, _slideBlend);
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
                leftDropZ = Mathf.Lerp(leftDropZ, 66f, _landingCompressBlend);
                rightDropZ = Mathf.Lerp(rightDropZ, 66f, _landingCompressBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, 42f, _landingCompressBlend);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, 42f, _landingCompressBlend);
            }

            // 7) Seated Slam-Bounce Impact arms
            if (_slamImpactBlend > 0.01f)
            {
                leftDropZ = Mathf.Lerp(leftDropZ, 44f, _slamImpactBlend);
                rightDropZ = Mathf.Lerp(rightDropZ, 44f, _slamImpactBlend);
                leftPitchX = Mathf.Lerp(leftPitchX, 30f, _slamImpactBlend);
                rightPitchX = Mathf.Lerp(rightPitchX, 30f, _slamImpactBlend);
                leftElbowFlex = Mathf.Lerp(leftElbowFlex, 26f, _slamImpactBlend);
                rightElbowFlex = Mathf.Lerp(rightElbowFlex, 26f, _slamImpactBlend);
            }

            Quaternion desiredLUpperArmRot = _lUpperArmBindRot * Quaternion.Euler(leftPitchX, 0f, leftDropZ);
            Quaternion desiredRUpperArmRot = _rUpperArmBindRot * Quaternion.Euler(rightPitchX, 0f, -rightDropZ);
            Quaternion desiredLLowerArmRot = _lLowerArmBindRot * Quaternion.Euler(0f, leftElbowFlex, 0f);
            Quaternion desiredRLowerArmRot = _rLowerArmBindRot * Quaternion.Euler(0f, -rightElbowFlex, 0f);

            // --- LEGS: Run / Sprint Stride -> Continuous Jump Arc (Rising -> Apex -> Falling) -> Landing -> Slide -> Seated Slam ---
            float strideAmp = Mathf.Lerp(40f, 48f, _sprintBlend);
            float lHipX = -swing * strideAmp - _crouchBlend * 38f - _slideBlend * 52f - _landingCompressBlend * 18f;
            float rHipX = swing * strideAmp - _crouchBlend * 38f + _slideBlend * 12f - _landingCompressBlend * 18f;
            float lKneeX = Mathf.Max(0f, swing * (strideAmp + 4f)) + _crouchBlend * 62f + _slideBlend * 22f + _landingCompressBlend * 34f;
            float rKneeX = Mathf.Max(0f, -swing * (strideAmp + 4f)) + _crouchBlend * 62f + _slideBlend * 76f + _landingCompressBlend * 34f;
            float lHipYaw = 0f;
            float rHipYaw = 0f;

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

            if (_slamImpactBlend > 0.01f)
            {
                lHipX = Mathf.Lerp(lHipX, -96f, _slamImpactBlend);
                rHipX = Mathf.Lerp(rHipX, -96f, _slamImpactBlend);
                lKneeX = Mathf.Lerp(lKneeX, 58f, _slamImpactBlend);
                rKneeX = Mathf.Lerp(rKneeX, 58f, _slamImpactBlend);
                lHipYaw = Mathf.Lerp(0f, -10f, _slamImpactBlend);
                rHipYaw = Mathf.Lerp(0f, 10f, _slamImpactBlend);
                lHipRollZ = Mathf.Lerp(lHipRollZ, 0f, _slamImpactBlend);
                rHipRollZ = Mathf.Lerp(rHipRollZ, 0f, _slamImpactBlend);
            }

            Quaternion desiredLUpperLegRot = _lUpperLegBindRot * Quaternion.Euler(lHipX, lHipYaw, lHipRollZ);
            Quaternion desiredRUpperLegRot = _rUpperLegBindRot * Quaternion.Euler(rHipX, rHipYaw, rHipRollZ);
            Quaternion desiredLLowerLegRot = _lLowerLegBindRot * Quaternion.Euler(lKneeX, 0f, 0f);
            Quaternion desiredRLowerLegRot = _rLowerLegBindRot * Quaternion.Euler(rKneeX, 0f, 0f);

            // --- SMOOTH QUATERNION SLERP ACROSS POSE TRANSITIONS ---
            // Keep Hips/Torso lateral spring tracking crisp (rate 34) since DualMassSystem already simulates
            // smooth 120 Hz spring lag & overshoot; keep limbs/jumps smooth at rate 20.
            float limbSlerpRate = _slamImpactBlend > 0.5f ? 26f : 20f;
            float hipSlerpRate = 34f;
            float slerpT = _poseInitialized ? (1f - Mathf.Exp(-limbSlerpRate * dt)) : 1f;
            float hipT = _poseInitialized ? (1f - Mathf.Exp(-hipSlerpRate * dt)) : 1f;
            _poseInitialized = true;

            _smoothedHipsPos = Vector3.Lerp(_smoothedHipsPos, desiredHipsPos, hipT);
            _smoothedHipsRot = Quaternion.Slerp(_smoothedHipsRot, desiredHipsRot, hipT);
            _smoothedSpineRot = Quaternion.Slerp(_smoothedSpineRot, desiredSpineRot, hipT);
            _smoothedChestRot = Quaternion.Slerp(_smoothedChestRot, desiredChestRot, hipT);
            _smoothedUpperChestRot = Quaternion.Slerp(_smoothedUpperChestRot, desiredUpperChestRot, hipT);
            _smoothedHeadRot = Quaternion.Slerp(_smoothedHeadRot, desiredHeadRot, hipT);
            _smoothedLUpperArmRot = Quaternion.Slerp(_smoothedLUpperArmRot, desiredLUpperArmRot, slerpT);
            _smoothedRUpperArmRot = Quaternion.Slerp(_smoothedRUpperArmRot, desiredRUpperArmRot, slerpT);
            _smoothedLLowerArmRot = Quaternion.Slerp(_smoothedLLowerArmRot, desiredLLowerArmRot, slerpT);
            _smoothedRLowerArmRot = Quaternion.Slerp(_smoothedRLowerArmRot, desiredRLowerArmRot, slerpT);
            _smoothedLUpperLegRot = Quaternion.Slerp(_smoothedLUpperLegRot, desiredLUpperLegRot, slerpT);
            _smoothedRUpperLegRot = Quaternion.Slerp(_smoothedRUpperLegRot, desiredRUpperLegRot, slerpT);
            _smoothedLLowerLegRot = Quaternion.Slerp(_smoothedLLowerLegRot, desiredLLowerLegRot, slerpT);
            _smoothedRLowerLegRot = Quaternion.Slerp(_smoothedRLowerLegRot, desiredRLowerLegRot, slerpT);

            _hips.localPosition = _smoothedHipsPos;
            _hips.localRotation = _smoothedHipsRot;
            if (_spine != null) _spine.localRotation = _smoothedSpineRot;
            if (_chest != null) _chest.localRotation = _smoothedChestRot;
            if (_upperChest != null) _upperChest.localRotation = _smoothedUpperChestRot;
            if (_head != null)
            {
                _head.localRotation = _smoothedHeadRot;
                _head.localScale = _isFirstPerson ? new Vector3(0.001f, 0.001f, 0.001f) : Vector3.one;
            }
            if (_leftUpperArm != null) _leftUpperArm.localRotation = _smoothedLUpperArmRot;
            if (_rightUpperArm != null) _rightUpperArm.localRotation = _smoothedRUpperArmRot;
            if (_leftLowerArm != null) _leftLowerArm.localRotation = _smoothedLLowerArmRot;
            if (_rightLowerArm != null) _rightLowerArm.localRotation = _smoothedRLowerArmRot;
            if (_leftUpperLeg != null) _leftUpperLeg.localRotation = _smoothedLUpperLegRot;
            if (_rightUpperLeg != null) _rightUpperLeg.localRotation = _smoothedRUpperLegRot;
            if (_leftLowerLeg != null) _leftLowerLeg.localRotation = _smoothedLLowerLegRot;
            if (_rightLowerLeg != null) _rightLowerLeg.localRotation = _smoothedRLowerLegRot;

            // --- MULTI-SEGMENT DRAPED VEIL CLOTH SWAY ---
            UpdateVeilClothChain(dt);
        }

        private void ConfigureVrmSpringBones()
        {
            if (vrmInstance == null || vrmInstance.SpringBone == null || !_bonesCached)
                return;

            // Step 1: Configure colliders and joint settings once
            if (!_springBonesConfigured)
            {
                _springBonesConfigured = true;
                var skirtColliderGroups = new List<VRM10SpringBoneColliderGroup>();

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

                    bool isSkirt = false;
                    bool isHair = spring.Name != null && spring.Name.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    for (int i = 0; i < spring.Joints.Count; i++)
                    {
                        var j = spring.Joints[i];
                        if (j == null) continue;
                        if (j.name.IndexOf("Skirt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            j.name.IndexOf("Coat", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            isSkirt = true;
                            break;
                        }
                        if (j.name.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0)
                            isHair = true;
                    }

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

                        for (int i = 0; i < spring.Joints.Count; i++)
                        {
                            VRM10SpringBoneJoint j = spring.Joints[i];
                            if (j == null) continue;
                            if (isRearHair)
                            {
                                j.m_stiffnessForce = Mathf.Max(j.m_stiffnessForce, 2.45f);
                                j.m_dragForce = Mathf.Max(j.m_dragForce, 0.80f);
                                j.m_gravityPower = Mathf.Max(j.m_gravityPower, 0.55f);
                                j.m_gravityDir = Vector3.down;
                            }
                            else
                            {
                                j.m_stiffnessForce = Mathf.Max(j.m_stiffnessForce, 1.15f);
                                j.m_dragForce = Mathf.Max(j.m_dragForce, 0.62f);
                                j.m_gravityPower = Mathf.Max(j.m_gravityPower, 0.35f);
                                j.m_gravityDir = Vector3.down;
                            }
                        }
                        continue;
                    }

                    if (!isSkirt) continue;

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

                    // Normal waist-level skirt springs on other characters
                    if (rootJoint != null && _hips != null && rootJoint.transform.parent != _hips)
                        rootJoint.transform.SetParent(_hips, true);

                    for (int i = 0; i < spring.Joints.Count; i++)
                    {
                        VRM10SpringBoneJoint j = spring.Joints[i];
                        if (j == null) continue;
                        j.m_stiffnessForce = i == 0 ? 0.30f : (i == 1 ? 0.18f : 0.10f);
                        j.m_dragForce = 0.42f;
                        j.m_gravityPower = 1.25f;
                        j.m_gravityDir = Vector3.down;
                        j.m_jointRadius = 0.028f;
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

                // Add VRM10SpringBoneJoint components with relaxed, fluid cloth physics
                var sj0 = j0Go.AddComponent<VRM10SpringBoneJoint>();
                sj0.m_stiffnessForce = 0.30f;
                sj0.m_dragForce = 0.42f;
                sj0.m_gravityPower = 1.25f;
                sj0.m_gravityDir = Vector3.down;
                sj0.m_jointRadius = 0.032f;

                var sj1 = j1Go.AddComponent<VRM10SpringBoneJoint>();
                sj1.m_stiffnessForce = 0.18f;
                sj1.m_dragForce = 0.42f;
                sj1.m_gravityPower = 1.25f;
                sj1.m_gravityDir = Vector3.down;
                sj1.m_jointRadius = 0.032f;

                var sj2 = j2Go.AddComponent<VRM10SpringBoneJoint>();
                sj2.m_stiffnessForce = 0.10f;
                sj2.m_dragForce = 0.42f;
                sj2.m_gravityPower = 1.25f;
                sj2.m_gravityDir = Vector3.down;
                sj2.m_jointRadius = 0.032f;

                var spring = new Vrm10InstanceSpringBone.Spring($"SolanaSkirt_{c:00}");
                spring.Joints.Add(sj0);
                spring.Joints.Add(sj1);
                spring.Joints.Add(sj2);
                foreach (var cg in skirtColliderGroups)
                    spring.ColliderGroups.Add(cg);
                vrmInstance.SpringBone.Springs.Add(spring);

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
                _leftUpperLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _rightUpperLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _leftLowerLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _rightLowerLeg = humanoidAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);

                if (_hips != null) { _hipsBindPos = _hips.localPosition; _hipsBindRot = _hips.localRotation; }
                if (_spine != null) _spineBindRot = _spine.localRotation;
                if (_chest != null) _chestBindRot = _chest.localRotation;
                if (_upperChest != null) _upperChestBindRot = _upperChest.localRotation;
                if (_head != null) _headBindRot = _head.localRotation;
                if (_leftShoulder != null) _lShoulderBindRot = _leftShoulder.localRotation;
                if (_rightShoulder != null) _rShoulderBindRot = _rightShoulder.localRotation;
                if (_leftUpperArm != null) _lUpperArmBindRot = _leftUpperArm.localRotation;
                if (_rightUpperArm != null) _rUpperArmBindRot = _rightUpperArm.localRotation;
                if (_leftLowerArm != null) _lLowerArmBindRot = _leftLowerArm.localRotation;
                if (_rightLowerArm != null) _rLowerArmBindRot = _rightLowerArm.localRotation;
                if (_leftUpperLeg != null) _lUpperLegBindRot = _leftUpperLeg.localRotation;
                if (_rightUpperLeg != null) _rUpperLegBindRot = _rightUpperLeg.localRotation;
                if (_leftLowerLeg != null) _lLowerLegBindRot = _leftLowerLeg.localRotation;
                if (_rightLowerLeg != null) _rLowerLegBindRot = _rightLowerLeg.localRotation;

                if (veilChainBones != null)
                {
                    _veilBindRots = new Quaternion[veilChainBones.Length];
                    _veilBonePitch = new float[veilChainBones.Length];
                    _veilBoneRoll = new float[veilChainBones.Length];
                    for (int i = 0; i < veilChainBones.Length; i++)
                        _veilBindRots[i] = veilChainBones[i] != null ? veilChainBones[i].localRotation : Quaternion.identity;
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
                        if (r == null || _allHeadAreaRenderers.Contains(r)) continue;
                        string n = r.name.ToLowerInvariant();
                        if (n.Contains("face") || n.Contains("hair") || n.Contains("brow") || n.Contains("lash") || n.Contains("veil") || n.Contains("headband"))
                            _allHeadAreaRenderers.Add(r);
                    }
                }

                _bonesCached = true;
            }

            if (Application.isPlaying && _mtoonMaterials.Count == 0 && vrmInstance != null)
            {
                Renderer[] allRends = vrmInstance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < allRends.Length; i++)
                {
                    Material[] mats = allRends[i].materials;
                    for (int j = 0; j < mats.Length; j++)
                    {
                        if (mats[j] != null && mats[j].shader != null && mats[j].shader.name.Contains("MToon10"))
                        {
                            _mtoonMaterials.Add(mats[j]);
                        }
                    }
                }
            }
        }

        private void UpdateMToonRim(float springLoad, Color accentColor)
        {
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
