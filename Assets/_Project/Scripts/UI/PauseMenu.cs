using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// Esc in the street: Resume, Settings, Leave session. The game does not stop (the other players keep playing); the menu only frees the cursor and stops this player's own input.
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
        private SettingsPanel _settingsPanel;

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
        }

        private void OnDestroy()
        {
            if (Instance == this) { Instance = null; HumanInput.PauseOpen = false; }
            if (_settingsPanel != null) { Destroy(_settingsPanel.gameObject); }
        }

        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) { return; }
            if (_settingsPanel.gameObject.activeSelf) { _settingsPanel.Close(); }
            else if (IsOpen) { Close(); }
            else { Open(); }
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
            HumanInput.PauseOpen = false;
        }

        public void OpenSettings()
        {
            _root.SetActive(false);
            _settingsPanel.gameObject.SetActive(true);
        }

        private void Leave()
        {
            HumanInput.PauseOpen = false;
            if (NetSession.Instance != null) { NetSession.Instance.LeaveToMenu(); }
        }
    }
}
