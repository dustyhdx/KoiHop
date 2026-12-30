using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Single source of truth for Kora's signature route: Emerald Canopy Run.
    /// Zero Jump Pads: 6 full-length high-altitude treetop skyway stages (~1,150 m, ~54-62 s optimal S-Rank)
    /// built around Kora's Top-Based (1.9 / 0.7) Drift Sprinter physics: high sprint speed (12.8 m/s),
    /// long aerodynamic air-drift carry, sweeping Inertia Whip slaloms, and soaring Speed Pole sky-chains.
    /// </summary>
    public static class KoraCanopyRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 116f, -10f);
        public const float SpawnYawDeg = 0f;

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 1400f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -105f, MaxX = 105f, MinZ = -40f, MaxZ = 1240f }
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

            void AddPole(string id, float x, float y, float z, float height = 16f, float radius = 0.40f)
            {
                a.Poles.Add(new SpeedPole { Id = id, X = x, Y = y, Z = z, Height = height, Radius = radius });
            }

            // =========================================================================
            // START CANOPY PLATFORM (Y = 116, Z = -14..0)
            // =========================================================================
            AddBox("StartCanopyDeck", -8.5f, 8.5f, 113.5f, 116f, -14f, 0f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 1: EMERALD TREETOP LAUNCH (Z = 0..198, Y = 116 -> 94)
            // =========================================================================
            AddRamp("K1_CanopySlope1", -8f, 8f, 0f, 40f, 102f, 116f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K1_LaunchDeck", -8f, 8f, 99.5f, 102f, 40f, 60f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K1_SkyPole1", 0f, 102f, 64f, 16f);

            AddBox("K1_CanopyWallL", -8.2f, -6.6f, 100f, 114f, 68f, 112f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K1_CanopyWallR", 6.6f, 8.2f, 100f, 114f, 68f, 112f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K1_MidBough", -5.5f, 5.5f, 98.5f, 101f, 80f, 100f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K1_SkyPole2", 0f, 101f, 98f, 16f);

            AddBox("K1_DriftDeck", -8.5f, 8.5f, 99.5f, 102f, 114f, 138f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("K1_Slope2", -8f, 8f, 138f, 174f, 94f, 102f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K1_CP1Deck", -9f, 9f, 91.5f, 94f, 174f, 198f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 2: SKYLINE WHIP SLALOM (Z = 198..396, Y = 94 -> 76)
            // =========================================================================
            AddRamp("K2_WhipChute", -8.5f, 8.5f, 198f, 236f, 82f, 94f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K2_SlalomEntry", -8.5f, 8.5f, 79.5f, 82f, 236f, 254f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K2_EntryPole", 0f, 82f, 258f, 16f);

            AddBox("K2_IslandLeft1", -11f, 3.5f, 79.5f, 82f, 268f, 296f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K2_PoleLeft", -3.0f, 82f, 294f, 16f);
            AddBox("K2_IslandRight1", -3.5f, 11f, 79.5f, 82f, 304f, 332f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K2_PoleRight", 3.0f, 82f, 330f, 16f);
            AddBox("K2_OuterWallL", -12.8f, -11.2f, 80f, 93f, 264f, 340f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K2_OuterWallR", 11.2f, 12.8f, 80f, 93f, 264f, 340f, true, RouteSurfaceStyle.MossWallRun);

            AddBox("K2_RejoinBough", -8.5f, 8.5f, 78.5f, 81f, 342f, 362f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("K2_ExitSlope", -8f, 8f, 362f, 384f, 76f, 81f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K2_CP2Deck", -9f, 9f, 73.5f, 76f, 384f, 408f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 3: EMERALD WIND BRIDGE (Z = 408..598, Y = 76 -> 64)
            // =========================================================================
            AddRamp("K3_WindChute", -8.5f, 8.5f, 408f, 452f, 64f, 76f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K3_WindDeck", -8.5f, 8.5f, 61.5f, 64f, 452f, 470f, false, RouteSurfaceStyle.StoneDeck);

            AddPole("K3_SkyChain1", 0f, 64f, 474f, 16f);
            AddBox("K3_SteppingBough1", -5.5f, 5.5f, 61.5f, 64f, 490f, 512f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K3_SkyChain2", 0f, 64f, 510f, 16f);
            AddBox("K3_SteppingBough2", -5.5f, 5.5f, 62.5f, 65f, 528f, 550f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K3_SkyChain3", 0f, 65f, 548f, 16f);

            AddBox("K3_BridgeWallL", -8.4f, -6.8f, 62f, 76f, 480f, 566f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K3_BridgeWallR", 6.8f, 8.4f, 62f, 76f, 480f, 566f, true, RouteSurfaceStyle.MossWallRun);

            AddBox("K3_CP3Deck", -9f, 9f, 63.5f, 66f, 566f, 594f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 4: BOUGH DRIFT CORRIDOR (Z = 594..786, Y = 66 -> 46)
            // =========================================================================
            AddRamp("K4_DriftChute1", -8f, 8f, 594f, 636f, 54f, 66f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K4_Runway1", -8f, 8f, 51.5f, 54f, 636f, 662f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K4_EntryPole", 0f, 54f, 665f, 16f);

            AddBox("K4_TrunkWallL", -7.4f, -5.8f, 52f, 66f, 666f, 712f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K4_TrunkWallR", 5.8f, 7.4f, 52f, 66f, 666f, 712f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K4_TrunkFloor", -5.8f, 5.8f, 51.5f, 54f, 672f, 704f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K4_TrunkPole", 0f, 54f, 702f, 16f);

            AddBox("K4_MidTerrace", -9f, 9f, 51.5f, 54f, 716f, 740f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("K4_DriftChute2", -8f, 8f, 740f, 768f, 46f, 54f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K4_CP4Deck", -9f, 9f, 43.5f, 46f, 768f, 794f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 5: FLOATING ISLES SKYWAY (Z = 794..974, Y = 46 -> 38)
            // =========================================================================
            AddRamp("K5_LaunchSlope", -8f, 8f, 794f, 832f, 36f, 46f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K5_TakeoffDeck", -8f, 8f, 33.5f, 36f, 832f, 850f, false, RouteSurfaceStyle.StoneDeck);

            AddPole("K5_IslePole1", 0f, 36f, 854f, 16f);
            AddBox("K5_FloatIsle1", -9.5f, 4.0f, 35.5f, 38f, 868f, 894f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K5_IslePole2", -2.5f, 38f, 892f, 16f);
            AddBox("K5_FloatIsle2", -4.0f, 9.5f, 36.5f, 39f, 906f, 934f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K5_IslePole3", 2.5f, 39f, 932f, 16f);

            AddBox("K5_FloatWallL", -11.5f, -9.8f, 36f, 50f, 864f, 946f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K5_FloatWallR", 9.8f, 11.5f, 36f, 50f, 864f, 946f, true, RouteSurfaceStyle.MossWallRun);

            AddBox("K5_CP5Deck", -9f, 9f, 36.5f, 39f, 946f, 974f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 6: CROWN CANOPY FINALE (Z = 974..1176, Y = 39 -> 36)
            // =========================================================================
            AddRamp("K6_CrownChute", -8.5f, 8.5f, 974f, 1022f, 25f, 39f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K6_ApproachDeck", -8.5f, 8.5f, 22.5f, 25f, 1022f, 1044f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K6_PreCrownPole", 0f, 25f, 1048f, 16f);

            AddBox("K6_FinalWallL", -8.2f, -6.6f, 25f, 41f, 1056f, 1120f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K6_FinalWallR", 6.6f, 8.2f, 25f, 41f, 1056f, 1120f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K6_MidCatch", -5.5f, 5.5f, 25.5f, 28f, 1064f, 1086f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K6_CrownPole1", 0f, 28f, 1084f, 16f);
            AddBox("K6_CrownBridge", -5.5f, 5.5f, 29.5f, 32f, 1100f, 1118f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("K6_CrownPole2", 0f, 32f, 1116f, 16f);

            // Unobstructed Sunlit Emerald Finish Canopy Terrace (Y = 36, Z = 1130..1182)
            AddBox("K6_FinishCanopy", -11.5f, 11.5f, 33f, 36f, 1130f, 1182f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "emerald-canopy-run",
                routeName = "Emerald Canopy Run",
                characterId = "kora",
                parTimeMs = 70000,
                twoStarTimeMs = 96000,
                styleTarget = 3800,
                threeStarMinPeakStyleRank = StyleRank.S,
                threeStarRequiresZeroFalls = true,
                voidKillY = -12f,
                startSectionName = "Stage 1 · Emerald Treetop Launch",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 119f, 0f),
                    TriggerHalfExtents = new Vector3(9.0f, 5.0f, 3.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Stage 2 · Skyline Whip Slalom",
                        TriggerCenter = new Vector3(0f, 98f, 186f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 94f, 184f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Stage 3 · Emerald Wind Bridge",
                        TriggerCenter = new Vector3(0f, 80f, 396f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 76f, 394f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Stage 4 · Bough Drift Corridor",
                        TriggerCenter = new Vector3(0f, 70f, 580f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 66f, 578f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 3,
                        Label = "CP 4",
                        SectionName = "Stage 5 · Floating Isles Skyway",
                        TriggerCenter = new Vector3(0f, 50f, 780f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 46f, 778f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 4,
                        Label = "CP 5",
                        SectionName = "Stage 6 · Crown Canopy Finale",
                        TriggerCenter = new Vector3(0f, 43f, 960f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 39f, 958f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 41.5f, 1158f),
                    TriggerHalfExtents = new Vector3(12.0f, 8.0f, 22.0f)
                }
            };
        }
    }
}
