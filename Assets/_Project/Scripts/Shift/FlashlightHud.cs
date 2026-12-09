using System.Globalization;
using PowerCutCrew.Core;
using PowerCutCrew.Localization;
using PowerCutCrew.Net;
using PowerCutCrew.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// The flashlight on the HUD (Prompt 13 B): a small battery icon (segments, not a number) that flickers with the light and turns red when low, the key to press for the
    /// active device, and a short hint when the light is off because the hands are busy, the battery is too low or it just died. Built in code from <see cref="UiTheme"/>.
    /// </summary>
    public class FlashlightHud : MonoBehaviour
    {
        private const int Segments = 4;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { return; }
            var go = new GameObject("FlashlightHud");
            DontDestroyOnLoad(go);
            go.AddComponent<FlashlightHud>();
        }

        private Canvas _canvas;
        private Image[] _segments;
        private Image _frame;
        private LocalizedRtlText _key, _hint;
        private float _hintUntil;
        private string _keyShown;

        private void OnEnable()
        {
            FlashlightState.Refused += OnRefused;
            FlashlightState.HandsBusyChanged += OnHandsBusy;
            FlashlightState.Died += OnDied;
        }

        private void OnDisable()
        {
            FlashlightState.Refused -= OnRefused;
            FlashlightState.HandsBusyChanged -= OnHandsBusy;
            FlashlightState.Died -= OnDied;
        }

        private void ShowHint(string key)
        {
            if (_hint == null) { return; }
            _hint.SetKey(key);
            _hint.gameObject.SetActive(true);
            _hintUntil = Time.unscaledTime + 3f;
        }

        private void OnRefused(FlashlightState.Refusal why)
        {
            ShowHint(why == FlashlightState.Refusal.HandsBusy ? "fl.hint.busy" : why == FlashlightState.Refusal.Locked ? "fl.hint.dead" : "fl.hint.low");
        }

        private void OnHandsBusy(bool busy) { if (busy) { ShowHint("fl.hint.busy"); } }
        private void OnDied() => ShowHint("fl.hint.dead");

        private void Build()
        {
            UiTheme theme = UiTheme.Instance;
            _canvas = HudKit.MakeCanvas("FlashlightCanvas", 15);
            _canvas.transform.SetParent(transform, false);
            RectTransform box = HudKit.MakeRect(_canvas.transform, "Box", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(360f, 120f));
            _frame = HudKit.MakeImage(box, "BatteryFrame", theme.RoundBorder, theme.Cream, new Vector2(110f, 52f));
            ((RectTransform)_frame.transform).anchorMin = ((RectTransform)_frame.transform).anchorMax = new Vector2(0f, 1f);
            ((RectTransform)_frame.transform).pivot = new Vector2(0f, 1f);
            ((RectTransform)_frame.transform).anchoredPosition = new Vector2(0f, 0f);
            _segments = new Image[Segments];
            for (int i = 0; i < Segments; i++)
            {
                Image s = HudKit.MakeImage(_frame.transform, "Segment" + i, theme.Round, theme.Lamp, new Vector2(18f, 30f));
                ((RectTransform)s.transform).anchoredPosition = new Vector2(-39f + i * 26f, 0f);
                _segments[i] = s;
            }
            _key = HudKit.MakeText(box, "Key", "fl.key", 28f, theme.Cream, TextAlignmentOptions.TopLeft, new Vector2(240f, 40f));
            var kr = (RectTransform)_key.transform;
            kr.anchorMin = kr.anchorMax = new Vector2(0f, 1f);
            kr.pivot = new Vector2(0f, 1f);
            kr.anchoredPosition = new Vector2(124f, -6f);
            _hint = HudKit.MakeText(box, "Hint", "fl.hint.busy", 30f, theme.Lamp, TextAlignmentOptions.TopLeft, new Vector2(700f, 44f));
            var hr = (RectTransform)_hint.transform;
            hr.anchorMin = hr.anchorMax = new Vector2(0f, 1f);
            hr.pivot = new Vector2(0f, 1f);
            hr.anchoredPosition = new Vector2(0f, -62f);
            _hint.gameObject.SetActive(false);
        }

        private void Update()
        {
            bool show = FlashlightState.Active && SceneManager.GetActiveScene().name.StartsWith("Street_") && !HumanInput.PauseOpen;
            if (_canvas == null)
            {
                if (!show) { return; }
                Build();
            }
            _canvas.enabled = show;
            if (!show) { return; }
            UiTheme theme = UiTheme.Instance;
            // the battery: lit segments for the charge, a flicker when the light stutters, red when low
            float charge = FlashlightState.Charge01;
            int lit = Mathf.CeilToInt(charge * Segments - 0.001f);
            Color c = FlashlightState.Flickering || charge < 0.2f ? theme.Spark : theme.Lamp;
            float alpha = FlashlightState.On ? 1f : 0.55f;
            if (FlashlightState.Flickering && !GameSettings.ReduceMotion) { alpha *= Mathf.PingPong(Time.unscaledTime * 8f, 1f) > 0.35f ? 1f : 0.3f; }
            for (int i = 0; i < Segments; i++)
            {
                _segments[i].enabled = i < lit;
                _segments[i].color = new Color(c.r, c.g, c.b, alpha);
            }
            _frame.color = FlashlightState.Locked ? theme.Spark : theme.Cream;
            string key = ActiveDevice.Name("F", "Y");
            if (key != _keyShown)
            {
                _keyShown = key;
                _key.Format = text => string.Format(CultureInfo.InvariantCulture, text, key);
                _key.Refresh();
            }
            if (_hint.gameObject.activeSelf && Time.unscaledTime > _hintUntil) { _hint.gameObject.SetActive(false); }
        }
    }
}
