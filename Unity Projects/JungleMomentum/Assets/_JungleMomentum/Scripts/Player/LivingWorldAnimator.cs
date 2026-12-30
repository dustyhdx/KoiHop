using System;
using UnityEngine;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Lightweight visual-only ambient motion animator for Living World Architecture (0 AudioSources, 0 physics).
    /// Animates:
    /// - Stylized drifting clouds across the horizon / cloud sea
    /// - Gentle wind sway on decorative foliage trees/bushes
    /// - Circling distant gliding bird silhouettes (with subtle wing flap)
    /// </summary>
    public class LivingWorldAnimator : MonoBehaviour
    {
        [Serializable]
        public struct CloudEntry
        {
            public Transform Target;
            public Vector3 Origin;
            public float DriftSpeed;
            public float DriftSpan;
            public float BobAmp;
            public float Phase;
        }

        [Serializable]
        public struct FoliageEntry
        {
            public Transform Target;
            public Quaternion BaseRotation;
            public float SwayAngleDeg;
            public float SwaySpeed;
            public float Phase;
        }

        [Serializable]
        public struct GliderBirdEntry
        {
            public Transform Root;
            public Transform LeftWing;
            public Transform RightWing;
            public Vector3 OrbitCenter;
            public float OrbitRadius;
            public float AngularSpeed;
            public float VerticalAmp;
            public float FlapSpeed;
            public float Phase;
        }

        [SerializeField] private CloudEntry[] clouds = Array.Empty<CloudEntry>();
        [SerializeField] private FoliageEntry[] foliage = Array.Empty<FoliageEntry>();
        [SerializeField] private GliderBirdEntry[] birds = Array.Empty<GliderBirdEntry>();

        private float _time;

        public void Configure(CloudEntry[] cloudList, FoliageEntry[] foliageList, GliderBirdEntry[] birdList)
        {
            clouds = cloudList ?? Array.Empty<CloudEntry>();
            foliage = foliageList ?? Array.Empty<FoliageEntry>();
            birds = birdList ?? Array.Empty<GliderBirdEntry>();
        }

        private void Update()
        {
            _time += Time.deltaTime;

            for (int i = 0; i < clouds.Length; i++)
            {
                ref readonly CloudEntry c = ref clouds[i];
                if (c.Target == null) continue;
                float span = Mathf.Max(20f, c.DriftSpan);
                float offset = Mathf.Repeat(_time * c.DriftSpeed + c.Phase * span, span * 2f) - span;
                float bob = Mathf.Sin(_time * 0.42f + c.Phase * 6.283f) * c.BobAmp;
                c.Target.position = new Vector3(c.Origin.x + offset, c.Origin.y + bob, c.Origin.z);
            }

            for (int i = 0; i < foliage.Length; i++)
            {
                ref readonly FoliageEntry f = ref foliage[i];
                if (f.Target == null) continue;
                float swayX = Mathf.Sin(_time * f.SwaySpeed + f.Phase) * f.SwayAngleDeg;
                float swayZ = Mathf.Cos(_time * f.SwaySpeed * 0.78f + f.Phase * 1.3f) * f.SwayAngleDeg * 0.72f;
                f.Target.localRotation = f.BaseRotation * Quaternion.Euler(swayX, 0f, swayZ);
            }

            for (int i = 0; i < birds.Length; i++)
            {
                ref readonly GliderBirdEntry b = ref birds[i];
                if (b.Root == null) continue;
                float ang = _time * b.AngularSpeed + b.Phase;
                float cosA = Mathf.Cos(ang);
                float sinA = Mathf.Sin(ang);
                float y = b.OrbitCenter.y + Mathf.Sin(ang * 2f + b.Phase) * b.VerticalAmp;
                Vector3 pos = new Vector3(
                    b.OrbitCenter.x + cosA * b.OrbitRadius,
                    y,
                    b.OrbitCenter.z + sinA * b.OrbitRadius);

                Vector3 tangent = new Vector3(-sinA * b.AngularSpeed, 0f, cosA * b.AngularSpeed);
                if (tangent.sqrMagnitude > 1e-5f)
                    b.Root.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, -14f * Mathf.Sign(b.AngularSpeed));
                b.Root.position = pos;

                float flap = Mathf.Sin(_time * b.FlapSpeed + b.Phase * 3.1f) * 24f;
                if (b.LeftWing != null) b.LeftWing.localRotation = Quaternion.Euler(0f, 0f, flap);
                if (b.RightWing != null) b.RightWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }
    }
}
