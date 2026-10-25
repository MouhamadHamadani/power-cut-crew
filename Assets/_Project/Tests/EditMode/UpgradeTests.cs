using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using PowerCutCrew.Cables;
using PowerCutCrew.Economy;
using PowerCutCrew.Generator;
using PowerCutCrew.Localization;
using RTLTMPro;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    public class WalletTests
    {
        [Test]
        public void MoneyComesInAndGoesOut_AndNeverGoesNegative()
        {
            var w = new Wallet();
            w.Earn(120.7f);
            Assert.AreEqual(120, w.Shown, "shown rounded down");
            Assert.IsTrue(w.TrySpend(100));
            Assert.AreEqual(20, w.Shown);
            Assert.IsFalse(w.TrySpend(21), "not enough: nothing happens");
            Assert.AreEqual(20, w.Shown);
            Assert.IsFalse(w.TrySpend(-5), "a negative price is not a refund");
            w.Earn(-50f);
            Assert.AreEqual(20, w.Shown, "negative earnings are ignored");
            w.Set(-3f);
            Assert.AreEqual(0, w.Shown);
            Assert.IsFalse(w.CanAfford(1));
            Assert.IsTrue(w.CanAfford(0));
        }

        [Test]
        public void AFractionOfAMoneyUnitIsKept()
        {
            var w = new Wallet();
            w.Earn(0.6f);
            w.Earn(0.6f);
            Assert.AreEqual(1, w.Shown, "two small payments add up");
            Assert.IsTrue(w.TrySpend(1));
            Assert.AreEqual(0, w.Shown);
        }
    }

    public class UpgradeModelTests
    {
        private static UpgradeModel Make() => new UpgradeModel(UpgradeSettings.Defaults);
        private static Wallet Rich(float amount = 100000f) { var w = new Wallet(); w.Set(amount); return w; }

        [Test]
        public void ItStartsAtTheStartValues()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(2, m.OutletCount);
            Assert.AreEqual(10f, m.RatedAmps);
            Assert.AreEqual(100f, m.TankCapacity);
            Assert.AreEqual(1f, m.CoolingFactor, 1e-4f);
            for (int o = 0; o < 4; o++) { Assert.AreEqual(5f, m.CableAmps(o), $"cable {o} starts white 5 A"); Assert.AreEqual(0, m.CableTier(o)); }
        }

        [Test]
        public void EveryUpgradeGoesUpTheLevelsWithTheListedPricesAndNumbers()
        {
            UpgradeModel m = Make();
            Wallet w = Rich(0f);
            w.Set(250f + 500f + 300f + 700f + 120f + 250f + 200f + 400f + 150f + 400f);
            int before = w.Shown;
            Assert.AreEqual(PurchaseResult.Ok, m.TryBuy(UpgradeId.Outlets, w));
            Assert.AreEqual(3, m.OutletCount);
            Assert.AreEqual(PurchaseResult.Ok, m.TryBuy(UpgradeId.Outlets, w));
            Assert.AreEqual(4, m.OutletCount);
            m.TryBuy(UpgradeId.Rating, w);
            Assert.AreEqual(15f, m.RatedAmps);
            m.TryBuy(UpgradeId.Rating, w);
            Assert.AreEqual(25f, m.RatedAmps);
            m.TryBuy(UpgradeId.Tank, w);
            Assert.AreEqual(150f, m.TankCapacity);
            m.TryBuy(UpgradeId.Tank, w);
            Assert.AreEqual(220f, m.TankCapacity);
            m.TryBuy(UpgradeId.Fan, w);
            Assert.AreEqual(1.25f, m.CoolingFactor, 1e-4f);
            m.TryBuy(UpgradeId.Fan, w);
            Assert.AreEqual(1.5f, m.CoolingFactor, 1e-4f, "+25 % per level");
            m.TryBuy(UpgradeId.Cable0, w);
            Assert.AreEqual(10f, m.CableAmps(0), "white to orange");
            m.TryBuy(UpgradeId.Cable0, w);
            Assert.AreEqual(20f, m.CableAmps(0), "orange to black");
            Assert.AreEqual(5f, m.CableAmps(1), "each cable is upgraded on its own");
            Assert.AreEqual(2, m.CableTier(0));
            Assert.AreEqual(before - (250 + 500 + 300 + 700 + 120 + 250 + 200 + 400 + 150 + 400), w.Shown, "every price was taken");
        }

        [Test]
        public void ThePricesAreTheNextStepOnly_AndMinusOneWhenMaxed()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(250, m.NextPrice(UpgradeId.Outlets));
            m.SetLevel(UpgradeId.Outlets, 1);
            Assert.AreEqual(500, m.NextPrice(UpgradeId.Outlets));
            m.SetLevel(UpgradeId.Outlets, 2);
            Assert.AreEqual(-1, m.NextPrice(UpgradeId.Outlets));
            Assert.IsTrue(m.IsMaxed(UpgradeId.Outlets));
            Assert.AreEqual(150, m.NextPrice(UpgradeId.Cable0));
            Assert.AreEqual(-1, m.NextPrice(99));
        }

        [Test]
        public void MaxLevelNotEnoughMoneyAndUnknownAreRefused_AndChangeNothing()
        {
            UpgradeModel m = Make();
            var poor = new Wallet();
            poor.Set(249f);
            Assert.AreEqual(PurchaseResult.NotEnoughMoney, m.TryBuy(UpgradeId.Outlets, poor));
            Assert.AreEqual(249, poor.Shown);
            Assert.AreEqual(2, m.OutletCount);
            Assert.AreEqual(PurchaseResult.Unknown, m.TryBuy(42, Rich()));
            m.SetLevel(UpgradeId.Tank, 2);
            Wallet rich = Rich(1000f);
            Assert.AreEqual(PurchaseResult.MaxLevel, m.TryBuy(UpgradeId.Tank, rich));
            Assert.AreEqual(1000, rich.Shown, "a refused purchase costs nothing");
            Assert.AreEqual(250, 250 * (poor.Shown / 250 + 1), "arithmetic of the test itself");
        }

        [Test]
        public void ACableNeedsItsOutlet()
        {
            UpgradeModel m = Make();
            Wallet w = Rich();
            Assert.AreEqual(PurchaseResult.Ok, m.TryBuy(UpgradeId.Cable0, w));
            Assert.AreEqual(PurchaseResult.Ok, m.TryBuy(UpgradeId.Cable0 + 1, w));
            Assert.AreEqual(PurchaseResult.Locked, m.TryBuy(UpgradeId.Cable0 + 2, w), "outlet 3 is still covered");
            Assert.AreEqual(PurchaseResult.Locked, m.TryBuy(UpgradeId.Cable0 + 3, w));
            Assert.AreEqual(0, m.Level(UpgradeId.Cable0 + 2));
            m.TryBuy(UpgradeId.Outlets, w);
            Assert.AreEqual(PurchaseResult.Ok, m.TryBuy(UpgradeId.Cable0 + 2, w));
            Assert.AreEqual(PurchaseResult.Locked, m.TryBuy(UpgradeId.Cable0 + 3, w));
            m.TryBuy(UpgradeId.Outlets, w);
            Assert.AreEqual(PurchaseResult.Ok, m.TryBuy(UpgradeId.Cable0 + 3, w));
        }

        [Test]
        public void ThePriceIsTakenExactlyOnce_AndTheWholeTreeCostsWhatTheTableSays()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(250 + 500 + 300 + 700 + 120 + 250 + 200 + 400 + 4 * (150 + 400), m.TotalCost());
        }

        [Test]
        public void StartTierMovesEveryCable()
        {
            UpgradeSettings s = UpgradeSettings.Defaults;
            s.StartTier = 1;
            var m = new UpgradeModel(s);
            Assert.AreEqual(10f, m.CableAmps(0), "orange from the start");
            Assert.AreEqual(1, m.CableTier(2));
            m.SetLevel(UpgradeId.Cable0, 1);
            Assert.AreEqual(20f, m.CableAmps(0));
            m.SetLevel(UpgradeId.Cable0, 2);
            Assert.AreEqual(20f, m.CableAmps(0), "the top tier is the top tier");
        }

        [Test]
        public void SetLevelClampsAndResetStartsOver()
        {
            UpgradeModel m = Make();
            m.SetLevel(UpgradeId.Rating, 9);
            Assert.AreEqual(2, m.Level(UpgradeId.Rating));
            m.SetLevel(UpgradeId.Rating, -4);
            Assert.AreEqual(0, m.Level(UpgradeId.Rating));
            m.SetLevel(77, 1);
            m.SetLevel(UpgradeId.Fan, 2);
            m.Reset();
            Assert.AreEqual(0, m.Level(UpgradeId.Fan));
            Assert.AreEqual(10f, m.RatedAmps);
        }

        [Test]
        public void ValueAtGivesTheNumbersTheShopShows()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(2f, m.ValueAt(UpgradeId.Outlets, 0));
            Assert.AreEqual(3f, m.ValueAt(UpgradeId.Outlets, 1));
            Assert.AreEqual(25f, m.ValueAt(UpgradeId.Rating, 2));
            Assert.AreEqual(150f, m.ValueAt(UpgradeId.Tank, 1));
            Assert.AreEqual(150f, m.ValueAt(UpgradeId.Fan, 2), 1e-3f);
            Assert.AreEqual(100f, m.ValueAt(UpgradeId.Fan, 0), 1e-3f);
            Assert.AreEqual(20f, m.ValueAt(UpgradeId.Cable0 + 3, 2));
            Assert.AreEqual(20f, m.ValueAt(UpgradeId.Cable0, 7), "past the end stays at the end");
        }

        [Test]
        public void TheIdsParseByNameForTheLaunchArgument()
        {
            Assert.AreEqual(UpgradeId.Rating, UpgradeId.Parse("Rating"));
            Assert.AreEqual(UpgradeId.Cable0 + 3, UpgradeId.Parse("cable3"));
            Assert.AreEqual(-1, UpgradeId.Parse("nope"));
            for (int id = 0; id < UpgradeId.Count; id++) { Assert.AreEqual(id, UpgradeId.Parse(UpgradeId.Name(id))); }
        }
    }

    public class UpgradeApplicationTests
    {
        [Test]
        public void ABiggerTankAHigherRatingAndABetterFanReachTheGenerator()
        {
            var g = new GeneratorModel(GeneratorSettings.Defaults, 90f);
            g.Pull(0.0);
            g.Tune(220f, 25f, 1.5f);
            Assert.AreEqual(220f, g.Capacity);
            Assert.AreEqual(25f, g.RatedAmps);
            Assert.AreEqual(130f, g.TankSpace, 1e-3f);
            Assert.AreEqual(90f, g.Fuel, 1e-3f, "the fuel stays");
            // 15 A is an overload for 10 A and nothing for 25 A
            var hot = new GeneratorModel(GeneratorSettings.Defaults, 90f);
            hot.Pull(0.0);
            var rated = new GeneratorModel(GeneratorSettings.Defaults, 90f);
            rated.Pull(0.0);
            rated.Tune(100f, 25f, 1f);
            for (int i = 0; i < 20; i++) { hot.Tick(0.5f, 15f); rated.Tick(0.5f, 15f); }
            Assert.Greater(hot.Heat, 20f);
            Assert.AreEqual(0f, rated.Heat, "inside its new rating");
        }

        [Test]
        public void TheFanCoolsFaster_FromTheBaseCoolingNotFromTheLastFactor()
        {
            GeneratorModel Warm()
            {
                var g = new GeneratorModel(GeneratorSettings.Defaults, 90f);
                g.Pull(0.0);
                for (int i = 0; i < 30; i++) { g.Tick(0.5f, 14f); }
                return g;
            }
            GeneratorModel plain = Warm(), fan = Warm();
            Assert.AreEqual(plain.Heat, fan.Heat, 1e-3f);
            fan.Tune(100f, 10f, 1.5f);
            fan.Tune(100f, 10f, 1.5f);   // twice: the factor is not compounded
            float start = plain.Heat;
            plain.Tick(2f, 0f);
            fan.Tick(2f, 0f);
            Assert.AreEqual(start - 4f, plain.Heat, 1e-3f, "2 per second");
            Assert.AreEqual(start - 6f, fan.Heat, 1e-3f, "3 per second with a +50 % fan");
        }

        [Test]
        public void TheOpenOutletsLimitHowManyCablesCanBeBrokenOrPlugged()
        {
            // the breaker picks among the open outlets only
            var d = new PowerCutCrew.Breakdowns.BreakdownDirector(PowerCutCrew.Breakdowns.BreakdownSettings.Defaults, 4);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(d.PickOutlet(null, 2), Is.InRange(0, 1));
                Assert.That(d.PickOutlet(new int[0], 3), Is.InRange(0, 2));
            }
        }
    }

    public class CableHeatTests
    {
        private static readonly CableHeatSettings S = CableHeatSettings.Defaults;

        private static float Melt(float ratio)
        {
            var m = new CableHeatModel(S);
            float t = 0f;
            while (!m.Tick(0.1f, ratio * 10f, 10f) && t < 600f) { t += 0.1f; }
            return t;
        }

        [Test]
        public void ALoadAtOrBelowTheRatingNeverHeatsTheCable()
        {
            var m = new CableHeatModel(S);
            for (int i = 0; i < 6000; i++) { Assert.IsFalse(m.Tick(0.1f, 5f, 5f)); }
            Assert.AreEqual(0f, m.Heat);
            for (int i = 0; i < 100; i++) { m.Tick(0.1f, 2f, 5f); }
            Assert.AreEqual(0f, m.Heat);
        }

        [Test]
        public void TimeToMelt_TableForTheTuning()
        {
            var sb = new StringBuilder("time to melt a cold cable:");
            foreach (float ratio in new[] { 1.05f, 1.1f, 1.25f, 1.5f, 2f, 3f })
            {
                sb.Append($"\n  {ratio:0.00}x its rating: {CableHeatModel.SecondsToMelt(S, ratio):F1} s (simulated {Melt(ratio):F1} s)");
            }
            Debug.Log("[CableHeatTests] " + sb);
            Assert.That(CableHeatModel.SecondsToMelt(S, 1.1f), Is.InRange(55f, 80f), "1.1x melts in about a minute");
            Assert.That(CableHeatModel.SecondsToMelt(S, 1.5f), Is.InRange(18f, 26f), "1.5x in about 20 s");
            Assert.That(CableHeatModel.SecondsToMelt(S, 2f), Is.InRange(9f, 14f), "2x in about 10 s");
            Assert.AreEqual(CableHeatModel.SecondsToMelt(S, 2f), Melt(2f), 0.3f, "the simulation agrees with the formula");
            Assert.AreEqual(CableHeatModel.SecondsToMelt(S, 1.5f), Melt(1.5f), 0.3f);
            Assert.IsTrue(float.IsInfinity(CableHeatModel.SecondsToMelt(S, 1f)));
            Assert.Greater(CableHeatModel.SecondsToMelt(S, 1.5f), 20f, "a 20 s demand spike on a full cable does not quite melt it");
        }

        [Test]
        public void ItMeltsOnceAtTheMeltHeat_AndAMeltedCableStaysMelted()
        {
            var m = new CableHeatModel(S);
            int melts = 0;
            for (int i = 0; i < 3000; i++) { if (m.Tick(0.1f, 40f, 10f)) { melts++; } }
            Assert.AreEqual(1, melts);
            Assert.IsTrue(m.Melted);
            Assert.AreEqual(100f, m.Heat);
            Assert.IsFalse(m.Tick(0.1f, 40f, 10f));
        }

        [Test]
        public void AnUnpluggedOrUnpoweredCableCoolsAtTheNormalRate()
        {
            var m = new CableHeatModel(S);
            for (int i = 0; i < 100; i++) { m.Tick(0.1f, 15f, 10f); }   // 10 s at 1.5x
            float hot = m.Heat;
            Assert.AreEqual(10f * (0.6f + 0.5f * 7.8f), hot, 0.5f);
            for (int i = 0; i < 50; i++) { m.Tick(0.1f, 0f, 10f); }     // 5 s with nothing on it
            Assert.AreEqual(hot - 20f, m.Heat, 0.2f, "4 per second");
            for (int i = 0; i < 500; i++) { m.Tick(0.1f, 0f, 10f); }
            Assert.AreEqual(0f, m.Heat, "never below zero");
        }

        [Test]
        public void ABiggerCableTakesTheSameLoad()
        {
            var thin = new CableHeatModel(S);
            var thick = new CableHeatModel(S);
            for (int i = 0; i < 300; i++) { thin.Tick(0.1f, 10f, 5f); thick.Tick(0.1f, 10f, 10f); }
            Assert.IsTrue(thin.Melted, "a 10 A building on a white 5 A cable melts it");
            Assert.AreEqual(0f, thick.Heat, "the orange cable carries it");
        }

        [Test]
        public void TheWarningStagesFollowTheHeat()
        {
            Assert.AreEqual(CableHeatStage.Cool, CableHeatModel.StageOf(S, 39.9f));
            Assert.AreEqual(CableHeatStage.Warm, CableHeatModel.StageOf(S, 40f));
            Assert.AreEqual(CableHeatStage.Glowing, CableHeatModel.StageOf(S, 70f));
            Assert.AreEqual(CableHeatStage.Smoking, CableHeatModel.StageOf(S, 90f));
            Assert.AreEqual(CableHeatStage.Smoking, CableHeatModel.StageOf(S, 100f));
        }

        [Test]
        public void ResetStartsACoolCable_AndMeltingIsTheSnapPath()
        {
            var cable = new CableModel(CableSettings.Defaults);
            Assert.IsFalse(cable.Melt(), "only a plugged cable melts");
            cable.Grab();
            Assert.IsFalse(cable.Melt());
            cable.PlugIn(3);
            Assert.IsTrue(cable.Melt());
            Assert.AreEqual(CableState.Snapped, cable.State);
            Assert.IsTrue(cable.IsBroken);
            CableEvent ready = CableEvent.None;
            for (int i = 0; i < 100 && ready != CableEvent.ReelReady; i++) { ready = cable.Tick(0.1f, 0f); }
            Assert.AreEqual(CableEvent.ReelReady, ready, "the usual respawn timers run");
            var heat = new CableHeatModel(S);
            for (int i = 0; i < 2000; i++) { heat.Tick(0.1f, 30f, 5f); }
            heat.Reset();
            Assert.AreEqual(0f, heat.Heat);
            Assert.IsFalse(heat.Melted);
        }
    }

    public class EconomySimulationTests
    {
        /// <summary>
        /// The economy by numbers. A shift pays about what the bots earn today (570); every upgrade makes the next shift pay a bit more (more buildings served, fewer dark minutes):
        /// +6 % of the base per upgrade bought. The player buys the cheapest thing he can afford, then the cheapest again (cables only after their outlet).
        /// </summary>
        private static List<string> Run(out int shiftsToFinish, out int boughtAfterFirst, float baseIncome = 570f, float perUpgrade = 0.06f, UpgradeSettings? settings = null)
        {
            var model = new UpgradeModel(settings ?? UpgradeSettings.Defaults);
            var wallet = new Wallet();
            var lines = new List<string> { "shift | income | wallet before | bought | wallet after" };
            int bought = 0;
            boughtAfterFirst = 0;
            shiftsToFinish = 0;
            for (int shift = 1; shift <= 20; shift++)
            {
                float income = baseIncome * (1f + perUpgrade * bought);
                wallet.Earn(income);
                int before = wallet.Shown;
                var names = new StringBuilder();
                int now = 0;
                while (true)
                {
                    int best = -1, bestPrice = int.MaxValue;
                    for (int id = 0; id < UpgradeId.Count; id++)
                    {
                        if (model.Check(id, wallet.Shown) == PurchaseResult.Ok && model.NextPrice(id) < bestPrice) { best = id; bestPrice = model.NextPrice(id); }
                    }
                    if (best < 0) { break; }
                    model.TryBuy(best, wallet);
                    names.Append(UpgradeId.Name(best)).Append(model.Level(best)).Append(' ');
                    bought++;
                    now++;
                }
                if (shift == 1) { boughtAfterFirst = now; }
                lines.Add($"{shift,5} | {income,6:F0} | {before,13} | {(now == 0 ? "-" : names.ToString().Trim())} | {wallet.Shown}");
                bool all = true;
                for (int id = 0; id < UpgradeId.Count; id++) { all &= model.IsMaxed(id); }
                if (all) { shiftsToFinish = shift; break; }
            }
            return lines;
        }

        // Income per 600 s shift at full uptime is about 900. BotMeasured is the mean of the three 08 U1 shifts (156, 431, 154); Average is 60 % uptime, Good 85 %.
        private const float FullUptimeIncome = 900f;
        private static readonly (string name, float income)[] Profiles = { ("BotMeasured", 247f), ("Average (60 %)", FullUptimeIncome * 0.60f), ("Good (85 %)", FullUptimeIncome * 0.85f) };

        private static UpgradeSettings Shipped => UpgradeTuning.Instance.ToSettings();

        [Test]
        public void ShiftsToTheFullTree_PerIncomeProfile_AverageTakesAboutEight()
        {
            var report = new StringBuilder("shifts to the full tree (shipped prices, start tier " + Shipped.StartTier + ")" + System.Environment.NewLine);
            int averageFinish = 0;
            foreach ((string name, float income) in Profiles)
            {
                Run(out int finish, out int _, income, 0.06f, Shipped);
                report.AppendLine($"{name,-16} income {income,5:F0} per shift -> {(finish == 0 ? ">20" : finish.ToString())} shifts");
                if (name.StartsWith("Average")) { averageFinish = finish; }
            }
            Debug.Log("[EconomySimulationTests] " + report);
            Assert.That(averageFinish, Is.InRange(7, 9), "about 8 shifts at 60 % uptime");
        }

        [Test]
        public void AfterTheFirstShiftThePlayerAffords1To2Upgrades_AndTheFullTreeTakesAbout6To8Shifts()
        {
            List<string> table = Run(out int finish, out int afterFirst, 570f, 0.06f, Shipped);
            Debug.Log("[EconomySimulationTests] cheapest-first player, 570 + 6 % per upgrade\n" + string.Join("\n", table));
            Assert.That(afterFirst, Is.InRange(1, 3), "what a first shift buys");
            Assert.That(finish, Is.InRange(6, 9), "the shift on which the last upgrade is bought");
        }

        [Test]
        public void ABadShiftStillBuysSomething_AndAGreatOneDoesNotBuyEverythingAtOnce()
        {
            Run(out int _, out int poor, 250f, 0.06f, Shipped);
            Assert.GreaterOrEqual(poor, 1, "250 buys the tank");
            Run(out int finish, out int rich, 1200f, 0.06f, Shipped);
            Assert.Less(rich, 8, "not the whole tree in one go");
            Assert.GreaterOrEqual(finish, 3, "and not in two shifts either");
        }

        [Test]
        public void AllMoneyIsAccountedFor()
        {
            var model = new UpgradeModel(UpgradeSettings.Defaults);
            var wallet = new Wallet();
            wallet.Set(100000f);
            int spent = 0;
            for (int pass = 0; pass < 4; pass++)
            {
                for (int id = 0; id < UpgradeId.Count; id++)
                {
                    int price = model.NextPrice(id);
                    if (model.TryBuy(id, wallet) == PurchaseResult.Ok) { spent += price; }
                }
            }
            Assert.AreEqual(model.TotalCost(), spent);
            Assert.AreEqual(100000 - model.TotalCost(), wallet.Shown);
        }
    }

    public class BotShopPolicyTests
    {
        private static UpgradeModel Make() => new UpgradeModel(UpgradeSettings.Defaults);

        [Test]
        public void ACableThatMeltedIsUpgradedFirst()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(UpgradeId.Cable0 + 1, BotShopPolicy.Choose(m, 1000, new[] { 0, 2, 0, 0 }, new float[4]));
        }

        [Test]
        public void TheMostOverloadedCableComesNext_IfNothingMelted()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(UpgradeId.Cable0, BotShopPolicy.Choose(m, 1000, new int[4], new[] { 2f, 1.2f, 0f, 0f }));
            Assert.AreEqual(UpgradeId.Rating, BotShopPolicy.Choose(m, 1000, new int[4], new[] { 1f, 1.02f, 0f, 0f }), "a full cable is not overloaded");
        }

        [Test]
        public void WithoutTroubleItBuysTheRatingThenTheTankThenTheOutlets()
        {
            UpgradeModel m = Make();
            var w = new Wallet();
            w.Set(100000f);
            var order = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                int pick = BotShopPolicy.Choose(m, w.Shown, new int[4], new float[4]);
                order.Add(pick);
                m.TryBuy(pick, w);
            }
            CollectionAssert.AreEqual(new[] { UpgradeId.Rating, UpgradeId.Rating, UpgradeId.Tank, UpgradeId.Tank, UpgradeId.Outlets, UpgradeId.Outlets }, order);
        }

        [Test]
        public void ItBuysNothingItCannotAfford_OrWhenThereIsNothingLeft()
        {
            UpgradeModel m = Make();
            Assert.AreEqual(-1, BotShopPolicy.Choose(m, 100, new int[4], new float[4]));
            Assert.AreEqual(-1, BotShopPolicy.Choose(m, 119, new int[4], new float[4]));
            Assert.AreEqual(UpgradeId.Tank, BotShopPolicy.Choose(m, 120, new int[4], new float[4]));
            for (int id = 0; id < UpgradeId.Count; id++) { m.SetLevel(id, 2); }
            Assert.AreEqual(-1, BotShopPolicy.Choose(m, 100000, new int[4], new float[4]));
        }

        [Test]
        public void ACoveredOutletsCableIsNotChosen()
        {
            UpgradeModel m = Make();
            Assert.AreNotEqual(UpgradeId.Cable0 + 3, BotShopPolicy.Choose(m, 1000, new[] { 0, 0, 0, 5 }, new float[4]), "outlet 4 is not open");
        }
    }

    public class ArabicShopNumbersTests
    {
        private static string Drawn(string logical)
        {
            var output = new FastStringBuilder(RTLSupport.DefaultBufferSize);
            RTLSupport.FixRTL(logical, output, true, true, false);
            var chars = output.ToString().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] >= '٠' && chars[i] <= '٩') { chars[i] = (char)('0' + (chars[i] - '٠')); }
                else if (chars[i] >= '۰' && chars[i] <= '۹') { chars[i] = (char)('0' + (chars[i] - '۰')); }
            }
            return new string(chars);
        }

        [Test]
        public void ThePriceAndTheWalletAreDrawnInReadingOrder()
        {
            Assert.IsTrue(Drawn(ArabicNumbers.ForRtl(string.Format("اشترِ بـ {0} $", 700))).Contains("700"));
            Assert.IsTrue(Drawn(ArabicNumbers.ForRtl(string.Format("المحفظة: {0} $", 1250))).Contains("1250"));
        }

        [Test]
        public void AnAmpsChangeReadsFromTheOldValueToTheNewOne()
        {
            // «{1} ← {0} أمبير»: the numbers around the arrow stay one left-to-right run, so the new value is written first to read "15 ← 10" with the arrow pointing at the new one
            string logical = ArabicNumbers.ForRtl(string.Format("{1} ← {0} أمبير", "10", "15"));
            string drawn = Drawn(logical);
            int old = drawn.IndexOf("10", System.StringComparison.Ordinal), now = drawn.IndexOf("15", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(old, 0, drawn);
            Assert.GreaterOrEqual(now, 0, drawn);
            Assert.Greater(old, now, "10 is to the right of 15");
        }

        [Test]
        public void ADecimalPercentKeepsItsDigitsInOrder()
        {
            string drawn = Drawn(ArabicNumbers.ForRtl(string.Format("تبريد {0}%", "37.5")));
            Assert.IsTrue(drawn.Contains("37٫5٪"), drawn);
        }
    }
}
