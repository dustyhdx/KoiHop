using System;
using System.Collections.Generic;
using UnityEngine;

namespace JungleMomentum.Data
{
    public enum StyleSkillKind
    {
        SlamBounce,
        InertiaWhip,
        SlideBoost,
        WallRun,
        WallKick,
        SpeedPole,
        AirCarve,
        CleanLanding
    }

    public enum StyleRank
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4,
        SS = 5,
        SSS = 6
    }

    public enum StyleDropReason
    {
        Decay,
        FallOrRespawn,
        Reset
    }

    public struct StyleSkillEventArgs
    {
        public StyleSkillKind Skill;
        public string SkillLabel;
        public int BasePoints;
        public int AwardedPoints;
        public float VarietyMultiplier;
        public float StaleFactor;
        public bool IsStale;
        public int ComboCount;
        public int DistinctSkillsInWindow;
        public StyleRank Rank;
        public float MeterValue;
        public int TotalStyleScore;
    }

    /// <summary>
    /// Momentum-driven Devil May Cry-style variety combo meter (D -> C -> B -> A -> S -> SS -> SSS).
    /// Tracks a short rolling buffer of recent skills: chaining distinct moves multiplies Style gain
    /// and sustains the rank timer, while repeating the same move back-to-back incurs a stale penalty
    /// and stalls rank progression until other moves are woven in.
    /// Completely silent (zero AudioSources) — emits clean FMOD-ready C# events.
    /// </summary>
    public class StyleComboTracker
    {
        public const int HistoryBufferCapacity = 6;
        public const float HistoryWindowSeconds = 10.0f;
        public const float MaxMeterValue = 2100.0f;

        public static readonly float[] RankThresholds =
        {
            0f,     // D
            200f,   // C
            450f,   // B
            750f,   // A
            1100f,  // S
            1450f,  // SS
            1800f   // SSS
        };

        private static readonly float[] RankDecayRates =
        {
            26f,    // D
            42f,    // C
            60f,    // B
            82f,    // A
            108f,   // S
            138f,   // SS
            175f    // SSS
        };

        private struct SkillHistoryEntry
        {
            public StyleSkillKind Skill;
            public float Timestamp;
        }

        private readonly List<SkillHistoryEntry> _history = new List<SkillHistoryEntry>(HistoryBufferCapacity + 1);
        private readonly HashSet<StyleSkillKind> _distinctScratch = new HashSet<StyleSkillKind>();
        private readonly bool _emitGlobalAudioEvents;

        private float _clockSec;
        private float _meter;
        private float _holdTimer;
        private int _totalStyleScore;
        private int _comboCount;
        private int _distinctInWindow;
        private float _lastVarietyMultiplier = 1f;
        private float _lastStaleFactor = 1f;
        private bool _lastMoveStale;
        private StyleRank _currentRank = StyleRank.D;
        private StyleRank _peakRank = StyleRank.D;

        private bool _hasLastSkill;
        private StyleSkillKind _lastSkill;
        private int _consecutiveSameCount;

        public float MeterValue => _meter;
        public int TotalStyleScore => _totalStyleScore;
        public StyleRank CurrentRank => _currentRank;
        public StyleRank PeakRank => _peakRank;
        public int ComboCount => _comboCount;
        public int DistinctSkillsInWindow => _distinctInWindow;
        public float VarietyMultiplier => _lastVarietyMultiplier;
        public float LastStaleFactor => _lastStaleFactor;
        public bool LastMoveWasStale => _lastMoveStale;
        public float HoldTimerRemaining => _holdTimer;
        public bool MeetsThreeStarStyleMastery => _peakRank >= StyleRank.S;

        /// <summary>
        /// Normalized 0..1 fill within the active rank tier (used for the HUD meter bar).
        /// </summary>
        public float RankTierProgress01
        {
            get
            {
                int idx = (int)_currentRank;
                float floor = RankThresholds[idx];
                float ceil = idx < RankThresholds.Length - 1 ? RankThresholds[idx + 1] : MaxMeterValue;
                return Mathf.Clamp01((_meter - floor) / Mathf.Max(1f, ceil - floor));
            }
        }

        public event Action<StyleSkillEventArgs> OnStyleSkillTriggered;
        public event Action<StyleRank, StyleRank, float> OnStyleRankChanged;
        public event Action<StyleRank, StyleRank, StyleDropReason> OnStyleDropped;

        public StyleComboTracker(bool emitGlobalAudioEvents = true)
        {
            _emitGlobalAudioEvents = emitGlobalAudioEvents;
        }

        public void Reset()
        {
            StyleRank prev = _currentRank;
            _history.Clear();
            _clockSec = 0f;
            _meter = 0f;
            _holdTimer = 0f;
            _totalStyleScore = 0;
            _comboCount = 0;
            _distinctInWindow = 0;
            _lastVarietyMultiplier = 1f;
            _lastStaleFactor = 1f;
            _lastMoveStale = false;
            _currentRank = StyleRank.D;
            _peakRank = StyleRank.D;
            _hasLastSkill = false;
            _consecutiveSameCount = 0;

            if (prev != StyleRank.D)
            {
                RaiseDropped(prev, StyleRank.D, StyleDropReason.Reset);
                RaiseRankChanged(prev, StyleRank.D, 0f);
            }
        }

        public StyleSkillEventArgs TriggerSkill(StyleSkillKind skill, int basePointsOverride = -1)
        {
            PruneExpiredHistory();

            int basePoints = basePointsOverride > 0 ? basePointsOverride : GetDefaultBasePoints(skill);
            bool isImmediateRepeat = _hasLastSkill && _lastSkill == skill && _history.Count > 0;

            if (isImmediateRepeat)
                _consecutiveSameCount++;
            else
                _consecutiveSameCount = 0;

            int priorInWindow = 0;
            for (int i = 0; i < _history.Count; i++)
            {
                if (_history[i].Skill == skill)
                    priorInWindow++;
            }

            float staleFactor = ComputeStaleFactor(_consecutiveSameCount, priorInWindow);
            bool isStale = _consecutiveSameCount > 0 || staleFactor < 0.7f;

            // Push into rolling history buffer
            if (_history.Count >= HistoryBufferCapacity)
                _history.RemoveAt(0);
            _history.Add(new SkillHistoryEntry { Skill = skill, Timestamp = _clockSec });

            _distinctInWindow = CountDistinctInHistory();

            // Fresh transitions between distinct skills scale Style gain & hold timer high
            float varietyMult = _consecutiveSameCount == 0
                ? 1.0f + 0.25f * Mathf.Max(0, _distinctInWindow - 1)
                : 1.0f;

            int awarded = Mathf.RoundToInt(basePoints * varietyMult * staleFactor);

            if (_consecutiveSameCount == 0)
            {
                _comboCount++;
                _holdTimer = Mathf.Max(_holdTimer, Mathf.Lerp(2.3f, 3.8f, Mathf.Clamp01((_distinctInWindow - 1) / 5f)));
            }
            else if (_consecutiveSameCount == 1)
            {
                // First repeat gives tiny grace only; further repeats give zero hold extension
                _holdTimer = Mathf.Max(_holdTimer, 0.30f);
            }

            _hasLastSkill = true;
            _lastSkill = skill;
            _lastVarietyMultiplier = varietyMult;
            _lastStaleFactor = staleFactor;
            _lastMoveStale = isStale;

            StyleRank prevRank = _currentRank;

            if (awarded > 0)
            {
                _totalStyleScore += awarded;
                float nextMeter = Mathf.Min(MaxMeterValue, _meter + awarded);

                // Anti-spam ceiling: repeating a single skill type with zero variety stalls below B rank
                if (_distinctInWindow <= 1)
                {
                    float singleMoveCap = RankThresholds[(int)StyleRank.B] - 15f;
                    nextMeter = Mathf.Min(nextMeter, singleMoveCap);
                }

                _meter = nextMeter;
            }

            _currentRank = EvaluateRankForMeter(_meter);
            if (_currentRank > _peakRank)
                _peakRank = _currentRank;

            var args = new StyleSkillEventArgs
            {
                Skill = skill,
                SkillLabel = GetSkillLabel(skill),
                BasePoints = basePoints,
                AwardedPoints = awarded,
                VarietyMultiplier = varietyMult,
                StaleFactor = staleFactor,
                IsStale = isStale,
                ComboCount = _comboCount,
                DistinctSkillsInWindow = _distinctInWindow,
                Rank = _currentRank,
                MeterValue = _meter,
                TotalStyleScore = _totalStyleScore
            };

            OnStyleSkillTriggered?.Invoke(args);
            if (_emitGlobalAudioEvents)
                GameplayAudioEvents.RaiseStyleSkillTriggered(args);

            if (_currentRank != prevRank)
                RaiseRankChanged(prevRank, _currentRank, _meter);

            return args;
        }

        /// <summary>
        /// Advances time decay when idling or coasting without tech.
        /// Maintaining high momentum (>18 m/s) slows decay so players can link features smoothly.
        /// </summary>
        public void Step(float dt, float horizontalSpeed)
        {
            if (dt <= 0f) return;
            _clockSec += dt;
            PruneExpiredHistory();
            _distinctInWindow = CountDistinctInHistory();

            if (_holdTimer > 0f)
            {
                _holdTimer = Mathf.Max(0f, _holdTimer - dt);
                return;
            }

            if (_meter <= 0f)
                return;

            StyleRank prevRank = _currentRank;
            float baseDecay = RankDecayRates[(int)_currentRank];

            // Momentum-driven decay modulation: fast coasting slows decay, idling accelerates decay
            float speedFactor;
            if (horizontalSpeed >= 18.0f)
                speedFactor = 0.55f;
            else if (horizontalSpeed >= 8.0f)
                speedFactor = Mathf.Lerp(1.0f, 0.55f, (horizontalSpeed - 8.0f) / 10.0f);
            else if (horizontalSpeed >= 4.0f)
                speedFactor = Mathf.Lerp(1.35f, 1.0f, (horizontalSpeed - 4.0f) / 4.0f);
            else
                speedFactor = 1.45f;

            _meter = Mathf.Max(0f, _meter - baseDecay * speedFactor * dt);
            _currentRank = EvaluateRankForMeter(_meter);

            if (_meter <= 0.01f)
            {
                _meter = 0f;
                _comboCount = 0;
                _consecutiveSameCount = 0;
                _hasLastSkill = false;
            }

            if (_currentRank < prevRank)
            {
                RaiseDropped(prevRank, _currentRank, StyleDropReason.Decay);
                RaiseRankChanged(prevRank, _currentRank, _meter);
            }
        }

        /// <summary>
        /// Adds passive high-speed overdrive style points (>18 m/s) without allowing pure coasting to cheese SSS.
        /// </summary>
        public void AddOverdriveBonus(int points)
        {
            if (points <= 0) return;
            _totalStyleScore += points;
            if (_meter > 0f)
                _holdTimer = Mathf.Max(_holdTimer, 0.35f);
        }

        /// <summary>
        /// Sharp Style drop when falling into the void or respawning.
        /// Drops at least 2 rank tiers, clears active combo history, and fires OnStyleDropped.
        /// </summary>
        public void NotifyFallOrRespawn()
        {
            StyleRank prevRank = _currentRank;
            bool hadProgress = _meter > 0.01f || prevRank > StyleRank.D || _comboCount > 0;

            int targetRankIdx = Mathf.Max(0, (int)prevRank - 2);
            float droppedMeter = targetRankIdx == 0
                ? 0f
                : Mathf.Min(_meter * 0.30f, RankThresholds[targetRankIdx] + 25f);

            _meter = droppedMeter;
            _holdTimer = 0f;
            _comboCount = 0;
            _consecutiveSameCount = 0;
            _hasLastSkill = false;
            _history.Clear();
            _distinctInWindow = 0;
            _lastVarietyMultiplier = 1f;
            _lastStaleFactor = 1f;
            _lastMoveStale = false;
            _currentRank = EvaluateRankForMeter(_meter);

            if (hadProgress)
            {
                RaiseDropped(prevRank, _currentRank, StyleDropReason.FallOrRespawn);
                if (_currentRank != prevRank)
                    RaiseRankChanged(prevRank, _currentRank, _meter);
            }
        }

        public int EvaluateMasteryStars(int elapsedMs, RouteDefinition route, int fallOrRespawnCount = 0)
        {
            int parMs = route != null ? route.parTimeMs : 62000;
            int twoStarMs = route != null ? route.EffectiveTwoStarTimeMs : 88000;
            int targetScore = route != null ? Mathf.Max(1, route.styleTarget) : 2600;
            StyleRank minThreeStarRank = route != null ? route.threeStarMinPeakStyleRank : StyleRank.S;
            bool requireZeroFalls = route == null || route.threeStarRequiresZeroFalls;

            bool underPar = elapsedMs > 0 && elapsedMs <= parMs;
            bool underTwoStar = elapsedMs > 0 && elapsedMs <= twoStarMs;
            bool hitStyleMastery = _peakRank >= minThreeStarRank && _totalStyleScore >= targetScore;
            bool zeroFallsOk = !requireZeroFalls || fallOrRespawnCount == 0;

            // Strict 3-Star / S-Rank Mastery: tight par time + DMC Style rank & score target + zero falls/respawns
            if (underPar && hitStyleMastery && zeroFallsOk)
                return 3;

            // Fair 2-Star completion: solid pace OR strong Style performance (even with a fall or slight miss)
            bool hitTwoStarStyle = _peakRank >= StyleRank.A || _totalStyleScore >= Mathf.RoundToInt(targetScore * 0.60f);
            if ((underTwoStar && hitTwoStarStyle) || (underPar && _totalStyleScore >= Mathf.RoundToInt(targetScore * 0.45f)))
                return 2;

            // Fair 1-Star completion: finishing always earns at least 1 star and unlocks the Date Scene
            return 1;
        }

        public static StyleRank EvaluateRankForMeter(float meter)
        {
            for (int i = RankThresholds.Length - 1; i >= 0; i--)
            {
                if (meter >= RankThresholds[i])
                    return (StyleRank)i;
            }
            return StyleRank.D;
        }

        public static int GetDefaultBasePoints(StyleSkillKind skill)
        {
            return skill switch
            {
                StyleSkillKind.SlamBounce => 250,
                StyleSkillKind.InertiaWhip => 250,
                StyleSkillKind.SpeedPole => 175,
                StyleSkillKind.WallKick => 145,
                StyleSkillKind.WallRun => 125,
                StyleSkillKind.SlideBoost => 120,
                StyleSkillKind.AirCarve => 120,
                StyleSkillKind.CleanLanding => 100,
                _ => 100
            };
        }

        public static string GetSkillLabel(StyleSkillKind skill)
        {
            return skill switch
            {
                StyleSkillKind.SlamBounce => "SLAM-BOUNCE",
                StyleSkillKind.InertiaWhip => "INERTIA WHIP",
                StyleSkillKind.SlideBoost => "SLIDE BOOST",
                StyleSkillKind.WallRun => "WALL-RUN",
                StyleSkillKind.WallKick => "WALL-KICK",
                StyleSkillKind.SpeedPole => "SPEED POLE",
                StyleSkillKind.AirCarve => "AIR CARVE",
                StyleSkillKind.CleanLanding => "CLEAN LANDING",
                _ => "STYLE"
            };
        }

        public static string GetRankTitle(StyleRank rank)
        {
            return rank switch
            {
                StyleRank.SSS => "SMOKIN' SEXY STYLE!",
                StyleRank.SS => "SUPER STYLISH!",
                StyleRank.S => "STYLISH!",
                StyleRank.A => "APEX FLOW",
                StyleRank.B => "BREEZY",
                StyleRank.C => "CRUISE",
                _ => "DRIFTING"
            };
        }

        private static float ComputeStaleFactor(int consecutiveSame, int priorInWindow)
        {
            if (consecutiveSame == 1) return 0.32f;
            if (consecutiveSame == 2) return 0.10f;
            if (consecutiveSame >= 3) return 0.00f;

            if (priorInWindow == 0) return 1.00f;
            if (priorInWindow == 1) return 0.85f;
            return 0.62f;
        }

        private void PruneExpiredHistory()
        {
            while (_history.Count > 0 && (_clockSec - _history[0].Timestamp) > HistoryWindowSeconds)
                _history.RemoveAt(0);
        }

        private int CountDistinctInHistory()
        {
            _distinctScratch.Clear();
            for (int i = 0; i < _history.Count; i++)
                _distinctScratch.Add(_history[i].Skill);
            return _distinctScratch.Count;
        }

        private void RaiseRankChanged(StyleRank prev, StyleRank next, float meter)
        {
            OnStyleRankChanged?.Invoke(prev, next, meter);
            if (_emitGlobalAudioEvents)
                GameplayAudioEvents.RaiseStyleRankChanged(prev, next, meter);
        }

        private void RaiseDropped(StyleRank prev, StyleRank next, StyleDropReason reason)
        {
            OnStyleDropped?.Invoke(prev, next, reason);
            if (_emitGlobalAudioEvents)
                GameplayAudioEvents.RaiseStyleDropped(prev, next, reason);
        }
    }
}
