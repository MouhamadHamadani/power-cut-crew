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
        [Tooltip("Every shift of a run the buildings draw this much more than in the shift before (+4 %, compounding: a 10 A building asks for about 11.7 A in shift 5).")]
        public float RunDemandPerShift = 0.04f;
        [Tooltip("Every this many shifts one more building may ask for power at the same time.")]
        public int RunExtraRequestEvery = 2;

        [Header("The growing street (Prompt 13 D)")]
        [Tooltip("Buildings in each shift of a run (index 0 = shift 1). Late shifts clamp to the free building slots of the scene.")]
        public int[] BuildingsPerShift = { 4, 5, 6, 6, 7 };
        [Tooltip("Amps of the buildings the street starts with; the first shift keeps them as built.")]
        public float[] StartAmps = { 5f, 5f, 5f, 10f };
        [Tooltip("A new building asks for 5 A or 10 A with these weights.")]
        public float NewBuilding5AWeight = 75f;
        public float NewBuilding10AWeight = 25f;
        [Tooltip("At most this many of the buildings that join in one shift ask for 10 A.")]
        public int MaxNewBigPerShift = 1;
        [Tooltip("The amps of a small and a big newcomer.")]
        public float NewSmallAmps = 5f;
        public float NewBigAmps = 10f;
        [Tooltip("The \"+4 %\" chip stays on the markers this long into a shift (s).")]
        public float GrowthChipSeconds = 30f;
        [Tooltip("The \"New building\" banner stays this long at the start of a shift (s).")]
        public float NewBuildingBannerSeconds = 6f;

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

        public ScheduleSettings ToScheduleSettings() => new ScheduleSettings
        {
            BuildingsPerShift = BuildingsPerShift, StartAmps = StartAmps, Weight5A = NewBuilding5AWeight, Weight10A = NewBuilding10AWeight, SmallAmps = NewSmallAmps, BigAmps = NewBigAmps, MaxBigPerShift = MaxNewBigPerShift,
        };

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
