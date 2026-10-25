using System;

namespace PowerCutCrew.Core
{
    /// <summary>
    /// Solo play: "Play solo" (or <c>-solo</c>) asks for it, and it is on only while a single player is in the session, so the moment a friend joins the street plays at its normal difficulty
    /// again. The host reads <see cref="Active"/> at the start of each shift and while a cable heats.
    /// </summary>
    public static class SoloMode
    {
        /// <summary>The session was started as solo.</summary>
        public static bool Requested;

        /// <summary>How many players are connected; set by the network session.</summary>
        public static Func<int> PlayerCount;

        public static bool Active => Requested && (PlayerCount == null || PlayerCount() <= 1);

        public static void Reset() => Requested = false;
    }
}
