using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// A menu button in the logo's style (Prompt 12): a rounded face on a hard shadow straight below it. Hover lifts the face and lights a lamp-yellow rim, a press
    /// pushes it down onto its shadow, keyboard / gamepad focus shows the bulb beside it (on the right in Arabic), a disabled button is dimmed. Colours come from
    /// <see cref="UiTheme"/>; hover and click sounds go out through <see cref="ThemedUi"/>. Children (built by Editor/MenuSetup): Shadow, Face (Label, Icon), Rim, Bulb.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ThemedButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public ButtonKind Kind;
        [Tooltip("A Back / Close button: plays the back sound instead of the click.")]
        public bool IsBack;
        [SerializeField] private Image _shadow;
        [SerializeField] private Image _face;
        [SerializeField] private Graphic _label;
        [SerializeField] private Image _rim;
        [SerializeField] private Image _bulb;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _icon;

        private bool _iconRight;

        private Button _button;
        private bool _hover, _down, _focus;
        private float _lift, _rimAlpha;
        private Vector2 _faceMin, _faceMax;

        public Button Button => _button != null ? _button : (_button = GetComponent<Button>());
        public bool Focused => _focus;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _button.transition = Selectable.Transition.None;
            if (_face != null) { _faceMin = _face.rectTransform.offsetMin; _faceMax = _face.rectTransform.offsetMax; }
            _button.onClick.AddListener(() => ThemedUi.Play(IsBack ? UiTheme.Instance.BackSound : UiTheme.Instance.ClickSound));
            ApplyColours();
        }

        private void OnEnable()
        {
            _hover = _down = false;
            _focus = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        }

        /// <summary>Colours from the theme (also after the kind changes).</summary>
        public void ApplyColours()
        {
            UiTheme t = UiTheme.Instance;
            if (_shadow != null) { _shadow.color = t.Under(Kind); _shadow.rectTransform.anchoredPosition = new Vector2(0f, -t.ExtrudeOffset); }
            if (_face != null) { _face.color = t.Face(Kind); }
            if (_label != null) { _label.color = t.Label(Kind); }
            if (_rim != null) { _rim.color = new Color(t.Lamp.r, t.Lamp.g, t.Lamp.b, 0f); }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _hover = true;
            if (Button.interactable) { ThemedUi.Play(UiTheme.Instance.HoverSound); }
        }

        public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; }
        public void OnPointerDown(PointerEventData e) { _down = true; }
        public void OnPointerUp(PointerEventData e) { _down = false; }

        public void OnSelect(BaseEventData e)
        {
            _focus = true;
            if (!(e is PointerEventData)) { ThemedUi.Play(UiTheme.Instance.HoverSound); }   // a keyboard / gamepad move
        }

        public void OnDeselect(BaseEventData e) { _focus = false; }

        private void Update()
        {
            UiTheme t = UiTheme.Instance;
            bool on = Button.interactable;
            float liftTarget = !on ? 0f : (_down ? -t.PressDepth : (_hover || _focus ? t.HoverLift : 0f));
            float k = t.StateSeconds <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / t.StateSeconds);
            _lift = Mathf.Lerp(_lift, liftTarget, k);
            _rimAlpha = Mathf.Lerp(_rimAlpha, on && (_hover || _focus) ? 1f : 0f, k);
            if (_face != null)
            {
                Vector2 d = new Vector2(0f, _lift);
                _face.rectTransform.offsetMin = _faceMin + d;
                _face.rectTransform.offsetMax = _faceMax + d;
            }
            if (_rim != null)
            {
                Color c = _rim.color;
                c.a = _rimAlpha;
                _rim.color = c;
                _rim.rectTransform.anchoredPosition = new Vector2(0f, _lift);
            }
            if (_bulb != null)
            {
                bool show = _focus && on;
                if (_bulb.gameObject.activeSelf != show) { _bulb.gameObject.SetActive(show); }
                if (show)
                {
                    // beside the button on the reading side's start: left in English, right in Arabic
                    RectTransform br = _bulb.rectTransform;
                    float x = RtlBinding.IsArabic ? 1f : 0f;
                    br.anchorMin = br.anchorMax = new Vector2(x, 0.5f);
                    br.pivot = new Vector2(1f - x, 0.5f);
                    br.anchoredPosition = new Vector2(RtlBinding.IsArabic ? 14f : -14f, _lift);
                    br.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f));
                }
            }
            if (_group != null) { _group.alpha = on ? 1f : t.DisabledAlpha; }
            if (_icon != null && _iconRight != RtlBinding.IsArabic) { PlaceIcon(RtlBinding.IsArabic); }
        }

        /// <summary>The icon sits at the start of the reading direction: left in English, right in Arabic (the label makes room on that side).</summary>
        private void PlaceIcon(bool right)
        {
            _iconRight = right;
            RectTransform ir = _icon.rectTransform;
            float x = right ? 1f : 0f;
            ir.anchorMin = ir.anchorMax = new Vector2(x, 0.5f);
            ir.pivot = new Vector2(x, 0.5f);
            ir.anchoredPosition = new Vector2(right ? -18f : 18f, 0f);
            if (_label != null)
            {
                RectTransform lr = _label.rectTransform;
                float room = Mathf.Max(lr.offsetMin.x, -lr.offsetMax.x);
                lr.offsetMin = new Vector2(right ? 8f : room, lr.offsetMin.y);
                lr.offsetMax = new Vector2(right ? -room : -8f, lr.offsetMax.y);
            }
        }
    }
}
