using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// Esc in the street: Resume, Settings, How to Play, Leave session (Esc or gamepad East goes back one screen). The game does not stop (the other players keep playing); the menu only frees the cursor and stops this player's own input.
    /// The host leaving ends the session for everybody (the clients get the usual "host left" message), so the host sees a warning under the buttons.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private Button _resume;
        [SerializeField] private Button _settings;
        [SerializeField] private Button _leave;
        [SerializeField] private GameObject _hostWarning;
        [SerializeField] private SettingsPanel _settingsPrefab;
        [SerializeField] private Button _howTo;
        [SerializeField] private HowToPlayPanel _howToPrefab;
        private SettingsPanel _settingsPanel;
        private HowToPlayPanel _howToPanel;

        public HowToPlayPanel HowTo => _howToPanel;

        public static PauseMenu Instance { get; private set; }

        public bool IsOpen => _root != null && _root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => SceneManager.sceneLoaded += OnSceneLoaded;

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.name.StartsWith("Street_") || Instance != null) { return; }   // every street scene (the dressed one and the grey box)
            PauseMenu prefab = Resources.Load<PauseMenu>("PauseMenu");
            if (prefab != null) { Instantiate(prefab); }
        }

        private void Awake()
        {
            Instance = this;
            _root.SetActive(false);
            _settingsPanel = Instantiate(_settingsPrefab);   // a canvas of its own: nested canvases do not draw
            _settingsPanel.gameObject.SetActive(false);
            _resume.onClick.AddListener(Close);
            _settings.onClick.AddListener(OpenSettings);
            _leave.onClick.AddListener(Leave);
            _settingsPanel.Closed += () => _root.SetActive(true);
            if (_howToPrefab != null)
            {
                _howToPanel = Instantiate(_howToPrefab);
                _howToPanel.gameObject.SetActive(false);
                _howToPanel.Closed += () => _root.SetActive(true);
            }
            if (_howTo != null) { _howTo.onClick.AddListener(OpenHowToPlay); }
        }

        private void OnDestroy()
        {
            if (Instance == this) { Instance = null; HumanInput.PauseOpen = false; }
            if (_settingsPanel != null) { Destroy(_settingsPanel.gameObject); }
            if (_howToPanel != null) { Destroy(_howToPanel.gameObject); }
        }

        private void Update()
        {
            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool east = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            if (!esc && !east) { return; }
            if (_settingsPanel.gameObject.activeSelf) { _settingsPanel.Close(); }
            else if (_howToPanel != null && _howToPanel.gameObject.activeSelf) { _howToPanel.Close(); }
            else if (IsOpen) { Close(); }
            else if (esc) { Open(); }   // East only goes back: in the street it is a game button
        }

        public void Open()
        {
            bool host = NetSession.Instance != null && NetSession.Instance.IsHost;
            _hostWarning.SetActive(host);
            _root.SetActive(true);
            HumanInput.PauseOpen = true;
        }

        public void Close()
        {
            _root.SetActive(false);
            _settingsPanel.gameObject.SetActive(false);
            if (_howToPanel != null) { _howToPanel.gameObject.SetActive(false); }
            HumanInput.PauseOpen = false;
        }

        public void OpenSettings()
        {
            _root.SetActive(false);
            _settingsPanel.gameObject.SetActive(true);
        }

        public void OpenHowToPlay()
        {
            if (_howToPanel == null) { return; }
            _root.SetActive(false);
            _howToPanel.gameObject.SetActive(true);
        }

        private void Leave()
        {
            HumanInput.PauseOpen = false;
            if (NetSession.Instance != null) { NetSession.Instance.LeaveToMenu(); }
        }
    }
}
