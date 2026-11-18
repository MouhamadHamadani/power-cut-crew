using System;
using PowerCutCrew.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// The credits page of the main menu (a canvas of its own): the localized thanks and every third-party asset from the ledger, scrolling slowly up beside a high
    /// view of the street (Prompt 12). "Reduce motion" holds the text still; the mouse wheel scrolls it by hand. Escape and Back are handled by the main menu.
    /// </summary>
    public class CreditsPanel : MonoBehaviour
    {
        [SerializeField] private Button _back;
        [SerializeField] private ScrollRect _scroll;
        [Tooltip("Scroll speed (share of the list a second).")]
        [SerializeField] private float _speed = 0.025f;

        private float _waitUntil;

        public event Action Closed;

        public GameObject First => _back != null ? _back.gameObject : null;

        private void Awake()
        {
            if (_back != null) { _back.onClick.AddListener(Close); }
        }

        private void OnEnable()
        {
            if (_scroll != null) { _scroll.verticalNormalizedPosition = 1f; }
            _waitUntil = Time.unscaledTime + 1.5f;
            PowerCutCrew.Net.HumanInput.ResetForMenu();   // the credits are a menu screen: the cursor is free
        }

        public void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void Update()
        {
            if (_scroll == null || GameSettings.ReduceMotion || Time.unscaledTime < _waitUntil) { return; }
            if (_scroll.velocity.sqrMagnitude > 1f) { _waitUntil = Time.unscaledTime + 3f; return; }   // the player scrolls: wait
            float p = _scroll.verticalNormalizedPosition - _speed * Time.unscaledDeltaTime;
            _scroll.verticalNormalizedPosition = p < 0f ? 1f : p;
        }
    }
}
