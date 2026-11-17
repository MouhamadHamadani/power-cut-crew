using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Audio
{
    /// <summary>Audio numbers. Loaded from Resources/AudioTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Audio", fileName = "AudioTuning")]
    public class AudioTuning : TuningConfig
    {
        private static AudioTuning _instance;

        public static AudioTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<AudioTuning>("AudioTuning"); }
                if (_instance == null) { _instance = CreateInstance<AudioTuning>(); }   // a project without the asset still runs on the defaults
                return _instance;
            }
        }

        [Header("Buses (trim on top of the player's sliders, 0..1)")]
        [Range(0f, 1f)] public float MusicTrim = 0.45f;
        [Range(0f, 1f)] public float SfxTrim = 1f;
        [Range(0f, 1f)] public float AmbienceTrim = 0.55f;
        [Range(0f, 1f)] public float VoiceTrim = 0.9f;

        [Header("Voices")]
        [Tooltip("One-shot sounds that can play at the same time (loops have their own sources).")]
        public int MaxVoices = 24;
        [Tooltip("Seconds between two plays of the same cue, unless the cue says otherwise.")]
        public float DefaultMinInterval = 0.06f;
        [Tooltip("Loops fade in and out over this many seconds.")]
        public float LoopFadeSeconds = 0.35f;

        [Header("3D")]
        public float MinDistance = 2f;
        public float MaxDistance = 35f;

        [Header("Ducking")]
        [Tooltip("Stingers and voice lines push the music down by this many dB.")]
        public float DuckDb = -6f;
        public float DuckFadeSeconds = 0.25f;

        [Header("Generator loop")]
        [Tooltip("Pitch at no load and at the rated load (it keeps rising a little above it).")]
        public float GeneratorPitchIdle = 0.9f;
        public float GeneratorPitchRated = 1.12f;
        [Range(0f, 1f)] public float GeneratorVolumeIdle = 0.65f;
        [Range(0f, 1f)] public float GeneratorVolumeRated = 1f;
        [Tooltip("The rattle comes in above this heat and is full at 100.")]
        public float RattleFromHeat = 60f;
        [Tooltip("The warning beeps while the running generator is hotter than this.")]
        public float OverheatWarnHeat = 85f;
        [Tooltip("During a cough of the sputtering engine the loop drops to this fraction of its volume and pitch.")]
        [Range(0f, 1f)] public float SputterDip = 0.45f;

        [Header("Beds")]
        [Range(0f, 1f)] public float StreetBedVolume = 0.8f;
        [Range(0f, 1f)] public float BlackoutBedVolume = 1f;
        [Range(0f, 1f)] public float CalmMusicVolume = 0.6f;
        [Range(0f, 1f)] public float TenseMusicVolume = 0.85f;
        [Tooltip("The tense loop fades in when at least this share of the buildings that want power are dark.")]
        [Range(0f, 1f)] public float TenseFromDarkShare = 0.5f;
        public float MusicFadeSeconds = 2.5f;

        [Header("Footsteps")]
        [Tooltip("Metres per step at walking speed; a sprint stretches it.")]
        public float StrideMeters = 0.85f;
        public float StridePerSpeed = 0.06f;
        [Tooltip("Slower than this (m/s) makes no steps.")]
        public float MinStepSpeed = 0.8f;
        [Tooltip("In the air for at least this long (s) before a landing is heard.")]
        public float LandAfterAirSeconds = 0.25f;

        [Header("Shift")]
        [Tooltip("The summary jingle plays this long (s) after the end stinger starts.")]
        public float SummaryJingleDelay = 1.3f;
    }
}
