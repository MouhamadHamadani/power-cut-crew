using PowerCutCrew.Localization;
using TMPro;
using UnityEngine;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// A heading in the logo's style (Prompt 12): the hard extruded shadow straight below the letters (TMP underlay, no blur) and, in English, chunky wobbly letters
    /// (each rotated between -6 and +6 degrees and nudged up or down, the same way every time). Arabic headings get the shadow and the colour but no per-letter
    /// wobble: turning single Arabic letters breaks their joining.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class ThemedHeader : MonoBehaviour
    {
        [Tooltip("Lamp-yellow letters on an orange shadow (titles); otherwise cream on a cable-black shadow.")]
        public bool Lamp = true;
        [Tooltip("Degrees of wobble (each letter turns up to this much either way).")]
        public float Wobble = 5f;
        [Tooltip("How far letters are nudged up or down (in em).")]
        public float Bounce = 0.04f;

        private TMP_Text _text;
        private Material _material;
        private string _done;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        }

        private void OnDestroy()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            if (_material != null) { Destroy(_material); }
        }

        private void OnEnable() => Restyle();

        private void OnTextChanged(Object changed)
        {
            if (changed == _text) { _done = null; }
        }

        /// <summary>The underlay (the extruded shadow) on a material of this heading's own; the font may have changed with the language.</summary>
        private void Restyle()
        {
            UiTheme t = UiTheme.Instance;
            _text.color = Lamp ? t.Lamp : t.Cream;
            if (_material == null || _material.mainTexture != _text.font.material.mainTexture)
            {
                if (_material != null) { Destroy(_material); }
                _material = new Material(_text.font.material) { name = _text.font.material.name + " (header)" };
                _material.EnableKeyword("UNDERLAY_ON");
                _material.SetColor("_UnderlayColor", Lamp ? t.Extrude : t.Cable);
                _material.SetFloat("_UnderlayOffsetX", 0f);
                _material.SetFloat("_UnderlayOffsetY", -0.85f);
                _material.SetFloat("_UnderlayDilate", 0.15f);
                _material.SetFloat("_UnderlaySoftness", 0f);
                _text.fontSharedMaterial = _material;
            }
        }

        private static bool HasArabic(string s)
        {
            foreach (char c in s) { if (c >= '؀' && c <= 'ۿ' || c >= 'ﭐ') { return true; } }
            return false;
        }

        private void LateUpdate()
        {
            if (_text.font != null && (_material == null || _material.mainTexture != _text.font.material.mainTexture)) { Restyle(); }
            string shown = _text.text;
            if (shown == _done || string.IsNullOrEmpty(shown)) { return; }
            _done = shown;
            _text.ForceMeshUpdate();
            if (HasArabic(shown) || RtlBinding.IsArabic) { return; }   // Arabic: shadow and colour only
            TMP_TextInfo info = _text.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) { continue; }
                // the same wobble for the same letter position every time (no random flicker between frames)
                float a = Mathf.Sin(i * 2.399f + 0.7f) * Wobble;
                float dy = Mathf.Sin(i * 1.618f + 2.1f) * Bounce * c.pointSize;
                Vector3[] v = info.meshInfo[c.materialReferenceIndex].vertices;
                int vi = c.vertexIndex;
                Vector3 centre = (v[vi] + v[vi + 2]) * 0.5f;
                Quaternion r = Quaternion.Euler(0f, 0f, a);
                for (int k = 0; k < 4; k++) { v[vi + k] = centre + r * (v[vi + k] - centre) + new Vector3(0f, dy, 0f); }
            }
            _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
    }
}
