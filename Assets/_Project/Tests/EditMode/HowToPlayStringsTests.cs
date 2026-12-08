using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PowerCutCrew.Editor;
using PowerCutCrew.UI;
using UnityEditor;
using UnityEngine.Localization.Tables;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>How to Play (Prompt 15 part 3): every page's title, body and callouts are in en and ar; the pages asset has seven pages with pictures and callouts inside the picture.</summary>
    public class HowToPlayStringsTests
    {
        private static StringTable Table(string locale)
        {
            string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
            return AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        [Test]
        public void EveryPage_HasItsStrings_InEnglishAndArabic()
        {
            StringTable en = Table("en"), ar = Table("ar");
            foreach (string key in MenuSetup.HowToKeys())
            {
                string e = en.GetEntry(key)?.Value, a = ar.GetEntry(key)?.Value;
                Assert.IsFalse(string.IsNullOrWhiteSpace(e), $"en: {key}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(a), $"ar: {key}");
                if (key != "howto.page") { Assert.IsTrue(Regex.IsMatch(a, "[؀-ۿ]"), $"ar: {key} is Arabic"); }
                string Holes(string v) => string.Join(",", Regex.Matches(v, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x));
                Assert.AreEqual(Holes(e), Holes(a), $"{key}: the same placeholders");
            }
            for (int p = 1; p <= MenuSetup.HowToPageCount; p++)
            {
                int lines = en.GetEntry($"howto.p{p}.body").Value.Split('\n').Length;
                Assert.That(lines, Is.InRange(2, 3), $"page {p}: two or three short lines");
            }
        }

        [Test]
        public void ThePagesAsset_HasSevenPages_WithPictures_AndCalloutsInsideThePicture()
        {
            var pages = AssetDatabase.LoadAssetAtPath<HowToPlayPages>(MenuSetup.HowToPagesPath);
            Assert.IsNotNull(pages);
            Assert.AreEqual(7, pages.Pages.Length);
            StringTable en = Table("en");
            foreach (HowToPlayPages.Page p in pages.Pages)
            {
                Assert.IsNotNull(p.Picture, p.TitleKey);
                Assert.AreEqual(1280, p.Picture.width, p.TitleKey);
                Assert.AreEqual(720, p.Picture.height, p.TitleKey);
                Assert.IsNotNull(en.GetEntry(p.TitleKey), p.TitleKey);
                Assert.IsNotNull(en.GetEntry(p.BodyKey), p.BodyKey);
                Assert.IsNotEmpty(p.Callouts, p.TitleKey);
                foreach (HowToPlayPages.Callout c in p.Callouts)
                {
                    Assert.IsNotNull(en.GetEntry(c.Key), c.Key);
                    Assert.That(c.Target.x, Is.InRange(0f, 1f), c.Key);
                    Assert.That(c.Target.y, Is.InRange(0f, 1f), c.Key);
                    Assert.That(c.Label.x, Is.InRange(0f, 1f), c.Key);
                    Assert.That(c.Label.y, Is.InRange(0f, 1f), c.Key);
                }
            }
        }
    }
}
