using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Street
{
    /// <summary>Numbers of the dressed street: light and mood in and out of the power cut, the light budget, the overhead cables. Loaded from Resources/StreetTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Street", fileName = "StreetTuning")]
    public class StreetTuning : TuningConfig
    {
        private static StreetTuning _instance;

        public static StreetTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<StreetTuning>("StreetTuning"); }
                if (_instance == null) { _instance = Fallback<StreetTuning>(); }
                return _instance;
            }
        }

        [Header("Mood: mains on (lobby, summary) and the power cut")]
        public Color MainsAmbient = new Color(0.17f, 0.18f, 0.25f);
        public Color CutAmbient = new Color(0.055f, 0.07f, 0.12f);
        [Tooltip("The ambient light never goes below this, so the street is dark in a power cut but never black (Prompt 13 B).")]
        public Color MinAmbient = new Color(0.075f, 0.085f, 0.14f);
        [Tooltip("Added to the ambient light in the cut, scaled by the share of the buildings that have power.")]
        public Color PoweredAmbientBonus = new Color(0.07f, 0.05f, 0.02f);
        public float MainsMoon = 0.35f;
        public float CutMoon = 0.22f;
        public Color MainsFog = new Color(0.1f, 0.1f, 0.15f);
        public Color CutFog = new Color(0.035f, 0.045f, 0.08f);
        public float MainsFogDensity = 0.008f;
        public float CutFogDensity = 0.014f;
        [Tooltip("Seconds for the street to go dark or light up again.")]
        public float MoodSeconds = 1.6f;
        [Tooltip("Weight of the warm grade while the mains are on.")]
        [Range(0f, 1f)] public float MainsWarmth = 0.7f;

        [Header("Background windows")]
        public Color WindowLit = new Color(1f, 0.78f, 0.38f);
        public float WindowIntensity = 1.15f;
        public Color WindowDark = new Color(0.07f, 0.09f, 0.13f);

        [Header("Realtime lights")]
        [Tooltip("At most this many realtime point and spot lights are on at once (the nearest to the camera win). The socket lamps count.")]
        public int MaxRealtimeLights = 8;
        public float LightCheckSeconds = 0.3f;

        [Header("Overhead cables")]
        public float WireRadius = 0.022f;
        public int WireSides = 4;
        [Tooltip("Points per wire before smoothing.")]
        public int WireSegments = 8;
        public int WireSubdivisions = 2;
    }
}
