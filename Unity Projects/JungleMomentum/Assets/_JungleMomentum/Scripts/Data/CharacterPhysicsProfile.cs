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

        [Header("Build Tradeoffs (Upsides & Downsides)")]
        [Range(0.75f, 1.35f)] public float sprintSpeedScale = 1.0f;
        [Range(0.25f, 1.60f)] public float zeroStartAccelScale = 1.0f;
        [Range(0.45f, 1.60f)] public float brakingFrictionScale = 1.0f;
        [Range(0.45f, 1.60f)] public float highSpeedTurnControlScale = 1.0f;
        [Range(0.85f, 1.15f)] public float baseJumpForceScale = 1.0f;
        [Range(0.65f, 1.60f)] public float airControlScale = 1.0f;
        [Range(0.75f, 1.35f)] public float airDriftCarryScale = 1.0f;
        [Range(0.60f, 1.75f)] public float downhillSlideAccelScale = 1.0f;
        [Range(0.45f, 1.80f)] public float slideFrictionScale = 1.0f;
        [Range(0.60f, 1.75f)] public float flatCoastDragScale = 1.0f;
        [Range(0.65f, 1.90f)] public float uphillBleedScale = 1.0f;
        [Range(0.85f, 1.35f)] public float poleSlingshotSpeedScale = 1.0f;
        [Range(0.85f, 1.25f)] public float poleSlingshotUpScale = 1.0f;
        [Range(0.80f, 1.35f)] public float wallRunMomentumScale = 1.0f;
        [Range(0.80f, 1.40f)] public float wallKickGainScale = 1.0f;
        [Range(0.60f, 1.30f)] public float wallCooldownScale = 1.0f;
        [Range(0.75f, 1.40f)] public float landingRecoveryScale = 1.0f;

        [Header("Dual-Mass Technique Tradeoffs")]
        [Range(0.20f, 2.20f)] public float slamBounceHeightScale = 1.0f;
        [Range(0.35f, 1.45f)] public float slamBounceHorizScale = 1.0f;
        [Range(0.45f, 1.85f)] public float inertiaWhipBurstScale = 1.0f;
        [Range(22f, 36f)] public float inertiaWhipSpeedCeiling = 36f;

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
                DownhillSlideAccelMultiplier = (1f + 0.35f * l) * Mathf.Max(0.25f, downhillSlideAccelScale),
                SlideFrictionMultiplier = Mathf.Max(0.05f, (1f - 0.30f * l) * Mathf.Max(0.2f, slideFrictionScale)),
                GroundAccelMultiplier = 1f / t,
                GroundFrictionMultiplier = 1f / t,
                AirAccelMultiplier = 1f / t,
                ModelTurnRateRadPerSec = (14f / t) * Mathf.Lerp(1f, Mathf.Max(0.5f, highSpeedTurnControlScale), 0.35f),
                SprintSpeedMultiplier = Mathf.Max(0.5f, sprintSpeedScale),
                ZeroStartAccelMultiplier = Mathf.Max(0.20f, zeroStartAccelScale),
                BrakingFrictionMultiplier = Mathf.Max(0.35f, brakingFrictionScale),
                HighSpeedTurnControlMultiplier = Mathf.Max(0.4f, highSpeedTurnControlScale),
                BaseJumpForceMultiplier = Mathf.Max(0.75f, baseJumpForceScale),
                AirControlMultiplier = Mathf.Max(0.5f, airControlScale),
                AirDriftCarryMultiplier = Mathf.Max(0.65f, airDriftCarryScale),
                FlatCoastDragMultiplier = Mathf.Max(0.45f, flatCoastDragScale),
                UphillBleedMultiplier = Mathf.Max(0.5f, uphillBleedScale),
                PoleSlingshotSpeedMultiplier = Mathf.Max(0.75f, poleSlingshotSpeedScale),
                PoleSlingshotUpMultiplier = Mathf.Max(0.75f, poleSlingshotUpScale),
                WallRunMomentumMultiplier = Mathf.Max(0.7f, wallRunMomentumScale),
                WallKickGainMultiplier = Mathf.Max(0.7f, wallKickGainScale),
                WallCooldownMultiplier = Mathf.Max(0.5f, wallCooldownScale),
                LandingRecoveryMultiplier = Mathf.Max(0.65f, landingRecoveryScale)
            };
        }

        public DualMassSettings ToDualMassSettings()
        {
            return new DualMassSettings
            {
                UpperTorsoMass = upperTorsoMass,
                GlutealMass = glutealMass,
                Stiffness = stiffness,
                DampingRatio = dampingRatio,
                FeedbackStrength = feedbackStrength,
                SlamBounceHeightMultiplier = Mathf.Max(0.20f, slamBounceHeightScale),
                SlamBounceHorizMultiplier = Mathf.Max(0.35f, slamBounceHorizScale),
                InertiaWhipBurstMultiplier = Mathf.Max(0.35f, inertiaWhipBurstScale),
                InertiaWhipSpeedCeiling = Mathf.Clamp(inertiaWhipSpeedCeiling, 20f, KinetaPhysics.MaxHorizontalSpeedHardCap),
                LandingRecoveryMultiplier = Mathf.Max(0.65f, landingRecoveryScale)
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
