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

        // DMC-style variety combo tracker (D -> C -> B -> A -> S -> SS -> SSS)
        private readonly StyleComboTracker _styleTracker = new StyleComboTracker(emitGlobalAudioEvents: true);
        private readonly Dictionary<string, float> _sourceCooldowns = new Dictionary<string, float>();
        private float _airStartSpeed;
        private float _airPeakHeadingChange;
        private Vector2 _airLaunchDir;
        private bool _wasGrounded;
        private bool _airCarveAwardedThisAirtime;
        private float _highSpeedAccumSec;
        private float _runClockSec;
        private float _lastCleanLandingTime = -10f;
        private float _lastSlideBoostTime = -10f;
        private int _fallOrRespawnCount;

        // HUD feeds
        private SplitFlashData _lastSplitFlash;
        private string _lastStyleFeed = string.Empty;
        private bool _lastStyleFeedWasStale;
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
        public StyleComboTracker StyleTracker => _styleTracker;
        public int StyleScore => _styleTracker.TotalStyleScore;
        public StyleRank CurrentStyleRank => _styleTracker.CurrentRank;
        public StyleRank PeakStyleRank => _styleTracker.PeakRank;
        public float StyleMeterValue => _styleTracker.MeterValue;
        public float StyleRankTierProgress01 => _styleTracker.RankTierProgress01;
        public int StyleComboCount => _styleTracker.ComboCount;
        public int StyleDistinctSkillCount => _styleTracker.DistinctSkillsInWindow;
        public float StyleVarietyMultiplier => _styleTracker.VarietyMultiplier;
        public bool LastStyleMoveStale => _styleTracker.LastMoveWasStale;
        public bool MeetsThreeStarStyleMastery => _styleTracker.MeetsThreeStarStyleMastery && StyleScore >= StyleTarget;
        public int FallOrRespawnCount => _fallOrRespawnCount;
        public bool HasZeroFalls => _fallOrRespawnCount == 0;
        public int MasteryStarsEarned => _styleTracker.EvaluateMasteryStars(ElapsedMs, route, _fallOrRespawnCount);
        public int StyleTarget => route != null ? Mathf.Max(1, route.styleTarget) : 2600;
        public int ParTimeMs => route != null ? route.parTimeMs : 62000;
        public int[] CurrentSplitsMs => _currentSplitsMs;
        public int[] PbSplitsMs => _pbRecord != null ? _pbRecord.bestSplitsMs : Array.Empty<int>();
        public SplitFlashData LastSplitFlash => _lastSplitFlash;
        public string LastStyleFeed => _styleFeedTimer > 0f ? _lastStyleFeed : string.Empty;
        public bool LastStyleFeedWasStale => _lastStyleFeedWasStale;
        public float StyleFeedAlpha => Mathf.Clamp01(_styleFeedTimer / 0.35f);

        public ChemistryRank CurrentRank => EvaluateRank(StyleScore, ElapsedMs, route, PeakStyleRank, _fallOrRespawnCount);

        public event Action<RouteRunManager> RunCompleted;
        public event Action<StyleSkillEventArgs> OnStyleSkillTriggered;
        public event Action<StyleRank, StyleRank, float> OnStyleRankChanged;
        public event Action<StyleRank, StyleRank, StyleDropReason> OnStyleDropped;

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
            _styleTracker.OnStyleSkillTriggered += HandleStyleSkillTriggered;
            _styleTracker.OnStyleRankChanged += HandleStyleRankChanged;
            _styleTracker.OnStyleDropped += HandleStyleDropped;
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.PhysicsStepped -= OnPhysicsStepped;
                player.RestartRequested -= OnRestartRequested;
            }
            _styleTracker.OnStyleSkillTriggered -= HandleStyleSkillTriggered;
            _styleTracker.OnStyleRankChanged -= HandleStyleRankChanged;
            _styleTracker.OnStyleDropped -= HandleStyleDropped;
        }

        private void HandleStyleSkillTriggered(StyleSkillEventArgs args)
        {
            OnStyleSkillTriggered?.Invoke(args);
        }

        private void HandleStyleRankChanged(StyleRank prev, StyleRank next, float meter)
        {
            OnStyleRankChanged?.Invoke(prev, next, meter);
        }

        private void HandleStyleDropped(StyleRank prev, StyleRank next, StyleDropReason reason)
        {
            OnStyleDropped?.Invoke(prev, next, reason);
            if (reason == StyleDropReason.FallOrRespawn)
                ShowStyleFeed($"STYLE DROP!  {prev} -> {next}", isStale: true);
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

            _styleTracker.Reset();
            _sourceCooldowns.Clear();
            _wasGrounded = true;
            _airStartSpeed = 0f;
            _airPeakHeadingChange = 0f;
            _airLaunchDir = Vector2.up;
            _airCarveAwardedThisAirtime = false;
            _highSpeedAccumSec = 0f;
            _runClockSec = 0f;
            _lastCleanLandingTime = -10f;
            _lastSlideBoostTime = -10f;
            _fallOrRespawnCount = 0;
            _lastSplitFlash = default;
            _lastStyleFeed = string.Empty;
            _lastStyleFeedWasStale = false;
            _styleFeedTimer = 0f;

            if (resetPlayerPosition && player != null)
            {
                player.ResetToSpawn();
            }
        }

        private void OnPhysicsStepped(PlayerPhysicsState state, MovementEvents moveEvents, DualMassEvents dmEvents, float dt)
        {
            if (route == null) return;

            // Void fall check: respawn cleanly at last checkpoint (or spawn) so players always finish
            // 1-minute courses and reach the Date Scene, while counting the fall against 3-Star / S-Rank!
            if (state.Position.y < route.voidKillY)
            {
                _styleTracker.NotifyFallOrRespawn();
                if (_runState == RouteRunState.Running)
                {
                    _fallOrRespawnCount++;
                    ShowStyleFeed($"CHECKPOINT RESPAWN (FALL #{_fallOrRespawnCount})  ·  [R] FOR S-RANK", isStale: true);
                }

                if (_nextCheckpointIndex > 0 && route.checkpoints != null && _nextCheckpointIndex <= route.checkpoints.Length)
                {
                    RouteCheckpointData lastCp = route.checkpoints[_nextCheckpointIndex - 1];
                    player.TeleportAndReset(lastCp.RespawnPosition, lastCp.RespawnYawDeg * Mathf.Deg2Rad);
                }
                else
                {
                    player.ResetToSpawn();
                    if (_runState == RouteRunState.Ready)
                        ResetRun(resetPlayerPosition: false);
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

            // --- DMC-Style Variety Combo System ---
            float horizSpeed = KinetaPhysics.HorizontalSpeed(state.Velocity);
            _styleTracker.Step(dt, horizSpeed);

            if (moveEvents.WallRunStarted)
            {
                string wallKey = $"wall_{Mathf.RoundToInt(state.Position.x / 3f)}_{Mathf.RoundToInt(state.Position.z / 8f)}";
                TryTriggerSkillWithCooldown(wallKey, StyleSkillKind.WallRun, 2.5f);
            }

            if (moveEvents.WallJumped)
            {
                string kickKey = $"kick_{Mathf.RoundToInt(state.Position.x / 3f)}_{Mathf.RoundToInt(state.Position.z / 8f)}";
                TryTriggerSkillWithCooldown(kickKey, StyleSkillKind.WallKick, 2.0f);
            }

            if (moveEvents.PoleSlingshot)
            {
                string poleKey = "pole_" + (state.LastPoleId ?? "any");
                TryTriggerSkillWithCooldown(poleKey, StyleSkillKind.SpeedPole, 2.5f);
            }

            if (moveEvents.SlideStarted && horizSpeed >= KinetaPhysics.SlideEntryMinSpeed && (_runClockSec - _lastSlideBoostTime) >= 0.75f)
            {
                _lastSlideBoostTime = _runClockSec;
                TriggerSkillAndFeed(StyleSkillKind.SlideBoost);
            }

            if (dmEvents.SlamBounceTriggered)
            {
                TriggerSkillAndFeed(StyleSkillKind.SlamBounce);
            }

            if (dmEvents.InertiaWhipTriggered)
            {
                TriggerSkillAndFeed(StyleSkillKind.InertiaWhip);
            }

            // Clean Landing: high-momentum touchdown (into slide or smooth run) without Slam-Bounce on same tick
            if (moveEvents.Landed && !dmEvents.SlamBounceTriggered &&
                horizSpeed >= 9.5f && moveEvents.ImpactSpeed >= 5.0f &&
                (_runClockSec - _lastCleanLandingTime) >= 1.25f)
            {
                _lastCleanLandingTime = _runClockSec;
                TriggerSkillAndFeed(StyleSkillKind.CleanLanding);
            }

            // Air Carve: +1.8 m/s air-strafe gain OR decisive mid-air directional carve at speed once per airtime
            if (_wasGrounded && !state.Grounded)
            {
                _airStartSpeed = horizSpeed;
                _airPeakHeadingChange = 0f;
                _airLaunchDir = horizSpeed > 0.5f
                    ? new Vector2(state.Velocity.x / horizSpeed, state.Velocity.z / horizSpeed)
                    : new Vector2(Mathf.Sin(state.Yaw), Mathf.Cos(state.Yaw));
                _airCarveAwardedThisAirtime = false;
            }
            else if (!state.Grounded && !_airCarveAwardedThisAirtime)
            {
                if (!moveEvents.PoleSlingshot && !moveEvents.LaunchPadTriggered)
                {
                    bool gainedSpeed = horizSpeed >= _airStartSpeed + 1.8f;
                    bool carvedTurn = false;
                    if (horizSpeed >= 10.5f)
                    {
                        Vector2 curDir = new Vector2(state.Velocity.x / horizSpeed, state.Velocity.z / horizSpeed);
                        float dot = Mathf.Clamp(Vector2.Dot(_airLaunchDir, curDir), -1f, 1f);
                        float deg = Mathf.Acos(dot) * Mathf.Rad2Deg;
                        if (deg > _airPeakHeadingChange) _airPeakHeadingChange = deg;
                        carvedTurn = _airPeakHeadingChange >= 28f;
                    }

                    if (gainedSpeed || carvedTurn)
                    {
                        _airCarveAwardedThisAirtime = true;
                        TriggerSkillAndFeed(StyleSkillKind.AirCarve);
                    }
                }
            }
            _wasGrounded = state.Grounded;

            // Each second > 18 m/s -> +50 Overdrive bonus + minor combo hold grace
            if (horizSpeed > 18.0f)
            {
                _highSpeedAccumSec += dt;
                if (_highSpeedAccumSec >= 1.0f)
                {
                    _highSpeedAccumSec -= 1.0f;
                    _styleTracker.AddOverdriveBonus(50);
                    ShowStyleFeed("+50 OVERDRIVE (>18 m/s)", isStale: false);
                }
            }

            // --- Checkpoints (sequential 1..N, with generous high-altitude pole-launch ceiling & skip-recovery) ---
            if (route.checkpoints != null && _nextCheckpointIndex < route.checkpoints.Length)
            {
                int matchedIdx = -1;
                for (int i = _nextCheckpointIndex; i < route.checkpoints.Length; i++)
                {
                    if (ContainsGateWithAirCeiling(in route.checkpoints[i].TriggerCenter, in route.checkpoints[i].TriggerHalfExtents, route.checkpoints[i].TriggerYawDeg, centerPos, extraTopY: 18f))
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
            bool inFinishGate = ContainsGateWithAirCeiling(in route.finishGate.TriggerCenter, in route.finishGate.TriggerHalfExtents, route.finishGate.TriggerYawDeg, centerPos, extraTopY: 16f);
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

        private static bool ContainsGateWithAirCeiling(in Vector3 center, in Vector3 halfExtents, float yawDeg, Vector3 point, float extraTopY)
        {
            float dx = point.x - center.x;
            float dz = point.z - center.z;
            if (Mathf.Abs(yawDeg) >= 0.001f)
            {
                float rad = yawDeg * Mathf.Deg2Rad;
                float cosY = Mathf.Cos(rad);
                float sinY = Mathf.Sin(rad);
                float lx = dx * cosY - dz * sinY;
                float lz = dx * sinY + dz * cosY;
                dx = lx;
                dz = lz;
            }
            return Mathf.Abs(dx) <= halfExtents.x &&
                   Mathf.Abs(dz) <= halfExtents.z &&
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
                    StyleScore,
                    rank,
                    out bool beatTime,
                    PeakStyleRank);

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
                StyleScore,
                _isNewRecord);

            RunCompleted?.Invoke(this);
        }

        private void TryTriggerSkillWithCooldown(string sourceKey, StyleSkillKind skill, float cooldownSec)
        {
            if (_sourceCooldowns.TryGetValue(sourceKey, out float readyAt) && _runClockSec < readyAt)
                return;

            _sourceCooldowns[sourceKey] = _runClockSec + cooldownSec;
            TriggerSkillAndFeed(skill);
        }

        private void TriggerSkillAndFeed(StyleSkillKind skill)
        {
            StyleSkillEventArgs ev = _styleTracker.TriggerSkill(skill);
            string feed;
            if (ev.IsStale)
            {
                feed = ev.AwardedPoints > 0
                    ? $"+{ev.AwardedPoints} {ev.SkillLabel}  [STALE {Mathf.RoundToInt(ev.StaleFactor * 100f)}%]"
                    : $"{ev.SkillLabel}  [STALE! MIX IT UP]";
            }
            else
            {
                string multTag = ev.VarietyMultiplier > 1.01f ? $"  x{ev.VarietyMultiplier:0.00} VARIETY" : string.Empty;
                feed = $"+{ev.AwardedPoints} {ev.SkillLabel}{multTag}";
            }

            ShowStyleFeed(feed, ev.IsStale);
        }

        private void ShowStyleFeed(string text, bool isStale = false)
        {
            _lastStyleFeed = text;
            _lastStyleFeedWasStale = isStale;
            _styleFeedTimer = 1.9f;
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

        public static ChemistryRank EvaluateRank(
            int styleScore,
            int elapsedMs,
            RouteDefinition def,
            StyleRank peakStyleRank = StyleRank.D,
            int fallOrRespawnCount = 0)
        {
            int target = def != null ? Mathf.Max(1, def.styleTarget) : 2600;
            int par = def != null ? def.parTimeMs : 62000;
            int twoStarMs = def != null ? def.EffectiveTwoStarTimeMs : 88000;
            StyleRank minThreeStarRank = def != null ? def.threeStarMinPeakStyleRank : StyleRank.S;
            bool requireZeroFalls = def == null || def.threeStarRequiresZeroFalls;

            float ratio = (float)styleScore / target;
            bool underPar = elapsedMs > 0 && elapsedMs <= par;
            bool underTwoStar = elapsedMs > 0 && elapsedMs <= twoStarMs;
            bool zeroFallsOk = !requireZeroFalls || fallOrRespawnCount == 0;

            // Strict 3-Star / S-Rank: tight par time + Style score target + Style rank >= S + zero falls/respawns
            if (underPar && styleScore >= target && peakStyleRank >= minThreeStarRank && zeroFallsOk)
                return ChemistryRank.S;

            // Fair 2-Star / A-Rank: solid pace + good style (or under par with decent style / minor fall)
            if ((underTwoStar && (ratio >= 0.60f || peakStyleRank >= StyleRank.A)) ||
                (underPar && ratio >= 0.45f))
                return ChemistryRank.A;

            // Fair 1-Star / B-Rank or C-Rank: finishing always unlocks the Date Scene
            if (ratio >= 0.35f || peakStyleRank >= StyleRank.B || underTwoStar)
                return ChemistryRank.B;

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
