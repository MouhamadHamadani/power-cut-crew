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
    /// The settings page (main menu and pause menu share it): one row per setting with a value and a minus / plus button. Numbers are whole steps shown as plain digits (they read the
    /// same in Arabic); on/off and language are localized words. Everything is saved in <see cref="GameSettings"/> the moment it changes.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public Button Minus, Plus;
            public TextMeshProUGUI Number;
            public LocalizedRtlText Word;
        }

        public const int Master = 0, Music = 1, Sfx = 2, Sensitivity = 3, Invert = 4, Language = 5, Fullscreen = 6, Resolution = 7, VSync = 8, RowCount = 9;

        [SerializeField] private Row[] _rows = new Row[RowCount];
        [SerializeField] private Button _back;

        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();

        public event Action Closed;

        private void Awake()
        {
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!_resolutions.Contains(size)) { _resolutions.Add(size); }
            }
            for (int i = 0; i < _rows.Length; i++)
            {
                int row = i;
                _rows[i].Minus.onClick.AddListener(() => Step(row, -1));
                _rows[i].Plus.onClick.AddListener(() => Step(row, 1));
            }
            _back.onClick.AddListener(Close);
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

        private void Step(int row, int dir)
        {
            switch (row)
            {
                case Master: GameSettings.MasterVolume += dir; break;
                case Music: GameSettings.MusicVolume += dir; break;
                case Sfx: GameSettings.SfxVolume += dir; break;
                case Sensitivity: GameSettings.Sensitivity += dir; break;
                case Invert: GameSettings.InvertY = !GameSettings.InvertY; break;
                case Fullscreen: GameSettings.Fullscreen = !GameSettings.Fullscreen; break;
                case VSync: GameSettings.VSync = !GameSettings.VSync; break;
                case Language:
                    string next = LocalizationSettings.SelectedLocale.Identifier.Code == "ar" ? "en" : "ar";
                    LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(next);
                    break;
                case Resolution:
                    if (_resolutions.Count == 0) { break; }
                    Vector2Int size = _resolutions[Mathf.Clamp(ResolutionIndex() + dir, 0, _resolutions.Count - 1)];
                    GameSettings.ResolutionWidth = size.x;
                    GameSettings.ResolutionHeight = size.y;
                    break;
            }
            GameSettings.Apply();
            Refresh();
        }

        private void Refresh()
        {
            Show(Master, GameSettings.MasterVolume.ToString());
            Show(Music, GameSettings.MusicVolume.ToString());
            Show(Sfx, GameSettings.SfxVolume.ToString());
            Show(Sensitivity, GameSettings.Sensitivity.ToString());
            ShowWord(Invert, GameSettings.InvertY ? "set.on" : "set.off");
            ShowWord(Fullscreen, GameSettings.Fullscreen ? "set.on" : "set.off");
            ShowWord(VSync, GameSettings.VSync ? "set.on" : "set.off");
            ShowWord(Language, LocalizationSettings.SelectedLocale != null && LocalizationSettings.SelectedLocale.Identifier.Code == "ar" ? "set.lang.ar" : "set.lang.en");
            if (_resolutions.Count > 0) { Vector2Int r = _resolutions[ResolutionIndex()]; Show(Resolution, r.x + " x " + r.y); }
            else { Show(Resolution, Screen.width + " x " + Screen.height); }
        }

        private void Show(int row, string number)
        {
            _rows[row].Number.gameObject.SetActive(true);
            _rows[row].Word.gameObject.SetActive(false);
            _rows[row].Number.text = number;
        }

        private void ShowWord(int row, string key)
        {
            _rows[row].Number.gameObject.SetActive(false);
            _rows[row].Word.gameObject.SetActive(true);
            _rows[row].Word.SetKey(key);
        }
    }
}
