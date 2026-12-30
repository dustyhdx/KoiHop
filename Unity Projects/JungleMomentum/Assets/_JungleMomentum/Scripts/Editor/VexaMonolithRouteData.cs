using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Single source of truth for Vexa's signature route: Sunken Monolith Abyss.
    /// Tuned for Hold-to-Sprint + Balanced Juggernaut (1.8 / 1.8) wall-runs,
    /// chained wall-kicks across monolith chasm walls, and heavy technical drops.
    /// </summary>
    public static class VexaMonolithRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 36f, -8f);
        public const float SpawnYawDeg = 0f;

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 320f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -65f, MaxX = 65f, MinZ = -30f, MaxZ = 315f }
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

            // --- START MONOLITH LEDGE ---
            AddBox("V_StartDeck", -6.5f, 6.5f, 34f, 36f, -12f, 2f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 1: OBSIDIAN CHASM WALL-RUNS ---
            AddRamp("V1_EntryChute", -6.5f, 6.5f, 2f, 24f, 30f, 36f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V1_TakeoffDeck", -6.5f, 6.5f, 28f, 30f, 24f, 32f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "V1_ChasmPad", X = 0f, Y = 30f, Z = 30f, Radius = 2.6f, ImpulseY = 12.2f, ImpulseX = 0f, ImpulseZ = 10.5f
            });

            // Tight monolith wall-run corridor (x = ±5.2) + stepping stone + center pole
            AddBox("V1_MonolithWallL", -6.8f, -5.2f, 27f, 40f, 32f, 68f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V1_MonolithWallR", 5.2f, 6.8f, 27f, 40f, 32f, 68f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V1_MidStone", -3.2f, 3.2f, 26.5f, 28.5f, 44f, 56f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "V1_ChasmPole", X = 0f, Y = 28.5f, Z = 50f, Height = 12f, Radius = 0.38f
            });

            AddBox("V1_CP1Deck", -7f, 7f, 27f, 29f, 66f, 82f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 2: TECHNICAL ABYSS DROP & STAGGERED WALL-KICKS ---
            // 7m vertical technical drop onto Slam-Bounce Monolith Basin (impact > 15 m/s)
            AddBox("V2_DropBasin", -7.5f, 7.5f, 20f, 22f, 86f, 106f, false, RouteSurfaceStyle.StoneDeck);
            AddRamp("V2_RecoveryRamp", -7.5f, -5.0f, 99f, 106f, 22f, 24.2f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("V2_VaultDeck", -7.5f, 7.5f, 22.2f, 24.2f, 106f, 120f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "V2_AbyssPad", X = 0f, Y = 24.2f, Z = 117f, Radius = 2.6f, ImpulseY = 13.0f, ImpulseX = 0f, ImpulseZ = 10.0f
            });

            // Staggered wall-kick monolith walls + mid monolith island + Speed Pole
            AddBox("V2_KickWallL", -6.6f, -5.0f, 21f, 35f, 122f, 152f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V2_KickWallR", 5.0f, 6.6f, 21f, 35f, 134f, 166f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V2_MidMonolith", -3.4f, 3.4f, 20f, 22f, 136f, 148f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "V2_AbyssPole", X = 0f, Y = 22f, Z = 142f, Height = 13f, Radius = 0.38f
            });

            AddBox("V2_CP2Deck", -7.5f, 7.5f, 20f, 22f, 162f, 178f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 3: SUNKEN CORE PLUNGE & MONOLITH ALTAR ---
            AddRamp("V3_AbyssChute", -6.5f, 6.5f, 178f, 204f, 10f, 22f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("V3_CP3Deck", -6.5f, 6.5f, 8f, 10f, 204f, 216f, false, RouteSurfaceStyle.StoneDeck);

            // 7m deep plunge into Sunken Core Basin
            AddBox("V3_CoreBasin", -8f, 8f, 1f, 3f, 220f, 240f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "V3_CorePad", X = 0f, Y = 3f, Z = 237f, Radius = 2.8f, ImpulseY = 17.0f, ImpulseX = 0f, ImpulseZ = 10.0f
            });
            AddBox("V3_FinalWallL", -7.5f, -6.0f, 3f, 17f, 240f, 264f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("V3_FinalWallR", 6.0f, 7.5f, 3f, 17f, 240f, 264f, true, RouteSurfaceStyle.MossWallRun);
            a.Poles.Add(new SpeedPole
            {
                Id = "V3_AltarPole", X = 0f, Y = 4f, Z = 248f, Height = 14f, Radius = 0.40f
            });

            // Grand Monolith Finish Sanctuary
            AddBox("V3_FinishAltar", -8.5f, 8.5f, 9f, 11f, 258f, 286f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "sunken-monolith-abyss",
                routeName = "Sunken Monolith Abyss",
                characterId = "vexa",
                parTimeMs = 29000,
                styleTarget = 1200,
                voidKillY = -8f,
                startSectionName = "Section 1 · Obsidian Chasm Wall-Runs",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 38f, 0f),
                    TriggerHalfExtents = new Vector3(7.0f, 4.0f, 2.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Section 2 · Technical Abyss Drop",
                        TriggerCenter = new Vector3(0f, 32f, 73f),
                        TriggerHalfExtents = new Vector3(7.5f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 29f, 71f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Section 3 · Sunken Core Plunge",
                        TriggerCenter = new Vector3(0f, 25f, 169f),
                        TriggerHalfExtents = new Vector3(8.0f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 22f, 167f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Section 3 · Sunken Core Plunge",
                        TriggerCenter = new Vector3(0f, 13f, 209f),
                        TriggerHalfExtents = new Vector3(7.0f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 10f, 207f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 14.5f, 270f),
                    TriggerHalfExtents = new Vector3(9.0f, 6.0f, 4.0f)
                }
            };
        }
    }
}
