using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerCutCrew.Shift
{
    /// <summary>The last few notable things that happened (plain C#, unit tested): the context printed next to an F8 marker.</summary>
    public class NotableRing
    {
        private readonly List<string> _items = new List<string>();

        public NotableRing(int capacity) { Capacity = capacity; }

        public int Capacity { get; }
        public IReadOnlyList<string> Items => _items;

        public void Add(string text)
        {
            _items.Add(text);
            if (_items.Count > Capacity) { _items.RemoveAt(0); }
        }

        public void Clear() => _items.Clear();
    }

    /// <summary>The text of one "that was funny" line in Logs/moments-&lt;session&gt;.txt (plain C#, unit tested).</summary>
    public static class MomentLog
    {
        public const string NoEvents = "no events yet";

        /// <summary>"2026-10-25 21:14:03 | shift 2 03:12 | Mouhamad | last 5: breakdown started: belt; cable melted: outlet 1". A marker pressed by another player carries a note after the name.</summary>
        public static string Line(DateTime local, int shiftNumber, float shiftSeconds, string player, IReadOnlyList<string> recent, string note = null)
        {
            string events = recent == null || recent.Count == 0 ? NoEvents : string.Join("; ", recent);
            string who = string.IsNullOrEmpty(note) ? player : player + " " + note;
            return string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss} | shift {1} {2} | {3} | last {4}: {5}",
                local, shiftNumber, Clock(shiftSeconds), who, recent == null ? 0 : recent.Count, events);
        }

        /// <summary>Seconds as mm:ss.</summary>
        public static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", s / 60, s % 60);
        }
    }
}
