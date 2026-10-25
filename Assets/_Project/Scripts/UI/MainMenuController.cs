using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.UI
{
    /// <summary>Main menu hooks: EN/AR toggle, settings page and quit.</summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private SettingsPanel _settingsPrefab;
        private SettingsPanel _settings;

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
