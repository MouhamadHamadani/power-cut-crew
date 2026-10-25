using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>The solo preset: a street one person can run. Loaded from Resources/SoloTuning; only used while <see cref="SoloMode.Active"/>.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Solo", fileName = "SoloTuning")]
    public class SoloTuning : TuningConfig
    {
        private static SoloTuning _instance;

        public static SoloTuning Instance => _instance != null ? _instance : (_instance = Resources.Load<SoloTuning>("SoloTuning"));

        [Tooltip("Buildings that may ask for power at the same time (the street's own number is higher).")]
        public int MaxRequesting = 2;
        [Tooltip("Multiplier on every breakdown's chance per second.")]
        public float BreakdownChanceFactor = 0.5f;
        [Tooltip("A cable takes this many times longer to melt when overloaded.")]
        public float MeltTimeFactor = 1.5f;

        /// <summary>The value for the current session: the solo number while solo, the street's own number otherwise.</summary>
        public static int RequestingFor(int normal) => SoloMode.Active && Instance != null ? Mathf.Min(normal, Instance.MaxRequesting) : normal;
        public static float BreakdownScale => SoloMode.Active && Instance != null ? Instance.BreakdownChanceFactor : 1f;
        public static float MeltTimeScale => SoloMode.Active && Instance != null ? Mathf.Max(1f, Instance.MeltTimeFactor) : 1f;
    }
}
