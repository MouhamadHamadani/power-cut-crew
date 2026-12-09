using NUnit.Framework;
using PowerCutCrew.Localization;
using RTLTMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>
    /// Bug (found in Prompt 15 part 3): in the player, Lalezar's ر before a letter was drawn under that letter (رجوع as "جوع", التطويرات as "التطوي ات").
    /// RTLTMPro hands TextMeshPro reversed text, so kerning pairs hit the wrong pairs: Arabic text has no font features, English keeps kerning.
    /// </summary>
    public class RtlKerningTests
    {
        [Test]
        public void ArabicTextHasNoKerning_EnglishKeepsIt()
        {
            var label = new GameObject("label").AddComponent<RTLTextMeshPro>();
            try
            {
                LocalizedRtlText.ApplyDirection(label, true);
                Assert.IsEmpty(label.fontFeatures, "Arabic: no pair adjustments on the reversed text");
                LocalizedRtlText.ApplyDirection(label, false);
                CollectionAssert.Contains(label.fontFeatures, OTL_FeatureTag.kern, "English keeps its kerning");
                LocalizedRtlText.ApplyDirection(label, true);
                Assert.IsEmpty(label.fontFeatures, "and back to Arabic");
            }
            finally { Object.DestroyImmediate(label.gameObject); }
        }
    }
}
