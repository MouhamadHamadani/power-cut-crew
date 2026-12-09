using PowerCutCrew.Localization;
using PowerCutCrew.UI;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>Builds small HUD pieces in code (a canvas, themed text, images) for the flashlight and the tutorial: colours, fonts and sprites come from <see cref="UiTheme"/> only.</summary>
    public static class HudKit
    {
        public static Canvas MakeCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Object.DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform MakeRect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, Vector2 size)
        {
            RectTransform rt = MakeRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Localized, RTL-correct text in the theme's body font (English and Arabic).</summary>
        public static LocalizedRtlText MakeText(Transform parent, string name, string key, float size, Color color, TextAlignmentOptions alignment, Vector2 box)
        {
            RectTransform rt = MakeRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, box);
            var label = rt.gameObject.AddComponent<RTLTextMeshPro>();
            label.Farsi = LocalizedRtlText.Farsi;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            UiTheme theme = UiTheme.Instance;
            label.font = theme.BodyEnglish;
            var localized = rt.gameObject.AddComponent<LocalizedRtlText>();
            localized.EnglishFont = theme.BodyEnglish;
            localized.ArabicFont = theme.BodyArabic;
            localized.SetKey(key);
            return localized;
        }

        public static void SetAlpha(Graphic g, float a) { Color c = g.color; c.a = a; g.color = c; }
    }
}
