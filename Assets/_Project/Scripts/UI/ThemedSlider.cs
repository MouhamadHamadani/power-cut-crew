using System;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// A slider in the logo's style: the track is a cable, the filled part glows lamp yellow, the handle is a plug. Keyboard / gamepad left and right move it a step
    /// (Unity's Slider does that when it has the focus). Whole steps only; the value is shown in <see cref="_value"/> with Arabic digits in Arabic.
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class ThemedSlider : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Image _track;
        [SerializeField] private Image _fill;
        [SerializeField] private Image _handle;
        [SerializeField] private Image _rim;
        [SerializeField] private TMPro.TextMeshProUGUI _value;

        private Slider _slider;
        private bool _focus;

        public Slider Slider => _slider != null ? _slider : (_slider = GetComponent<Slider>());

        private void Awake()
        {
            _slider = GetComponent<Slider>();
            _slider.wholeNumbers = true;
            _slider.transition = Selectable.Transition.None;
            _slider.onValueChanged.AddListener(v => { ShowValue(); ThemedUi.Play(UiTheme.Instance.HoverSound); });
            UiTheme t = UiTheme.Instance;
            if (_track != null) { _track.color = t.Cable; }
            if (_fill != null) { _fill.color = t.Lamp; }
            if (_handle != null) { _handle.color = t.Cream; }
            if (_value != null) { _value.color = t.Cream; }
        }

        private void OnEnable() => ShowValue();

        public void ShowValue()
        {
            // the cable fills in the reading direction
            Slider.direction = RtlBinding.IsArabic ? Slider.Direction.RightToLeft : Slider.Direction.LeftToRight;
            if (_value == null) { return; }
            string n = Mathf.RoundToInt(Slider.value).ToString(System.Globalization.CultureInfo.InvariantCulture);
            _value.text = RtlBinding.IsArabic ? ArabicDigits.Convert(n) : n;
        }

        public void OnSelect(BaseEventData e) => _focus = true;
        public void OnDeselect(BaseEventData e) => _focus = false;

        private void Update()
        {
            if (_rim == null) { return; }
            UiTheme t = UiTheme.Instance;
            Color c = t.Lamp;
            c.a = Mathf.MoveTowards(_rim.color.a, _focus ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            _rim.color = c;
        }
    }
}
