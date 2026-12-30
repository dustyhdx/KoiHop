using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Single source of truth for Lumi's signature route: Spire Vine Ascent.
    /// Tuned for Hold-to-Sprint + Minimal-Physics Acrobat (0.6 / 0.6) vertical climbing,
    /// tight wall-kick chimneys, upward Speed Pole launches, and precision elevated landings.
    /// </summary>
    public static class LumiSpireRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 4f, -8f);
        public const float SpawnYawDeg = 0f;

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 300f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -60f, MaxX = 60f, MinZ = -30f, MaxZ = 290f }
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

            // --- START BASE PLATFORM (Y = 4) ---
            AddBox("L_StartDeck", -6f, 6f, 2f, 4f, -12f, 4f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 1: LOWER VINE STEPS & SPRINT VERTICALITY (Y = 4 -> 18) ---
            AddRamp("L1_SprintClimb1", -5.5f, 5.5f, 4f, 24f, 4f, 10f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L1_PadDeck1", -5.5f, 5.5f, 8f, 10f, 24f, 32f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "L1_SpirePad1", X = 0f, Y = 10f, Z = 29f, Radius = 2.6f, ImpulseY = 14.2f, ImpulseX = 0f, ImpulseZ = 9.5f
            });

            AddBox("L1_VineTerrace", -5.5f, 5.5f, 12f, 14f, 35f, 49f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "L1_SpirePad2", X = 0f, Y = 14f, Z = 46f, Radius = 2.5f, ImpulseY = 13.8f, ImpulseX = 0f, ImpulseZ = 9.5f
            });

            // Tight ascending wall-kick chimney + upward Speed Pole
            AddBox("L1_ChimneyWallL", -6.0f, -4.6f, 12f, 26f, 48f, 74f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L1_ChimneyWallR", 4.6f, 6.0f, 12f, 26f, 48f, 74f, true, RouteSurfaceStyle.MossWallRun);
            a.Poles.Add(new SpeedPole
            {
                Id = "L1_VinePole", X = 0f, Y = 14f, Z = 58f, Height = 14f, Radius = 0.36f
            });

            AddBox("L1_CP1Deck", -6.5f, 6.5f, 16f, 18f, 69f, 86f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 2: MID-SPIRE PRECISION CLIMB (Y = 18 -> 30) ---
            AddRamp("L2_SprintClimb2", -5.5f, 5.5f, 86f, 106f, 18f, 23f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L2_PadDeck2", -5.5f, 5.5f, 21f, 23f, 106f, 114f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "L2_PrecisionPad", X = 0f, Y = 23f, Z = 111f, Radius = 2.6f, ImpulseY = 14.5f, ImpulseX = 0f, ImpulseZ = 9.5f
            });

            // Precision landing island -> high wall-kick corridor + Speed Pole
            AddBox("L2_PrecisionIsland", -4.8f, 4.8f, 25f, 27f, 117f, 132f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "L2_WallKickPad", X = 0f, Y = 27f, Z = 129f, Radius = 2.5f, ImpulseY = 13.5f, ImpulseX = 0f, ImpulseZ = 9.5f
            });
            AddBox("L2_SpireWallL", -6.2f, -4.8f, 25f, 39f, 131f, 159f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L2_SpireWallR", 4.8f, 6.2f, 25f, 39f, 131f, 159f, true, RouteSurfaceStyle.MossWallRun);
            a.Poles.Add(new SpeedPole
            {
                Id = "L2_MidSpirePole", X = 0f, Y = 27f, Z = 143f, Height = 14f, Radius = 0.36f
            });

            AddBox("L2_CP2Deck", -6.5f, 6.5f, 28f, 30f, 155f, 172f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 3: CROWN SPIRE ASCENT (Y = 30 -> 42) ---
            AddRamp("L3_SprintClimb3", -5.5f, 5.5f, 172f, 192f, 30f, 34f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("L3_CP3Deck", -6f, 6f, 32f, 34f, 192f, 206f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "L3_SummitPad", X = 0f, Y = 34f, Z = 203f, Radius = 2.6f, ImpulseY = 15.8f, ImpulseX = 0f, ImpulseZ = 10.0f
            });

            AddBox("L3_SummitWallL", -6.2f, -4.8f, 33f, 48f, 208f, 236f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L3_SummitWallR", 4.8f, 6.2f, 33f, 48f, 208f, 236f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("L3_MidPerch", -4.2f, 4.2f, 36f, 38f, 214f, 224f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "L3_CrownPole", X = 0f, Y = 38f, Z = 220f, Height = 14f, Radius = 0.38f
            });

            // Spire Summit Finish Crown (Y = 42)
            AddBox("L3_FinishSummit", -8f, 8f, 40f, 42f, 232f, 262f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "spire-vine-ascent",
                routeName = "Spire Vine Ascent",
                characterId = "lumi",
                parTimeMs = 28000,
                styleTarget = 1200,
                voidKillY = -4f,
                startSectionName = "Section 1 · Lower Vine Steps",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 6.5f, 0f),
                    TriggerHalfExtents = new Vector3(6.5f, 4.0f, 2.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Section 2 · Mid-Spire Precision Climb",
                        TriggerCenter = new Vector3(0f, 21.5f, 76f),
                        TriggerHalfExtents = new Vector3(7.0f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 18f, 74f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Section 3 · Crown Spire Ascent",
                        TriggerCenter = new Vector3(0f, 33.5f, 162f),
                        TriggerHalfExtents = new Vector3(7.0f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 30f, 160f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Section 3 · Crown Spire Ascent",
                        TriggerCenter = new Vector3(0f, 37.5f, 197f),
                        TriggerHalfExtents = new Vector3(6.5f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 34f, 195f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 45.5f, 246f),
                    TriggerHalfExtents = new Vector3(8.5f, 6.0f, 4.0f)
                }
            };
        }
    }
}
