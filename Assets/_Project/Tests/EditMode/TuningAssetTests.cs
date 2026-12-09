using NUnit.Framework;
using PowerCutCrew.Editor;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>The project rule: every tunable number lives in a TuningConfig asset in Resources that the owner can edit in the Editor.</summary>
    public class TuningAssetTests
    {
        [Test]
        public void EveryTuningConfigTypeHasAnAssetInResources()
        {
            var missing = new System.Collections.Generic.List<string>();
            foreach (System.Type t in TuningAssets.AllTypes()) { if (!TuningAssets.HasAsset(t)) { missing.Add(t.Name); } }
            Assert.IsEmpty(missing, "no asset in Config/Resources for: " + string.Join(", ", missing) + " (run Power Cut Crew > Setup > Tuning assets)");
        }
    }
}
