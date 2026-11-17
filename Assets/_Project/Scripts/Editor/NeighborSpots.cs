using System.Collections.Generic;
using PowerCutCrew.Characters;
using UnityEngine;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 11, bug 5: where a neighbor may stand. A spot is valid when a ray down finds a flat floor, a 0.35 m x 1.7 m capsule standing on it touches nothing of the
    /// building, and (on a balcony) it is at least 0.35 m out from the facade. The building art has no colliders of its own, so the check puts temporary mesh colliders on it.
    /// </summary>
    public static class NeighborSpots
    {
        public const float Radius = 0.35f, Height = 1.7f, FloorTolerance = 0.03f, FacadeClearance = 0.35f;

        /// <summary>Mesh colliders on every mesh under the roots that has none (not on neighbors). Remove them with <see cref="Remove"/>.</summary>
        public static List<Collider> AddProbes(params Transform[] roots)
        {
            var added = new List<Collider>();
            foreach (Transform root in roots)
            {
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null || mf.GetComponentInParent<NeighborFigure>(true) != null) { continue; }
                    var c = mf.gameObject.AddComponent<MeshCollider>();
                    c.sharedMesh = mf.sharedMesh;
                    added.Add(c);
                }
            }
            Physics.SyncTransforms();
            return added;
        }

        public static void Remove(List<Collider> probes)
        {
            foreach (Collider c in probes) { if (c != null) { Object.DestroyImmediate(c); } }
            Physics.SyncTransforms();
        }

        /// <summary>The floor under a point (a ray down from 1.2 m above it), if it is flat and within <paramref name="maxDrop"/> of the point's height.</summary>
        public static bool Floor(Vector3 at, float maxDrop, out Vector3 feet)
        {
            feet = at;
            if (!Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 1.2f + maxDrop) || hit.normal.y < 0.9f) { return false; }
            feet = hit.point;
            return true;
        }

        /// <summary>Is the capsule of a standing neighbor on these feet free of everything with a collider?</summary>
        public static bool Free(Vector3 feet)
        {
            Vector3 bottom = feet + Vector3.up * (Radius + FloorTolerance), top = feet + Vector3.up * (Height - Radius);
            return !Physics.CheckCapsule(bottom, top, Radius, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>A full check of a spot near <paramref name="at"/>; <paramref name="facade"/> (a point on the wall behind, with <paramref name="street"/> pointing away from it) only for balconies.</summary>
        public static bool Valid(Vector3 at, float maxDrop, Vector3? facade, Vector3 street, out Vector3 feet, out string why)
        {
            why = null;
            if (!Floor(at, maxDrop, out feet)) { why = "no floor under it"; return false; }
            if (facade.HasValue && Vector3.Dot(feet - facade.Value, street.normalized) < FacadeClearance) { why = "too close to the facade"; return false; }
            if (!Free(feet)) { why = "no room to stand"; return false; }
            return true;
        }
    }
}
