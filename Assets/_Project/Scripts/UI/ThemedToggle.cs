using System;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// An on / off switch in the logo's style: a rounded track (lamp yellow when on, grey when off) with a cream knob that slides across (mirrored in Arabic).
    /// Clicking, Enter or the gamepad's South button flips it; <see cref="Changed"/> reports the new value.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ThemedToggle : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Image _track;
        [SerializeField] private Image _knob;
        [SerializeField] private LocalizedRtlText _word;
        [SerializeField] private Image _rim;

        private bool _value, _focus;

        public void OnSelect(BaseEventData e) => _focus = true;
        public void OnDeselect(BaseEventData e) => _focus = false;
        private float _pos;

        public event Action<bool> Changed;

        public bool Value
        {
            get => _value;
            set { _value = value; ShowWord(); }
        }

        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(() => { Value = !_value; Changed?.Invoke(_value); });
            GetComponent<Button>().transition = Selectable.Transition.None;
        }

        private void ShowWord()
        {
            if (_word != null) { _word.SetKey(_value ? "set.on" : "set.off"); }
        }

        private void Update()
        {
            UiTheme t = UiTheme.Instance;
            _pos = Mathf.MoveTowards(_pos, _value ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            if (_track != null) { _track.color = Color.Lerp(t.GreyMid, t.Lamp, _pos); }
            if (_knob != null)
            {
                RectTransform track = _track.rectTransform, knob = _knob.rectTransform;
                float travel = (track.rect.width - knob.rect.width) * 0.5f - 4f;
                float side = RtlBinding.IsArabic ? -1f : 1f;
                knob.anchoredPosition = new Vector2(side * Mathf.Lerp(-travel, travel, _pos), 0f);
                _knob.color = t.Cream;
            }
            if (_rim != null)
            {
                Color c = t.Lamp;
                c.a = Mathf.MoveTowards(_rim.color.a, _focus ? 1f : 0f, Time.unscaledDeltaTime * 8f);
                _rim.color = c;
            }
        }
    }
}
