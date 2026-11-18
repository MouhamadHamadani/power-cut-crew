using System;
using System.Collections.Generic;
using PowerCutCrew.Core;
using PowerCutCrew.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// The settings page (main menu and pause menu share it), in the logo's style (Prompt 12): volume and mouse sensitivity are cable sliders with a plug handle,
    /// on / off settings are switches (invert Y, fullscreen, VSync, reduce motion), language and resolution are a value between two arrows. Keyboard / gamepad: up and
    /// down move between rows, left and right change a slider. Everything is saved in <see cref="GameSettings"/> the moment it changes.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Serializable]
        public class Choice
        {
            public Button Previous, Next;
            public TextMeshProUGUI Number;
            public LocalizedRtlText Word;
        }

        [SerializeField] private ThemedSlider _master, _music, _sfx, _sensitivity;
        [SerializeField] private ThemedToggle _invert, _fullscreen, _vsync, _reduceMotion;
        [SerializeField] private Choice _language = new Choice(), _resolution = new Choice();
        [SerializeField] private Button _back;

        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();
        private bool _refreshing;

        public event Action Closed;

        /// <summary>The control that gets the focus when the page opens.</summary>
        public GameObject First => _master != null ? _master.gameObject : (_back != null ? _back.gameObject : null);

        private void Awake()
        {
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!_resolutions.Contains(size)) { _resolutions.Add(size); }
            }
            Bind(_master, 0, GameSettings.MaxVolume, v => GameSettings.MasterVolume = v);
            Bind(_music, 0, GameSettings.MaxVolume, v => GameSettings.MusicVolume = v);
            Bind(_sfx, 0, GameSettings.MaxVolume, v => GameSettings.SfxVolume = v);
            Bind(_sensitivity, 1, GameSettings.MaxSensitivity, v => GameSettings.Sensitivity = v);
            Bind(_invert, v => GameSettings.InvertY = v);
            Bind(_fullscreen, v => GameSettings.Fullscreen = v);
            Bind(_vsync, v => GameSettings.VSync = v);
            Bind(_reduceMotion, v => GameSettings.ReduceMotion = v);
            BindChoice(_language, StepLanguage);
            BindChoice(_resolution, StepResolution);
            if (_back != null) { _back.onClick.AddListener(Close); }
        }

        private void Bind(ThemedSlider s, int min, int max, Action<int> set)
        {
            if (s == null) { return; }
            s.Slider.minValue = min;
            s.Slider.maxValue = max;
            s.Slider.onValueChanged.AddListener(v =>
            {
                if (_refreshing) { return; }
                set(Mathf.RoundToInt(v));
                GameSettings.Apply();
            });
        }

        private static void Bind(ThemedToggle t, Action<bool> set)
        {
            if (t == null) { return; }
            t.Changed += v => { set(v); GameSettings.Apply(); };
        }

        private static void BindChoice(Choice c, Action<int> step)
        {
            if (c == null) { return; }
            if (c.Previous != null) { c.Previous.onClick.AddListener(() => step(-1)); }
            if (c.Next != null) { c.Next.onClick.AddListener(() => step(1)); }
        }

        private void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            Refresh();
        }

        private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

        private void OnLocaleChanged(UnityEngine.Localization.Locale locale) => Refresh();

        public void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private int ResolutionIndex()
        {
            int w = GameSettings.ResolutionWidth > 0 ? GameSettings.ResolutionWidth : Screen.width;
            int h = GameSettings.ResolutionHeight > 0 ? GameSettings.ResolutionHeight : Screen.height;
            int best = -1;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                if (_resolutions[i].x == w && _resolutions[i].y == h) { return i; }
                if (_resolutions[i].x <= w) { best = i; }
            }
            return Mathf.Max(0, best);
        }

        private void StepLanguage(int dir)
        {
            string next = LocalizationSettings.SelectedLocale.Identifier.Code == "ar" ? "en" : "ar";
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(next);
            GameSettings.Language = next;
            Refresh();
        }

        private void StepResolution(int dir)
        {
            if (_resolutions.Count == 0) { return; }
            Vector2Int size = _resolutions[Mathf.Clamp(ResolutionIndex() + dir, 0, _resolutions.Count - 1)];
            GameSettings.ResolutionWidth = size.x;
            GameSettings.ResolutionHeight = size.y;
            GameSettings.Apply();
            Refresh();
        }

        private void Refresh()
        {
            _refreshing = true;
            if (_master != null) { _master.Slider.value = GameSettings.MasterVolume; _master.ShowValue(); }
            if (_music != null) { _music.Slider.value = GameSettings.MusicVolume; _music.ShowValue(); }
            if (_sfx != null) { _sfx.Slider.value = GameSettings.SfxVolume; _sfx.ShowValue(); }
            if (_sensitivity != null) { _sensitivity.Slider.value = GameSettings.Sensitivity; _sensitivity.ShowValue(); }
            _refreshing = false;
            if (_invert != null) { _invert.Value = GameSettings.InvertY; }
            if (_fullscreen != null) { _fullscreen.Value = GameSettings.Fullscreen; }
            if (_vsync != null) { _vsync.Value = GameSettings.VSync; }
            if (_reduceMotion != null) { _reduceMotion.Value = GameSettings.ReduceMotion; }
            bool arabic = LocalizationSettings.SelectedLocale != null && LocalizationSettings.SelectedLocale.Identifier.Code == "ar";
            ShowWord(_language, arabic ? "set.lang.ar" : "set.lang.en");
            if (_resolutions.Count > 0) { Vector2Int r = _resolutions[ResolutionIndex()]; ShowNumber(_resolution, r.x + " x " + r.y); }
            else { ShowNumber(_resolution, Screen.width + " x " + Screen.height); }
        }

        private static void ShowNumber(Choice c, string text)
        {
            if (c == null || c.Number == null) { return; }
            c.Number.gameObject.SetActive(true);
            if (c.Word != null) { c.Word.gameObject.SetActive(false); }
            c.Number.text = RtlBinding.IsArabic ? ArabicDigits.Convert(text) : text;
        }

        private static void ShowWord(Choice c, string key)
        {
            if (c == null || c.Word == null) { return; }
            if (c.Number != null) { c.Number.gameObject.SetActive(false); }
            c.Word.gameObject.SetActive(true);
            c.Word.SetKey(key);
        }
    }
}
