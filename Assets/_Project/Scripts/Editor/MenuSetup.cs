using System;
using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Characters;
using PowerCutCrew.Localization;
using PowerCutCrew.Menu;
using PowerCutCrew.UI;
using RTLTMPro;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 12: the game's look from the logo and the live main menu. Makes the procedural UI sprites (Art/UI), imports the logo PNGs (Art/Brand, written by
    /// tools/brand/make_logo.py), writes the UiTheme, and rebuilds every menu screen with the themed kit: the main menu (title, play panel), settings, credits and the
    /// pause menu. Builds MenuBackdrop, a short cut of Street_01 with no network (the motor, cans, the crew in a row, the camera shots). Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.MenuSetup.Run
    /// </summary>
    public static partial class MenuSetup
    {
        private const string Root = "Assets/_Project";
        private const string UiDir = Root + "/Art/UI";
        private const string BrandDir = Root + "/Art/Brand";
        public const string ThemePath = Root + "/Config/Resources/UiTheme.asset";
        public const string MenuScene = Root + "/Scenes/MainMenu.unity";
        public const string BackdropScene = Root + "/Scenes/MenuBackdrop.unity";
        public const string SettingsPrefab = Root + "/Prefabs/UI/SettingsPanel.prefab";
        public const string CreditsPrefab = Root + "/Prefabs/UI/CreditsPanel.prefab";
        public const string PausePrefab = Root + "/Prefabs/UI/Resources/PauseMenu.prefab";

        private static UiTheme _theme;
        private static TMP_FontAsset _headEn, _headAr, _bodyEn, _bodyAr;

        [MenuItem("Power Cut Crew/Setup/Build Menus (theme, main menu, backdrop)")]
        public static void Run()
        {
            Strings();
            HowToStrings();
            Sprites();
            Theme();
            GameObject settings = SavePrefab(BuildSettings(), SettingsPrefab);
            GameObject credits = SavePrefab(BuildCredits(), CreditsPrefab);
            GameObject howTo = SavePrefab(BuildHowToPlay(), HowToPrefab);
            SavePrefab(BuildPause(settings.GetComponent<SettingsPanel>(), howTo.GetComponent<HowToPlayPanel>()), PausePrefab);
            BuildBackdrop();
            BuildMainMenu(settings.GetComponent<SettingsPanel>(), credits.GetComponent<CreditsPanel>());
            BuildSettingsList();
            Branding();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] menus: theme, main menu, settings, credits, pause and the MenuBackdrop street are built");
        }

        // ---------- strings ----------

        public static readonly string[] Keys = { "set.reduce_motion", "set.section.sound", "set.section.controls", "set.section.screen", "menu.tagline", "menu.solo_hint" };

        private static void Strings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "set.reduce_motion", "Reduce motion", "تقليل الحركة");
            Add(ui, "set.section.sound", "Sound", "الصوت");
            Add(ui, "set.section.controls", "Controls", "التحكم");
            Add(ui, "set.section.screen", "Screen", "الشاشة");
            Add(ui, "menu.tagline", "Keep the street lit.", "خلّي الشارع مضوّي.");
            Add(ui, "menu.solo_hint", "Learn the motor on your own", "تعلّم الموتور وحدك");
        }

        private static void Add(StringTableCollection coll, string key, string en, string ar)
        {
            UnityEngine.Localization.Tables.SharedTableData shared = coll.SharedData;
            if (!shared.Contains(key)) { shared.AddKey(key); }
            ((UnityEngine.Localization.Tables.StringTable)coll.GetTable("en")).AddEntry(key, en);
            ((UnityEngine.Localization.Tables.StringTable)coll.GetTable("ar")).AddEntry(key, ar);
            EditorUtility.SetDirty(shared);
            EditorUtility.SetDirty(coll.GetTable("en"));
            EditorUtility.SetDirty(coll.GetTable("ar"));
        }

        // ---------- procedural sprites ----------

        private delegate float Shape(float x, float y);   // coverage 0..1 of a point (pixel space)

        private static float RoundRect(float x, float y, float w, float h, float r)
        {
            float qx = Mathf.Abs(x - w / 2f) - (w / 2f - r), qy = Mathf.Abs(y - h / 2f) - (h / 2f - r);
            float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
            return Mathf.Clamp01(0.5f - d);
        }

        private static float Capsule(float x, float y, Vector2 a, Vector2 b, float r)
        {
            Vector2 p = new Vector2(x, y), ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return Mathf.Clamp01(r + 0.5f - Vector2.Distance(p, a + ab * t));
        }

        private static float Disc(float x, float y, float cx, float cy, float r) => Mathf.Clamp01(r + 0.5f - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));

        /// <summary>A PNG (y up, like Unity textures) from coloured layers drawn in order.</summary>
        private static Sprite Paint(string name, int w, int h, Vector4 border, params (Color color, Shape shape)[] layers)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = Color.clear;
                    foreach ((Color color, Shape shape) in layers)
                    {
                        // 4 x 4 samples for smooth edges
                        float cov = 0f;
                        for (int sy = 0; sy < 4; sy++) { for (int sx = 0; sx < 4; sx++) { cov += shape(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f); } }
                        cov /= 16f;
                        float a = color.a * cov;
                        float outA = a + c.a * (1f - a);
                        if (outA > 0f) { c = new Color((color.r * a + c.r * c.a * (1f - a)) / outA, (color.g * a + c.g * c.a * (1f - a)) / outA, (color.b * a + c.b * c.a * (1f - a)) / outA, outA); }
                    }
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(UiDir);
            string path = $"{UiDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite _round, _ring, _shade, _track, _plug, _bulb, _divider, _knob, _sparkEnd;

        private static void Sprites()
        {
            Color white = Color.white;
            _round = Paint("round", 64, 64, new Vector4(22, 22, 22, 22), (white, (x, y) => RoundRect(x, y, 64, 64, 18)));
            _ring = Paint("round_border", 64, 64, new Vector4(22, 22, 22, 22),
                (white, (x, y) => Mathf.Clamp01(RoundRect(x, y, 64, 64, 18) - RoundRect(x - 4f, y - 4f, 56, 56, 14))));
            _shade = Paint("shade", 4, 64, Vector4.zero, (white, (x, y) => y / 64f));
            // a cable: a dark round bar with a soft highlight along its top
            _track = Paint("track", 128, 24, new Vector4(12, 0, 12, 0),
                (white, (x, y) => RoundRect(x, y, 128, 24, 12)),
                (new Color(1f, 1f, 1f, 0.25f), (x, y) => Capsule(x, y, new Vector2(10, 16), new Vector2(118, 16), 2f)));
            // a plug: a body with two prongs pointing up the slider (white, tinted cream; the prongs stay grey)
            _plug = Paint("plug", 64, 80, Vector4.zero,
                (new Color(0.79f, 0.81f, 0.87f), (x, y) => Mathf.Max(RoundRect(x - 18f, y - 56f, 8, 22, 3), RoundRect(x - 38f, y - 56f, 8, 22, 3))),
                (white, (x, y) => RoundRect(x - 8f, y - 6f, 48, 52, 12)),
                (new Color(0.02f, 0.03f, 0.06f, 0.6f), (x, y) => Capsule(x, y, new Vector2(22, 26), new Vector2(42, 26), 3f)));
            // the bulb (focus marker): glow, socket, glass, filament
            _bulb = Paint("bulb", 64, 64, Vector4.zero,
                (new Color(1f, 0.79f, 0.24f, 0.45f), (x, y) => Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(32, 26)) / 30f)),
                (new Color32(0x3A, 0x43, 0x66, 0xFF), (x, y) => RoundRect(x - 24f, y - 44f, 16, 12, 3)),
                (new Color32(0xFF, 0xC9, 0x3C, 0xFF), (x, y) => Disc(x, y, 32, 26, 15)),
                (new Color32(0xB3, 0x70, 0x0E, 0xFF), (x, y) => Mathf.Max(Capsule(x, y, new Vector2(25, 26), new Vector2(29, 32), 1.4f), Capsule(x, y, new Vector2(29, 32), new Vector2(32, 24), 1.4f),
                    Capsule(x, y, new Vector2(32, 24), new Vector2(35, 32), 1.4f), Capsule(x, y, new Vector2(35, 32), new Vector2(39, 26), 1.4f))));
            // a sagging cable for dividers
            _divider = Paint("divider", 512, 32, new Vector4(16, 0, 16, 0), (white, (x, y) =>
            {
                float cy = 22f - 12f * Mathf.Sin(Mathf.PI * x / 512f);
                return Mathf.Clamp01(3.5f + 0.5f - Mathf.Abs(y - cy));
            }));
            _knob = Paint("knob", 64, 64, Vector4.zero, (white, (x, y) => Disc(x, y, 32, 32, 29)));
            // a snapped cable end with red sparks (Quit / danger)
            _sparkEnd = Paint("spark_end", 96, 64, Vector4.zero,
                (new Color32(0x05, 0x07, 0x0F, 0xFF), (x, y) => Capsule(x, y, new Vector2(4, 30), new Vector2(46, 34), 6f)),
                (new Color32(0xC2, 0x66, 0x1A, 0xFF), (x, y) => Mathf.Max(Capsule(x, y, new Vector2(46, 34), new Vector2(56, 42), 1.6f), Capsule(x, y, new Vector2(46, 34), new Vector2(58, 32), 1.6f), Capsule(x, y, new Vector2(46, 34), new Vector2(55, 25), 1.6f))),
                (new Color32(0xFF, 0x4D, 0x3D, 0xFF), (x, y) => Mathf.Max(Capsule(x, y, new Vector2(66, 56), new Vector2(72, 42), 2.6f), Capsule(x, y, new Vector2(72, 42), new Vector2(66, 40), 2.6f),
                    Capsule(x, y, new Vector2(66, 40), new Vector2(76, 22), 2.6f), Capsule(x, y, new Vector2(80, 50), new Vector2(88, 54), 2f), Capsule(x, y, new Vector2(82, 34), new Vector2(92, 32), 2f))));
        }

        private static Sprite Brand(string file)
        {
            string path = $"{BrandDir}/{file}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError($"[Setup] {path} is missing: run tools/brand/make_logo.py"); return null; }
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.maxTextureSize < 2048)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void Theme()
        {
            _theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (_theme == null)
            {
                _theme = ScriptableObject.CreateInstance<UiTheme>();
                AssetDatabase.CreateAsset(_theme, ThemePath);
            }
            string fonts = $"{Root}/Art/Fonts";
            _theme.HeaderEnglish = _headEn = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{fonts}/BowlbyOne SDF.asset");
            _theme.HeaderArabic = _headAr = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{fonts}/Lalezar SDF.asset");
            _theme.BodyEnglish = _bodyEn = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{fonts}/NotoSans SDF.asset");
            _theme.BodyArabic = _bodyAr = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{fonts}/NotoSansArabic SDF.asset");
            _theme.Round = _round;
            _theme.RoundBorder = _ring;
            _theme.Shade = _shade;
            _theme.Track = _track;
            _theme.Plug = _plug;
            _theme.Bulb = _bulb;
            _theme.Divider = _divider;
            _theme.Knob = _knob;
            _theme.SparkEnd = _sparkEnd;
            _theme.LogoMain = Brand("logo_main");
            _theme.LogoSwag = Brand("logo_layer_swag");
            _theme.LogoBulb = Brand("logo_layer_bulb");
            _theme.LogoText = Brand("logo_layer_text");
            _theme.LogoSpark = Brand("logo_layer_spark");
            _theme.LogoIcon = Brand("logo_icon");
            EditorUtility.SetDirty(_theme);
            ContentSetup.LoadFonts();
        }

        // ---------- the kit ----------

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Fill(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static Image Img(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            RectTransform rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static RTLTextMeshPro Txt(string name, Transform parent, string key, bool header, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            RTLTextMeshPro t = ContentSetup.MakeText(name, parent, key, header ? _headEn : _bodyEn, header ? _headAr : _bodyAr, size, color);
            t.alignment = align;
            return t;
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { throw new ArgumentException($"{target.GetType().Name} has no field {field}"); }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A themed button: Shadow, Face (Label, Icon), Rim, Bulb; the colours come from the theme at run time.</summary>
        public static Button Btn(string name, Transform parent, string key, Vector2 size, ButtonKind kind, Sprite icon = null, bool isBack = false, float textSize = 40f)
        {
            RectTransform rt = Rect(name, parent);
            rt.sizeDelta = size;
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;
            Image shadow = Img("Shadow", rt, _round, _theme.Under(kind));
            Fill(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -_theme.ExtrudeOffset);
            Image face = Img("Face", rt, _round, _theme.Face(kind), true);
            Fill(face.rectTransform);
            RTLTextMeshPro label = Txt("Label", face.transform, key, true, textSize, _theme.Label(kind));
            Fill((RectTransform)label.transform, 8f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 28f;
            label.fontSizeMax = textSize;
            if (icon != null)
            {
                Image ic = Img("Icon", face.transform, icon, Color.white);
                ic.preserveAspect = true;
                Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(size.y * 0.8f, size.y * 0.62f));
                ((RectTransform)label.transform).offsetMin = new Vector2(size.y * 0.75f, 8f);
            }
            Image iconImage = icon != null ? face.transform.Find("Icon").GetComponent<Image>() : null;
            Image rim = Img("Rim", rt, _ring, new Color(_theme.Lamp.r, _theme.Lamp.g, _theme.Lamp.b, 0f));
            Fill(rim.rectTransform, -5f);
            Image bulb = Img("Bulb", rt, _bulb, Color.white);
            Place(bulb.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(56f, 56f));
            bulb.gameObject.SetActive(false);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            var themed = rt.gameObject.AddComponent<ThemedButton>();
            themed.Kind = kind;
            themed.IsBack = isBack;
            Set(themed, "_shadow", shadow);
            Set(themed, "_face", face);
            Set(themed, "_label", label);
            Set(themed, "_rim", rim);
            Set(themed, "_bulb", bulb);
            Set(themed, "_group", group);
            if (iconImage != null) { Set(themed, "_icon", iconImage); }
            return button;
        }

        /// <summary>A themed panel: Border (cable black), Fill (scrim or night blue), Shade (a soft top band).</summary>
        public static RectTransform Panel(string name, Transform parent, bool overScene = true)
        {
            RectTransform rt = Rect(name, parent);
            Image border = Img("Border", rt, _round, _theme.Cable, true);
            Fill(border.rectTransform);
            Image fill = Img("Fill", rt, _round, overScene ? _theme.Scrim : _theme.Night);
            Fill(fill.rectTransform, 5f);
            Image shade = Img("Shade", rt, _shade, new Color(_theme.GreyMid.r, _theme.GreyMid.g, _theme.GreyMid.b, 0.35f));
            shade.rectTransform.anchorMin = new Vector2(0f, 0.72f);
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = new Vector2(10f, 0f);
            shade.rectTransform.offsetMax = new Vector2(-10f, -10f);
            var panel = rt.gameObject.AddComponent<ThemedPanel>();
            panel.OverScene = overScene;
            Set(panel, "_border", border);
            Set(panel, "_fill", fill);
            Set(panel, "_shade", shade);
            return rt;
        }

        public static RTLTextMeshPro Header(string name, Transform parent, string key, float size, bool lamp = true)
        {
            RTLTextMeshPro t = Txt(name, parent, key, true, size, lamp ? _theme.Lamp : _theme.Cream);
            var h = t.gameObject.AddComponent<ThemedHeader>();
            h.Lamp = lamp;
            return t;
        }

        private static Image Divider(Transform parent, float y, float width)
        {
            Image d = Img("Divider", parent, _divider, _theme.Cable);
            Place(d.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(width, 28f));
            return d;
        }

        private static Canvas MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static GameObject SavePrefab(GameObject go, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------- settings ----------

        private static RectTransform Row(Transform parent, string labelKey, float y)
        {
            RectTransform row = Rect("Row " + labelKey, parent);
            Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(760f, 62f));
            RTLTextMeshPro label = Txt("Label", row, labelKey, false, 32f, _theme.Cream, TextAlignmentOptions.Left);
            Place((RectTransform)label.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(330f, 56f));
            return row;
        }

        private static ThemedSlider MakeSlider(RectTransform row)
        {
            RectTransform rt = Rect("Slider", row);
            Place(rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(340f, 44f));
            Image track = Img("Track", rt, _track, _theme.Cable);
            Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, 20f);
            RectTransform fillArea = Rect("Fill Area", rt);
            Fill(fillArea);
            fillArea.offsetMin = new Vector2(10f, 15f);
            fillArea.offsetMax = new Vector2(-10f, -15f);
            Image fill = Img("Fill", fillArea, _round, _theme.Lamp);
            Fill(fill.rectTransform);
            RectTransform handleArea = Rect("Handle Slide Area", rt);
            Fill(handleArea);
            handleArea.offsetMin = new Vector2(16f, 0f);
            handleArea.offsetMax = new Vector2(-16f, 0f);
            Image handle = Img("Handle", handleArea, _plug, _theme.Cream, true);
            handle.preserveAspect = true;
            handle.rectTransform.sizeDelta = new Vector2(36f, 0f);
            handle.rectTransform.anchorMin = new Vector2(0f, 0f);
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            Image rim = Img("Rim", rt, _ring, new Color(_theme.Lamp.r, _theme.Lamp.g, _theme.Lamp.b, 0f));
            Fill(rim.rectTransform, -6f);
            var slider = rt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            var number = new GameObject("Value", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            number.transform.SetParent(row, false);
            number.font = _bodyEn;
            number.fontSize = 34f;
            number.alignment = TextAlignmentOptions.Center;
            number.color = _theme.Cream;
            Place(number.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(60f, 56f));
            var themed = rt.gameObject.AddComponent<ThemedSlider>();
            Set(themed, "_track", track);
            Set(themed, "_fill", fill);
            Set(themed, "_handle", handle);
            Set(themed, "_rim", rim);
            Set(themed, "_value", number);
            return themed;
        }

        private static ThemedToggle MakeToggle(RectTransform row)
        {
            RectTransform rt = Rect("Toggle", row);
            Place(rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(340f, 56f));
            Image hit = Img("Hit", rt, _round, new Color(0f, 0f, 0f, 0f), true);
            Fill(hit.rectTransform);
            Image track = Img("Track", rt, _round, _theme.GreyMid);
            Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(110f, 50f));
            Image knob = Img("Knob", track.transform, _knob, _theme.Cream);
            Place(knob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));
            RTLTextMeshPro word = Txt("Word", rt, "set.off", false, 32f, _theme.Cream, TextAlignmentOptions.Left);
            Place((RectTransform)word.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130f, 0f), new Vector2(200f, 50f));
            Image rim = Img("Rim", rt, _ring, new Color(_theme.Lamp.r, _theme.Lamp.g, _theme.Lamp.b, 0f));
            Fill(rim.rectTransform, -4f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            var toggle = rt.gameObject.AddComponent<ThemedToggle>();
            Set(toggle, "_track", track);
            Set(toggle, "_knob", knob);
            Set(toggle, "_word", word.GetComponent<LocalizedRtlText>());
            Set(toggle, "_rim", rim);
            return toggle;
        }

        private static SettingsPanel.Choice Choice(RectTransform row)
        {
            var c = new SettingsPanel.Choice();
            c.Previous = Btn("Previous", row, "set.minus", new Vector2(64f, 56f), ButtonKind.Quiet, textSize: 34f);
            Place((RectTransform)c.Previous.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-344f, 0f), new Vector2(64f, 56f));
            c.Next = Btn("Next", row, "set.plus", new Vector2(64f, 56f), ButtonKind.Quiet, textSize: 34f);
            Place((RectTransform)c.Next.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(64f, 56f));
            var number = new GameObject("Number", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            number.transform.SetParent(row, false);
            number.font = _bodyEn;
            number.fontSize = 32f;
            number.alignment = TextAlignmentOptions.Center;
            number.color = _theme.Cream;
            Place(number.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-146f, 0f), new Vector2(190f, 56f));
            c.Number = number;
            RTLTextMeshPro word = Txt("Word", row, "set.lang.en", false, 32f, _theme.Cream);
            Place((RectTransform)word.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-146f, 0f), new Vector2(190f, 56f));
            c.Word = word.GetComponent<LocalizedRtlText>();
            return c;
        }

        private static GameObject BuildSettings()
        {
            Canvas canvas = MakeCanvas("SettingsPanel", 100);
            var settings = canvas.gameObject.AddComponent<SettingsPanel>();
            RectTransform panel = Panel("Panel", canvas.transform);
            // on the right in English (the motor is on the left of the shot), mirrored in Arabic
            Place(panel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(840f, 1040f));
            Header("Title", panel, "set.title", 64f).rectTransform.sizeDelta = new Vector2(760f, 90f);
            Place((RectTransform)panel.Find("Title"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(760f, 90f));
            Divider(panel, -122f, 760f);
            float y = -168f;
            const float step = 58f;
            ThemedSlider master = MakeSlider(Row(panel, "set.master", y)); y -= step;
            ThemedSlider music = MakeSlider(Row(panel, "set.music", y)); y -= step;
            ThemedSlider sfx = MakeSlider(Row(panel, "set.sfx", y)); y -= step;
            ThemedSlider sens = MakeSlider(Row(panel, "set.sens", y)); y -= step;
            ThemedToggle invert = MakeToggle(Row(panel, "set.invert", y)); y -= step;
            ThemedToggle reduce = MakeToggle(Row(panel, "set.reduce_motion", y)); y -= step;
            SettingsPanel.Choice language = Choice(Row(panel, "set.language", y)); y -= step;
            ThemedToggle full = MakeToggle(Row(panel, "set.fullscreen", y)); y -= step;
            SettingsPanel.Choice resolution = Choice(Row(panel, "set.resolution", y)); y -= step;
            ThemedToggle vsync = MakeToggle(Row(panel, "set.vsync", y)); y -= step;
            RTLTextMeshPro keys = Txt("Keys", panel, "set.controls", false, 28f, _theme.GreyLight);
            keys.textWrappingMode = TextWrappingModes.Normal;
            Place((RectTransform)keys.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y + 12f), new Vector2(760f, 160f));
            Button back = Btn("BackButton", panel, "set.back", new Vector2(360f, 84f), ButtonKind.Cream, isBack: true);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(360f, 84f));
            var so = new SerializedObject(settings);
            so.FindProperty("_master").objectReferenceValue = master;
            so.FindProperty("_music").objectReferenceValue = music;
            so.FindProperty("_sfx").objectReferenceValue = sfx;
            so.FindProperty("_sensitivity").objectReferenceValue = sens;
            so.FindProperty("_invert").objectReferenceValue = invert;
            so.FindProperty("_fullscreen").objectReferenceValue = full;
            so.FindProperty("_vsync").objectReferenceValue = vsync;
            so.FindProperty("_reduceMotion").objectReferenceValue = reduce;
            foreach ((string field, SettingsPanel.Choice c) in new[] { ("_language", language), ("_resolution", resolution) })
            {
                SerializedProperty p = so.FindProperty(field);
                p.FindPropertyRelative("Previous").objectReferenceValue = c.Previous;
                p.FindPropertyRelative("Next").objectReferenceValue = c.Next;
                p.FindPropertyRelative("Number").objectReferenceValue = c.Number;
                p.FindPropertyRelative("Word").objectReferenceValue = c.Word;
            }
            so.FindProperty("_back").objectReferenceValue = back;
            so.ApplyModifiedPropertiesWithoutUndo();
            var layout = canvas.gameObject.AddComponent<RtlLayout>();
            SetArray(layout, "_mirror", panel);
            return canvas.gameObject;
        }

        private static void SetArray(Object target, string field, params Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) { p.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- credits ----------

        private static GameObject BuildCredits()
        {
            Canvas canvas = MakeCanvas("CreditsPanel", 110);
            var credits = canvas.gameObject.AddComponent<CreditsPanel>();
            RectTransform panel = Panel("Panel", canvas.transform);
            Place(panel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(900f, 1000f));
            Place((RectTransform)Header("Title", panel, "credits.title", 64f).transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(820f, 90f));
            Divider(panel, -122f, 820f);
            RectTransform viewport = Rect("Viewport", panel);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(40f, 140f);
            viewport.offsetMax = new Vector2(-40f, -150f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 24f;
            vlg.childControlHeight = vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            RTLTextMeshPro body = Txt("Body", content, "credits.body", false, 30f, _theme.Cream);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.alignment = TextAlignmentOptions.Top;
            var list = new GameObject("List", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            list.transform.SetParent(content, false);
            list.font = _bodyEn;
            list.text = BuildingsSetup.CreditsList();
            list.fontSize = 28f;
            list.color = _theme.GreyLight;
            list.alignment = TextAlignmentOptions.TopLeft;
            list.textWrappingMode = TextWrappingModes.Normal;
            list.raycastTarget = false;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            Button back = Btn("BackButton", panel, "set.back", new Vector2(360f, 84f), ButtonKind.Cream, isBack: true);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(360f, 84f));
            Set(credits, "_back", back);
            Set(credits, "_scroll", scroll);
            SetArray(canvas.gameObject.AddComponent<RtlLayout>(), "_mirror", panel);
            return canvas.gameObject;
        }

        // ---------- pause ----------

        private static GameObject BuildPause(SettingsPanel settings, HowToPlayPanel howToPrefab)
        {
            Canvas canvas = MakeCanvas("PauseMenu", 100);
            var menu = canvas.gameObject.AddComponent<PauseMenu>();
            RectTransform root = Rect("Root", canvas.transform);
            Fill(root);
            Image dim = Img("Dim", root, null, new Color(_theme.Night.r, _theme.Night.g, _theme.Night.b, 0.55f), true);
            Fill(dim.rectTransform);
            RectTransform panel = Panel("Panel", root, false);
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 734f));
            Place((RectTransform)Header("Title", panel, "pause.title", 68f).transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(620f, 90f));
            Divider(panel, -128f, 620f);
            Button resume = Btn("ResumeButton", panel, "pause.resume", new Vector2(480f, 90f), ButtonKind.Primary);
            Place((RectTransform)resume.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(480f, 90f));
            Button set = Btn("SettingsButton", panel, "menu.settings", new Vector2(480f, 90f), ButtonKind.Cream);
            Place((RectTransform)set.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -284f), new Vector2(480f, 90f));
            Button how = Btn("HowToPlayButton", panel, "menu.howto", new Vector2(480f, 90f), ButtonKind.Cream);
            Place((RectTransform)how.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -398f), new Vector2(480f, 90f));
            Button leave = Btn("LeaveButton", panel, "pause.leave", new Vector2(480f, 90f), ButtonKind.Danger, _sparkEnd, isBack: true);
            Place((RectTransform)leave.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -512f), new Vector2(480f, 90f));
            RTLTextMeshPro warning = Txt("HostWarning", panel, "pause.host_warning", false, 28f, _theme.LampPale);
            warning.textWrappingMode = TextWrappingModes.Normal;
            Place((RectTransform)warning.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(620f, 80f));
            var so = new SerializedObject(menu);
            so.FindProperty("_root").objectReferenceValue = root.gameObject;
            so.FindProperty("_resume").objectReferenceValue = resume;
            so.FindProperty("_settings").objectReferenceValue = set;
            so.FindProperty("_leave").objectReferenceValue = leave;
            so.FindProperty("_hostWarning").objectReferenceValue = warning.gameObject;
            so.FindProperty("_settingsPrefab").objectReferenceValue = settings;
            so.FindProperty("_howTo").objectReferenceValue = how;
            so.FindProperty("_howToPrefab").objectReferenceValue = howToPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            return canvas.gameObject;
        }

        // ---------- the main menu ----------

        private static void BuildMainMenu(SettingsPanel settings, CreditsPanel credits)
        {
            Scene scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
            // keep the camera (the fallback picture), the event system and anything that is not UI; the old canvases go
            Camera cam = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<Canvas>() != null) { Object.DestroyImmediate(root); continue; }
                if (cam == null) { cam = root.GetComponent<Camera>(); }
            }
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.gameObject.AddComponent<AudioListener>();
                cam.tag = "MainCamera";
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = _theme.Night;
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            Canvas canvas = MakeCanvas("MenuCanvas", 0);
            var controller = canvas.gameObject.AddComponent<MainMenuController>();
            var layout = canvas.gameObject.AddComponent<RtlLayout>();

            // the title screen: the animated logo upper left, the buttons in a column on the right (both swap in Arabic)
            RectTransform title = Rect("Title", canvas.transform);
            Fill(title);
            Image vignette = Img("EdgeShade", title, _shade, new Color(_theme.Night.r, _theme.Night.g, _theme.Night.b, 0.75f));
            vignette.rectTransform.anchorMin = new Vector2(0f, 0f);
            vignette.rectTransform.anchorMax = new Vector2(1f, 0.35f);
            vignette.rectTransform.offsetMin = vignette.rectTransform.offsetMax = Vector2.zero;
            vignette.rectTransform.localScale = new Vector3(1f, -1f, 1f);   // dark at the bottom, where the version and the language button sit
            RectTransform logo = Logo(title);
            RectTransform column = Rect("Buttons", title);
            Place(column, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-130f, -40f), new Vector2(560f, 660f));
            var vlg = column.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 20f;   // six buttons of 90 in the space five of 100 had
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = vlg.childForceExpandHeight = false;
            Vector2 big = new Vector2(560f, 90f);
            Button solo = Btn("SoloButton", column, "menu.solo", big, ButtonKind.Primary, _plug, textSize: 44f);
            Button play = Btn("PlayButton", column, "menu.play", big, ButtonKind.Cream, textSize: 44f);
            Button how = Btn("HowToPlayButton", column, "menu.howto", big, ButtonKind.Cream, textSize: 44f);
            Button set = Btn("SettingsButton", column, "menu.settings", big, ButtonKind.Cream, textSize: 44f);
            Button cred = Btn("CreditsButton", column, "menu.credits", big, ButtonKind.Cream, textSize: 44f);
            Button quit = Btn("QuitButton", column, "menu.quit", big, ButtonKind.Danger, _sparkEnd, isBack: true, textSize: 44f);
            Button language = Btn("LanguageToggle", title, "menu.language", new Vector2(240f, 76f), ButtonKind.Quiet, textSize: 34f);
            Place((RectTransform)language.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-50f, 44f), new Vector2(240f, 76f));
            RTLTextMeshPro version = Txt("Version", title, "menu.version", false, 30f, _theme.GreyLight, TextAlignmentOptions.BottomLeft);
            Place((RectTransform)version.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(50f, 44f), new Vector2(560f, 50f));

            // the play panel: on the side, over the crew standing in a row
            RectTransform playPanel = Panel("PlayPanel", canvas.transform);
            Place(playPanel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(760f, 860f));
            Place((RectTransform)Header("Title", playPanel, "menu.play", 72f).transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(680f, 100f));
            Divider(playPanel, -128f, 680f);
            Button hostLocal = Btn("HostLocalButton", playPanel, "net.host_local", new Vector2(620f, 92f), ButtonKind.Primary, _plug);
            Place((RectTransform)hostLocal.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(620f, 92f));
            TMP_InputField address = MakeInput(playPanel);
            Place((RectTransform)address.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -298f), new Vector2(320f, 84f));
            Button join = Btn("JoinButton", playPanel, "net.join", new Vector2(280f, 84f), ButtonKind.Cream);
            Place((RectTransform)join.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(170f, -298f), new Vector2(280f, 84f));
            Button hostSteam = Btn("HostSteamButton", playPanel, "net.host_steam", new Vector2(620f, 92f), ButtonKind.Cream);
            Place((RectTransform)hostSteam.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -420f), new Vector2(620f, 92f));
            RTLTextMeshPro message = Txt("Message", playPanel, "net.connecting", false, 30f, _theme.LampPale);
            message.textWrappingMode = TextWrappingModes.Normal;
            Place((RectTransform)message.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -540f), new Vector2(660f, 140f));
            Button back = Btn("BackButton", playPanel, "net.back", new Vector2(360f, 84f), ButtonKind.Cream, isBack: true);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(360f, 84f));
            var net = playPanel.gameObject.AddComponent<NetPlayPanel>();
            Set(net, "_panel", playPanel.gameObject);
            Set(net, "_mainButtons", title.gameObject);
            Set(net, "_address", address);
            Set(net, "_message", message.GetComponent<LocalizedRtlText>());
            // left active: NetPlayPanel.Start hides it once the strings are ready (an inactive panel would only start, and hide itself, when it opens)

            UnityEventTools.AddPersistentListener(solo.onClick, net.PlaySolo);
            UnityEventTools.AddPersistentListener(play.onClick, controller.OpenPlay);
            UnityEventTools.AddPersistentListener(how.onClick, controller.OpenHowToPlay);
            UnityEventTools.AddPersistentListener(set.onClick, controller.OpenSettings);
            UnityEventTools.AddPersistentListener(cred.onClick, controller.OpenCredits);
            UnityEventTools.AddPersistentListener(quit.onClick, controller.Quit);
            UnityEventTools.AddPersistentListener(language.onClick, controller.ToggleLanguage);
            UnityEventTools.AddPersistentListener(hostLocal.onClick, net.HostLocal);
            UnityEventTools.AddPersistentListener(join.onClick, net.Join);
            UnityEventTools.AddPersistentListener(hostSteam.onClick, net.HostSteam);
            UnityEventTools.AddPersistentListener(back.onClick, net.Back);

            var so = new SerializedObject(controller);
            so.FindProperty("_settingsPrefab").objectReferenceValue = settings;
            so.FindProperty("_creditsPrefab").objectReferenceValue = credits;
            so.FindProperty("_howToPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<HowToPlayPanel>(HowToPrefab);   // loaded here: the new scene above unloads unused assets, a prefab passed in arrives dead
            Debug.Log($"[Setup] main menu How to Play prefab: {(so.FindProperty("_howToPrefab").objectReferenceValue != null ? "set" : "MISSING")}");
            so.FindProperty("_version").objectReferenceValue = version.GetComponent<LocalizedRtlText>();
            so.FindProperty("_titleRoot").objectReferenceValue = title.gameObject;
            so.FindProperty("_titleFirst").objectReferenceValue = solo.gameObject;
            so.FindProperty("_play").objectReferenceValue = net;
            so.FindProperty("_playFirst").objectReferenceValue = hostLocal.gameObject;
            so.FindProperty("_fallbackCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetArray(layout, "_mirror", logo, column, (RectTransform)language.transform, (RectTransform)version.transform, playPanel);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static RectTransform Logo(Transform parent)
        {
            RectTransform rt = Rect("Logo", parent);
            Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -10f), new Vector2(1000f, 562.5f));
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var anim = rt.gameObject.AddComponent<AnimatedLogo>();
            // each layer is the full canvas; its pivot is where it moves from (in the 1200 x 675 source: the swag hangs from the top, the bulb at 600,196, the spark at the snapped end)
            RectTransform Layer(string name, Sprite s, Vector2 pivot)
            {
                Image img = Img(name, rt, s, Color.white);
                Fill(img.rectTransform);
                img.rectTransform.pivot = pivot;
                img.rectTransform.anchoredPosition = Vector2.zero;
                return img.rectTransform;
            }
            RectTransform swag = Layer("Swag", _theme.LogoSwag, new Vector2(0.5f, 1f));
            RectTransform bulb = Layer("Bulb", _theme.LogoBulb, new Vector2(0.5f, 1f - 160f / 675f));
            RectTransform text = Layer("Text", _theme.LogoText, new Vector2(0.5f, 0.45f));
            RectTransform spark = Layer("Spark", _theme.LogoSpark, new Vector2(0.81f, 1f - 418f / 675f));
            Set(anim, "_swag", swag);
            Set(anim, "_bulb", bulb);
            Set(anim, "_text", text);
            Set(anim, "_spark", spark);
            Set(anim, "_group", group);
            Set(anim, "_bulbImage", bulb.GetComponent<Image>());
            return rt;
        }

        private static TMP_InputField MakeInput(Transform parent)
        {
            RectTransform rt = Rect("AddressInput", parent);
            Image bg = Img("Face", rt, _round, _theme.Cream, true);
            Fill(bg.rectTransform);
            RectTransform area = Rect("Text Area", rt);
            Fill(area, 14f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = new GameObject("Placeholder", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            placeholder.transform.SetParent(area, false);
            Fill(placeholder.rectTransform);
            placeholder.font = _bodyEn;
            placeholder.text = "127.0.0.1";
            placeholder.fontSize = 32f;
            placeholder.color = new Color(_theme.Night.r, _theme.Night.g, _theme.Night.b, 0.55f);
            placeholder.alignment = TextAlignmentOptions.Left;
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(area, false);
            Fill(text.rectTransform);
            text.font = _bodyEn;
            text.fontSize = 32f;
            text.color = _theme.Night;
            text.alignment = TextAlignmentOptions.Left;
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.targetGraphic = bg;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.characterLimit = 64;
            return input;
        }

        // ---------- the live street behind the menu ----------

        /// <summary>
        /// MenuBackdrop: a copy of Street_01 without anything of the game (no anchors, interactables, cameras or event systems; nothing networked lives in the scene),
        /// cut to the street around the generator, with the motor and cans as plain art, the crew in a row, the camera shots and a depth-of-field / vignette volume.
        /// </summary>
        private static void BuildBackdrop()
        {
            string street = StreetSetup.Street;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BackdropScene) != null) { File.Copy(street, BackdropScene, true); AssetDatabase.ImportAsset(BackdropScene, ImportAssetOptions.ForceUpdate); }
            else { AssetDatabase.CopyAsset(street, BackdropScene); }
            Scene scene = EditorSceneManager.OpenScene(BackdropScene, OpenSceneMode.Single);
            var anchors = Object.FindFirstObjectByType<PowerCutCrew.Cables.CoreLoopAnchors>();
            Transform genAnchor = anchors.Generator;
            Vector3 g = genAnchor.position;
            Quaternion gRot = genAnchor.rotation;

            // nothing of the game: no networking, no interactables, no cameras, no event systems, no listeners
            foreach (Behaviour b in Object.FindObjectsByType<Behaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b == null) { continue; }
                if (b is NetworkBehaviour || b is NetworkObject || b is Camera || b is AudioListener || b is EventSystem || b is BaseInputModule || b is PowerCutCrew.Core.Interactable) { Object.DestroyImmediate(b.gameObject.GetComponent<NetworkObject>() != null ? (Object)b.gameObject : b, true); }
            }
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Object.DestroyImmediate(c); }
            Object.DestroyImmediate(anchors);
            // far blocks: the shots look along the street, the rest is cut (draw calls)
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null) { continue; }
                Vector3 p = r.bounds.center;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(g.x, g.z)) > 42f && r.bounds.size.y < 6f) { Object.DestroyImmediate(r.gameObject); }
            }

            var dress = new GameObject("MenuDress").transform;
            // the motor (plain art), a drum, a few cans, the crew
            GameObject motor = ArtSetup.AddArt(dress, "Props", "generator", g, gRot, "Motor");
            motor.transform.SetPositionAndRotation(g, gRot);
            GameObject drum = ArtSetup.AddArt(dress, "Props", "fuel_drum", g + gRot * new Vector3(-2.2f, 0f, -0.8f), gRot, "Drum");
            drum.transform.position = g + gRot * new Vector3(-2.2f, 0f, -0.8f);
            for (int i = 0; i < 3; i++)
            {
                GameObject can = ArtSetup.AddArt(dress, "Props", "jerrycan", Vector3.zero, Quaternion.identity, "Can" + i);
                can.transform.SetPositionAndRotation(g + gRot * new Vector3(-1.5f + i * 0.45f, 0.25f, -1.6f), gRot * Quaternion.Euler(0f, 20f * i - 15f, 0f));
            }
            Transform exhaust = CrewAvatar.Find(motor.transform, "ExhaustPoint");
            // the crew in a row beside the motor (out of the Title shot's middle), facing across the street towards the Play camera
            Vector3 crewSpot = g + gRot * new Vector3(4.6f, 0f, 1.8f);
            Quaternion crewFace = gRot * Quaternion.Euler(0f, -90f, 0f);
            var crewRoot = new GameObject("Crew").transform;
            crewRoot.SetParent(dress, false);
            crewRoot.SetPositionAndRotation(crewSpot, crewFace);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterSetup.PlayerPrefab);
            var bodies = new List<Transform>();
            for (int i = 0; i < CharacterSetup.Variants; i++)
            {
                GameObject body = Object.Instantiate(player.transform.Find("Avatar/Crew" + i).gameObject, crewRoot);
                body.name = "Crew" + i;
                body.SetActive(true);
                body.transform.localPosition = new Vector3((i - 1.5f) * 0.95f, 0f, Mathf.Abs(i - 1.5f) * 0.15f);
                body.transform.localRotation = Quaternion.Euler(0f, (i - 1.5f) * -6f, 0f);
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
                {
                    Material[] shared = r.sharedMaterials;
                    var block = new MaterialPropertyBlock();
                    for (int m = 0; m < shared.Length; m++)
                    {
                        if (shared[m] == null || !shared[m].name.StartsWith("ArtTint")) { continue; }
                        r.GetPropertyBlock(block, m);
                        block.SetColor("_BaseColor", PowerCutCrew.Net.NetPlayer.SlotColor(i));
                        r.SetPropertyBlock(block, m);
                    }
                }
                bodies.Add(body.transform);
            }
            SetArray(crewRoot.gameObject.AddComponent<MenuCrew>(), "_bodies", bodies.ToArray());

            // the camera and its shots
            var camGo = new GameObject("MenuCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 220f;
            cam.depth = 1f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            var shots = new GameObject("MenuShots").transform;
            Transform Shot(string name, Vector3 pos, Vector3 lookAt)
            {
                var t = new GameObject(name).transform;
                t.SetParent(shots, false);
                t.position = pos;
                t.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
                return t;
            }
            Vector3 back = gRot * Vector3.back, right = gRot * Vector3.right, fwd = gRot * Vector3.forward;
            Transform title = Shot("Title", g + back * 3.4f + right * 0.9f + Vector3.up * 2.2f, g + fwd * 14f + Vector3.up * 1.5f);
            Vector3 crewFwd = crewFace * Vector3.forward, crewRight = crewFace * Vector3.right;
            // in front of the crew; looking a little to the camera's right of them puts them on the left, clear of the panel
            Transform play = Shot("Play", crewSpot + crewFwd * 4.4f + Vector3.up * 1.55f, crewSpot - crewRight * 1.3f + Vector3.up * 1.0f);
            Transform settingsShot = Shot("Settings", g + (right * 1.9f + fwd * 1.5f) + Vector3.up * 1.35f, g + right * -0.55f + Vector3.up * 0.75f);
            Transform credits = Shot("Credits", g + back * 9f + Vector3.up * 13f, g + fwd * 12f);
            var director = camGo.AddComponent<MenuCameraDirector>();
            Set(director, "_camera", cam);
            Set(director, "_title", title);
            Set(director, "_play", play);
            Set(director, "_settings", settingsShot);
            Set(director, "_credits", credits);
            Set(director, "_motor", motor.transform);
            camGo.transform.SetPositionAndRotation(title.position, title.rotation);

            // depth of field and a vignette
            var volumeGo = new GameObject("MenuVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            string profilePath = $"{Root}/Settings/Rendering/MenuBackdrop.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            foreach (VolumeComponent vc in profile.components.ToArray()) { profile.Remove(vc.GetType()); Object.DestroyImmediate(vc, true); }
            DepthOfField dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(11f);
            dof.gaussianEnd.Override(40f);
            dof.gaussianMaxRadius.Override(1.1f);
            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.38f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(Color.black);
            foreach (VolumeComponent vc in profile.components) { if (!AssetDatabase.Contains(vc)) { AssetDatabase.AddObjectToAsset(vc, profile); } }
            EditorUtility.SetDirty(profile);
            volume.sharedProfile = profile;

            // the life: the motor, the mains coming and going, the neighbors, swaying cables, a buzzing lamp
            var life = new GameObject("MenuStreetLife").AddComponent<MenuStreetLife>();
            Set(life, "_motor", motor.transform);
            Set(life, "_exhaust", exhaust != null ? exhaust : motor.transform);
            var sway = new List<Object>();
            foreach (PowerCutCrew.Street.OverheadCables c in Object.FindObjectsByType<PowerCutCrew.Street.OverheadCables>(FindObjectsSortMode.None)) { sway.Add(c.transform); }
            SetArray(life, "_sway", sway.ToArray());
            Light lamp = null;
            float best = float.MaxValue;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point && l.type != LightType.Spot) { continue; }
                float d = Vector3.Distance(l.transform.position, g);
                if (d > 3f && d < best) { best = d; lamp = l; }
            }
            if (lamp != null) { Set(life, "_buzzingLamp", lamp); }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>
        /// Slice E: the app and window icon from the logo icon, the product name (the window title), and the splash: Unity Personal must show "Made with Unity", so
        /// the game's logo is added to it on the night-blue background (allowed in Personal) instead of replacing it.
        /// </summary>
        private static void Branding()
        {
            PlayerSettings.productName = "Power Cut Crew";
            PlayerSettings.enableFrameTimingStats = true;   // -perflog reports the CPU main thread and GPU times
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BrandDir}/logo_icon.png");
            if (icon != null)
            {
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, new[] { icon, icon, icon, icon, icon, icon, icon, icon }, IconKind.Any);
            }
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.backgroundColor = _theme.Night;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
            Sprite logo = _theme.LogoMain;
            if (logo != null) { PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, logo) }; }
        }

        private static void BuildSettingsList()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == BackdropScene))
            {
                int menu = scenes.FindIndex(s => s.path == MenuScene);
                scenes.Insert(menu + 1, new EditorBuildSettingsScene(BackdropScene, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
