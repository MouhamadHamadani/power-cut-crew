using System.Collections.Generic;
using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>
    /// Screen areas that screen-space markers and bubbles must not cover: world-space HUD panels (the generator readout) register their rect here, and the marker overlay fades
    /// whatever would be drawn over one of them (Prompt 13 A5).
    /// </summary>
    public static class ScreenAvoid
    {
        private static readonly List<RectTransform> Panels = new List<RectTransform>();
        private static readonly Vector3[] Corners = new Vector3[4];

        public static void Register(RectTransform panel) { if (panel != null && !Panels.Contains(panel)) { Panels.Add(panel); } }

        public static void Unregister(RectTransform panel) { Panels.Remove(panel); }

        public static int Count => Panels.Count;

        /// <summary>Doc screenshots switch it off to show the overlap the fade fixes.</summary>
        public static bool Enabled = true;

        /// <summary>The screen rect (pixels) of a registered panel as seen from a camera; false when it is behind the camera.</summary>
        public static bool TryGetScreenRect(RectTransform panel, Camera cam, out Rect rect)
        {
            rect = default;
            if (panel == null || cam == null || !panel.gameObject.activeInHierarchy) { return false; }
            panel.GetWorldCorners(Corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector3 c in Corners)
            {
                Vector3 s = cam.WorldToScreenPoint(c);
                if (s.z <= 0f) { return false; }
                minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x);
                minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y);
            }
            rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        /// <summary>Does a box (bottom centre and size, the marker convention) overlap any registered panel on screen?</summary>
        public static bool Covers(Vector2 bottomCentre, Vector2 size, Camera cam)
        {
            if (!Enabled) { return false; }
            var box = new Rect(bottomCentre.x - size.x * 0.5f, bottomCentre.y, size.x, size.y);
            foreach (RectTransform panel in Panels)
            {
                if (TryGetScreenRect(panel, cam, out Rect r) && r.Overlaps(box)) { return true; }
            }
            return false;
        }
    }
}
