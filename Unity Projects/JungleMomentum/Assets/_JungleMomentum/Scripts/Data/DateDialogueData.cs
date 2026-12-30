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
    /// Session-scoped request allowing SmartphoneHud in JungleHub to jump directly into
    /// replaying an already-unlocked Date (Date 1 / 2 / 3) without affecting normal post-route Date runs.
    /// </summary>
    public struct PendingDateReplayRequest
    {
        public bool Active;
        public string CharacterId;
        public int DateNumber;
    }

    /// <summary>
    /// Complete Visual Novel dialogue scripts for all 4 playable adult characters:
    /// - Automatically loads rewritten plain-text dating scripts from Resources/Dialogue/{characterId}_dating_script.txt
    ///   via DatingScriptParser whenever present (e.g. Solana today, and Kora/Vexa/Lumi as soon as dropped in).
    /// - Cleanly falls back to built-in rank openers, choices, and endings whenever no .txt script exists yet.
    /// </summary>
    public static class DateDialogueData
    {
        public const string EndingSRankSoulmate = "s-rank-soulmate";
        public const string EndingSunsetCanopy = "sunset-canopy-hangout";
        public const string EndingWipeoutCrash = "wipeout-crash-landing";

        private static PendingDateReplayRequest _pendingReplay;

        public static void QueueHubDateReplay(string characterId, int dateNumber)
        {
            _pendingReplay = new PendingDateReplayRequest
            {
                Active = true,
                CharacterId = NormalizeId(characterId),
                DateNumber = Mathf.Clamp(dateNumber, 1, 3)
            };
        }

        public static bool TryConsumeHubDateReplay(string characterId, out int dateNumber)
        {
            if (_pendingReplay.Active &&
                string.Equals(_pendingReplay.CharacterId, NormalizeId(characterId), StringComparison.OrdinalIgnoreCase))
            {
                dateNumber = _pendingReplay.DateNumber;
                _pendingReplay = default;
                return true;
            }

            dateNumber = 0;
            return false;
        }

        public static void ClearHubDateReplay()
        {
            _pendingReplay = default;
        }

        public static bool TryGetScriptedCharacter(string characterId, out DatingCharacterScript script, bool forceReload = false)
        {
            return DatingScriptParser.TryGetScript(characterId, out script, forceReload);
        }

        public static bool HasScriptedDates(string characterId)
        {
            return DatingScriptParser.TryGetScript(characterId, out DatingCharacterScript s) &&
                   s != null && s.Dates != null && s.Dates.Count > 0;
        }

        public static DateScriptChapter GetNextScriptedDateForHearts(string characterId, int currentHearts)
        {
            if (DatingScriptParser.TryGetScript(characterId, out DatingCharacterScript s) && s != null)
                return s.GetDateForCurrentHearts(currentHearts);
            return null;
        }

        public static DateScriptChapter GetScriptedDateByNumber(string characterId, int dateNumber)
        {
            if (DatingScriptParser.TryGetScript(characterId, out DatingCharacterScript s) && s != null)
                return s.GetDateByNumber(dateNumber);
            return null;
        }

        public static string GetDisplayName(string characterId)
        {
            if (DatingScriptParser.TryGetScript(characterId, out DatingCharacterScript s) &&
                s != null && s.Profile != null && !string.IsNullOrWhiteSpace(s.Profile.Name))
            {
                return s.Profile.Name.ToUpperInvariant();
            }

            return NormalizeId(characterId) switch
            {
                "kora" => "KORA",
                "vexa" => "VEXA",
                "lumi" => "LUMI",
                _ => "SOLANA"
            };
        }

        public static Color GetAccentColor(string characterId)
        {
            return NormalizeId(characterId) switch
            {
                "kora" => new Color(0.00f, 0.90f, 1.00f, 1f), // #00E5FF Electric Cyan
                "vexa" => new Color(1.00f, 0.16f, 0.52f, 1f), // #FF2A85 Hot Magenta
                "lumi" => new Color(0.83f, 1.00f, 0.00f, 1f), // #D4FF00 Acid Lime
                _ => new Color(1.00f, 0.82f, 0.00f, 1f)       // #FFD000 Acid Gold
            };
        }

        public static DateDialogueBeat[] GetRankOpener(string characterId, ChemistryRank rank, int elapsedMs, int styleScore)
        {
            return NormalizeId(characterId) switch
            {
                "kora" => GetKoraRankOpener(rank, elapsedMs, styleScore),
                "vexa" => GetVexaRankOpener(rank, elapsedMs, styleScore),
                "lumi" => GetLumiRankOpener(rank, elapsedMs, styleScore),
                _ => GetSolanaRankOpener(rank, elapsedMs, styleScore)
            };
        }

        public static DateChoiceOption[] GetChoices(string characterId)
        {
            return NormalizeId(characterId) switch
            {
                "kora" => GetKoraChoices(),
                "vexa" => GetVexaChoices(),
                "lumi" => GetLumiChoices(),
                _ => GetSolanaChoices()
            };
        }

        public static DateEndingDefinition EvaluateEnding(string characterId, ChemistryRank rank, int choiceQuality)
        {
            return NormalizeId(characterId) switch
            {
                "kora" => EvaluateKoraEnding(rank, choiceQuality),
                "vexa" => EvaluateVexaEnding(rank, choiceQuality),
                "lumi" => EvaluateLumiEnding(rank, choiceQuality),
                _ => EvaluateSolanaEnding(rank, choiceQuality)
            };
        }

        // =========================================================================
        // SOLANA — KUUDERE NUN
        // =========================================================================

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

        // =========================================================================
        // KORA — AIRHEAD BAKADERE HALF-COW (deadpan, spacey, never panics)
        // =========================================================================

        public static DateDialogueBeat[] GetKoraRankOpener(ChemistryRank rank, int elapsedMs, int styleScore)
        {
            string timeText = FormatTime(elapsedMs);
            return rank switch
            {
                ChemistryRank.S => new[]
                {
                    new DateDialogueBeat(
                        "KORA",
                        $"Oh. {timeText} and {styleScore} style. Nice. I accidentally counted six clouds shaped like cheese wheels while we were airborne.",
                        VrmExpressionMood.Happy,
                        0.42f),
                    new DateDialogueBeat(
                        "KORA",
                        "My cowbell didn't even get dizzy on that last Inertia Whip. Honestly, that means you're officially pasture-grade aerodynamic.",
                        VrmExpressionMood.Neutral,
                        0.55f)
                },
                ChemistryRank.A => new[]
                {
                    new DateDialogueBeat(
                        "KORA",
                        $"Whoa, {timeText}. Style {styleScore}. I forgot gravity existed for about four seconds over the canopy gap, so that worked out.",
                        VrmExpressionMood.Happy,
                        0.36f),
                    new DateDialogueBeat(
                        "KORA",
                        "My horns caught a really nice crosswind. Do you think birds get jealous of good air-strafing, or are they just looking for snacks?",
                        VrmExpressionMood.Neutral,
                        0.50f)
                },
                ChemistryRank.B => new[]
                {
                    new DateDialogueBeat(
                        "KORA",
                        $"{timeText}. Solid jog. Somewhere around the second pole I tried to remember if I left my cereal bowl in the fridge or the microwave.",
                        VrmExpressionMood.Neutral,
                        0.58f),
                    new DateDialogueBeat(
                        "KORA",
                        "Next time, whip harder into the turns and the wind practically carries both of us like premium hay.",
                        VrmExpressionMood.Surprised,
                        0.28f)
                },
                _ => new[]
                {
                    new DateDialogueBeat(
                        "KORA",
                        $"Hmm. {timeText}. We definitely took the scenic pasture route today. I saw a very judgmental frog on ledge two.",
                        VrmExpressionMood.Surprised,
                        0.32f),
                    new DateDialogueBeat(
                        "KORA",
                        "No rush though. Cows aren't supposed to stress. If we sprint too fast without thinking, we might accidentally invent yogurt.",
                        VrmExpressionMood.Neutral,
                        0.55f)
                }
            };
        }

        public static DateChoiceOption[] GetKoraChoices()
        {
            return new[]
            {
                new DateChoiceOption(
                    "\"Honestly, flying across the canopy with you—and your cloud-cheese commentary—is the best part of my day.\"",
                    "DEADPAN SYNC · HEARTFELT",
                    +1),
                new DateChoiceOption(
                    "\"Want to grab cold iced lattes and watch the treetop breeze settle down?\"",
                    "CHILL · COZY",
                    0),
                new DateChoiceOption(
                    "\"Could you focus for five seconds? That cowbell is throwing off my speedrun splits.\"",
                    "IMPATIENT · GRUMPY",
                    -1)
            };
        }

        public static DateEndingDefinition EvaluateKoraEnding(ChemistryRank rank, int choiceQuality)
        {
            if (rank == ChemistryRank.S && choiceQuality > 0)
            {
                return new DateEndingDefinition
                {
                    EndingId = EndingSRankSoulmate,
                    Title = "S-Rank Soulmate",
                    Subtitle = "KORA · CLOUD-GRAZING DRIFT PARTNERS",
                    Hearts = 3,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "KORA",
                            "Oh. You actually like the cloud-cheese reports. Most people just blink at me until my tail stops wagging.",
                            VrmExpressionMood.Surprised,
                            0.30f),
                        new DateDialogueBeat(
                            "KORA",
                            "Cool. I'm claiming you as my permanent canopy co-pilot. Tomorrow we're bringing strawberry milk and breaking thirty-two meters per second.",
                            VrmExpressionMood.Happy,
                            0.58f)
                    }
                };
            }

            if (choiceQuality < 0 || rank == ChemistryRank.C)
            {
                string firstLine = choiceQuality < 0
                    ? "Whoa, blaming the bell? That's wild. The bell is literally doing eighty percent of the aerodynamics."
                    : "Mmm. I tried to look disappointed, but I got distracted by a cool beetle on your shoe.";
                return new DateEndingDefinition
                {
                    EndingId = EndingWipeoutCrash,
                    Title = "Wipeout Crash Landing",
                    Subtitle = "KORA · UNBOTHERED PASTURE NAP",
                    Hearts = 1,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "KORA",
                            firstLine,
                            VrmExpressionMood.Annoyed,
                            0.25f),
                        new DateDialogueBeat(
                            "KORA",
                            "I'm gonna go lie on that warm mossy boulder for forty minutes. Wake me up when your splits stop beefing with my bell.",
                            VrmExpressionMood.Neutral,
                            0.60f)
                    }
                };
            }

            return new DateEndingDefinition
            {
                EndingId = EndingSunsetCanopy,
                Title = "Sunset Canopy Hangout",
                Subtitle = "KORA · ICED LATTE CANOPY LOUNGE",
                Hearts = 2,
                Beats = new[]
                {
                    new DateDialogueBeat(
                        "KORA",
                        "Iced lattes? Wait—make mine oat milk. Drinking dairy feels weirdly autobiographical.",
                        VrmExpressionMood.Happy,
                        0.45f),
                    new DateDialogueBeat(
                        "KORA",
                        "Hanging out up here while the jungle turns orange is peak relaxation. Same spot after the next canopy run?",
                        VrmExpressionMood.Happy,
                        0.50f)
                }
            };
        }

        // =========================================================================
        // VEXA — CLASSIC TSUNDERE ADVENTURER
        // =========================================================================

        public static DateDialogueBeat[] GetVexaRankOpener(ChemistryRank rank, int elapsedMs, int styleScore)
        {
            string timeText = FormatTime(elapsedMs);
            return rank switch
            {
                ChemistryRank.S => new[]
                {
                    new DateDialogueBeat(
                        "VEXA",
                        $"Tch—{timeText} and {styleScore} style?! H-hey, don't get smug just because you actually kept up with my wall-kicks through the abyss!",
                        VrmExpressionMood.Surprised,
                        0.68f),
                    new DateDialogueBeat(
                        "VEXA",
                        "I mean... fine! That chained monolith line was legitimately badass. Not that I was watching your form or anything!",
                        VrmExpressionMood.Happy,
                        0.52f)
                },
                ChemistryRank.A => new[]
                {
                    new DateDialogueBeat(
                        "VEXA",
                        $"{timeText}, style {styleScore}. Hmph—not bad for someone who almost clipped the second obsidian ledge.",
                        VrmExpressionMood.Annoyed,
                        0.42f),
                    new DateDialogueBeat(
                        "VEXA",
                        "You've got nerve diving into the Sunken Monolith Abyss like that. Keep pushing and you might actually earn a rematch.",
                        VrmExpressionMood.Happy,
                        0.44f)
                },
                ChemistryRank.B => new[]
                {
                    new DateDialogueBeat(
                        "VEXA",
                        $"{timeText}? Come on, you're hesitating on the wall-kick transitions! Commit your weight into the turn!",
                        VrmExpressionMood.Annoyed,
                        0.58f),
                    new DateDialogueBeat(
                        "VEXA",
                        "...Look, I only yell because I know you're faster than that. Don't make me spell it out!",
                        VrmExpressionMood.Surprised,
                        0.45f)
                },
                _ => new[]
                {
                    new DateDialogueBeat(
                        "VEXA",
                        $"Seriously?! {timeText}?! Did you stop to inspect every ancient carving in the chasm on the way down?!",
                        VrmExpressionMood.Annoyed,
                        0.78f),
                    new DateDialogueBeat(
                        "VEXA",
                        "Ugh—are you at least in one piece? Give me your gear check before we run that again. I'm NOT letting my rival wipe out.",
                        VrmExpressionMood.Surprised,
                        0.48f)
                }
            };
        }

        public static DateChoiceOption[] GetVexaChoices()
        {
            return new[]
            {
                new DateChoiceOption(
                    "\"Only reason I pushed that hard is because watching you conquer those monolith walls fires me up.\"",
                    "FEARLESS · DIRECT",
                    +1),
                new DateChoiceOption(
                    "\"Let's catch the breeze by the obsidian rim and trade expedition notes before round two.\"",
                    "STEADY · RESPECTFUL",
                    0),
                new DateChoiceOption(
                    "\"Relax, Vexa—it's just a few rusty rocks. You're taking this way too seriously.\"",
                    "DISMISSIVE · TAUNTING",
                    -1)
            };
        }

        public static DateEndingDefinition EvaluateVexaEnding(ChemistryRank rank, int choiceQuality)
        {
            if (rank == ChemistryRank.S && choiceQuality > 0)
            {
                return new DateEndingDefinition
                {
                    EndingId = EndingSRankSoulmate,
                    Title = "S-Rank Soulmate",
                    Subtitle = "VEXA · RIVALS TO EXPEDITION PARTNERS",
                    Hearts = 3,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "VEXA",
                            "W-what?! You can't just say stuff like that with a straight face right after setting an S-Rank!!",
                            VrmExpressionMood.Surprised,
                            0.76f),
                        new DateDialogueBeat(
                            "VEXA",
                            "...Fine. If you're really that serious, then stay on my flank from now on. No other partner gets to share my route. Got it?!",
                            VrmExpressionMood.Happy,
                            0.68f)
                    }
                };
            }

            if (choiceQuality < 0 || rank == ChemistryRank.C)
            {
                string firstLine = choiceQuality < 0
                    ? "\"Rusty rocks\"?! Oh, that is IT! You're running the abyss again until your boots smoke!"
                    : "Don't give me that sheepish grin! That run was a disaster and you know it!";
                return new DateEndingDefinition
                {
                    EndingId = EndingWipeoutCrash,
                    Title = "Wipeout Crash Landing",
                    Subtitle = "VEXA · EMERGENCY WALL-KICK BOOTCAMP",
                    Hearts = 1,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "VEXA",
                            firstLine,
                            VrmExpressionMood.Annoyed,
                            0.84f),
                        new DateDialogueBeat(
                            "VEXA",
                            "Stretch your calves, tighten your straps, and get back to the start gate! I refuse to let you finish like that!",
                            VrmExpressionMood.Annoyed,
                            0.64f)
                    }
                };
            }

            return new DateEndingDefinition
            {
                EndingId = EndingSunsetCanopy,
                Title = "Sunset Canopy Hangout",
                Subtitle = "VEXA · CHASM RIM CAMPFIRE TRUCE",
                Hearts = 2,
                Beats = new[]
                {
                    new DateDialogueBeat(
                        "VEXA",
                        "Hmph... well, comparing route lines IS practical. Don't act like it's a date just because the sunset looks good over the abyss.",
                        VrmExpressionMood.Surprised,
                        0.46f),
                    new DateDialogueBeat(
                        "VEXA",
                        "Here—I packed extra electrolyte flasks. Drink up, then show me an even cleaner wall-kick chain.",
                        VrmExpressionMood.Happy,
                        0.56f)
                }
            };
        }

        // =========================================================================
        // LUMI — BOKUKO COLLEGE TOMBOY (energetic bro energy + bashful flashes)
        // =========================================================================

        public static DateDialogueBeat[] GetLumiRankOpener(ChemistryRank rank, int elapsedMs, int styleScore)
        {
            string timeText = FormatTime(elapsedMs);
            return rank switch
            {
                ChemistryRank.S => new[]
                {
                    new DateDialogueBeat(
                        "LUMI",
                        $"YOOO! {timeText} with {styleScore} style?! Bro, you tore straight up Spire Vine Ascent like gravity owed you rent!",
                        VrmExpressionMood.Happy,
                        0.76f),
                    new DateDialogueBeat(
                        "LUMI",
                        "That final vine-chimney wall-kick was so crisp I actually forgot to talk trash. High five—seriously, that was sick!",
                        VrmExpressionMood.Happy,
                        0.62f)
                },
                ChemistryRank.A => new[]
                {
                    new DateDialogueBeat(
                        "LUMI",
                        $"Nice! {timeText} and {styleScore} style—super clean vertical flow! My sneakers didn't even slip once.",
                        VrmExpressionMood.Happy,
                        0.64f),
                    new DateDialogueBeat(
                        "LUMI",
                        "One tighter pole launch near the top crown and we're smashing the campus record for sure.",
                        VrmExpressionMood.Neutral,
                        0.48f)
                },
                ChemistryRank.B => new[]
                {
                    new DateDialogueBeat(
                        "LUMI",
                        $"{timeText}! Hey, you made it to the summit without eating moss, so I'm counting that as a solid warm-up.",
                        VrmExpressionMood.Happy,
                        0.45f),
                    new DateDialogueBeat(
                        "LUMI",
                        "Hold Shift through the ramps and kick off the spire walls earlier—you'll shoot straight up like a rocket!",
                        VrmExpressionMood.Neutral,
                        0.52f)
                },
                _ => new[]
                {
                    new DateDialogueBeat(
                        "LUMI",
                        $"Haha, whoa—{timeText}! Man, that climb had hands today, huh? You good, bro?",
                        VrmExpressionMood.Surprised,
                        0.58f),
                    new DateDialogueBeat(
                        "LUMI",
                        "No sweat! Everyone bails on Spire Vine Ascent the first couple runs. Shake it off and let's dial in those landings!",
                        VrmExpressionMood.Happy,
                        0.42f)
                }
            };
        }

        public static DateChoiceOption[] GetLumiChoices()
        {
            return new[]
            {
                new DateChoiceOption(
                    "\"You're honestly amazing up here, Lumi—seeing you grin at the summit makes every climb worth it.\"",
                    "GENUINE · ROMANTIC",
                    +1),
                new DateChoiceOption(
                    "\"Race you down for post-run ramen and iced tea on the terrace?\"",
                    "BRO ENERGY · PLAYFUL",
                    0),
                new DateChoiceOption(
                    "\"Eh, vertical spires are kinda boring—I expected something harder.\"",
                    "DISMISSIVE · COLD",
                    -1)
            };
        }

        public static DateEndingDefinition EvaluateLumiEnding(ChemistryRank rank, int choiceQuality)
        {
            if (rank == ChemistryRank.S && choiceQuality > 0)
            {
                return new DateEndingDefinition
                {
                    EndingId = EndingSRankSoulmate,
                    Title = "S-Rank Soulmate",
                    Subtitle = "LUMI · SUMMIT CROWN CONFESSION",
                    Hearts = 3,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "LUMI",
                            "W-wait—hold up, don't drop a line like that out of nowhere! My heart rate was ALREADY maxed out from the climb!",
                            VrmExpressionMood.Surprised,
                            0.74f),
                        new DateDialogueBeat(
                            "LUMI",
                            "...Heh. Alright, yeah, you got me. Stick with me after sunset too, okay? Running solo isn't half as fun anymore.",
                            VrmExpressionMood.Happy,
                            0.72f)
                    }
                };
            }

            if (choiceQuality < 0 || rank == ChemistryRank.C)
            {
                string firstLine = choiceQuality < 0
                    ? "Whoa, harsh! \"Boring\"?! Man, I spent all semester mapping those spire wall-kicks!"
                    : "Oof, alright—looks like we're definitely hitting fundamentals before the next summit attempt!";
                return new DateEndingDefinition
                {
                    EndingId = EndingWipeoutCrash,
                    Title = "Wipeout Crash Landing",
                    Subtitle = "LUMI · EXTRA CAMPUS FOOTWORK DRILLS",
                    Hearts = 1,
                    Beats = new[]
                    {
                        new DateDialogueBeat(
                            "LUMI",
                            firstLine,
                            VrmExpressionMood.Annoyed,
                            0.62f),
                        new DateDialogueBeat(
                            "LUMI",
                            "Tell you what—grab some water, lace up tight, and let's run Spire Vine Ascent again until you actually feel the rush!",
                            VrmExpressionMood.Neutral,
                            0.50f)
                    }
                };
            }

            return new DateEndingDefinition
            {
                EndingId = EndingSunsetCanopy,
                Title = "Sunset Canopy Hangout",
                Subtitle = "LUMI · POST-RUN RAMEN & SUNSET",
                Hearts = 2,
                Beats = new[]
                {
                    new DateDialogueBeat(
                        "LUMI",
                        "NOW you're speaking my language! Last one back to the Jungle Hub buys the extra chashu!",
                        VrmExpressionMood.Happy,
                        0.74f),
                    new DateDialogueBeat(
                        "LUMI",
                        "Man, hanging with you beats studying for midterms by a mile. Let's run it back right after we eat!",
                        VrmExpressionMood.Happy,
                        0.62f)
                }
            };
        }

        private static string NormalizeId(string characterId)
        {
            return string.IsNullOrEmpty(characterId) ? "solana" : characterId.Trim().ToLowerInvariant();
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
