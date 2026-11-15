using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.Audio
{
    /// <summary>Hover, click and back sounds of a UI button (added to every button by <see cref="AudioDirector"/>). A button whose name says Back, Close or Resume makes the back sound.</summary>
    public class UiButtonSounds : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISubmitHandler, ISelectHandler
    {
        private Button _button;
        private bool _back;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _back = IsBackName(name);
        }

        public static bool IsBackName(string objectName)
        {
            string n = objectName.ToLowerInvariant();
            return n.Contains("back") || n.Contains("close") || n.Contains("resume") || n.Contains("leave");
        }

        private bool Usable => _button == null || _button.IsInteractable();

        private static void Play(SoundId id)
        {
            if (AudioManager.Instance != null) { AudioManager.Instance.Play(id); }
        }

        public void OnPointerEnter(PointerEventData eventData) { if (Usable) { Play(SoundId.UiHover); } }
        public void OnSelect(BaseEventData eventData) { if (Usable && !(eventData is PointerEventData)) { Play(SoundId.UiHover); } }
        public void OnPointerClick(PointerEventData eventData) { if (Usable) { Play(_back ? SoundId.UiBack : SoundId.UiClick); } }
        public void OnSubmit(BaseEventData eventData) { if (Usable) { Play(_back ? SoundId.UiBack : SoundId.UiClick); } }
    }
}
