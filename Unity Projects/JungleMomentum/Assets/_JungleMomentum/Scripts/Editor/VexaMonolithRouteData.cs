using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Single source of truth for Vexa's signature route: Sunken Monolith Abyss.
    /// Zero Jump Pads: 6 full-length monumental obsidian chasm stages (~1,300 m, ~54-62 s optimal S-Rank)
    /// built around Vexa's Balanced Juggernaut (1.8 / 1.8) physics: unstoppable wall-run momentum (1.24x),
    /// rocket Speed Pole slingshots (1.24x), heavy Slam-Bounce plunges, and staggered wall-kick chasms.
    /// </summary>
    public static class VexaMonolithRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 136f, -10f);
        public const float SpawnYawDeg = 0f;

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 1500f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -95f, MaxX = 95f, MinZ = -40f, MaxZ = 1400f }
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
            // START MONOLITH LEDGE (Y = 136, Z = -14..0)
            // =========================================================================
            AddBox("V_StartDeck", -8f, 8f, 133.5f, 136f, -14f, 0f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 1: OBSIDIAN CHASM WALL-RUNS (Z = 0..226, Y = 136 -> 112)
            // =========================================================================
            AddRamp("V1_EntryChute", -7.5f, 7.5f, 0f, 44f, 122f, 136f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V1_TakeoffDeck", -7.5f, 7.5f, 119.5f, 122f, 44f, 64f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V1_EntryPole", 0f, 122f, 67f, 16f);

            AddBox("V1_MonolithWallL", -6.6f, -5.0f, 120f, 135f, 64f, 114f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V1_MonolithWallR", 5.0f, 6.6f, 120f, 135f, 64f, 114f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V1_MidStone", -4.8f, 4.8f, 119.5f, 122f, 78f, 98f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V1_ChasmPole1", 0f, 122f, 96f, 16f);

            AddBox("V1_BridgeDeck", -8f, 8f, 119.5f, 122f, 112f, 140f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V1_Chute2", -7.5f, 7.5f, 140f, 178f, 110f, 122f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V1_LaunchLip", -7.5f, 7.5f, 107.5f, 110f, 178f, 192f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V1_ChasmPole2", 0f, 110f, 196f, 16f);
            AddBox("V1_CP1Deck", -8.5f, 8.5f, 109.5f, 112f, 208f, 234f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 2: TECHNICAL ABYSS DROP & WALL-KICK GAUNTLET (Z = 234..450, Y = 112 -> 92)
            // =========================================================================
            // 6m gap + 8m drop -> Slam-Bounce Basin (forgiving at both sprint and slide speeds)
            AddBox("V2_DropBasin", -9f, 9f, 101.5f, 104f, 240f, 276f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V2_RecoveryRamp", -9f, -5.8f, 266f, 276f, 104f, 106.6f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("V2_VaultDeck", -8.5f, 8.5f, 104.1f, 106.6f, 276f, 300f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V2_EntryPole", 0f, 106.6f, 303f, 16f);

            AddBox("V2_KickWallL1", -6.4f, -4.8f, 104f, 120f, 300f, 340f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V2_KickWallR1", 4.8f, 6.4f, 104f, 120f, 316f, 358f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V2_MidMonolith1", -4.8f, 4.8f, 103.5f, 106f, 316f, 338f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V2_AbyssPole1", 0f, 106f, 336f, 16f);

            AddBox("V2_RunwayDeck", -8f, 8f, 103.5f, 106f, 354f, 380f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V2_AbyssChute", -7.5f, 7.5f, 380f, 422f, 92f, 106f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V2_CP2Deck", -8.5f, 8.5f, 89.5f, 92f, 422f, 450f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 3: TITAN CHUTE & TWIN PILLARS (Z = 450..672, Y = 92 -> 64)
            // =========================================================================
            AddRamp("V3_TitanChute", -8f, 8f, 450f, 502f, 74f, 92f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V3_TitanRunway", -8f, 8f, 71.5f, 74f, 502f, 524f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("V3_PillarWallL", -6.8f, -5.2f, 72f, 87f, 524f, 580f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V3_PillarWallR", 5.2f, 6.8f, 72f, 87f, 524f, 580f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("V3_TitanPole1", 0f, 74f, 528f, 16f);
            AddBox("V3_MidSlab", -5f, 5f, 71.5f, 74f, 546f, 568f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V3_TitanPole2", 0f, 74f, 566f, 16f);

            AddBox("V3_UpperSlab", -8.5f, 8.5f, 72.5f, 75f, 584f, 610f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V3_DropChute", -7.5f, 7.5f, 610f, 646f, 64f, 75f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V3_CP3Deck", -8.5f, 8.5f, 61.5f, 64f, 646f, 674f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 4: SUNKEN CAUSEWAY (Z = 674..894, Y = 64 -> 46)
            // =========================================================================
            AddBox("V4_SlamBasin1", -9f, 9f, 53.5f, 56f, 680f, 716f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V4_RecRamp1", 5.8f, 9f, 706f, 716f, 56f, 58.5f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("V4_Causeway1", -8.5f, 8.5f, 56f, 58.5f, 716f, 742f, false, RouteSurfaceStyle.StoneDeck);

            AddRamp("V4_CausewayChute", -7.5f, 7.5f, 742f, 788f, 44f, 58.5f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V4_LintelDeck", -7.5f, 7.5f, 41.5f, 44f, 788f, 818f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("V4_LowLintel", -7.5f, 7.5f, 45.35f, 48.8f, 798f, 801f, false, RouteSurfaceStyle.TempleLintel);
            AddBox("V4_LintelPillarL", -9.2f, -7.5f, 41.5f, 49.5f, 798f, 801f, false, RouteSurfaceStyle.AccentPillar);
            AddBox("V4_LintelPillarR", 7.5f, 9.2f, 41.5f, 49.5f, 798f, 801f, false, RouteSurfaceStyle.AccentPillar);

            AddPole("V4_CausewayPole1", 0f, 44f, 822f, 16f);
            AddBox("V4_WallL", -6.8f, -5.2f, 43f, 58f, 824f, 868f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V4_WallR", 5.2f, 6.8f, 43f, 58f, 824f, 868f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V4_MidCatch", -5f, 5f, 42.5f, 45f, 838f, 856f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V4_CausewayPole2", 0f, 45f, 854f, 16f);
            AddBox("V4_CP4Deck", -8.5f, 8.5f, 43.5f, 46f, 866f, 894f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 5: RIFT CROSSING (Z = 894..1106, Y = 46 -> 28)
            // =========================================================================
            AddRamp("V5_RiftChute", -8f, 8f, 894f, 944f, 30f, 46f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V5_RiftTakeoff", -8f, 8f, 27.5f, 30f, 944f, 964f, false, RouteSurfaceStyle.StoneDeck);

            AddPole("V5_RiftPole1", 0f, 30f, 968f, 16f);
            AddBox("V5_RiftWallL", -6.8f, -5.2f, 28f, 43f, 972f, 1018f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V5_RiftIsland1", -5f, 5f, 27.5f, 30f, 984f, 1006f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V5_RiftPole2", 0f, 30f, 1004f, 16f);
            AddBox("V5_RiftWallR", 5.2f, 6.8f, 28f, 43f, 1010f, 1058f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V5_RiftIsland2", -5f, 5f, 26.5f, 29f, 1024f, 1046f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V5_RiftPole3", 0f, 29f, 1044f, 16f);

            AddBox("V5_CP5Deck", -8.5f, 8.5f, 25.5f, 28f, 1064f, 1094f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 6: SUNKEN CORE PLUNGE & MONOLITH ALTAR (Z = 1094..1326, Y = 28 -> 20)
            // =========================================================================
            AddRamp("V6_CoreChute", -8f, 8f, 1094f, 1148f, 10f, 28f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V6_CoreLip", -8f, 8f, 7.5f, 10f, 1148f, 1164f, false, RouteSurfaceStyle.StoneDeck);

            // 6m gap + 8m plunge into Sunken Core Basin -> Slam-Bounce onto Altar Approach
            AddBox("V6_CoreBasin", -9.5f, 9.5f, -0.5f, 2f, 1170f, 1208f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V6_CoreRecovery", -9.5f, -6.5f, 1196f, 1208f, 2f, 4.8f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("V6_CoreVaultDeck", -8.5f, 8.5f, 2.3f, 4.8f, 1208f, 1228f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("V6_FinalWallL", -7.2f, -5.6f, 4f, 22f, 1228f, 1280f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V6_FinalWallR", 5.6f, 7.2f, 4f, 22f, 1228f, 1280f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("V6_AltarPole1", 0f, 5f, 1232f, 16f);
            AddBox("V6_MidAltarStone", -5.5f, 5.5f, 8.5f, 11f, 1244f, 1264f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("V6_AltarPole2", 0f, 11f, 1262f, 16f);

            // Unobstructed Grand Monolith Finish Sanctuary (Y = 16, Z = 1274..1326)
            AddBox("V6_FinishAltar", -11.5f, 11.5f, 13f, 16f, 1274f, 1326f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "sunken-monolith-abyss",
                routeName = "Sunken Monolith Abyss",
                characterId = "vexa",
                parTimeMs = 56000,
                twoStarTimeMs = 82000,
                styleTarget = 4200,
                threeStarMinPeakStyleRank = StyleRank.S,
                threeStarRequiresZeroFalls = true,
                voidKillY = -22f,
                startSectionName = "Stage 1 · Obsidian Chasm Wall-Runs",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 139f, 0f),
                    TriggerHalfExtents = new Vector3(8.5f, 5.0f, 3.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Stage 2 · Technical Abyss Drop",
                        TriggerCenter = new Vector3(0f, 116f, 220f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 112f, 218f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Stage 3 · Titan Chute & Twin Pillars",
                        TriggerCenter = new Vector3(0f, 96f, 436f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 92f, 434f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Stage 4 · Sunken Causeway",
                        TriggerCenter = new Vector3(0f, 68f, 660f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 64f, 658f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 3,
                        Label = "CP 4",
                        SectionName = "Stage 5 · Rift Crossing",
                        TriggerCenter = new Vector3(0f, 50f, 880f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 46f, 878f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 4,
                        Label = "CP 5",
                        SectionName = "Stage 6 · Sunken Core Plunge",
                        TriggerCenter = new Vector3(0f, 32f, 1080f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 28f, 1078f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 21.5f, 1302f),
                    TriggerHalfExtents = new Vector3(12.0f, 8.0f, 22.0f)
                }
            };
        }
    }
}
