using UnityEngine;

namespace JungleMomentum.Physics
{
    /// <summary>
    /// Holds the authoritative ArenaGeometry (boxes, ramps, speed poles, launch pads, bounds)
    /// for KinetaPhysics analytical collision and interaction in the current scene.
    /// </summary>
    public class ArenaGeometryProvider : MonoBehaviour
    {
        [SerializeField] private ArenaGeometry geometry = new ArenaGeometry();
        [SerializeField] private Vector3 spawnPosition = new Vector3(0f, 0f, -40f);
        [SerializeField] private float spawnYawDeg = 0f;

        public ArenaGeometry Geometry => geometry;
        public Vector3 SpawnPosition => spawnPosition;
        public float SpawnYawRad => spawnYawDeg * Mathf.Deg2Rad;

        public void SetArenaData(ArenaGeometry newGeometry, Vector3 newSpawnPosition, float newSpawnYawDeg)
        {
            geometry = newGeometry ?? new ArenaGeometry();
            spawnPosition = newSpawnPosition;
            spawnYawDeg = newSpawnYawDeg;
        }

        private void OnDrawGizmosSelected()
        {
            if (geometry == null) return;

            Gizmos.color = new Color(0f, 0.9f, 1f, 0.4f);
            if (geometry.Poles != null)
            {
                foreach (var p in geometry.Poles)
                {
                    Gizmos.DrawWireSphere(new Vector3(p.X, p.Y + p.Height * 0.5f, p.Z), KinetaPhysics.PoleInteractRadius);
                }
            }

            Gizmos.color = new Color(1f, 0.85f, 0f, 0.6f);
            if (geometry.LaunchPads != null)
            {
                foreach (var pad in geometry.LaunchPads)
                {
                    Gizmos.DrawWireSphere(new Vector3(pad.X, pad.Y, pad.Z), pad.Radius);
                }
            }
        }
    }
}
