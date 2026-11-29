using System.Globalization;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.Generator
{
    /// <summary>World-space readout above the generator: state, fuel bar, heat bar and "load / rated A". Everything localized (EN / AR).</summary>
    public class GeneratorPanel : MonoBehaviour
    {
        [SerializeField] private LocalizedRtlText _stateLabel;
        [SerializeField] private LocalizedRtlText _loadLabel;
        [Tooltip("Optional: \"Outlets 2 / 4\".")]
        [SerializeField] private LocalizedRtlText _outletsLabel;
        [SerializeField] private RectTransform _fuelBar;
        [SerializeField] private RectTransform _heatBar;
        [SerializeField] private Image _heatImage;

        private string _stateKey;
        private float _shownLoad = -1f;
        private float _shownRated = -1f;
        private int _shownOutlets = -1;

        private static string KeyFor(GeneratorState s)
        {
            switch (s)
            {
                case GeneratorState.Running: return "gen.state.running";
                case GeneratorState.OutOfFuel: return "gen.state.out_of_fuel";
                case GeneratorState.Overheated: return "gen.state.overheated";
                default: return "gen.state.off";
            }
        }

        /// <summary>Bars are children of a 250 px wide background, anchored left: the width is the fill.</summary>
        private static void SetBar(RectTransform bar, float fill)
        {
            float full = ((RectTransform)bar.parent).rect.width;
            bar.sizeDelta = new Vector2(Mathf.Max(1f, full * Mathf.Clamp01(fill)), 0f);
        }

        private void OnEnable() => PowerCutCrew.Core.ScreenAvoid.Register(transform as RectTransform);
        private void OnDisable() => PowerCutCrew.Core.ScreenAvoid.Unregister(transform as RectTransform);

        private void Awake()
        {
            // drawn after the smoke, sparks and steam that rise past it: the readout is never hidden behind a puff of particles
            var canvas = GetComponent<Canvas>();
            if (canvas != null) { canvas.overrideSorting = true; canvas.sortingOrder = 30; }
        }

        private void Update()
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen == null) { return; }
            string key = KeyFor(gen.State);
            if (key != _stateKey)
            {
                _stateKey = key;
                _stateLabel.SetKey(key);
            }
            SetBar(_fuelBar, gen.Fuel / gen.Capacity);
            float heat01 = gen.Heat / 100f;
            SetBar(_heatBar, heat01);
            Color heatColor = Color.Lerp(new Color(0.2f, 0.8f, 0.3f), new Color(0.95f, 0.15f, 0.1f), heat01);
            // a broken fan belt: the bar pulses between its colour and spark red
            if (gen.HeatAlarm) { heatColor = Color.Lerp(heatColor, new Color(1f, 0.3f, 0.24f), 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)); }
            _heatImage.color = heatColor;

            if (_outletsLabel != null && gen.OutletCount != _shownOutlets)
            {
                _shownOutlets = gen.OutletCount;
                int open = _shownOutlets, all = gen.Outlets.Length;
                _outletsLabel.Format = text => string.Format(CultureInfo.InvariantCulture, text, open, all);
                _outletsLabel.Refresh();
            }
            float load = gen.Load;
            float rated = gen.RatedAmps;
            if (!Mathf.Approximately(load, _shownLoad) || !Mathf.Approximately(rated, _shownRated))
            {
                _shownLoad = load;
                _shownRated = rated;
                _loadLabel.Format = text => string.Format(text, load.ToString("0.#", CultureInfo.InvariantCulture), rated.ToString("0.#", CultureInfo.InvariantCulture));
                _loadLabel.Refresh();
            }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null) { transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position); }
        }
    }
}
