using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Non-destructive scene UI updater + automated parser validator for the plain-text dating script pipeline.
    /// - Updates JungleHub SmartphoneHud Profile Page with 3rd Tag pill, frosted Bio Card, and Date 1/2/3 Replay row.
    /// - Updates all 4 Route scenes' DateSceneHud with the Date Chapter Header pill and extended-passage sizing.
    /// - Never modifies any locked VRM, mesh asset, Poiyomi material, physics constant, route collider, or audio setup.
    /// </summary>
    public static class DatingScriptIntegrationBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string UiDir = RootDir + "/Art/UI";
        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private static readonly Color GlassDeep = Hex("#0E131C", 0.90f);
        private static readonly Color GlassCard = Hex("#1A2130", 0.92f);
        private static readonly Color HairlineRim = new Color(0.97f, 0.94f, 0.88f, 0.16f);
        private static readonly Color TextPrimary = Hex("#F7F6F2");
        private static readonly Color TextSecondary = Hex("#CBD4E4");
        private static readonly Color TextMuted = Hex("#A4B0C6");
        private static readonly Color SunGold = Hex("#F2C44D");

        [CliCommand("apply-dating-script-ui", "Wire Smartphone Bio/3-Tags/Replay row in JungleHub and Date Chapter Header + extended dialogue sizing across all 4 route scenes", MainThreadRequired = true)]
        public static string ApplyDatingScriptUi()
        {
            var sb = new StringBuilder();
            sb.AppendLine(UpdateHubSmartphoneProfileUi());

            string[] routeScenes = { SolanaRoutePath, KoraRoutePath, VexaRoutePath, LumiRoutePath };
            foreach (string path in routeScenes)
                sb.AppendLine(UpdateRouteDateSceneHudUi(path));

            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string report = "=== DATING SCRIPT UI UPDATE COMPLETE ===\n" + sb;
            Debug.Log(report);
            return report;
        }

        [CliCommand("verify-dating-scripts", "Run automated validation on solana_dating_script.txt parsing, branching/merge completeness, Kora/Vexa/Lumi fallbacks, Poiyomi locks, and 0 AudioSources", MainThreadRequired = true)]
        public static string VerifyDatingScripts()
        {
            var errors = new List<string>();
            var sb = new StringBuilder();

            DatingScriptParser.ClearCache();

            // 1. Validate Solana's plain-text script parses with 0 warnings/errors
            TextAsset solanaAsset = Resources.Load<TextAsset>($"{DatingScriptParser.ResourcesFolder}/solana_dating_script");
            if (solanaAsset == null)
            {
                errors.Add("Missing Resources/Dialogue/solana_dating_script.txt");
            }
            else
            {
                var diagnostics = new List<string>();
                DatingCharacterScript solana = DatingScriptParser.Parse("solana", solanaAsset.text, diagnostics);
                if (diagnostics.Count > 0)
                {
                    foreach (string d in diagnostics)
                        errors.Add($"Parser diagnostic: {d}");
                }

                // Profile card assertions
                if (!string.Equals(solana.Profile.Name, "Solana", StringComparison.Ordinal))
                    errors.Add($"Profile Name mismatch: '{solana.Profile.Name}'");
                if (!solana.Profile.Bio.Contains("ring the bells") || !solana.Profile.Bio.Contains("four o'clock"))
                    errors.Add($"Profile Bio mismatch: '{solana.Profile.Bio}'");
                string[] expectedTags = { "Strong Tea", "Ferry Watching", "Mends Things" };
                if (solana.Profile.Tags.Count != 3 ||
                    solana.Profile.Tags[0] != expectedTags[0] ||
                    solana.Profile.Tags[1] != expectedTags[1] ||
                    solana.Profile.Tags[2] != expectedTags[2])
                {
                    errors.Add($"Profile Tags mismatch: [{string.Join(", ", solana.Profile.Tags)}]");
                }

                sb.AppendLine($"[OK] Profile: {solana.Profile.Name} | Tags: {string.Join(" | ", solana.Profile.Tags)} | Bio: \"{solana.Profile.Bio}\"");

                // All 3 Dates + 6 choice groups + exhaustive branch traversal
                string[] expectedTitles = { "FOUR O'CLOCK", "LOOSE THREADS", "THE LAST FERRY" };
                string[,] expectedChoices =
                {
                    { "D1-C1", "D1-C2" },
                    { "D2-C1", "D2-C2" },
                    { "D3-C1", "D3-C2" }
                };
                int[,] expectedOptionCounts =
                {
                    { 3, 2 },
                    { 3, 3 },
                    { 3, 3 }
                };

                if (solana.Dates.Count != 3)
                {
                    errors.Add($"Expected 3 Dates, got {solana.Dates.Count}");
                }
                else
                {
                    int totalPathsVerified = 0;
                    int youLineCount = 0;
                    int italicCueBeatCount = 0;
                    int actionOnlyBeatCount = 0;
                    var seenExpressions = new HashSet<DateExpressionTag>();
                    var seenCameras = new HashSet<DateCameraTag>();

                    for (int d = 0; d < 3; d++)
                    {
                        DateScriptChapter ch = solana.Dates[d];
                        if (ch.DateNumber != d + 1 || ch.HeartNumber != d + 1)
                            errors.Add($"Date {d + 1} header numbers mismatch: Date={ch.DateNumber}, Heart={ch.HeartNumber}");
                        if (!string.Equals(ch.Title, expectedTitles[d], StringComparison.OrdinalIgnoreCase))
                            errors.Add($"Date {d + 1} title mismatch: '{ch.Title}' vs '{expectedTitles[d]}'");
                        if (string.IsNullOrWhiteSpace(ch.Subtitle))
                            errors.Add($"Date {d + 1} missing subtitle comment.");

                        if (ch.ChoiceIds.Count != 2 ||
                            ch.ChoiceIds[0] != expectedChoices[d, 0] ||
                            ch.ChoiceIds[1] != expectedChoices[d, 1])
                        {
                            errors.Add($"Date {d + 1} Choice IDs mismatch: [{string.Join(", ", ch.ChoiceIds)}]");
                        }

                        if (ch.MergeIds.Count != 2 ||
                            ch.MergeIds[0] != expectedChoices[d, 0] ||
                            ch.MergeIds[1] != expectedChoices[d, 1])
                        {
                            errors.Add($"Date {d + 1} Merge IDs mismatch: [{string.Join(", ", ch.MergeIds)}]");
                        }

                        // Verify option counts, rich text, You: lines, expressions, cameras
                        int choiceCursor = 0;
                        for (int n = 0; n < ch.Nodes.Count; n++)
                        {
                            DateScriptNode node = ch.Nodes[n];
                            if (node.Kind == DateScriptNodeKind.Choice)
                            {
                                int expCount = expectedOptionCounts[d, choiceCursor];
                                if (node.Options.Count != expCount)
                                    errors.Add($"Choice {node.ChoiceId}: expected {expCount} options, got {node.Options.Count}");
                                foreach (var opt in node.Options)
                                {
                                    if (opt.FormattedRichText.Contains("*"))
                                        errors.Add($"Choice {opt.BranchId} leaked raw '*': {opt.FormattedRichText}");
                                }
                                choiceCursor++;
                            }
                            else
                            {
                                if (node.FormattedRichText.Contains("*"))
                                    errors.Add($"Date {ch.DateNumber} line {node.SourceLineNumber} leaked raw '*': {node.FormattedRichText}");
                                if (node.IsPlayerLine) youLineCount++;
                                if (node.FormattedRichText.Contains("<i>")) italicCueBeatCount++;
                                if (node.IsActionOnly) actionOnlyBeatCount++;
                                seenExpressions.Add(node.Expression);
                                seenCameras.Add(node.Camera);
                            }
                        }

                        // Exhaustively walk every branch combination from node 0 -> final beat
                        int finalIdx = ch.Nodes.Count - 1;
                        int paths = CountAndVerifyAllPaths(ch, 0, finalIdx, new HashSet<int>(), errors);
                        totalPathsVerified += paths;

                        sb.AppendLine($"[OK] Date {ch.DateNumber} ({ch.HeartNumber}H): {ch.Title} | Beats={ch.CountBeats()} | Choices={ch.ChoiceIds.Count} | Merges={ch.MergeIds.Count} | CompletePaths={paths}");
                    }

                    // Verify all 8 expression tags and both camera tags are present in Solana's script
                    if (seenExpressions.Count != 8)
                        errors.Add($"Expected all 8 expression tags across Solana's script, found {seenExpressions.Count}: {string.Join(", ", seenExpressions)}");
                    if (!seenCameras.Contains(DateCameraTag.Medium) || !seenCameras.Contains(DateCameraTag.CloseUp))
                        errors.Add("Expected both medium and close-up camera tags.");

                    sb.AppendLine($"[OK] Coverage: YouLines={youLineCount}, ItalicCueBeats={italicCueBeatCount}, ActionOnlyBeats={actionOnlyBeatCount}, Expressions={seenExpressions.Count}/8, Cameras={seenCameras.Count}/2, TotalCompletePaths={totalPathsVerified}");

                    // Verify Heart progression mapping (0->Date 1, 1->Date 2, 2->Date 3, 3->Date 3)
                    if (solana.GetDateForCurrentHearts(0)?.DateNumber != 1 ||
                        solana.GetDateForCurrentHearts(1)?.DateNumber != 2 ||
                        solana.GetDateForCurrentHearts(2)?.DateNumber != 3 ||
                        solana.GetDateForCurrentHearts(3)?.DateNumber != 3)
                    {
                        errors.Add("Heart progression mapping failed (expected 0->1, 1->2, 2->3, 3->3).");
                    }
                    else
                    {
                        sb.AppendLine("[OK] Heart progression mapping: 0H->Date1, 1H->Date2, 2H->Date3, 3H->Date3");
                    }
                }
            }

            // 2. Verify Kora, Vexa, and Lumi gracefully fall back with zero errors/nulls
            string[] fallbackChars = { "kora", "vexa", "lumi" };
            foreach (string cid in fallbackChars)
            {
                bool hasScript = DatingScriptParser.TryGetScript(cid, out DatingCharacterScript s, forceReload: true);
                if (hasScript)
                {
                    sb.AppendLine($"[INFO] {cid} already has a .txt script loaded ({s.Dates.Count} dates).");
                }
                else
                {
                    string name = DateDialogueData.GetDisplayName(cid);
                    var opener = DateDialogueData.GetRankOpener(cid, ChemistryRank.S, 50000, 3000);
                    var choices = DateDialogueData.GetChoices(cid);
                    var ending = DateDialogueData.EvaluateEnding(cid, ChemistryRank.S, +1);
                    if (string.IsNullOrEmpty(name) || opener == null || opener.Length == 0 ||
                        choices == null || choices.Length == 0 || ending.Beats == null || ending.Beats.Length == 0)
                    {
                        errors.Add($"Fallback data for '{cid}' returned null/empty.");
                    }
                    else
                    {
                        sb.AppendLine($"[OK] Fallback '{cid}': Name={name}, OpenerBeats={opener.Length}, Choices={choices.Length}, Ending='{ending.Title}'");
                    }
                }
            }

            // 3. Hard-lock audit: Poiyomi locked materials across Assets/_JungleMomentum
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { RootDir });
            int poiTotal = 0, poiLocked = 0;
            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null && m.shader != null && m.shader.name.Contains("Poiyomi"))
                {
                    poiTotal++;
                    if (m.shader.name.Contains("Locked") || m.shader.name.Contains("Hidden/Locked"))
                        poiLocked++;
                }
            }
            sb.AppendLine($"[OK] Poiyomi Locked Materials: {poiLocked}/{poiTotal}");
            if (poiLocked != poiTotal)
                errors.Add($"Unlocked Poiyomi materials detected: {poiLocked}/{poiTotal}");

            // 4. Verify 0 AudioSources in currently open scene
            int audioSources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;
            sb.AppendLine($"[OK] Active Scene AudioSources: {audioSources}");
            if (audioSources > 0)
                errors.Add($"Found {audioSources} AudioSource(s) in active scene.");

            if (errors.Count > 0)
            {
                string failReport = "=== DATING SCRIPT VERIFICATION FAILED ===\n" + sb + "\nERRORS:\n- " + string.Join("\n- ", errors);
                Debug.LogError(failReport);
                throw new InvalidOperationException(failReport);
            }

            string passReport = "=== DATING SCRIPT VERIFICATION PASSED (0 WARNINGS, 0 ERRORS) ===\n" + sb;
            Debug.Log(passReport);
            return passReport;
        }

        private static int CountAndVerifyAllPaths(
            DateScriptChapter ch,
            int idx,
            int finalIdx,
            HashSet<int> stack,
            List<string> errors)
        {
            if (idx < 0 || idx >= ch.Nodes.Count)
            {
                errors.Add($"Date {ch.DateNumber}: Invalid node index {idx}.");
                return 0;
            }
            if (!stack.Add(idx))
            {
                errors.Add($"Date {ch.DateNumber}: Cycle at node {idx}.");
                return 0;
            }

            int total = 0;
            DateScriptNode node = ch.Nodes[idx];
            if (node.Kind == DateScriptNodeKind.Choice)
            {
                for (int o = 0; o < node.Options.Count; o++)
                {
                    total += CountAndVerifyAllPaths(ch, node.Options[o].TargetNodeIndex, finalIdx, stack, errors);
                }
            }
            else if (node.NextNodeIndex >= 0)
            {
                total = CountAndVerifyAllPaths(ch, node.NextNodeIndex, finalIdx, stack, errors);
            }
            else
            {
                if (idx != finalIdx)
                    errors.Add($"Date {ch.DateNumber}: Path ended prematurely at node {idx} (expected final beat {finalIdx}).");
                total = 1;
            }

            stack.Remove(idx);
            return total;
        }

        // =========================================================================
        // JUNGLE HUB SMARTPHONE PROFILE CARD UI UPDATE
        // =========================================================================

        private static string UpdateHubSmartphoneProfileUi()
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            var phone = UnityEngine.Object.FindAnyObjectByType<SmartphoneHud>();
            if (phone == null)
                return "[JungleHub] Skipped (no SmartphoneHud found)";

            var so = new SerializedObject(phone);
            GameObject profilePageGo = so.FindProperty("profilePageRoot")?.objectReferenceValue as GameObject;
            if (profilePageGo == null)
                return "[JungleHub] Skipped (no profilePageRoot found)";

            Transform pp = profilePageGo.transform;
            Sprite roundedPanel = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedPanel_24.png");
            Sprite roundedBorder = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedBorder_24.png");
            Sprite pill = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedPill.png");
            Sprite pillBorder = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_PillBorder.png");

            // Refine vertical rhythm cleanly so Hero Photo, Thumbs, Stats, 3 Tags, Bio Card, Replay Row, and Start Date fit with generous spacing
            SetTopAnchored(pp.Find("HeroPhotoFrame"), new Vector2(0f, -48f), new Vector2(384f, 224f));
            for (int i = 0; i < 3; i++)
            {
                Transform thumb = pp.Find($"GalleryThumb_{i}");
                if (thumb != null)
                {
                    var rt = thumb.GetComponent<RectTransform>();
                    rt.anchoredPosition = new Vector2((i - 1) * 130f, -278f);
                    rt.sizeDelta = new Vector2(122f, 54f);
                }
            }
            SetTopAnchored(pp.Find("StatsStrip"), new Vector2(0f, -340f), new Vector2(384f, 60f));

            // Tags Row at y = -408
            Transform tag1 = pp.Find("Tag1Pill");
            Transform tag2 = pp.Find("Tag2Pill");
            if (tag1 != null) tag1.GetComponent<RectTransform>().anchoredPosition = new Vector2(2f, -408f);
            if (tag2 != null) tag2.GetComponent<RectTransform>().anchoredPosition = new Vector2(-2f, -408f);

            // Create/replace Tag3Pill cleanly right alongside Tag1 & Tag2
            DestroyChildIfExists(pp, "Tag3Pill");
            RectTransform tag3Rt = CreatePanel(pp, "Tag3Pill",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(131f, -408f), new Vector2(122f, 28f),
                new Color(1f, 0.82f, 0.30f, 0.16f), pill, raycast: false);
            TMP_Text tag3Txt = CreateTmp(tag3Rt, "Tag3Txt", "Mends Things",
                11.5f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                Vector2.zero, new Vector2(114f, 24f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            tag3Txt.enableAutoSizing = true;
            tag3Txt.fontSizeMin = 9.5f;
            tag3Txt.fontSizeMax = 11.5f;
            UnityEngine.UI.Image tag3Bg = tag3Rt.GetComponent<UnityEngine.UI.Image>();

            // Position ProConCard cleanly at y = -444 (shown for fallback characters Kora/Vexa/Lumi)
            Transform proConTf = pp.Find("ProConCard");
            if (proConTf != null)
            {
                var rt = proConTf.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, -444f);
                rt.sizeDelta = new Vector2(384f, 82f);
            }

            // Create/replace frosted BioCard at y = -444 (shown for scripted characters like Solana!)
            DestroyChildIfExists(pp, "ProfileBioCard");
            RectTransform bioCardRt = CreateGlassCard(pp, "ProfileBioCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -444f), new Vector2(384f, 82f), GlassCard, roundedPanel, roundedBorder);
            TMP_Text bioTxt = CreateTmp(bioCardRt, "BioText", "",
                13.5f, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, TextPrimary,
                Vector2.zero, new Vector2(352f, 68f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            bioTxt.textWrappingMode = TextWrappingModes.Normal;
            bioTxt.enableAutoSizing = true;
            bioTxt.fontSizeMin = 11.5f;
            bioTxt.fontSizeMax = 14f;
            bioTxt.lineSpacing = 4f;

            // Create/replace ReplayDatesRow at y = -534 (clean Date 1 / Date 2 / Date 3 replay buttons above Start Date)
            DestroyChildIfExists(pp, "ReplayDatesRow");
            var replayRowGo = new GameObject("ReplayDatesRow");
            replayRowGo.transform.SetParent(pp, false);
            var replayRowRt = replayRowGo.AddComponent<RectTransform>();
            replayRowRt.anchorMin = new Vector2(0.5f, 1f);
            replayRowRt.anchorMax = new Vector2(0.5f, 1f);
            replayRowRt.pivot = new Vector2(0.5f, 1f);
            replayRowRt.anchoredPosition = new Vector2(0f, -534f);
            replayRowRt.sizeDelta = new Vector2(384f, 54f);

            TMP_Text replayCap = CreateTmp(replayRowRt, "ReplayCaption", "REPLAY UNLOCKED DATES",
                9.5f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(4f, -8f), new Vector2(300f, 14f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            replayCap.characterSpacing = 2.5f;

            var replayBtns = new UnityEngine.UI.Button[3];
            var replayBgs = new UnityEngine.UI.Image[3];
            var replayLbls = new TMP_Text[3];

            for (int i = 0; i < 3; i++)
            {
                float bx = (i - 1) * 131f;
                RectTransform bRt = CreatePanel(replayRowRt, $"ReplayDateBtn_{i + 1}",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(bx, 0f), new Vector2(122f, 34f),
                    new Color(1f, 1f, 1f, 0.06f), pill, raycast: true);
                if (pillBorder != null)
                {
                    CreatePanel(bRt, "Rim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                        Vector2.zero, Vector2.zero, HairlineRim, pillBorder, raycast: false);
                }

                UnityEngine.UI.Image bg = bRt.GetComponent<UnityEngine.UI.Image>();
                UnityEngine.UI.Button btn = bRt.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
                cb.pressedColor = new Color(0.86f, 0.86f, 0.90f, 1f);
                cb.disabledColor = new Color(0.65f, 0.68f, 0.74f, 0.65f);
                btn.colors = cb;

                TMP_Text lbl = CreateTmp(bRt, "Label", $"Date {i + 1}",
                    12.5f, FontStyles.Bold, TextAlignmentOptions.Center, TextSecondary,
                    Vector2.zero, new Vector2(110f, 26f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                lbl.richText = true;

                replayBtns[i] = btn;
                replayBgs[i] = bg;
                replayLbls[i] = lbl;
            }

            // Ensure StartDateButton sits crisply at bottom y = 28, height = 50 (plenty of clearance below ReplayDatesRow!)
            Transform startBtnTf = pp.Find("StartDateButton");
            if (startBtnTf != null)
            {
                var rt = startBtnTf.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, 28f);
                rt.sizeDelta = new Vector2(384f, 50f);
            }

            phone.BindDatingScriptProfileExtras(
                tag3Txt, tag3Bg,
                proConTf != null ? proConTf.gameObject : null,
                bioCardRt.gameObject, bioTxt,
                replayRowGo, replayBtns, replayBgs, replayLbls);

            EditorUtility.SetDirty(phone);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            int audioCount = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;
            return $"[JungleHub] Smartphone Profile Card updated (3 Tags + BioCard + ReplayDatesRow, AudioSources={audioCount})";
        }

        // =========================================================================
        // ROUTE SCENES DATE SCENE HUD POLISH
        // =========================================================================

        private static string UpdateRouteDateSceneHudUi(string scenePath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            var dateHud = UnityEngine.Object.FindAnyObjectByType<DateSceneHud>();
            if (dateHud == null)
                return $"[{sceneName}] Skipped (no DateSceneHud found)";

            var so = new SerializedObject(dateHud);
            GameObject vnOverlay = so.FindProperty("vnOverlayRoot")?.objectReferenceValue as GameObject;
            if (vnOverlay == null)
                return $"[{sceneName}] Skipped (no vnOverlayRoot found)";

            Transform canvasRoot = vnOverlay.transform.parent;
            Sprite roundedPanel = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedPanel_24.png");
            Sprite roundedBorder = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_RoundedBorder_24.png");
            Sprite circle = AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + "/UI_Circle.png");

            // 1. Create/replace clean frosted DateChapterHeader pill top-left
            DestroyChildIfExists(canvasRoot, "DateChapterHeader");
            RectTransform headerRt = CreateGlassCard(canvasRoot, "DateChapterHeader",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -26f), new Vector2(580f, 70f), GlassDeep, roundedPanel, roundedBorder);

            RectTransform dotRt = CreatePanel(headerRt, "AccentDot",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(18f, -22f), new Vector2(10f, 10f), SunGold, circle, raycast: false);
            UnityEngine.UI.Image accentDot = dotRt.GetComponent<UnityEngine.UI.Image>();

            TMP_Text headerTitle = CreateTmp(headerRt, "HeaderTitle", "DATE 1 · FOUR O'CLOCK",
                16f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(38f, -10f), new Vector2(524f, 24f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            headerTitle.characterSpacing = 3f;

            TMP_Text headerSub = CreateTmp(headerRt, "HeaderSubtitle", "",
                12f, FontStyles.Italic, TextAlignmentOptions.TopLeft, TextSecondary,
                new Vector2(38f, -36f), new Vector2(524f, 28f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            headerSub.textWrappingMode = TextWrappingModes.Normal;
            headerSub.enableAutoSizing = true;
            headerSub.fontSizeMin = 10f;
            headerSub.fontSizeMax = 12f;

            headerRt.gameObject.SetActive(false);

            // 2. Give DateDialogueFrame & DialogueBody generous room for extended 18-25+ beat passages & inline *stage cues*
            var vnRt = vnOverlay.GetComponent<RectTransform>();
            if (vnRt != null)
            {
                vnRt.anchoredPosition = new Vector2(0f, 28f);
                vnRt.sizeDelta = new Vector2(1160f, 192f);
            }

            TMP_Text bodyTxt = so.FindProperty("dialogueBodyText")?.objectReferenceValue as TMP_Text;
            if (bodyTxt != null)
            {
                bodyTxt.rectTransform.anchoredPosition = new Vector2(36f, -32f);
                bodyTxt.rectTransform.sizeDelta = new Vector2(1088f, 128f);
                bodyTxt.textWrappingMode = TextWrappingModes.Normal;
                bodyTxt.enableAutoSizing = true;
                bodyTxt.fontSizeMin = 17.5f;
                bodyTxt.fontSizeMax = 22.5f;
                bodyTxt.lineSpacing = 6f;
                bodyTxt.richText = true;
            }

            // Expand RunSummaryPill slightly so "DATE 1 · FOUR O'CLOCK · Rank S" fits with room to spare
            Transform summaryPill = vnOverlay.transform.Find("RunSummaryPill");
            if (summaryPill != null)
            {
                var srt = summaryPill.GetComponent<RectTransform>();
                srt.sizeDelta = new Vector2(372f, 30f);
                TMP_Text st = summaryPill.GetComponentInChildren<TMP_Text>();
                if (st != null)
                {
                    st.rectTransform.sizeDelta = new Vector2(352f, 24f);
                    st.enableAutoSizing = true;
                    st.fontSizeMin = 10f;
                    st.fontSizeMax = 12f;
                }
            }

            // 3. Give Choice Pills extra height/width + autosize for 2- and 3-option prompts
            GameObject choicesGo = so.FindProperty("choicesContainer")?.objectReferenceValue as GameObject;
            if (choicesGo != null)
            {
                var crt = choicesGo.GetComponent<RectTransform>();
                crt.sizeDelta = new Vector2(584f, 336f);
                crt.anchoredPosition = new Vector2(-52f, 76f);

                for (int i = 0; i < 3; i++)
                {
                    Transform pillTf = choicesGo.transform.Find($"ChoicePill_{i}");
                    if (pillTf == null) continue;
                    var prt = pillTf.GetComponent<RectTransform>();
                    prt.sizeDelta = new Vector2(576f, 92f);
                    TMP_Text lbl = pillTf.Find("ChoiceLabel")?.GetComponent<TMP_Text>();
                    if (lbl != null)
                    {
                        lbl.rectTransform.anchoredPosition = new Vector2(22f, -34f);
                        lbl.rectTransform.sizeDelta = new Vector2(532f, 50f);
                        lbl.textWrappingMode = TextWrappingModes.Normal;
                        lbl.enableAutoSizing = true;
                        lbl.fontSizeMin = 13.5f;
                        lbl.fontSizeMax = 16.5f;
                        lbl.richText = true;
                    }
                }
            }

            dateHud.BindDateHeader(headerRt.gameObject, accentDot, headerTitle, headerSub);
            EditorUtility.SetDirty(dateHud);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            int audioCount = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;
            return $"[{sceneName}] DateSceneHud updated (DateChapterHeader + extended passage sizing, AudioSources={audioCount})";
        }

        // =========================================================================
        // UI HELPERS
        // =========================================================================

        private static void SetTopAnchored(Transform tf, Vector2 pos, Vector2 size)
        {
            if (tf == null) return;
            var rt = tf.GetComponent<RectTransform>();
            if (rt == null) return;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            if (parent == null) return;
            Transform existing = parent.Find(name);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        private static RectTransform CreatePanel(
            Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color col, Sprite sprite, bool raycast)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = col;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0.1f
                ? UnityEngine.UI.Image.Type.Sliced
                : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = raycast;
            return rt;
        }

        private static RectTransform CreateGlassCard(
            Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color fill, Sprite fillSprite, Sprite borderSprite)
        {
            RectTransform rt = CreatePanel(parent, name, aMin, aMax, pivot, pos, size, fill, fillSprite, raycast: false);
            if (borderSprite != null)
                CreatePanel(rt, "Rim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, HairlineRim, borderSprite, raycast: false);
            return rt;
        }

        private static TMP_Text CreateTmp(
            Transform parent, string name, string text, float size, FontStyles style,
            TextAlignmentOptions align, Color col, Vector2 pos, Vector2 sizeDelta,
            Vector2 anchor, Vector2 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = col;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = alpha;
            return c;
        }
    }
}
