using System;
using UnityEngine;

namespace JungleMomentum.Physics
{
    [Serializable]
    public struct SpringMassBody
    {
        public float M;
        public Vector3 Offset;
        public Vector3 Vel;
    }

    public struct DualMassSettings
    {
        public float UpperTorsoMass;
        public float GlutealMass;
        public float Stiffness;
        public float DampingRatio;
        public float FeedbackStrength;

        // Character build technique multipliers (all default to 1f / 36f ceiling)
        public float SlamBounceHeightMultiplier;
        public float SlamBounceHorizMultiplier;
        public float InertiaWhipBurstMultiplier;
        public float InertiaWhipSpeedCeiling;
        public float LandingRecoveryMultiplier;

        public static DualMassSettings UnmodifiedZeroFeedback => new DualMassSettings
        {
            UpperTorsoMass = 1f,
            GlutealMass = 1f,
            Stiffness = 90f,
            DampingRatio = 0.5f,
            FeedbackStrength = 0f,
            SlamBounceHeightMultiplier = 1f,
            SlamBounceHorizMultiplier = 1f,
            InertiaWhipBurstMultiplier = 1f,
            InertiaWhipSpeedCeiling = KinetaPhysics.MaxHorizontalSpeedHardCap,
            LandingRecoveryMultiplier = 1f
        };
    }

    public struct DualMassEvents
    {
        public bool InertiaWhipTriggered;
        public bool SlamBounceTriggered;
        public float SlamBounceStrength;
    }

    /// <summary>
    /// 4-substep dual point-mass spring-damper force feedback system with
    /// speed/input-adaptive stop damping, Inertia Whip, and Slam-Bounce techniques.
    /// </summary>
    [Serializable]
    public class DualMassSystem
    {
        public const float MassScale = 0.3f;
        public const float MaxDvClamp = 10f;
        public const float BorrowedReturnTau = 0.3f;
        public const float LateralBorrowedReturnTau = 0.42f;

        public const float StopDampingSpeedThreshold = 1.6f;
        public const float StopCriticalDampingRatio = 0.98f;

        public const float WhipArmThreshold = 0.25f;
        public const float LowerWhipArmThreshold = 0.22f;
        public const float WhipWindow = 0.28f;
        public const float WhipCooldownDuration = 0.80f;

        public const float SlamImpactMinSpeed = 11.0f;
        public const float SlamWindowDuration = 0.16f;

        public SpringMassBody UpperBody;
        public SpringMassBody LowerBody;

        // Dedicated 120 Hz visual secondary-motion oscillators (zero velocity feedback -> zero physics drift!)
        // Scaled directly by UpperTorsoMass / GlutealMass for ZZZ-style bust, torso, hip, skirt & hair rebound.
        public SpringMassBody SecondaryUpper;
        public SpringMassBody SecondaryLower;

        private Vector3 _prevVelocity;
        private Vector3 _borrowed;
        private bool _wasGrounded;

        private float _stopSettleBlend;
        private float _upperMassNorm;
        private float _lowerMassNorm;

        private float _whipArmTimer;
        private int _whipArmSign;
        private float _lowerWhipArmTimer;
        private int _lowerWhipArmSign;
        private int _prevStrafeSign;
        private float _whipCooldown;

        private float _slamBounceWindow;

        public Vector3 BorrowedMomentum => _borrowed;
        public bool IsWhipArmed => (_whipArmTimer > 0f && _whipArmSign != 0) || (_lowerWhipArmTimer > 0f && _lowerWhipArmSign != 0);
        public bool IsSlamWindowActive => _slamBounceWindow > 0f;
        public float WhipCooldownRemaining => _whipCooldown;
        public float StopSettleBlend => _stopSettleBlend;
        public float LastLateralPull { get; private set; }
        public float LastLowerLateralOffset { get; private set; }
        public float LastLowerLateralVel { get; private set; }

