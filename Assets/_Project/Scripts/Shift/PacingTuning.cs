using PowerCutCrew.Core;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>Numbers of the pacing director (Prompt 13 C2). Loaded from Resources/PacingTuning; the defaults below apply when there is no asset.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Pacing", fileName = "PacingTuning")]
    public class PacingTuning : TuningConfig
    {
        private static PacingTuning _instance;

        public static PacingTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<PacingTuning>("PacingTuning"); }
                if (_instance == null) { _instance = CreateInstance<PacingTuning>(); }
                return _instance;
            }
        }

        [Tooltip("Quiet seconds (nothing broken, no waiting or Angry building) before a minor problem, on the first shift of a run.")]
        public float QuietSecondsShiftOne = 35f;
        [Tooltip("The same from the second shift on.")]
        public float QuietSecondsLater = 22f;
        [Tooltip("Minimum seconds between two pacing events.")]
        public float MinGapSeconds = 15f;
        [Tooltip("No pacing event in the first seconds of a shift.")]
        public float GraceSeconds = 20f;

        [Header("The problems")]
        [Tooltip("Liters of the small leak puddle by the generator.")]
        public float LeakLiters = 1.5f;
        [Tooltip("Where the leak lands, in metres from the generator (a little to the side).")]
        public float LeakOffset = 1.4f;

        public PacingSettings ToSettings() => new PacingSettings
        {
            QuietSecondsShiftOne = QuietSecondsShiftOne, QuietSecondsLater = QuietSecondsLater, MinGapSeconds = MinGapSeconds, GraceSeconds = GraceSeconds,
        };

        /// <summary>-pacing off turns the director off (comparison runs).</summary>
        public static bool Disabled => LaunchArgs.Get("-pacing") == "off";
    }
}
