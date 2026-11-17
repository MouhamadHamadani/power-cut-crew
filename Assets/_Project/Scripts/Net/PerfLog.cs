using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace PowerCutCrew.Net
{
    /// <summary>Frame times of a stretch of play (plain C#, unit tested): average fps, the 1 % low and the worst frame.</summary>
    public class FrameStats
    {
        private readonly List<float> _frames = new List<float>(1024);

        public int Count => _frames.Count;

        public void Add(float seconds)
        {
            if (seconds > 0f) { _frames.Add(seconds); }
        }

        public void Clear() => _frames.Clear();

        public float AverageFps
        {
            get
            {
                double sum = 0;
                foreach (float f in _frames) { sum += f; }
                return sum > 0 ? (float)(_frames.Count / sum) : 0f;
            }
        }

        /// <summary>The fps of the slowest 1 % of the frames (their average): what a stutter feels like.</summary>
        public float OnePercentLowFps
        {
            get
            {
                if (_frames.Count == 0) { return 0f; }
                var sorted = new List<float>(_frames);
                sorted.Sort((a, b) => b.CompareTo(a));
                int n = Mathf.Max(1, sorted.Count / 100);
                double sum = 0;
                for (int i = 0; i < n; i++) { sum += sorted[i]; }
                return (float)(n / sum);
            }
        }

        public float WorstFrameMs
        {
            get
            {
                float worst = 0f;
                foreach (float f in _frames) { worst = Mathf.Max(worst, f); }
                return worst * 1000f;
            }
        }
    }

    /// <summary>-perflog: every 10 s a line with the average fps, the 1 % low and the worst frame goes to Logs/perf-&lt;role&gt;-&lt;time&gt;.txt (and the log), with a total for the street when the game quits.</summary>
    public class PerfLog : MonoBehaviour
    {
        private const float Window = 10f;

        private readonly FrameStats _window = new FrameStats();
        private readonly FrameStats _street = new FrameStats();
        private float _windowStart;
        private string _path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (!LaunchArgs.Has("-perflog")) { return; }
            var go = new GameObject("PerfLog") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<PerfLog>();
        }

        private void Awake()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, $"perf-{LaunchArgs.Role}-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            Write($"# {Application.productName} {Application.version}, {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, target {Application.targetFrameRate} fps, vsync {QualitySettings.vSyncCount}");
            _windowStart = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            // -uncap: measure what the machine can do, not the 60 fps the session asks for
            if (LaunchArgs.Has("-uncap") && Application.targetFrameRate != -1) { Application.targetFrameRate = -1; }
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            _window.Add(Time.unscaledDeltaTime);
            if (scene.StartsWith("Street_")) { _street.Add(Time.unscaledDeltaTime); }
            if (Time.realtimeSinceStartup - _windowStart < Window) { return; }
            _windowStart = Time.realtimeSinceStartup;
            Write(Line("t " + Time.realtimeSinceStartup.ToString("F0", CultureInfo.InvariantCulture) + " s " + scene, _window));
            _window.Clear();
        }

        private static string Line(string label, FrameStats s)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}: avg {1:F1} fps, 1% low {2:F1} fps, worst frame {3:F1} ms, {4} frames", label, s.AverageFps, s.OnePercentLowFps, s.WorstFrameMs, s.Count);
        }

        private void Write(string line)
        {
            Debug.Log("[Perf] " + line);
            try { File.AppendAllText(_path, line + Environment.NewLine); }
            catch (Exception e) { Debug.LogWarning("[Perf] could not write: " + e.Message); }
        }

        private void OnApplicationQuit()
        {
            if (_street.Count > 0) { Write(Line("TOTAL in the street", _street)); }
        }
    }
}
