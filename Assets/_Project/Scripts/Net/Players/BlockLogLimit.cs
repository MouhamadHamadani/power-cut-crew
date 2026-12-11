using System.Collections.Generic;

namespace PowerCutCrew.Net
{
    /// <summary>
    /// Dev log rate limit of the "[Move] blocked by" line: at most one line per blocker per interval. The old rule ("a second passed, or the blocker changed")
    /// logged every hit while a player rubbed along two colliders at once (the generator and a rope segment alternate each frame): 92 000 lines in one run.
    /// </summary>
    public sealed class BlockLogLimit
    {
        private readonly float _interval;
        private readonly Dictionary<int, float> _next = new Dictionary<int, float>();   // grows by one entry per collider that ever blocks: a few dozen in a street

        public BlockLogLimit(float interval) { _interval = interval; }

        /// <summary>True when a line about this blocker (any stable id) may be written at this time.</summary>
        public bool ShouldLog(int blocker, float now)
        {
            if (_next.TryGetValue(blocker, out float next) && now < next) { return false; }
            _next[blocker] = now + _interval;
            return true;
        }
    }
}
