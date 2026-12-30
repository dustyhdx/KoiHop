using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    public enum VrmExpressionMood
    {
        Neutral,
        Happy,
        Surprised,
        Annoyed
    }

    /// <summary>
    /// Shared visual rig contract implemented by both GreyboxProxyRig (Phase 1)
    /// and VrmCharacterRig (VRM 1.0 characters from Phase 2 onward).
    /// </summary>
    public abstract class CharacterVisualRigBase : MonoBehaviour
    {
        public virtual float CurrentModelYawDeg => transform.eulerAngles.y;
        public abstract void ApplyProfile(CharacterPhysicsProfile profile, float initialYawDeg);
        public abstract void SetFirstPersonHeadHidden(bool hidden);
        public abstract void TriggerSlamShockwave(Vector3 worldPos, Color accentColor);
        public virtual void NotifySlamImpact(float impactSpeed) { }
        public virtual void NotifyJumpImpulse(bool isSlamBounce, float slamStrength) { }
        public virtual void NotifyLandImpulse(float impactSpeed) { }
        public virtual void NotifySprintChanged(bool sprintStarted) { }
        public virtual void NotifyInertiaWhip(float lateralSign) { }
        public virtual void NotifyPoleLaunch(float launchSpeed) { }
        public virtual bool TryGetFirstPersonEyeAnchor(out Vector3 eyePos, out Vector3 headUp, out Vector3 headForward)
        {
            eyePos = transform.position + Vector3.up * 1.52f;
            headUp = Vector3.up;
            headForward = transform.forward;
            return false;
        }
        public abstract void UpdateRig(
            in PlayerPhysicsState state,
            DualMassSystem dualMass,
            CharacterPhysicsProfile profile,
            float turnRateRadPerSec,
            bool isFirstPerson,
            float dt);

        public virtual void SetExpression(VrmExpressionMood mood, float weight = 1f) { }
        public virtual void SetDateExpression(DateExpressionTag tag, float intensity = 1f, bool immediate = false)
        {
            VrmExpressionMood fallback = tag switch
            {
                DateExpressionTag.Smile => VrmExpressionMood.Happy,
                DateExpressionTag.Smirk => VrmExpressionMood.Happy,
                DateExpressionTag.Soft => VrmExpressionMood.Happy,
                DateExpressionTag.Annoyed => VrmExpressionMood.Annoyed,
                DateExpressionTag.Surprised => VrmExpressionMood.Surprised,
                DateExpressionTag.Blush => VrmExpressionMood.Surprised,
                _ => VrmExpressionMood.Neutral
            };
            SetExpression(fallback, intensity);
        }
    }
}
