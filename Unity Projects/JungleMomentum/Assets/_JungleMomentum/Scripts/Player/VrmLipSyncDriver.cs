using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;
using JungleMomentum.Data;

namespace JungleMomentum.Player
{
    [Serializable]
    public struct LipSyncFrameData
    {
        public float t;
        public string v;
        public float w;
    }

    [Serializable]
    public class LipSyncCueData
    {
        public string cueId = string.Empty;
        public float duration;
        public LipSyncFrameData[] frames;
    }

    [Serializable]
    public class LipSyncManifestData
    {
        public string characterId = string.Empty;
        public int sampleRateHz = 30;
        public LipSyncCueData[] cues;
    }

    /// <summary>
    /// Drives VRM 1.0 runtime vowel blendshapes (aa, ih, ou, ee, oh) in LateUpdate from
    /// Resources/Dialogue/{characterId}_lipsync.json synced to DateAudioEvents.GetExternalVoiceTimeSeconds.
    /// - Never modifies any .vrm assets on disk.
    /// - Layers cleanly alongside all 8 facial expressions and periodic eye blinks (no jaw lock).
    /// - Immediately zeros all 5 vowel weights on OnVoiceCueStopped, clip completion, silent beats, or Date exit.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class VrmLipSyncDriver : MonoBehaviour
    {
        private const string ResourcesFolder = "Dialogue";
        private const float SmoothResponseRate = 28f;

        private sealed class CachedCharacterManifest
        {
            public int SampleRateHz = 30;
            public readonly Dictionary<string, LipSyncCueData> CuesById =
                new Dictionary<string, LipSyncCueData>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly Dictionary<string, CachedCharacterManifest> ManifestCache =
            new Dictionary<string, CachedCharacterManifest>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> MissingManifests =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [SerializeField] private VrmCharacterRig rig;
        [SerializeField] private float visemeScale = 1.0f;

        private string _boundCharacterId = string.Empty;
        private LipSyncCueData _activeCue;
        private int _activeSampleRateHz = 30;
        private float _localElapsedSec;
        private bool _externalTimeObserved;
        private float _lastSampleTimeSec = -1f;

        private float _currAa;
        private float _currIh;
        private float _currOu;
        private float _currEe;
        private float _currOh;
        private bool _anyVowelDirty;

        public string BoundCharacterId => !string.IsNullOrEmpty(_boundCharacterId)
            ? _boundCharacterId
            : (rig != null ? rig.CharacterId : string.Empty);
        public bool IsPlayingCue => _activeCue != null;
        public string ActiveCueId => _activeCue != null ? _activeCue.cueId : string.Empty;
        public float LastSampleTimeSeconds => _lastSampleTimeSec;
        public float CurrentAa => _currAa;
        public float CurrentIh => _currIh;
        public float CurrentOu => _currOu;
        public float CurrentEe => _currEe;
        public float CurrentOh => _currOh;
        public float MaxActiveVowelWeight =>
            Mathf.Max(_currAa, Mathf.Max(_currIh, Mathf.Max(_currOu, Mathf.Max(_currEe, _currOh))));

        public static void ClearCache()
        {
            ManifestCache.Clear();
            MissingManifests.Clear();
        }

        public void BindRig(VrmCharacterRig targetRig, string characterIdOverride = null)
        {
            rig = targetRig;
            if (!string.IsNullOrWhiteSpace(characterIdOverride))
                _boundCharacterId = DatingScriptParser.NormalizeCharacterId(characterIdOverride);
            else if (rig != null && !string.IsNullOrWhiteSpace(rig.CharacterId))
                _boundCharacterId = DatingScriptParser.NormalizeCharacterId(rig.CharacterId);
        }

        private void Awake()
        {
            if (rig == null)
                rig = GetComponent<VrmCharacterRig>();
        }

        private void OnEnable()
        {
            DateAudioEvents.OnVoiceCueRequested += HandleVoiceCueRequested;
            DateAudioEvents.OnVoiceCueStopped += HandleVoiceCueStopped;
        }

        private void OnDisable()
        {
            DateAudioEvents.OnVoiceCueRequested -= HandleVoiceCueRequested;
            DateAudioEvents.OnVoiceCueStopped -= HandleVoiceCueStopped;
            StopAndZeroImmediate();
        }

        private void HandleVoiceCueRequested(string characterId, string cueId)
        {
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
                return;

            string myId = BoundCharacterId;
            if (string.IsNullOrEmpty(myId) ||
                !string.Equals(myId, characterId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(cueId))
            {
                StopAndZeroImmediate();
                return;
            }

            if (!TryGetManifest(myId, out CachedCharacterManifest manifest) ||
                !manifest.CuesById.TryGetValue(cueId.Trim(), out LipSyncCueData cue) ||
                cue == null ||
                cue.frames == null ||
                cue.frames.Length == 0)
            {
                StopAndZeroImmediate();
                return;
            }

            _activeCue = cue;
            _activeSampleRateHz = manifest.SampleRateHz > 0 ? manifest.SampleRateHz : 30;
            _localElapsedSec = 0f;
            _externalTimeObserved = false;
            _lastSampleTimeSec = 0f;
        }

        private void HandleVoiceCueStopped(string characterId)
        {
            string myId = BoundCharacterId;
            if (string.IsNullOrEmpty(characterId) ||
                string.IsNullOrEmpty(myId) ||
                string.Equals(myId, characterId, StringComparison.OrdinalIgnoreCase))
            {
                StopAndZeroImmediate();
            }
        }

        public void StopAndZeroImmediate()
        {
            _activeCue = null;
            _localElapsedSec = 0f;
            _externalTimeObserved = false;
            _lastSampleTimeSec = -1f;
            _currAa = 0f;
            _currIh = 0f;
            _currOu = 0f;
            _currEe = 0f;
            _currOh = 0f;
            _anyVowelDirty = false;
            PushVowelWeightsToVrm();
        }

        private void LateUpdate()
        {
            if (_activeCue == null)
            {
                if (_anyVowelDirty)
                    StopAndZeroImmediate();
                return;
            }

            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            float extTime = DateAudioEvents.QueryExternalVoiceTimeSeconds();
            float sampleTime;

            if (extTime >= 0f)
            {
                _externalTimeObserved = true;
                sampleTime = extTime;
            }
            else if (_externalTimeObserved)
            {
                // External FMOD playback finished or was stopped
                StopAndZeroImmediate();
                return;
            }
            else
            {
                // Local unscaled timer fallback only while FMOD timeline hasn't reported yet
                sampleTime = _localElapsedSec;
                _localElapsedSec += dt;
            }

            float maxDuration = _activeCue.duration > 0f
                ? _activeCue.duration
                : _activeCue.frames[_activeCue.frames.Length - 1].t;

            if (sampleTime > maxDuration + 0.04f)
            {
                StopAndZeroImmediate();
                return;
            }

            _lastSampleTimeSec = sampleTime;
            SampleCueTargets(_activeCue, _activeSampleRateHz, sampleTime,
                out float targetAa, out float targetIh, out float targetOu, out float targetEe, out float targetOh);

            float scale = Mathf.Clamp(visemeScale, 0f, 1.5f);
            targetAa = Mathf.Clamp01(targetAa * scale);
            targetIh = Mathf.Clamp01(targetIh * scale);
            targetOu = Mathf.Clamp01(targetOu * scale);
            targetEe = Mathf.Clamp01(targetEe * scale);
            targetOh = Mathf.Clamp01(targetOh * scale);

            float blend = 1f - Mathf.Exp(-SmoothResponseRate * dt);
            _currAa = Mathf.Lerp(_currAa, targetAa, blend);
            _currIh = Mathf.Lerp(_currIh, targetIh, blend);
            _currOu = Mathf.Lerp(_currOu, targetOu, blend);
            _currEe = Mathf.Lerp(_currEe, targetEe, blend);
            _currOh = Mathf.Lerp(_currOh, targetOh, blend);

            if (_currAa < 0.001f) _currAa = 0f;
            if (_currIh < 0.001f) _currIh = 0f;
            if (_currOu < 0.001f) _currOu = 0f;
            if (_currEe < 0.001f) _currEe = 0f;
            if (_currOh < 0.001f) _currOh = 0f;

            _anyVowelDirty = true;
            PushVowelWeightsToVrm();
        }

        private void PushVowelWeightsToVrm()
        {
            if (rig == null)
                return;

            Vrm10Instance vrm = rig.VrmInstance;
            if (vrm == null || vrm.Runtime == null || vrm.Runtime.Expression == null)
                return;

            Vrm10RuntimeExpression expr = vrm.Runtime.Expression;
            expr.SetWeight(ExpressionKey.Aa, _currAa);
            expr.SetWeight(ExpressionKey.Ih, _currIh);
            expr.SetWeight(ExpressionKey.Ou, _currOu);
            expr.SetWeight(ExpressionKey.Ee, _currEe);
            expr.SetWeight(ExpressionKey.Oh, _currOh);
        }

        private static void SampleCueTargets(
            LipSyncCueData cue,
            int sampleRateHz,
            float timeSec,
            out float aa,
            out float ih,
            out float ou,
            out float ee,
            out float oh)
        {
            aa = ih = ou = ee = oh = 0f;
            LipSyncFrameData[] frames = cue.frames;
            if (frames == null || frames.Length == 0)
                return;

            if (timeSec <= frames[0].t)
            {
                AddVisemeWeight(frames[0].v, frames[0].w, ref aa, ref ih, ref ou, ref ee, ref oh);
                return;
            }

            int lastIdx = frames.Length - 1;
            if (timeSec >= frames[lastIdx].t)
            {
                AddVisemeWeight(frames[lastIdx].v, frames[lastIdx].w, ref aa, ref ih, ref ou, ref ee, ref oh);
                return;
            }

            // Binary search for index lo such that frames[lo].t <= timeSec < frames[lo + 1].t
            int lo = 0;
            int hi = lastIdx;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (frames[mid].t <= timeSec)
                    lo = mid;
                else
                    hi = mid;
            }

            LipSyncFrameData f0 = frames[lo];
            LipSyncFrameData f1 = frames[hi];
            float span = f1.t - f0.t;
            if (span <= 1e-5f)
            {
                AddVisemeWeight(f1.v, f1.w, ref aa, ref ih, ref ou, ref ee, ref oh);
                return;
            }

            // Respect silent pauses between sparse keyframes so the mouth stays closed until the next syllable starts
            float frameStep = sampleRateHz > 0 ? (1f / sampleRateHz) : (1f / 30f);
            bool f0Silent = IsSilentViseme(f0.v) || f0.w <= 0.001f;
            if (f0Silent && span > frameStep * 1.6f)
            {
                float rampStart = f1.t - frameStep;
                if (timeSec <= rampStart)
                    return;

                float rampFrac = Mathf.Clamp01((timeSec - rampStart) / frameStep);
                AddVisemeWeight(f1.v, f1.w * rampFrac, ref aa, ref ih, ref ou, ref ee, ref oh);
                return;
            }

            float frac = Mathf.Clamp01((timeSec - f0.t) / span);
            if (string.Equals(f0.v, f1.v, StringComparison.OrdinalIgnoreCase))
            {
                AddVisemeWeight(f0.v, Mathf.Lerp(f0.w, f1.w, frac), ref aa, ref ih, ref ou, ref ee, ref oh);
            }
            else
            {
                AddVisemeWeight(f0.v, f0.w * (1f - frac), ref aa, ref ih, ref ou, ref ee, ref oh);
                AddVisemeWeight(f1.v, f1.w * frac, ref aa, ref ih, ref ou, ref ee, ref oh);
            }
        }

        private static bool IsSilentViseme(string viseme)
        {
            return string.IsNullOrEmpty(viseme) ||
                   string.Equals(viseme, "sil", StringComparison.OrdinalIgnoreCase);
        }

        private static void AddVisemeWeight(
            string viseme,
            float weight,
            ref float aa,
            ref float ih,
            ref float ou,
            ref float ee,
            ref float oh)
        {
            if (weight <= 0f || string.IsNullOrEmpty(viseme))
                return;

            switch (viseme.ToLowerInvariant())
            {
                case "aa": aa = Mathf.Clamp01(aa + weight); break;
                case "ih": ih = Mathf.Clamp01(ih + weight); break;
                case "ou": ou = Mathf.Clamp01(ou + weight); break;
                case "ee": ee = Mathf.Clamp01(ee + weight); break;
                case "oh": oh = Mathf.Clamp01(oh + weight); break;
            }
        }

        private static bool TryGetManifest(string characterId, out CachedCharacterManifest manifest)
        {
            string norm = DatingScriptParser.NormalizeCharacterId(characterId);
            if (ManifestCache.TryGetValue(norm, out manifest))
                return manifest != null;

            if (MissingManifests.Contains(norm))
            {
                manifest = null;
                return false;
            }

            string resourcePath = $"{ResourcesFolder}/{norm}_lipsync";
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                MissingManifests.Add(norm);
                manifest = null;
                return false;
            }

            LipSyncManifestData parsed;
            try
            {
                parsed = JsonUtility.FromJson<LipSyncManifestData>(asset.text);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VrmLipSyncDriver] Failed to parse '{resourcePath}.json': {ex.Message}");
                MissingManifests.Add(norm);
                manifest = null;
                return false;
            }

            if (parsed == null || parsed.cues == null || parsed.cues.Length == 0)
            {
                MissingManifests.Add(norm);
                manifest = null;
                return false;
            }

            var cached = new CachedCharacterManifest
            {
                SampleRateHz = parsed.sampleRateHz > 0 ? parsed.sampleRateHz : 30
            };

            for (int i = 0; i < parsed.cues.Length; i++)
            {
                LipSyncCueData cue = parsed.cues[i];
                if (cue != null && !string.IsNullOrWhiteSpace(cue.cueId))
                    cached.CuesById[cue.cueId.Trim()] = cue;
            }

            ManifestCache[norm] = cached;
            manifest = cached;
            return true;
        }
    }
}
