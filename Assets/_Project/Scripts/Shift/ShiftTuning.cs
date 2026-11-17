using PowerCutCrew.Core;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>Shift numbers. Loaded from Resources/ShiftTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Shift", fileName = "ShiftTuning")]
    public class ShiftTuning : TuningConfig
    {
        private static ShiftTuning _instance;

        public static ShiftTuning Instance => _instance != null ? _instance : (_instance = Resources.Load<ShiftTuning>("ShiftTuning"));

        [Header("Timing")]
        [Tooltip("Length of the power cut in seconds (10 minutes). -shiftseconds <n> overrides it for bot runs.")]
        public float DurationSeconds = 600f;
        public float CountdownSeconds = 3f;

        [Header("Verdict (uptime %)")]
        public float LovedFrom = 90f;
        public float GoodFrom = 70f;
        public float MehFrom = 40f;

        [Header("Mood of the street")]
        public Color DayAmbient = new Color(0.55f, 0.6f, 0.7f);
        public Color NightAmbient = new Color(0.08f, 0.1f, 0.18f);
        [Range(0f, 1f)] public float NightSunIntensity = 0.12f;
        public float MoodSeconds = 1.5f;

        [Header("The run (Proposed, Prompt 10)")]
        [Tooltip("Shifts in a run; after the last one comes the end-of-run screen.")]
        public int RunShifts = 5;
        [Tooltip("Every shift of a run the buildings draw this much more than in the first one.")]
        public float RunDemandPerShift = 0.08f;
        [Tooltip("Every this many shifts one more building may ask for power at the same time.")]
        public int RunExtraRequestEvery = 2;

        [Header("Shift events (Proposed, Prompt 10)")]
        public float HeatwaveSeconds = 90f;
        public float HeatwaveDemand = 1.35f;
        public float HeatwaveCooling = 0.8f;
        public float FootballSeconds = 60f;
        [Tooltip("During the football final buildings in the dark lose happiness this many times faster.")]
        public float FootballAnger = 2f;
        [Tooltip("What the final pays, as a factor on the money earned during it, when the uptime of the final was high enough.")]
        public float FootballBonus = 1.5f;
        public float FootballUptime = 90f;
        [Tooltip("Seconds between the neighbor's warning shout and the rival crew's strike.")]
        public float SabotageDelay = 8f;
        [Tooltip("An event starts between these shares of the shift.")]
        [Range(0f, 1f)] public float EventStartMinShare = 0.2f;
        [Range(0f, 1f)] public float EventStartMaxShare = 0.5f;
        [Tooltip("The big banner stays this long (s); a small chip stays for the rest of the event.")]
        public float EventBannerSeconds = 5f;

        [Header("Network")]
        public float SyncRateHz = 4f;

        public RunSettings ToRunSettings() => new RunSettings { Shifts = RunShifts, DemandPerShift = RunDemandPerShift, ExtraRequestEvery = RunExtraRequestEvery };

        public ShiftEventSettings ToEventSettings() => new ShiftEventSettings
        {
            HeatwaveSeconds = HeatwaveSeconds, HeatwaveDemand = HeatwaveDemand, HeatwaveCooling = HeatwaveCooling,
            FootballSeconds = FootballSeconds, FootballAnger = FootballAnger, FootballBonus = FootballBonus, FootballUptime = FootballUptime,
            SabotageDelay = SabotageDelay, StartMinShare = EventStartMinShare, StartMaxShare = EventStartMaxShare,
        };

        public float Duration => LaunchArgs.Has("-shiftseconds") ? float.Parse(LaunchArgs.Get("-shiftseconds"), System.Globalization.CultureInfo.InvariantCulture) : DurationSeconds;
    }
}
