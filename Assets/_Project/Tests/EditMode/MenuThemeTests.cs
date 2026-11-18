using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PowerCutCrew.Editor;
using PowerCutCrew.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Prompt 12: one look from the logo. The theme is complete, the UI scripts take their colours from it, every menu reads, nothing in the menus is missing.</summary>
    public class MenuThemeTests
    {
        [Test]
        public void NoUiScriptHardCodesAColour()
        {
            var literal = new Regex(@"new Color\(\s*[0-9.\-]|Color32\(|Color\.(white|black|red|yellow|green|blue|gray|grey|cyan|magenta)\b");
            var offenders = new List<string>();
            foreach (string file in Directory.GetFiles("Assets/_Project/Scripts/UI", "*.cs"))
            {
                if (file.EndsWith("UiTheme.cs")) { continue; }
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++) { if (literal.IsMatch(lines[i])) { offenders.Add($"{Path.GetFileName(file)}:{i + 1}"); } }
            }
            Assert.IsEmpty(offenders, "colours belong in UiTheme: " + string.Join(", ", offenders));
        }

        [Test]
        public void EverySpriteAndFontOfTheThemeExists()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(MenuSetup.ThemePath);
            Assert.IsNotNull(theme, "Resources/UiTheme");
            var missing = new List<string>();
            foreach (FieldInfo f in typeof(UiTheme).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if ((f.FieldType == typeof(Sprite) || f.FieldType == typeof(TMP_FontAsset)) && (Object)f.GetValue(theme) == null) { missing.Add(f.Name); }
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void EveryButtonFaceAndPanelReadsAtLeast4_5To1()
        {
            UiTheme t = AssetDatabase.LoadAssetAtPath<UiTheme>(MenuSetup.ThemePath);
            foreach (ButtonKind kind in System.Enum.GetValues(typeof(ButtonKind)))
            {
                Assert.GreaterOrEqual(ThemedUi.Contrast(t.Face(kind), t.Label(kind)), 4.5f, kind.ToString());
            }
            Color scrimOverNight = Color.Lerp(t.Night, t.Scrim, t.Scrim.a);   // the see-through panel over a dark street
            Assert.GreaterOrEqual(ThemedUi.Contrast(scrimOverNight, t.Cream), 4.5f, "cream text on a panel");
            Assert.GreaterOrEqual(ThemedUi.Contrast(scrimOverNight, t.GreyLight), 4.5f, "grey text on a panel");
            Assert.GreaterOrEqual(ThemedUi.Contrast(scrimOverNight, t.Lamp), 4.5f, "headings on a panel");
        }

        private static IEnumerable<GameObject> Roots()
        {
            foreach (string prefab in new[] { MenuSetup.SettingsPrefab, MenuSetup.CreditsPrefab, MenuSetup.PausePrefab }) { yield return AssetDatabase.LoadAssetAtPath<GameObject>(prefab); }
        }

        private static List<string> Problems(GameObject root)
        {
            var problems = new List<string>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) { problems.Add($"{t.name}: missing script"); }
                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null) { continue; }
                    var so = new SerializedObject(c);
                    SerializedProperty p = so.GetIterator();
                    while (p.NextVisible(true))
                    {
                        if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0) { problems.Add($"{t.name}.{c.GetType().Name}.{p.propertyPath}: missing reference"); }
                    }
                }
            }
            return problems;
        }

        [Test]
        public void TheMenusHaveNoMissingScriptsOrReferences()
        {
            var problems = new List<string>();
            foreach (GameObject root in Roots()) { problems.AddRange(Problems(root)); }
            foreach (string path in new[] { MenuSetup.MenuScene, MenuSetup.BackdropScene })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try { foreach (GameObject root in scene.GetRootGameObjects()) { problems.AddRange(Problems(root)); } }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void NoMenuTextIsSmallerThan18PixelsAt720p()
        {
            // the canvases scale 1920 x 1080 to the screen: 18 px at 720 lines is 27 units
            var small = new List<string>();
            void Check(GameObject root)
            {
                foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    float size = t.enableAutoSizing ? t.fontSizeMin : t.fontSize;
                    if (size < 27f) { small.Add($"{root.name}/{t.name} {size}"); }
                }
            }
            foreach (GameObject root in Roots()) { Check(root); }
            Scene scene = EditorSceneManager.OpenScene(MenuSetup.MenuScene, OpenSceneMode.Additive);
            try { foreach (GameObject root in scene.GetRootGameObjects()) { Check(root); } }
            finally { EditorSceneManager.CloseScene(scene, true); }
            Assert.IsEmpty(small, string.Join(", ", small));
        }

        [TestCase("en")]
        [TestCase("ar")]
        public void TheNewMenuStringsHaveText(string locale)
        {
            string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
            var table = AssetDatabase.LoadAssetAtPath<UnityEngine.Localization.Tables.StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
            foreach (string key in MenuSetup.Keys) { Assert.IsFalse(string.IsNullOrWhiteSpace(table.GetEntry(key)?.Value), key); }
        }
    }
}
