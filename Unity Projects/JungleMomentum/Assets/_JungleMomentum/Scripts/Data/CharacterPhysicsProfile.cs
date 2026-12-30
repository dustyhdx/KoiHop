using System;
using UnityEngine;
using JungleMomentum.Physics;

namespace JungleMomentum.Data
{
    public enum PhysicsDistributionType
    {
        BottomBased,
        TopBased,
        Balanced,
        Minimal
    }

    [CreateAssetMenu(
        fileName = "Profile_Character",
        menuName = "Jungle Momentum/Character Physics Profile",
        order = 1)]
    public class CharacterPhysicsProfile : ScriptableObject
    {
        [Header("Identity")]
        public string characterId = "solana";
        public string displayName = "Solana";
        public string archetypeTitle = "Slide & Bounce";
        public string dereConcept = "Kuudere Nun";
        public PhysicsDistributionType distribution = PhysicsDistributionType.BottomBased;
        public string routeName = "Cascading Temple Chutes";

        [Header("Dual-Mass Physics")]
        [Range(0.5f, 2.2f)] public float upperTorsoMass = 0.7f;
        [Range(0.5f, 2.2f)] public float glutealMass = 2.0f;
        [Range(40f, 200f)] public float stiffness = 90f;
        [Range(0.2f, 1.0f)] public float dampingRatio = 0.45f;
        [Range(0f, 0.4f)] public float feedbackStrength = 0.35f;

        [Header("Visual Accent")]
        public Color accentColor = new Color(1f, 0.8156863f, 0f, 1f); // #FFD000
        public Color secondaryColor = new Color(0.11f, 0.11f, 0.14f, 1f);

        public float TotalMassFactor =>
            1f + 0.25f * (upperTorsoMass - 1f) + 0.15f * (glutealMass - 1f);

        public PhysicsModifiers ComputeModifiers()
        {
            float u = upperTorsoMass - 1f;
            float l = glutealMass - 1f;
            float t = Mathf.Max(0.25f, 1f + 0.25f * u + 0.15f * l);

            return new PhysicsModifiers
            {
                GravityMultiplier = 1f + 0.08f * l,
                DownhillSlideAccelMultiplier = 1f + 0.35f * l,
                SlideFrictionMultiplier = Mathf.Max(0.05f, 1f - 0.30f * l),
                GroundAccelMultiplier = 1f / t,
                GroundFrictionMultiplier = 1f / t,
                AirAccelMultiplier = 1f / t,
                ModelTurnRateRadPerSec = 14f / t
            };
        }

        public string GetDistributionLabel()
        {
            return distribution switch
            {
                PhysicsDistributionType.BottomBased => "Bottom-Based",
                PhysicsDistributionType.TopBased => "Top-Based",
                PhysicsDistributionType.Balanced => "Balanced",
                PhysicsDistributionType.Minimal => "Minimal",
                _ => "Custom"
            };
        }
    }
}
