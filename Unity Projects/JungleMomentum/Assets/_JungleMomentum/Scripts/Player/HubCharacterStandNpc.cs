using UnityEngine;
using UniVRM10;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Drives poised standing idle animation, relaxed arm placement (no T-pose), gentle breathing,
    /// proximity player look-at, and optional tail sway for VRM 1.0 cast NPCs standing at their
    /// character portals in JungleHub.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class HubCharacterStandNpc : MonoBehaviour
    {
        [SerializeField] private Vrm10Instance vrmInstance;
        [SerializeField] private Transform[] tailBones;
        [SerializeField] private VrmExpressionMood idleMood = VrmExpressionMood.Happy;
        [SerializeField] private float idleMoodWeight = 0.25f;
        [SerializeField] private float phaseOffset;

        private Animator _anim;
        private Transform _spine;
        private Transform _chest;
        private Transform _head;
        private Transform _leftShoulder;
        private Transform _rightShoulder;
        private Transform _leftUpperArm;
        private Transform _rightUpperArm;
        private Transform _leftLowerArm;
        private Transform _rightLowerArm;
        private Transform _leftHand;
        private Transform _rightHand;
        private readonly Transform[] _leftFingers = new Transform[15];
        private readonly Transform[] _rightFingers = new Transform[15];
        private readonly Quaternion[] _leftFingerBinds = new Quaternion[15];
        private readonly Quaternion[] _rightFingerBinds = new Quaternion[15];

        private static readonly HumanBodyBones[] LeftFingerIds =
        {
            HumanBodyBones.LeftThumbProximal,  HumanBodyBones.LeftThumbIntermediate,  HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal,  HumanBodyBones.LeftIndexIntermediate,  HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal,   HumanBodyBones.LeftRingIntermediate,   HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
        };

        private static readonly HumanBodyBones[] RightFingerIds =
        {
            HumanBodyBones.RightThumbProximal,  HumanBodyBones.RightThumbIntermediate,  HumanBodyBones.RightThumbDistal,
            HumanBodyBones.RightIndexProximal,  HumanBodyBones.RightIndexIntermediate,  HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal,   HumanBodyBones.RightRingIntermediate,   HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
        };

        private static readonly float[] FingerCascade = { 1.0f, 0.86f, 1.00f, 1.12f, 1.22f };

        private Quaternion _spineBind;
        private Quaternion _chestBind;
        private Quaternion _headBind;
        private Quaternion _lShBind;
        private Quaternion _rShBind;
        private Quaternion _lUpArmBind;
        private Quaternion _rUpArmBind;
        private Quaternion _lLowArmBind;
        private Quaternion _rLowArmBind;
        private Quaternion _lHandBind;
        private Quaternion _rHandBind;
        private Quaternion[] _tailBinds;

        private bool _cached;
        private float _t;
        private float _curLookYaw;
        private JunglePlayerController _player;

        public void Configure(Vrm10Instance instance, Transform[] tailChain, VrmExpressionMood mood, float moodWeight, float offset)
        {
            vrmInstance = instance;
            tailBones = tailChain;
            idleMood = mood;
            idleMoodWeight = moodWeight;
            phaseOffset = offset;
            _cached = false;
        }

        private void Awake()
        {
            CacheBones();
        }

        private void Start()
        {
            _player = FindAnyObjectByType<JunglePlayerController>();
        }

        private void CacheBones()
        {
            if (vrmInstance == null)
                vrmInstance = GetComponentInChildren<Vrm10Instance>(true);
            if (vrmInstance == null) return;

            _anim = vrmInstance.GetComponent<Animator>();
            if (_anim == null || !_anim.isHuman) return;

            _spine = _anim.GetBoneTransform(HumanBodyBones.Spine);
            _chest = _anim.GetBoneTransform(HumanBodyBones.Chest);
            _head = _anim.GetBoneTransform(HumanBodyBones.Head);
            _leftShoulder = _anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
            _rightShoulder = _anim.GetBoneTransform(HumanBodyBones.RightShoulder);
            _leftUpperArm = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightUpperArm = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _leftLowerArm = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _rightLowerArm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _leftHand = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _rightHand = _anim.GetBoneTransform(HumanBodyBones.RightHand);

            for (int i = 0; i < 15; i++)
            {
                _leftFingers[i] = _anim.GetBoneTransform(LeftFingerIds[i]);
                _leftFingerBinds[i] = _leftFingers[i] != null ? _leftFingers[i].localRotation : Quaternion.identity;
                _rightFingers[i] = _anim.GetBoneTransform(RightFingerIds[i]);
                _rightFingerBinds[i] = _rightFingers[i] != null ? _rightFingers[i].localRotation : Quaternion.identity;
            }

            if (_spine != null) _spineBind = _spine.localRotation;
            if (_chest != null) _chestBind = _chest.localRotation;
            if (_head != null) _headBind = _head.localRotation;
            if (_leftShoulder != null) _lShBind = _leftShoulder.localRotation;
            if (_rightShoulder != null) _rShBind = _rightShoulder.localRotation;
            if (_leftUpperArm != null) _lUpArmBind = _leftUpperArm.localRotation;
            if (_rightUpperArm != null) _rUpArmBind = _rightUpperArm.localRotation;
            if (_leftLowerArm != null) _lLowArmBind = _leftLowerArm.localRotation;
            if (_rightLowerArm != null) _rLowArmBind = _rightLowerArm.localRotation;
            if (_leftHand != null) _lHandBind = _leftHand.localRotation;
            if (_rightHand != null) _rHandBind = _rightHand.localRotation;

            if (tailBones != null)
            {
                _tailBinds = new Quaternion[tailBones.Length];
                for (int i = 0; i < tailBones.Length; i++)
                    _tailBinds[i] = tailBones[i] != null ? tailBones[i].localRotation : Quaternion.identity;
            }

            _cached = true;
        }

        private void LateUpdate()
        {
            if (!_cached) CacheBones();
            if (!_cached) return;

            float dt = Mathf.Max(0.001f, Time.deltaTime);
            _t += dt;
            float breath = Mathf.Sin(_t * 1.9f + phaseOffset);

            // Subtle friendly look-at when the player walks near this character's stand
            float targetYaw = 0f;
            if (_player != null)
            {
                Vector3 toPlayer = _player.transform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 100f && toPlayer.sqrMagnitude > 0.25f)
                {
                    Vector3 localDir = transform.InverseTransformDirection(toPlayer.normalized);
                    float ang = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                    targetYaw = Mathf.Clamp(ang * 0.55f, -32f, 32f);
                }
            }
            _curLookYaw = Mathf.Lerp(_curLookYaw, targetYaw, 1f - Mathf.Exp(-6f * dt));

            if (_spine != null) _spine.localRotation = _spineBind * Quaternion.Euler(breath * 1.1f, 0f, 0f);
            if (_chest != null) _chest.localRotation = _chestBind * Quaternion.Euler(breath * 0.9f, _curLookYaw * 0.25f, 0f);
            if (_head != null) _head.localRotation = _headBind * Quaternion.Euler(0f, _curLookYaw * 0.75f, Mathf.Sin(_t * 1.1f + phaseOffset) * 2.2f);

            if (_leftShoulder != null) _leftShoulder.localRotation = _lShBind * Quaternion.Euler(0f, 0f, -1.5f);
            if (_rightShoulder != null) _rightShoulder.localRotation = _rShBind * Quaternion.Euler(0f, 0f, 1.5f);
            if (_leftUpperArm != null) _leftUpperArm.localRotation = _lUpArmBind * Quaternion.Euler(-3f, 0f, 66.0f + breath * 1.1f);
            if (_rightUpperArm != null) _rightUpperArm.localRotation = _rUpArmBind * Quaternion.Euler(-3f, 0f, -(66.0f + breath * 1.1f));
            if (_leftLowerArm != null) _leftLowerArm.localRotation = _lLowArmBind * Quaternion.Euler(0f, 18f, -1.5f);
            if (_rightLowerArm != null) _rightLowerArm.localRotation = _rLowArmBind * Quaternion.Euler(0f, -18f, 1.5f);
            if (_leftHand != null) _leftHand.localRotation = _lHandBind * Quaternion.Euler(-6f, 0f, 2.5f + breath * 1.0f);
            if (_rightHand != null) _rightHand.localRotation = _rHandBind * Quaternion.Euler(-6f, 0f, -(2.5f + breath * 1.0f));

            ApplyRelaxedFingers(_leftFingers, _leftFingerBinds, 1f, breath);
            ApplyRelaxedFingers(_rightFingers, _rightFingerBinds, -1f, breath);

            if (tailBones != null && _tailBinds != null)
            {
                for (int i = 0; i < tailBones.Length && i < _tailBinds.Length; i++)
                {
                    if (tailBones[i] == null) continue;
                    float wag = Mathf.Sin(_t * 2.5f + phaseOffset - i * 0.85f) * (8f + i * 4.5f);
                    tailBones[i].localRotation = _tailBinds[i] * Quaternion.Euler(0f, wag, 0f);
                }
            }

            if (vrmInstance != null && vrmInstance.Runtime != null && vrmInstance.Runtime.Expression != null)
            {
                ExpressionKey key = idleMood switch
                {
                    VrmExpressionMood.Happy => ExpressionKey.Happy,
                    VrmExpressionMood.Surprised => ExpressionKey.Surprised,
                    VrmExpressionMood.Annoyed => ExpressionKey.Angry,
                    _ => ExpressionKey.Neutral
                };
                vrmInstance.Runtime.Expression.SetWeight(key, idleMoodWeight);
            }
        }

        private static void ApplyRelaxedFingers(Transform[] bones, Quaternion[] binds, float sign, float breath)
        {
            if (bones[0] != null) bones[0].localRotation = binds[0] * Quaternion.Euler(0f, sign * 14f, sign * 26f);
            if (bones[1] != null) bones[1].localRotation = binds[1] * Quaternion.Euler(0f, sign * 8f, sign * 16f);
            if (bones[2] != null) bones[2].localRotation = binds[2] * Quaternion.Euler(0f, 0f, sign * 12f);
            float b = breath * 1.4f;
            for (int f = 1; f < 5; f++)
            {
                float c = FingerCascade[f];
                int idx = f * 3;
                if (bones[idx] != null) bones[idx].localRotation = binds[idx] * Quaternion.Euler(0f, 0f, sign * (23.5f + b) * c);
                if (bones[idx + 1] != null) bones[idx + 1].localRotation = binds[idx + 1] * Quaternion.Euler(0f, 0f, sign * (29.5f + b) * c);
                if (bones[idx + 2] != null) bones[idx + 2].localRotation = binds[idx + 2] * Quaternion.Euler(0f, 0f, sign * 17.5f * c);
            }
        }
    }
}
