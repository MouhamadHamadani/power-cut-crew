using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PowerCutCrew.Localization;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Bug 2 (Prompt 11): Arabic text must use Arabic-Indic digits (U+0660..U+0669) and the Arabic Yeh, never the Persian forms RTLTMPro makes with farsi on.</summary>
    public class ArabicDigitTests
    {
        private static bool IsPersian(char c) => (c >= '۰' && c <= '۹') || c == 'ی';

        private static string Bad(string s) => string.Join(" ", s.Where(IsPersian).Select(c => $"U+{(int)c:X4}"));

        [Test]
        public void NoRtlTextInAnyPrefabOrSceneHasFarsiOn()
        {
            var offenders = new List<string>();
            foreach (string path in Directory.GetFiles("Assets/_Project", "*.*", SearchOption.AllDirectories))
            {
                if (!path.EndsWith(".prefab") && !path.EndsWith(".unity")) { continue; }
                int n = File.ReadAllLines(path).Count(l => l.Trim() == "farsi: 1");
                if (n > 0) { offenders.Add($"{path.Replace('\\', '/')} ({n})"); }
            }
            Assert.IsEmpty(offenders, "RTL texts with farsi on: " + string.Join(", ", offenders));
        }

        [Test]
        public void AnRtlLabelMadeByTheSetupScriptsHasFarsiOff()
        {
            MethodInfo make = typeof(PowerCutCrew.Editor.ContentSetup).GetMethod("MakeText", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var parent = new GameObject("p", typeof(RectTransform));
            try
            {
                var label = (RTLTextMeshPro)make.Invoke(null, new object[] { "t", parent.transform, "menu.play", null, null, 30f, Color.white });
                Assert.IsFalse(label.Farsi);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        /// <summary>Every Arabic UI string with a digit or a Yeh, and the number formats the HUD builds, through RTLTMPro as our labels configure it.</summary>
        [Test]
        public void RealArabicStringsComeOutWithArabicIndicDigits()
        {
            string[] guids = AssetDatabase.FindAssets("UI_ar t:StringTable");
            var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
            var samples = new List<string>
            {
                "٥ / ١٠ أمبير", "5 / 10 أمبير", "الوقت 9:26", "15 $ في المحفظة", "المخارج 2 / 4", "السعر 145 $", "متوسط التشغيل 85.4%", "الوردية 3/5", "بناية الحاج سليم",
            };
            foreach (StringTableEntry e in table.Values)
            {
                if (e?.Value != null && e.Value.Any(c => char.IsDigit(c) || c == 'ي' || c == '{')) { samples.Add(e.Value.Replace("{0}", "7").Replace("{1}", "46").Replace("{2}", "9")); }
            }
            var output = new FastStringBuilder(4096);
            var failures = new List<string>();
            foreach (string s in samples)
            {
                output.Clear();
                RTLSupport.FixRTL(ArabicNumbers.ForRtl(s), output, LocalizedRtlText.Farsi);
                string shown = output.ToString();
                if (shown.Any(IsPersian)) { failures.Add($"'{s}' -> {Bad(shown)}"); }
                string plain = ArabicDigits.Convert(s);
                if (plain.Any(IsPersian)) { failures.Add($"'{s}' (digits only) -> {Bad(plain)}"); }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void TheArabicFontsHaveArabicIndicDigits()
        {
            const string digits = "٠١٢٣٤٥٦٧٨٩٫٪";
            foreach (string name in new[] { "NotoSansArabic SDF", "Lalezar SDF" })
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/_Project/Art/Fonts/{name}.asset");
                Assert.IsNotNull(font, name);
                Assert.IsTrue(font.HasCharacters(digits, out uint[] missing, false, true), $"{name} misses {string.Join(" ", (missing ?? new uint[0]).Select(c => $"U+{c:X4}"))}");
            }
        }

        [Test]
        public void LalezarDrawsALoneAlefAndRehInItsOwnWeight_NotFromTheFallback()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Lalezar SDF.asset");
            // the language button draws Arabic first: TMP caches the isolated alef it found in the fallback font in Lalezar's own lookup
            TMP_Character fromFallback = font.fallbackFontAssetTable[0].characterLookupTable.TryGetValue('ﺍ', out TMP_Character noto) ? noto : null;
            if (fromFallback != null) { font.characterLookupTable['ﺍ'] = fromFallback; }
            IsolatedForms.Fill(font);
            for (int i = 0; i < IsolatedForms.Isolated.Length; i++)   // alef, reh, dal, waw... standing alone (Prompt 12)
            {
                char isolated = IsolatedForms.Isolated[i];
                Assert.IsTrue(font.characterLookupTable.TryGetValue(isolated, out TMP_Character ch), $"U+{(int)isolated:X4}");
                Assert.AreEqual(font.characterLookupTable[IsolatedForms.Letters[i]].glyphIndex, ch.glyphIndex, $"U+{(int)isolated:X4} uses the letter's glyph");
                Assert.AreSame(font, ch.textAsset, $"U+{(int)isolated:X4} comes from Lalezar");
            }
        }
    }
}
