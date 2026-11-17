using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>Numbers of spills, fire and the extinguisher. Loaded from Resources/HazardTuning. Proposed in Prompt 10: every default is here to be tuned.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Hazards", fileName = "HazardTuning")]
    public class HazardTuning : TuningConfig
    {
        private static HazardTuning _instance;

        public static HazardTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<HazardTuning>("HazardTuning"); }
                if (_instance == null) { _instance = CreateInstance<HazardTuning>(); }
                return _instance;
            }
        }

        [Header("Puddles")]
        public float MinRadius = 0.45f;
        public float MaxRadius = 1.6f;
        [Tooltip("Metres of radius per spilled unit of fuel.")]
        public float RadiusPerLiter = 0.12f;
        [Tooltip("A puddle nobody adds to dries up after this long (s).")]
        public float EvaporateSeconds = 60f;
        [Tooltip("Fuel that lands this close to a puddle's edge joins it.")]
        public float MergeDistance = 0.9f;
        public int MaxPuddles = 12;

        [Header("Spilling")]
        [Tooltip("Pouring from further than this (m) from the tank cap misses with part of the fuel.")]
        public float PourCleanDistance = 2.2f;
        [Tooltip("At twice the clean distance this share of the poured fuel lands on the ground.")]
        [Range(0f, 1f)] public float PourSpillShare = 0.6f;
        [Tooltip("A can that hits something faster than this (m/s) spills. A drop from the hand is about 5 m/s.")]
        public float ImpactSpeed = 4.2f;
        [Tooltip("Only a can at least this full spills when it lands.")]
        [Range(0f, 1f)] public float ImpactMinFill = 0.6f;
        [Tooltip("Share of the can's fuel that spills on an impact at the impact speed; twice the speed, twice the share.")]
        [Range(0f, 1f)] public float ImpactSpillShare = 0.12f;
        public float ImpactCooldown = 1.5f;

        [Header("Fire")]
        [Tooltip("A spark this close to a puddle's edge lights it.")]
        public float SparkRange = 1f;
        public float BurnSeconds = 20f;
        [Tooltip("Fire jumps to a puddle whose edge is this close, after burning for the spread delay.")]
        public float SpreadRange = 0.5f;
        public float SpreadDelay = 1.5f;
        [Tooltip("A puddle within this distance of a generator hotter than the ignite heat catches fire.")]
        public float GeneratorIgniteRange = 1.2f;
        public float GeneratorIgniteHeat = 90f;
        [Tooltip("A fire this close to the generator heats it by this many degrees per second.")]
        public float GeneratorHeatRange = 2.5f;
        public float GeneratorHeatPerSecond = 2f;
        [Tooltip("Players this close to a fire stumble: they move at this share of their speed. Nobody is hurt.")]
        public float StumbleRange = 0.6f;
        [Range(0.1f, 1f)] public float StumbleFactor = 0.45f;
        [Tooltip("A building this close to a fire loses happiness this many times faster in the dark.")]
        public float BuildingAngerRange = 7f;
        public float BuildingAngerFactor = 2f;

        [Header("Extinguisher")]
        [Tooltip("Seconds of spray in a full extinguisher.")]
        public float ChargeSeconds = 6f;
        [Tooltip("Seconds of spray on a fire to put it out.")]
        public float ExtinguishSeconds = 1.6f;
        [Tooltip("The spray lands this far in front of the holder and covers this radius.")]
        public float SprayReach = 3f;
        public float SprayRadius = 1.3f;
        [Tooltip("The holder says it is still spraying this often (s); the host stops the spray this long after the last word.")]
        public float SprayKeepAlive = 0.2f;
        public float SprayTimeout = 0.5f;
        [Tooltip("Where the extinguisher hangs, from the generator.")]
        public Vector3 HomeOffset = new Vector3(1.45f, 0.35f, -1.75f);
        [Tooltip("A lost extinguisher is back on its hook after this long (s) or this far (m).")]
        public float RespawnSeconds = 30f;
        public float LostDistance = 22f;

        [Header("Network")]
        public float SyncRateHz = 5f;

        public HazardSettings ToSettings()
        {
            return new HazardSettings
            {
                MinRadius = MinRadius, MaxRadius = MaxRadius, RadiusPerLiter = RadiusPerLiter,
                EvaporateSeconds = EvaporateSeconds, BurnSeconds = BurnSeconds,
                MergeDistance = MergeDistance, MaxPuddles = MaxPuddles,
                SparkRange = SparkRange, SpreadRange = SpreadRange, SpreadDelay = SpreadDelay,
                GeneratorIgniteRange = GeneratorIgniteRange, GeneratorIgniteHeat = GeneratorIgniteHeat,
                GeneratorHeatRange = GeneratorHeatRange, GeneratorHeatPerSecond = GeneratorHeatPerSecond,
                ExtinguishSeconds = ExtinguishSeconds,
            };
        }

        /// <summary>The share of poured fuel that reaches the tank from this distance: all of it up close, less from further away.</summary>
        public float PourEfficiency(float distance)
        {
            if (distance <= PourCleanDistance) { return 1f; }
            float over = Mathf.Clamp01((distance - PourCleanDistance) / Mathf.Max(0.01f, PourCleanDistance));
            return 1f - PourSpillShare * over;
        }

        /// <summary>Fuel a can loses when it hits something at this speed with this much in it.</summary>
        public float ImpactSpill(float speed, float amount, float capacity)
        {
            if (speed < ImpactSpeed || capacity <= 0f || amount / capacity < ImpactMinFill) { return 0f; }
            return Mathf.Min(amount, amount * ImpactSpillShare * Mathf.Clamp(speed / ImpactSpeed, 1f, 3f));
        }
    }
}
