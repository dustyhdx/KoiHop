using System;
using System.Collections.Generic;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Physics;

namespace JungleMomentum.Editor
{
    public struct ConventWaypointInfo
    {
        public string Name;
        public string Act;
        public Vector3 Position;
        public float HeadingDeg;
    }

    public struct ConventPropAnchor
    {
        public string Kind;
        public Vector3 Position;
        public float YawDeg;
        public float Length;
        public float Width;
    }

    public struct RouteCorridorSpan
    {
        public Vector3 Start;
        public Vector3 End;
        public float HalfWidth;
        public bool IsBridgeOverWater;
        public bool PaintTrailPath;
    }

    /// <summary>
    /// Single source of truth for the landscape-first Route_Solana_ConventCliffs.unity rebuild:
    /// - Sculpted 1350m x 1350m coastal valley + Cider Lake (LakeY = 6.0m) + 360° alpine mountain ring.
    /// - Every playable segment rests solidly on sculpted terrain, carved into cliffs, or supported by
    ///   grounded multi-arch stone bridges anchored into both banks (ZERO floating skyways, ZERO Jump Pads).
    /// - Target optimal 120 Hz Vholume pacing: ~54-65 s (strictly within 50-70 s band).
    /// </summary>
    public static class SolanaConventCliffsRouteData
    {
        public const float LakeY = 6.0f;
        public const float SpawnYawDeg = 42f;

        public static readonly Vector3 SpawnPos = new Vector3(6f, 74.0f, 6f);
        public static readonly Vector3 LakeCenter = new Vector3(215f, LakeY, 185f);
        public static readonly Vector3 BridgeWestPos = new Vector3(162f, 9.8f, 180f);
        public static readonly Vector3 BridgeEastPos = new Vector3(246f, 10.5f, 166f);
        public static readonly Vector3 WaterfallGorgePos = new Vector3(44f, 14.0f, 278f);
        public static readonly Vector3 ConventBellTowerPos = new Vector3(362f, 22.5f, 198f);
        public static readonly Vector3 ConventPeninsulaCenter = new Vector3(356f, 18.0f, 180f);

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs,
            out List<ConventWaypointInfo> waypoints,
            out List<ConventPropAnchor> propAnchors)
        {
            BuildWithSpans(out arena, out route, out boxSpecs, out rampSpecs, out waypoints, out propAnchors, out _);
        }