        public Vector3 SecondaryUpperOffset => SecondaryUpper.Offset;
        public Vector3 SecondaryUpperVel => SecondaryUpper.Vel;
        public Vector3 SecondaryLowerOffset => SecondaryLower.Offset;
        public Vector3 SecondaryLowerVel => SecondaryLower.Vel;
        public float UpperMassNormalized => _upperMassNorm;
        public float LowerMassNormalized => _lowerMassNorm;

        /// <summary>
        /// Normalized 0..1 combined spring load for rim lighting, VFX, and HUD feedback.
        /// </summary>
        public float SpringLoad =>
            Mathf.Clamp01(0.5f * (UpperBody.Offset.magnitude + LowerBody.Offset.magnitude));

        /// <summary>
        /// Combined vertical spring offset for volume-preserving squash-and-stretch.
        /// </summary>
        public float CombinedVerticalOffset =>
            0.5f * (UpperBody.Offset.y + LowerBody.Offset.y);

        public void Reset(Vector3 currentVelocity, bool grounded, in DualMassSettings settings)
        {
            UpperBody = new SpringMassBody
            {
                M = Mathf.Max(0.05f, MassScale * settings.UpperTorsoMass),
                Offset = Vector3.zero,
                Vel = Vector3.zero
            };
            LowerBody = new SpringMassBody
            {
                M = Mathf.Max(0.05f, MassScale * settings.GlutealMass),
                Offset = Vector3.zero,
                Vel = Vector3.zero
            };
            SecondaryUpper = new SpringMassBody
            {
                M = Mathf.Max(0.05f, MassScale * settings.UpperTorsoMass),
                Offset = Vector3.zero,
                Vel = Vector3.zero
            };
            SecondaryLower = new SpringMassBody
            {
                M = Mathf.Max(0.05f, MassScale * settings.GlutealMass),
                Offset = Vector3.zero,
                Vel = Vector3.zero
            };
            _upperMassNorm = Mathf.Clamp01((settings.UpperTorsoMass - 0.5f) / 1.5f);
            _lowerMassNorm = Mathf.Clamp01((settings.GlutealMass - 0.5f) / 1.5f);
            _prevVelocity = currentVelocity;
            _borrowed = Vector3.zero;
            _wasGrounded = grounded;
            _stopSettleBlend = 0f;
            _whipArmTimer = 0f;
            _whipArmSign = 0;
            _lowerWhipArmTimer = 0f;
            _lowerWhipArmSign = 0;
            _prevStrafeSign = 0;
            _whipCooldown = 0f;
            _slamBounceWindow = 0f;
            LastLateralPull = 0f;
            LastLowerLateralOffset = 0f;
            LastLowerLateralVel = 0f;
        }

