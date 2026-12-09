using NUnit.Framework;
using PowerCutCrew.Core;
using PowerCutCrew.Shift;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Prompt 13: the flashlight battery and the growing street.</summary>
    public class FlashlightModelTests
    {
        [Test]
        public void ItDrainsInNinetySecondsOn_AndRechargesOneAndAHalfTimesSlowerOff()
        {
            var f = new FlashlightModel(FlashlightSettings.Defaults);
            Assert.IsTrue(f.Toggle());
            for (int i = 0; i < 450; i++) { f.Tick(0.1f, false); }   // 45 s
            Assert.AreEqual(0.5f, f.Charge, 0.01f);
            f.Toggle();
            for (int i = 0; i < 675; i++) { f.Tick(0.1f, false); }   // 67.5 s off: half of 135 s
            Assert.AreEqual(1f, f.Charge, 0.01f);
            Assert.AreEqual(135f, f.RechargeSeconds, 1e-3f);
        }

        [Test]
        public void ItFlickersBelowTwentyPercent()
        {
            var f = new FlashlightModel(FlashlightSettings.Defaults, 0.25f);
            f.Toggle();
            f.Tick(0.1f, false);
            Assert.IsFalse(f.Flickering);
            for (int i = 0; i < 100; i++) { f.Tick(0.1f, false); }
            Assert.Less(f.Charge, 0.2f);
            Assert.IsTrue(f.Flickering);
        }

        [Test]
        public void WhenItDies_ItCannotBeSwitchedOnForThreeSeconds()
        {
            var f = new FlashlightModel(FlashlightSettings.Defaults, 0.1f);
            Assert.IsTrue(f.Toggle());
            FlashlightEvent e = FlashlightEvent.None;
            for (int i = 0; i < 95; i++) { e |= f.Tick(0.1f, false); }   // 10 % of 90 s = 9 s, then half a second of lock
            Assert.IsTrue((e & FlashlightEvent.Died) != 0);
            Assert.IsFalse(f.On);
            Assert.IsTrue(f.Locked);
            Assert.IsFalse(f.Toggle(), "locked");
            for (int i = 0; i < 28; i++) { f.Tick(0.1f, false); }
            Assert.IsFalse(f.Locked);
            Assert.IsFalse(f.Toggle(), "the charge is still under the 10 % minimum? (3 s of recharge is 2 %)");
        }

        [Test]
        public void ItNeedsTenPercentToSwitchOn()
        {
            var f = new FlashlightModel(FlashlightSettings.Defaults, 0.09f);
            Assert.IsFalse(f.Toggle());
            for (int i = 0; i < 100; i++) { f.Tick(0.1f, false); }   // 10 s of recharge: +7.4 %
            Assert.IsTrue(f.Toggle());
        }

        [Test]
        public void BusyHandsSwitchItOff_AndItComesBackWhenTheyAreFree()
        {
            var f = new FlashlightModel(FlashlightSettings.Defaults);
            f.Toggle();
            FlashlightEvent e = f.Tick(0.1f, true);
            Assert.IsFalse(f.On);
            Assert.IsTrue((e & FlashlightEvent.Blocked) != 0);
            Assert.IsTrue(f.Wanted, "it remembers it was on");
            Assert.IsFalse(new FlashlightModel(FlashlightSettings.Defaults).Tick(0.1f, true) == FlashlightEvent.None, "the first busy tick is reported");
            e = f.Tick(0.1f, false);
            Assert.IsTrue(f.On);
            Assert.IsTrue((e & FlashlightEvent.Unblocked) != 0);
        }

        [Test]
        public void ItCannotBeSwitchedOnWhileTheHandsAreBusy()
        {
            var f = new FlashlightModel(FlashlightSettings.Defaults);
            f.Tick(0.1f, true);
            Assert.IsFalse(f.Toggle());
        }
    }

    public class BuildingScheduleTests
    {
        [Test]
        public void TheRunHasFourFiveSixSixSevenBuildings_AndTheFirstFourStayAsBuilt()
        {
            var s = new BuildingSchedule(ScheduleSettings.Defaults, 1, 7);
            CollectionAssert.AreEqual(new[] { 4, 5, 6, 6, 7 }, new[] { s.CountFor(1), s.CountFor(2), s.CountFor(3), s.CountFor(4), s.CountFor(5) });
            CollectionAssert.AreEqual(new[] { 5f, 5f, 5f, 10f }, new[] { s.AmpsOf(0), s.AmpsOf(1), s.AmpsOf(2), s.AmpsOf(3) });
        }

        [Test]
        public void NewBuildingsAreFiveOrTenAmps_AndAtMostOneBigNewcomerPerShift()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var s = new BuildingSchedule(ScheduleSettings.Defaults, seed, 7);
                for (int shift = 2; shift <= 5; shift++)
                {
                    int big = 0;
                    foreach (int b in s.NewIn(shift))
                    {
                        Assert.That(s.AmpsOf(b), Is.EqualTo(5f).Or.EqualTo(10f));
                        if (s.AmpsOf(b) == 10f) { big++; }
                    }
                    Assert.LessOrEqual(big, 1, $"seed {seed} shift {shift}");
                }
            }
        }

        [Test]
        public void TheWeightsAreAboutThreeToOne()
        {
            int big = 0, total = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var s = new BuildingSchedule(ScheduleSettings.Defaults, seed, 7);
                for (int b = 4; b < 7; b++) { total++; if (s.AmpsOf(b) == 10f) { big++; } }
            }
            Assert.AreEqual(0.25f, big / (float)total, 0.05f);
        }

        [Test]
        public void ASeedGivesTheSameStreet_AndLateShiftsClampToTheSlotsOfTheScene()
        {
            var a = new BuildingSchedule(ScheduleSettings.Defaults, 9, 7);
            var b = new BuildingSchedule(ScheduleSettings.Defaults, 9, 7);
            for (int i = 0; i < 7; i++) { Assert.AreEqual(a.AmpsOf(i), b.AmpsOf(i)); }
            var greybox = new BuildingSchedule(ScheduleSettings.Defaults, 9, 4);
            for (int shift = 1; shift <= 5; shift++) { Assert.AreEqual(4, greybox.CountFor(shift)); }
        }

        [Test]
        public void ThePreviewShowsOneDecimalGrowthAndNewBuildings()
        {
            var s = new BuildingSchedule(ScheduleSettings.Defaults, 1, 7);
            var rows = s.Preview(1, 1f, 1.04f);
            Assert.AreEqual(5, rows.Count);
            Assert.AreEqual("5.0", BuildingSchedule.FormatAmps(rows[0].CurrentAmps));
            Assert.AreEqual("5.2", BuildingSchedule.FormatAmps(rows[0].NextAmps));
            Assert.IsTrue(rows[0].Grows);
            Assert.IsFalse(rows[0].IsNew);
            Assert.IsTrue(rows[4].IsNew);
            Assert.IsFalse(rows[4].Grows);
            Assert.AreEqual("10.4", BuildingSchedule.FormatAmps(rows[3].NextAmps));
        }

        [Test]
        public void TheTenAmpBuildingReachesAboutElevenSevenByShiftFive_WithFourPercentGrowth()
        {
            var run = new RunModel(RunSettings.Defaults);
            Assert.AreEqual(1.1699f, run.DemandScale(5), 1e-3f);
            Assert.AreEqual(11.7f, 10f * run.DemandScale(5), 0.01f);
        }
    }
}
