using System.Collections.Generic;
using UnityEngine;

namespace PowerCutCrew.Cables
{
    /// <summary>
    /// How a wire hangs between two points (plain C#, unit tested): a catenary with a given sag. Used for the dead overhead cables of the street, which are
    /// drawn once with <see cref="CableSpline"/> and <see cref="CableTubeMesh"/> like the playable cables, but never move.
    /// </summary>
    public static class CableSag
    {
        /// <summary>The catenary parameter a for a span and a sag: a (cosh(span / 2a) - 1) = sag. Solved by bisection (it has no closed form).</summary>
        public static float Parameter(float span, float sag)
        {
            if (span <= 0f || sag <= 0f) { return float.PositiveInfinity; }
            float lo = span * 0.02f, hi = span * span / (8f * sag) + span;   // the value for a parabola is always inside
            for (int i = 0; i < 48; i++)
            {
                float mid = 0.5f * (lo + hi);
                float s = mid * ((float)System.Math.Cosh(span / (2.0 * mid)) - 1f);
                if (s > sag) { lo = mid; } else { hi = mid; }
            }
            return 0.5f * (lo + hi);
        }

        /// <summary>
        /// Points of a wire from a to b that sags by <paramref name="sag"/> metres below the straight line at its middle. The ends are exact.
        /// A wire between ends of different height is the level catenary sheared onto the chord (good for the gentle slopes of a street).
        /// </summary>
        public static void Points(Vector3 a, Vector3 b, float sag, int segments, List<Vector3> output)
        {
            output.Clear();
            int n = Mathf.Max(1, segments);
            Vector3 flat = b - a;
            flat.y = 0f;
            float span = flat.magnitude;
            float k = Parameter(span, sag);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (sag > 0f && span > 0f && i > 0 && i < n)
                {
                    float x = (t - 0.5f) * span;
                    // height of the catenary above its lowest point, turned into the drop below the chord
                    float rise = k * ((float)System.Math.Cosh(x / k) - 1f);
                    p.y -= sag - rise;
                }
                output.Add(p);
            }
        }
    }
}