        public DualMassEvents Step(
            ref PlayerPhysicsState state,
            in MovementInput input,
            in MovementEvents moveEvents,
            in DualMassSettings settings,
            float dt)
        {
            DualMassEvents dmEvents = default;

            UpperBody.M = Mathf.Max(0.05f, MassScale * settings.UpperTorsoMass);
            LowerBody.M = Mathf.Max(0.05f, MassScale * settings.GlutealMass);
            SecondaryUpper.M = UpperBody.M;
            SecondaryLower.M = LowerBody.M;
            _upperMassNorm = Mathf.Clamp01((settings.UpperTorsoMass - 0.5f) / 1.5f);
            _lowerMassNorm = Mathf.Clamp01((settings.GlutealMass - 0.5f) / 1.5f);

            // Update technique timers
            _whipCooldown = Mathf.Max(0f, _whipCooldown - dt);
            _whipArmTimer = Mathf.Max(0f, _whipArmTimer - dt);
            if (_whipArmTimer <= 0f) _whipArmSign = 0;
            _lowerWhipArmTimer = Mathf.Max(0f, _lowerWhipArmTimer - dt);
            if (_lowerWhipArmTimer <= 0f) _lowerWhipArmSign = 0;

            _slamBounceWindow = Mathf.Max(0f, _slamBounceWindow - dt);

            // Touchdown: zero borrowed.y and arm Slam-Bounce if impact >= 11 m/s
            if (!_wasGrounded && state.Grounded)
            {
                _borrowed.y = 0f;
            }
            if (moveEvents.Landed && moveEvents.ImpactSpeed >= SlamImpactMinSpeed)
            {
                _slamBounceWindow = SlamWindowDuration;
            }

            float slamHeightMod = settings.SlamBounceHeightMultiplier > 0f ? settings.SlamBounceHeightMultiplier : 1f;
            float slamHorizMod = settings.SlamBounceHorizMultiplier > 0f ? settings.SlamBounceHorizMultiplier : 1f;
            float whipBurstMod = settings.InertiaWhipBurstMultiplier > 0f ? settings.InertiaWhipBurstMultiplier : 1f;
            float whipCeiling = settings.InertiaWhipSpeedCeiling > 0f
                ? Mathf.Min(settings.InertiaWhipSpeedCeiling, KinetaPhysics.MaxHorizontalSpeedHardCap)
                : KinetaPhysics.MaxHorizontalSpeedHardCap;
            float landingRecoveryMod = settings.LandingRecoveryMultiplier > 0f ? settings.LandingRecoveryMultiplier : 1f;

            // Slam-Bounce: jumping within 160ms of high-speed landing (buffered counts)
            // Scales the bonus lift above base JumpForce so Slam-Bounce never undershoots a regular jump
            if (moveEvents.Jumped && _slamBounceWindow > 0f)
            {
                float s = Mathf.Clamp01((settings.GlutealMass - 0.5f) / 1.5f);
                state.Velocity.y = Mathf.Min(
                    KinetaPhysics.MaxVerticalLaunchSpeed,
                    KinetaPhysics.JumpForce * (1f + 0.6f * s * slamHeightMod));
                float horizMult = 1f + 0.2f * s * slamHorizMod;
                state.Velocity.x *= horizMult;
                state.Velocity.z *= horizMult;
                _slamBounceWindow = 0f;
                dmEvents.SlamBounceTriggered = true;
                dmEvents.SlamBounceStrength = Mathf.Clamp01(s * slamHeightMod);
            }

            // Speed/input-adaptive stop damping:
            // When stopping (no move input or grounded speed < ~1.6 m/s), ramp LowerBody damping smoothly
            // toward near-critical damping so hips settle cleanly within ~0.25-0.35s with zero lingering wobble,
            // while preserving full springy swing at run/sprint speeds.
            float preHorizSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);
            bool noMoveInput = Mathf.Abs(input.Forward) < 0.05f && Mathf.Abs(input.Right) < 0.05f;
            float lowSpeedWeight = 1f - Mathf.InverseLerp(0.35f, StopDampingSpeedThreshold + 0.4f, preHorizSpeed);
            float targetStopBlend = state.Grounded && !state.IsSliding
                ? Mathf.Clamp01(noMoveInput ? Mathf.Max(0.75f, lowSpeedWeight) : lowSpeedWeight * 0.7f)
                : 0f;
            float settleRate = targetStopBlend > _stopSettleBlend ? 16f : 24f;
            _stopSettleBlend = Mathf.Lerp(_stopSettleBlend, targetStopBlend, 1f - Mathf.Exp(-settleRate * dt));

            float upperStiffness = settings.Stiffness;
            float upperDamping = Mathf.Lerp(settings.DampingRatio, Mathf.Max(settings.DampingRatio, 0.92f), _stopSettleBlend * 0.80f);

            float lowerStiffness = settings.Stiffness * Mathf.Lerp(1f, 1.75f, _stopSettleBlend);
            float lowerDamping = Mathf.Lerp(settings.DampingRatio, Mathf.Max(settings.DampingRatio, StopCriticalDampingRatio), _stopSettleBlend);

