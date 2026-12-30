using System;
using UnityEngine;

namespace JungleMomentum.Data
{
    /// <summary>
    /// Silent, FMOD-ready static C# gameplay transition event bus.
    /// Zero AudioSources, audio clips, or placeholder audio managers live in the project;
    /// bind FMOD studio events cleanly to these callbacks later.
    /// </summary>
    public static class GameplayAudioEvents
    {
        // Movement & Dual-Mass feedback transitions
        public static event Action<Vector3, float> Jumped;
        public static event Action<Vector3, float> Landed;
        public static event Action<Vector3> SprintStarted;
        public static event Action<Vector3> SprintStopped;
        public static event Action<Vector3, int> WallRunStarted;
        public static event Action<Vector3, int> WallKicked;
        public static event Action<Vector3, string> PoleLaunched;
        public static event Action<Vector3, float> SlamBounced;
        public static event Action<Vector3> InertiaWhipped;

        // Style Combo Meter transitions (DMC-style variety tracker — FMOD-ready)
        public static event Action<StyleSkillEventArgs> OnStyleSkillTriggered;
        public static event Action<StyleRank, StyleRank, float> OnStyleRankChanged;
        public static event Action<StyleRank, StyleRank, StyleDropReason> OnStyleDropped;

        // Route, Date Scene, and Jungle Hub transitions
        public static event Action<string, int, int, int> CheckpointReached;
        public static event Action<string, ChemistryRank, int, int, bool> RouteFinished;
        public static event Action<string, ChemistryRank> DateSceneStarted;
        public static event Action<string, int, string, int> DateChoiceSelected;
        public static event Action<string, string, int> DateEndingReached;
        public static event Action<string, string> HubTransitionRequested;
        public static event Action<bool> RomanceBoardToggled;

        public static void RaiseJumped(Vector3 position, float horizontalSpeed) =>
            Jumped?.Invoke(position, horizontalSpeed);

        public static void RaiseLanded(Vector3 position, float impactSpeed) =>
            Landed?.Invoke(position, impactSpeed);

        public static void RaiseSprintStarted(Vector3 position) =>
            SprintStarted?.Invoke(position);

        public static void RaiseSprintStopped(Vector3 position) =>
            SprintStopped?.Invoke(position);

        public static void RaiseWallRunStarted(Vector3 position, int wallSide) =>
            WallRunStarted?.Invoke(position, wallSide);

        public static void RaiseWallKicked(Vector3 position, int wallSide) =>
            WallKicked?.Invoke(position, wallSide);

        public static void RaisePoleLaunched(Vector3 position, string poleId) =>
            PoleLaunched?.Invoke(position, poleId);

        public static void RaiseSlamBounced(Vector3 position, float strength) =>
            SlamBounced?.Invoke(position, strength);

        public static void RaiseInertiaWhipped(Vector3 position) =>
            InertiaWhipped?.Invoke(position);

        public static void RaiseStyleSkillTriggered(StyleSkillEventArgs args) =>
            OnStyleSkillTriggered?.Invoke(args);

        public static void RaiseStyleRankChanged(StyleRank previousRank, StyleRank newRank, float meterValue) =>
            OnStyleRankChanged?.Invoke(previousRank, newRank, meterValue);

        public static void RaiseStyleDropped(StyleRank previousRank, StyleRank newRank, StyleDropReason reason) =>
            OnStyleDropped?.Invoke(previousRank, newRank, reason);

        public static void RaiseCheckpointReached(string routeId, int checkpointIndex, int splitMs, int deltaMs) =>
            CheckpointReached?.Invoke(routeId, checkpointIndex, splitMs, deltaMs);

        public static void RaiseRouteFinished(string routeId, ChemistryRank rank, int timeMs, int styleScore, bool isNewRecord) =>
            RouteFinished?.Invoke(routeId, rank, timeMs, styleScore, isNewRecord);

        public static void RaiseDateSceneStarted(string characterId, ChemistryRank rank) =>
            DateSceneStarted?.Invoke(characterId, rank);

        public static void RaiseDateChoiceSelected(string characterId, int choiceIndex, string endingId, int hearts) =>
            DateChoiceSelected?.Invoke(characterId, choiceIndex, endingId, hearts);

        public static void RaiseDateEndingReached(string characterId, string endingId, int hearts) =>
            DateEndingReached?.Invoke(characterId, endingId, hearts);

        public static void RaiseHubTransitionRequested(string fromScene, string toScene) =>
            HubTransitionRequested?.Invoke(fromScene, toScene);

        public static void RaiseRomanceBoardToggled(bool isOpen) =>
            RomanceBoardToggled?.Invoke(isOpen);
    }
}
