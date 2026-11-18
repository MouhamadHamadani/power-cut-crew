using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerCutCrew.Vfx
{
    /// <summary>
    /// Development tool (Prompt 12, the orange ribbon): F10 (or -vfxcensus) shows every effect that is drawing right now, on screen and as a log line each second: the
    /// VfxManager loops (effect, owner key, position, age) and every enabled LineRenderer / TrailRenderer and playing ParticleSystem in the scene (its path, position, age).
    /// -ribbonprobe also takes a screenshot (with the list on it) the first few times a pour stream is drawn. Development builds and the Editor only.
    /// </summary>
    public class VfxCensus : MonoBehaviour
    {
        private bool _on;
        private float _nextLog, _nextScan, _nextShot;
        private int _shots;
        private readonly bool _probe = PowerCutCrew.Net.LaunchArgs.Has("-ribbonprobe");
        private readonly Dictionary<int, float> _firstSeen = new Dictionary<int, float>();
        private readonly List<string> _lines = new List<string>();
        private GUIStyle _style;

        /// <summary>The lines of the last scan (tests and tools).</summary>
        public IReadOnlyList<string> Lines => _lines;

        private void Awake()
        {
            _on = PowerCutCrew.Net.LaunchArgs.Has("-vfxcensus") || _probe;
        }

        private float Age(Object o)
        {
            int id = o.GetInstanceID();
            if (!_firstSeen.TryGetValue(id, out float t)) { _firstSeen[id] = t = Time.unscaledTime; }
            return Time.unscaledTime - t;
        }

        private static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null && sb.Length < 90; p = p.parent) { sb.Insert(0, p.name + "/"); }
            return sb.ToString();
        }

        private static string Pos(Vector3 p) => $"({p.x:F1}, {p.y:F1}, {p.z:F1})";

        private void Scan()
        {
            _lines.Clear();
            VfxManager vfx = VfxManager.Instance;
            if (vfx != null) { vfx.DescribeLoops(_lines); }
            var seen = new HashSet<int>();
            foreach (LineRenderer l in FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))
            {
                if (!l.enabled || !l.gameObject.activeInHierarchy || l.positionCount == 0) { continue; }
                seen.Add(l.GetInstanceID());
                float width = l.widthMultiplier * l.widthCurve.Evaluate(0.5f);
                _lines.Add($"line {PathOf(l.transform)} from {Pos(l.GetPosition(0))} to {Pos(l.GetPosition(l.positionCount - 1))} width {width * 100f:F1} cm, material {(l.sharedMaterial != null ? l.sharedMaterial.name : "none")}, age {Age(l):F1} s");
            }
            foreach (TrailRenderer t in FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None))
            {
                if (!t.enabled || !t.gameObject.activeInHierarchy) { continue; }
                seen.Add(t.GetInstanceID());
                _lines.Add($"trail {PathOf(t.transform)} at {Pos(t.transform.position)}, age {Age(t):F1} s");
            }
            foreach (ParticleSystem ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (!ps.isPlaying || ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) { continue; }
                seen.Add(ps.GetInstanceID());
                _lines.Add($"particles {PathOf(ps.transform)} at {Pos(ps.transform.position)}, {ps.particleCount} live, age {Age(ps):F1} s");
            }
            var gone = new List<int>();
            foreach (int id in _firstSeen.Keys) { if (!seen.Contains(id)) { gone.Add(id); } }
            foreach (int id in gone) { _firstSeen.Remove(id); }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame) { _on = !_on; }
            if (!_on) { return; }
            if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 0.25f; Scan(); }
            if (Time.unscaledTime >= _nextLog)
            {
                _nextLog = Time.unscaledTime + 1f;
                Debug.Log($"[Census] {_lines.Count} drawing: " + string.Join(" | ", _lines));
            }
            if (_probe && _shots < 6 && Time.unscaledTime >= _nextShot && _lines.Exists(l => l.StartsWith("line ") && l.Contains("PourStream")))
            {
                _nextShot = Time.unscaledTime + 4f;
                string dir = PowerCutCrew.Net.LaunchArgs.Get("-shotdir");
                if (string.IsNullOrEmpty(dir)) { dir = "Logs"; }
                System.IO.Directory.CreateDirectory(dir);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"ribbon_probe_{_shots++}.png"));
                Debug.Log("[Census] a pour stream is drawn: screenshot taken. " + string.Join(" | ", _lines));
            }
        }

        private void OnGUI()
        {
            if (!_on) { return; }
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            var sb = new StringBuilder("EFFECTS CENSUS (F10)\n");
            foreach (string l in _lines) { sb.AppendLine(l); }
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(8, 60, 900, 18 + _lines.Count * 17), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(14, 62, 890, 18 + _lines.Count * 17), sb.ToString(), _style);
        }
    }
}
