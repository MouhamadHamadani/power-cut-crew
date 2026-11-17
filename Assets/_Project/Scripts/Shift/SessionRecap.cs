using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>One shift in the session recap.</summary>
    [Serializable]
    public class ShiftRecap
    {
        public int shift;
        public float uptimePercent;
        public int money;
        public int angryBuildings;
        public int breakdownsStarted;
        public int breakdownsFixed;
        public int cablesMelted;
        public int overheats;
        public List<string> purchasesAfterShift = new List<string>();
        public List<string> players = new List<string>();
    }

    /// <summary>
    /// What happened in a session, one entry per shift (plain data, unit tested), written by the host as Logs/session-&lt;id&gt;.json at the end of every shift and again after each
    /// purchase. Plain text; the only personal data is the display names the players chose.
    /// </summary>
    [Serializable]
    public class SessionRecap
    {
        public string sessionId;
        public string version = PowerCutCrew.Core.BuildInfo.Version;
        public bool solo;
        public List<ShiftRecap> shifts = new List<ShiftRecap>();

        public ShiftRecap AddShift(ShiftRecap shift)
        {
            shifts.Add(shift);
            return shift;
        }

        /// <summary>A purchase made in the shop after the latest shift (the shop is only open between shifts).</summary>
        public void AddPurchase(string text)
        {
            if (shifts.Count > 0) { shifts[shifts.Count - 1].purchasesAfterShift.Add(text); }
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static SessionRecap FromJson(string json) => JsonUtility.FromJson<SessionRecap>(json);

        public void Write(string directory)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, $"session-{sessionId}.json"), ToJson());
        }
    }
}
