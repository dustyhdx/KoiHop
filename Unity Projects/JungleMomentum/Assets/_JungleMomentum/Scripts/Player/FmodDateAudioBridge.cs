using System;
using System.Runtime.InteropServices;
using AOT;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;

namespace JungleMomentum.Player
{
    /// <summary>
    /// FMOD Studio bridge for Date Scene Japanese VO playback via Programmer Instrument (event:/VO/Dialogue)
    /// backed by the VO_JP Audio Table bank.
    /// - Strictly 0 Unity AudioSources.
    /// - Maintains exactly ONE active FMOD StudioListener across Hub, 3rd-person orbit, [V] POV, and Date cameras.
    /// - Prevents voice overlap / CHANNEL_STOLEN by stopping & releasing any active instance before starting a new line.
    /// - Allocates/frees GCHandles cleanly inside FMOD's DESTROYED callback and flushes on teardown.
    /// - Reports live playback position in seconds via DateAudioEvents.GetExternalVoiceTimeSeconds.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class FmodDateAudioBridge : MonoBehaviour
    {
        public const string DialogueEventPath = "event:/VO/Dialogue";
        public const string VoiceBankName = "VO_JP";

        private static FmodDateAudioBridge _instance;
        private static readonly EVENT_CALLBACK DialogueCallbackDelegate = DialogueEventCallback;

        private sealed class VoiceCallbackContext
        {
            public string CueId;
            public volatile bool LoadFailed;
            public volatile bool SoundCreated;
            public volatile bool SoundReleased;
        }

        private struct PendingReleaseEntry
        {
            public EventInstance Instance;
            public VoiceCallbackContext Context;
            public float StopUnscaledTime;
        }

        private EventInstance _currentVoiceInstance;
        private VoiceCallbackContext _currentContext;
        private bool _hasActiveVoice;
        private bool _channelEverStarted;
        private string _activeCharacterId = string.Empty;
        private string _activeCueId = string.Empty;
        private float _voiceStartUnscaledTime;
        private bool _voiceBankSampleLoadRequested;
        private readonly System.Collections.Generic.List<PendingReleaseEntry> _pendingReleases =
            new System.Collections.Generic.List<PendingReleaseEntry>(8);

        public static FmodDateAudioBridge Instance => _instance;
        public bool HasActiveVoice => _hasActiveVoice;
        public string ActiveCueId => _activeCueId;
        public string ActiveCharacterId => _activeCharacterId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnSceneLoad()
        {
            EnsureActive();
        }

        /// <summary>
        /// Ensures a single persistent FmodDateAudioBridge exists and guarantees
        /// exactly ONE active FMOD StudioListener in the current scene.
        /// </summary>
        public static FmodDateAudioBridge EnsureActive()
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<FmodDateAudioBridge>();
                if (_instance == null)
                {
                    var go = new GameObject("FmodDateAudioBridge");
                    _instance = go.AddComponent<FmodDateAudioBridge>();
                }
            }

