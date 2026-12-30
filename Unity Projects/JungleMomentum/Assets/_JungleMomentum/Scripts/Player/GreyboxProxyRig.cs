using UnityEngine;
using UnityEngine.Rendering;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Stylized articulated grey-box proxy rig for Phase 1 playtesting.
    /// Visualizes character mass silhouette, live upper/lower Dual-Mass spring follow-through,
    /// volume-preserving squash-and-stretch, slide/wall-run posture, 1st-person head hiding,
    /// and Slam-Bounce shockwave rings.
    /// </summary>
    public class GreyboxProxyRig : CharacterVisualRigBase
    {
        [Header("Rig Pivots")]
        [SerializeField] private Transform yawRoot;
        [SerializeField] private Transform squashStretchPivot;
        [SerializeField] private Transform pelvisPivot;
        [SerializeField] private Transform lowerMassVisual;
        [SerializeField] private Transform torsoPivot;
        [SerializeField] private Transform upperMassVisual;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform leftLegPivot;
        [SerializeField] private Transform rightLegPivot;
        [SerializeField] private Transform leftArmPivot;
        [SerializeField] private Transform rightArmPivot;

        [Header("Renderers")]
        [SerializeField] private Renderer[] headRenderers;
        [SerializeField] private Renderer[] accentRenderers;
        [SerializeField] private Renderer[] bodyRenderers;

        [Header("Shockwave VFX")]
        [SerializeField] private Transform shockwaveRing;
        [SerializeField] private Renderer shockwaveRenderer;

        private float _modelYawDeg;
        private float _stridePhase;
        private float _crouchBlend;
        private float _shockwaveTimer;
        private MaterialPropertyBlock _accentBlock;
        private MaterialPropertyBlock _shockBlock;
        private CharacterPhysicsProfile _profile;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _accentBlock = new MaterialPropertyBlock();
            _shockBlock = new MaterialPropertyBlock();
            if (shockwaveRing != null)
                shockwaveRing.gameObject.SetActive(false);
        }

        public void BindParts(
            Transform yawRootTf,
            Transform squashPivotTf,
            Transform pelvisTf,
            Transform lowerVisualTf,
            Transform torsoTf,
            Transform upperVisualTf,
            Transform headTf,
            Transform leftLegTf,
            Transform rightLegTf,
            Transform leftArmTf,
            Transform rightArmTf,
            Renderer[] headRends,
            Renderer[] accentRends,
            Renderer[] bodyRends,
            Transform shockRingTf,
            Renderer shockRingRend)
        {
            yawRoot = yawRootTf;
            squashStretchPivot = squashPivotTf;
            pelvisPivot = pelvisTf;
            lowerMassVisual = lowerVisualTf;
            torsoPivot = torsoTf;
            upperMassVisual = upperVisualTf;
            headPivot = headTf;
            leftLegPivot = leftLegTf;
            rightLegPivot = rightLegTf;
            leftArmPivot = leftArmTf;
            rightArmPivot = rightArmTf;
            headRenderers = headRends;
            accentRenderers = accentRends;
            bodyRenderers = bodyRends;
            shockwaveRing = shockRingTf;
            shockwaveRenderer = shockRingRend;
        }

        public override void ApplyProfile(CharacterPhysicsProfile profile, float initialYawDeg)
        {
            _profile = profile;
            _modelYawDeg = initialYawDeg;

            if (profile == null) return;

            // Live silhouette scaling matching each character's mass distribution
            if (lowerMassVisual != null)
            {
                float g = Mathf.Clamp(profile.glutealMass, 0.5f, 2.2f);
                float widthScale = 0.78f + (g - 0.5f) * 0.30f;
                float depthScale = 0.76f + (g - 0.5f) * 0.32f;
                lowerMassVisual.localScale = new Vector3(0.42f * widthScale, 0.30f, 0.34f * depthScale);
            }

            if (upperMassVisual != null)
            {
                float u = Mathf.Clamp(profile.upperTorsoMass, 0.5f, 2.2f);
                float chestWidth = 0.80f + (u - 0.5f) * 0.28f;
                float chestDepth = 0.76f + (u - 0.5f) * 0.34f;
                upperMassVisual.localScale = new Vector3(0.44f * chestWidth, 0.44f, 0.30f * chestDepth);
            }

            ApplyAccentTint(profile.accentColor, 0f);
        }

        public override void SetFirstPersonHeadHidden(bool hidden)
        {
            if (headRenderers == null) return;
            ShadowCastingMode mode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            for (int i = 0; i < headRenderers.Length; i++)
            {
                if (headRenderers[i] != null)
                    headRenderers[i].shadowCastingMode = mode;
            }
        }

        public override void TriggerSlamShockwave(Vector3 worldPos, Color accentColor)
        {
            if (shockwaveRing == null) return;
            shockwaveRing.gameObject.SetActive(true);
            shockwaveRing.position = worldPos + Vector3.up * 0.08f;
            shockwaveRing.localScale = new Vector3(0.6f, 0.04f, 0.6f);
            _shockwaveTimer = 0.38f;
            UpdateShockwaveVisual(accentColor, 0f);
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
            {
                ApplyProfile(profile, state.Yaw * Mathf.Rad2Deg);
            }

            // 1. Character model yaw turns at 14/T rad/s (never affects camera/mouse look)
            float targetYawDeg = state.Yaw * Mathf.Rad2Deg;
            float horizSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);
            if (!isFirstPerson && horizSpeed > 2.0f && !state.IsWallRunning)
            {
                float velYawDeg = Mathf.Atan2(state.Velocity.x, state.Velocity.z) * Mathf.Rad2Deg;
                float angleDelta = Mathf.Abs(Mathf.DeltaAngle(targetYawDeg, velYawDeg));
                if (angleDelta < 75f)
                    targetYawDeg = Mathf.LerpAngle(targetYawDeg, velYawDeg, 0.35f);
            }

            float maxTurnDeg = turnRateRadPerSec * Mathf.Rad2Deg * dt;
            _modelYawDeg = Mathf.MoveTowardsAngle(_modelYawDeg, targetYawDeg, maxTurnDeg);

            if (yawRoot != null)
            {
                float wallLeanRoll = state.IsWallRunning ? state.WallSide * 18f : 0f;
                float crouchLeanRoll = -state.LeanDir * 14f;
                yawRoot.localRotation = Quaternion.Euler(0f, _modelYawDeg, wallLeanRoll + crouchLeanRoll);
            }

            // 2. Volume-preserving squash-and-stretch driven by vertical spring offset (feet clamped >= ground plane)
            float crouchTarget = (state.IsCrouching || state.IsSliding) ? 1f : 0f;
            _crouchBlend = Mathf.Lerp(_crouchBlend, crouchTarget, 1f - Mathf.Exp(-18f * dt));

            float verticalSpring = dualMass != null ? dualMass.CombinedVerticalOffset : 0f;
            float s = Mathf.Clamp(verticalSpring * 0.25f, -0.35f, 0.35f);
            float scaleY = 1f + s;
            float scaleXZ = 1f / Mathf.Sqrt(Mathf.Max(0.25f, scaleY));
            float crouchY = Mathf.Lerp(1f, 0.68f, _crouchBlend);

            if (squashStretchPivot != null)
            {
                squashStretchPivot.localScale = new Vector3(scaleXZ, scaleY * crouchY, scaleXZ);
                // Keep feet cleanly above ground plane during slide tuck and Slam-Bounce compression
                float slideLift = state.IsSliding ? 0.08f : 0f;
                float compressionLift = Mathf.Max(0f, -s) * 0.14f;
                squashStretchPivot.localPosition = new Vector3(0f, Mathf.Max(0f, slideLift + compressionLift), 0f);
            }

            // 3. Transform world-space spring offsets into rig-local space for visible torso & hip follow-through
            Quaternion invRigRot = Quaternion.Euler(0f, -_modelYawDeg, 0f);
            Vector3 upperLocal = dualMass != null ? invRigRot * dualMass.UpperBody.Offset : Vector3.zero;
            Vector3 lowerLocal = dualMass != null ? invRigRot * dualMass.LowerBody.Offset : Vector3.zero;

            float upperAmp = profile != null ? (0.14f + 0.14f * profile.upperTorsoMass) : 0.22f;
            float lowerAmp = profile != null ? (0.14f + 0.14f * profile.glutealMass) : 0.22f;

            // Keep Lumi's visual secondary motion restrained to match her minimal profile
            if (profile != null && profile.distribution == PhysicsDistributionType.Minimal)
            {
                upperAmp *= 0.45f;
                lowerAmp *= 0.45f;
            }

            float slideBodyPitch = state.IsSliding ? -22f : 0f;
            if (pelvisPivot != null)
            {
                float pelvisY = Mathf.Max(0.84f, 0.88f + lowerLocal.y * lowerAmp * 0.65f);
                pelvisPivot.localPosition = new Vector3(
                    lowerLocal.x * lowerAmp,
                    pelvisY,
                    lowerLocal.z * lowerAmp);
                pelvisPivot.localRotation = Quaternion.Euler(
                    slideBodyPitch * 0.45f + lowerLocal.z * 26f * (profile != null ? profile.glutealMass * 0.55f : 0.6f),
                    0f,
                    -lowerLocal.x * 28f * (profile != null ? profile.glutealMass * 0.55f : 0.6f));
            }

            if (torsoPivot != null)
            {
                torsoPivot.localPosition = new Vector3(
                    upperLocal.x * upperAmp,
                    0.34f + Mathf.Max(-0.08f, upperLocal.y * upperAmp * 0.6f),
                    upperLocal.z * upperAmp);
                torsoPivot.localRotation = Quaternion.Euler(
                    slideBodyPitch * 0.55f + upperLocal.z * 32f * (profile != null ? profile.upperTorsoMass * 0.55f : 0.6f),
                    0f,
                    -upperLocal.x * 34f * (profile != null ? profile.upperTorsoMass * 0.55f : 0.6f));
            }

            if (headPivot != null)
            {
                float headPitch = Mathf.Clamp(-state.Pitch * Mathf.Rad2Deg * 0.45f, -30f, 30f);
                headPivot.localRotation = Quaternion.Euler(headPitch, 0f, 0f);
            }

            // 4. Procedural limb swing for readable momentum
            if (state.Grounded && !state.IsSliding && horizSpeed > 0.4f)
            {
                _stridePhase += dt * Mathf.Clamp(horizSpeed * 1.45f, 3f, 18f);
            }
            float swing = state.IsSliding ? 0f : (state.Grounded ? Mathf.Sin(_stridePhase) * Mathf.Clamp01(horizSpeed / 7.5f) * 38f : 18f);
            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(state.IsSliding ? -55f : swing, 0f, 0f);
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(state.IsSliding ? 25f : -swing, 0f, 0f);
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-swing * 0.85f, 0f, 12f);
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(swing * 0.85f, 0f, -12f);

            // 5. Spring load rim/emission feedback
            if (profile != null)
            {
                float load = dualMass != null ? dualMass.SpringLoad : 0f;
                ApplyAccentTint(profile.accentColor, load);
            }

            // 6. Slam-Bounce shockwave ring animation
            if (_shockwaveTimer > 0f && shockwaveRing != null)
            {
                _shockwaveTimer = Mathf.Max(0f, _shockwaveTimer - dt);
                float t = 1f - (_shockwaveTimer / 0.38f);
                float radius = Mathf.Lerp(0.6f, 5.2f, 1f - Mathf.Pow(1f - t, 3f));
                shockwaveRing.localScale = new Vector3(radius, 0.04f, radius);
                UpdateShockwaveVisual(profile != null ? profile.accentColor : Color.yellow, t);
                if (_shockwaveTimer <= 0f)
                    shockwaveRing.gameObject.SetActive(false);
            }
        }

        private void ApplyAccentTint(Color accent, float springLoad)
        {
            if (accentRenderers == null) return;
            if (_accentBlock == null) _accentBlock = new MaterialPropertyBlock();

            Color emission = accent * (0.35f + springLoad * 1.85f);
            for (int i = 0; i < accentRenderers.Length; i++)
            {
                Renderer r = accentRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_accentBlock);
                _accentBlock.SetColor(BaseColorId, accent);
                _accentBlock.SetColor(ColorId, accent);
                _accentBlock.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_accentBlock);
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
