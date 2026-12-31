using System;
using System.Text;
using UnityEditor;
using UnityEngine;
using JungleMomentum.Data;
using JungleMomentum.Editor;
using JungleMomentum.Physics;

public static class DebugRoutePilot
{
    public static string Trace()
    {
        SolanaConventCliffsRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out _, out _, out _, out _);
        CharacterPhysicsProfile prof = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>("Assets/_JungleMomentum/Data/Profiles/Profile_Solana.asset");
        PhysicsModifiers mods = prof.ComputeModifiers();
        DualMassSettings dms = prof.ToDualMassSettings();
        float Dt = KinetaPhysics.FixedTimestep;

        PlayerPhysicsState st = KinetaPhysics.CreateInitialPlayerState(SolanaConventCliffsRouteData.SpawnPos, SolanaConventCliffsRouteData.SpawnYawDeg * Mathf.Deg2Rad);
        var dm = new DualMassSystem();
        dm.Reset(Vector3.zero, true, in dms);

        Vector3[] nav =
        {
            new Vector3(13f, 74f, 13f), new Vector3(44f, 54f, 74f), new Vector3(60f, 34f, 148f),
            new Vector3(60f, 34f, 180f), new Vector3(48f, 18f, 254f), new Vector3(54f, 14f, 306f),
            new Vector3(84f, 14f, 336f), new Vector3(140f, 14f, 356f), new Vector3(196f, 13f, 340f),
            new Vector3(224f, 12f, 310f), new Vector3(208f, 10.8f, 258f), new Vector3(164f, 10.0f, 222f),
            new Vector3(148f, 9.8f, 188f), new Vector3(162f, 9.8f, 180f), new Vector3(204f, 10.2f, 173f),
            new Vector3(246f, 10.5f, 166f), new Vector3(278f, 11.5f, 162f), new Vector3(308f, 16.5f, 166f),
            new Vector3(332f, 16.5f, 170f), new Vector3(362f, 22.5f, 176f), new Vector3(384f, 22.5f, 180f),
            new Vector3(414f, 28.0f, 184f), new Vector3(440f, 28.0f, 187f)
        };
        int navIdx = 0;
        var sb = new StringBuilder();
        for (int step = 0; step < 9600; step++)
        {
            while (navIdx < nav.Length - 1)
            {
                Vector2 diff = new Vector2(nav[navIdx].x - st.Position.x, nav[navIdx].z - st.Position.z);
                if (diff.magnitude < 11.5f) navIdx++;
                else break;
            }
            Vector3 tgt = nav[navIdx];
            float dx = tgt.x - st.Position.x;
            float dz = tgt.z - st.Position.z;
            float desiredYaw = Mathf.Atan2(dx, dz);
            float dyaw = Mathf.DeltaAngle(st.Yaw * Mathf.Rad2Deg, desiredYaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            st.Yaw += Mathf.Clamp(dyaw, -10.0f * Dt, 10.0f * Dt);

            bool onDownhill = KinetaPhysics.SampleRampAt(st.Position.x, st.Position.z, arena.Ramps, out RampSample rs) &&
                              (Mathf.Sin(st.Yaw) * rs.DownX + Mathf.Cos(st.Yaw) * rs.DownZ > 0.20f);
            bool wantPole = !string.IsNullOrEmpty(st.NearPoleId) && st.NearPoleId != "A3_UpperEntryPole";
            if (wantPole)
            {
                Vector3 poleTgt = (new Vector2(dx, dz).magnitude < 14f && navIdx < nav.Length - 1) ? nav[navIdx + 1] : tgt;
                st.Yaw = Mathf.Atan2(poleTgt.x - st.Position.x, poleTgt.z - st.Position.z);
                float dy = poleTgt.y - st.Position.y;
                st.Pitch = dy > 3.5f ? 0.36f : (dy > 1.0f ? 0.20f : 0.10f);
            }
            else st.Pitch = 0f;

            float curH = KinetaPhysics.HorizontalSpeed(st.Velocity);
            bool onFlatCoast = st.Grounded && !onDownhill && Mathf.Abs(dyaw) < 0.22f && navIdx >= 6 && navIdx <= 16 && st.SlideBoostCooldown <= 0f && curH >= 7.2f && curH < 13.8f;
            bool keepSlide = st.IsSliding && !onDownhill && navIdx >= 6 && navIdx <= 16 && curH >= 12.2f && Mathf.Abs(dyaw) < 0.25f;
            bool wantJump = (dm.IsSlamWindowActive && (navIdx == 3 || navIdx == 6)) || st.IsWallRunning;
            bool crouch = (onDownhill || onFlatCoast || keepSlide) && !wantJump && !wantPole && Mathf.Abs(dyaw) < 0.45f;

            var inp = new MovementInput
            {
                Forward = 1f, Right = Mathf.Clamp(dyaw * 1.6f, -1f, 1f),
                CrouchHeld = crouch, CrouchJustPressed = crouch && !st.IsCrouching,
                SprintHeld = !crouch, JumpJustPressed = wantJump, JumpHeld = wantJump, InteractJustPressed = wantPole
            };
            MovementEvents ev = KinetaPhysics.Step(ref st, in inp, arena, Dt, in mods);
            dm.Step(ref st, in inp, in ev, in dms, Dt);

            if (step % 240 == 0 || st.Position.y < -12f)
            {
                sb.AppendLine($"t={step * Dt:F2}s nav={navIdx} pos=({st.Position.x:F1},{st.Position.y:F1},{st.Position.z:F1}) vel=({st.Velocity.x:F1},{st.Velocity.y:F1},{st.Velocity.z:F1}) grd={st.Grounded} spd={KinetaPhysics.HorizontalSpeed(st.Velocity):F1}");
                if (st.Position.y < -12f) break;
            }
            if (Vector3.Distance(st.Position, new Vector3(440f, 28f, 187f)) < 14f)
            {
                sb.AppendLine($"FINISHED at t={step * Dt:F2}s pos={st.Position}");
                break;
            }
        }
        return sb.ToString();
    }
}
