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
        public abstract void ApplyProfile(CharacterPhysicsProfile profile, float initialYawDeg);
        public abstract void SetFirstPersonHeadHidden(bool hidden);
        public abstract void TriggerSlamShockwave(Vector3 worldPos, Color accentColor);
        public virtual void NotifySlamImpact(float impactSpeed) { }
        public virtual void NotifyJumpImpulse(bool isSlamBounce, float slamStrength) { }
        public virtual void NotifyLandImpulse(float impactSpeed) { }
        public virtual void NotifySprintChanged(bool sprintStarted) { }
        public virtual void NotifyInertiaWhip(float lateralSign) { }
        public abstract void UpdateRig(
            in PlayerPhysicsState state,
            DualMassSystem dualMass,
            CharacterPhysicsProfile profile,
            float turnRateRadPerSec,
            bool isFirstPerson,
            float dt);

        public virtual void SetExpression(VrmExpressionMood mood, float weight = 1f) { }
    }
}
