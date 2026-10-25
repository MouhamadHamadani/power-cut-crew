using System.IO;
using PowerCutCrew.Core;
using PowerCutCrew.Localization;
using PowerCutCrew.UI;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace PowerCutCrew.Editor
{
    /// <summary>Prompt 09: the solo tuning asset, the settings page, the pause menu, the Play solo button and the strings. Re-runnable.</summary>
    public static class PlaytestSetup
    {
        private const string Root = "Assets/_Project";
        private static readonly Color Lamp = new Color32(0xFF, 0xC9, 0x3C, 0xFF);
        private static readonly Color Cream = new Color32(0xFF, 0xF4, 0xDC, 0xFF);
        private static readonly Color Panel = new Color32(0x14, 0x1C, 0x3E, 0xFF);
        private static readonly Color Dim = new Color32(0x0F, 0x16, 0x30, 0xD8);

        [MenuItem("Power Cut Crew/Setup/Playtest (solo, settings, pause)")]
        public static void Run()
        {
            ContentSetup.LoadFonts();
            CreateStrings();
            CreateSoloTuning();
            Directory.CreateDirectory($"{Root}/Prefabs/UI/Resources");
            AssetDatabase.Refresh();
            GameObject settings = SavePrefab(BuildSettingsPanel(), $"{Root}/Prefabs/UI/SettingsPanel.prefab");
            BuildPauseMenu(settings);
            BuildToast();
            PatchMainMenu(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] playtest menus built");
        }

        // ---------- assets ----------

        private static void CreateSoloTuning()
        {
            string path = $"{Root}/Config/Resources/SoloTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<SoloTuning>(path) != null) { return; }
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SoloTuning>(), path);
        }

        private static GameObject SavePrefab(GameObject go, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------- strings ----------

        private static void Add(StringTableCollection coll, string key, string en, string ar)
        {
            if (coll.SharedData.GetEntry(key) == null) { coll.SharedData.AddKey(key); }
            ((StringTable)coll.GetTable("en")).AddEntry(key, en);
            ((StringTable)coll.GetTable("ar")).AddEntry(key, ar);
            EditorUtility.SetDirty(coll.GetTable("en"));
            EditorUtility.SetDirty(coll.GetTable("ar"));
            EditorUtility.SetDirty(coll.SharedData);
        }

        /// <summary>Every UI string this setup creates (the key test checks they exist in both languages).</summary>
        public static readonly string[] StringKeys =
        {
            "menu.solo", "pause.title", "pause.resume", "pause.leave", "pause.host_warning",
            "set.title", "set.master", "set.music", "set.sfx", "set.sens", "set.invert", "set.language", "set.fullscreen", "set.resolution", "set.vsync",
            "set.ptt", "set.on", "set.off", "set.lang.en", "set.lang.ar", "set.back", "set.minus", "set.plus", "set.controls",
            "moment.toast", "net.error.no_session",
        };

        private static void CreateStrings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "menu.solo", "Play solo", "العب لوحدك");
            Add(ui, "pause.title", "Paused", "إيقاف مؤقت");
            Add(ui, "pause.resume", "Resume", "متابعة");
            Add(ui, "pause.leave", "Leave session", "مغادرة الجلسة");
            Add(ui, "pause.host_warning", "You are the host: leaving ends the session for everyone.", "أنت المضيف: مغادرتك تنهي الجلسة للجميع.");
            Add(ui, "set.title", "Settings", "الإعدادات");
            Add(ui, "set.master", "Master volume", "الصوت العام");
            Add(ui, "set.music", "Music", "الموسيقى");
            Add(ui, "set.sfx", "Sound effects", "المؤثرات الصوتية");
            Add(ui, "set.sens", "Mouse sensitivity", "حساسية الفأرة");
            Add(ui, "set.invert", "Invert Y", "عكس المحور العمودي");
            Add(ui, "set.language", "Language", "اللغة");
            Add(ui, "set.fullscreen", "Fullscreen", "ملء الشاشة");
            Add(ui, "set.resolution", "Resolution", "الدقة");
            Add(ui, "set.vsync", "VSync", "المزامنة العمودية");
            Add(ui, "set.ptt", "Push-to-talk key: V (coming soon)", "زر التحدث: V (قريبًا)");
            Add(ui, "set.on", "On", "مفعّل");
            Add(ui, "set.off", "Off", "معطّل");
            Add(ui, "set.lang.en", "English", "English");
            Add(ui, "set.lang.ar", "العربية", "العربية");
            Add(ui, "set.back", "Back", "رجوع");
            Add(ui, "set.minus", "-", "-");
            Add(ui, "set.plus", "+", "+");
            Add(ui, "set.controls", "WASD move, Shift sprint, Space jump, Ctrl crouch\nE or left click: use and grab\nQ: drop, right click: throw\nH: help, F8: that was funny, Esc: pause",
                "الحركة: WASD ، الركض: Shift ، القفز: Space ، الانحناء: Ctrl\nاستخدام وإمساك: E أو نقرة يسار\nإفلات: Q ، رمي: نقرة يمين\nمساعدة: H ، لحظة مضحكة: F8 ، إيقاف مؤقت: Esc");
            Add(ui, "net.error.no_session", "Could not start the game session. Please restart the game.", "تعذّر بدء جلسة اللعب. أعد تشغيل اللعبة.");
            Add(ui, "moment.toast", "Funny moment saved", "تم حفظ لحظة مضحكة");
        }

        // ---------- UI pieces ----------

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

        private static RectTransform MakePanel(string name, Transform parent, Vector2 size, float spacing)
        {
            RectTransform rt = ContentSetup.UiObject(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            rt.gameObject.AddComponent<Image>().color = Panel;
            var vlg = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = new RectOffset(30, 30, 24, 24);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return rt;
        }

        private static RTLTextMeshPro MakeLine(string name, Transform parent, string key, float size, float height, Color color)
        {
            RTLTextMeshPro t = ContentSetup.MakeText(name, parent, key, ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, size, color);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return t;
        }

        private static GameObject MakeBackdrop(string name, Transform parent)
        {
            RectTransform rt = ContentSetup.UiObject(name, parent);
            ContentSetup.Stretch(rt);
            rt.gameObject.AddComponent<Image>().color = Dim;   // also swallows clicks meant for the game behind
            return rt.gameObject;
        }

        // ---------- settings page ----------

        private static GameObject BuildSettingsPanel()
        {
            Canvas canvas = MakeCanvas("SettingsPanel", 110);
            var panelComponent = canvas.gameObject.AddComponent<SettingsPanel>();
            GameObject backdrop = MakeBackdrop("Backdrop", canvas.transform);
            RectTransform panel = MakePanel("Panel", backdrop.transform, new Vector2(1250, 1070), 6f);

            MakeLine("Title", panel, "set.title", 56, 76, Lamp);
            string[] keys = { "set.master", "set.music", "set.sfx", "set.sens", "set.invert", "set.language", "set.fullscreen", "set.resolution", "set.vsync" };
            var so = new SerializedObject(panelComponent);
            SerializedProperty rows = so.FindProperty("_rows");
            rows.arraySize = keys.Length;
            for (int i = 0; i < keys.Length; i++) { BuildRow(panel, keys[i], rows.GetArrayElementAtIndex(i)); }

            RTLTextMeshPro ptt = MakeLine("PushToTalk", panel, "set.ptt", 34, 56, new Color(Cream.r, Cream.g, Cream.b, 0.4f));
            ptt.name = "PushToTalkDisabled";
            RTLTextMeshPro controls = MakeLine("Controls", panel, "set.controls", 28, 190, Cream);
            controls.name = "ControlsCard";
            controls.lineSpacing = -35f;   // the Arabic font has tall lines; four of them must fit above the button

            Button back = ContentSetup.MakeButton("BackButton", panel, "set.back", new Vector2(400, 80));
            back.GetComponent<LayoutElement>().preferredWidth = -1;
            so.FindProperty("_back").objectReferenceValue = back;
            so.ApplyModifiedPropertiesWithoutUndo();
            return canvas.gameObject;
        }

        private static void BuildRow(Transform parent, string labelKey, SerializedProperty row)
        {
            RectTransform rt = ContentSetup.UiObject("Row_" + labelKey, parent);
            var hlg = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 58;

            RTLTextMeshPro label = ContentSetup.MakeText("Label", rt, labelKey, ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 36, Cream);
            label.gameObject.AddComponent<LayoutElement>().preferredWidth = 560;

            Button minus = ContentSetup.MakeButton("Minus", rt, "set.minus", new Vector2(70, 58));
            var numberGo = new GameObject("Number", typeof(RectTransform));
            numberGo.transform.SetParent(rt, false);
            TextMeshProUGUI number = numberGo.AddComponent<TextMeshProUGUI>();
            number.font = ContentSetup.BodyFontEn;
            number.fontSize = 38;
            number.color = Lamp;
            number.alignment = TextAlignmentOptions.Center;
            number.raycastTarget = false;
            numberGo.AddComponent<LayoutElement>().preferredWidth = 300;
            RTLTextMeshPro word = ContentSetup.MakeText("Word", rt, "set.on", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 38, Lamp);
            word.gameObject.AddComponent<LayoutElement>().preferredWidth = 300;
            Button plus = ContentSetup.MakeButton("Plus", rt, "set.plus", new Vector2(70, 58));

            row.FindPropertyRelative("Minus").objectReferenceValue = minus;
            row.FindPropertyRelative("Plus").objectReferenceValue = plus;
            row.FindPropertyRelative("Number").objectReferenceValue = number;
            row.FindPropertyRelative("Word").objectReferenceValue = word.GetComponent<LocalizedRtlText>();
        }

        /// <summary>The settings page is a canvas of its own inside another canvas: stretch it over the parent and let it draw on top.</summary>
        private static void FillParent(GameObject settings)
        {
            ContentSetup.Stretch((RectTransform)settings.transform);
            var canvas = settings.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 110;
        }

        // ---------- pause menu ----------

        private static void BuildPauseMenu(GameObject settingsPrefab)
        {
            Canvas canvas = MakeCanvas("PauseMenu", 100);
            var menu = canvas.gameObject.AddComponent<PauseMenu>();
            GameObject root = MakeBackdrop("Root", canvas.transform);
            RectTransform panel = MakePanel("Panel", root.transform, new Vector2(760, 640), 20f);
            MakeLine("Title", panel, "pause.title", 64, 90, Lamp);
            Button resume = ContentSetup.MakeButton("ResumeButton", panel, "pause.resume", new Vector2(600, 100));
            Button settings = ContentSetup.MakeButton("SettingsButton", panel, "menu.settings", new Vector2(600, 100));
            Button leave = ContentSetup.MakeButton("LeaveButton", panel, "pause.leave", new Vector2(600, 100));
            RTLTextMeshPro warning = MakeLine("HostWarning", panel, "pause.host_warning", 30, 90, Lamp);


            var so = new SerializedObject(menu);
            so.FindProperty("_root").objectReferenceValue = root;
            so.FindProperty("_resume").objectReferenceValue = resume;
            so.FindProperty("_settings").objectReferenceValue = settings;
            so.FindProperty("_leave").objectReferenceValue = leave;
            so.FindProperty("_hostWarning").objectReferenceValue = warning.gameObject;
            so.FindProperty("_settingsPrefab").objectReferenceValue = settingsPrefab.GetComponent<SettingsPanel>();
            so.ApplyModifiedPropertiesWithoutUndo();
            SavePrefab(canvas.gameObject, $"{Root}/Prefabs/UI/Resources/PauseMenu.prefab");
        }

        // ---------- F8 toast ----------

        private static void BuildToast()
        {
            Canvas canvas = MakeCanvas("MomentToast", 95);
            RectTransform box = ContentSetup.UiObject("Box", canvas.transform);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = new Vector2(0f, -150f);
            box.sizeDelta = new Vector2(760f, 100f);
            box.gameObject.AddComponent<Image>().color = new Color32(0x14, 0x1C, 0x3E, 0xE6);
            RTLTextMeshPro text = ContentSetup.MakeText("Text", box, "moment.toast", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 46, Lamp);
            ContentSetup.Stretch((RectTransform)text.transform);
            SavePrefab(canvas.gameObject, $"{Root}/Prefabs/UI/Resources/MomentToast.prefab");
        }

        // ---------- main menu ----------

        private static void PatchMainMenu(GameObject settingsPrefab)
        {
            var scene = EditorSceneManager.OpenScene($"{Root}/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<MainMenuController>();
            Canvas canvas = controller.GetComponent<Canvas>();
            Transform old = canvas.transform.Find("SettingsPanel");   // an earlier version nested the page in the menu canvas
            if (old != null) { Object.DestroyImmediate(old.gameObject); }
            var so = new SerializedObject(controller);
            so.FindProperty("_settingsPrefab").objectReferenceValue = settingsPrefab.GetComponent<SettingsPanel>();
            so.ApplyModifiedPropertiesWithoutUndo();

            Transform buttons = canvas.transform.Find("Buttons");
            if (buttons.Find("SoloButton") == null)
            {
                Button solo = ContentSetup.MakeButton("SoloButton", buttons, "menu.solo", new Vector2(600, 110));
                solo.transform.SetSiblingIndex(0);
                var stack = (RectTransform)buttons;
                stack.sizeDelta = new Vector2(600, 560);
                stack.anchoredPosition = new Vector2(0f, -100f);
                Button settingsButton = buttons.Find("SettingsButton").GetComponent<Button>();
                UnityEventTools.AddPersistentListener(settingsButton.onClick, controller.OpenSettings);
                var net = Object.FindFirstObjectByType<NetPlayPanel>(FindObjectsInactive.Include);
                UnityEventTools.AddPersistentListener(solo.onClick, net.PlaySolo);
            }
            EditorSceneManager.SaveScene(scene);
        }
    }
}
