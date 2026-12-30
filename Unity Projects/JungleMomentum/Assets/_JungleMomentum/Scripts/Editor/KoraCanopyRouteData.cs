using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Single source of truth for Kora's signature route: Emerald Canopy Run.
    /// Tuned for Hold-to-Sprint + Top-Based (1.9 / 0.7) high-altitude air-carving,
    /// Inertia Whips, Launch Pads, and soaring Speed Pole chains.
    /// </summary>
    public static class KoraCanopyRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 34f, -8f);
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
                BoundsRect = new BoundsRect { MinX = -70f, MaxX = 70f, MinZ = -30f, MaxZ = 310f }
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

            // --- START CANOPY PLATFORM ---
            AddBox("StartCanopyDeck", -7f, 7f, 32f, 34f, -12f, 0f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 1: EMERALD TREETOP LAUNCH & AIR-CARVE GAP ---
            // Fast swooping slide/sprint launch ramp -> Launch Pad -> airborne Speed Pole -> CP 1 Canopy Deck
            AddRamp("K1_CanopySlope", -7f, 7f, 0f, 30f, 26f, 34f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K1_LaunchDeck", -7f, 7f, 24f, 26f, 30f, 40f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "K1_CanopyLaunchPad", X = 0f, Y = 26f, Z = 37f, Radius = 2.8f, ImpulseY = 13.8f, ImpulseX = 0f, ImpulseZ = 11.5f
            });

            // Flanking canopy wall-run branches + mid-gap stepping bough + soaring Speed Pole
            AddBox("K1_CanopyWallL", -9.5f, -8f, 24f, 36f, 42f, 66f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K1_CanopyWallR", 8f, 9.5f, 24f, 36f, 42f, 66f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K1_MidBough", -4.5f, 4.5f, 22f, 24f, 48f, 58f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "K1_SkyPole", X = 0f, Y = 24f, Z = 53f, Height = 14f, Radius = 0.38f
            });

            AddBox("K1_CP1Deck", -8f, 8f, 24f, 26f, 66f, 84f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 2: SKYLINE WHIP SLALOM & TWIN POLE CHAIN ---
            AddRamp("K2_WhipChute", -8f, 8f, 84f, 114f, 19f, 26f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K2_SlalomDeck", -8f, 8f, 17f, 19f, 114f, 124f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "K2_WhipPad", X = 0f, Y = 19f, Z = 121f, Radius = 2.8f, ImpulseY = 13.2f, ImpulseX = 0f, ImpulseZ = 11.0f
            });

            // Wide air-carving canopy islands with offset Speed Poles for Inertia Whip + Pole chains
            AddBox("K2_IslandA", -8f, 2f, 17f, 19f, 130f, 144f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "K2_PoleLeft", X = -2.5f, Y = 19f, Z = 136f, Height = 14f, Radius = 0.38f
            });
            AddBox("K2_IslandB", -2f, 8f, 18f, 20f, 146f, 160f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "K2_PoleRight", X = 2.5f, Y = 20f, Z = 152f, Height = 14f, Radius = 0.38f
            });
            AddBox("K2_OuterWallL", -10.5f, -9f, 18f, 31f, 126f, 166f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K2_OuterWallR", 9f, 10.5f, 18f, 31f, 126f, 166f, true, RouteSurfaceStyle.MossWallRun);

            AddBox("K2_CP2Deck", -8f, 8f, 19f, 21f, 164f, 180f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 3: CROWN CANOPY PLUNGE & FINALE SLINGSHOT ---
            AddRamp("K3_CrownDropRamp", -7f, 7f, 180f, 206f, 10f, 21f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("K3_CP3Deck", -7f, 7f, 8f, 10f, 206f, 220f, false, RouteSurfaceStyle.StoneDeck);
            a.LaunchPads.Add(new LaunchPad
            {
                Id = "K3_FinalePad", X = 0f, Y = 10f, Z = 217f, Radius = 2.9f, ImpulseY = 16.0f, ImpulseX = 0f, ImpulseZ = 12.0f
            });

            AddBox("K3_FinalWallL", -9.5f, -8f, 10f, 24f, 224f, 254f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K3_FinalWallR", 8f, 9.5f, 10f, 24f, 224f, 254f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("K3_MidCatch", -4.5f, 4.5f, 10f, 12f, 230f, 242f, false, RouteSurfaceStyle.StoneDeck);
            a.Poles.Add(new SpeedPole
            {
                Id = "K3_CrownPole", X = 0f, Y = 12f, Z = 236f, Height = 15f, Radius = 0.40f
            });

            // Grand Canopy Finish Terrace
            AddBox("K3_FinishCanopy", -9f, 9f, 14f, 16f, 250f, 278f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "emerald-canopy-run",
                routeName = "Emerald Canopy Run",
                characterId = "kora",
                parTimeMs = 28000,
                styleTarget = 1200,
                voidKillY = -4f,
                startSectionName = "Section 1 · Emerald Treetop Launch",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 36f, 0f),
                    TriggerHalfExtents = new Vector3(7.5f, 4.0f, 2.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Section 2 · Skyline Whip Slalom",
                        TriggerCenter = new Vector3(0f, 29f, 74f),
                        TriggerHalfExtents = new Vector3(8.5f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 26f, 72f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Section 3 · Crown Canopy Finale",
                        TriggerCenter = new Vector3(0f, 24f, 171f),
                        TriggerHalfExtents = new Vector3(8.5f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 21f, 169f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Section 3 · Crown Canopy Finale",
                        TriggerCenter = new Vector3(0f, 13f, 212f),
                        TriggerHalfExtents = new Vector3(7.5f, 5.5f, 4.0f),
                        RespawnPosition = new Vector3(0f, 10f, 210f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 19.5f, 262f),
                    TriggerHalfExtents = new Vector3(9.5f, 6.0f, 4.0f)
                }
            };
        }
    }
}
