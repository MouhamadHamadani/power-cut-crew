using NUnit.Framework;
using PowerCutCrew.Fuel;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Prompt 12, slice A: a can shows a fuel stream only while it is genuinely pouring (the orange ribbon fell from cans that were not).</summary>
    public class PourRuleTests
    {
        private const float Angle = 65f, Tilted = 100f;

        [Test]
        public void AHeldCanPouringIntoTheTankShowsAStream() => Assert.IsTrue(PourRule.ShowStream(PourTarget.Tank, Tilted, Angle, 10f, true, true));

        [Test]
        public void AHeldCanPouringBesideTheTankShowsAStream() => Assert.IsTrue(PourRule.ShowStream(PourTarget.Ground, Tilted, Angle, 10f, true, false));

        [Test]
        public void ACarriedCanShowsNothing() => Assert.IsFalse(PourRule.ShowStream(PourTarget.None, 0f, Angle, 10f, true, false));

        [Test]
        public void ACanHeldUpAtHeadHeightShowsNothing() => Assert.IsFalse(PourRule.ShowStream(PourTarget.None, 0f, Angle, 30f, true, false));

        [Test]
        public void ACanRestingOnItsSideShowsNothing() => Assert.IsFalse(PourRule.ShowStream(PourTarget.None, 90f, Angle, 10f, false, false));

        [Test]
        public void AThrownOrDroppedCanShowsNothing_EvenIfItSpillsWhenItLands() => Assert.IsFalse(PourRule.ShowStream(PourTarget.None, 0f, Angle, 10f, false, false));

        [Test]
        public void ACanStillTippingOverShowsNothingYet() => Assert.IsFalse(PourRule.ShowStream(PourTarget.Tank, 40f, Angle, 10f, true, true));

        [Test]
        public void AnEmptyCanShowsNothing() => Assert.IsFalse(PourRule.ShowStream(PourTarget.Tank, Tilted, Angle, 0f, true, true));

        [Test]
        public void RightAfterAPourTheStreamStopsWhileTheCanTipsBack()
        {
            // the host has stopped the pour: no stream, even though the can is still tipped
            Assert.IsFalse(PourRule.ShowStream(PourTarget.None, Tilted, Angle, 10f, true, false));
            float tilt = Tilted;
            for (int i = 0; i < 30; i++) { tilt = PourRule.Tilt(tilt, false, Tilted, 420f, 0.02f); }
            Assert.AreEqual(0f, tilt, 0.001f, "the can is upright again within a quarter second");
        }

        [Test]
        public void ACanTipsOverToThePourAngleBeforeFuelFlows()
        {
            float tilt = 0f;
            int frames = 0;
            while (!PourRule.ShowStream(PourTarget.Tank, tilt, Angle, 10f, true, true) && frames < 100)
            {
                tilt = PourRule.Tilt(tilt, true, Tilted, 420f, 0.02f);
                frames++;
            }
            Assert.That(frames, Is.InRange(5, 12), "it takes a moment to tip the can");
            for (int i = 0; i < 50; i++) { tilt = PourRule.Tilt(tilt, true, Tilted, 420f, 0.02f); }
            Assert.AreEqual(Tilted, tilt, 0.001f, "and it stops at the pour tilt");
        }
    }
}
