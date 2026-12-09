using NUnit.Framework;
using PowerCutCrew.Shift;

namespace PowerCutCrew.Tests.EditMode
{
    public class TutorialModelTests
    {
        private static TutorialModel New(int seen = 0) => new TutorialModel(TutorialSettings.Defaults, seen);

        private static TutorialInputs Lobby() => new TutorialInputs { DistanceToGenerator = 20f };

        [Test]
        public void ItStartsWithTheClipboard_AndEveryStepAdvancesByItself()
        {
            var t = New();
            var i = Lobby();
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.StartShift, t.Step);

            i.ShiftStarted = i.ShiftRunning = true;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.Flashlight, t.Step);

            i.FlashlightOn = true;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.WalkToGenerator, t.Step);

            i.DistanceToGenerator = 2f;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.Fuel, t.Step);

            i.TankFuelFraction = 0.5f;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.PullCord, t.Step);

            i.GeneratorRunning = true;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.TakePlug, t.Step);

            i.PlugHeldOrPlugged = true;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.PlugIn, t.Step);

            i.AnyBuildingPowered = true;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.Watch, t.Step);
            t.Tick(6f, i);
            Assert.AreEqual(TutorialStep.Done, t.Step);
            Assert.IsTrue(t.Finished);
        }

        [Test]
        public void AStepThatIsAlreadyDoneIsSkipped_TheFuelStepWhenTheTankHasFuel()
        {
            var t = New();
            var i = Lobby();
            i.ShiftStarted = i.ShiftRunning = true;
            i.FlashlightOn = true;
            i.DistanceToGenerator = 1f;
            i.TankFuelFraction = 0.4f;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.PullCord, t.Step, "the tank has fuel: straight to the cord");
        }

        [Test]
        public void ALateJoinerJumpsToTheRightStep_ATeammateAlreadyStartedTheGenerator()
        {
            var t = New();
            var i = Lobby();
            i.ShiftStarted = i.ShiftRunning = true;
            i.GeneratorRunning = true;
            i.TankFuelFraction = 0.8f;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.TakePlug, t.Step);
            i.AnyBuildingPowered = true;
            t.Tick(0.1f, i);
            Assert.AreEqual(TutorialStep.Watch, t.Step);
        }

        [Test]
        public void ItNeverGoesBack()
        {
            var t = New();
            var i = Lobby();
            i.ShiftStarted = i.ShiftRunning = true;
            i.FlashlightOn = true;
            i.DistanceToGenerator = 1f;
            t.Tick(0.1f, i);
            TutorialStep reached = t.Step;
            i.FlashlightOn = false;
            i.DistanceToGenerator = 30f;
            t.Tick(0.1f, i);
            Assert.GreaterOrEqual(t.Step, reached, "walking away or switching the light off does not undo a step");
        }

        [Test]
        public void SkippingEndsEverything_TipsIncluded()
        {
            var t = New();
            t.Skip();
            var i = Lobby();
            i.ShiftRunning = i.ShiftStarted = true;
            i.FireActive = true;
            Assert.IsFalse(t.Tick(0.1f, i));
            Assert.IsNull(t.NextTip(i));
            Assert.IsTrue(t.Finished);
        }

        private static TutorialModel Finished()
        {
            var t = New();
            var i = Lobby();
            i.ShiftStarted = i.ShiftRunning = true;
            i.GeneratorRunning = true;
            i.AnyBuildingPowered = true;
            t.Tick(0.1f, i);
            t.Tick(7f, i);
            Assert.AreEqual(TutorialStep.Done, t.Step);
            return t;
        }

        [Test]
        public void TipsComeOnlyAfterTheSteps()
        {
            var t = New();
            var i = Lobby();
            i.ShiftStarted = i.ShiftRunning = true;
            i.SputterActive = true;
            t.Tick(0.1f, i);
            Assert.IsNull(t.NextTip(i));
        }

        [Test]
        public void EachTipShowsOnce_AndTheSeenSetIsSaved()
        {
            TutorialModel t = Finished();
            var i = Lobby();
            i.ShiftRunning = true;
            i.SputterActive = true;
            Assert.AreEqual(TutorialTip.Sputter, t.NextTip(i));
            t.MarkSeen(TutorialTip.Sputter);
            Assert.IsNull(t.NextTip(i), "once");
            i.BeltActive = true;
            Assert.AreEqual(TutorialTip.Belt, t.NextTip(i));

            TutorialModel again = New(t.SeenTips);   // a new session reads the saved set
            Assert.IsTrue(again.HasSeen(TutorialTip.Sputter));
            Assert.IsFalse(again.HasSeen(TutorialTip.Belt));
        }

        [Test]
        public void AllEightTipsHaveTheirOwnBit_AndTheirOwnKey()
        {
            var keys = new System.Collections.Generic.HashSet<string>();
            TutorialModel t = New();
            foreach (TutorialTip tip in System.Enum.GetValues(typeof(TutorialTip)))
            {
                Assert.IsFalse(t.HasSeen(tip));
                t.MarkSeen(tip);
                Assert.IsTrue(keys.Add(TutorialModel.TipKey(tip)));
            }
            Assert.AreEqual(255, t.SeenTips);
        }

        [Test]
        public void TheShopTipShowsInTheSummary()
        {
            TutorialModel t = Finished();
            var i = Lobby();
            i.ShopOpen = true;
            Assert.AreEqual(TutorialTip.Shop, t.NextTip(i));
        }

        [Test]
        public void FinishStepsGoesStraightToTheTips()
        {
            var t = New();
            t.FinishSteps();
            Assert.IsTrue(t.Finished);
            var i = Lobby();
            i.ShiftRunning = true;
            i.FireActive = true;
            Assert.AreEqual(TutorialTip.Fire, t.NextTip(i));
        }
    }
}
