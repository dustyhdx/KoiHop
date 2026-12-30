using System;
using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Player
{
    public struct SplitFlashData
    {
        public string Label;
        public int TimeMs;
        public bool HasDelta;
        public int DeltaMs; // negative = ahead of PB (green), positive = behind PB (red)
        public float RemainingSeconds;
    }

    /// <summary>
    /// Manages route runs: millisecond timer, 3 checkpoints + Finish Gate, Personal Best & split deltas,
    /// AGENTS.md §7 Style Scoring + SPEED CHAIN!, Chemistry Rank (C/B/A/S), and JSON/PlayerPrefs persistence.
    /// </summary>
    public class RouteRunManager : MonoBehaviour
    {
        [SerializeField] private JunglePlayerController player;
        [SerializeField] private ArenaGeometryProvider arenaProvider;
        [SerializeField] private RouteDefinition route = new RouteDefinition();
        [SerializeField] private bool practiceMode = false;

        private RouteRunState _runState = RouteRunState.Ready;
        private double _elapsedMs;
        private int _nextCheckpointIndex;
        private int[] _currentSplitsMs = Array.Empty<int>();
        private RouteRecordData _pbRecord;
        private bool _isNewRecord;
        private string _activeSectionName;

        // Style scoring state (AGENTS.md §7)
        private int _styleScore;
        private readonly Queue<float> _recentMoveTimes = new Queue<float>();
        private readonly Dictionary<string, float> _sourceCooldowns = new Dictionary<string, float>();
        private float _airStartSpeed;
        private bool _wasGrounded;
        private bool _airStrafeAwardedThisAirtime;
        private float _highSpeedAccumSec;
        private float _runClockSec;

        // HUD feeds
        private SplitFlashData _lastSplitFlash;
        private string _lastStyleFeed = string.Empty;
        private float _styleFeedTimer;

        public RouteDefinition Route => route;
        public RouteRunState RunState => _runState;
        public int ElapsedMs => Mathf.RoundToInt((float)_elapsedMs);
        public int BestTimeMs => _pbRecord != null ? _pbRecord.bestTimeMs : -1;
        public bool HasPb => _pbRecord != null && _pbRecord.bestTimeMs > 0;
        public bool IsNewRecord => _isNewRecord;
        public bool PracticeMode => practiceMode;
        public int NextCheckpointIndex => _nextCheckpointIndex;
        public int TotalCheckpoints => route != null && route.checkpoints != null ? route.checkpoints.Length : 0;
        public string ActiveSectionName => _activeSectionName;
        public int StyleScore => _styleScore;
        public int StyleTarget => route != null ? Mathf.Max(1, route.styleTarget) : 1200;
        public int ParTimeMs => route != null ? route.parTimeMs : 28000;
        public int[] CurrentSplitsMs => _currentSplitsMs;
        public int[] PbSplitsMs => _pbRecord != null ? _pbRecord.bestSplitsMs : Array.Empty<int>();
        public SplitFlashData LastSplitFlash => _lastSplitFlash;
        public string LastStyleFeed => _styleFeedTimer > 0f ? _lastStyleFeed : string.Empty;
        public float StyleFeedAlpha => Mathf.Clamp01(_styleFeedTimer / 0.35f);

        public ChemistryRank CurrentRank => EvaluateRank(_styleScore, ElapsedMs, route);

        public event Action<RouteRunManager> RunCompleted;

        public void Configure(JunglePlayerController controller, ArenaGeometryProvider provider, RouteDefinition definition)
        {
            player = controller;
            arenaProvider = provider;
            route = definition ?? new RouteDefinition();
        }

        private void Awake()
        {
            if (player == null)
                player = FindAnyObjectByType<JunglePlayerController>();
            if (arenaProvider == null)
                arenaProvider = FindAnyObjectByType<ArenaGeometryProvider>();

            LoadPersonalBest();
            ResetRun(resetPlayerPosition: false);
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.PhysicsStepped += OnPhysicsStepped;
                player.RestartRequested += OnRestartRequested;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.PhysicsStepped -= OnPhysicsStepped;
                player.RestartRequested -= OnRestartRequested;
            }
        }

        private void Update()
        {
            if (_lastSplitFlash.RemainingSeconds > 0f)
                _lastSplitFlash.RemainingSeconds = Mathf.Max(0f, _lastSplitFlash.RemainingSeconds - Time.unscaledDeltaTime);

            if (_styleFeedTimer > 0f)
                _styleFeedTimer = Mathf.Max(0f, _styleFeedTimer - Time.unscaledDeltaTime);
        }

        private void OnRestartRequested()
        {
            ResetRun(resetPlayerPosition: true);
        }

        public void ResetRun(bool resetPlayerPosition)
        {
            _runState = RouteRunState.Ready;
            _elapsedMs = 0.0;
            _nextCheckpointIndex = 0;
            _isNewRecord = false;
            int splitSlots = TotalCheckpoints + 1;
            _currentSplitsMs = new int[splitSlots];
            for (int i = 0; i < splitSlots; i++) _currentSplitsMs[i] = -1;

            _activeSectionName = route != null && !string.IsNullOrEmpty(route.startSectionName)
                ? route.startSectionName
                : "Section 1";

            _styleScore = 0;
            _recentMoveTimes.Clear();
            _sourceCooldowns.Clear();
            _wasGrounded = true;
            _airStartSpeed = 0f;
            _airStrafeAwardedThisAirtime = false;
            _highSpeedAccumSec = 0f;
            _runClockSec = 0f;
            _lastSplitFlash = default;
            _lastStyleFeed = string.Empty;
            _styleFeedTimer = 0f;

            if (resetPlayerPosition && player != null)
            {
                player.ResetToSpawn();
            }
        }

        private void OnPhysicsStepped(PlayerPhysicsState state, MovementEvents moveEvents, DualMassEvents dmEvents, float dt)
        {
            if (route == null) return;

            // Void fall check
            if (state.Position.y < route.voidKillY)
            {
                if (practiceMode && _nextCheckpointIndex > 0 && route.checkpoints != null && _nextCheckpointIndex <= route.checkpoints.Length)
                {
                    RouteCheckpointData lastCp = route.checkpoints[_nextCheckpointIndex - 1];
                    player.TeleportAndReset(lastCp.RespawnPosition, lastCp.RespawnYawDeg * Mathf.Deg2Rad);
                }
                else
                {
                    ResetRun(resetPlayerPosition: true);
                }
                return;
            }

            Vector3 centerPos = state.Position + Vector3.up * (state.CapsuleHeight * 0.5f);

            // Start timer when crossing Start Gate or moving >= 2.2m forward from spawn
            if (_runState == RouteRunState.Ready)
            {
                Vector3 spawnPos = arenaProvider != null ? arenaProvider.SpawnPosition : Vector3.zero;
                bool crossedStartGate = route.ContainsPoint(in route.startGate, centerPos);
                bool leftSpawnPad = Vector3.Distance(state.Position, spawnPos) > 2.2f;
                if (crossedStartGate || leftSpawnPad)
                {
                    _runState = RouteRunState.Running;
                }
            }

            if (_runState != RouteRunState.Running) return;

            _elapsedMs += dt * 1000.0;
            _runClockSec += dt;

            // --- Style Scoring (AGENTS.md §7) ---
            float horizSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);

            if (moveEvents.WallRunStarted)
            {
                string wallKey = $"wall_{Mathf.RoundToInt(state.Position.x / 3f)}_{Mathf.RoundToInt(state.Position.z / 8f)}";
                TryAwardMove(wallKey, 100, "WALL-RUN", 3.0f);
            }

            if (moveEvents.WallJumped)
            {
                string kickKey = $"kick_{Mathf.RoundToInt(state.Position.x / 3f)}_{Mathf.RoundToInt(state.Position.z / 8f)}";
                TryAwardMove(kickKey, 100, "WALL-KICK", 3.0f);
            }

            if (moveEvents.PoleSlingshot)
            {
                string poleKey = "pole_" + (state.LastPoleId ?? "any");
                TryAwardMove(poleKey, 150, "POLE SLINGSHOT", 3.0f);
            }

            if (dmEvents.SlamBounceTriggered)
            {
                AwardMove(250, "SLAM-BOUNCE!");
            }

            if (dmEvents.InertiaWhipTriggered)
            {
                AwardMove(250, "INERTIA WHIP!");
            }

            // +2 m/s air-strafe gain in one airtime -> +100
            if (_wasGrounded && !state.Grounded)
            {
                _airStartSpeed = horizSpeed;
                _airStrafeAwardedThisAirtime = false;
            }
            else if (!state.Grounded && !_airStrafeAwardedThisAirtime)
            {
                if (!moveEvents.PoleSlingshot && !moveEvents.LaunchPadTriggered &&
                    horizSpeed >= _airStartSpeed + 2.0f)
                {
                    _airStrafeAwardedThisAirtime = true;
                    AwardMove(100, "AIR-STRAFE +2");
                }
            }
            _wasGrounded = state.Grounded;

            // Each second > 18 m/s -> +50
            if (horizSpeed > 18.0f)
            {
                _highSpeedAccumSec += dt;
                if (_highSpeedAccumSec >= 1.0f)
                {
                    _highSpeedAccumSec -= 1.0f;
                    _styleScore += 50;
                    ShowStyleFeed("+50 OVERDRIVE (>18 m/s)");
                }
            }

            // --- Checkpoints (sequential 1..3, with generous high-altitude pole-launch ceiling & skip-recovery) ---
            if (route.checkpoints != null && _nextCheckpointIndex < route.checkpoints.Length)
            {
                int matchedIdx = -1;
                for (int i = _nextCheckpointIndex; i < route.checkpoints.Length; i++)
                {
                    if (ContainsGateWithAirCeiling(in route.checkpoints[i].TriggerCenter, in route.checkpoints[i].TriggerHalfExtents, centerPos, extraTopY: 18f))
                    {
                        matchedIdx = i;
                        break;
                    }
                }

                if (matchedIdx >= 0)
                {
                    int splitMs = ElapsedMs;
                    for (int k = _nextCheckpointIndex; k <= matchedIdx; k++)
                    {
                        RouteCheckpointData cp = route.checkpoints[k];
                        _currentSplitsMs[k] = splitMs;
                        if (k == matchedIdx)
                        {
                            TriggerSplitFlash(cp.Label, k, splitMs);
                            int deltaMs = _lastSplitFlash.HasDelta ? _lastSplitFlash.DeltaMs : 0;
                            GameplayAudioEvents.RaiseCheckpointReached(route.routeId, k, splitMs, deltaMs);
                            _activeSectionName = cp.SectionName;
                        }
                    }
                    _nextCheckpointIndex = matchedIdx + 1;
                }
            }

            // --- Finish Gate (generous upward ceiling so high pole launches never fly over, and auto-credits final CP if skipped) ---
            bool inFinishGate = ContainsGateWithAirCeiling(in route.finishGate.TriggerCenter, in route.finishGate.TriggerHalfExtents, centerPos, extraTopY: 16f);
            bool hasClearedMostCheckpoints = route.checkpoints == null || route.checkpoints.Length == 0 || _nextCheckpointIndex >= Mathf.Max(1, route.checkpoints.Length - 1);
            if (inFinishGate && hasClearedMostCheckpoints)
            {
                // Auto-credit any final skipped checkpoint split so splits array is always clean
                if (route.checkpoints != null && _nextCheckpointIndex < route.checkpoints.Length)
                {
                    int splitMs = ElapsedMs;
                    for (int k = _nextCheckpointIndex; k < route.checkpoints.Length; k++)
                        _currentSplitsMs[k] = splitMs;
                    _nextCheckpointIndex = route.checkpoints.Length;
                }
                CompleteRun();
            }
        }

        private static bool ContainsGateWithAirCeiling(in Vector3 center, in Vector3 halfExtents, Vector3 point, float extraTopY)
        {
            return Mathf.Abs(point.x - center.x) <= halfExtents.x &&
                   Mathf.Abs(point.z - center.z) <= halfExtents.z &&
                   point.y >= center.y - halfExtents.y &&
                   point.y <= center.y + halfExtents.y + extraTopY;
        }

        private void CompleteRun()
        {
            _runState = RouteRunState.Finished;
            int finalMs = ElapsedMs;
            int finishSlot = _currentSplitsMs.Length - 1;
            if (finishSlot >= 0) _currentSplitsMs[finishSlot] = finalMs;

            TriggerSplitFlash("FINISH", finishSlot, finalMs);

            ChemistryRank rank = CurrentRank;
            if (!practiceMode)
            {
                string charId = route != null && !string.IsNullOrEmpty(route.characterId) ? route.characterId : "solana";
                string routeId = route != null && !string.IsNullOrEmpty(route.routeId) ? route.routeId : "default";

                CharacterProgressRecord saved = SaveDataManager.RecordRouteRun(
                    charId,
                    routeId,
                    finalMs,
                    _currentSplitsMs,
                    _styleScore,
                    rank,
                    out bool beatTime);

                _isNewRecord = beatTime;
                _pbRecord = new RouteRecordData
                {
                    routeId = saved.routeId,
                    bestTimeMs = saved.bestTimeMs,
                    bestSplitsMs = saved.bestSplitsMs != null ? (int[])saved.bestSplitsMs.Clone() : Array.Empty<int>(),
                    bestStyleScore = saved.bestStyleScore,
                    bestRank = saved.bestRank
                };
            }

            GameplayAudioEvents.RaiseRouteFinished(
                route != null ? route.routeId : "default",
                rank,
                finalMs,
                _styleScore,
                _isNewRecord);

            RunCompleted?.Invoke(this);
        }

        private void TryAwardMove(string sourceKey, int points, string label, float cooldownSec)
        {
            if (_sourceCooldowns.TryGetValue(sourceKey, out float readyAt) && _runClockSec < readyAt)
                return;

            _sourceCooldowns[sourceKey] = _runClockSec + cooldownSec;
            AwardMove(points, label);
        }

        private void AwardMove(int points, string label)
        {
            _styleScore += points;
            string feed = $"+{points} {label}";

            // SPEED CHAIN!: 3 moves within 4 s adds +200
            while (_recentMoveTimes.Count > 0 && _runClockSec - _recentMoveTimes.Peek() > 4.0f)
                _recentMoveTimes.Dequeue();

            _recentMoveTimes.Enqueue(_runClockSec);
            if (_recentMoveTimes.Count >= 3)
            {
                _recentMoveTimes.Clear();
                _styleScore += 200;
                feed += "  |  +200 SPEED CHAIN!";
            }

            ShowStyleFeed(feed);
        }

        private void ShowStyleFeed(string text)
        {
            _lastStyleFeed = text;
            _styleFeedTimer = 1.8f;
        }

        private void TriggerSplitFlash(string label, int slotIndex, int splitMs)
        {
            bool hasDelta = _pbRecord != null &&
                            _pbRecord.bestSplitsMs != null &&
                            slotIndex >= 0 &&
                            slotIndex < _pbRecord.bestSplitsMs.Length &&
                            _pbRecord.bestSplitsMs[slotIndex] > 0;
            int deltaMs = hasDelta ? splitMs - _pbRecord.bestSplitsMs[slotIndex] : 0;

            _lastSplitFlash = new SplitFlashData
            {
                Label = label,
                TimeMs = splitMs,
                HasDelta = hasDelta,
                DeltaMs = deltaMs,
                RemainingSeconds = 2.8f
            };
        }

        public static ChemistryRank EvaluateRank(int styleScore, int elapsedMs, RouteDefinition def)
        {
            int target = def != null ? Mathf.Max(1, def.styleTarget) : 1200;
            int par = def != null ? def.parTimeMs : 28000;
            float ratio = (float)styleScore / target;

            if (styleScore >= target && elapsedMs <= par) return ChemistryRank.S;
            if (ratio >= 0.70f) return ChemistryRank.A;
            if (ratio >= 0.40f) return ChemistryRank.B;
            return ChemistryRank.C;
        }

        public static string FormatTimeMs(int totalMs)
        {
            if (totalMs < 0) return "--:--.---";
            int minutes = totalMs / 60000;
            int seconds = (totalMs % 60000) / 1000;
            int millis = totalMs % 1000;
            return $"{minutes:00}:{seconds:00}.{millis:000}";
        }

        public static string FormatDeltaMs(int deltaMs)
        {
            string sign = deltaMs <= 0 ? "-" : "+";
            int absMs = Mathf.Abs(deltaMs);
            float sec = absMs / 1000f;
            return $"{sign}{sec:0.000}s";
        }

        private void LoadPersonalBest()
        {
            string charId = route != null && !string.IsNullOrEmpty(route.characterId) ? route.characterId : "solana";
            string id = route != null && !string.IsNullOrEmpty(route.routeId) ? route.routeId : "default";
            CharacterProgressRecord rec = SaveDataManager.GetOrCreateRecord(charId, id);
            _pbRecord = new RouteRecordData
            {
                routeId = rec.routeId,
                bestTimeMs = rec.bestTimeMs,
                bestSplitsMs = rec.bestSplitsMs != null ? (int[])rec.bestSplitsMs.Clone() : Array.Empty<int>(),
                bestStyleScore = rec.bestStyleScore,
                bestRank = string.IsNullOrEmpty(rec.bestRank) ? "C" : rec.bestRank
            };
        }
    }
}