            // Core commanded acceleration felt by attached masses (equivalence principle: cancel free-fall gravity).
            // Subtract ground-friction reaction to our own _borrowed momentum so DualMass NEVER self-excites
            // into a closed-loop lateral oscillation when holding A or D!
            Vector3 dv = state.Velocity - _prevVelocity;
            dv.y += moveEvents.GravityAppliedThisStep;
            if (state.Grounded && !state.IsSliding && _borrowed.sqrMagnitude > 1e-6f)
            {
                dv += _borrowed * (KinetaPhysics.GroundFriction * dt);
            }
            dv = Vector3.ClampMagnitude(dv, MaxDvClamp);

            Vector3 right = KinetaPhysics.RightFromYaw(state.Yaw);
            float gluteNorm = Mathf.Clamp01((settings.GlutealMass - 0.5f) / 1.5f);

            // Keep lower-body excitation strictly tied to commanded acceleration (zero feedback amplification)
            Vector3 lowerDv = dv;
            if (_stopSettleBlend > 0.5f && noMoveInput)
            {
                Vector3 latComponent = right * Vector3.Dot(lowerDv, right);
                lowerDv -= latComponent * (0.65f * _stopSettleBlend);
            }

            // When holding a steady strafe at constant speed on flat ground, add subtle extra lateral damping
            // so the single initial lag/follow-through settles smoothly instead of ringing side-to-side.
            int curStrafeSign = input.Right > 0.1f ? 1 : (input.Right < -0.1f ? -1 : 0);
            bool steadyLateralHold = state.Grounded && !state.IsSliding && curStrafeSign != 0 && curStrafeSign == _prevStrafeSign && Mathf.Abs(Vector3.Dot(dv, right)) < 0.08f;
            float effectiveLowerDamping = steadyLateralHold
                ? Mathf.Max(lowerDamping, 0.78f)
                : lowerDamping;

            Vector3 upperPush = Vector3.zero;
            Vector3 lowerPush = Vector3.zero;
            float subDt = dt * 0.25f;

            StepBody(ref UpperBody, dv, upperStiffness, upperDamping, subDt, ref upperPush);
            StepBody(ref LowerBody, lowerDv, lowerStiffness, effectiveLowerDamping, subDt, ref lowerPush);

            // Extra gentle horizontal bleed at near-zero stop so hips settle cleanly within ~0.25-0.35s
            if (_stopSettleBlend > 0.35f && state.Grounded)
            {
                float settleScale = Mathf.Clamp(landingRecoveryMod, 0.85f, 1.4f);
                float bleed = Mathf.Exp(-10.5f * settleScale * _stopSettleBlend * dt);
                LowerBody.Offset.x *= bleed;
                LowerBody.Offset.z *= bleed;
                LowerBody.Vel.x *= bleed;
                LowerBody.Vel.z *= bleed;
            }

            LastLowerLateralOffset = Vector3.Dot(LowerBody.Offset, right);
            LastLowerLateralVel = Vector3.Dot(LowerBody.Vel, right);
            LastLateralPull = 0f;

            if (settings.FeedbackStrength > 0f)
            {
                // Subtle, controllable lateral momentum weight on turns/carves:
                // scale lateral feedback cleanly below unity (0.28x on ground, 0.45x in air) so it NEVER
                // fights, reverses, or oscillates a steady A/D hold.
                Vector3 rawPush = upperPush + lowerPush;
                float latPush = Vector3.Dot(rawPush, right);
                Vector3 latPushVec = right * latPush;
                Vector3 otherPush = rawPush - latPushVec;

                float latCoupling = state.Grounded && !state.IsSliding ? 0.28f : 0.45f;
                Vector3 push = otherPush + latPushVec * latCoupling;

                push.x *= settings.FeedbackStrength;
                push.z *= settings.FeedbackStrength;
                push.y = state.Grounded ? 0f : push.y * 0.15f;

                if (state.IsWallRunning && state.WallNormal.sqrMagnitude > 0.0001f)
                {
                    Vector3 wn = state.WallNormal.normalized;
                    push -= wn * Vector3.Dot(push, wn);
                }

                LastLateralPull = dt > 1e-6f ? Vector3.Dot(push, right) / dt : 0f;

                state.Velocity += push;
                _borrowed += push;

                Vector3 returned = _borrowed * (dt / BorrowedReturnTau);
                state.Velocity -= returned;
                _borrowed -= returned;
            }
            else
            {
                _borrowed = Vector3.zero;
            }

