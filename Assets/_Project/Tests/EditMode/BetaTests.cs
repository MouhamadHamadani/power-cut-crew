using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Buildings;
using PowerCutCrew.Core;
using PowerCutCrew.Economy;
using PowerCutCrew.Editor;
using PowerCutCrew.Generator;
using PowerCutCrew.Hazards;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Slice G: spills and fire, the extinguisher, the shift events, the five-shift run and its numbers, the credits and the version.</summary>
    public class BetaTests
    {
        private static HazardSettings S => HazardSettings.Defaults;
        private static readonly Vector2 FarGenerator = new Vector2(100f, 100f);

        // ---------- puddles and fire ----------

        [Test]
        public void SpilledFuelMakesAPuddle_NearbyFuelJoinsIt_AndItDriesUpAfterAMinute()
        {
            var m = new HazardModel(S);
            Puddle a = m.Spill(Vector2.zero, 4f);
            Assert.AreEqual(1, m.Puddles.Count);
            Assert.AreEqual(m.RadiusFor(4f), a.Radius, 0.0001f);
            Puddle b = m.Spill(new Vector2(0.5f, 0f), 4f);
            Assert.AreSame(a, b, "fuel next to a puddle joins it");
            Assert.Greater(a.Radius, m.RadiusFor(4f), "and it grows");
            m.Spill(new Vector2(6f, 0f), 2f);
            Assert.AreEqual(2, m.Puddles.Count);
            Assert.LessOrEqual(m.RadiusFor(1000f), S.MaxRadius);
            m.Tick(S.EvaporateSeconds - 1f, FarGenerator, 0f);
            Assert.AreEqual(2, m.Puddles.Count);
            HazardEvent e = m.Tick(2f, FarGenerator, 0f);
            Assert.AreEqual(0, m.Puddles.Count);
            Assert.IsTrue((e & HazardEvent.Evaporated) != 0);
        }

        [Test]
        public void ASparkLightsAPuddle_FireSpreadsToTheNextOne_AndBurnsOut()
        {
            var m = new HazardModel(S);
            Puddle a = m.Spill(Vector2.zero, 3f);
            Puddle b = m.Spill(new Vector2(a.Radius + S.MergeDistance + 0.2f, 0f), 3f);   // too far to join, close enough for the flames
            Assert.AreEqual(2, m.Puddles.Count, "two puddles side by side");
            Assert.IsFalse(m.Spark(new Vector2(10f, 0f)), "a spark far away does nothing");
            Assert.IsTrue(m.Spark(new Vector2(-a.Radius - 0.5f, 0f)));
            Assert.IsTrue(a.Burning);
            Assert.IsFalse(b.Burning, "not yet: fire needs a moment to walk over");
            HazardEvent e = m.Tick(S.SpreadDelay + 0.1f, FarGenerator, 0f);
            Assert.IsTrue((e & HazardEvent.Spread) != 0);
            Assert.IsTrue(b.Burning);
            Assert.AreEqual(2, m.FiresStarted);
            e = m.Tick(S.BurnSeconds, FarGenerator, 0f);
            Assert.IsTrue((e & HazardEvent.BurnedOut) != 0);
            Assert.AreEqual(0, m.Puddles.Count, "a burnt puddle is gone");
        }

        [Test]
        public void AnOverheatingGeneratorLightsThePuddleBesideIt_AndFireHeatsTheGenerator()
        {
            var m = new HazardModel(S);
            Vector2 gen = new Vector2(0f, 0f);
            m.Spill(new Vector2(1.2f, 0f), 2f);
            m.Tick(0.1f, gen, S.GeneratorIgniteHeat - 5f);
            Assert.AreEqual(0, m.BurningCount, "a warm generator does nothing");
            HazardEvent e = m.Tick(0.1f, gen, S.GeneratorIgniteHeat + 1f);
            Assert.IsTrue((e & HazardEvent.Ignited) != 0);
            Assert.AreEqual(S.GeneratorHeatPerSecond, m.GeneratorHeat(gen), 0.001f);
            Assert.AreEqual(0f, m.GeneratorHeat(new Vector2(20f, 0f)));
            Assert.IsTrue(m.FireNear(new Vector2(3f, 0f), 2f));

            var model = new GeneratorModel(GeneratorSettings.Defaults, 50f);
            model.ExternalHeatPerSecond = 2f;
            model.Tick(10f, 0f);
            Assert.AreEqual(10f, model.Heat, 0.01f, "fire heats a generator that is off (2 a second, minus cooling of 1)");
        }

        [Test]
        public void TheExtinguisherPutsAFireOut_InAboutOneAndAHalfSeconds_AndRunsDryAfterSix()
        {
            var m = new HazardModel(S);
            m.Spill(Vector2.zero, 3f);
            m.Spark(Vector2.zero);
            var charge = new ExtinguisherCharge(6f);
            float sprayed = 0f;
            bool hit = true;
            while (m.BurningCount > 0 && hit)
            {
                float dt = charge.Spray(0.1f);
                sprayed += dt;
                hit = m.Extinguish(new Vector2(0.5f, 0f), 1.3f, dt, out HazardEvent _);
            }
            Assert.AreEqual(0, m.BurningCount);
            Assert.AreEqual(S.ExtinguishSeconds, sprayed, 0.11f);
            Assert.AreEqual(1, m.FiresPutOut);
            Assert.AreEqual(0, m.Puddles.Count, "the puddle is gone under the foam");
            Assert.IsFalse(m.Extinguish(Vector2.zero, 1f, 0.1f, out _), "nothing left to spray");
            while (!charge.Empty) { charge.Spray(0.5f); }
            Assert.AreEqual(0f, charge.Spray(1f), "an empty one sprays nothing");
            charge.Refill();
            Assert.AreEqual(1f, charge.Fraction);
        }

        [Test]
        public void SpillingNeedsABadPourOrAHardLanding()
        {
            HazardTuning t = HazardTuning.Instance;
            Assert.AreEqual(1f, t.PourEfficiency(1f), "pouring from close by spills nothing");
            Assert.Less(t.PourEfficiency(t.PourCleanDistance * 2f), 0.5f);
            Assert.AreEqual(0f, t.ImpactSpill(2f, 35f, 35f), "a gentle landing spills nothing");
            Assert.AreEqual(0f, t.ImpactSpill(9f, 5f, 35f), "a nearly empty can spills nothing");
            Assert.Greater(t.ImpactSpill(9f, 35f, 35f), 0f, "a full can thrown hard does");
            Assert.AreEqual(0.6f, t.StumbleRange, 0.0001f);
            Assert.Greater(t.StumbleFactor, 0.1f, "nobody stops dead: they stumble");
        }

        [Test]
        public void ThePuddlesNeverPileUpForever()
        {
            var m = new HazardModel(S);
            for (int i = 0; i < 40; i++) { m.Spill(new Vector2(i * 4f, 0f), 1f); }
            Assert.AreEqual(S.MaxPuddles, m.Puddles.Count);
        }

        // ---------- events ----------

        [Test]
        public void TheFirstShiftHasNoEvent_NoEventComesTwiceInARow_AndTheSeedDecides()
        {
            var d = new ShiftEventDirector(ShiftEventSettings.Defaults, 42);
            Assert.AreEqual(ShiftEventKind.None, d.Pick(1, ShiftEventKind.None));
            var seen = new HashSet<ShiftEventKind>();
            ShiftEventKind last = ShiftEventKind.None;
            var sequence = new List<ShiftEventKind>();
            for (int shift = 2; shift < 200; shift++)
            {
                ShiftEventKind k = d.Pick(shift, last);
                Assert.AreNotEqual(ShiftEventKind.None, k);
                Assert.AreNotEqual(last, k, "never the same event twice in a row");
                seen.Add(k);
                sequence.Add(k);
                last = k;
            }
            Assert.AreEqual(3, seen.Count);
            var again = new ShiftEventDirector(ShiftEventSettings.Defaults, 42);
            last = ShiftEventKind.None;
            for (int i = 0; i < 20; i++) { ShiftEventKind k = again.Pick(i + 2, last); Assert.AreEqual(sequence[i], k, "same seed, same events"); last = k; }
            Assert.AreEqual(ShiftEventKind.Football, d.Pick(1, ShiftEventKind.None, ShiftEventKind.Football), "-event wins, even on the first shift");
        }

        [Test]
        public void AHeatwaveRaisesDemandAndSlowsCoolingForNinetySeconds()
        {
            var d = new ShiftEventDirector(ShiftEventSettings.Defaults, 1);
            d.Begin(ShiftEventKind.Heatwave, 600f, 30f);
            Assert.AreEqual(1f, d.DemandScale);
            EventStep step = default;
            for (int i = 0; i < 31; i++) { step = d.Tick(1f, 0f, 0f, 0f); if (step.Started) { break; } }
            Assert.IsTrue(step.Started);
            Assert.AreEqual(1.35f, d.DemandScale, 0.0001f);
            Assert.AreEqual(0.8f, d.CoolingScale, 0.0001f);
            for (int i = 0; i < 89; i++) { Assert.IsFalse(d.Tick(1f, 0f, 0f, 0f).Ended); }
            Assert.IsTrue(d.Tick(1.01f, 0f, 0f, 0f).Ended);
            Assert.AreEqual(1f, d.DemandScale);
            Assert.AreEqual(1f, d.CoolingScale);
        }

        [Test]
        public void AFootballFinalDoublesTheAnger_AndPaysABonusOnlyWhenTheStreetStayedLit()
        {
            foreach ((float powered, bool bonus) in new[] { (0.95f, true), (0.6f, false) })
            {
                var d = new ShiftEventDirector(ShiftEventSettings.Defaults, 1);
                d.Begin(ShiftEventKind.Football, 600f, 0f);
                Assert.IsTrue(d.Tick(1f, 0f, 0f, 0f).Started);
                Assert.IsTrue(d.EverybodyAsks);
                Assert.AreEqual(2f, d.AngerScale);
                EventStep last = default;
                for (int i = 0; i < 61 && !last.Ended; i++) { last = d.Tick(1f, 4f, 4f * powered, 2f); }
                Assert.IsTrue(last.Ended);
                if (bonus) { Assert.AreEqual(60f * 2f * 0.5f, last.Bonus, 2.5f, "half of what the final earned on top"); }
                else { Assert.AreEqual(0f, last.Bonus); }
                Assert.AreEqual(1f, d.AngerScale);
            }
        }

        [Test]
        public void TheRivalCrewWarnsFirst_ThenStrikesOnce()
        {
            var d = new ShiftEventDirector(ShiftEventSettings.Defaults, 1);
            d.Begin(ShiftEventKind.Sabotage, 600f, 10f);
            int strikes = 0;
            bool started = false;
            float startedAt = -1f, struckAt = -1f;
            for (int i = 1; i <= 40; i++)
            {
                EventStep s = d.Tick(1f, 0f, 0f, 0f);
                if (s.Started) { started = true; startedAt = i; }
                if (s.Strike) { strikes++; struckAt = i; }
            }
            Assert.IsTrue(started);
            Assert.AreEqual(1, strikes);
            Assert.AreEqual(ShiftEventSettings.Defaults.SabotageDelay, struckAt - startedAt, 1.01f, "the strike comes a few seconds after the warning");
        }

        [Test]
        public void AnEventAlwaysFitsInTheShift()
        {
            var d = new ShiftEventDirector(ShiftEventSettings.Defaults, 7);
            for (int i = 0; i < 100; i++)
            {
                d.Begin(ShiftEventKind.Heatwave, 150f);
                Assert.LessOrEqual(d.StartsAt + 90f, 150f, "a short shift still has room for the whole event");
                Assert.GreaterOrEqual(d.StartsAt, 1f);
            }
            Assert.AreEqual(ShiftEventKind.Sabotage, ShiftEventDirector.Parse("sabotage"));
            Assert.AreEqual(ShiftEventKind.None, ShiftEventDirector.Parse("wedding"));
        }

        [Test]
        public void TheFootballFinalMakesEveryBuildingAsk()
        {
            var m = new BuildingModel(BuildingSettings.Defaults, 5f, 3);
            m.Start();
            Assert.IsFalse(m.Requesting);
            Assert.IsTrue(m.ForceRequest(60f));
            Assert.IsTrue(m.Requesting);
            Assert.GreaterOrEqual(m.WindowLeft, 60f);
            m.DemandScale = 1.35f;
            Assert.AreEqual(5f * 1.35f, m.Amps, 0.0001f);
            m.FallScale = 2f;
            float before = m.Happiness;
            m.Tick(1f, false, true, out _);
            Assert.AreEqual(before - BuildingSettings.Defaults.HappinessFall * 2f, m.Happiness, 0.0001f);
        }

        // ---------- the run ----------

        [Test]
        public void ARunIsFiveShiftsThatGetHarder_AndAddsUpForTheEndScreen()
        {
            var run = new RunModel(RunSettings.Defaults);
            Assert.AreEqual(5, run.Length);
            Assert.AreEqual(1f, run.DemandScale(1), 0.0001f);
            Assert.AreEqual(1.1699f, run.DemandScale(5), 0.001f, "+4 % a shift, compounding");
            Assert.AreEqual(new[] { 0, 0, 1, 1, 2 }, new[] { run.ExtraRequests(1), run.ExtraRequests(2), run.ExtraRequests(3), run.ExtraRequests(4), run.ExtraRequests(5) },
                "one more building may ask at the same time every second shift");
            float[] uptime = { 40f, 75f, 20f, 60f, 55f };
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(i + 1, run.ShiftInRun);
                Assert.AreEqual(i == 4, run.Add(uptime[i], 100 * (i + 1), 3, 1, i % 2));
            }
            RunTotals t = run.Totals;
            Assert.IsTrue(run.Finished);
            Assert.AreEqual(1500, t.TotalMoney);
            Assert.AreEqual(50f, t.AverageUptime, 0.001f);
            Assert.AreEqual(15, t.BreakdownsFixed);
            Assert.AreEqual(5, t.CablesMelted);
            Assert.AreEqual(2, t.FiresPutOut);
            Assert.AreEqual(2, t.BestShift);
            Assert.AreEqual(3, t.WorstShift);
            run.Add(90f, 0, 0, 0, 0);
            Assert.AreEqual(1, run.Completed, "a shift after the end starts a new run");
        }

        /// <summary>The run against the upgrade economy: a five-shift run at the Average profile (540 a shift, +6 % per upgrade) does not finish the tree; the second run of the session does. Nothing needed changing.</summary>
        [Test]
        public void AFiveShiftRunLeavesUpgradesForTheNextRun()
        {
            var model = new UpgradeModel(UpgradeTuning.Instance.ToSettings());
            var wallet = new Wallet();
            int bought = 0;
            int finishedAt = 0;
            for (int shift = 1; shift <= 20 && finishedAt == 0; shift++)
            {
                wallet.Earn(540f * (1f + 0.06f * bought));
                while (true)
                {
                    int best = -1, price = int.MaxValue;
                    for (int id = 0; id < UpgradeId.Count; id++)
                    {
                        if (model.Check(id, wallet.Shown) == PurchaseResult.Ok && model.NextPrice(id) < price) { best = id; price = model.NextPrice(id); }
                    }
                    if (best < 0) { break; }
                    model.TryBuy(best, wallet);
                    bought++;
                }
                bool all = true;
                for (int id = 0; id < UpgradeId.Count; id++) { all &= model.IsMaxed(id); }
                if (all) { finishedAt = shift; }
                if (shift == 5) { TestContext.WriteLine($"after a run of 5 shifts: {bought} upgrades, wallet {wallet.Shown}"); Assert.Less(bought, 17, "a run alone does not buy everything"); }
            }
            TestContext.WriteLine($"the whole tree after {finishedAt} shifts");
            Assert.That(finishedAt, Is.InRange(6, 10), "the tree is done in the second run");
        }

        // ---------- credits, version, strings, prefabs ----------

        [Test]
        public void TheCreditsListEveryThirdPartyAssetOfTheLedger_AndThankTheFreeSources()
        {
            string list = BuildingsSetup.CreditsList();
            foreach (AssetLedger.Row row in AssetLedger.Load())
            {
                if (row.ThirdParty) { StringAssert.Contains(BuildingsSetup.CreditName(row.Name), list, row.Name); }
            }
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingsSetup.CreditsPath);
            Assert.AreEqual(list, System.Array.Find(panel.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true), t => t.name == "List").text, "the credits page is out of date: run BuildingsSetup.RunBeta");
            foreach (string locale in new[] { "en", "ar" })
            {
                string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
                string body = table.GetEntry("credits.body").Value;
                foreach (string thanks in new[] { "Kenney", "Quaternius", "Poly Haven", "ambientCG", "Blender" }) { StringAssert.Contains(thanks, body, locale); }
            }
            Assert.AreEqual("Kenney Impact Sounds 1.0", BuildingsSetup.CreditName("Kenney Impact Sounds 1.0 (52 of its clips: hits)"));
            Assert.AreEqual("Poly Haven \"Kloppenheim 02 (Pure Sky)\" HDRI", BuildingsSetup.CreditName("Poly Haven \"Kloppenheim 02 (Pure Sky)\" HDRI (1k)"));
        }

        [Test]
        public void TheVersionIsBeta01_InThePlayerSettingsToo()
        {
            Assert.AreEqual("Beta 0.2", BuildInfo.Version);
            Assert.AreEqual(BuildInfo.Version, PlayerSettings.bundleVersion, "the handshake compares Application.version");
        }

        [TestCase("en")]
        [TestCase("ar")]
        public void EveryBetaStringHasText(string locale)
        {
            string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
            var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
            var missing = new List<string>();
            foreach (string key in BuildingsSetup.BetaKeys)
            {
                StringTableEntry e = table.GetEntry(key);
                if (e == null || string.IsNullOrWhiteSpace(e.Value)) { missing.Add(key); }
            }
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void TheHazardPrefabsAndTheHudPiecesAreWired()
        {
            var catalog = Resources.Load<HazardCatalog>("HazardCatalog");
            Assert.IsNotNull(catalog.Manager.GetComponent<HazardNet>());
            GameObject ext = catalog.Extinguisher.gameObject;
            Assert.IsNotNull(ext.GetComponent<Extinguisher>());
            Assert.AreEqual(Extinguisher.Kind, ext.GetComponent<NetworkPhysicsItem>().Kind);
            Assert.IsTrue(ext.GetComponent<NetworkPhysicsItem>().IgnoredByWanderBots);
            var gen = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CoreLoop/Generator.prefab");
            Assert.IsNotNull(gen.GetComponentInChildren<ExtinguisherRefill>(true), "the refill hook by the crate");
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingsSetup.HudPath);
            var so = new SerializedObject(hud.GetComponent<ShiftHud>());
            foreach (string field in new[] { "_sumFires", "_eventBanner", "_eventChip", "_fireWarning", "_runLabel", "_runButton", "_runPanel", "_runAgain", "_runMenu" })
            {
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, field);
            }
            Assert.AreEqual(7, so.FindProperty("_runLines").arraySize);
            Assert.IsNotNull(hud.transform.Find("Canvas/LobbyLegend/Rows/IconBg8"), "the legend has the fire row");
            Assert.IsNotNull(hud.transform.Find("Canvas/ControlsCard/Legend/Text8"));
        }
    }
}
