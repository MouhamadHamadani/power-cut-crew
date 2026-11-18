using PowerCutCrew.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// The logo on the menu, alive (Prompt 12): the swag cable sags and sways, the bulb pulses, the letters settle in with a small bounce the first time, and now and then
    /// a power cut flickers the whole lockup for 0.2 s while a red spark pops at the snapped cable with a sizzle. Four stacked images from tools/brand/make_logo.py
    /// (swag, bulb, text, spark), each with its pivot where it moves from. "Reduce motion" holds it still.
    /// </summary>
    public class AnimatedLogo : MonoBehaviour
    {
        [SerializeField] private RectTransform _swag;
        [SerializeField] private RectTransform _bulb;
        [SerializeField] private RectTransform _text;
        [SerializeField] private RectTransform _spark;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _bulbImage;
        [Tooltip("Seconds between power-cut flickers (random within).")]
        [SerializeField] private Vector2 _flickerEvery = new Vector2(7f, 16f);

        private float _shownAt, _nextFlicker, _flickerAt = -10f;

        public bool Still => GameSettings.ReduceMotion;

        private void OnEnable()
        {
            _shownAt = Time.unscaledTime;
            _nextFlicker = Time.unscaledTime + Random.Range(Mathf.Max(8f, _flickerEvery.x), _flickerEvery.y + 4f);   // never in the first seconds: the title must read first
        }

        /// <summary>Flicker now (tests, the menu's own "power cut" moments).</summary>
        public void Flicker()
        {
            _flickerAt = Time.unscaledTime;
            ThemedUi.Play(UiTheme.Instance.SizzleSound);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (Still)
            {
                if (_swag != null) { _swag.localRotation = Quaternion.identity; }
                if (_bulb != null) { _bulb.localScale = Vector3.one; }
                if (_text != null) { _text.localScale = Vector3.one; }
                if (_spark != null) { _spark.localScale = Vector3.one; }
                if (_group != null) { _group.alpha = 1f; }
                return;
            }
            if (_swag != null)
            {
                // a cable in a light wind: two slow swings on top of each other
                float sway = Mathf.Sin(now * 0.7f) * 0.5f + Mathf.Sin(now * 1.9f + 1f) * 0.18f;
                _swag.localRotation = Quaternion.Euler(0f, 0f, sway);
                _swag.anchoredPosition = new Vector2(0f, Mathf.Sin(now * 0.9f) * 2.5f);
            }
            if (_bulb != null)
            {
                float pulse = 1f + 0.035f * Mathf.Sin(now * 2.4f) + 0.015f * Mathf.Sin(now * 7.3f);
                _bulb.localScale = new Vector3(pulse, pulse, 1f);
                _bulb.localRotation = _swag != null ? _swag.localRotation : Quaternion.identity;
            }
            if (_text != null)
            {
                // the first show: the letters drop in a little big and settle with a small bounce
                float k = Mathf.Clamp01((now - _shownAt) / 0.6f);
                float s = 1f + 0.08f * Mathf.Exp(-6f * k) * Mathf.Cos(k * 14f) * (1f - k);
                _text.localScale = new Vector3(s, s, 1f);
            }
            if (now >= _nextFlicker)
            {
                _nextFlicker = now + Random.Range(_flickerEvery.x, _flickerEvery.y);
                Flicker();
            }
            float f = now - _flickerAt;
            bool cut = f >= 0f && f < 0.2f;
            if (_group != null) { _group.alpha = cut ? (f < 0.06f || f > 0.13f ? 0.35f : 0.75f) : 1f; }
            if (_bulbImage != null) { _bulbImage.enabled = !cut || f > 0.15f; }
            if (_spark != null)
            {
                float pop = f >= 0f && f < 0.35f ? 1f + 0.6f * Mathf.Sin(f / 0.35f * Mathf.PI) : 1f;
                _spark.localScale = new Vector3(pop, pop, 1f);
            }
        }
    }
}