            // Inertia Whip:
            // 1) Upper-body airborne whip (signature for top-heavy profiles like Kora)
            // 2) Bottom-mass overshoot whip ONLY on intentional strafe reversal (never during a steady A/D hold)
            float horizSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);

            if (state.Grounded)
            {
                _whipArmTimer = 0f;
                _whipArmSign = 0;
            }
            else if (_whipCooldown <= 0f)
            {
                float upperLat = Vector3.Dot(UpperBody.Offset, right);
                float upperLatVel = Vector3.Dot(UpperBody.Vel, right);

                if (Mathf.Abs(upperLat) > WhipArmThreshold)
                {
                    _whipArmSign = upperLat > 0f ? 1 : -1;
                    _whipArmTimer = WhipWindow;
                }

                if (_whipArmTimer > 0f && _whipArmSign != 0)
                {
                    float swingBackDir = -_whipArmSign;
                    bool swingingBack = upperLatVel * swingBackDir > 0.15f;
                    bool matchingStrafe = input.Right * swingBackDir > 0.1f;

                    if (swingingBack && matchingStrafe)
                    {
                        float whipMult = 1f + 0.05f * settings.UpperTorsoMass * whipBurstMod;
                        ApplyInertiaWhipBoost(ref state.Velocity, whipMult, whipBurstMod, whipCeiling);
                        _whipCooldown = WhipCooldownDuration;
                        _whipArmTimer = 0f;
                        _whipArmSign = 0;
                        _lowerWhipArmTimer = 0f;
                        _lowerWhipArmSign = 0;
                        dmEvents.InertiaWhipTriggered = true;
                    }
                }
            }

            // Bottom-mass overshoot Inertia Whip: only arms during high-speed carves and ONLY fires when
            // actively reversing strafe direction into the overshoot (never during a steady A/D hold!).
            if (!dmEvents.InertiaWhipTriggered && _whipCooldown <= 0f && settings.GlutealMass >= 1.2f)
            {
                bool fastEnough = !state.Grounded || horizSpeed >= 8.5f;
                if (fastEnough && Mathf.Abs(LastLowerLateralOffset) > LowerWhipArmThreshold && curStrafeSign != 0 && curStrafeSign != _prevStrafeSign)
                {
                    _lowerWhipArmSign = LastLowerLateralOffset > 0f ? 1 : -1;
                    _lowerWhipArmTimer = WhipWindow;
                }

                if (_lowerWhipArmTimer > 0f && _lowerWhipArmSign != 0 && fastEnough)
                {
                    float swingBackDir = -_lowerWhipArmSign;
                    bool swingingBack = LastLowerLateralVel * swingBackDir > 0.25f;
                    bool matchingStrafe = input.Right * swingBackDir > 0.1f;

                    if (swingingBack && matchingStrafe)
                    {
                        float whipMult = 1f + 0.045f * settings.GlutealMass * whipBurstMod;
                        ApplyInertiaWhipBoost(ref state.Velocity, whipMult, whipBurstMod, whipCeiling);
                        _whipCooldown = WhipCooldownDuration;
                        _lowerWhipArmTimer = 0f;
                        _lowerWhipArmSign = 0;
                        dmEvents.InertiaWhipTriggered = true;
                    }
                }
            }

            _prevStrafeSign = curStrafeSign;

            // Enforce deterministic anti-cheese horizontal/vertical velocity caps after all DualMass impulses
            KinetaPhysics.ApplyVelocityCaps(ref state.Velocity, dt);