            _instance.EnsureSingleStudioListener();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            DateAudioEvents.OnVoiceCueRequested += HandleVoiceCueRequested;
            DateAudioEvents.OnVoiceCueStopped += HandleVoiceCueStopped;
            DateAudioEvents.GetExternalVoiceTimeSeconds = GetActiveVoiceTimeSeconds;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            EnsureSingleStudioListener();
            PreloadVoiceBankSamples();
        }

        private void Update()
        {
            DrainPendingReleases(forceAll: false);
        }

        private void OnDisable()
        {
            DateAudioEvents.OnVoiceCueRequested -= HandleVoiceCueRequested;
            DateAudioEvents.OnVoiceCueStopped -= HandleVoiceCueStopped;
            if (DateAudioEvents.GetExternalVoiceTimeSeconds == GetActiveVoiceTimeSeconds)
                DateAudioEvents.GetExternalVoiceTimeSeconds = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            StopAndReleaseCurrentVoice(flushStudio: true);
            DrainPendingReleases(forceAll: true);
        }

        private void OnDestroy()
        {
            StopAndReleaseCurrentVoice(flushStudio: true);
            DrainPendingReleases(forceAll: true);
            if (_instance == this)
                _instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopAndReleaseCurrentVoice(flushStudio: false);
            EnsureSingleStudioListener();
            PreloadVoiceBankSamples();
        }

        /// <summary>
        /// Maintains strictly ONE active FMOD StudioListener attached to the scene's Main Camera
        /// (which Cinemachine moves seamlessly across 3rd-person orbit, [V] POV, and Date cameras).
        /// </summary>
        public void EnsureSingleStudioListener()
        {
            StudioListener[] existing = FindObjectsByType<StudioListener>(FindObjectsInactive.Include);
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                Camera[] cams = FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] != null && cams[i].enabled)
                    {
                        mainCam = cams[i];
                        break;
                    }
                }
            }

            StudioListener keeper = mainCam != null ? mainCam.GetComponent<StudioListener>() : null;
            if (keeper == null && mainCam != null)
            {
                keeper = mainCam.gameObject.AddComponent<StudioListener>();
            }

            if (keeper != null && !keeper.enabled)
                keeper.enabled = true;

            for (int i = 0; i < existing.Length; i++)
            {
                StudioListener sl = existing[i];
                if (sl == null) continue;
                if (keeper == null)
                {
                    keeper = sl;
                    if (!keeper.enabled) keeper.enabled = true;
                }
                else if (sl != keeper)
                {
                    sl.enabled = false;
                }
            }
        }

        private void PreloadVoiceBankSamples()
        {
            if (_voiceBankSampleLoadRequested || !RuntimeManager.IsInitialized)
                return;

            try
            {
                if (!RuntimeManager.HasBankLoaded(VoiceBankName))
                {
                    RuntimeManager.LoadBank(VoiceBankName, loadSamples: true);
                    _voiceBankSampleLoadRequested = true;
                    return;
                }

                if (RuntimeManager.StudioSystem.isValid() &&
                    RuntimeManager.StudioSystem.getBank($"bank:/{VoiceBankName}", out Bank voBank) == RESULT.OK &&
                    voBank.isValid())
                {
                    voBank.loadSampleData();
                    _voiceBankSampleLoadRequested = true;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[FmodDateAudioBridge] Could not preload '{VoiceBankName}' sample data: {ex.Message}");
            }
        }

        private void HandleVoiceCueRequested(string characterId, string cueId)
        {
            StopAndReleaseCurrentVoice(flushStudio: false);

            if (string.IsNullOrWhiteSpace(cueId))
                return;

            EnsureSingleStudioListener();
            PreloadVoiceBankSamples();

            if (!RuntimeManager.IsInitialized || !RuntimeManager.StudioSystem.isValid())
                return;

            EventInstance instance;
            try
            {
                instance = RuntimeManager.CreateInstance(DialogueEventPath);
            }
            catch (EventNotFoundException ex)
            {
                UnityEngine.Debug.LogWarning($"[FmodDateAudioBridge] FMOD event '{DialogueEventPath}' not found: {ex.Message}");
                return;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[FmodDateAudioBridge] Failed to create '{DialogueEventPath}': {ex.Message}");
                return;
            }

            if (!instance.isValid())
                return;

            var ctx = new VoiceCallbackContext { CueId = cueId.Trim() };
            GCHandle ctxHandle = GCHandle.Alloc(ctx);

            RESULT udRes = instance.setUserData(GCHandle.ToIntPtr(ctxHandle));
            RESULT cbRes = instance.setCallback(
                DialogueCallbackDelegate,
                EVENT_CALLBACK_TYPE.CREATE_PROGRAMMER_SOUND |
                EVENT_CALLBACK_TYPE.DESTROY_PROGRAMMER_SOUND |
                EVENT_CALLBACK_TYPE.DESTROYED);

            if (udRes != RESULT.OK || cbRes != RESULT.OK)
            {
                instance.setCallback(null);
                instance.setUserData(IntPtr.Zero);
                instance.release();
                if (ctxHandle.IsAllocated)
                    ctxHandle.Free();
                UnityEngine.Debug.LogWarning($"[FmodDateAudioBridge] Failed to configure callback for '{cueId}' (ud={udRes}, cb={cbRes}).");
                return;
            }

            RESULT startRes = instance.start();
            if (startRes != RESULT.OK)
            {
                instance.setCallback(null);
                instance.setUserData(IntPtr.Zero);
                instance.release();
                if (ctxHandle.IsAllocated)
                    ctxHandle.Free();
                UnityEngine.Debug.LogWarning($"[FmodDateAudioBridge] Failed to start voice cue '{cueId}' ({startRes}).");
                return;
            }

            _currentVoiceInstance = instance;
            _currentContext = ctx;
            _hasActiveVoice = true;
            _channelEverStarted = false;
            _activeCharacterId = characterId ?? string.Empty;
            _activeCueId = ctx.CueId;
            _voiceStartUnscaledTime = Time.unscaledTime;
        }

        private void HandleVoiceCueStopped(string characterId)
        {
            if (!_hasActiveVoice)
                return;

            if (string.IsNullOrEmpty(characterId) ||
                string.Equals(_activeCharacterId, characterId, StringComparison.OrdinalIgnoreCase))
            {
                StopAndReleaseCurrentVoice(flushStudio: false);
            }
        }

        public void StopAndReleaseCurrentVoice(bool flushStudio)
        {
            if (_currentVoiceInstance.isValid())
            {
                _currentVoiceInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);

                if (flushStudio)
                {
                    _currentVoiceInstance.release();
                    _currentVoiceInstance.clearHandle();
                    if (RuntimeManager.IsInitialized && RuntimeManager.StudioSystem.isValid())
                    {
                        RuntimeManager.StudioSystem.flushCommands();
                    }
                }
                else
                {
                    // Defer EventInstance.release() until after FMOD's deferred DESTROY_PROGRAMMER_SOUND
                    // callback runs on the main thread, preventing EventInstance::flushReleaseQueue warnings.
                    _pendingReleases.Add(new PendingReleaseEntry
                    {
                        Instance = _currentVoiceInstance,
                        Context = _currentContext,
                        StopUnscaledTime = Time.unscaledTime
                    });
                    _currentVoiceInstance.clearHandle();
                }
            }

            _currentContext = null;
            _hasActiveVoice = false;
            _channelEverStarted = false;
            _activeCharacterId = string.Empty;
            _activeCueId = string.Empty;
        }

        private void DrainPendingReleases(bool forceAll)
        {
            if (_pendingReleases.Count == 0)
                return;

            float now = Time.unscaledTime;
            for (int i = _pendingReleases.Count - 1; i >= 0; i--)
            {
                PendingReleaseEntry entry = _pendingReleases[i];
                if (!entry.Instance.isValid())
                {
                    _pendingReleases.RemoveAt(i);
                    continue;
                }

                bool ready = forceAll;
                if (!ready)
                {
                    bool soundDone = entry.Context == null || !entry.Context.SoundCreated || entry.Context.SoundReleased;
                    RESULT stRes = entry.Instance.getPlaybackState(out PLAYBACK_STATE st);
                    bool stopped = stRes != RESULT.OK || st == PLAYBACK_STATE.STOPPED;
                    bool timedOut = (now - entry.StopUnscaledTime) > 0.25f;
                    ready = (soundDone && stopped) || timedOut;
                }

                if (ready)
                {
                    entry.Instance.release();
                    _pendingReleases.RemoveAt(i);
                }
            }

            if (forceAll && RuntimeManager.IsInitialized && RuntimeManager.StudioSystem.isValid())
            {
                RuntimeManager.StudioSystem.flushCommands();
            }
        }

        /// <summary>
        /// Returns active FMOD voice playback time in seconds, or -1f when stopped/inactive.
        /// Queries the actual playing FMOD Channel position first (so async Programmer Sounds longer
        /// than the event timeline stay 100% synced, and short clips report finished immediately when
        /// their channel stops without waiting for a synchronous timeline tail).
        /// </summary>
        public float GetActiveVoiceTimeSeconds()
        {
            if (!_hasActiveVoice || !_currentVoiceInstance.isValid())
                return -1f;

            if (_currentContext != null && _currentContext.LoadFailed)
            {
                StopAndReleaseCurrentVoice(flushStudio: false);
                return -1f;
            }

            RESULT stateRes = _currentVoiceInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (stateRes != RESULT.OK || state == PLAYBACK_STATE.STOPPED || state == PLAYBACK_STATE.STOPPING)
            {
                StopAndReleaseCurrentVoice(flushStudio: false);
                return -1f;
            }

            // Prefer actual playing subsound Channel position
            if (_currentVoiceInstance.getChannelGroup(out ChannelGroup rootGroup) == RESULT.OK &&
                rootGroup.hasHandle() &&
                TryGetPlayingChannelPositionSeconds(rootGroup, out float channelSec))
            {
                _channelEverStarted = true;
                return channelSec;
            }

            // If the audio channel was playing and has now finished, report stopped immediately
            // (avoids lingering on a silent timeline tail when clip duration < event timeline length).
            if (_channelEverStarted)
            {
                StopAndReleaseCurrentVoice(flushStudio: false);
                return -1f;
            }

            // Fallback while channel group is initializing on the first 1-2 frames
            if (_currentVoiceInstance.getTimelinePosition(out int timelineMs) == RESULT.OK && timelineMs >= 0)
            {
                return timelineMs * 0.001f;
            }

            return Mathf.Max(0f, Time.unscaledTime - _voiceStartUnscaledTime);
        }

        private static bool TryGetPlayingChannelPositionSeconds(ChannelGroup group, out float seconds)
        {
            seconds = -1f;
            if (!group.hasHandle())
                return false;

            if (group.getNumChannels(out int numChannels) == RESULT.OK)
            {
                for (int i = 0; i < numChannels; i++)
                {
                    if (group.getChannel(i, out Channel ch) == RESULT.OK &&
                        ch.hasHandle() &&
                        ch.isPlaying(out bool isPlaying) == RESULT.OK &&
                        isPlaying &&
                        ch.getPosition(out uint posMs, TIMEUNIT.MS) == RESULT.OK)
                    {
                        seconds = posMs * 0.001f;
                        return true;
                    }
                }
            }

            if (group.getNumGroups(out int numGroups) == RESULT.OK)
            {
                for (int i = 0; i < numGroups; i++)
                {
                    if (group.getGroup(i, out ChannelGroup subGroup) == RESULT.OK &&
                        TryGetPlayingChannelPositionSeconds(subGroup, out seconds))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        [MonoPInvokeCallback(typeof(EVENT_CALLBACK))]
        private static RESULT DialogueEventCallback(EVENT_CALLBACK_TYPE type, IntPtr instancePtr, IntPtr parameterPtr)
        {
            var instance = new EventInstance(instancePtr);
            RESULT udRes = instance.getUserData(out IntPtr userDataPtr);
            if (udRes != RESULT.OK)
                return udRes;

            switch (type)
            {
                case EVENT_CALLBACK_TYPE.CREATE_PROGRAMMER_SOUND:
                {
                    if (userDataPtr == IntPtr.Zero)
                        return RESULT.OK;

                    GCHandle handle = GCHandle.FromIntPtr(userDataPtr);
                    var ctx = handle.Target as VoiceCallbackContext;
                    if (ctx == null || string.IsNullOrEmpty(ctx.CueId))
                        return RESULT.OK;

                    var parameter = (PROGRAMMER_SOUND_PROPERTIES)Marshal.PtrToStructure(
                        parameterPtr, typeof(PROGRAMMER_SOUND_PROPERTIES));

                    RESULT keyRes = RuntimeManager.StudioSystem.getSoundInfo(ctx.CueId, out SOUND_INFO soundInfo);
                    if (keyRes != RESULT.OK)
                    {
                        ctx.LoadFailed = true;
                        return keyRes;
                    }

                    // Runs on FMOD's async Studio thread with preloaded local VO_JP bank:
                    // omitting MODE.NONBLOCKING avoids "Loading delay exceeded" warnings on timeline playback.
                    MODE soundMode = MODE.CREATECOMPRESSEDSAMPLE | soundInfo.mode;
                    RESULT soundRes = RuntimeManager.CoreSystem.createSound(
                        soundInfo.name_or_data,
                        soundMode,
                        ref soundInfo.exinfo,
                        out Sound dialogueSound);

                    if (soundRes == RESULT.OK)
                    {
                        ctx.SoundCreated = true;
                        parameter.sound = dialogueSound.handle;
                        parameter.subsoundIndex = soundInfo.subsoundindex;
                        Marshal.StructureToPtr(parameter, parameterPtr, false);
                    }
                    else
                    {
                        ctx.LoadFailed = true;
                    }

                    return soundRes;
                }

                case EVENT_CALLBACK_TYPE.DESTROY_PROGRAMMER_SOUND:
                {
                    var parameter = (PROGRAMMER_SOUND_PROPERTIES)Marshal.PtrToStructure(
                        parameterPtr, typeof(PROGRAMMER_SOUND_PROPERTIES));
                    if (parameter.sound != IntPtr.Zero)
                    {
                        var sound = new Sound(parameter.sound);
                        sound.release();
                    }
                    if (userDataPtr != IntPtr.Zero)
                    {
                        GCHandle handle = GCHandle.FromIntPtr(userDataPtr);
                        if (handle.IsAllocated && handle.Target is VoiceCallbackContext ctx)
                            ctx.SoundReleased = true;
                    }
                    return RESULT.OK;
                }

                case EVENT_CALLBACK_TYPE.DESTROYED:
                {
                    if (userDataPtr != IntPtr.Zero)
                    {
                        GCHandle handle = GCHandle.FromIntPtr(userDataPtr);
                        if (handle.IsAllocated)
                            handle.Free();
                    }
                    return RESULT.OK;
                }
            }

            return RESULT.OK;
        }
    }
}
