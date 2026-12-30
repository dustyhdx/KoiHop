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
    /// Shared by Phase2Builder (ProBuilder scene authoring) and VerifyRoutesCommand (120Hz physics verifier).
    /// </summary>
    public static class SolanaTempleRouteData
    {
        public static readonly Vector3 SpawnPos = new Vector3(0f, 32f, -8f);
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
                BoundsRect = new BoundsRect { MinX = -60f, MaxX = 60f, MinZ = -30f, MaxZ = 310f }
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

            // --- START PLATFORM ---
            AddBox("StartDeck", -6f, 6f, 30f, 32f, -12f, 0f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 1: SUNLIT DESCENT STEPS (Slide Chute + Low Lintel + Slam-Bounce Drop & Step) ---
            AddRamp("S1_Chute1", -6f, 6f, 0f, 34f, 20f, 32f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S1_LintelDeck", -6f, 6f, 18f, 20f, 34f, 48f, false, RouteSurfaceStyle.StoneDeck);
            AddBox("S1_LowLintelBeam", -6f, 6f, 21.25f, 24.8f, 38f, 41f, false, RouteSurfaceStyle.TempleLintel);
            AddBox("S1_LintelPillarL", -7.5f, -6f, 18f, 25.5f, 38f, 41f, false, RouteSurfaceStyle.AccentPillar);
            AddBox("S1_LintelPillarR", 6f, 7.5f, 18f, 25.5f, 38f, 41f, false, RouteSurfaceStyle.AccentPillar);

            // 8m horizontal gap + 6m drop -> Slam-Bounce basin (impact >= 16 m/s)
            AddBox("S1_SlamBasinDeck", -7f, 7f, 12f, 14f, 56f, 76f, false, RouteSurfaceStyle.StoneDeck);
            // +2.2m rise step (Solana Slam-Bounce peak ~3.44m vaults right onto it; side recovery ramp prevents soft-lock)
            AddRamp("S1_SideRecoveryRamp", -7f, -4.5f, 69f, 76f, 14f, 16.2f, RampRiseDir.PosZ, RouteSurfaceStyle.GoldChute);
            AddBox("S1_CP1Deck", -7f, 7f, 14f, 16.2f, 76f, 90f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 2: TWIN CASCADE & WALL-VAULT ---
            AddRamp("S2_Chute2", -6f, 6f, 90f, 128f, 4f, 16.2f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S2_LaunchDeck", -6f, 6f, 2f, 4f, 128f, 140f, false, RouteSurfaceStyle.StoneDeck);
            arena.LaunchPads.Add(new LaunchPad
            {
                Id = "S2_LaunchPad", X = 0f, Y = 4f, Z = 136f, Radius = 2.6f, ImpulseY = 12.8f, ImpulseX = 0f, ImpulseZ = 9.0f
            });

            // Twin wall-run temple murals + mid stepping island + center Speed Pole
            AddBox("S2_WallLeft", -7.5f, -6f, 3f, 13f, 140f, 172f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S2_WallRight", 6f, 7.5f, 3f, 13f, 140f, 172f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S2_MidIsland", -3.5f, 3.5f, 3.5f, 5.5f, 150f, 160f, false, RouteSurfaceStyle.StoneDeck);
            arena.Poles.Add(new SpeedPole
            {
                Id = "S2_CenterPole", X = 0f, Y = 5.5f, Z = 155f, Height = 11f, Radius = 0.38f
            });

            AddBox("S2_CP2Deck", -7f, 7f, 6f, 8f, 170f, 186f, false, RouteSurfaceStyle.StoneDeck);

            // --- SECTION 3: GRAND ALTAR PLUNGE & FINAL SLINGSHOT ---
            AddRamp("S3_Chute3", -6f, 6f, 186f, 210f, 0f, 8f, RampRiseDir.NegZ, RouteSurfaceStyle.GoldChute);
            AddBox("S3_CP3Deck", -6f, 6f, -2f, 0f, 210f, 220f, false, RouteSurfaceStyle.StoneDeck);

            // 6m vertical plunge into Sunken Altar Basin for Grand Slam-Bounce
            AddBox("S3_AltarBasin", -8f, 8f, -8f, -6f, 222f, 242f, false, RouteSurfaceStyle.StoneDeck);
            arena.LaunchPads.Add(new LaunchPad
            {
                Id = "S3_AltarPad", X = 0f, Y = -6f, Z = 239f, Radius = 2.8f, ImpulseY = 16.5f, ImpulseX = 0f, ImpulseZ = 9.0f
            });
            arena.Poles.Add(new SpeedPole
            {
                Id = "S3_FinalPole", X = 0f, Y = -5.5f, Z = 247f, Height = 12f, Radius = 0.40f
            });
            AddBox("S3_FinalWallL", -8.5f, -7f, -4f, 8f, 242f, 262f, true, RouteSurfaceStyle.MossWallRun);
            AddBox("S3_FinalWallR", 7f, 8.5f, -4f, 8f, 242f, 262f, true, RouteSurfaceStyle.MossWallRun);

            // Grand Finish Sanctuary
            AddBox("S3_FinishSanctuary", -8f, 8f, 1f, 3f, 258f, 282f, false, RouteSurfaceStyle.StoneDeck);

            route = new RouteDefinition
            {
                routeId = "cascading-temple-chutes",
                routeName = "Cascading Temple Chutes",
                characterId = "solana",
                parTimeMs = 28000,
                styleTarget = 1200,
                voidKillY = -14f,
                startSectionName = "Section 1 · Sunlit Descent Steps",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 34f, 0f),
                    TriggerHalfExtents = new Vector3(6.5f, 3.5f, 2.0f)
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Section 2 · Twin Cascade & Wall-Vault",
                        TriggerCenter = new Vector3(0f, 18.5f, 82f),
                        TriggerHalfExtents = new Vector3(7.5f, 4.5f, 3.5f),
                        RespawnPosition = new Vector3(0f, 16.2f, 80f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Section 3 · Grand Altar Plunge",
                        TriggerCenter = new Vector3(0f, 10.5f, 176f),
                        TriggerHalfExtents = new Vector3(7.5f, 4.5f, 3.5f),
                        RespawnPosition = new Vector3(0f, 8.0f, 174f),
                        RespawnYawDeg = 0f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Section 3 · Grand Altar Plunge",
                        TriggerCenter = new Vector3(0f, 2.5f, 214f),
                        TriggerHalfExtents = new Vector3(6.5f, 4.5f, 3.5f),
                        RespawnPosition = new Vector3(0f, 0.0f, 212f),
                        RespawnYawDeg = 0f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(0f, 6.0f, 268f),
                    TriggerHalfExtents = new Vector3(8.5f, 5.5f, 3.5f)
                }
            };
        }
    }
}
