using System;
using System.IO;
using NUnit.Framework;
using PowerCutCrew.Shift;

namespace PowerCutCrew.Tests.EditMode
{
    public class MomentLogTests
    {
        [Test]
        public void TheLineHasTimeShiftClockPlayerAndTheLastEvents()
        {
            var ring = new NotableRing(5);
            ring.Add("breakdown started: belt");
            ring.Add("cable melted: outlet 1");
            string line = MomentLog.Line(new DateTime(2026, 10, 25, 21, 14, 3), 2, 192.4f, "Mouhamad", ring.Items);
            Assert.AreEqual("2026-10-25 21:14:03 | shift 2 03:12 | Mouhamad | last 2: breakdown started: belt; cable melted: outlet 1", line);
        }

        [Test]
        public void WithNothingYetItSaysSo_AndARemoteMarkerCarriesItsNote()
        {
            string line = MomentLog.Line(new DateTime(2026, 1, 2, 3, 4, 5), 1, 0f, "Sam", new NotableRing(5).Items, "(sent to host)");
            Assert.AreEqual("2026-01-02 03:04:05 | shift 1 00:00 | Sam (sent to host) | last 0: " + MomentLog.NoEvents, line);
        }

        [Test]
        public void TheRingKeepsOnlyTheLastFive_InOrder()
        {
            var ring = new NotableRing(5);
            for (int i = 1; i <= 8; i++) { ring.Add("e" + i); }
            CollectionAssert.AreEqual(new[] { "e4", "e5", "e6", "e7", "e8" }, ring.Items);
            ring.Clear();
            Assert.AreEqual(0, ring.Items.Count);
        }

        [Test]
        public void TheClockIsMinutesAndSeconds()
        {
            Assert.AreEqual("00:00", MomentLog.Clock(-3f));
            Assert.AreEqual("09:59", MomentLog.Clock(599.9f));
            Assert.AreEqual("10:00", MomentLog.Clock(600f));
        }
    }

    public class SessionRecapTests
    {
        [Test]
        public void TheRecapKeepsEveryShiftAndTheShopPurchasesThatFollowIt()
        {
            var recap = new SessionRecap { sessionId = "20261025-211403", solo = true };
            recap.AddPurchase("ignored before any shift");
            ShiftRecap one = recap.AddShift(new ShiftRecap { shift = 1, uptimePercent = 61.5f, money = 540, angryBuildings = 1, breakdownsStarted = 3, breakdownsFixed = 2, cablesMelted = 1, overheats = 0 });
            one.players.Add("Mouhamad");
            recap.AddPurchase("tank 1");
            recap.AddPurchase("cable0 1");
            recap.AddShift(new ShiftRecap { shift = 2, uptimePercent = 70f, money = 610 });

            SessionRecap back = SessionRecap.FromJson(recap.ToJson());
            Assert.AreEqual("20261025-211403", back.sessionId);
            Assert.IsTrue(back.solo);
            Assert.AreEqual(2, back.shifts.Count);
            Assert.AreEqual(61.5f, back.shifts[0].uptimePercent);
            Assert.AreEqual(540, back.shifts[0].money);
            Assert.AreEqual(3, back.shifts[0].breakdownsStarted);
            CollectionAssert.AreEqual(new[] { "tank 1", "cable0 1" }, back.shifts[0].purchasesAfterShift);
            CollectionAssert.AreEqual(new[] { "Mouhamad" }, back.shifts[0].players);
            Assert.AreEqual(0, back.shifts[1].purchasesAfterShift.Count);
        }

        [Test]
        public void ItIsWrittenAsPlainTextNamedByTheSession()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pcc-recap-" + Guid.NewGuid().ToString("N"));
            try
            {
                new SessionRecap { sessionId = "abc" }.Write(dir);
                string text = File.ReadAllText(Path.Combine(dir, "session-abc.json"));
                StringAssert.Contains("\"sessionId\": \"abc\"", text);
            }
            finally { if (Directory.Exists(dir)) { Directory.Delete(dir, true); } }
        }
    }
}
