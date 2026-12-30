using System;
using UnityEngine;
using JungleMomentum.Player;

namespace JungleMomentum.Data
{
    [Serializable]
    public struct DateDialogueBeat
    {
        public string Speaker;
        public string Line;
        public VrmExpressionMood Mood;
        public float ExpressionWeight;

        public DateDialogueBeat(string speaker, string line, VrmExpressionMood mood, float expressionWeight)
        {
            Speaker = speaker;
            Line = line;
            Mood = mood;
            ExpressionWeight = expressionWeight;
        }
    }

    [Serializable]
    public struct DateChoiceOption
    {
        public string Label;
        public string SubLabel;
        public int Quality; // +1 = Great, 0 = Warm/Neutral, -1 = Bad

        public DateChoiceOption(string label, string subLabel, int quality)
        {
            Label = label;
            SubLabel = subLabel;
            Quality = quality;
        }
    }

    [Serializable]
    public struct DateEndingDefinition
    {
        public string EndingId;
        public string Title;
        public string Subtitle;
        public int Hearts;
        public DateDialogueBeat[] Beats;
    }

    /// <summary>
    /// Complete Visual Novel dialogue script for Solana (adult kuudere nun — calm, stoic, deadpan spiritual
    /// reverence for 30 m/s parkour, subtle restrained expressions) with 4 rank openers, 3 choices, and 3 endings.
    /// </summary>
    public static class DateDialogueData
    {
        public const string EndingSRankSoulmate = "s-rank-soulmate";
        public const string EndingSunsetCanopy = "sunset-canopy-hangout";
        public const string EndingWipeoutCrash = "wipeout-crash-landing";

        public static DateDialogueBeat[] GetSolanaRankOpener(ChemistryRank rank, int elapsedMs, int styleScore)
        {
            string timeText = FormatTime(elapsedMs);
            return rank switch
            {
                ChemistryRank.S => new[]
                {
                    new DateDialogueBeat(
                        "SOLANA",
                        $"...{timeText}. Style {styleScore}. I rarely witness kinetic discipline executed with such quiet precision.",
                        VrmExpressionMood.Neutral,
                        0.55f),
                    new DateDialogueBeat(
                        "SOLANA",
                        "Descending the temple chutes at thirty meters per second is meant to humble the spirit. Yet you made gravity look... cooperative.",
                        VrmExpressionMood.Happy,
                        0.46f)
                },
                ChemistryRank.A => new[]
                {
                    new DateDialogueBeat(
                        "SOLANA",
                        $"Finished in {timeText} with {styleScore} style. Respectable control on the sunlit chutes.",
                        VrmExpressionMood.Neutral,
                        0.60f),
                    new DateDialogueBeat(
                        "SOLANA",
                        "Your momentum barely wavered through the lower arch. I almost permitted myself an audible compliment.",
                        VrmExpressionMood.Happy,
                        0.36f)
                },
                ChemistryRank.B => new[]
                {
                    new DateDialogueBeat(
                        "SOLANA",
                        $"{timeText}. Your descent exhibited mild theological turbulence, yet you arrived upright.",
                        VrmExpressionMood.Neutral,
                        0.62f),
                    new DateDialogueBeat(
                        "SOLANA",
                        "With steadier Slam-Bounces off the golden ledges, the temple steps will yield far more speed.",
                        VrmExpressionMood.Surprised,
                        0.35f)
                },
                _ => new[]
                {
                    new DateDialogueBeat(
                        "SOLANA",
                        $"...{timeText}. You tested the structural integrity of nearly every moss ledge on the way down.",
                        VrmExpressionMood.Surprised,
                        0.48f),
                    new DateDialogueBeat(
                        "SOLANA",
                        "Still, endurance is its own form of penance. Catch your breath before my veil settles completely.",
                        VrmExpressionMood.Annoyed,
                        0.42f)
                }
            };
        }

        public static DateChoiceOption[] GetSolanaChoices()
        {
            return new[]
            {
                new DateChoiceOption(
                    "\"That final Slam-Bounce was pure poetry—running with you feels effortless.\"",
                    "SINCERE · DEVOTED",
                    +1),
                new DateChoiceOption(
                    "\"Want to watch the sunlight hit the lotus basin before our next descent?\"",
                    "CALM · WARM",
                    0),
                new DateChoiceOption(
                    "\"Honestly, I barely tried—I could clear those temple chutes blindfolded.\"",
                    "COCKY · RECKLESS",
                    -1)
            };
        }

        /// <summary>
        /// Exact AGENTS.md §7 ending mapping:
        /// - S + Great choice -> S-Rank Soulmate (3 hearts)
        /// - Bad choice OR Rank C -> Wipeout Crash Landing (1 heart)
        /// - All other combinations -> Sunset Canopy Hangout (2 hearts)
        /// </summary>
        public static DateEndingDefinition EvaluateSolanaEnding(ChemistryRank rank, int choiceQuality)
        {
            if (rank == ChemistryRank.S && choiceQuality > 0)
            {
                return new DateEndingDefinition
                {
                    EndingId = EndingSRankSoulmate,
                    Title = "S-Rank Soulmate",
                    Subtitle = "SOLANA · QUIET SANCTUARY PACT",
                    Hearts = 3,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "SOLANA",
                            "...Effortless. That is not a word I hear often from anyone trying to keep pace on my chutes.",
                            VrmExpressionMood.Surprised,
                            0.44f),
                        new DateDialogueBeat(
                            "SOLANA",
                            "Very well. Tomorrow at sunrise, the Cascading Temple Chutes are reserved for just the two of us. Do not be a millisecond late.",
                            VrmExpressionMood.Happy,
                            0.60f)
                    }
                };
            }

            if (choiceQuality < 0 || rank == ChemistryRank.C)
            {
                string firstLine = choiceQuality < 0
                    ? "Blindfolded. Truly, hubris travels faster than any downhill slide."
                    : "Your intentions are earnest, yet your landing posture still requires quiet reflection.";
                return new DateEndingDefinition
                {
                    EndingId = EndingWipeoutCrash,
                    Title = "Wipeout Crash Landing",
                    Subtitle = "SOLANA · TWELVE LAPS OF HUMILITY",
                    Hearts = 1,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "SOLANA",
                            firstLine,
                            VrmExpressionMood.Annoyed,
                            0.56f),
                        new DateDialogueBeat(
                            "SOLANA",
                            "Twelve laps of silent cadence drills around the courtyard—starting once you dust the temple moss off your shoulders.",
                            VrmExpressionMood.Neutral,
                            0.62f)
                    }
                };
            }

            return new DateEndingDefinition
            {
                EndingId = EndingSunsetCanopy,
                Title = "Sunset Canopy Hangout",
                Subtitle = "SOLANA · GOLDEN TERRACE RESPITE",
                Hearts = 2,
                Beats = new[]
                {
                    new DateDialogueBeat(
                        "SOLANA",
                        "A quiet pause beside the lotus terrace... yes. Even kinetic devotion benefits from stillness.",
                        VrmExpressionMood.Surprised,
                        0.36f),
                    new DateDialogueBeat(
                        "SOLANA",
                        "Sit here for a moment while the canopy turns gold. When the bells echo again, we will shave another second off your record.",
                        VrmExpressionMood.Happy,
                        0.45f)
                }
            };
        }

        private static string FormatTime(int totalMs)
        {
            if (totalMs < 0) return "--:--.---";
            int minutes = totalMs / 60000;
            int seconds = (totalMs % 60000) / 1000;
            int millis = totalMs % 1000;
            return $"{minutes:00}:{seconds:00}.{millis:000}";
        }
    }
}
