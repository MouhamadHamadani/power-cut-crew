using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Fuel
{
    /// <summary>Fuel numbers: jerrycan capacity and the pour / fill rates. Loaded from Resources/FuelTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Fuel", fileName = "FuelTuning")]
    public class FuelTuning : TuningConfig
    {
        private static FuelTuning _instance;

        public static FuelTuning Instance => _instance != null ? _instance : (_instance = Resources.Load<FuelTuning>("FuelTuning"));

        [Header("Jerrycan")]
        public float CanCapacity = 35f;

        [Header("Transfer (units per second)")]
        [Tooltip("Pouring from a can into the generator tank while E is held.")]
        public float PourRate = 10f;
        [Tooltip("Filling a can at the fuel drum while E is held.")]
        public float DrumFillRate = 15f;

        [Header("Network")]
        [Tooltip("Fuel amounts are sent in steps of this many units, at most this often (s).")]
        public float SyncStep = 0.25f;
        public float SyncInterval = 0.1f;

        [Header("Pouring (Prompt 12)")]
        [Tooltip("How far a can tips forward while it pours (degrees).")]
        public float PourTiltDegrees = 100f;
        [Tooltip("Fuel only flows out once the can is tipped this far.")]
        public float PourAngle = 65f;
        [Tooltip("How fast the can tips over and back (degrees a second).")]
        public float TiltSpeed = 420f;
        [Tooltip("The host stops the pour state this long after the last pour tick (the hold ended or the can left the hand).")]
        public float PourHoldSeconds = 0.15f;
        [Tooltip("The stream's width in metres: the thin neck at the spout and the body of the stream.")]
        public float StreamNeckWidth = 0.012f;
        public float StreamWidth = 0.024f;
    }
}
