using System;
using System.Collections.Generic;
using PowerCutCrew.Cables;
using UnityEngine;

namespace PowerCutCrew.Street
{
    /// <summary>
    /// The cable spaghetti over the street: the signature look, and only a look. Every wire hangs as a catenary (<see cref="CableSag"/>) and all of them are drawn into one
    /// mesh with the playable cables' own <see cref="CableSpline"/> and <see cref="CableTubeMesh"/>, once, when the scene loads: no physics, no colliders, nothing per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class OverheadCables : MonoBehaviour
    {
        [Serializable]
        public struct Wire
        {
            public Vector3 From, To;
            [Tooltip("How far the middle hangs below the straight line (m).")]
            public float Sag;
        }

        public Wire[] Wires = new Wire[0];

        private Mesh _mesh;

        public int Count => Wires.Length;

        /// <summary>The lowest point of a wire (its ends are exact, its middle hangs).</summary>
        public static float LowestPoint(Wire w) => Mathf.Min(w.From.y, w.To.y, (w.From.y + w.To.y) * 0.5f - w.Sag);

        private void Awake() => Build();

        public void Build()
        {
            StreetTuning t = StreetTuning.Instance;
            var points = new List<Vector3>(t.WireSegments + 1);
            var samples = new List<Vector3>(CableSpline.SampleCount(t.WireSegments + 1, t.WireSubdivisions) + 1);
            var tube = new CableTubeMesh(t.WireSides, t.WireRadius, (samples.Capacity + 2) * Mathf.Max(1, Wires.Length));   // two samples of room per wire for its end caps
            tube.Clear();
            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            foreach (Wire w in Wires)
            {
                CableSag.Points(toLocal.MultiplyPoint3x4(w.From), toLocal.MultiplyPoint3x4(w.To), w.Sag, t.WireSegments, points);
                CableSpline.Sample(points, t.WireSubdivisions, samples);
                tube.AddTube(samples);
            }
            if (_mesh == null) { _mesh = new Mesh { name = "OverheadCables", hideFlags = HideFlags.DontSave }; }
            tube.Apply(_mesh);
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        private void OnDestroy()
        {
            if (_mesh != null) { Destroy(_mesh); }
        }
    }
}
