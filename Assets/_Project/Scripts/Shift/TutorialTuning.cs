using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>The first-time tutorial's numbers (Prompt 13 E1). Loaded from Resources/TutorialTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Tutorial", fileName = "TutorialTuning")]
    public class TutorialTuning : TuningConfig
    {
        private static TutorialTuning _instance;

        public static TutorialTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<TutorialTuning>("TutorialTuning"); }
                if (_instance == null) { _instance = Fallback<TutorialTuning>(); }
                return _instance;
            }
        }

        [Header("Gentler first shift (when the host has not seen the tutorial)")]
        [Tooltip("Buildings lose patience this many times slower on the host's first shift ever.")]
        public float PatienceMultiplier = 1.6f;
        [Tooltip("The pacing director waits this many times longer before its first event on that shift.")]
        public float PacingFirstEventScale = 2f;

        [Header("Steps")]
        public float NearGeneratorMeters = 4f;
        [Range(0f, 1f)] public float FuelledFraction = 0.05f;
        [Tooltip("The last step stays this long after a building is powered (s).")]
        public float WatchSeconds = 6f;
        [Tooltip("A step instruction stays on screen at least this long (s), so a fast player still reads it.")]
        public float MinStepSeconds = 1.5f;
        [Tooltip("A contextual tip stays this long (s).")]
        public float TipSeconds = 7f;

        public TutorialSettings ToSettings() => new TutorialSettings { NearGeneratorMeters = NearGeneratorMeters, FuelledFraction = FuelledFraction, WatchSeconds = WatchSeconds };
    }
}
