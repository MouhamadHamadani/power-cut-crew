using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>The credits page of the main menu (a canvas of its own): every third-party asset from the ledger, and thanks to the free sources.</summary>
    public class CreditsPanel : MonoBehaviour
    {
        [SerializeField] private Button _back;

        private void Awake()
        {
            if (_back != null) { _back.onClick.AddListener(() => gameObject.SetActive(false)); }
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { gameObject.SetActive(false); }
        }
    }
}
