using PowerCutCrew.Core;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// The main menu (Prompt 12): Title (logo, Play solo, Play, Settings, Credits, Quit, language, version), the Play panel, Settings and Credits over a live street
    /// (the MenuBackdrop scene, loaded under the menu; its camera follows <see cref="MenuScreens"/>). Back and Escape go back one screen; every screen puts the
    /// keyboard / gamepad focus on its first control. The language switch re-lays the screen right to left without reloading (<see cref="RtlLayout"/>).
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        public const string BackdropScene = "MenuBackdrop";

        /// <summary>The live street is skipped in batch mode (bot runs never look at it); the menu PlayMode test turns it on.</summary>
        public static bool LoadBackdropInBatchMode;

        [SerializeField] private SettingsPanel _settingsPrefab;
        [SerializeField] private CreditsPanel _creditsPrefab;
        [SerializeField] private HowToPlayPanel _howToPrefab;
        [Tooltip("Shows the version (one constant: Core.BuildInfo.Version).")]
        [SerializeField] private LocalizedRtlText _version;
        [SerializeField] private GameObject _titleRoot;
        [SerializeField] private GameObject _titleFirst;
        [SerializeField] private NetPlayPanel _play;
        [SerializeField] private GameObject _playFirst;
        [Tooltip("The menu's own camera: the fallback picture when the live street is not there (batch mode, a failed load).")]
        [SerializeField] private Camera _fallbackCamera;

        private SettingsPanel _settings;
        private CreditsPanel _credits;
        private HowToPlayPanel _howTo;

        public SettingsPanel Settings => _settings;
        public CreditsPanel Credits => _credits;
        public HowToPlayPanel HowTo => _howTo;

        private void OnEnable() => PowerCutCrew.Net.HumanInput.ResetForMenu();   // back from a session: the cursor must be free (it stayed locked after Pause > Leave)

        private void Start()
        {
            if (_version != null)
            {
                _version.Format = text => string.Format(System.Globalization.CultureInfo.InvariantCulture, text, BuildInfo.Version);
                _version.Refresh();
            }
            if (_play != null)
            {
                _play.Opened += () => { MenuScreens.Show(MenuScreen.Play); Focus(_playFirst); };
                _play.Closed += ShowTitle;
            }
            MenuScreens.Show(MenuScreen.Title);
            Focus(_titleFirst);
            if ((!Application.isBatchMode || LoadBackdropInBatchMode) && SceneUtility.GetBuildIndexByScenePath(BackdropScene) >= 0 && !SceneManager.GetSceneByName(BackdropScene).isLoaded)
            {
                SceneManager.LoadSceneAsync(BackdropScene, LoadSceneMode.Additive).completed += _ =>
                {
                    if (_fallbackCamera != null) { _fallbackCamera.enabled = false; }   // the street's camera takes over
                    MenuScreens.Show(MenuScreens.Current);
                };
            }
        }

        private static void Focus(GameObject first)
        {
            if (first != null && EventSystem.current != null) { EventSystem.current.SetSelectedGameObject(first); }
        }

        private void ShowTitle()
        {
            if (_titleRoot != null) { _titleRoot.SetActive(true); }
            MenuScreens.Show(MenuScreen.Title);
            Focus(_titleFirst);
        }

        public void OpenPlay()
        {
            if (_play != null) { _play.Open(); }
        }

        public void OpenCredits()
        {
            if (_credits == null && _creditsPrefab != null)
            {
                _credits = Instantiate(_creditsPrefab);
                _credits.Closed += ShowTitle;
            }
            if (_credits == null) { return; }
            if (_titleRoot != null) { _titleRoot.SetActive(false); }
            _credits.gameObject.SetActive(true);
            MenuScreens.Show(MenuScreen.Credits);
            Focus(_credits.First);
        }

        public void OpenHowToPlay()
        {
            if (_howTo == null && _howToPrefab != null)
            {
                _howTo = Instantiate(_howToPrefab);   // a canvas of its own
                _howTo.Closed += ShowTitle;
            }
            if (_howTo == null) { return; }
            if (_titleRoot != null) { _titleRoot.SetActive(false); }
            _howTo.gameObject.SetActive(true);
            MenuScreens.Show(MenuScreen.HowToPlay);
            Focus(_howTo.First);
        }

        public void ToggleLanguage()
        {
            string next = LocalizationSettings.SelectedLocale.Identifier.Code == "ar" ? "en" : "ar";
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(next);
            GameSettings.Language = next;
        }

        public void OpenSettings()
        {
            if (_settings == null && _settingsPrefab != null)
            {
                _settings = Instantiate(_settingsPrefab);   // a canvas of its own
                _settings.Closed += ShowTitle;
            }
            if (_settings == null) { return; }
            if (_titleRoot != null) { _titleRoot.SetActive(false); }
            _settings.gameObject.SetActive(true);
            MenuScreens.Show(MenuScreen.Settings);
            Focus(_settings.First);
        }

        /// <summary>Back one screen: Settings, Credits, How to Play and Play go back to the Title.</summary>
        public void Back()
        {
            if (_settings != null && _settings.gameObject.activeSelf) { _settings.Close(); return; }
            if (_howTo != null && _howTo.gameObject.activeSelf) { _howTo.Close(); return; }
            if (_credits != null && _credits.gameObject.activeSelf) { _credits.Close(); return; }
            if (_play != null && _play.IsOpen) { _play.Back(); }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame)) { Back(); }
        }

        /// <summary>Editor only: Quit leaves play mode (the PlayMode test of the menu turns this off, it would end the test run).</summary>
        public static bool QuitStopsPlayMode = true;

        public void Quit()
        {
            Debug.Log("[UI] quit");
#if UNITY_EDITOR
            if (QuitStopsPlayMode) { UnityEditor.EditorApplication.isPlaying = false; }
#else
            Application.Quit();
#endif
        }
    }
}
