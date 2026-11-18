using System;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// Keeps a screen's layout in the reading direction: in Arabic every listed RectTransform is mirrored left to right (anchors, pivot, position), back again in
    /// English, without reloading anything. Used for the menu column and the logo, which swap sides.
    /// </summary>
    public class RtlLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform[] _mirror = new RectTransform[0];
        private bool _mirrored;

        public bool Mirrored => _mirrored;

        private void OnEnable()
        {
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += OnLocale;
            Apply(RtlBinding.IsArabic);
        }

        private void OnDisable() => UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= OnLocale;

        private void OnLocale(UnityEngine.Localization.Locale locale) => Apply(RtlBinding.IsArabic);

        public void Apply(bool arabic)
        {
            if (arabic == _mirrored) { return; }
            _mirrored = arabic;
            foreach (RectTransform rt in _mirror)
            {
                if (rt == null) { continue; }
                Vector2 min = rt.anchorMin, max = rt.anchorMax;
                rt.anchorMin = new Vector2(1f - max.x, min.y);
                rt.anchorMax = new Vector2(1f - min.x, max.y);
                rt.pivot = new Vector2(1f - rt.pivot.x, rt.pivot.y);
                rt.anchoredPosition = new Vector2(-rt.anchoredPosition.x, rt.anchoredPosition.y);
            }
        }
    }
}