            // --- 120 Hz PROFILE-SCALED ZZZ SECONDARY MOTION OSCILLATORS (Pure visual/SpringBone driver, 0 velocity feedback) ---
            StepSecondaryOscillators(in state, in moveEvents, in dmEvents, dv, right, subDt, dt);

            float curSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);
            if (curSpeed > state.PeakSpeed)
            {
                state.PeakSpeed = curSpeed;
            }

            _prevVelocity = state.Velocity;
            _wasGrounded = state.Grounded;
            return dmEvents;
        }

        private static void ApplyInertiaWhipBoost(ref Vector3 vel, float whipMult, float whipBurstMod, float whipCeiling)
        {
            float preSpd = KinetaPhysics.HorizontalSpeed(vel);
            if (preSpd <= 0.05f) return;

            float targetSpd = preSpd * whipMult;
            // Top-heavy drift sprinters (whipBurstMod > 1.2) get an extra flat surge floor while staying within global cap
            if (whipBurstMod > 1.2f)
                targetSpd = Mathf.Max(targetSpd, preSpd + (whipBurstMod - 1.0f) * 3.2f);

            float clampedTarget = Mathf.Min(targetSpd, Mathf.Max(preSpd, whipCeiling));
            clampedTarget = Mathf.Min(clampedTarget, KinetaPhysics.MaxHorizontalSpeedHardCap);
            float scale = clampedTarget / preSpd;
            vel.x *= scale;
            vel.z *= scale;
        }

        private void StepSecondaryOscillators(
            in PlayerPhysicsState state,
            in MovementEvents moveEvents,
            in DualMassEvents dmEvents,
            Vector3 dv,
            Vector3 right,
            float subDt,
            float dt)
        {
            Vector3 forward = KinetaPhysics.ForwardFromYaw(state.Yaw);
            float uGain = Mathf.Lerp(0.24f, 1.48f, _upperMassNorm);
            float lGain = Mathf.Lerp(0.22f, 1.50f, _lowerMassNorm);

            // Event-driven velocity impulses (jump takeoff, landings, Slam-Bounce, sprint start/stop, Inertia Whip)
            Vector3 upperImp = Vector3.zero;
            Vector3 lowerImp = Vector3.zero;

            if (moveEvents.Jumped)
            {
                float mult = dmEvents.SlamBounceTriggered ? (1.45f + 0.55f * dmEvents.SlamBounceStrength) : 1.0f;
                upperImp += Vector3.down * (3.6f * uGain * mult);
                lowerImp += Vector3.down * (3.2f * lGain * mult);
            }

            if (moveEvents.Landed)
            {
                float impactNorm = Mathf.Clamp(moveEvents.ImpactSpeed / 12f, 0.35f, 1.85f);
                float slamBoost = moveEvents.ImpactSpeed >= SlamImpactMinSpeed ? 1.35f : 1.0f;
                upperImp += Vector3.down * (4.8f * impactNorm * slamBoost * uGain);
                lowerImp += Vector3.down * (5.4f * impactNorm * slamBoost * lGain);
            }

            if (moveEvents.SprintStarted)
            {
                upperImp += (-forward * 2.4f + Vector3.up * 0.85f) * uGain;
                lowerImp += (-forward * 2.2f + Vector3.up * 0.60f) * lGain;
            }

            if (moveEvents.SprintStopped)
            {
                upperImp += (forward * 2.2f + Vector3.down * 0.70f) * uGain;
                lowerImp += (forward * 1.9f + Vector3.down * 0.55f) * lGain;
            }

            if (dmEvents.InertiaWhipTriggered)
            {
                float latSign = Vector3.Dot(state.Velocity, right) >= 0f ? 1f : -1f;
                upperImp += (-right * latSign * 4.2f + Vector3.up * 1.3f) * uGain;
                lowerImp += (-right * latSign * 3.8f + Vector3.up * 1.0f) * lGain;
            }

            SecondaryUpper.Vel += upperImp;
            SecondaryLower.Vel += lowerImp;

            // Profile-scaled natural frequency & damping:
            // Heavy mass -> softer spring, livelier elastic rebound; Minimal mass (Lumi) -> high stiffness, tight crisp settle
            float baseSecUpperStiff = Mathf.Lerp(148f, 54f, _upperMassNorm);
            float baseSecUpperDamp = Mathf.Lerp(0.76f, 0.26f, _upperMassNorm);
            float baseSecLowerStiff = Mathf.Lerp(152f, 56f, _lowerMassNorm);
            float baseSecLowerDamp = Mathf.Lerp(0.78f, 0.28f, _lowerMassNorm);

            // Tight stop-adaptive damping so all secondary motion settles cleanly at idle with zero infinite jitter
            float secUpperStiff = baseSecUpperStiff * Mathf.Lerp(1f, 1.55f, _stopSettleBlend);
            float secUpperDamp = Mathf.Lerp(baseSecUpperDamp, Mathf.Max(baseSecUpperDamp, 0.94f), _stopSettleBlend);
            float secLowerStiff = baseSecLowerStiff * Mathf.Lerp(1f, 1.65f, _stopSettleBlend);
            float secLowerDamp = Mathf.Lerp(baseSecLowerDamp, Mathf.Max(baseSecLowerDamp, 0.95f), _stopSettleBlend);

            Vector3 secUpperDv = dv * Mathf.Lerp(0.45f, 1.25f, _upperMassNorm);
            Vector3 secLowerDv = dv * Mathf.Lerp(0.40f, 1.25f, _lowerMassNorm);
            if (_stopSettleBlend > 0.55f && state.Grounded)
            {
                secUpperDv *= (1f - 0.55f * _stopSettleBlend);
                secLowerDv *= (1f - 0.65f * _stopSettleBlend);
            }

            Vector3 unusedPush = Vector3.zero;
            StepBody(ref SecondaryUpper, secUpperDv, secUpperStiff, secUpperDamp, subDt, ref unusedPush);
            StepBody(ref SecondaryLower, secLowerDv, secLowerStiff, secLowerDamp, subDt, ref unusedPush);

            // Smooth micro-bleed at idle stop so tiny sub-millimeter oscillations vanish cleanly
            if (_stopSettleBlend > 0.35f && state.Grounded)
            {
                float bleed = Mathf.Exp(-9.5f * _stopSettleBlend * dt);
                SecondaryUpper.Offset *= bleed;
                SecondaryUpper.Vel *= bleed;
                SecondaryLower.Offset *= bleed;
                SecondaryLower.Vel *= bleed;
                if (SecondaryUpper.Offset.sqrMagnitude < 1e-6f && SecondaryUpper.Vel.sqrMagnitude < 1e-4f)
                {
                    SecondaryUpper.Offset = Vector3.zero;
                    SecondaryUpper.Vel = Vector3.zero;
                }
                if (SecondaryLower.Offset.sqrMagnitude < 1e-6f && SecondaryLower.Vel.sqrMagnitude < 1e-4f)
                {
                    SecondaryLower.Offset = Vector3.zero;
                    SecondaryLower.Vel = Vector3.zero;
                }
            }
        }

        private static void StepBody(
            ref SpringMassBody body,
            Vector3 dv,
            float stiffness,
            float dampingRatio,
            float subDt,
            ref Vector3 push)
        {
            body.Vel -= dv;
            float c = 2f * dampingRatio * Mathf.Sqrt(stiffness * body.M);

            for (int i = 0; i < 4; i++)
            {
                Vector3 springTerm = stiffness * body.Offset + c * body.Vel;
                Vector3 force = -springTerm;
                body.Vel += (force / body.M) * subDt;
                body.Offset = Vector3.ClampMagnitude(body.Offset + body.Vel * subDt, 1f);
                push += (stiffness * body.Offset + c * body.Vel) * subDt;
            }
        }
    }
}
