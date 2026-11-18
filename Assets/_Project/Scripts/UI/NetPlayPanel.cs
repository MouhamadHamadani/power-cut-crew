using PowerCutCrew.Localization;
using PowerCutCrew.Net;
using TMPro;
using UnityEngine;

namespace PowerCutCrew.UI
{
    /// <summary>Temporary Play panel: Host (Local), Join (IP), Host (Steam), Back. Replaced by the real lobby UI later.</summary>
    public class NetPlayPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private GameObject _mainButtons;
        [SerializeField] private TMP_InputField _address;
        [SerializeField] private LocalizedRtlText _message;

        /// <summary>The panel opened (Play, or an error to show) / closed (Back): the main menu moves its camera and focus (Prompt 12). No networking here.</summary>
        public event System.Action Opened, Closed;

        public bool IsOpen => _panel != null && _panel.activeSelf;

        private void Awake()
        {
            // a missing reference is named here instead of showing up later as a bare NullReferenceException
            if (_panel == null) { Debug.LogError($"[UI] {name}: NetPlayPanel._panel is not assigned", this); }
            if (_mainButtons == null) { Debug.LogError($"[UI] {name}: NetPlayPanel._mainButtons is not assigned", this); }
            if (_message == null) { Debug.LogError($"[UI] {name}: NetPlayPanel._message is not assigned", this); }
        }

        private System.Collections.IEnumerator Start()
        {
            yield return UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation;
            StartupSettings.ApplyOnce();
            if (_panel != null) { _panel.SetActive(false); }
            if (!string.IsNullOrEmpty(NetSession.PendingMenuMessageKey))
            {
                if (_panel != null) { _panel.SetActive(true); }
                if (_mainButtons != null) { _mainButtons.SetActive(false); }
                Say(NetSession.PendingMenuMessageKey);
                NetSession.PendingMenuMessageKey = null;
            }
            // MainMenu opened directly (Editor): there was no Bootstrap scene to create the session
            NetSession session = NetSession.EnsureExists();
            if (session != null) { session.ErrorRaised += ShowError; }
        }

        private void OnDestroy()
        {
            if (NetSession.Instance != null) { NetSession.Instance.ErrorRaised -= ShowError; }
        }

        private void Say(string key)
        {
            if (_message != null) { _message.SetKey(key); }
        }

        /// <summary>The session, created when it does not exist yet; a readable message and a log line when that is impossible.</summary>
        private NetSession Session()
        {
            NetSession session = NetSession.EnsureExists();
            if (session == null)
            {
                Debug.LogError("[UI] there is no network session and it could not be created");
                ShowError("net.error.no_session");
            }
            return session;
        }

        public void Open()
        {
            HumanInput.ResetForMenu();
            if (_panel != null) { _panel.SetActive(true); }
            if (_mainButtons != null) { _mainButtons.SetActive(false); }
            Say(null);
            Opened?.Invoke();
        }

        public void Back()
        {
            if (_panel != null) { _panel.SetActive(false); }
            if (_mainButtons != null) { _mainButtons.SetActive(true); }
            Say(null);
            Closed?.Invoke();
        }

        public void HostLocal()
        {
            NetSession session = Session();
            if (session == null) { return; }
            Say("net.connecting");
            session.StartHost(ConnectionMode.Local);
        }

        public void PlaySolo()
        {
            NetSession session = Session();
            if (session == null) { return; }
            Say("net.connecting");
            session.StartHost(ConnectionMode.Local, true);   // no Steam: a local host with one player
        }

        public void HostSteam()
        {
            NetSession session = Session();
            if (session == null) { return; }
            Say("net.connecting");
            session.StartHost(ConnectionMode.Steam);
        }

        public void Join()
        {
            NetSession session = Session();
            if (session == null) { return; }
            Say("net.connecting");
            session.StartClient(ConnectionMode.Local, _address == null || string.IsNullOrWhiteSpace(_address.text) ? "127.0.0.1" : _address.text.Trim());
        }

        private void ShowError(string key)
        {
            bool was = IsOpen;
            if (_panel != null) { _panel.SetActive(true); }
            if (_mainButtons != null) { _mainButtons.SetActive(false); }
            Say(key);
            if (!was) { Opened?.Invoke(); }
            ThemedUi.Play(UiTheme.Instance.ErrorSound);
        }
    }
}
