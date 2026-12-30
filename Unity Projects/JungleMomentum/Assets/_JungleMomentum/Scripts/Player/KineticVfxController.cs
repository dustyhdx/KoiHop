using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Refined URP kinetic VFX & tactile game-feel controller (100% silent — zero AudioSources, FMOD-ready).
    /// - High-speed Wind Overhaul (> 20 m/s): sparse, soft translucent tapered world-space wind wisps
    ///   drifting past the player's periphery (zero harsh geometric lines across the center of the camera),
    ///   paired with gentle peripheral speed-edge softness.
    /// - Slam-Bounce Overhaul (no flat circular decal): layered concentric air-pressure shimmer waves
    ///   using SlamAirWaveURP, faint low ground-skimming sunlit dust puffs, and tactile micro camera
    ///   vibration scaled proportionally to impact velocity and GluteMass.
    /// - Restrained soft slide dust and Inertia Whip / Speed Pole air-accent wisps.
    /// </summary>
    public class KineticVfxController : MonoBehaviour
    {
        private const float WindActivationSpeed = 20.0f;
        private const int WavePoolSize = 4;

        [SerializeField] private JunglePlayerController player;
        [SerializeField] private Volume globalVolume;
        [SerializeField] private Texture2D windWispTexture;
        [SerializeField] private Texture2D dustPuffTexture;
        [SerializeField] private Material airWaveBaseMaterial;

        private ParticleSystem _peripheralWindWisps;
        private ParticleSystem _slideDust;
        private ParticleSystem _slamGroundDust;
        private ParticleSystem _accentAirWisps;

        private struct ShimmerWaveInstance
        {
            public GameObject Root;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public float Delay;
            public float Elapsed;
            public float Duration;
            public float MaxRadius;
            public float Intensity;
            public float Seed;
            public Color Accent;
            public bool Active;
        }

        private readonly ShimmerWaveInstance[] _wavePool = new ShimmerWaveInstance[WavePoolSize];
        private int _waveCursor;

        private Vignette _vignette;
        private ChromaticAberration _chromatic;

        private float _chromaticPulse;
        private float _wispSpawnAccum;
        private Color _accentColor = new Color(0.95f, 0.80f, 0.32f, 1f);
        private RouteRunManager _runManager;
        private float _impactFlashTimer;
        private float _impactFlashDuration = 0.045f;
        private bool _impactFlashesEnabled = true;

        private Material _wispMat;
        private Material _dustMat;
        private Material _waveMat;
        private Texture2D _runtimeWispFallback;
        private Texture2D _runtimeDustFallback;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int WaveColorId = Shader.PropertyToID("_WaveColor");
        private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        private void Awake()
        {
            if (player == null)
                player = GetComponent<JunglePlayerController>();
            _runManager = FindAnyObjectByType<RouteRunManager>();
            _impactFlashesEnabled = SaveDataManager.GetImpactFlashesEnabled();
            ZzzWipeoutRenderState.Reset();

            BuildVfxMaterialsAndSystems();
            BuildAirWavePool();
            BindVolumeOverrides();
        }

        private void OnEnable()
        {
            SaveDataManager.SettingsChanged += OnSavedSettingsChanged;
            if (player != null)
            {
                player.PhysicsStepped += OnPhysicsStepped;
                player.ProfileChanged += OnProfileChanged;
                if (player.ActiveProfile != null)
                    _accentColor = player.ActiveProfile.accentColor;
            }
            if (_runManager != null)
                _runManager.OnStyleRankChanged += OnStyleRankChanged;
        }

        private void OnDisable()
        {
            SaveDataManager.SettingsChanged -= OnSavedSettingsChanged;
            if (player != null)
            {
                player.PhysicsStepped -= OnPhysicsStepped;
                player.ProfileChanged -= OnProfileChanged;
            }
            if (_runManager != null)
                _runManager.OnStyleRankChanged -= OnStyleRankChanged;
            ZzzWipeoutRenderState.ImpactFlashWeight = 0f;
        }

        private void OnSavedSettingsChanged()
        {
            _impactFlashesEnabled = SaveDataManager.GetImpactFlashesEnabled();
            if (!_impactFlashesEnabled)
            {
                _impactFlashTimer = 0f;
                ZzzWipeoutRenderState.ImpactFlashWeight = 0f;
            }
        }

        private void OnStyleRankChanged(StyleRank prev, StyleRank next, float meter)
        {
            // Trigger restrained 1-2 frame monochrome impact flash ONLY on SSS rank-up!
            if (next == StyleRank.SSS && prev < StyleRank.SSS)
                TriggerPeakImpactFlash(durationSec: 0.048f, invertContrast: true);
        }

        /// <summary>
        /// Triggers a restrained 1-2 frame high-contrast monochrome/radial-focus impact flash
        /// reserved strictly for peak moments: SSS rank-ups, max-velocity Speed Pole slingshots,
        /// and entering the DATE CLEAR! Wipeout freeze. Respects Smartphone Impact Flashes toggle.
        /// </summary>
        public void TriggerPeakImpactFlash(float durationSec = 0.042f, bool invertContrast = false)
        {
            if (!_impactFlashesEnabled) return;
            _impactFlashDuration = Mathf.Clamp(durationSec, 0.025f, 0.065f);
            _impactFlashTimer = _impactFlashDuration;
            ZzzWipeoutRenderState.AccentColor = _accentColor;
            ZzzWipeoutRenderState.ImpactInvert = invertContrast ? 1f : 0f;
            ZzzWipeoutRenderState.ImpactFlashWeight = 1f;
        }

        private void OnDestroy()
        {
            if (_wispMat != null) Destroy(_wispMat);
            if (_dustMat != null) Destroy(_dustMat);
            if (_waveMat != null) Destroy(_waveMat);
            if (_runtimeWispFallback != null) Destroy(_runtimeWispFallback);
            if (_runtimeDustFallback != null) Destroy(_runtimeDustFallback);
            for (int i = 0; i < WavePoolSize; i++)
            {
                if (_wavePool[i].Root != null)
                    Destroy(_wavePool[i].Root);
            }
        }

        private void BindVolumeOverrides()
        {
            if (globalVolume == null)
            {
                Volume[] vols = FindObjectsByType<Volume>();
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
                    if (_vignette != null)
                        _vignette.smoothness.value = 0.48f;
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
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;

            UpdateAirWaves(dt);

            if (_impactFlashTimer > 0f)
            {
                _impactFlashTimer = Mathf.Max(0f, _impactFlashTimer - udt);
                float u = _impactFlashDuration > 1e-4f ? Mathf.Clamp01(_impactFlashTimer / _impactFlashDuration) : 0f;
                ZzzWipeoutRenderState.ImpactFlashWeight = u;
                if (_impactFlashTimer <= 0f)
                    ZzzWipeoutRenderState.ImpactFlashWeight = 0f;
            }

            if (player == null) return;

            float speed = player.HorizontalSpeed;
            float highSpeedNorm = Mathf.InverseLerp(WindActivationSpeed, 30.0f, speed);

            // 1. Gentle peripheral speed-edge softness (soft vignette only at high speed, zero harsh tunnel)
            _chromaticPulse = Mathf.MoveTowards(_chromaticPulse, 0f, udt * 3.4f);
            if (_vignette != null)
            {
                _vignette.intensity.value = Mathf.Lerp(0.14f, 0.27f, highSpeedNorm);
            }
            if (_chromatic != null)
            {
                _chromatic.intensity.value = Mathf.Clamp01(highSpeedNorm * 0.06f + _chromaticPulse * 0.24f);
            }

            // 2. Sparse, soft translucent world-space peripheral wind wisps ONLY above ~20 m/s
            //    Spawned on an outer cylindrical shell around the player's motion vector so ZERO lines cross screen center!
            if (_peripheralWindWisps != null && speed > WindActivationSpeed && !player.IsPaused && !player.IsControlLocked)
            {
                float rate = Mathf.Lerp(4.5f, 15.0f, highSpeedNorm);
                _wispSpawnAccum += rate * dt;
                int toEmit = Mathf.FloorToInt(_wispSpawnAccum);
                if (toEmit > 0)
                {
                    _wispSpawnAccum -= toEmit;
                    EmitPeripheralWindWisps(Mathf.Min(toEmit, 4), speed, highSpeedNorm);
                }
            }
            else
            {
                _wispSpawnAccum = 0f;
            }

            // 3. Soft low sunlit ground slide dust
            if (_slideDust != null)
            {
                var em = _slideDust.emission;
                bool sliding = player.State.IsSliding && player.State.Grounded && speed > 4.0f;
                em.rateOverTime = sliding ? Mathf.Lerp(8f, 22f, Mathf.Clamp01(speed / 24f)) : 0f;
            }
        }

        private void OnPhysicsStepped(PlayerPhysicsState state, MovementEvents moveEv, DualMassEvents dmEv, float dt)
        {
            float gluteMass = player != null && player.ActiveProfile != null ? player.ActiveProfile.glutealMass : 1.0f;

            if (dmEv.SlamBounceTriggered)
            {
                float effSpeed = Mathf.Max(moveEv.ImpactSpeed, 15.5f);
                TriggerSlamImpactEffect(state.Position, effSpeed, gluteMass, isSlamBounce: true);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.45f);
            }
            else if (moveEv.Landed && moveEv.ImpactSpeed >= DualMassSystem.SlamImpactMinSpeed)
            {
                TriggerSlamImpactEffect(state.Position, moveEv.ImpactSpeed, gluteMass, isSlamBounce: false);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.25f);
            }

            if (dmEv.InertiaWhipTriggered)
            {
                EmitSoftAirBurst(state.Position + Vector3.up * 1.05f, _accentColor, 8, 5.5f);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.38f);
            }

            if (moveEv.PoleSlingshot || moveEv.LaunchPadTriggered)
            {
                EmitSoftAirBurst(state.Position + Vector3.up * 0.95f, _accentColor, 10, 6.2f);
                _chromaticPulse = Mathf.Max(_chromaticPulse, 0.32f);
                // Trigger restrained 1-2 frame monochrome impact flash ONLY on max-velocity Speed Pole slingshots!
                if (moveEv.PoleSlingshot && KinetaPhysics.HorizontalSpeed(state.Velocity) >= 19.5f)
                    TriggerPeakImpactFlash(durationSec: 0.040f, invertContrast: false);
            }
        }

        /// <summary>
        /// Public trigger for testing and gameplay: spawns layered concentric air-pressure shimmer waves
        /// + faint low ground-skimming sunlit dust puffs scaled by impact speed & GluteMass (no flat circle!).
        /// </summary>
        public void TriggerSlamImpactEffect(Vector3 groundPos, float impactSpeed, float gluteMass, bool isSlamBounce)
        {
            float speedScale = Mathf.Clamp01(Mathf.InverseLerp(9f, 24f, impactSpeed));
            float massScale = Mathf.Lerp(0.65f, 1.35f, Mathf.Clamp01((gluteMass - 0.5f) / 1.5f));
            float power = Mathf.Lerp(0.65f, 1.25f, speedScale) * massScale;

            // 1. Staggered subtle concentric air-pressure shimmer waves hugging the floor
            float baseRadius = Mathf.Clamp(2.2f * power * (isSlamBounce ? 1.15f : 0.88f), 1.6f, 4.6f);
            float baseIntensity = Mathf.Clamp((isSlamBounce ? 0.92f : 0.64f) * Mathf.Lerp(0.75f, 1.15f, massScale), 0.45f, 1.15f);

            SpawnAirWave(groundPos + Vector3.up * 0.05f, delay: 0.00f, duration: 0.46f, maxRadius: baseRadius, intensity: baseIntensity);
            SpawnAirWave(groundPos + Vector3.up * 0.11f, delay: 0.06f, duration: 0.54f, maxRadius: baseRadius * 1.18f, intensity: baseIntensity * 0.68f);
            if (isSlamBounce && massScale > 0.85f)
            {
                SpawnAirWave(groundPos + Vector3.up * 0.16f, delay: 0.12f, duration: 0.60f, maxRadius: baseRadius * 0.82f, intensity: baseIntensity * 0.48f);
            }

            // 2. Faint low ground-skimming sunlit dust puffs dispersing outward
            if (_slamGroundDust != null)
            {
                int puffCount = Mathf.RoundToInt(Mathf.Lerp(10f, 20f, speedScale) * Mathf.Lerp(0.75f, 1.2f, massScale));
                Color warmDust = Color.Lerp(new Color(0.92f, 0.88f, 0.78f, 0.36f), new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.28f), 0.16f);
                for (int i = 0; i < puffCount; i++)
                {
                    float ang = (i / (float)puffCount) * Mathf.PI * 2f + Random.Range(-0.24f, 0.24f);
                    Vector3 radialDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    float spd = Random.Range(2.2f, 4.8f) * Mathf.Lerp(0.8f, 1.25f, power * 0.65f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = groundPos + radialDir * Random.Range(0.22f, 0.55f) + Vector3.up * Random.Range(0.06f, 0.16f),
                        velocity = radialDir * spd + Vector3.up * Random.Range(0.18f, 0.58f),
                        startSize = Random.Range(0.45f, 0.92f) * Mathf.Lerp(0.85f, 1.18f, massScale),
                        startLifetime = Random.Range(0.48f, 0.78f),
                        startColor = warmDust,
                        rotation = Random.Range(0f, 360f)
                    };
                    _slamGroundDust.Emit(ep, 1);
                }
            }
        }

        private void EmitPeripheralWindWisps(int count, float speed, float highSpeedNorm)
        {
            Vector3 vel = player.State.Velocity;
            Vector3 moveDir = new Vector3(vel.x, vel.y * 0.25f, vel.z);
            if (moveDir.sqrMagnitude < 0.01f)
                moveDir = KinetaPhysics.ForwardFromYaw(player.State.Yaw);
            moveDir.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, moveDir);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(moveDir, right).normalized;

            Vector3 centerOrigin = player.transform.position + Vector3.up * 1.25f;

            for (int i = 0; i < count; i++)
            {
                // Pick angles biased to the left/right/upper periphery (keeping a wide clear central corridor)
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(2.35f, 4.45f);
                float ahead = Random.Range(3.2f, 8.8f);

                Vector3 lateral = right * (Mathf.Cos(ang) * radius) + up * (Mathf.Sin(ang) * radius * 0.68f + 0.35f);
                Vector3 spawnPos = centerOrigin + moveDir * ahead + lateral;

                // Soft sunlit translucent air tint (very restrained alpha so it feels organic, never loud)
                Color wispCol = Color.Lerp(
                    new Color(0.96f, 0.98f, 0.95f, Mathf.Lerp(0.14f, 0.30f, highSpeedNorm)),
                    new Color(_accentColor.r, _accentColor.g, _accentColor.b, Mathf.Lerp(0.12f, 0.24f, highSpeedNorm)),
                    0.22f);

                Vector3 driftVel = -moveDir * Random.Range(speed * 0.35f, speed * 0.65f)
                                   + right * Random.Range(-0.45f, 0.45f)
                                   + up * Random.Range(-0.22f, 0.28f);

                var ep = new ParticleSystem.EmitParams
                {
                    position = spawnPos,
                    velocity = driftVel,
                    startSize = Random.Range(0.24f, 0.42f),
                    startLifetime = Random.Range(0.32f, 0.52f),
                    startColor = wispCol
                };
                _peripheralWindWisps.Emit(ep, 1);
            }
        }

        private void EmitSoftAirBurst(Vector3 worldPos, Color accent, int count, float speed)
        {
            if (_accentAirWisps == null) return;
            Color softCol = Color.Lerp(new Color(0.98f, 0.97f, 0.92f, 0.38f), new Color(accent.r, accent.g, accent.b, 0.42f), 0.55f);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y *= 0.45f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
                dir.Normalize();
                var ep = new ParticleSystem.EmitParams
                {
                    position = worldPos + dir * Random.Range(0.25f, 0.65f),
                    velocity = dir * Random.Range(speed * 0.55f, speed),
                    startSize = Random.Range(0.16f, 0.28f),
                    startLifetime = Random.Range(0.26f, 0.40f),
                    startColor = softCol
                };
                _accentAirWisps.Emit(ep, 1);
            }
        }

        private void SpawnAirWave(Vector3 worldPos, float delay, float duration, float maxRadius, float intensity)
        {
            int idx = _waveCursor;
            _waveCursor = (_waveCursor + 1) % WavePoolSize;
            ref ShimmerWaveInstance inst = ref _wavePool[idx];
            if (inst.Root == null) return;

            inst.Root.transform.position = worldPos;
            inst.Root.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            inst.Root.transform.localScale = Vector3.one * 0.4f;
            inst.Delay = delay;
            inst.Elapsed = 0f;
            inst.Duration = duration;
            inst.MaxRadius = maxRadius;
            inst.Intensity = intensity;
            inst.Seed = Random.Range(0f, 60f);
            inst.Accent = _accentColor;
            inst.Active = true;
            inst.Root.SetActive(delay <= 0f);
            ApplyWaveProps(ref inst, 0f);
        }

        private void UpdateAirWaves(float dt)
        {
            for (int i = 0; i < WavePoolSize; i++)
            {
                ref ShimmerWaveInstance inst = ref _wavePool[i];
                if (!inst.Active || inst.Root == null) continue;

                if (inst.Delay > 0f)
                {
                    inst.Delay -= dt;
                    if (inst.Delay <= 0f)
                        inst.Root.SetActive(true);
                    continue;
                }

                inst.Elapsed += dt;
                float t = Mathf.Clamp01(inst.Elapsed / Mathf.Max(0.05f, inst.Duration));
                float scale = Mathf.Lerp(0.65f, inst.MaxRadius * 2.0f, 1f - Mathf.Pow(1f - t, 2.2f));
                inst.Root.transform.localScale = new Vector3(scale, scale, 1f);
                ApplyWaveProps(ref inst, t);

                if (t >= 1f)
                {
                    inst.Active = false;
                    inst.Root.SetActive(false);
                }
            }
        }

        private void ApplyWaveProps(ref ShimmerWaveInstance inst, float progress)
        {
            if (inst.Renderer == null) return;
            inst.Renderer.GetPropertyBlock(inst.Block);
            inst.Block.SetColor(WaveColorId, new Color(0.98f, 0.96f, 0.90f, 0.58f));
            inst.Block.SetColor(AccentColorId, new Color(inst.Accent.r, inst.Accent.g, inst.Accent.b, 0.50f));
            inst.Block.SetFloat(ProgressId, progress);
            inst.Block.SetFloat(IntensityId, inst.Intensity);
            inst.Block.SetFloat(SeedId, inst.Seed);
            inst.Renderer.SetPropertyBlock(inst.Block);
        }

        private void BuildAirWavePool()
        {
            Shader waveShader = Shader.Find("JungleMomentum/VFX/SlamAirWaveURP");
            if (waveShader == null) waveShader = Shader.Find("Universal Render Pipeline/Unlit");
            _waveMat = airWaveBaseMaterial != null ? new Material(airWaveBaseMaterial) : new Material(waveShader);

            Mesh quadMesh = BuildUnitQuadMesh();
            for (int i = 0; i < WavePoolSize; i++)
            {
                var go = new GameObject($"VFX_SlamAirWave_{i}");
                // Keep scene-local at world origin so waves stay planted where player slammed and clean up on scene unload
                go.transform.SetParent(transform.parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = quadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _waveMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);

                _wavePool[i] = new ShimmerWaveInstance
                {
                    Root = go,
                    Renderer = mr,
                    Block = new MaterialPropertyBlock(),
                    Active = false
                };
            }
        }

        private void BuildVfxMaterialsAndSystems()
        {
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpPart == null) urpPart = Shader.Find("Universal Render Pipeline/Unlit");

            Texture2D wispTex = windWispTexture != null ? windWispTexture : BuildFallbackWispTexture();
            Texture2D dustTex = dustPuffTexture != null ? dustPuffTexture : BuildFallbackDustTexture();

            _wispMat = CreateAlphaBlendParticleMaterial(urpPart, wispTex);
            _dustMat = CreateAlphaBlendParticleMaterial(urpPart, dustTex);

            // 1. Peripheral organic tapered world-space wind wisps (> 20 m/s)
            _peripheralWindWisps = CreatePs("VFX_PeripheralWindWisps", Vector3.zero, alphaStart: 0.0f, alphaMid: 0.85f, alphaEnd: 0.0f);
            var wm = _peripheralWindWisps.main;
            wm.simulationSpace = ParticleSystemSimulationSpace.World;
            wm.playOnAwake = true;
            wm.loop = true;
            wm.maxParticles = 64;
            var wEm = _peripheralWindWisps.emission;
            wEm.rateOverTime = 0f; // Emitted manually on outer peripheral ring!
            var wRend = _peripheralWindWisps.GetComponent<ParticleSystemRenderer>();
            wRend.renderMode = ParticleSystemRenderMode.Stretch;
            wRend.lengthScale = 3.2f;
            wRend.velocityScale = 0.06f;
            wRend.sharedMaterial = _wispMat;
            wRend.shadowCastingMode = ShadowCastingMode.Off;
            wRend.receiveShadows = false;

            // 2. Soft sunlit seated slide dust
            _slideDust = CreatePs("VFX_SlideDustSoft", new Vector3(0f, 0.10f, -0.18f), alphaStart: 0.0f, alphaMid: 0.34f, alphaEnd: 0.0f);
            var dm = _slideDust.main;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.65f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            dm.startColor = new Color(0.92f, 0.88f, 0.78f, 0.42f);
            dm.gravityModifier = -0.05f;
            dm.maxParticles = 64;
            var dSize = _slideDust.sizeOverLifetime;
            dSize.enabled = true;
            dSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.45f));
            var dShape = _slideDust.shape;
            dShape.shapeType = ParticleSystemShapeType.Cone;
            dShape.angle = 26f;
            dShape.radius = 0.24f;
            var dRend = _slideDust.GetComponent<ParticleSystemRenderer>();
            dRend.sharedMaterial = _dustMat;
            dRend.shadowCastingMode = ShadowCastingMode.Off;

            // 3. Faint low ground-skimming Slam-Bounce dust puffs
            _slamGroundDust = CreatePs("VFX_SlamGroundDust", Vector3.zero, alphaStart: 0.0f, alphaMid: 0.55f, alphaEnd: 0.0f);
            var gm = _slamGroundDust.main;
            gm.simulationSpace = ParticleSystemSimulationSpace.World;
            gm.playOnAwake = false;
            gm.loop = false;
            gm.maxParticles = 80;
            gm.gravityModifier = 0.04f;
            var gEm = _slamGroundDust.emission;
            gEm.rateOverTime = 0f;
            var gLimit = _slamGroundDust.limitVelocityOverLifetime;
            gLimit.enabled = true;
            gLimit.dampen = 0.14f;
            gLimit.limit = 1.2f;
            var gSize = _slamGroundDust.sizeOverLifetime;
            gSize.enabled = true;
            gSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.52f, 1f, 1.75f));
            var gRend = _slamGroundDust.GetComponent<ParticleSystemRenderer>();
            gRend.sharedMaterial = _dustMat;
            gRend.shadowCastingMode = ShadowCastingMode.Off;

            // 4. Restrained Inertia Whip / Speed Pole air wisps
            _accentAirWisps = CreatePs("VFX_AccentAirWisps", Vector3.zero, alphaStart: 0.0f, alphaMid: 0.72f, alphaEnd: 0.0f);
            var am = _accentAirWisps.main;
            am.simulationSpace = ParticleSystemSimulationSpace.World;
            am.playOnAwake = false;
            am.loop = false;
            am.maxParticles = 48;
            var aEm = _accentAirWisps.emission;
            aEm.rateOverTime = 0f;
            var aRend = _accentAirWisps.GetComponent<ParticleSystemRenderer>();
            aRend.renderMode = ParticleSystemRenderMode.Stretch;
            aRend.lengthScale = 2.4f;
            aRend.velocityScale = 0.05f;
            aRend.sharedMaterial = _wispMat;
            aRend.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material CreateAlphaBlendParticleMaterial(Shader shader, Texture2D tex)
        {
            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha blend (never harsh additive)
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            if (mat.HasProperty(BaseMapId) && tex != null) mat.SetTexture(BaseMapId, tex);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        private ParticleSystem CreatePs(string goName, Vector3 localPos, float alphaStart, float alphaMid, float alphaEnd)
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
                new[]
                {
                    new GradientAlphaKey(alphaStart, 0f),
                    new GradientAlphaKey(alphaMid, 0.22f),
                    new GradientAlphaKey(alphaMid * 0.65f, 0.62f),
                    new GradientAlphaKey(alphaEnd, 1f)
                });
            colLifetime.color = grad;
            return ps;
        }

        private static Mesh BuildUnitQuadMesh()
        {
            var m = new Mesh { name = "SlamAirWaveQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private Texture2D BuildFallbackWispTexture()
        {
            _runtimeWispFallback = new Texture2D(128, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
            {
                float ny = (y + 0.5f) / 32f * 2f - 1f;
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x + 0.5f) / 128f;
                    float len = Mathf.Pow(Mathf.Sin(nx * Mathf.PI), 1.5f);
                    float cross = Mathf.Exp(-ny * ny * 6f);
                    _runtimeWispFallback.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(len * cross)));
                }
            }
            _runtimeWispFallback.Apply();
            return _runtimeWispFallback;
        }

        private Texture2D BuildFallbackDustTexture()
        {
            _runtimeDustFallback = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                float ny = (y + 0.5f) / 64f * 2f - 1f;
                for (int x = 0; x < 64; x++)
                {
                    float nx = (x + 0.5f) / 64f * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f) * 0.85f;
                    _runtimeDustFallback.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _runtimeDustFallback.Apply();
            return _runtimeDustFallback;
        }
    }
}
