using NUnit.Framework;
using PowerCutCrew.Shift;

namespace PowerCutCrew.Tests.EditMode
{
    public class PacingTests
    {
        private static PacingInputs Quiet(float shiftSeconds, int shift = 1) => new PacingInputs
        {
            Running = true, ShiftSeconds = shiftSeconds, ShiftInRun = shift, CanBump = true, CanLeak = true, CanOpenWindow = true, CanBreakdown = true,
        };

        private static PacingAction RunQuiet(PacingDirector d, float from, float seconds, int shift = 1, float dt = 0.5f)
        {
            PacingAction last = PacingAction.None;
            for (float t = 0f; t < seconds; t += dt)
            {
                PacingAction a = d.Tick(dt, Quiet(from + t + dt, shift));
                if (a != PacingAction.None) { last = a; }
            }
            return last;
        }

        [Test]
        public void NothingHappensBeforeTheQuietTime_OnShiftOne()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1);
            Assert.AreEqual(PacingAction.None, RunQuiet(d, 0f, 34f));
            Assert.AreEqual(0, d.Events);
        }

        [Test]
        public void AfterThirtyFiveQuietSeconds_OneMinorProblemStarts()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1);
            Assert.AreNotEqual(PacingAction.None, RunQuiet(d, 0f, 36f));
            Assert.AreEqual(1, d.Events);
        }

        [Test]
        public void FromShiftTwoTheQuietTimeIsShorter()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1);
            Assert.AreNotEqual(PacingAction.None, RunQuiet(d, 0f, 24f, shift: 2));
        }

        [Test]
        public void NothingInTheGracePeriod()
        {
            PacingSettings s = PacingSettings.Defaults;
            s.QuietSecondsLater = 5f;
            var d = new PacingDirector(s, 1);
            Assert.AreEqual(PacingAction.None, RunQuiet(d, 0f, 19f, shift: 2), "5 s of quiet, but the shift is only 19 s old");
        }

        [Test]
        public void AtLeastTheMinimumGapBetweenTwoEvents()
        {
            PacingSettings s = PacingSettings.Defaults;
            s.QuietSecondsLater = 3f;
            var d = new PacingDirector(s, 1);
            float last = -100f;
            int events = 0;
            for (float t = 0f; t < 200f; t += 0.5f)
            {
                if (d.Tick(0.5f, Quiet(t, 2)) != PacingAction.None)
                {
                    Assert.GreaterOrEqual(t - last, s.MinGapSeconds - 1e-3f, "gap at " + t);
                    last = t;
                    events++;
                }
            }
            Assert.Greater(events, 5);
        }

        [Test]
        public void AnythingGoingOnResetsTheQuiet_AndLongestQuietIsKept()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1);
            RunQuiet(d, 0f, 30f);
            Assert.AreEqual(30f, d.LongestQuiet, 0.6f);
            PacingInputs busy = Quiet(31f);
            busy.UnmetRequest = true;
            d.Tick(0.5f, busy);
            Assert.AreEqual(0f, d.Quiet, 1e-4f);
            Assert.AreEqual(30f, d.LongestQuiet, 0.6f, "the longest stretch stays");
            foreach (var flag in new[] { "BreakdownActive", "HazardActive", "AngryBuilding" })
            {
                object boxed = Quiet(31f);
                typeof(PacingInputs).GetField(flag).SetValue(boxed, true);
                RunQuiet(d, 31f, 10f);
                d.Tick(0.5f, (PacingInputs)boxed);
                Assert.AreEqual(0f, d.Quiet, 1e-4f, flag);
            }
        }

        [Test]
        public void ItOnlyPicksWhatIsPossible()
        {
            PacingSettings s = PacingSettings.Defaults;
            s.QuietSecondsLater = 1f; s.MinGapSeconds = 1f;
            var d = new PacingDirector(s, 7);
            for (float t = 21f; t < 400f; t += 0.5f)
            {
                PacingInputs i = Quiet(t, 2);
                i.CanBump = i.CanLeak = i.CanBreakdown = false;   // only an early window is possible
                PacingAction a = d.Tick(0.5f, i);
                Assert.That(a, Is.EqualTo(PacingAction.None).Or.EqualTo(PacingAction.EarlyWindow));
            }
            Assert.Greater(d.Events, 0);
        }

        [Test]
        public void NothingPossibleMeansNothingHappens()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1);
            for (float t = 0f; t < 100f; t += 0.5f)
            {
                PacingInputs i = Quiet(t);
                i.CanBump = i.CanLeak = i.CanOpenWindow = i.CanBreakdown = false;
                Assert.AreEqual(PacingAction.None, d.Tick(0.5f, i));
            }
        }

        [Test]
        public void MutedStillMeasuresTheQuiet()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1) { Muted = true };
            Assert.AreEqual(PacingAction.None, RunQuiet(d, 0f, 90f));
            Assert.AreEqual(90f, d.LongestQuiet, 0.6f);
            Assert.AreEqual(0, d.Events);
        }

        [Test]
        public void TheSameSeedPicksTheSameProblems()
        {
            PacingAction[] Run(int seed)
            {
                PacingSettings s = PacingSettings.Defaults;
                s.QuietSecondsLater = 2f; s.MinGapSeconds = 2f;
                var d = new PacingDirector(s, seed);
                var picks = new System.Collections.Generic.List<PacingAction>();
                for (float t = 21f; t < 200f; t += 0.5f) { PacingAction a = d.Tick(0.5f, Quiet(t, 2)); if (a != PacingAction.None) { picks.Add(a); } }
                return picks.ToArray();
            }
            CollectionAssert.AreEqual(Run(5), Run(5));
        }

        [Test]
        public void TheGentleFirstShiftWaitsLongerForTheFirstEventOnly()
        {
            var d = new PacingDirector(PacingSettings.Defaults, 1) { FirstEventScale = 2f };
            Assert.AreEqual(PacingAction.None, RunQuiet(d, 0f, 60f), "35 x 2 = 70 s");
            Assert.AreNotEqual(PacingAction.None, RunQuiet(d, 60f, 15f));
        }
    }
}
