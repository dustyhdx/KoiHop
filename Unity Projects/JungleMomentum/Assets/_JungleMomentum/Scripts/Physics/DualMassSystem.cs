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

        public static DualMassSettings UnmodifiedZeroFeedback => new DualMassSettings
        {
            UpperTorsoMass = 1f,
            GlutealMass = 1f,
            Stiffness = 90f,
            DampingRatio = 0.5f,
            FeedbackStrength = 0f
        };
    }

    public struct DualMassEvents
    {
        public bool DashCancelTriggered;
        public bool InertiaWhipTriggered;
        public bool SlamBounceTriggered;
        public float SlamBounceStrength;
    }

    /// <summary>
    /// 4-substep dual point-mass spring-damper force feedback system with
    /// Dash-Cancel, Inertia Whip, and Slam-Bounce techniques.
    /// </summary>
    [Serializable]
    public class DualMassSystem
    {
        public const float MassScale = 0.3f;
        public const float MaxDvClamp = 10f;
        public const float BorrowedReturnTau = 0.3f;

        public const float DashCancelWindow = 0.20f;
        public const float DashCancelDuration = 0.15f;
        public const float DashCancelStiffnessMult = 3.0f;
        public const float DashCancelDampingRatio = 1.0f;

        public const float WhipArmThreshold = 0.25f;
        public const float WhipWindow = 0.25f;
        public const float WhipCooldownDuration = 0.80f;

        public const float SlamImpactMinSpeed = 11.0f;
        public const float SlamWindowDuration = 0.16f;

        public SpringMassBody UpperBody;
        public SpringMassBody LowerBody;

        private Vector3 _prevVelocity;
        private Vector3 _borrowed;
        private bool _wasGrounded;

        private float _timeSinceDash = 999f;
        private float _dashCancelTimer;

        private float _whipArmTimer;
        private int _whipArmSign;
        private float _whipCooldown;

        private float _slamBounceWindow;

        public Vector3 BorrowedMomentum => _borrowed;
        public bool IsDashCancelActive => _dashCancelTimer > 0f;
        public bool IsWhipArmed => _whipArmTimer > 0f && _whipArmSign != 0;
        public bool IsSlamWindowActive => _slamBounceWindow > 0f;
        public float DashCancelRemaining => _dashCancelTimer;
        public float WhipCooldownRemaining => _whipCooldown;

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
            _prevVelocity = currentVelocity;
            _borrowed = Vector3.zero;
            _wasGrounded = grounded;
            _timeSinceDash = 999f;
            _dashCancelTimer = 0f;
            _whipArmTimer = 0f;
            _whipArmSign = 0;
            _whipCooldown = 0f;
            _slamBounceWindow = 0f;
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

            // Update technique timers
            if (moveEvents.Dashed)
                _timeSinceDash = 0f;
            else
                _timeSinceDash = Mathf.Min(999f, _timeSinceDash + dt);

            _dashCancelTimer = Mathf.Max(0f, _dashCancelTimer - dt);
            _whipCooldown = Mathf.Max(0f, _whipCooldown - dt);
            _whipArmTimer = Mathf.Max(0f, _whipArmTimer - dt);
            if (_whipArmTimer <= 0f) _whipArmSign = 0;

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

            // Dash-Cancel: Jump, wall-kick, or slide within 200ms of dash -> 3x stiffness & damping 1.0 for 150ms
            if ((moveEvents.Jumped || moveEvents.WallJumped || moveEvents.SlideStarted) &&
                _timeSinceDash <= DashCancelWindow)
            {
                _dashCancelTimer = DashCancelDuration;
                _timeSinceDash = 999f;
                dmEvents.DashCancelTriggered = true;
            }

            // Slam-Bounce: jumping within 160ms of high-speed landing (buffered counts)
            if (moveEvents.Jumped && _slamBounceWindow > 0f)
            {
                float s = Mathf.Clamp01((settings.GlutealMass - 0.5f) / 1.5f);
                state.Velocity.y = KinetaPhysics.JumpForce * (1f + 0.6f * s);
                float horizMult = 1f + 0.2f * s;
                state.Velocity.x *= horizMult;
                state.Velocity.z *= horizMult;
                _slamBounceWindow = 0f;
                dmEvents.SlamBounceTriggered = true;
                dmEvents.SlamBounceStrength = s;
            }

            // Effective spring parameters
            float stiffness = _dashCancelTimer > 0f
                ? settings.Stiffness * DashCancelStiffnessMult
                : settings.Stiffness;
            float dampingRatio = _dashCancelTimer > 0f
                ? DashCancelDampingRatio
                : settings.DampingRatio;

            // Core acceleration felt by attached masses (equivalence principle: cancel free-fall gravity)
            Vector3 dv = state.Velocity - _prevVelocity;
            dv.y += moveEvents.GravityAppliedThisStep;
            dv = Vector3.ClampMagnitude(dv, MaxDvClamp);

            Vector3 push = Vector3.zero;
            float subDt = dt * 0.25f;

            StepBody(ref UpperBody, dv, stiffness, dampingRatio, subDt, ref push);
            StepBody(ref LowerBody, dv, stiffness, dampingRatio, subDt, ref push);

            if (settings.FeedbackStrength > 0f)
            {
                push.x *= settings.FeedbackStrength;
                push.z *= settings.FeedbackStrength;
                push.y = state.Grounded ? 0f : push.y * 0.15f;

                if (state.IsWallRunning && state.WallNormal.sqrMagnitude > 0.0001f)
                {
                    Vector3 wn = state.WallNormal.normalized;
                    push -= wn * Vector3.Dot(push, wn);
                }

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

            // Inertia Whip: arms when upper spring lateral offset (relative to camera yaw) > 0.25 in air;
            // fires within 250ms when swinging back with matching strafe input.
            if (state.Grounded)
            {
                _whipArmTimer = 0f;
                _whipArmSign = 0;
            }
            else if (_whipCooldown <= 0f)
            {
                Vector3 right = KinetaPhysics.RightFromYaw(state.Yaw);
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
                        float whipMult = 1f + 0.05f * settings.UpperTorsoMass;
                        state.Velocity.x *= whipMult;
                        state.Velocity.z *= whipMult;
                        _whipCooldown = WhipCooldownDuration;
                        _whipArmTimer = 0f;
                        _whipArmSign = 0;
                        dmEvents.InertiaWhipTriggered = true;
                    }
                }
            }

            float curSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);
            if (curSpeed > state.PeakSpeed)
            {
                state.PeakSpeed = curSpeed;
            }

            _prevVelocity = state.Velocity;
            _wasGrounded = state.Grounded;
            return dmEvents;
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
