using System;

namespace JungleMomentum.Data
{
    /// <summary>
    /// Static C# audio event bus for Date Scene Japanese VO playback and VRM lip-sync timing.
    /// Zero Unity AudioSource components; bridged directly to FMOD Studio via FmodDateAudioBridge
    /// and consumed by VrmLipSyncDriver.
    /// </summary>
    public static class DateAudioEvents
    {
        /// <summary>
        /// Fired when a voiced heroine dialogue beat should start playing: (characterId, cueId).
        /// Never fired on player ("You:") lines or silent action beats.
        /// </summary>
        public static event Action<string, string> OnVoiceCueRequested;

        /// <summary>
        /// Fired immediately when the active dialogue line advances, skips, enters a choice/silent beat,
        /// finishes, or exits the Date Scene: (characterId).
        /// </summary>
        public static event Action<string> OnVoiceCueStopped;

        /// <summary>
        /// External playback clock provider wired by FmodDateAudioBridge.
        /// Returns active FMOD voice playback time in seconds, or -1f when stopped/inactive.
        /// </summary>
        public static Func<float> GetExternalVoiceTimeSeconds;

        public static void RaiseVoiceCueRequested(string characterId, string cueId)
        {
            if (string.IsNullOrWhiteSpace(cueId))
                return;

            string normChar = DatingScriptParser.NormalizeCharacterId(characterId);
            OnVoiceCueRequested?.Invoke(normChar, cueId.Trim());
        }

        public static void RaiseVoiceCueStopped(string characterId)
        {
            string normChar = string.IsNullOrWhiteSpace(characterId)
                ? string.Empty
                : DatingScriptParser.NormalizeCharacterId(characterId);
            OnVoiceCueStopped?.Invoke(normChar);
        }

        public static float QueryExternalVoiceTimeSeconds()
        {
            Func<float> provider = GetExternalVoiceTimeSeconds;
            return provider != null ? provider() : -1f;
        }
    }
}
