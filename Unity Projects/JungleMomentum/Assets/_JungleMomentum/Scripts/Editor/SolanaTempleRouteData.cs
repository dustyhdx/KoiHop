using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    public enum RouteSurfaceStyle
    {
        StoneDeck,
        GoldChute,
        MossWallRun,
        TempleLintel,
        AccentPillar
    }

    public struct RouteBoxSpec
    {
        public ArenaBox Box;
        public RouteSurfaceStyle Style;
    }

    public struct RouteRampSpec
    {
        public ArenaRamp Ramp;
        public RouteSurfaceStyle Style;
    }

    /// <summary>
    /// Single source of truth for Cascading Temple Chutes (Solana's signature route).
    /// Zero Jump Pads: 6 full-length sunlit temple descent stages (~1,320 m, ~54-62 s optimal S-Rank)
    /// built around Solana's Bottom-Based (0.7 / 2.0) downhill Slide-Chutes, Slam-Bounces,
    /// wall-run murals, Inertia Whip carve terraces, and kinetic Speed Pole launches.
    /// </summary>
    public static class SolanaTempleRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 148f, -10f);
        public const float SpawnYawDeg = 0f;

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 1600f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -95f, MaxX = 95f, MinZ = -40f, MaxZ = 1420f }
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

            void AddPole(string id, float x, float y, float z, float height = 15f, float radius = 0.40f)
            {
                a.Poles.Add(new SpeedPole { Id = id, X = x, Y = y, Z = z, Height = height, Radius = radius });
            }

            // =========================================================================
            // START SANCTUARY DECK (Y = 148, Z = -14..0)
            // =========================================================================
            AddBox("StartDeck", -8f, 8f, 145.5f, 148f, -14f, 0f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 1: SUNLIT CASCADE STEPS (Z = 0..220, Y = 148 -> 114)
            // Golden slide chute -> low lintel -> 8m plunge -> Slam-Bounce (+3.2m vault) -> Pole -> CP1
            // =========================================================================
            AddRamp("S1_Chute1", -7.5f, 7.5f, 0f, 50f, 130f, 148f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S1_LintelDeck", -7.5f, 7.5f, 127.5f, 130f, 50f, 74f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("S1_LowLintelBeam", -7.5f, 7.5f, 131.35f, 134.8f, 58f, 61f, false, RouteSurfaceStyle.TempleLintel);
            AddBox("S1_LintelPillarL", -9.2f, -7.5f, 127.5f, 135.5f, 58f, 61f, false, RouteSurfaceStyle.AccentPillar);
            AddBox("S1_LintelPillarR", 7.5f, 9.2f, 127.5f, 135.5f, 58f, 61f, false, RouteSurfaceStyle.AccentPillar);

            // 6m gap + 8m drop -> Slam-Bounce Basin (landable at both 10 m/s and 32 m/s!)
            AddBox("S1_SlamBasin", -9f, 9f, 119.5f, 122f, 80f, 118f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("S1_SideRecoveryRamp", -9f, -5.8f, 108f, 118f, 122f, 125.2f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("S1_VaultTerrace", -8.5f, 8.5f, 122.7f, 125.2f, 118f, 138f, false, RouteSurfaceStyle.StoneDeck);

            AddRamp("S1_Chute2", -7.5f, 7.5f, 138f, 174f, 112f, 125.2f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S1_GorgeTakeoff", -7.5f, 7.5f, 109.5f, 112f, 174f, 186f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S1_GorgePole", 0f, 112f, 190f, 15f);
            AddBox("S1_CP1Deck", -8.5f, 8.5f, 111.5f, 114f, 200f, 224f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 2: TWIN MURAL GORGE (Z = 224..446, Y = 114 -> 88)
            // Golden slide chute -> twin wall-run murals + mid island + Speed Pole -> CP2
            // =========================================================================
            AddRamp("S2_Chute1", -7.5f, 7.5f, 224f, 270f, 96f, 114f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S2_RunwayDeck", -7.5f, 7.5f, 93.5f, 96f, 270f, 288f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("S2_WallLeft", -7.2f, -5.6f, 94f, 107f, 288f, 332f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S2_WallRight", 5.6f, 7.2f, 94f, 107f, 288f, 332f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("S2_EntryPole", 0f, 96f, 291f, 15f);
            AddBox("S2_MidIsland", -5f, 5f, 92.5f, 95f, 302f, 322f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S2_GorgePole1", 0f, 95f, 320f, 15f);

            AddBox("S2_StepDeck", -8f, 8f, 92.5f, 95f, 330f, 356f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("S2_Chute2", -7.5f, 7.5f, 356f, 396f, 84f, 95f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S2_PrePoleDeck", -7.5f, 7.5f, 81.5f, 84f, 396f, 412f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S2_GorgePole2", 0f, 84f, 416f, 15f);
            AddBox("S2_CP2Deck", -8.5f, 8.5f, 85.5f, 88f, 426f, 452f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 3: GOLDEN WHIP TERRACES (Z = 452..674, Y = 88 -> 59)
            // High-speed slide -> offset sunlit carving terraces for Inertia Whip & Air Carves -> CP3
            // =========================================================================
            AddRamp("S3_Chute1", -8f, 8f, 452f, 498f, 72f, 88f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S3_WhipEntry", -8f, 8f, 69.5f, 72f, 498f, 518f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S3_EntryPole", 0f, 72f, 521f, 15f);

            AddBox("S3_TerraceLeft", -10.5f, 4.5f, 68.5f, 71f, 530f, 560f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S3_PoleLeft", -2.5f, 71f, 558f, 15f);
            AddBox("S3_TerraceRight", -4.5f, 10.5f, 68.5f, 71f, 568f, 598f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S3_PoleRight", 2.5f, 71f, 596f, 15f);
            AddBox("S3_WallOuterL", -12.2f, -10.6f, 69f, 82f, 526f, 606f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S3_WallOuterR", 10.6f, 12.2f, 69f, 82f, 526f, 606f, true, RouteSurfaceStyle.MossWallRun);

            AddBox("S3_RejoinDeck", -8.5f, 8.5f, 67.5f, 70f, 606f, 628f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("S3_Chute2", -7.5f, 7.5f, 628f, 658f, 59f, 70f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S3_CP3Deck", -8.5f, 8.5f, 56.5f, 59f, 658f, 684f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 4: CATHEDRAL PLUNGE & CHIMNEY (Z = 684..898, Y = 59 -> 43)
            // Steep 15m cathedral slide -> deep Slam-Bounce Basin -> +3.4m vault -> wall-kick corridor -> CP4
            // =========================================================================
            AddRamp("S4_CathedralChute", -8f, 8f, 684f, 734f, 44f, 59f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S4_ChuteLip", -8f, 8f, 41.5f, 44f, 734f, 750f, false, RouteSurfaceStyle.StoneDeck);

            // 6m gap + 8m plunge into Cathedral Slam-Bounce Basin -> +3.4m high Slam-Bounce lip
            AddBox("S4_SlamBasin", -9f, 9f, 33.5f, 36f, 756f, 794f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("S4_RecoveryRamp", 5.8f, 9f, 782f, 794f, 36f, 39.4f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("S4_VaultDeck", -8.5f, 8.5f, 36.9f, 39.4f, 794f, 816f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("S4_WallL", -6.8f, -5.2f, 38f, 53f, 816f, 864f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S4_WallR", 5.2f, 6.8f, 38f, 53f, 816f, 864f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("S4_ChimneyPole1", 0f, 39.4f, 819f, 15f);
            AddBox("S4_MidCatch", -5f, 5f, 37.5f, 40f, 830f, 850f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S4_ChimneyPole2", 0f, 40f, 848f, 16f);

            AddBox("S4_CP4Deck", -8.5f, 8.5f, 40.5f, 43f, 860f, 888f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 5: COLOSSUS VIADUCT (Z = 888..1122, Y = 43 -> 20)
            // High-velocity dual chutes with low lintel + viaduct wall-runs + poles -> CP5
            // =========================================================================
            AddRamp("S5_ViaductChute1", -7.5f, 7.5f, 888f, 940f, 26f, 43f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S5_LintelDeck", -7.5f, 7.5f, 23.5f, 26f, 940f, 968f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("S5_LowLintelBeam", -7.5f, 7.5f, 27.35f, 30.8f, 948f, 951f, false, RouteSurfaceStyle.TempleLintel);
            AddBox("S5_LintelPillarL", -9.2f, -7.5f, 23.5f, 31.5f, 948f, 951f, false, RouteSurfaceStyle.AccentPillar);
            AddBox("S5_LintelPillarR", 7.5f, 9.2f, 23.5f, 31.5f, 948f, 951f, false, RouteSurfaceStyle.AccentPillar);

            AddPole("S5_ViaductPole1", 0f, 26f, 972f, 15f);
            AddBox("S5_ViaductIsland", -7.5f, 7.5f, 22.5f, 25f, 984f, 1012f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("S5_ViaductChute2", -7.5f, 7.5f, 1012f, 1052f, 15f, 25f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S5_ViaductLaunch", -7.5f, 7.5f, 12.5f, 15f, 1052f, 1068f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("S5_ViaductWallL", -7.2f, -5.6f, 14f, 28f, 1068f, 1106f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S5_ViaductWallR", 5.6f, 7.2f, 14f, 28f, 1068f, 1106f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("S5_ViaductPole2", 0f, 15f, 1072f, 15f);
            AddBox("S5_ViaductCatch", -5f, 5f, 14.5f, 17f, 1082f, 1098f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S5_ViaductPole3", 0f, 17f, 1096f, 15f);

            AddBox("S5_CP5Deck", -8.5f, 8.5f, 17.5f, 20f, 1106f, 1134f, false, RouteSurfaceStyle.StoneDeck);

            // =========================================================================
            // STAGE 6: GRAND ALTAR PLUNGE & FINAL SANCTUARY (Z = 1134..1366, Y = 20 -> 14)
            // Long cascade chute -> Grand Altar Slam-Bounce Basin -> twin wall-run + Final Poles -> Finish!
            // =========================================================================
            AddRamp("S6_GrandChute", -8f, 8f, 1134f, 1190f, 4f, 20f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S6_PlungeLip", -8f, 8f, 1.5f, 4f, 1190f, 1206f, false, RouteSurfaceStyle.StoneDeck);

            // 6m gap + 8m plunge into Sunken Altar Basin for Grand Finale Slam-Bounce!
            AddBox("S6_AltarBasin", -9.5f, 9.5f, -6.5f, -4f, 1212f, 1250f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("S6_AltarRecovery", -9.5f, -6.5f, 1238f, 1250f, -4f, 0f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("S6_AltarStep", -8f, 8f, -2.5f, 0f, 1250f, 1268f, false, RouteSurfaceStyle.StoneDeck);

            AddBox("S6_FinalWallL", -7.5f, -5.8f, -1f, 19f, 1268f, 1320f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S6_FinalWallR", 5.8f, 7.5f, -1f, 19f, 1268f, 1320f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("S6_FinalPole1", 0f, 0f, 1272f, 16f);
            AddBox("S6_MidAltarBridge", -5.5f, 5.5f, 4.5f, 7f, 1284f, 1302f, false, RouteSurfaceStyle.StoneDeck);
            AddPole("S6_FinalPole2", 0f, 7f, 1300f, 16f);

            // Unobstructed Sunlit Grand Finish Sanctuary (Y = 14, Z = 1316..1368)
            AddBox("S6_FinishSanctuary", -11.5f, 11.5f, 11f, 14f, 1316f, 1368f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "cascading-temple-chutes",
                routeName = "Cascading Temple Chutes",
                characterId = "solana",
                parTimeMs = 66000,
                twoStarTimeMs = 92000,
                styleTarget = 4200,
                threeStarMinPeakStyleRank = StyleRank.S,
                threeStarRequiresZeroFalls = true,
                voidKillY = -28f,
                startSectionName = "Stage 1 · Sunlit Cascade Steps",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 151f, 0f),
                    TriggerHalfExtents = new Vector3(8.5f, 5.0f, 3.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Stage 2 · Twin Mural Gorge",
                        TriggerCenter = new Vector3(0f, 118f, 212f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 114f, 210f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Stage 3 · Golden Whip Terraces",
                        TriggerCenter = new Vector3(0f, 92f, 438f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 88f, 436f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Stage 4 · Cathedral Plunge & Chimney",
                        TriggerCenter = new Vector3(0f, 63f, 670f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 59f, 668f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 3,
                        Label = "CP 4",
                        SectionName = "Stage 5 · Colossus Viaduct",
                        TriggerCenter = new Vector3(0f, 47f, 874f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 43f, 872f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 4,
                        Label = "CP 5",
                        SectionName = "Stage 6 · Grand Altar Plunge",
                        TriggerCenter = new Vector3(0f, 24f, 1120f),
                        TriggerHalfExtents = new Vector3(9.5f, 6.5f, 5.0f),
                        RespawnPosition = new Vector3(0f, 20f, 1118f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 19.5f, 1344f),
                    TriggerHalfExtents = new Vector3(12.0f, 8.0f, 22.0f)
                }
            };
        }
    }
}
