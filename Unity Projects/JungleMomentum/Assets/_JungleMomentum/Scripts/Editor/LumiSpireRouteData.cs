using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Single source of truth for Lumi's signature route: Spire Vine Ascent.
    /// Zero Jump Pads: 6 full-length soaring vertical spire-climbing stages (~880 m horizontal,
    /// climbing continuously from Y = 4 m to Y = 114 m above the clouds, ~54-62 s optimal S-Rank)
    /// built around Lumi's Minimal-Physics Acrobat (0.6 / 0.6) kit: rapid uphill sprint ramps,
    /// tight paired wall-kick chimneys (1.25x kick, 0.68x cooldown), razor air-carves, and upward Speed Poles!
    /// </summary>
    public static class LumiSpireRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 4f, -10f);
        public const float SpawnYawDeg = 0f;

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 1200f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -95f, MaxX = 95f, MinZ = -40f, MaxZ = 1020f }
            };

            var bs = new List<RouteBoxSpec>();
            var rs = new List<RouteRampSpec>();
            arena = a;
            boxSpecs = bs;
            rampSpecs = rs;

            void AddBox(string id, float minX, float maxX, float minY, float maxY, float minZ, float maxZ, bool wallRun, RouteSurfaceStyle style)
            {
                var b = new ArenaBox
                {
                    Id = id, MinX = minX, MaxX = maxX, MinY = minY, MaxY = maxY, MinZ = minZ, MaxZ = maxZ, WallRunnable = wallRun
                };
                a.Boxes.Add(b);
                bs.Add(new RouteBoxSpec { Box = b, Style = style });
            }

            void AddRamp(string id, float minX, float maxX, float minZ, float maxZ, float baseY, float topY, RampRiseDir dir, RouteSurfaceStyle style)
            {
                var r = new ArenaRamp
                {
                    Id = id, MinX = minX, MaxX = maxX, MinZ = minZ, MaxZ = maxZ, BaseY = baseY, TopY = topY, RiseDir = dir
                };
                a.Ramps.Add(r);
                rs.Add(new RouteRampSpec { Ramp = r, Style = style });
            }

            void AddPole(string id, float x, float y, float z, float height = 16f, float radius = 0.38f)
            {
                a.Poles.Add(new SpeedPole { Id = id, X = x, Y = y, Z = z, Height = height, Radius = radius });
            }

            // =========================================================================
            // START BASE PLATFORM (Y = 4, Z = -14..0)
            // =========================================================================
            AddBox("L_StartDeck", -7.5f, 7.5f, 1.5f, 4f, -14f, 0f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 1: LOWER VINE STEPS & FIRST CHIMNEY (Z = 0..146, Y = 4 -> 22)
            // =========================================================================
            AddRamp("L1_SprintClimb1", -6.5f, 6.5f, 0f, 28f, 4f, 10f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L1_Terrace1", -6.5f, 6.5f, 7.5f, 10f, 28f, 42f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("L1_ChimneyWallL", -5.0f, -3.6f, 9f, 26f, 42f, 84f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L1_ChimneyWallR", 3.6f, 5.0f, 9f, 26f, 42f, 84f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("L1_VinePole1", 0f, 10f, 45f, 16f);
            AddBox("L1_MidPerch1", -4.5f, 4.5f, 12.5f, 15f, 56f, 72f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L1_VinePole2", 0f, 15f, 70f, 16f);

            AddBox("L1_UpperStep", -6.5f, 6.5f, 16.5f, 19f, 84f, 104f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("L1_SprintClimb2", -6.5f, 6.5f, 104f, 126f, 19f, 22f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L1_CP1Deck", -7.5f, 7.5f, 19.5f, 22f, 126f, 148f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 2: SUNLIT SWITCHBACK TERRACES (Z = 148..296, Y = 22 -> 40)
            // =========================================================================
            AddRamp("L2_ClimbRamp1", -6.5f, 6.5f, 148f, 174f, 22f, 28f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L2_Deck1", -6.5f, 6.5f, 25.5f, 28f, 174f, 188f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L2_Pole1", 0f, 28f, 191f, 16f);

            AddBox("L2_PerchLeft", -8.5f, 3.5f, 30.5f, 33f, 200f, 220f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L2_PoleLeft", -2.0f, 33f, 218f, 16f);
            AddBox("L2_PerchRight", -3.5f, 8.5f, 34.5f, 37f, 228f, 248f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("L2_ChimneyWallL", -5.2f, -3.8f, 35f, 52f, 248f, 282f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L2_ChimneyWallR", 3.8f, 5.2f, 35f, 52f, 248f, 282f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("L2_PoleRight", 0f, 37f, 252f, 16f);

            AddBox("L2_CP2Deck", -7.5f, 7.5f, 37.5f, 40f, 272f, 298f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 3: EMERALD CHIMNEY ASCENT (Z = 298..444, Y = 40 -> 58)
            // =========================================================================
            AddRamp("L3_ClimbRamp", -6.5f, 6.5f, 298f, 326f, 40f, 46f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L3_EntryDeck", -6.5f, 6.5f, 43.5f, 46f, 326f, 342f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("L3_ShaftWallL", -5.0f, -3.6f, 45f, 68f, 342f, 414f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L3_ShaftWallR", 3.6f, 5.0f, 45f, 68f, 342f, 414f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("L3_ShaftPole1", 0f, 46f, 346f, 16f);
            AddBox("L3_ShaftPerch1", -4.5f, 4.5f, 49.5f, 52f, 358f, 376f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L3_ShaftPole2", 0f, 52f, 374f, 16f);
            AddBox("L3_ShaftPerch2", -4.5f, 4.5f, 53.5f, 56f, 388f, 406f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L3_ShaftPole3", 0f, 56f, 404f, 16f);

            AddBox("L3_CP3Deck", -7.5f, 7.5f, 55.5f, 58f, 418f, 446f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 4: CLOUDBRIDGE AERIALS (Z = 446..592, Y = 58 -> 76)
            // =========================================================================
            AddRamp("L4_CloudRamp", -6.5f, 6.5f, 446f, 474f, 58f, 64f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L4_CloudDeck", -6.5f, 6.5f, 61.5f, 64f, 474f, 490f, false, RouteSurfaceStyle.StoneDeck);

            // Crisp acrobatic sprint-jump stepping spires (+1.0m rise, 5m gap!)
            AddBox("L4_SpireStone1", -5.5f, 5.5f, 62.5f, 65.0f, 495f, 512f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("L4_SpireStone2", -5.5f, 5.5f, 63.5f, 66.0f, 517f, 534f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L4_CloudPole1", 0f, 66f, 537f, 16f);

            AddBox("L4_CloudWallL", -5.2f, -3.8f, 65f, 84f, 538f, 576f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L4_CloudWallR", 3.8f, 5.2f, 65f, 84f, 538f, 576f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L4_CloudPerch", -4.8f, 4.8f, 68.5f, 71f, 548f, 564f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L4_CloudPole2", 0f, 71f, 562f, 16f);

            AddBox("L4_CP4Deck", -7.5f, 7.5f, 73.5f, 76f, 574f, 600f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 5: SKYWARD SPIRE GAUNTLET (Z = 600..744, Y = 76 -> 94)
            // =========================================================================
            AddRamp("L5_GauntletRamp", -6.5f, 6.5f, 600f, 628f, 76f, 82f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L5_GauntletDeck", -6.5f, 6.5f, 79.5f, 82f, 628f, 642f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L5_GauntletPole1", 0f, 82f, 645f, 16f);

            AddBox("L5_PerchA", -8f, 3.5f, 84.5f, 87f, 656f, 676f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L5_GauntletPole2", -2.0f, 87f, 674f, 16f);
            AddBox("L5_PerchB", -3.5f, 8f, 88.5f, 91f, 684f, 704f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("L5_ChimneyWallL", -5.0f, -3.6f, 89f, 106f, 704f, 738f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L5_ChimneyWallR", 3.6f, 5.0f, 89f, 106f, 704f, 738f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("L5_GauntletPole3", 0f, 91f, 708f, 16f);

            AddBox("L5_CP5Deck", -7.5f, 7.5f, 91.5f, 94f, 724f, 752f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 6: CROWN SUMMIT ASCENT (Z = 752..916, Y = 94 -> 114)
            // =========================================================================
            AddRamp("L6_SummitRamp", -6.5f, 6.5f, 752f, 784f, 94f, 100f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L6_ApproachDeck", -6.5f, 6.5f, 97.5f, 100f, 784f, 800f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("L6_SummitWallL", -5.2f, -3.8f, 99f, 120f, 800f, 858f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L6_SummitWallR", 3.8f, 5.2f, 99f, 120f, 800f, 858f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("L6_CrownPole1", 0f, 100f, 804f, 16f);
            AddBox("L6_MidPerch", -4.8f, 4.8f, 104.5f, 107f, 818f, 838f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("L6_CrownPole2", 0f, 107f, 836f, 16f);

            // Unobstructed Sky-High Spire Summit Finish Sanctuary (Y = 111, Z = 850..906)
            AddBox("L6_FinishSummit", -11.5f, 11.5f, 108f, 111f, 850f, 906f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "spire-vine-ascent",
                routeName = "Spire Vine Ascent",
                characterId = "lumi",
                parTimeMs = 72000,
                twoStarTimeMs = 98000,
                styleTarget = 3500,
                threeStarMinPeakStyleRank = StyleRank.S,
                threeStarRequiresZeroFalls = true,
                voidKillY = -14f,
                startSectionName = "Stage 1 · Lower Vine Steps",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 7.5f, 0f),
                    TriggerHalfExtents = new Vector3(8.0f, 5.0f, 3.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Stage 2 · Sunlit Switchback Terraces",
                        TriggerCenter = new Vector3(0f, 26f, 136f),
                        TriggerHalfExtents = new Vector3(8.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 22f, 134f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Stage 3 · Emerald Chimney Ascent",
                        TriggerCenter = new Vector3(0f, 44f, 284f),
                        TriggerHalfExtents = new Vector3(8.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 40f, 282f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Stage 4 · Cloudbridge Aerials",
                        TriggerCenter = new Vector3(0f, 62f, 432f),
                        TriggerHalfExtents = new Vector3(8.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 58f, 430f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 3,
                        Label = "CP 4",
                        SectionName = "Stage 5 · Skyward Spire Gauntlet",
                        TriggerCenter = new Vector3(0f, 80f, 586f),
                        TriggerHalfExtents = new Vector3(8.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 76f, 584f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 4,
                        Label = "CP 5",
                        SectionName = "Stage 6 · Crown Summit Ascent",
                        TriggerCenter = new Vector3(0f, 98f, 738f),
                        TriggerHalfExtents = new Vector3(8.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 94f, 736f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 116.5f, 880f),
                    TriggerHalfExtents = new Vector3(12.0f, 8.0f, 22.0f)
                }
            };
        }
    }
}
