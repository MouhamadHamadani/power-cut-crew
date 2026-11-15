using PowerCutCrew.Core;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.UI
{
    /// <summary>The saved audio / screen settings and the saved language, applied once per process: by Bootstrap, or by the main menu when the game was started there directly (Editor).</summary>
    public static class StartupSettings
    {
        private static bool _applied;

        /// <summary>Call after the localization system is initialized.</summary>
        public static void ApplyOnce()
        {
            if (_applied) { return; }
            _applied = true;
            GameSettings.Apply();
            string saved = GameSettings.Language;
            if (!string.IsNullOrEmpty(saved)) { LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(saved) ?? LocalizationSettings.SelectedLocale; }
            LocalizationSettings.SelectedLocaleChanged += locale => GameSettings.Language = locale.Identifier.Code;
        }
    }
}
