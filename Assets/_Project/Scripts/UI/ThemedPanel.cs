using System;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// A panel in the logo's style: a cable-black border, a night-blue fill (see-through when it sits over the live street) and a soft shade at the top. Children
    /// (built by Editor/MenuSetup): Border, Fill, Shade. The colours come from <see cref="UiTheme"/>.
    /// </summary>
    public class ThemedPanel : MonoBehaviour
    {
        [Tooltip("Over the live street: the fill is the theme's see-through scrim instead of solid night blue.")]
        public bool OverScene = true;
        [SerializeField] private Image _border;
        [SerializeField] private Image _fill;
        [SerializeField] private Image _shade;

        private void Awake() => Apply();

        public void Apply()
        {
            UiTheme t = UiTheme.Instance;
            if (_border != null) { _border.color = t.Cable; }
            if (_fill != null) { _fill.color = OverScene ? t.Scrim : t.Night; }
            if (_shade != null) { _shade.color = new Color(t.GreyMid.r, t.GreyMid.g, t.GreyMid.b, 0.35f); }
        }
    }
}
