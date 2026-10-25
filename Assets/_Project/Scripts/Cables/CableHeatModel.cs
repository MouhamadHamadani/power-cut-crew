using UnityEngine;

namespace PowerCutCrew.Cables
{
    /// <summary>The cable heat numbers as plain values (built from the CableTuning asset, or by tests).</summary>
    public struct CableHeatSettings
    {
        /// <summary>Heat per second as soon as the load is above the rating at all.</summary>
        public float OverloadBase;
        /// <summary>Extra heat per second for every 1.0 of (load / rating - 1).</summary>
        public float PerOverloadRatio;
        public float CoolPerSecond;
        public float MeltHeat;
        public float WarmHeat;
        public float GlowHeat;
        public float SmokeHeat;

        public static CableHeatSettings Defaults => new CableHeatSettings
        {
            OverloadBase = 0.6f,
            PerOverloadRatio = 7.8f,
            CoolPerSecond = 4f,
            MeltHeat = 100f,
            WarmHeat = 40f,
            GlowHeat = 70f,
            SmokeHeat = 90f,
        };
    }

    /// <summary>The look of a cable at a heat (the cosmetic stages, driven from the synced heat).</summary>
    public enum CableHeatStage : byte { Cool = 0, Warm = 1, Glowing = 2, Smoking = 3 }

    /// <summary>
    /// How hot a cable is (plain C#, host only, unit tested). A load above the rating heats it by <c>base + (load / rating - 1) * perRatio</c> per second; at or below the
    /// rating it cools. At the melt heat the cable melts. A cable that carries nothing (unplugged, unpowered) simply cools.
    /// </summary>
    public class CableHeatModel
    {
        private readonly CableHeatSettings _s;

        public CableHeatModel(CableHeatSettings settings)
        {
            _s = settings;
        }

        public float Heat { get; private set; }
        public bool Melted { get; private set; }

        /// <summary>Heat per second at this load / rating ratio (negative when it cools).</summary>
        public static float Rate(CableHeatSettings s, float ratio)
        {
            return ratio > 1.0001f ? s.OverloadBase + (ratio - 1f) * s.PerOverloadRatio : -s.CoolPerSecond;
        }

        /// <summary>How long a cold cable takes to melt at a constant ratio (infinity when it never does).</summary>
        public static float SecondsToMelt(CableHeatSettings s, float ratio)
        {
            float rate = Rate(s, ratio);
            return rate <= 0f ? float.PositiveInfinity : s.MeltHeat / rate;
        }

        public static CableHeatStage StageOf(CableHeatSettings s, float heat)
        {
            if (heat >= s.SmokeHeat) { return CableHeatStage.Smoking; }
            if (heat >= s.GlowHeat) { return CableHeatStage.Glowing; }
            if (heat >= s.WarmHeat) { return CableHeatStage.Warm; }
            return CableHeatStage.Cool;
        }

        public CableHeatStage Stage => StageOf(_s, Heat);

        /// <summary>Advance by dt with this load on a cable of this rating. True in the step the cable melts.</summary>
        public bool Tick(float dt, float loadAmps, float ratingAmps, float meltTimeScale = 1f)
        {
            if (Melted) { return false; }
            float ratio = ratingAmps > 0f ? loadAmps / ratingAmps : 0f;
            float rate = Rate(_s, ratio);
            if (rate > 0f && meltTimeScale > 1f) { rate /= meltTimeScale; }   // solo: overloading is slower
            Heat = Mathf.Clamp(Heat + rate * dt, 0f, _s.MeltHeat);
            if (Heat >= _s.MeltHeat) { Melted = true; return true; }
            return false;
        }

        /// <summary>Set the heat directly (doc screenshots and tests).</summary>
        public void Set(float heat)
        {
            Heat = Mathf.Clamp(heat, 0f, _s.MeltHeat);
            Melted = false;
        }

        public void Reset()
        {
            Heat = 0f;
            Melted = false;
        }
    }
}
