using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Economy;
using PowerCutCrew.Editor;
using PowerCutCrew.Shift;
using UnityEditor;
using UnityEngine.Localization.Tables;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Bug 3 (Prompt 11): a card that cannot be bought says why, in both languages.</summary>
    public class ShopReasonTests
    {
        [Test]
        public void ADisabledCardSaysWhy()
        {
            Assert.AreEqual(("up.buy", 145), ShopCard.ButtonText(PurchaseResult.Ok, true, true, 145, 600, 0));
            Assert.AreEqual(("up.need", 45), ShopCard.ButtonText(PurchaseResult.NotEnoughMoney, true, true, 145, 100, 0));
            Assert.AreEqual(("up.locked_first", 3), ShopCard.ButtonText(PurchaseResult.Locked, true, true, 150, 600, 3));
            Assert.AreEqual(("up.maxed", 0), ShopCard.ButtonText(PurchaseResult.MaxLevel, true, true, 0, 600, 0));
            Assert.AreEqual(("up.host_only", 0), ShopCard.ButtonText(PurchaseResult.Ok, false, true, 145, 600, 0), "a client");
            Assert.AreEqual(("up.closed", 0), ShopCard.ButtonText(PurchaseResult.Ok, true, false, 145, 600, 0), "outside the summary");
            Assert.AreEqual(("up.maxed", 0), ShopCard.ButtonText(PurchaseResult.MaxLevel, false, false, 0, 0, 0), "maxed says maxed to everybody");
        }

        [TestCase("en")]
        [TestCase("ar")]
        public void EveryReasonHasText(string locale)
        {
            string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
            var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
            var missing = new List<string>();
            foreach (string key in new List<string>(BuildingsSetup.FixKeys) { "up.buy", "up.maxed" })
            {
                StringTableEntry e = table.GetEntry(key);
                if (e == null || string.IsNullOrWhiteSpace(e.Value)) { missing.Add(key); }
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }
    }
}
