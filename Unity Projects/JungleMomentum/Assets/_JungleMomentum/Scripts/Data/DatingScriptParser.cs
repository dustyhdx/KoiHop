using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace JungleMomentum.Data
{
    public enum DateExpressionTag
    {
        Neutral,
        Smile,
        Smirk,
        Annoyed,
        Blush,
        Surprised,
        Soft,
        Spacey
    }

    public enum DateCameraTag
    {
        Medium,
        CloseUp
    }

    public enum DateScriptNodeKind
    {
        Beat,
        Choice
    }

    [Serializable]
    public class DatingProfileCardData
    {
        public string Name = string.Empty;
        public string Bio = string.Empty;
        public string ProfileVoiceCueId = string.Empty;
        public List<string> Tags = new List<string>();
    }

    [Serializable]
    public class DateScriptChoiceOption
    {
        public string Key = string.Empty;          // "A", "B", "C"
        public string BranchId = string.Empty;     // e.g. "D1-C1-A"
        public string RawText = string.Empty;
        public string FormattedRichText = string.Empty;
        public bool IsActionChoice;
        public int TargetNodeIndex = -1;
    }

    [Serializable]
    public class DateScriptNode
    {
        public DateScriptNodeKind Kind;
        public int SourceLineNumber;

        // Beat fields
        public string Speaker = string.Empty;
        public bool IsPlayerLine;
        public string RawContent = string.Empty;
        public string FormattedRichText = string.Empty;
        public DateExpressionTag Expression = DateExpressionTag.Neutral;
        public DateCameraTag Camera = DateCameraTag.Medium;
        public string VoiceCueId = string.Empty;
        public bool IsActionOnly;

        // Choice fields
        public string ChoiceId = string.Empty;
        public List<DateScriptChoiceOption> Options = new List<DateScriptChoiceOption>();

        // Graph linkage (-1 means end of date)
        public int NextNodeIndex = -1;
    }

    [Serializable]
    public class DateScriptChapter
    {
        public int DateNumber;
        public int HeartNumber;
        public string Title = string.Empty;
        public string Subtitle = string.Empty;
        public List<DateScriptNode> Nodes = new List<DateScriptNode>();
        public List<string> ChoiceIds = new List<string>();
        public List<string> BranchIds = new List<string>();
        public List<string> MergeIds = new List<string>();

        public string HeaderDisplay => $"DATE {DateNumber} · {Title.ToUpperInvariant()}";

        public int CountBeats()
        {
            int count = 0;
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].Kind == DateScriptNodeKind.Beat) count++;
            }
            return count;
        }
    }

    [Serializable]
    public class DatingCharacterScript
    {
        public string CharacterId = string.Empty;
        public DatingProfileCardData Profile = new DatingProfileCardData();
        public List<DateScriptChapter> Dates = new List<DateScriptChapter>();

        public DateScriptChapter GetDateByNumber(int dateNumber)
        {
            if (Dates == null || Dates.Count == 0) return null;
            for (int i = 0; i < Dates.Count; i++)
            {
                if (Dates[i].DateNumber == dateNumber)
                    return Dates[i];
            }
            return null;
        }

        /// <summary>
        /// Heart progression mapping:
        /// 0 Hearts -> Date 1, 1 Heart -> Date 2, 2+ Hearts -> Date 3 (capped at highest available date).
        /// </summary>
        public DateScriptChapter GetDateForCurrentHearts(int currentHearts)
        {
            if (Dates == null || Dates.Count == 0) return null;
            int targetDateNum = Mathf.Clamp(currentHearts + 1, 1, Dates.Count);
            DateScriptChapter exact = GetDateByNumber(targetDateNum);
            return exact ?? Dates[Dates.Count - 1];
        }
    }

    /// <summary>
    /// Reusable plain-text dating script loader & parser.
    /// Automatically loads Resources/Dialogue/{characterId}_dating_script.txt (case-insensitive character ID)
    /// and caches parsed scripts for fast runtime playback across SmartphoneHud, DateSceneController, and DateSceneHud.
    /// </summary>
    public static class DatingScriptParser
    {
        public const string ResourcesFolder = "Dialogue";
        public const string StageCueColorHex = "#B8C6DC";
        public const string ActionChoiceColorHex = "#D2DCF0";

        private static readonly Regex ProfileHeaderRegex = new Regex(
            @"^===\s*PROFILE\s+CARD\s*===$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex DateHeaderRegex = new Regex(
            @"^===\s*DATE\s+(\d+)\s*\((\d+)\s+HEARTS?\)\s*:\s*(.+?)\s*===$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ChoiceHeaderRegex = new Regex(
            @"^\[Choice\s*:\s*([^\]]+)\]$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BranchHeaderRegex = new Regex(
            @"^\[Branch\s*:\s*([^\]]+)\]$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex MergeHeaderRegex = new Regex(
            @"^\[Merge\s*:\s*([^\]]+)\]$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ChoiceOptionRegex = new Regex(
            @"^([A-C])\s*:\s*(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex LeadingTagRegex = new Regex(
            @"^\[([^:\]]+)\s*:\s*([^\]]+)\]\s*",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ItalicCueRegex = new Regex(
            @"\*([^*]+)\*",
            RegexOptions.Compiled);

        private static readonly Dictionary<string, DatingCharacterScript> Cache =
            new Dictionary<string, DatingCharacterScript>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> MissingIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCache()
        {
            Cache.Clear();
            MissingIds.Clear();
        }

        public static string NormalizeCharacterId(string characterId)
        {
            return string.IsNullOrWhiteSpace(characterId) ? "solana" : characterId.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Attempts to load and parse Resources/Dialogue/{characterId}_dating_script.
        /// Returns false cleanly (zero errors/warnings) if no .txt file exists yet for that character.
        /// </summary>
        public static bool TryGetScript(string characterId, out DatingCharacterScript script, bool forceReload = false)
        {
            string norm = NormalizeCharacterId(characterId);
            if (!forceReload)
            {
                if (Cache.TryGetValue(norm, out script))
                    return script != null;
                if (MissingIds.Contains(norm))
                {
                    script = null;
                    return false;
                }
            }

            string resourcePath = $"{ResourcesFolder}/{norm}_dating_script";
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                MissingIds.Add(norm);
                Cache.Remove(norm);
                script = null;
                return false;
            }

            MissingIds.Remove(norm);
            var diagnostics = new List<string>();
            script = Parse(norm, asset.text, diagnostics);
            if (diagnostics.Count > 0)
            {
                Debug.LogWarning($"[DatingScriptParser] Parsed '{resourcePath}' with {diagnostics.Count} warning(s):\n- " +
                                 string.Join("\n- ", diagnostics));
            }

            Cache[norm] = script;
            return script != null;
        }

        public static DatingCharacterScript Parse(string characterId, string rawText, List<string> diagnostics = null)
        {
            string norm = NormalizeCharacterId(characterId);
            var result = new DatingCharacterScript
            {
                CharacterId = norm,
                Profile = new DatingProfileCardData(),
                Dates = new List<DateScriptChapter>()
            };

            if (string.IsNullOrEmpty(rawText))
            {
                diagnostics?.Add("Input script text is empty.");
                return result;
            }

            // Strip UTF-8 BOM if present
            if (rawText[0] == '\uFEFF')
                rawText = rawText.Substring(1);

            string[] lines = rawText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            bool inProfile = false;
            DateScriptChapter currentDate = null;
            bool expectingDateSubtitle = false;

            // Active linear/branching graph construction state inside currentDate
            int previousLinearNode = -1;
            DateScriptNode activeChoiceNode = null;
            string activeChoiceId = null;
            string activeBranchId = null;
            int activeBranchLastNode = -1;
            DateScriptChoiceOption activeBranchOption = null;

            // Nodes whose NextNodeIndex should be patched to the first node after [Merge: <ID>]
            var pendingMergePatchNodes = new List<int>();
            // Options whose TargetNodeIndex was empty and should jump straight to [Merge: <ID>]
            var pendingMergePatchOptions = new List<DateScriptChoiceOption>();
            // Nodes waiting to be wired to the next node that gets added (after a merge)
            var mergeWaiters = new List<int>();
            var mergeOptionWaiters = new List<DateScriptChoiceOption>();

            void FinalizeActiveBranch()
            {
                if (activeBranchOption != null)
                {
                    if (activeBranchLastNode >= 0)
                        pendingMergePatchNodes.Add(activeBranchLastNode);
                    else
                        pendingMergePatchOptions.Add(activeBranchOption);
                }
                activeBranchId = null;
                activeBranchLastNode = -1;
                activeBranchOption = null;
            }

            void FinalizeDateState()
            {
                FinalizeActiveBranch();
                if (activeChoiceNode != null && !string.IsNullOrEmpty(activeChoiceId))
                {
                    diagnostics?.Add($"Date {currentDate?.DateNumber}: Choice '{activeChoiceId}' was never closed with [Merge: {activeChoiceId}].");
                }
                previousLinearNode = -1;
                activeChoiceNode = null;
                activeChoiceId = null;
                pendingMergePatchNodes.Clear();
                pendingMergePatchOptions.Clear();
                mergeWaiters.Clear();
                mergeOptionWaiters.Clear();
            }

            for (int i = 0; i < lines.Length; i++)
            {
                int lineNum = i + 1;
                string line = lines[i].Trim();

                if (string.IsNullOrEmpty(line))
                    continue;

                // Section header: === PROFILE CARD ===
                if (ProfileHeaderRegex.IsMatch(line))
                {
                    FinalizeDateState();
                    inProfile = true;
                    currentDate = null;
                    expectingDateSubtitle = false;
                    continue;
                }

                // Section header: === DATE N (N HEART[S]): TITLE ===
                Match dateMatch = DateHeaderRegex.Match(line);
                if (dateMatch.Success)
                {
                    FinalizeDateState();
                    inProfile = false;
                    int dateNum = int.Parse(dateMatch.Groups[1].Value);
                    int heartNum = int.Parse(dateMatch.Groups[2].Value);
                    string title = dateMatch.Groups[3].Value.Trim();

                    currentDate = new DateScriptChapter
                    {
                        DateNumber = dateNum,
                        HeartNumber = heartNum,
                        Title = title
                    };
                    result.Dates.Add(currentDate);
                    expectingDateSubtitle = true;
                    continue;
                }

                // Comment lines (# ...)
                if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    string commentBody = line.Substring(1).Trim();
                    if (currentDate == null && TryReadKeyValue(commentBody, "ProfileVoice", out string profileVoiceVal))
                    {
                        result.Profile.ProfileVoiceCueId = StripOuterQuotes(profileVoiceVal);
                        continue;
                    }

                    if (currentDate != null && expectingDateSubtitle && string.IsNullOrEmpty(currentDate.Subtitle))
                    {
                        currentDate.Subtitle = commentBody;
                        expectingDateSubtitle = false;
                    }
                    continue;
                }

                // Profile card key-value pairs
                if (inProfile)
                {
                    if (TryReadKeyValue(line, "Name", out string nameVal))
                    {
                        result.Profile.Name = StripOuterQuotes(nameVal);
                    }
                    else if (TryReadKeyValue(line, "Bio", out string bioVal))
                    {
                        result.Profile.Bio = StripOuterQuotes(bioVal);
                    }
                    else if (TryReadKeyValue(line, "ProfileVoice", out string profileVoiceInline))
                    {
                        result.Profile.ProfileVoiceCueId = StripOuterQuotes(profileVoiceInline);
                    }
                    else if (TryReadKeyValue(line, "Tags", out string tagsVal))
                    {
                        result.Profile.Tags.Clear();
                        string[] parts = tagsVal.Split('|');
                        for (int t = 0; t < parts.Length; t++)
                        {
                            string tag = parts[t].Trim();
                            if (!string.IsNullOrEmpty(tag))
                                result.Profile.Tags.Add(tag);
                        }
                    }
                    else
                    {
                        diagnostics?.Add($"Line {lineNum}: Unrecognized profile field '{line}'.");
                    }
                    continue;
                }

                if (currentDate == null)
                {
                    diagnostics?.Add($"Line {lineNum}: Content appeared outside PROFILE CARD or DATE section: '{line}'.");
                    continue;
                }

                expectingDateSubtitle = false;

                // [Choice: <ID>]
                Match choiceMatch = ChoiceHeaderRegex.Match(line);
                if (choiceMatch.Success)
                {
                    FinalizeActiveBranch();
                    if (activeChoiceNode != null)
                    {
                        diagnostics?.Add($"Line {lineNum}: Nested or unmerged choice '{activeChoiceId}' before '{choiceMatch.Groups[1].Value.Trim()}'.");
                    }

                    string cid = choiceMatch.Groups[1].Value.Trim();
                    var choiceNode = new DateScriptNode
                    {
                        Kind = DateScriptNodeKind.Choice,
                        SourceLineNumber = lineNum,
                        ChoiceId = cid
                    };

                    int nodeIdx = currentDate.Nodes.Count;
                    currentDate.Nodes.Add(choiceNode);
                    currentDate.ChoiceIds.Add(cid);

                    LinkIncomingTo(currentDate, nodeIdx, ref previousLinearNode, mergeWaiters, mergeOptionWaiters);

                    activeChoiceNode = choiceNode;
                    activeChoiceId = cid;
                    previousLinearNode = -1; // Branching takes over until [Merge]
                    continue;
                }

                // [Branch: <ID>-<KEY>]
                Match branchMatch = BranchHeaderRegex.Match(line);
                if (branchMatch.Success)
                {
                    FinalizeActiveBranch();
                    string bid = branchMatch.Groups[1].Value.Trim();
                    currentDate.BranchIds.Add(bid);

                    if (activeChoiceNode == null)
                    {
                        diagnostics?.Add($"Line {lineNum}: [Branch: {bid}] found without an active [Choice].");
                        continue;
                    }

                    DateScriptChoiceOption matchedOpt = null;
                    for (int o = 0; o < activeChoiceNode.Options.Count; o++)
                    {
                        if (string.Equals(activeChoiceNode.Options[o].BranchId, bid, StringComparison.OrdinalIgnoreCase))
                        {
                            matchedOpt = activeChoiceNode.Options[o];
                            break;
                        }
                    }

                    if (matchedOpt == null)
                    {
                        diagnostics?.Add($"Line {lineNum}: [Branch: {bid}] does not match any option in [Choice: {activeChoiceId}].");
                        continue;
                    }

                    activeBranchId = bid;
                    activeBranchOption = matchedOpt;
                    activeBranchLastNode = -1;
                    continue;
                }

                // [Merge: <ID>]
                Match mergeMatch = MergeHeaderRegex.Match(line);
                if (mergeMatch.Success)
                {
                    FinalizeActiveBranch();
                    string mid = mergeMatch.Groups[1].Value.Trim();
                    currentDate.MergeIds.Add(mid);

                    if (activeChoiceNode == null || !string.Equals(activeChoiceId, mid, StringComparison.OrdinalIgnoreCase))
                    {
                        diagnostics?.Add($"Line {lineNum}: [Merge: {mid}] does not match active choice '{activeChoiceId ?? "none"}'.");
                    }
                    else
                    {
                        // Validate every option had a branch wired (or add to option waiters)
                        for (int o = 0; o < activeChoiceNode.Options.Count; o++)
                        {
                            DateScriptChoiceOption opt = activeChoiceNode.Options[o];
                            if (opt.TargetNodeIndex < 0 && !pendingMergePatchOptions.Contains(opt))
                            {
                                diagnostics?.Add($"Line {lineNum}: Choice option '{opt.BranchId}' has no matching [Branch] before [Merge: {mid}].");
                                pendingMergePatchOptions.Add(opt);
                            }
                        }
                    }

                    mergeWaiters.AddRange(pendingMergePatchNodes);
                    mergeOptionWaiters.AddRange(pendingMergePatchOptions);
                    pendingMergePatchNodes.Clear();
                    pendingMergePatchOptions.Clear();

                    activeChoiceNode = null;
                    activeChoiceId = null;
                    previousLinearNode = -1;
                    continue;
                }

                // Choice option line: A: ... / B: ... / C: ... (only while reading a [Choice] before its first [Branch])
                if (activeChoiceNode != null && activeBranchOption == null)
                {
                    Match optMatch = ChoiceOptionRegex.Match(line);
                    if (optMatch.Success)
                    {
                        string key = optMatch.Groups[1].Value.Trim().ToUpperInvariant();
                        string rawOptText = optMatch.Groups[2].Value.Trim();
                        bool isAction = IsWholeItalicAction(rawOptText);
                        string formatted = FormatChoiceRichText(rawOptText, isAction, lineNum, diagnostics);

                        activeChoiceNode.Options.Add(new DateScriptChoiceOption
                        {
                            Key = key,
                            BranchId = $"{activeChoiceId}-{key}",
                            RawText = rawOptText,
                            FormattedRichText = formatted,
                            IsActionChoice = isAction,
                            TargetNodeIndex = -1
                        });
                        continue;
                    }
                }

                // Dialogue beat line: [Expression: ...] [Camera: ...] Speaker: content
                if (TryParseDialogueBeat(line, lineNum, diagnostics, out DateScriptNode beatNode))
                {
                    int nodeIdx = currentDate.Nodes.Count;
                    currentDate.Nodes.Add(beatNode);

                    if (activeBranchOption != null)
                    {
                        if (activeBranchLastNode < 0)
                        {
                            activeBranchOption.TargetNodeIndex = nodeIdx;
                        }
                        else
                        {
                            currentDate.Nodes[activeBranchLastNode].NextNodeIndex = nodeIdx;
                        }
                        activeBranchLastNode = nodeIdx;
                    }
                    else
                    {
                        LinkIncomingTo(currentDate, nodeIdx, ref previousLinearNode, mergeWaiters, mergeOptionWaiters);
                        previousLinearNode = nodeIdx;
                    }
                }
                else
                {
                    diagnostics?.Add($"Line {lineNum}: Unable to parse line '{line}'.");
                }
            }

            FinalizeDateState();
            ValidateScript(result, diagnostics);
            return result;
        }

        private static void LinkIncomingTo(
            DateScriptChapter chapter,
            int targetIdx,
            ref int previousLinearNode,
            List<int> mergeWaiters,
            List<DateScriptChoiceOption> mergeOptionWaiters)
        {
            if (previousLinearNode >= 0)
                chapter.Nodes[previousLinearNode].NextNodeIndex = targetIdx;

            for (int m = 0; m < mergeWaiters.Count; m++)
                chapter.Nodes[mergeWaiters[m]].NextNodeIndex = targetIdx;
            mergeWaiters.Clear();

            for (int m = 0; m < mergeOptionWaiters.Count; m++)
                mergeOptionWaiters[m].TargetNodeIndex = targetIdx;
            mergeOptionWaiters.Clear();
        }

        private static bool TryParseDialogueBeat(
            string line,
            int lineNum,
            List<string> diagnostics,
            out DateScriptNode node)
        {
            node = null;
            DateExpressionTag expr = DateExpressionTag.Neutral;
            DateCameraTag cam = DateCameraTag.Medium;
            string voiceCueId = string.Empty;
            string remaining = line;

            while (true)
            {
                Match tagMatch = LeadingTagRegex.Match(remaining);
                if (!tagMatch.Success) break;

                string tagKey = tagMatch.Groups[1].Value.Trim().ToLowerInvariant();
                string tagVal = tagMatch.Groups[2].Value.Trim();

                if (tagKey == "expression")
                {
                    if (!TryParseExpression(tagVal, out expr))
                    {
                        diagnostics?.Add($"Line {lineNum}: Unknown expression tag '{tagVal}', defaulting to neutral.");
                        expr = DateExpressionTag.Neutral;
                    }
                }
                else if (tagKey == "camera")
                {
                    if (!TryParseCamera(tagVal, out cam))
                    {
                        diagnostics?.Add($"Line {lineNum}: Unknown camera tag '{tagVal}', defaulting to medium.");
                        cam = DateCameraTag.Medium;
                    }
                }
                else if (tagKey == "voice")
                {
                    voiceCueId = tagVal;
                }
                else
                {
                    diagnostics?.Add($"Line {lineNum}: Unknown beat prefix tag '[{tagKey}: {tagVal}]'.");
                }

                remaining = remaining.Substring(tagMatch.Length).TrimStart();
            }

            int colonIdx = remaining.IndexOf(':');
            if (colonIdx <= 0)
                return false;

            string speaker = remaining.Substring(0, colonIdx).Trim();
            string content = remaining.Substring(colonIdx + 1).Trim();
            if (string.IsNullOrEmpty(speaker) || string.IsNullOrEmpty(content))
                return false;

            bool actionOnly = IsWholeItalicAction(content);
            string formatted = FormatDialogueRichText(content, lineNum, diagnostics);

            node = new DateScriptNode
            {
                Kind = DateScriptNodeKind.Beat,
                SourceLineNumber = lineNum,
                Speaker = speaker,
                IsPlayerLine = string.Equals(speaker, "You", StringComparison.OrdinalIgnoreCase),
                RawContent = content,
                FormattedRichText = formatted,
                Expression = expr,
                Camera = cam,
                VoiceCueId = voiceCueId,
                IsActionOnly = actionOnly,
                NextNodeIndex = -1
            };
            return true;
        }

        public static bool TryParseExpression(string raw, out DateExpressionTag tag)
        {
            switch (raw.Trim().ToLowerInvariant())
            {
                case "neutral": tag = DateExpressionTag.Neutral; return true;
                case "smile":
                case "happy": tag = DateExpressionTag.Smile; return true;
                case "smirk": tag = DateExpressionTag.Smirk; return true;
                case "annoyed":
                case "angry": tag = DateExpressionTag.Annoyed; return true;
                case "blush":
                case "flustered":
                case "shy": tag = DateExpressionTag.Blush; return true;
                case "surprised":
                case "shocked": tag = DateExpressionTag.Surprised; return true;
                case "soft":
                case "warm":
                case "relaxed": tag = DateExpressionTag.Soft; return true;
                case "spacey":
                case "distant": tag = DateExpressionTag.Spacey; return true;
                default:
                    tag = DateExpressionTag.Neutral;
                    return false;
            }
        }

        public static bool TryParseCamera(string raw, out DateCameraTag tag)
        {
            switch (raw.Trim().ToLowerInvariant())
            {
                case "medium":
                case "med": tag = DateCameraTag.Medium; return true;
                case "close-up":
                case "closeup":
                case "close_up":
                case "close": tag = DateCameraTag.CloseUp; return true;
                default:
                    tag = DateCameraTag.Medium;
                    return false;
            }
        }

        /// <summary>
        /// Converts inline and standalone *stage directions* into clean TMP rich text:
        /// <i><color=#B8C6DC>...</color></i> while preserving spoken dialogue and quotes intact.
        /// </summary>
        public static string FormatDialogueRichText(string content, int lineNum = 0, List<string> diagnostics = null)
        {
            if (string.IsNullOrEmpty(content)) return string.Empty;

            string formatted = ItalicCueRegex.Replace(
                content,
                m => $"<i><color={StageCueColorHex}>{m.Groups[1].Value.Trim()}</color></i>");

            if (formatted.Contains("*"))
            {
                diagnostics?.Add($"Line {lineNum}: Unmatched '*' asterisk remained in dialogue '{content}'.");
                formatted = formatted.Replace("*", string.Empty);
            }

            return formatted;
        }

        /// <summary>
        /// Formats choice pill text: strips raw asterisks and renders *action* choices cleanly in TMP italics.
        /// </summary>
        public static string FormatChoiceRichText(string content, bool isWholeAction, int lineNum = 0, List<string> diagnostics = null)
        {
            if (string.IsNullOrEmpty(content)) return string.Empty;

            string formatted = ItalicCueRegex.Replace(
                content,
                m => isWholeAction
                    ? $"<i><color={ActionChoiceColorHex}>{m.Groups[1].Value.Trim()}</color></i>"
                    : $"<i><color={StageCueColorHex}>{m.Groups[1].Value.Trim()}</color></i>");

            if (formatted.Contains("*"))
            {
                diagnostics?.Add($"Line {lineNum}: Unmatched '*' asterisk remained in choice '{content}'.");
                formatted = formatted.Replace("*", string.Empty);
            }

            return formatted;
        }

        private static bool IsWholeItalicAction(string content)
        {
            if (string.IsNullOrEmpty(content) || content.Length < 3) return false;
            if (content[0] != '*' || content[content.Length - 1] != '*') return false;
            // Ensure there isn't an earlier closing asterisk followed by spoken dialogue (e.g. *checks bell* "I did.")
            int secondAsterisk = content.IndexOf('*', 1);
            return secondAsterisk == content.Length - 1;
        }

        private static bool TryReadKeyValue(string line, string expectedKey, out string value)
        {
            value = string.Empty;
            int colon = line.IndexOf(':');
            if (colon <= 0) return false;
            string key = line.Substring(0, colon).Trim();
            if (!string.Equals(key, expectedKey, StringComparison.OrdinalIgnoreCase))
                return false;
            value = line.Substring(colon + 1).Trim();
            return true;
        }

        private static string StripOuterQuotes(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            string trimmed = s.Trim();
            if (trimmed.Length >= 2)
            {
                char first = trimmed[0];
                char last = trimmed[trimmed.Length - 1];
                if ((first == '"' && last == '"') ||
                    (first == '\u201C' && last == '\u201D'))
                {
                    return trimmed.Substring(1, trimmed.Length - 2).Trim();
                }
            }
            return trimmed;
        }

        /// <summary>
        /// Verifies structural integrity of the parsed script:
        /// - Profile card fields present
        /// - Every Date has reachable beats and every choice path terminates cleanly at the final beat
        ///   with zero cycles, zero dangling indices, and zero unreferenced nodes.
        /// </summary>
        public static void ValidateScript(DatingCharacterScript script, List<string> diagnostics)
        {
            if (diagnostics == null || script == null) return;

            if (string.IsNullOrWhiteSpace(script.Profile.Name))
                diagnostics.Add("Profile card is missing Name.");
            if (string.IsNullOrWhiteSpace(script.Profile.Bio))
                diagnostics.Add("Profile card is missing Bio.");
            if (script.Profile.Tags == null || script.Profile.Tags.Count == 0)
                diagnostics.Add("Profile card has 0 Tags.");

            if (script.Dates == null || script.Dates.Count == 0)
            {
                diagnostics.Add("Script contains 0 Dates.");
                return;
            }

            for (int d = 0; d < script.Dates.Count; d++)
            {
                DateScriptChapter date = script.Dates[d];
                if (date.Nodes == null || date.Nodes.Count == 0)
                {
                    diagnostics.Add($"Date {date.DateNumber} ({date.Title}) has 0 nodes.");
                    continue;
                }

                // Traverse all possible paths from node 0 and verify every path reaches the final node and terminates cleanly
                int finalNodeIdx = date.Nodes.Count - 1;
                var visited = new HashSet<int>();
                var inStack = new HashSet<int>();

                void Dfs(int idx)
                {
                    if (idx < 0 || idx >= date.Nodes.Count)
                    {
                        diagnostics.Add($"Date {date.DateNumber}: Out-of-range node index {idx}.");
                        return;
                    }
                    if (inStack.Contains(idx))
                    {
                        diagnostics.Add($"Date {date.DateNumber}: Cycle detected at node {idx} (line {date.Nodes[idx].SourceLineNumber}).");
                        return;
                    }

                    visited.Add(idx);
                    inStack.Add(idx);

                    DateScriptNode n = date.Nodes[idx];
                    if (n.Kind == DateScriptNodeKind.Choice)
                    {
                        if (n.Options.Count < 2 || n.Options.Count > 3)
                            diagnostics.Add($"Date {date.DateNumber}: Choice '{n.ChoiceId}' has {n.Options.Count} options (expected 2 or 3).");

                        for (int o = 0; o < n.Options.Count; o++)
                        {
                            int target = n.Options[o].TargetNodeIndex;
                            if (target < 0)
                            {
                                diagnostics.Add($"Date {date.DateNumber}: Choice option '{n.Options[o].BranchId}' does not lead to any beat.");
                            }
                            else
                            {
                                Dfs(target);
                            }
                        }
                    }
                    else
                    {
                        if (n.NextNodeIndex >= 0)
                        {
                            Dfs(n.NextNodeIndex);
                        }
                        else if (idx != finalNodeIdx)
                        {
                            diagnostics.Add($"Date {date.DateNumber}: Beat at node {idx} (line {n.SourceLineNumber}) terminates early before final beat {finalNodeIdx}.");
                        }
                    }

                    inStack.Remove(idx);
                }

                Dfs(0);

                if (visited.Count != date.Nodes.Count)
                {
                    diagnostics.Add($"Date {date.DateNumber} ({date.Title}): {date.Nodes.Count - visited.Count} unreachable node(s) detected.");
                }
            }
        }
    }
}
