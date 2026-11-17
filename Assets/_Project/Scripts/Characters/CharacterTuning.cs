using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Characters
{
    /// <summary>Numbers of the procedural character animation. Loaded from Resources/CharacterTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Characters", fileName = "CharacterTuning")]
    public class CharacterTuning : TuningConfig
    {
        private static CharacterTuning _instance;

        public static CharacterTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<CharacterTuning>("CharacterTuning"); }
                if (_instance == null) { _instance = CreateInstance<CharacterTuning>(); }
                return _instance;
            }
        }

        [Header("Look")]
        [Tooltip("Skin tones, picked by player slot.")]
        public Color[] SkinTones = { new Color32(0xF1, 0xC9, 0xA5, 0xFF), new Color32(0xC6, 0x8E, 0x5E, 0xFF), new Color32(0x7A, 0x4A, 0x2A, 0xFF) };

        [Header("Walk")]
        [Tooltip("Metres per stride (one leg forward and back) at walking speed.")]
        public float StrideMeters = 1.5f;
        [Tooltip("Leg swing (degrees) at this speed (m/s) and above.")]
        public float FullSwingSpeed = 4f;
        public float LegSwing = 36f;
        public float ArmSwing = 30f;
        public float KneeBend = 34f;
        public float BobMeters = 0.035f;
        public float LeanDegreesPerSpeed = 1.6f;
        [Tooltip("How fast the measured speed follows the real one (per second).")]
        public float SpeedSmoothing = 10f;

        [Header("Carry and actions")]
        public float CarryArmDegrees = 62f;
        public float CarryForearmDegrees = 38f;
        public float CarryBlendPerSecond = 7f;
        public float PullSeconds = 0.45f;
        public float HitSeconds = 0.32f;
        [Tooltip("A player this close (m) to the cord, the wrench hit or the part being fixed is the one doing it.")]
        public float ActorRange = 3.5f;

        [Header("First-person hands")]
        public Vector3 ShoulderLocal = new Vector3(0.24f, -0.36f, 0.1f);
        public Vector3 RestHandLocal = new Vector3(0.2f, -0.4f, 0.5f);
        public float HandFollowPerSecond = 16f;
        public float ReachForward = 0.14f;
        public float HandBobMeters = 0.012f;

        [Header("Neighbors")]
        public float WaveSeconds = 3.5f;
        public float AngryLeanDegrees = 16f;
    }
}
