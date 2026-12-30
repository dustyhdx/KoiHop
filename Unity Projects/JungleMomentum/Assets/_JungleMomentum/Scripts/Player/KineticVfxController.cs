using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Lightweight URP kinetic VFX & ZZZ game-feel controller driven purely by JunglePlayerController
    /// state transitions (100% silent — zero AudioSources, FMOD-ready).
    /// Drives:
    /// - Sprint / high-speed wind streaks (> 10 m/s)
    /// - Seated Ground Slide dust & spark trails
    /// - Slam-Bounce ground impact dust/spark burst + subtle 2-frame hit-stop & chromatic pulse
    /// - Speed Pole & Inertia Whip accent kinetic burst + chromatic pulse
    /// - Dynamic URP Global Volume speed-responsive vignette & chromatic aberration pulses
    /// </summary>
    public class KineticVfxController : MonoBehaviour
    {
        [SerializeField] private JunglePlayerController player;
        [SerializeField] private Volume globalVolume;

        private ParticleSystem _speedStreaks;
        private ParticleSystem _slideDust;
        private ParticleSystem _impactBurst;
        private ParticleSystem _accentBurst;

        private Vignette _vignette;
        private ChromaticAberration _chromatic;

        private float _chromaticPulse;
        private float _hitStopTimer;
        private Color _accentColor = new Color(1f, 0.82f, 0f, 1f);
        private Material _particleMat;

        private void Awake()
        {
            if (player == null)
                player = GetComponent<JunglePlayerController>();

            BuildParticleSystems();
            BindVolumeOverrides();
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.PhysicsStepped += OnPhysicsStepped;
                player.ProfileChanged += OnProfileChanged;
                if (player.ActiveProfile != null)
                    _accentColor = player.ActiveProfile.accentColor;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.PhysicsStepped -= OnPhysicsStepped;
                player.ProfileChanged -= OnProfileChanged;
            }
            if (_hitStopTimer > 0f)
            {
                _hitStopTimer = 0f;
                Time.timeScale = 1f;
            }
        }

        private void OnDestroy()
        {
            if (_particleMat != null)
                Destroy(_particleMat);
        }

        private void BindVolumeOverrides()
        {
            if (globalVolume == null)
            {
                Volume[] vols = FindObjectsByType<Volume>(FindObjectsSortMode.None);
                for (int i = 0; i < vols.Length; i++)
                {
                    if (vols[i] != null && vols[i].isGlobal)
                    {
                        globalVolume = vols[i];
                        break;
                    }
                }
            }

            if (globalVolume != null && globalVolume.sharedProfile != null)
            {
                VolumeProfile runtimeProf = globalVolume.profile;
                if (runtimeProf != null)
                {
                    runtimeProf.TryGet(out _vignette);
                    runtimeProf.TryGet(out _chromatic);
                }
            }
        }

        private void OnProfileChanged(CharacterPhysicsProfile prof)
        {
            if (prof != null)
                _accentColor = prof.accentColor;
        }

        private void Update()
        {
            if (_hitStopTimer > 0f)
            {
                _hitStopTimer -= Time.unscaledDeltaTime;
                if (_hitStopTimer <= 0f)
                {
                    _hitStopTimer = 0f;
                    // Only restore timeScale if Date Scene slow-mo isn't active
                    if (Time.timeScale < 0.08f)
                        Time.timeScale = 1f;
                }
            }

            if (player == null) return;

            float dt = Time.unscaledDeltaTime;
            float speed = player.HorizontalSpeed;
            float speedNorm = Mathf.InverseLerp(10.0f, 26.0f, speed);

            // 1. Dynamic speed vignette + chromatic aberration pulse decay
            _chromaticPulse = Mathf.MoveTowards(_chromaticPulse, 0f, dt * 2.8f);
            if (_vignette != null)
            {
                _vignette.intensity.value = Mathf.Lerp(0.16f, 0.34f, speedNorm);
            }
            if (_chromatic != null)
            {
                _chromatic.intensity.value = Mathf.Clamp01(speedNorm * 0.14f + _chromaticPulse * 0.55f);
            }

            // 2. High-speed wind streaks emission rate
            if (_speedStreaks != null)
            {
                var em = _speedStreaks.emission;
                em.rateOverTime = speed > 9.5f ? Mathf.Lerp(8f, 48f, speedNorm) : 0f;
                var main = _speedStreaks.main;
                main.startColor = Color.Lerp(new Color(0.95f, 0.98f, 1f, 0.45f), new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.65f), speedNorm * 0.65f);
            }

            // 3. Seated Slide dust & spark trail
            if (_slideDust != null)
            {
                var em = _slideDust.emission;
                bool sliding = player.State.IsSliding && player.State.Grounded && speed > 3.5f;
                em.rateOverTime = sliding ? Mathf.Lerp(18f, 45f, Mathf.Clamp01(speed / 22f)) : 0f;
            }
        }

        private void OnPhysicsStepped(PlayerPhysicsState state, MovementEvents moveEv, DualMassEvents dmEv, float dt)
        {
            if (dmEv.SlamBounceTriggered)
            {
                EmitBurst(_impactBurst, state.Position + Vector3.up * 0.08f, _accentColor, 26);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.85f);
                // Crisp 1-2 frame impact hit-stop (only when running at full timeScale)
                if (Time.timeScale > 0.95f)
                {
                    Time.timeScale = 0.04f;
                    _hitStopTimer = 0.024f;
                }
            }
            else if (moveEv.Landed && moveEv.ImpactSpeed >= DualMassSystem.SlamImpactMinSpeed)
            {
                EmitBurst(_impactBurst, state.Position + Vector3.up * 0.06f, new Color(1f, 0.95f, 0.82f, 0.9f), 16);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.35f);
            }

            if (dmEv.InertiaWhipTriggered)
            {
                EmitBurst(_accentBurst, state.Position + Vector3.up * 1.0f, _accentColor, 22);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.72f);
            }

            if (moveEv.PoleSlingshot || moveEv.LaunchPadTriggered)
            {
                EmitBurst(_accentBurst, state.Position + Vector3.up * 0.95f, _accentColor, 24);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.65f);
            }
        }

        private void EmitBurst(ParticleSystem ps, Vector3 worldPos, Color col, int count)
        {
            if (ps == null) return;
            ps.transform.position = worldPos;
            var main = ps.main;
            main.startColor = col;
            ps.Emit(count);
        }

        private void BuildParticleSystems()
        {
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpPart == null) urpPart = Shader.Find("Universal Render Pipeline/Unlit");
            _particleMat = new Material(urpPart);
            if (_particleMat.HasProperty("_Surface")) _particleMat.SetFloat("_Surface", 1f);
            if (_particleMat.HasProperty("_Blend")) _particleMat.SetFloat("_Blend", 2f); // Additive
            if (_particleMat.HasProperty("_BaseColor")) _particleMat.SetColor("_BaseColor", Color.white);
            _particleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            // 1. High-speed sprint wind streaks
            _speedStreaks = CreatePs("VFX_SpeedStreaks", new Vector3(0f, 1.05f, 0f));
            var sm = _speedStreaks.main;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = 0.28f;
            sm.startSpeed = 1.2f;
            sm.startSize = 0.08f;
            sm.maxParticles = 120;
            var sShape = _speedStreaks.shape;
            sShape.shapeType = ParticleSystemShapeType.Sphere;
            sShape.radius = 0.85f;
            var sRend = _speedStreaks.GetComponent<ParticleSystemRenderer>();
            sRend.renderMode = ParticleSystemRenderMode.Stretch;
            sRend.lengthScale = 6.5f;
            sRend.velocityScale = 0.14f;
            sRend.sharedMaterial = _particleMat;

            // 2. Seated slide dust & spark trail
            _slideDust = CreatePs("VFX_SlideDust", new Vector3(0f, 0.12f, -0.15f));
            var dm = _slideDust.main;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            dm.startLifetime = 0.35f;
            dm.startSpeed = 2.6f;
            dm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            dm.startColor = new Color(0.95f, 0.92f, 0.80f, 0.65f);
            dm.gravityModifier = -0.15f;
            dm.maxParticles = 100;
            var dShape = _slideDust.shape;
            dShape.shapeType = ParticleSystemShapeType.Cone;
            dShape.angle = 32f;
            dShape.radius = 0.22f;
            var dRend = _slideDust.GetComponent<ParticleSystemRenderer>();
            dRend.sharedMaterial = _particleMat;

            // 3. Slam-Bounce radial ground burst
            _impactBurst = CreatePs("VFX_SlamImpactBurst", Vector3.zero);
            var im = _impactBurst.main;
            im.simulationSpace = ParticleSystemSimulationSpace.World;
            im.playOnAwake = false;
            im.loop = false;
            im.startLifetime = 0.42f;
            im.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 9.0f);
            im.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
            im.gravityModifier = 0.45f;
            var iEm = _impactBurst.emission;
            iEm.rateOverTime = 0f;
            var iShape = _impactBurst.shape;
            iShape.shapeType = ParticleSystemShapeType.Circle;
            iShape.radius = 0.35f;
            iShape.rotation = new Vector3(90f, 0f, 0f);
            var iRend = _impactBurst.GetComponent<ParticleSystemRenderer>();
            iRend.sharedMaterial = _particleMat;

            // 4. Speed Pole / Inertia Whip kinetic burst
            _accentBurst = CreatePs("VFX_AccentKineticBurst", Vector3.zero);
            var am = _accentBurst.main;
            am.simulationSpace = ParticleSystemSimulationSpace.World;
            am.playOnAwake = false;
            am.loop = false;
            am.startLifetime = 0.36f;
            am.startSpeed = new ParticleSystem.MinMaxCurve(5.0f, 11.0f);
            am.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            var aEm = _accentBurst.emission;
            aEm.rateOverTime = 0f;
            var aShape = _accentBurst.shape;
            aShape.shapeType = ParticleSystemShapeType.Sphere;
            aShape.radius = 0.35f;
            var aRend = _accentBurst.GetComponent<ParticleSystemRenderer>();
            aRend.renderMode = ParticleSystemRenderMode.Stretch;
            aRend.lengthScale = 3.5f;
            aRend.sharedMaterial = _particleMat;
        }

        private ParticleSystem CreatePs(string goName, Vector3 localPos)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var colLifetime = ps.colorOverLifetime;
            colLifetime.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            colLifetime.color = grad;
            return ps;
        }
    }
}
