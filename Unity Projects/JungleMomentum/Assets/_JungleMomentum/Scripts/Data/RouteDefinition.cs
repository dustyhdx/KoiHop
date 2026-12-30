using System;
using UnityEngine;

namespace JungleMomentum.Data
{
    public enum ChemistryRank
    {
        C = 0,
        B = 1,
        A = 2,
        S = 3
    }

    public enum RouteRunState
    {
        Ready,
        Running,
        Finished
    }

    [Serializable]
    public struct RouteCheckpointData
    {
        public int Index;
        public string Label;
        public string SectionName;
        public Vector3 TriggerCenter;
        public Vector3 TriggerHalfExtents;
        public Vector3 RespawnPosition;
        public float RespawnYawDeg;
    }

    [Serializable]
    public struct RouteGateData
    {
        public Vector3 TriggerCenter;
        public Vector3 TriggerHalfExtents;
    }

    [Serializable]
    public class RouteRecordData
    {
        public string routeId;
        public int bestTimeMs = -1;
        public int[] bestSplitsMs = Array.Empty<int>();
        public int bestStyleScore;
        public string bestRank = "C";
    }

    [Serializable]
    public class RouteDefinition
    {
        public string routeId = "cascading-temple-chutes";
        public string routeName = "Cascading Temple Chutes";
        public string characterId = "solana";
        public int parTimeMs = 62000;
        public int twoStarTimeMs = 88000;
        public int styleTarget = 2600;
        public StyleRank threeStarMinPeakStyleRank = StyleRank.S;
        public bool threeStarRequiresZeroFalls = true;
        public float voidKillY = -20f;
        public string startSectionName = "Section 1 · Sunlit Descent Steps";
        public RouteGateData startGate;
        public RouteCheckpointData[] checkpoints = Array.Empty<RouteCheckpointData>();
        public RouteGateData finishGate;

        public int EffectiveTwoStarTimeMs =>
            twoStarTimeMs > parTimeMs ? twoStarTimeMs : Mathf.RoundToInt(parTimeMs * 1.40f);

        public bool ContainsPoint(in RouteGateData gate, Vector3 p)
        {
            return Mathf.Abs(p.x - gate.TriggerCenter.x) <= gate.TriggerHalfExtents.x &&
                   Mathf.Abs(p.y - gate.TriggerCenter.y) <= gate.TriggerHalfExtents.y &&
                   Mathf.Abs(p.z - gate.TriggerCenter.z) <= gate.TriggerHalfExtents.z;
        }

        public bool ContainsPoint(in RouteCheckpointData cp, Vector3 p)
        {
            return Mathf.Abs(p.x - cp.TriggerCenter.x) <= cp.TriggerHalfExtents.x &&
                   Mathf.Abs(p.y - cp.TriggerCenter.y) <= cp.TriggerHalfExtents.y &&
                   Mathf.Abs(p.z - cp.TriggerCenter.z) <= cp.TriggerHalfExtents.z;
        }
    }
}
