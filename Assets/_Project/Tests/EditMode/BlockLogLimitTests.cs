using NUnit.Framework;
using PowerCutCrew.Net;

namespace PowerCutCrew.Tests.EditMode
{
    public class BlockLogLimitTests
    {
        [Test]
        public void TwoBlockersHitInTurn_LogOncePerBlockerPerSecond()
        {
            // a player rubbing along the generator and a rope segment: the two blockers alternate every 20 ms step for 3 s (Prompt 17, 2.4: 92 000 lines in one run)
            var limit = new BlockLogLimit(1f);
            int a = 0, b = 0;
            for (int step = 0; step < 150; step++)
            {
                float now = step * 0.02f;
                int blocker = step % 2 == 0 ? 11 : 22;
                if (limit.ShouldLog(blocker, now)) { if (blocker == 11) { a++; } else { b++; } }
            }
            Assert.LessOrEqual(a, 3, "lines about blocker 11 in 3 s");
            Assert.LessOrEqual(b, 3, "lines about blocker 22 in 3 s");
            Assert.GreaterOrEqual(a, 1);
            Assert.GreaterOrEqual(b, 1);
        }
    }
}
