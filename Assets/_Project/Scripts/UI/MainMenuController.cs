using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.UI
{
    /// <summary>Main menu hooks: EN/AR toggle, settings page and quit.</summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private SettingsPanel _settingsPrefab;
        [SerializeField] private CreditsPanel _creditsPrefab;
        [Tooltip("Shows the version (one constant: Core.BuildInfo.Version).")]
        [SerializeField] private PowerCutCrew.Localization.LocalizedRtlText _version;
        private SettingsPanel _settings;
        private CreditsPanel _credits;

        private void Start()
        {
            if (_version == null) { return; }
            _version.Format = text => string.Format(System.Globalization.CultureInfo.InvariantCulture, text, PowerCutCrew.Core.BuildInfo.Version);
            _version.Refresh();
        }

        public void OpenCredits()
        {
            if (_credits == null && _creditsPrefab != null) { _credits = Instantiate(_creditsPrefab); }
            if (_credits != null) { _credits.gameObject.SetActive(true); }
        }

        public void ToggleLanguage()
        {
            string next = LocalizationSettings.SelectedLocale.Identifier.Code == "ar" ? "en" : "ar";
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(next);
        }

        public void OpenSettings()
        {
            if (_settings == null && _settingsPrefab != null) { _settings = Instantiate(_settingsPrefab); }   // a canvas of its own
            if (_settings != null) { _settings.gameObject.SetActive(true); }
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
