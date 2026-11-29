using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>The flashlight's numbers (Prompt 13 B). Loaded from Resources/FlashlightTuning; the defaults below apply when there is no asset.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Flashlight", fileName = "FlashlightTuning")]
    public class FlashlightTuning : TuningConfig
    {
        private static FlashlightTuning _instance;

        public static FlashlightTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<FlashlightTuning>("FlashlightTuning"); }
                if (_instance == null) { _instance = CreateInstance<FlashlightTuning>(); }
                return _instance;
            }
        }

        [Header("Battery")]
        [Tooltip("Seconds from full to empty while on.")]
        public float DrainSeconds = 90f;
        [Tooltip("The recharge while off is this many times slower than the drain (1.5 = 135 s from empty to full).")]
        public float RechargeSlowdown = 1.5f;
        [Range(0f, 1f)] public float FlickerBelow = 0.2f;
        [Tooltip("After it dies the light cannot be switched on for this long (s).")]
        public float DeadLockSeconds = 3f;
        [Range(0f, 1f)] public float MinChargeToSwitchOn = 0.1f;

        [Header("Beam")]
        [Tooltip("The spot light aims at the point under the crosshair, at most this far (m).")]
        public float AimMaxDistance = 14f;
        public float SpotAngle = 55f;
        public float Range = 18f;
        public float Intensity = 6f;

        [Header("Other players' lights")]
        [Tooltip("Realtime lights from other players, nearest first, without shadows; further ones show a cheap cone mesh with no light.")]
        public int MaxRemoteLights = 2;

        public FlashlightSettings ToSettings() => new FlashlightSettings
        {
            DrainSeconds = DrainSeconds, RechargeSlowdown = RechargeSlowdown, FlickerBelow = FlickerBelow, DeadLockSeconds = DeadLockSeconds, MinChargeToSwitchOn = MinChargeToSwitchOn,
        };
    }
}
