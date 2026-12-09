using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PowerCutCrew.Editor;
using PowerCutCrew.Shift;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine.Localization.Tables;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Prompt 15 part 2, the growing street (Prompt 13 D): the next-shift roll, its replication data, the shipped numbers and the strings.</summary>
    public class GrowingStreetTests
    {
        [Test]
        public void ANextShiftRow_RoundTripsOverTheNetwork_InTenthsOfAnAmp()
        {
            NextShiftRow row = NextShiftRow.From(new PreviewRow { Building = 3, CurrentAmps = 10.4f, NextAmps = 10.816f, Grows = true });
            Assert.AreEqual(104, row.CurrentTenths);
            Assert.AreEqual(108, row.NextTenths);
            Assert.IsTrue(row.Grows);
            Assert.AreEqual("10.8", BuildingSchedule.FormatAmps(row.NextAmps));
            NextShiftRow joined = NextShiftRow.From(new PreviewRow { Building = 6, CurrentAmps = 0f, NextAmps = 11.6986f, IsNew = true });
            Assert.IsFalse(joined.Grows, "a newcomer is NEW, not +4 %");
            Assert.AreEqual("11.7", BuildingSchedule.FormatAmps(joined.NextAmps));

            foreach (NextShiftRow sent in new[] { row, joined })
            {
                using (var writer = new FastBufferWriter(64, Allocator.Temp))
                {
                    writer.WriteNetworkSerializable(sent);
                    using (var reader = new FastBufferReader(writer, Allocator.Temp))
                    {
                        reader.ReadNetworkSerializable(out NextShiftRow got);
                        Assert.IsTrue(sent.Equals(got), $"building {sent.Building}");
                    }
                }
            }
        }

        [Test]
        public void TheNextShiftRoll_ListsEveryBuildingOfTheNextShift_WithItsGrowthAndTheNewcomers()
        {
            var run = new RunModel(RunSettings.Defaults);
            for (int seed = 0; seed < 100; seed++)
            {
                var s = new BuildingSchedule(ScheduleSettings.Defaults, seed, 7);
                for (int played = 1; played < 5; played++)
                {
                    float now = run.DemandScale(played), next = run.DemandScale(played + 1);
                    NextShiftRow[] rows = s.Preview(played, now, next).Select(NextShiftRow.From).ToArray();
                    Assert.AreEqual(s.CountFor(played + 1), rows.Length);
                    int[] joined = s.NewIn(played + 1).ToArray();
                    CollectionAssert.AreEqual(joined, rows.Where(r => r.IsNew).Select(r => (int)r.Building).ToArray(), $"seed {seed} after shift {played}");
                    Assert.LessOrEqual(rows.Count(r => r.IsNew && r.NextAmps > 9f * next), 1, "at most one new 10 A building a shift");
                    foreach (NextShiftRow r in rows)
                    {
                        Assert.AreEqual(s.AmpsOf(r.Building) * next, r.NextAmps, 0.051f);
                        if (!r.IsNew)
                        {
                            Assert.AreEqual(s.AmpsOf(r.Building) * now, r.CurrentAmps, 0.051f);
                            Assert.IsTrue(r.Grows, "+4 % shows on every building that stays");
                        }
                    }
                }
            }
        }

        [Test]
        public void TheShippedNumbers_AreTheBriefs()
        {
            ShiftTuning t = UnityEngine.Resources.Load<ShiftTuning>("ShiftTuning");
            CollectionAssert.AreEqual(new[] { 4, 5, 6, 6, 7 }, t.BuildingsPerShift);
            CollectionAssert.AreEqual(new[] { 5f, 5f, 5f, 10f }, t.StartAmps, "shift 1 keeps the four buildings as built");
            Assert.AreEqual(75f, t.NewBuilding5AWeight);
            Assert.AreEqual(25f, t.NewBuilding10AWeight);
            Assert.AreEqual(1, t.MaxNewBigPerShift);
            Assert.AreEqual(5f, t.NewSmallAmps);
            Assert.AreEqual(10f, t.NewBigAmps);
            Assert.AreEqual(0.04f, t.RunDemandPerShift, 1e-6f, "+4 % a shift");
            Assert.AreEqual(2, t.RunExtraRequestEvery, "one more simultaneous request every second shift");
            Assert.AreEqual(30f, t.GrowthChipSeconds);
            var run = new RunModel(t.ToRunSettings());
            for (int s = 2; s <= 5; s++) { Assert.AreEqual(1.04f, run.DemandScale(s) / run.DemandScale(s - 1), 1e-5f, $"compounding into shift {s}"); }
        }

        private static StringTable Table(string locale)
        {
            string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
            return AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        [Test]
        public void TheGrowingStreetsStrings_AreInBothLanguages_WithTheSamePlaceholders()
        {
            StringTable en = Table("en"), ar = Table("ar");
            foreach (string key in BuildingsSetup.GrowingKeys.Concat(new[] { "tut.tip.newbuilding" }).Concat(StreetSetup.GrowingSigns.Select(s => s[0])))
            {
                string e = en.GetEntry(key)?.Value, a = ar.GetEntry(key)?.Value;
                Assert.IsFalse(string.IsNullOrWhiteSpace(e), $"en: {key}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(a), $"ar: {key}");
                Assert.IsTrue(Regex.IsMatch(a, "[؀-ۿ]"), $"ar: {key} is Arabic");
                string Holes(string v) => string.Join(",", Regex.Matches(v, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x));
                Assert.AreEqual(Holes(e), Holes(a), $"{key}: the same placeholders in both languages");
            }
            Assert.IsTrue(en.GetEntry("tut.tip.newbuilding").Value.Length > 40, "the new-building tip is the real tip, not the stub");
        }
    }
}