        public static void BuildWithSpans(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs,
            out List<ConventWaypointInfo> waypoints,
            out List<ConventPropAnchor> propAnchors,
            out List<RouteCorridorSpan> corridorSpans)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 700f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -220f, MaxX = 680f, MinZ = -200f, MaxZ = 700f }
            };

            var bs = new List<RouteBoxSpec>();
            var rs = new List<RouteRampSpec>();
            var wps = new List<ConventWaypointInfo>();
            var anchors = new List<ConventPropAnchor>();
            var spans = new List<RouteCorridorSpan>();

            arena = a;
            boxSpecs = bs;
            rampSpecs = rs;
            waypoints = wps;
            propAnchors = anchors;
            corridorSpans = spans;

            float HeadingBetween(Vector3 p0, Vector3 p1)
            {
                float h = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
                return (h + 360f) % 360f;
            }

            void AddFlatSegment(
                string id,
                Vector3 p0,
                Vector3 p1,
                float width,
                float thickness,
                float extStart,
                float extEnd,
                RouteSurfaceStyle style,
                string anchorKind = null,
                bool isBridge = false,
                bool addTerrainCorridor = true,
                bool paintTrail = true)
            {
                float dx = p1.x - p0.x;
                float dz = p1.z - p0.z;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                float yaw = HeadingBetween(p0, p1);
                float rad = yaw * Mathf.Deg2Rad;
                float fwdX = Mathf.Sin(rad);
                float fwdZ = Mathf.Cos(rad);
                float totalLen = len + extStart + extEnd;
                float shift = 0.5f * (extEnd - extStart);
                float cx = 0.5f * (p0.x + p1.x) + fwdX * shift;
                float cz = 0.5f * (p0.z + p1.z) + fwdZ * shift;
                float topY = p0.y;
                float halfW = width * 0.5f;
                float halfL = totalLen * 0.5f;

                var b = new ArenaBox
                {
                    Id = id,
                    MinX = cx - halfW,
                    MaxX = cx + halfW,
                    MinY = topY - thickness,
                    MaxY = topY,
                    MinZ = cz - halfL,
                    MaxZ = cz + halfL,
                    WallRunnable = false,
                    YawDeg = yaw
                };
                a.Boxes.Add(b);
                bs.Add(new RouteBoxSpec { Box = b, Style = style });

                if (addTerrainCorridor)
                {
                    Vector3 s0 = p0 - new Vector3(fwdX, 0f, fwdZ) * extStart;
                    Vector3 s1 = p1 + new Vector3(fwdX, 0f, fwdZ) * extEnd;
                    s0.y = topY;
                    s1.y = topY;
                    spans.Add(new RouteCorridorSpan { Start = s0, End = s1, HalfWidth = halfW, IsBridgeOverWater = isBridge, PaintTrailPath = paintTrail });
                }

                if (!string.IsNullOrEmpty(anchorKind))
                {
                    anchors.Add(new ConventPropAnchor
                    {
                        Kind = anchorKind,
                        Position = new Vector3(cx, topY, cz),
                        YawDeg = yaw,
                        Length = len,
                        Width = width
                    });
                }
            }

            void AddSlopeSegment(
                string id,
                Vector3 p0,
                Vector3 p1,
                float width,
                float bankAngleDeg,
                RouteSurfaceStyle style,
                float overlap = 2.0f,
                string anchorKind = null,
                bool isBridge = false,
                bool addTerrainCorridor = true,
                bool paintTrail = true)
            {
                float dx = p1.x - p0.x;
                float dz = p1.z - p0.z;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                float yaw = HeadingBetween(p0, p1);
                float cx = 0.5f * (p0.x + p1.x);
                float cz = 0.5f * (p0.z + p1.z);
                float halfW = width * 0.5f;
                float halfL = len * 0.5f + overlap;
                bool downhill = p0.y >= p1.y;

                var r = new ArenaRamp
                {
                    Id = id,
                    MinX = cx - halfW,
                    MaxX = cx + halfW,
                    MinZ = cz - halfL,
                    MaxZ = cz + halfL,
                    BaseY = Mathf.Min(p0.y, p1.y),
                    TopY = Mathf.Max(p0.y, p1.y),
                    RiseDir = downhill ? RampRiseDir.NegZ : RampRiseDir.PosZ,
                    YawDeg = yaw,
                    BankAngleDeg = bankAngleDeg
                };
                a.Ramps.Add(r);
                rs.Add(new RouteRampSpec { Ramp = r, Style = style });

                if (addTerrainCorridor)
                {
                    spans.Add(new RouteCorridorSpan { Start = p0, End = p1, HalfWidth = halfW, IsBridgeOverWater = isBridge, PaintTrailPath = paintTrail });
                }

                if (!string.IsNullOrEmpty(anchorKind))
                {
                    anchors.Add(new ConventPropAnchor
                    {
                        Kind = anchorKind,
                        Position = new Vector3(cx, 0.5f * (p0.y + p1.y), cz),
                        YawDeg = yaw,
                        Length = len,
                        Width = width
                    });
                }
            }

            void AddWallAlongSegment(string id, Vector3 p0, Vector3 p1, float lateralOffset, float minY, float maxY, float thickness, bool wallRun, RouteSurfaceStyle style)
            {
                float dx = p1.x - p0.x;
                float dz = p1.z - p0.z;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                float yaw = HeadingBetween(p0, p1);
                float rad = yaw * Mathf.Deg2Rad;
                float rightX = Mathf.Cos(rad);
                float rightZ = -Mathf.Sin(rad);
                float cx = 0.5f * (p0.x + p1.x) + rightX * lateralOffset;
                float cz = 0.5f * (p0.z + p1.z) + rightZ * lateralOffset;

                var b = new ArenaBox
                {
                    Id = id,
                    MinX = cx - thickness * 0.5f,
                    MaxX = cx + thickness * 0.5f,
                    MinY = minY,
                    MaxY = maxY,
                    MinZ = cz - len * 0.5f,
                    MaxZ = cz + len * 0.5f,
                    WallRunnable = wallRun,
                    YawDeg = yaw
                };
                a.Boxes.Add(b);
                bs.Add(new RouteBoxSpec { Box = b, Style = style });
            }

            void AddPole(string id, Vector3 basePos, float height = 14.5f, float radius = 0.42f)
            {
                a.Poles.Add(new SpeedPole { Id = id, X = basePos.x, Y = basePos.y, Z = basePos.z, Height = height, Radius = radius });
            }

            void AddWaypoint(string name, string act, Vector3 pos, float headingDeg)
            {
                wps.Add(new ConventWaypointInfo { Name = name, Act = act, Position = pos, HeadingDeg = (headingDeg + 360f) % 360f });
            }

            // =========================================================================
            // ACT 1: HIGH GRASSY CLIFF OVERLOOK (Y = 74m -> 54m)
            // =========================================================================
            Vector3 pOverlookStart = new Vector3(-6f, 74.0f, -6f);
            Vector3 pOverlookCrest = new Vector3(13f, 74.0f, 13f);
            Vector3 pMeadowFoot = new Vector3(44f, 54.0f, 74f);

            AddWaypoint("Start · Grassy Cliff Overlook", "Act 1 · High Grassy Cliff Overlook", SpawnPos, SpawnYawDeg);
            // Keep Overlook Meadow lush green grass with cliff edge right ahead of Spawn so Cider Lake, Stone Bridge & Convent shine below!
            AddFlatSegment("A1_OverlookMeadow", pOverlookStart, pOverlookCrest, 26f, 4.0f, 4.0f, 1.5f, RouteSurfaceStyle.StoneDeck, "OverlookMeadow", paintTrail: false);
            AddSlopeSegment("A1_MeadowDropChute", pOverlookCrest, pMeadowFoot, 28f, +1.5f, RouteSurfaceStyle.GoldChute, 4.5f, "HillsideTrail", paintTrail: true);

            // =========================================================================
            // ACT 2: HILLSIDE COBBLESTONE CHUTE & RIVER WATERFALL GORGE (Y = 54m -> 14m)
            // =========================================================================
            Vector3 pChute1End = new Vector3(60f, 34.0f, 148f);
            Vector3 pCp1End = new Vector3(60f, 34.0f, 180f);
            Vector3 pGorgeDropEnd = new Vector3(48f, 18.0f, 254f);
            Vector3 pGorgeBasinEnd = new Vector3(54f, 14.0f, 306f);
            Vector3 pCp2Exit = new Vector3(84f, 14.0f, 336f);

            // Positive bank (+3.0°) banks INTO the left-curving hillside so 34 m/s downhill slides hug the trail cleanly!
            AddSlopeSegment("A2_HillsideChute", pMeadowFoot, pChute1End, 30f, +3.0f, RouteSurfaceStyle.GoldChute, 5.5f, "HillsideTrail");
            AddWallAlongSegment("A2_HillsideCliffL", pMeadowFoot, pChute1End, -15.8f, 33f, 60f, 2.4f, true, RouteSurfaceStyle.MossWallRun);

            AddFlatSegment("A2_CP1GroveTerrace", pChute1End, pCp1End, 28f, 4.0f, 5.5f, 5.0f, RouteSurfaceStyle.StoneDeck, "HillsideOverlook");
            AddWaypoint("CP 1 · Hillside Grove Overlook", "Act 2 · Hillside Cobblestone Chute", new Vector3(60f, 34.0f, 162f), HeadingBetween(pChute1End, pCp1End));

            AddSlopeSegment("A2_WaterfallGorgePlunge", pCp1End, pGorgeDropEnd, 28f, +2.5f, RouteSurfaceStyle.GoldChute, 5.0f, "WaterfallGorge");
            AddWallAlongSegment("A2_GorgeCliffL", pCp1End, pGorgeDropEnd, -14.8f, 16f, 42f, 2.6f, true, RouteSurfaceStyle.MossWallRun);

            AddSlopeSegment("A2_GorgeRiverFloor", pGorgeDropEnd, pGorgeBasinEnd, 28f, 0f, RouteSurfaceStyle.StoneDeck, 5.0f, "WaterfallGorge");
            AddWallAlongSegment("A2_GorgeFloorWallL", pGorgeDropEnd, pGorgeBasinEnd, -14.8f, 12f, 32f, 2.6f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A2_GorgePole", new Vector3(52f, 15.0f, 286f), 14.5f);

            AddFlatSegment("A2_CP2RiverBank", pGorgeBasinEnd, pCp2Exit, 28f, 4.0f, 6.0f, 5.5f, RouteSurfaceStyle.StoneDeck, "RiverBank");
            AddWaypoint("CP 2 · Waterfall Gorge Bank", "Act 2 -> Act 3 · Lakeside Switchback", new Vector3(68f, 14.0f, 320f), HeadingBetween(pGorgeBasinEnd, pCp2Exit));

            // =========================================================================
            // ACT 3: LAKESIDE CLIFFSIDE SWITCHBACK & DUAL LINE (~155° bend, Y = 10..21m)
            // =========================================================================
            Vector3 pBayCurve1End = new Vector3(140f, 14.0f, 356f);
            Vector3 pBayCurve2End = new Vector3(196f, 13.0f, 340f);
            Vector3 pSplitEnd = new Vector3(224f, 12.0f, 310f);

            AddFlatSegment("A3_NorthBayCurve1", pCp2Exit, pBayCurve1End, 23f, 4.0f, 4.5f, 4.5f, RouteSurfaceStyle.StoneDeck, "LakesideCliff");
            AddWallAlongSegment("A3_NorthBayWall1", pCp2Exit, pBayCurve1End, -12.6f, 12f, 28f, 2.4f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_NorthBayPole1", new Vector3(114f, 14.0f, 347f), 14.5f);
            AddWaypoint("North Bay Cliff Bend", "Act 3 · Lakeside Switchback", pBayCurve1End, HeadingBetween(pCp2Exit, pBayCurve1End));

            AddSlopeSegment("A3_NorthBayCurve2", pBayCurve1End, pBayCurve2End, 23f, 0f, RouteSurfaceStyle.StoneDeck, 4.5f, "LakesideCliff");
            AddWallAlongSegment("A3_NorthBayWall2", pBayCurve1End, pBayCurve2End, -12.6f, 11f, 27f, 2.4f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_NorthBayPole2", new Vector3(172f, 13.4f, 347f), 14.5f);

            AddSlopeSegment("A3_CP3SplitDeck", pBayCurve2End, pSplitEnd, 24f, 0f, RouteSurfaceStyle.StoneDeck, 4.5f, "LakesideSplit");
            AddWallAlongSegment("A3_SplitOuterWall", pBayCurve2End, pSplitEnd, -13.0f, 10f, 26f, 2.4f, true, RouteSurfaceStyle.MossWallRun);
            AddWaypoint("CP 3 · Lakeside Dual-Line Split", "Act 3 · Lakeside Dual-Line", new Vector3(210f, 12.5f, 325f), HeadingBetween(pBayCurve2End, pSplitEnd));

            // --- LOWER SHORELINE / INERTIA-WHIP BOULDER LINE (Y = 9.8..12.0m) ---
            Vector3 pLowShore1End = new Vector3(208f, 10.8f, 258f);
            Vector3 pLowShore2End = new Vector3(164f, 10.0f, 222f);
            Vector3 pBridgeHeadStart = new Vector3(148f, 9.8f, 188f);

            AddSlopeSegment("A3_LowShore1", pSplitEnd, pLowShore1End, 22f, 0f, RouteSurfaceStyle.StoneDeck, 4.5f, "LakeShore");
            AddPole("A3_LowShorePole1", new Vector3(216f, 11.4f, 284f), 14.5f);

            AddSlopeSegment("A3_LowShore2", pLowShore1End, pLowShore2End, 22f, 0f, RouteSurfaceStyle.StoneDeck, 4.5f, "LakeShore");
            AddPole("A3_LowShorePole2", new Vector3(186f, 10.4f, 240f), 14.5f);
            AddWaypoint("Lakeside Cove Bend", "Act 3 · Shoreline Switchback", pLowShore2End, HeadingBetween(pLowShore1End, pLowShore2End));

            AddSlopeSegment("A3_LowShore3", pLowShore2End, pBridgeHeadStart, 22f, 0f, RouteSurfaceStyle.StoneDeck, 4.5f, "LakeShore");
            AddPole("A3_LowShorePole3", new Vector3(156f, 9.9f, 205f), 14.5f);

            // --- UPPER LAKESIDE CLIFF WALL-RUN RIDGE (Carved cleanly into the north-east cliffside & rejoining BEFORE bridge!) ---
            Vector3 pUpStart = new Vector3(242f, 19.5f, 294f);
            Vector3 pUpMid = new Vector3(230f, 19.5f, 252f);
            Vector3 pUpEnd = new Vector3(198f, 17.5f, 232f);

            AddPole("A3_UpperEntryPole", new Vector3(232f, 12.2f, 306f), 15.5f);
            AddFlatSegment("A3_UpperCliffRidge1", pUpStart, pUpMid, 11.5f, 4.0f, 3.0f, 3.0f, RouteSurfaceStyle.GoldChute, "UpperCliffRidge", addTerrainCorridor: true);
            AddWallAlongSegment("A3_UpperCliffWall1", pUpStart, pUpMid, -6.8f, 18f, 31f, 2.4f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_UpperMidPole", new Vector3(228f, 19.5f, 252f), 14.5f);

            AddSlopeSegment("A3_UpperCliffRidge2", pUpMid, pUpEnd, 11.5f, 0f, RouteSurfaceStyle.GoldChute, 3.0f, "UpperCliffRidge", addTerrainCorridor: true);
            AddWallAlongSegment("A3_UpperCliffWall2", pUpMid, pUpEnd, -6.8f, 16f, 30f, 2.4f, true, RouteSurfaceStyle.MossWallRun);
            AddSlopeSegment("A3_UpperRejoinDrop", pUpEnd, pLowShore2End, 13.0f, 0f, RouteSurfaceStyle.GoldChute, 3.0f, "HillsideTrail", addTerrainCorridor: true);

            // =========================================================================
            // ACT 4: GROUNDED LOW ARCHED STONE BRIDGE & CONVENT TERRACES (Y = 9.8m -> 28.0m)
            // =========================================================================
            Vector3 pBridgeW = BridgeWestPos; // (162, 9.8, 180)
            Vector3 pBridgeE = BridgeEastPos; // (246, 10.5, 166)
            Vector3 pGatePlazaEnd = new Vector3(278f, 11.5f, 162f);
            Vector3 pClimb1End = new Vector3(308f, 16.5f, 166f);
            Vector3 pMid1End = new Vector3(332f, 16.5f, 170f);
            Vector3 pClimb2End = new Vector3(362f, 22.5f, 176f);
            Vector3 pMid2End = new Vector3(384f, 22.5f, 180f);
            Vector3 pClimb3End = new Vector3(414f, 28.0f, 184f);
            Vector3 pFinishEnd = new Vector3(468f, 28.0f, 190f);

            AddFlatSegment("A4_CP4Bridgehead", pBridgeHeadStart, pBridgeW, 24f, 4.0f, 5.0f, 5.0f, RouteSurfaceStyle.StoneDeck, "Bridgehead");
            AddWaypoint("CP 4 · West Stone Bridgehead", "Act 4 · Low Arched Stone Bridge", new Vector3(156f, 9.8f, 184f), HeadingBetween(pBridgeW, pBridgeE));

            // Grounded multi-arch low stone bridge spanning Cider Lake narrows!
            AddSlopeSegment("A4_ArchedStoneBridge", pBridgeW, pBridgeE, 13.6f, 0f, RouteSurfaceStyle.StoneDeck, 3.5f, "StoneBridge", isBridge: true);
            AddPole("A4_BridgePole", new Vector3(204f, 10.2f, 173f), 14.0f);
            AddWaypoint("Stone Bridge Midspan", "Act 4 · Low Arched Stone Bridge", new Vector3(204f, 10.2f, 173f), HeadingBetween(pBridgeW, pBridgeE));

            // Grounded Convent Peninsula Gatehouse & Terraced Ascent
            AddSlopeSegment("A4_CP5GatePlaza", pBridgeE, pGatePlazaEnd, 22f, 0f, RouteSurfaceStyle.StoneDeck, 4.5f, "ConventGate");
            AddWaypoint("CP 5 · Convent Gatehouse", "Act 4 · Convent Terraces", new Vector3(262f, 11.0f, 164f), HeadingBetween(pBridgeE, pGatePlazaEnd));

            AddSlopeSegment("A4_TerraceClimb1", pGatePlazaEnd, pClimb1End, 19.5f, 0f, RouteSurfaceStyle.StoneDeck, 3.5f, "ConventTerrace");
            AddWallAlongSegment("A4_TerraceWall1L", pGatePlazaEnd, pClimb1End, -10.8f, 11f, 24f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A4_TerraceWall1R", pGatePlazaEnd, pClimb1End, 10.8f, 11f, 24f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A4_ClimbPole1", new Vector3(294f, 14.0f, 164f), 15.0f);

            AddFlatSegment("A4_TerraceMid1", pClimb1End, pMid1End, 22f, 4.0f, 4.0f, 4.0f, RouteSurfaceStyle.StoneDeck, "ConventCourtyard");

            AddSlopeSegment("A4_TerraceClimb2", pMid1End, pClimb2End, 19.5f, 0f, RouteSurfaceStyle.StoneDeck, 3.5f, "ConventTerrace");
            AddWallAlongSegment("A4_TerraceWall2L", pMid1End, pClimb2End, -10.8f, 16f, 30f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A4_TerraceWall2R", pMid1End, pClimb2End, 10.8f, 16f, 30f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A4_ClimbPole2", new Vector3(348f, 19.5f, 173f), 15.0f);

            AddFlatSegment("A4_TerraceMid2", pClimb2End, pMid2End, 22f, 4.0f, 4.0f, 4.0f, RouteSurfaceStyle.StoneDeck, "ConventBelfryPlaza");
            AddWaypoint("Convent Belfry Terrace", "Act 4 · Convent Terraces", new Vector3(373f, 22.5f, 178f), HeadingBetween(pClimb2End, pMid2End));

            AddSlopeSegment("A4_TerraceClimb3", pMid2End, pClimb3End, 19.5f, 0f, RouteSurfaceStyle.StoneDeck, 3.5f, "ConventTerrace");
            AddWallAlongSegment("A4_TerraceWall3L", pMid2End, pClimb3End, -10.8f, 22f, 35f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A4_ClimbPole3", new Vector3(400f, 25.5f, 182f), 15.0f);

            float finishYaw = HeadingBetween(pClimb3End, pFinishEnd);
            AddFlatSegment("A4_FinishSanctuary", pClimb3End, pFinishEnd, 28f, 6.0f, 4.5f, 3.0f, RouteSurfaceStyle.StoneDeck, "FinishSanctuary");
            Vector3 finishCenter = Vector3.Lerp(pClimb3End, pFinishEnd, 0.48f);
            AddWaypoint("Finish · Convent Seawall Sanctuary", "Act 4 · Finish Sanctuary", finishCenter, finishYaw);

            // =========================================================================
            // ROUTE DEFINITION (5 CHECKPOINTS + UNOBSTRUCTED FINISH GATE)
            // =========================================================================
            route = new RouteDefinition
            {
                routeId = "convent-cliffs",
                routeName = "Convent Cliffs",
                characterId = "solana",
                parTimeMs = 68000,
                twoStarTimeMs = 90000,
                styleTarget = 3200,
                threeStarMinPeakStyleRank = StyleRank.S,
                threeStarRequiresZeroFalls = true,
                voidKillY = -12f,
                startSectionName = "Act 1 · High Grassy Cliff Overlook",
                startGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(8f, 77f, 8f),
                    TriggerHalfExtents = new Vector3(13f, 7f, 6f),
                    TriggerYawDeg = 45f
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Act 2 · Hillside Cobblestone Chute",
                        TriggerCenter = new Vector3(61f, 38f, 162f),
                        TriggerHalfExtents = new Vector3(13f, 8f, 8f),
                        RespawnPosition = new Vector3(61f, 34f, 158f),
                        RespawnYawDeg = 356f,
                        TriggerYawDeg = 356f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Act 2 · Waterfall Gorge Basin",
                        TriggerCenter = new Vector3(66f, 18f, 320f),
                        TriggerHalfExtents = new Vector3(13f, 8f, 8f),
                        RespawnPosition = new Vector3(62f, 14f, 316f),
                        RespawnYawDeg = 45f,
                        TriggerYawDeg = 45f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Act 3 · Lakeside Switchback",
                        TriggerCenter = new Vector3(210f, 17f, 325f),
                        TriggerHalfExtents = new Vector3(14f, 8.5f, 9f),
                        RespawnPosition = new Vector3(206f, 12.6f, 329f),
                        RespawnYawDeg = 137f,
                        TriggerYawDeg = 137f
                    },
                    new RouteCheckpointData
                    {
                        Index = 3,
                        Label = "CP 4",
                        SectionName = "Act 4 · Low Arched Stone Bridge",
                        TriggerCenter = new Vector3(156f, 14f, 184f),
                        TriggerHalfExtents = new Vector3(14f, 8.5f, 9f),
                        RespawnPosition = new Vector3(154f, 9.8f, 185f),
                        RespawnYawDeg = 99f,
                        TriggerYawDeg = 99f
                    },
                    new RouteCheckpointData
                    {
                        Index = 4,
                        Label = "CP 5",
                        SectionName = "Act 4 · Convent Terraces",
                        TriggerCenter = new Vector3(262f, 15f, 164f),
                        TriggerHalfExtents = new Vector3(14f, 8.5f, 9f),
                        RespawnPosition = new Vector3(258f, 10.9f, 164.5f),
                        RespawnYawDeg = 96f,
                        TriggerYawDeg = 96f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(finishCenter.x, 34f, finishCenter.z),
                    TriggerHalfExtents = new Vector3(16f, 9.5f, 22f),
                    TriggerYawDeg = finishYaw
                }
            };
        }
    }
}
