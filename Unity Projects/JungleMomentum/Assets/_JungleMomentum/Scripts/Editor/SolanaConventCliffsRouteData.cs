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

    /// <summary>
    /// Single source of truth for Route_Solana_ConventCliffs.unity (brand-new non-linear 3D coastal karst
    /// monastery & waterfall gorge route for Solana).
    /// - 0 Jump Pads, 100% 120 Hz Y-rotated OBB / angled wall-run / banked curved chute physics.
    /// - 3+ major turns: 90Â° cliffside bend, sweeping banked S-curve, 145Â°-180Â° hairpin switchback.
    /// - 76 m vertical elevation delta (Y=82 m High Convent Overlook -> Y=6 m Enclosed Waterfall Grotto -> Y=44 m Finish Bluff).
    /// - X-span (~406 m) / Z-span (~207 m) = 196.5% (>= 55% requirement), ~58-65 s optimal Vholume S-Rank pacing!
    /// </summary>
    public static class SolanaConventCliffsRouteData
    {
        public const float HScale = 0.80f;
        public const float OceanY = -12f;
        public const float SpawnYawDeg = 0f;

        private static Vector3 P(float x, float y, float z) => new Vector3(x * HScale, y, z * HScale);

        public static readonly Vector3 SpawnPos = P(0f, 82f, -4f);
        public static readonly Vector3 CentralKarstLandmarkPos = P(140f, -12f, 92f);
        public static readonly Vector3 GrottoStartPos = P(324f, 6f, 92f);
        public static readonly Vector3 GrottoEndPos = P(340f, 6f, 40f);
        public static readonly Vector3 GrottoLintelPos = P(336f, 6f, 52f);
        public static readonly Vector3 A1LintelPos = P(0f, 68f, 96f);

        public static void Build(
            out ArenaGeometry arena,
            out RouteDefinition route,
            out List<RouteBoxSpec> boxSpecs,
            out List<RouteRampSpec> rampSpecs,
            out List<ConventWaypointInfo> waypoints,
            out List<ConventPropAnchor> propAnchors)
        {
            var a = new ArenaGeometry
            {
                BoundsHalfSize = 1100f,
                HasFloorPlane = false,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -240f, MaxX = 380f, MinZ = -120f, MaxZ = 280f }
            };

            var bs = new List<RouteBoxSpec>();
            var rs = new List<RouteRampSpec>();
            var wps = new List<ConventWaypointInfo>();
            var anchors = new List<ConventPropAnchor>();

            arena = a;
            boxSpecs = bs;
            rampSpecs = rs;
            waypoints = wps;
            propAnchors = anchors;

            float HeadingBetween(Vector3 p0, Vector3 p1)
            {
                float h = Mathf.Atan2(p1.x - p0.x, p1.z - p0.z) * Mathf.Rad2Deg;
                return (h + 360f) % 360f;
            }

            void AddFlatSegment(string id, Vector3 p0, Vector3 p1, float width, float thickness, float extStart, float extEnd, RouteSurfaceStyle style, string anchorKind = null)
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

            void AddSlopeSegment(string id, Vector3 p0, Vector3 p1, float width, float bankAngleDeg, RouteSurfaceStyle style, float overlap = 0f, string anchorKind = null)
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

            void AddLintelAt(string id, Vector3 centerFloor, float yawDeg, float width, float clearanceY, float beamHeight, float depth)
            {
                var b = new ArenaBox
                {
                    Id = id,
                    MinX = centerFloor.x - width * 0.5f,
                    MaxX = centerFloor.x + width * 0.5f,
                    MinY = centerFloor.y + clearanceY,
                    MaxY = centerFloor.y + clearanceY + beamHeight,
                    MinZ = centerFloor.z - depth * 0.5f,
                    MaxZ = centerFloor.z + depth * 0.5f,
                    WallRunnable = false,
                    YawDeg = yawDeg
                };
                a.Boxes.Add(b);
                bs.Add(new RouteBoxSpec { Box = b, Style = RouteSurfaceStyle.TempleLintel });
            }

            void AddPole(string id, Vector3 basePos, float height = 16f, float radius = 0.42f)
            {
                a.Poles.Add(new SpeedPole { Id = id, X = basePos.x, Y = basePos.y, Z = basePos.z, Height = height, Radius = radius });
            }

            void AddWaypoint(string name, string act, Vector3 pos, float headingDeg)
            {
                wps.Add(new ConventWaypointInfo { Name = name, Act = act, Position = pos, HeadingDeg = (headingDeg + 360f) % 360f });
            }

            // =========================================================================
            // ACT 1: HIGH CONVENT OVERLOOK & 90Â° CLIFFSIDE BEND (Y = 82 -> 64 m)
            // =========================================================================
            Vector3 pStart = P(0f, 82f, -14f);
            Vector3 pStartEdge = P(0f, 82f, 28f);
            Vector3 pChute1End = P(0f, 68f, 78f);
            Vector3 pLintelEnd = P(0f, 68f, 114f);
            Vector3 pBend1End = P(24f, 66f, 150f);
            Vector3 pBend2End = P(64f, 64f, 166f);
            Vector3 pCp1End = P(106f, 64f, 166f);

            AddWaypoint("Start Overlook", "Act 1 Â· High Convent Overlook", SpawnPos, 0f);
            AddFlatSegment("A1_StartCourtyard", pStart, pStartEdge, 19f, 4.0f, 1.0f, 0.0f, RouteSurfaceStyle.StoneDeck, "ConventCourtyard");
            AddSlopeSegment("A1_OverlookChute", pStartEdge, pChute1End, 17.5f, 0f, RouteSurfaceStyle.GoldChute, 0f, "Aqueduct");
            AddFlatSegment("A1_LintelTerrace", pChute1End, pLintelEnd, 19.5f, 3.5f, 1.0f, 1.5f, RouteSurfaceStyle.StoneDeck, "CliffTerrace");
            // Keep stone archway completely open at standing/jumping height (no low invisible lintel box).

            // 90Â° Cliffside Bend (0Â° -> 34Â° -> 68Â° -> 90Â°) with outer wall-run cliff faces!
            AddSlopeSegment("A1_BendArc1", pLintelEnd, new Vector3(pBend1End.x, 66.8f, pBend1End.z), 21f, -5.0f, RouteSurfaceStyle.GoldChute, 0.5f, "CliffBend");
            AddWallAlongSegment("A1_BendWall1", pLintelEnd, pBend1End, -11.5f, 64f, 78f, 2.2f, true, RouteSurfaceStyle.MossWallRun);

            AddSlopeSegment("A1_BendArc2", new Vector3(pBend1End.x, 66.0f, pBend1End.z), new Vector3(pBend2End.x, 65.0f, pBend2End.z), 21f, -5.0f, RouteSurfaceStyle.GoldChute, 0.5f, "CliffBend");
            AddWallAlongSegment("A1_BendWall2", pBend1End, pBend2End, -11.5f, 62f, 76f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A1_BendPole", P(44f, 65f, 158f), 15f);

            AddFlatSegment("A1_CP1Terrace", pBend2End, pCp1End, 20f, 3.5f, 2.5f, 0.0f, RouteSurfaceStyle.StoneDeck, "CliffTerrace");
            AddPole("A1_CP1Pole", P(80f, 64f, 166f), 15f);
            AddWaypoint("CP 1 Â· Cliffside Bend", "Act 1 -> Act 2", P(88f, 64f, 166f), 90f);

            // =========================================================================
            // ACT 2: BANKED S-CURVE AQUEDUCT PLUNGE & ENCLOSED WATERFALL GROTTO (Y = 64 -> 6 m)
            // =========================================================================
            Vector3 pSCurveLeftEnd = P(154f, 48f, 204f);
            Vector3 pSCurveCrestEnd = P(188f, 48f, 205f);
            Vector3 pBasinStart = P(195f, 40f, 201f);
            Vector3 pBasinEnd = P(234f, 40f, 182f);
            Vector3 pVaultEnd = P(254f, 43.2f, 172f);
            Vector3 pDiveRightEnd = P(304f, 18f, 126f);
            Vector3 pGrottoEntry = GrottoStartPos;
            Vector3 pGrottoMidEnd = GrottoEndPos;
            Vector3 pGrottoExit = P(344f, 10f, 8f);

            AddSlopeSegment("A2_SCurveLeft", pCp1End, new Vector3(pSCurveLeftEnd.x, 48.6f, pSCurveLeftEnd.z), 21f, +3.5f, RouteSurfaceStyle.GoldChute, 0f, "Aqueduct");
            AddWallAlongSegment("A2_SCurveWallR", pCp1End, pSCurveLeftEnd, 11.4f, 46f, 68f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A2_SCurveCurbL", pCp1End, pSCurveLeftEnd, -11.2f, 46f, 66f, 1.8f, false, RouteSurfaceStyle.AccentPillar);
            AddWaypoint("S-Curve Left Apex", "Act 2 Â· Banked S-Curve Aqueduct", pSCurveLeftEnd, HeadingBetween(pCp1End, pSCurveLeftEnd));

            AddFlatSegment("A2_SCurveCrest", pSCurveLeftEnd, pSCurveCrestEnd, 22f, 3.5f, 4.5f, 1.5f, RouteSurfaceStyle.StoneDeck, "Aqueduct");
            AddWallAlongSegment("A2_SCurveCrestWallL", pSCurveLeftEnd - new Vector3(5f, 0f, 3f), pSCurveCrestEnd + new Vector3(5f, 0f, 0f), -12.0f, 47f, 62f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A2_CrestPole", P(172f, 48f, 205f), 15f);

            AddFlatSegment("A2_SlamBasin", pBasinStart, pBasinEnd, 24f, 3.5f, 4.0f, 1.0f, RouteSurfaceStyle.StoneDeck, "SlamBasin");
            AddWallAlongSegment("A2_SlamBasinWallL", pBasinStart, pBasinEnd, -13.0f, 39f, 55f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            {
                Vector3 recP0 = Vector3.Lerp(pBasinStart, pBasinEnd, 0.68f);
                float yawB = HeadingBetween(pBasinStart, pBasinEnd);
                float rB = yawB * Mathf.Deg2Rad;
                Vector3 leftOff = new Vector3(-Mathf.Cos(rB), 0f, Mathf.Sin(rB)) * 7.0f;
                AddSlopeSegment("A2_SlamRecoveryRamp",
                    new Vector3(recP0.x + leftOff.x, 40f, recP0.z + leftOff.z),
                    new Vector3(pBasinEnd.x + leftOff.x, 43.2f, pBasinEnd.z + leftOff.z),
                    6.0f, 0f, RouteSurfaceStyle.GoldChute, 0.5f);
            }
            AddFlatSegment("A2_VaultTerrace", new Vector3(pBasinEnd.x, 43.2f, pBasinEnd.z), pVaultEnd, 20.5f, 3.5f, 1.0f, 0.0f, RouteSurfaceStyle.StoneDeck, "Aqueduct");

            AddSlopeSegment("A2_SCurveDiveSE", pVaultEnd, new Vector3(pDiveRightEnd.x, 18.8f, pDiveRightEnd.z), 20.5f, -4.0f, RouteSurfaceStyle.GoldChute, 0f, "Aqueduct");
            AddWallAlongSegment("A2_DiveWallL", pVaultEnd, pDiveRightEnd, -11.2f, 17f, 45f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A2_DiveCurbR", pVaultEnd, pDiveRightEnd, 11.2f, 17f, 44f, 1.8f, false, RouteSurfaceStyle.AccentPillar);
            AddWaypoint("S-Curve Right Plunge", "Act 2 Â· Aqueduct Plunge", pDiveRightEnd, HeadingBetween(pVaultEnd, pDiveRightEnd));

            AddSlopeSegment("A2_GrottoPlunge", pDiveRightEnd, new Vector3(pGrottoEntry.x, 6.6f, pGrottoEntry.z), 20.5f, -3.0f, RouteSurfaceStyle.GoldChute, 0f, "GrottoEntry");
            AddWallAlongSegment("A2_GrottoPlungeWallL", pDiveRightEnd, pGrottoEntry, -11.2f, 5f, 24f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A2_GrottoPlungeCurbR", pDiveRightEnd, pGrottoEntry, 11.2f, 5f, 22f, 1.8f, false, RouteSurfaceStyle.AccentPillar);
            AddWaypoint("CP 2 Â· Waterfall Grotto Entry", "Act 2 Â· Enclosed Waterfall Grotto", P(322f, 6f, 96f), HeadingBetween(pDiveRightEnd, pGrottoEntry));

            AddFlatSegment("A2_GrottoFloor", pGrottoEntry, pGrottoMidEnd, 22f, 4.0f, 2.5f, 2.0f, RouteSurfaceStyle.StoneDeck, "GrottoCavern");
            AddWallAlongSegment("A2_GrottoWallL", pGrottoEntry, pGrottoMidEnd, -10.8f, 5.5f, 22f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A2_GrottoWallR", pGrottoEntry, pGrottoMidEnd, 10.8f, 5.5f, 22f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A2_GrottoPole", P(332f, 6f, 66f), 15f);
            // Keep Waterfall Grotto ceiling overhang completely clear at standing/jumping height.
            AddWaypoint("Waterfall Grotto Floor (Min Y)", "Act 2 Â· Enclosed Waterfall Grotto", P(332f, 6f, 66f), HeadingBetween(pGrottoEntry, pGrottoMidEnd));

            AddSlopeSegment("A2_GrottoExitRamp", pGrottoMidEnd, pGrottoExit, 20f, 0f, RouteSurfaceStyle.StoneDeck, 1.0f, "GrottoExit");
            AddPole("A2_GrottoExitPole", P(342f, 8f, 26f), 15f);
            AddWaypoint("CP 3 Â· Grotto Exit", "Act 2 -> Act 3", P(343f, 10f, 12f), HeadingBetween(pGrottoMidEnd, pGrottoExit));

            // =========================================================================
            // ACT 3: 180Â° DUAL-LINE CANYON SWITCHBACK (Y = 10 -> 16 m)
            // =========================================================================
            Vector3 pHairpinApproach = P(334f, 14f, -26f);
            Vector3 pHairpinApex = P(294f, 16f, -48f);
            Vector3 pSplitStart = P(246f, 16f, -46f);

            AddSlopeSegment("A3_HairpinApproach", pGrottoExit, pHairpinApproach, 20f, 0f, RouteSurfaceStyle.StoneDeck, 1.5f, "CliffTerrace");
            AddWallAlongSegment("A3_HairpinApproachWallL", pGrottoExit, pHairpinApproach, -11.2f, 9f, 25f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_HairpinPole1", P(339f, 12f, -9f), 15f);

            AddSlopeSegment("A3_HairpinCurve", pHairpinApproach, pHairpinApex, 22f, 0f, RouteSurfaceStyle.StoneDeck, 2.0f, "HairpinApex");
            AddWallAlongSegment("A3_HairpinOuterWall", pHairpinApproach, pHairpinApex, -12.2f, 13f, 28f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_HairpinPole2", P(314f, 15.5f, -37f), 15f);
            AddWaypoint("180Â° Hairpin Apex", "Act 3 Â· Canyon Switchback", pHairpinApex, HeadingBetween(pHairpinApproach, pHairpinApex));

            AddFlatSegment("A3_CP4SplitDeck", pHairpinApex, pSplitStart, 22f, 3.5f, 3.5f, 1.0f, RouteSurfaceStyle.StoneDeck, "CliffTerrace");
            AddWallAlongSegment("A3_HairpinExitWallL", pHairpinApex, pSplitStart, -12.0f, 15f, 28f, 2.2f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_HairpinApexPole", P(294f, 16f, -48f), 15f);
            AddPole("A3_HairpinExitPole", P(270f, 16f, -47f), 15f);
            AddWaypoint("CP 4 Â· Dual-Line Canyon Split", "Act 3 Â· Dual-Line Switchback", P(256f, 16f, -46f), HeadingBetween(pHairpinApex, pSplitStart));

            // --- LOWER SAFER GORGE LINE (Y = 14..16 m) ---
            Vector3 pLow1 = P(194f, 14f, -31f);
            Vector3 pLow2 = P(144f, 14f, -9f);
            Vector3 pLow3 = P(92f, 15f, 23f);
            Vector3 pConvStart = P(56f, 16f, 48f);
            Vector3 pConvEnd = P(24f, 16f, 70f);

            AddSlopeSegment("A3_LowBridge1", pSplitStart, pLow1, 18f, 0f, RouteSurfaceStyle.StoneDeck, 0f, "RockBridge");
            AddPole("A3_LowPole1", P(220f, 15f, -38f), 15f);
            AddFlatSegment("A3_LowIsland", pLow1, pLow2, 20.5f, 3.5f, 2.5f, 2.5f, RouteSurfaceStyle.StoneDeck, "GorgeIsland");
            AddPole("A3_LowPole2", P(169f, 14f, -20f), 15f);
            AddSlopeSegment("A3_LowBridge2", pLow2, pLow3, 18f, 0f, RouteSurfaceStyle.StoneDeck, 1.0f, "HangingBridge");
            AddPole("A3_LowPole3", P(118f, 15f, 7f), 15f);
            AddSlopeSegment("A3_LowRejoin", pLow3, pConvStart, 19f, 0f, RouteSurfaceStyle.StoneDeck, 1.0f, "RockBridge");
            AddPole("A3_LowRejoinPole", P(74f, 15.5f, 36f), 15f);

            // --- UPPER FASTER CLIFFSIDE WALL-RUN / INERTIA-WHIP RIDGE (Y = 23..26 m) ---
            Vector3 pUpStart = P(226f, 24f, -29f);
            Vector3 pUpMid = P(166f, 24f, -4f);
            Vector3 pUpEnd = P(96f, 23f, 34f);
            Vector3 pUpDropEnd = P(58f, 16f, 54f);

            AddPole("A3_UpperEntryPole", P(240f, 17.5f, -38f), 16f);
            AddFlatSegment("A3_UpperRidge1", pUpStart, pUpMid, 10.5f, 2.8f, 2.5f, 1.5f, RouteSurfaceStyle.GoldChute, "UpperRidge");
            AddWallAlongSegment("A3_UpperWallRun1", pUpStart, pUpMid, 6.2f, 22f, 36f, 2.0f, true, RouteSurfaceStyle.MossWallRun);
            AddPole("A3_UpperMidPole", P(164f, 24f, -3f), 15f);

            AddSlopeSegment("A3_UpperRidge2", pUpMid, pUpEnd, 10.5f, 0f, RouteSurfaceStyle.GoldChute, 0.5f, "UpperRidge");
            AddWallAlongSegment("A3_UpperWallRun2", pUpMid, pUpEnd, 6.2f, 21f, 35f, 2.0f, true, RouteSurfaceStyle.MossWallRun);
            AddSlopeSegment("A3_UpperDropChute", pUpEnd, pUpDropEnd, 12f, 0f, RouteSurfaceStyle.GoldChute, 0f, "Aqueduct");
            AddWaypoint("Upper Cliff Wall-Run Ridge", "Act 3 Â· Upper Line (Y=24m)", pUpMid, HeadingBetween(pUpStart, pUpMid));

            AddFlatSegment("A3_CP5Convergence", pConvStart, pConvEnd, 21f, 3.5f, 2.5f, 0.0f, RouteSurfaceStyle.StoneDeck, "CliffTerrace");
            AddPole("A3_CP5Pole", P(44f, 16f, 56f), 15f);
            AddWaypoint("CP 5 Â· Canyon Convergence", "Act 3 -> Act 4", P(36f, 16f, 62f), HeadingBetween(pConvStart, pConvEnd));

            // =========================================================================
            // ACT 4: COASTAL BLUFF ASCENT & SUNLIT FINISH SANCTUARY (Y = 16 -> 44 m)
            // =========================================================================
            Vector3 pApproachDip = P(-8f, 12f, 94f);
            Vector3 pChimneyBase = P(-22f, 12f, 106f);
            Vector3 pChimneyL1Start = P(-30f, 21f, 112f);
            Vector3 pChimneyL1End = P(-50f, 21f, 126f);
            Vector3 pChimneyL2Start = P(-54f, 28f, 129f);
            Vector3 pChimneyL2End = P(-74f, 28f, 143f);
            Vector3 pChimneyL3Start = P(-78f, 36f, 146f);
            Vector3 pChimneyL3End = P(-98f, 36f, 160f);
            Vector3 pBluffBridgeEnd = P(-124f, 44f, 169f);
            Vector3 pFinishEnd = P(-178f, 44f, 188f);

            AddSlopeSegment("A4_ApproachChute", pConvEnd, pApproachDip, 19f, 0f, RouteSurfaceStyle.GoldChute, 0f, "Aqueduct");
            AddFlatSegment("A4_ChimneyBaseTerrace", pApproachDip, pChimneyBase, 19f, 3.5f, 1.5f, 1.5f, RouteSurfaceStyle.StoneDeck, "CliffTerrace");
            AddPole("A4_ChimneyEntryPole", P(-20f, 13f, 104f), 17f);

            AddWallAlongSegment("A4_ChimneyWallL", pChimneyL1Start, pChimneyL3End, -8.2f, 19f, 46f, 2.4f, true, RouteSurfaceStyle.MossWallRun);
            AddWallAlongSegment("A4_ChimneyWallR", pChimneyL1Start, pChimneyL3End, 8.2f, 19f, 46f, 2.4f, true, RouteSurfaceStyle.MossWallRun);

            AddFlatSegment("A4_ChimneyStep1", pChimneyL1Start, pChimneyL1End, 16.5f, 3.0f, 2.5f, 1.5f, RouteSurfaceStyle.StoneDeck, "ChimneyLedge");
            AddPole("A4_ChimneyPole1", P(-46f, 21.5f, 123f), 17f);

            AddFlatSegment("A4_ChimneyStep2", pChimneyL2Start, pChimneyL2End, 16.5f, 3.0f, 2.5f, 1.5f, RouteSurfaceStyle.StoneDeck, "ChimneyLedge");
            AddPole("A4_ChimneyPole2", P(-70f, 28.5f, 140f), 17f);
            AddWaypoint("Rock Chimney Mid Ascent", "Act 4 Â· Coastal Bluff Ascent", P(-64f, 28f, 136f), HeadingBetween(pChimneyL1Start, pChimneyL3End));

            AddFlatSegment("A4_ChimneyTop", pChimneyL3Start, pChimneyL3End, 17.5f, 3.5f, 2.5f, 1.5f, RouteSurfaceStyle.StoneDeck, "CliffTerrace");
            AddSlopeSegment("A4_BluffSummitBridge", pChimneyL3End, pBluffBridgeEnd, 17.5f, 0f, RouteSurfaceStyle.GoldChute, 1.0f, "RockBridge");
            AddPole("A4_SummitPole", P(-118f, 41.5f, 167f), 16f);

            float finishYaw = HeadingBetween(pBluffBridgeEnd, pFinishEnd);
            AddFlatSegment("A4_FinishSanctuaryBluff", pBluffBridgeEnd, pFinishEnd, 26f, 5.0f, 2.0f, 2.0f, RouteSurfaceStyle.StoneDeck, "FinishBluff");
            Vector3 finishCenter = Vector3.Lerp(pBluffBridgeEnd, pFinishEnd, 0.52f);
            AddWaypoint("Finish Sanctuary Bluff", "Act 4 Â· Convent Finish Sanctuary", finishCenter, finishYaw);

            // =========================================================================
            // ROUTE DEFINITION (5 CHECKPOINTS + UNOBSTRUCTED FINISH GATE)
            // =========================================================================
            route = new RouteDefinition
            {
                routeId = "convent-cliffs",
                routeName = "Convent Cliffs",
                characterId = "solana",
                parTimeMs = 66000,
                twoStarTimeMs = 90000,
                styleTarget = 3800,
                threeStarMinPeakStyleRank = StyleRank.S,
                threeStarRequiresZeroFalls = true,
                voidKillY = -22f,
                startSectionName = "Act 1 Â· High Convent Overlook",
                startGate = new RouteGateData
                {
                    TriggerCenter = P(0f, 85f, 12f),
                    TriggerHalfExtents = new Vector3(10.5f, 6.0f, 4.0f),
                    TriggerYawDeg = 0f
                },
                checkpoints = new[]
                {
                    new RouteCheckpointData
                    {
                        Index = 0,
                        Label = "CP 1",
                        SectionName = "Act 2 Â· Banked S-Curve Aqueduct",
                        TriggerCenter = P(88f, 68f, 166f),
                        TriggerHalfExtents = new Vector3(10.5f, 7.0f, 6.0f),
                        RespawnPosition = P(84f, 64f, 166f),
                        RespawnYawDeg = 90f,
                        TriggerYawDeg = 90f
                    },
                    new RouteCheckpointData
                    {
                        Index = 1,
                        Label = "CP 2",
                        SectionName = "Act 2 Â· Enclosed Waterfall Grotto",
                        TriggerCenter = P(322f, 10f, 96f),
                        TriggerHalfExtents = new Vector3(11.5f, 7.5f, 7.0f),
                        RespawnPosition = P(324f, 6f, 92f),
                        RespawnYawDeg = 162f,
                        TriggerYawDeg = 152f
                    },
                    new RouteCheckpointData
                    {
                        Index = 2,
                        Label = "CP 3",
                        SectionName = "Act 3 Â· 180Â° Canyon Switchback",
                        TriggerCenter = P(343f, 14f, 12f),
                        TriggerHalfExtents = new Vector3(11.5f, 7.5f, 7.0f),
                        RespawnPosition = P(343f, 10f, 12f),
                        RespawnYawDeg = 188f,
                        TriggerYawDeg = 175f
                    },
                    new RouteCheckpointData
                    {
                        Index = 3,
                        Label = "CP 4",
                        SectionName = "Act 3 Â· Dual-Line Gorge & Ridge",
                        TriggerCenter = P(256f, 20f, -46f),
                        TriggerHalfExtents = new Vector3(11.5f, 7.5f, 7.0f),
                        RespawnPosition = P(256f, 16f, -46f),
                        RespawnYawDeg = 282f,
                        TriggerYawDeg = 272f
                    },
                    new RouteCheckpointData
                    {
                        Index = 4,
                        Label = "CP 5",
                        SectionName = "Act 4 Â· Coastal Bluff Ascent",
                        TriggerCenter = P(36f, 20f, 62f),
                        TriggerHalfExtents = new Vector3(12.0f, 8.0f, 7.0f),
                        RespawnPosition = P(36f, 16f, 62f),
                        RespawnYawDeg = 308f,
                        TriggerYawDeg = 305f
                    }
                },
                finishGate = new RouteGateData
                {
                    TriggerCenter = new Vector3(finishCenter.x, 50f, finishCenter.z),
                    TriggerHalfExtents = new Vector3(14.0f, 9.0f, 22.0f),
                    TriggerYawDeg = finishYaw
                }
            };
        }
    }
}
