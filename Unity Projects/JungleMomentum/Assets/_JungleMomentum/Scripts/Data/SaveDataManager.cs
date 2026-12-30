using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace JungleMomentum.Data
{
    [Serializable]
    public class CharacterProgressRecord
    {
        public string characterId = "solana";
        public string routeId = "cascading-temple-chutes";
        public int bestTimeMs = -1;
        public int[] bestSplitsMs = Array.Empty<int>();
        public int bestStyleScore;
        public string bestStyleRank = "D";
        public string bestRank = "C";
        public int bestHearts;
        public string bestEndingId = string.Empty;
        public string bestEndingTitle = string.Empty;
        public int clearCount;
        public int dateCount;

        public bool HasCleared => bestTimeMs > 0 && clearCount > 0;
    }

    [Serializable]
    public class JungleSaveContainer
    {
        public int version = 3;
        public float firstPersonFov = 95f;
        public float mouseSensitivity = 1.8f;
        public bool showDebugHud = false;
        public bool impactFlashesEnabled = true;
        public bool dynamicCameraRollEnabled = true;
        public List<CharacterProgressRecord> records = new List<CharacterProgressRecord>();
    }

    /// <summary>
    /// Unified JSON + PlayerPrefs persistence shared between routes, Date Scenes, and the Jungle Hub Smartphone UI.
    /// </summary>
    public static class SaveDataManager
    {
        private const string PrefsKey = "JM_UNIFIED_SAVE_V1";
        private const string FpFovPrefsKey = "JM_FIRST_PERSON_FOV_V1";
        private const string SensPrefsKey = "JM_MOUSE_SENS_V1";
        private const string DebugHudPrefsKey = "JM_DEBUG_HUD_V1";
        private const string ImpactFlashesPrefsKey = "JM_IMPACT_FLASHES_V1";
        private const string DynamicCamRollPrefsKey = "JM_DYNAMIC_CAM_ROLL_V1";

        public const float DefaultFirstPersonFov = 95f;
        public const float MinFirstPersonFov = 60f;
        public const float MaxFirstPersonFov = 115f;

        public const float DefaultMouseSensitivity = 1.8f;
        public const float MinMouseSensitivity = 0.5f;
        public const float MaxMouseSensitivity = 4.5f;

        private static JungleSaveContainer _cached;

        public static event Action SettingsChanged;

        public static float GetFirstPersonFov()
        {
            JungleSaveContainer c = Load();
            if (c != null && c.firstPersonFov >= MinFirstPersonFov && c.firstPersonFov <= MaxFirstPersonFov)
                return c.firstPersonFov;
            if (PlayerPrefs.HasKey(FpFovPrefsKey))
                return Mathf.Clamp(PlayerPrefs.GetFloat(FpFovPrefsKey, DefaultFirstPersonFov), MinFirstPersonFov, MaxFirstPersonFov);
            return DefaultFirstPersonFov;
        }

        public static void SetFirstPersonFov(float fov)
        {
            float clamped = Mathf.Clamp(fov, MinFirstPersonFov, MaxFirstPersonFov);
            JungleSaveContainer c = Load();
            if (c != null)
                c.firstPersonFov = clamped;
            PlayerPrefs.SetFloat(FpFovPrefsKey, clamped);
            Save();
            SettingsChanged?.Invoke();
        }

        public static float GetMouseSensitivity()
        {
            JungleSaveContainer c = Load();
            if (c != null && c.mouseSensitivity >= MinMouseSensitivity && c.mouseSensitivity <= MaxMouseSensitivity)
                return c.mouseSensitivity;
            if (PlayerPrefs.HasKey(SensPrefsKey))
                return Mathf.Clamp(PlayerPrefs.GetFloat(SensPrefsKey, DefaultMouseSensitivity), MinMouseSensitivity, MaxMouseSensitivity);
            return DefaultMouseSensitivity;
        }

        public static void SetMouseSensitivity(float sens)
        {
            float clamped = Mathf.Clamp(sens, MinMouseSensitivity, MaxMouseSensitivity);
            JungleSaveContainer c = Load();
            if (c != null)
                c.mouseSensitivity = clamped;
            PlayerPrefs.SetFloat(SensPrefsKey, clamped);
            Save();
            SettingsChanged?.Invoke();
        }

        public static bool GetShowDebugHud()
        {
            JungleSaveContainer c = Load();
            if (PlayerPrefs.HasKey(DebugHudPrefsKey))
                return PlayerPrefs.GetInt(DebugHudPrefsKey, 0) != 0;
            return c != null && c.showDebugHud;
        }

        public static void SetShowDebugHud(bool show)
        {
            JungleSaveContainer c = Load();
            if (c != null)
                c.showDebugHud = show;
            PlayerPrefs.SetInt(DebugHudPrefsKey, show ? 1 : 0);
            Save();
            SettingsChanged?.Invoke();
        }

        public static bool GetImpactFlashesEnabled()
        {
            if (PlayerPrefs.HasKey(ImpactFlashesPrefsKey))
                return PlayerPrefs.GetInt(ImpactFlashesPrefsKey, 1) != 0;
            JungleSaveContainer c = Load();
            return c == null || c.version < 3 || c.impactFlashesEnabled;
        }

        public static void SetImpactFlashesEnabled(bool enabled)
        {
            JungleSaveContainer c = Load();
            if (c != null)
            {
                c.version = Mathf.Max(c.version, 3);
                c.impactFlashesEnabled = enabled;
            }
            PlayerPrefs.SetInt(ImpactFlashesPrefsKey, enabled ? 1 : 0);
            Save();
            SettingsChanged?.Invoke();
        }

        public static bool GetDynamicCameraRollEnabled()
        {
            if (PlayerPrefs.HasKey(DynamicCamRollPrefsKey))
                return PlayerPrefs.GetInt(DynamicCamRollPrefsKey, 1) != 0;
            JungleSaveContainer c = Load();
            return c == null || c.version < 3 || c.dynamicCameraRollEnabled;
        }

        public static void SetDynamicCameraRollEnabled(bool enabled)
        {
            JungleSaveContainer c = Load();
            if (c != null)
            {
                c.version = Mathf.Max(c.version, 3);
                c.dynamicCameraRollEnabled = enabled;
            }
            PlayerPrefs.SetInt(DynamicCamRollPrefsKey, enabled ? 1 : 0);
            Save();
            SettingsChanged?.Invoke();
        }

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, "jungle_momentum_save.json");

        public static JungleSaveContainer Load(bool forceReload = false)
        {
            if (_cached != null && !forceReload)
                return _cached;

            _cached = new JungleSaveContainer();

            string path = SaveFilePath;
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonUtility.FromJson<JungleSaveContainer>(json);
                    if (loaded != null && loaded.records != null)
                    {
                        _cached = loaded;
                        return _cached;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveDataManager] Failed reading JSON save: {ex.Message}");
                }
            }

            string prefsJson = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(prefsJson))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<JungleSaveContainer>(prefsJson);
                    if (loaded != null && loaded.records != null)
                    {
                        _cached = loaded;
                        return _cached;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveDataManager] Failed reading PlayerPrefs save: {ex.Message}");
                }
            }

            return _cached;
        }

        public static CharacterProgressRecord GetOrCreateRecord(string characterId, string routeId)
        {
            JungleSaveContainer container = Load();
            string normChar = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            string normRoute = string.IsNullOrEmpty(routeId) ? "cascading-temple-chutes" : routeId.ToLowerInvariant();

            for (int i = 0; i < container.records.Count; i++)
            {
                CharacterProgressRecord r = container.records[i];
                if (r != null && (string.Equals(r.characterId, normChar, StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(r.routeId, normRoute, StringComparison.OrdinalIgnoreCase)))
                {
                    return r;
                }
            }

            var created = new CharacterProgressRecord
            {
                characterId = normChar,
                routeId = normRoute
            };

            // Migrate legacy Phase 2 per-route JSON file if present
            string legacyPath = Path.Combine(Application.persistentDataPath, $"jm_record_{normRoute}.json");
            if (File.Exists(legacyPath))
            {
                try
                {
                    var legacy = JsonUtility.FromJson<RouteRecordData>(File.ReadAllText(legacyPath));
                    if (legacy != null && legacy.bestTimeMs > 0)
                    {
                        created.bestTimeMs = legacy.bestTimeMs;
                        created.bestSplitsMs = legacy.bestSplitsMs ?? Array.Empty<int>();
                        created.bestStyleScore = legacy.bestStyleScore;
                        created.bestRank = string.IsNullOrEmpty(legacy.bestRank) ? "C" : legacy.bestRank;
                        created.clearCount = 1;
                    }
                }
                catch
                {
                    // Ignore malformed legacy file
                }
            }

            container.records.Add(created);
            return created;
        }

        public static CharacterProgressRecord RecordRouteRun(
            string characterId,
            string routeId,
            int finalMs,
            int[] splitsMs,
            int styleScore,
            ChemistryRank rank,
            out bool isNewTimeRecord,
            StyleRank peakStyleRank = StyleRank.D)
        {
            CharacterProgressRecord rec = GetOrCreateRecord(characterId, routeId);
            isNewTimeRecord = rec.bestTimeMs <= 0 || finalMs < rec.bestTimeMs;
            if (isNewTimeRecord)
            {
                rec.bestTimeMs = finalMs;
                rec.bestSplitsMs = splitsMs != null ? (int[])splitsMs.Clone() : Array.Empty<int>();
            }

            if (styleScore > rec.bestStyleScore)
                rec.bestStyleScore = styleScore;

            if (ParseStyleRank(rec.bestStyleRank) < peakStyleRank || rec.clearCount == 0)
                rec.bestStyleRank = peakStyleRank.ToString();

            if (ParseRank(rec.bestRank) < rank || rec.clearCount == 0)
                rec.bestRank = rank.ToString();

            rec.clearCount++;
            Save();
            return rec;
        }

        public static CharacterProgressRecord RecordDateEnding(
            string characterId,
            string routeId,
            ChemistryRank rank,
            string endingId,
            string endingTitle,
            int hearts)
        {
            CharacterProgressRecord rec = GetOrCreateRecord(characterId, routeId);
            if (ParseRank(rec.bestRank) < rank)
                rec.bestRank = rank.ToString();

            if (hearts >= rec.bestHearts)
            {
                rec.bestHearts = Mathf.Clamp(hearts, 0, 3);
                rec.bestEndingId = endingId ?? string.Empty;
                rec.bestEndingTitle = endingTitle ?? string.Empty;
            }

            rec.dateCount++;
            Save();
            return rec;
        }

        public static int GetTotalHearts()
        {
            JungleSaveContainer container = Load();
            int sum = 0;
            for (int i = 0; i < container.records.Count; i++)
            {
                if (container.records[i] != null)
                    sum += Mathf.Clamp(container.records[i].bestHearts, 0, 3);
            }
            return sum;
        }

        public static void Save()
        {
            if (_cached == null) return;
            try
            {
                string json = JsonUtility.ToJson(_cached, true);
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(SaveFilePath, json);

                PlayerPrefs.SetString(PrefsKey, json);
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveDataManager] Failed saving JSON: {ex.Message}");
            }
        }

        public static ChemistryRank ParseRank(string s)
        {
            return Enum.TryParse(s, out ChemistryRank r) ? r : ChemistryRank.C;
        }

        public static StyleRank ParseStyleRank(string s)
        {
            return Enum.TryParse(s, out StyleRank r) ? r : StyleRank.D;
        }
    }
}
