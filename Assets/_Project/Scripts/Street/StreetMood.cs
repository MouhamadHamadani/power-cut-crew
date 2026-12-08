using System;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using UnityEngine;
using UnityEngine.Rendering;

namespace PowerCutCrew.Street
{
    /// <summary>What switches a street light on.</summary>
    public enum LightPower
    {
        /// <summary>The mains: on before and after the power cut.</summary>
        Mains = 0,
        /// <summary>A gameplay building: on with the mains, and in the cut only while that building has power.</summary>
        Building = 1,
        /// <summary>The generator's own work lamp: on while it runs.</summary>
        Generator = 2,
    }

    /// <summary>
    /// The light and mood of the dressed street, on every machine, from state it already has: the mains go off when the shift starts (darker, cooler, foggier), every powered
    /// building warms the picture up again, background windows go dark with the mains, and at most <see cref="StreetTuning.MaxRealtimeLights"/> realtime lights are on at
    /// once (the nearest to the camera). Nothing here is networked.
    /// </summary>
    public class StreetMood : MonoBehaviour
    {
        [Serializable]
        public struct StreetLight
        {
            public Light Light;
            public LightPower Power;
            [Tooltip("For Building: the index of the building that feeds it.")]
            public int Building;
            [Tooltip("The lamp's glowing part (optional): dark when the light is off.")]
            public Renderer Glow;
            [Tooltip("The soft halo round the lamp (optional): shown while the lamp has power, also when the light budget keeps its light off.")]
            public GameObject Halo;
        }

        public Light Moon;
        [Tooltip("Global volume with the warm grade (powered street).")]
        public Volume Warm;
        [Tooltip("Global volume with the cold grade (blackout).")]
        public Volume Cold;
        [Tooltip("Shared material of the background windows that follow the mains.")]
        public Material MainsWindows;
        [Tooltip("Shared material of the background windows that are always lit (their own generator).")]
        public Material OwnWindows;
        public StreetLight[] Lights = new StreetLight[0];

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private float _cut;
        private float _shownMains = -1f;
        private float _nextLightCheck;
        private bool[] _wanted;
        private float[] _distance;
        private MaterialPropertyBlock _block;
        private Material _mainsInstance, _ownInstance;

        /// <summary>0 with the mains on, 1 in the power cut (it fades over the mood time).</summary>
        public float Cut => _cut;

        /// <summary>Realtime lights this component has switched on right now.</summary>
        public int LightsOn { get; private set; }

        private void OnEnable()
        {
            StreetState.LightingManaged = true;
            _wanted = new bool[Lights.Length];
            _distance = new float[Lights.Length];
            _block = new MaterialPropertyBlock();
            _cut = StreetState.PowerCut ? 1f : 0f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            Apply(StreetTuning.Instance, 1f);
        }

        private void OnDisable()
        {
            StreetState.LightingManaged = false;
        }

        /// <summary>The share (0..1) of the gameplay buildings that are lit right now.</summary>
        public static float PoweredShare()
        {
            int n = 0;
            float lit = 0f;
            for (int i = 0; i < 8; i++)
            {
                BuildingDress d = BuildingDress.For(i);
                if (d == null || d.Vacant) { continue; }   // a vacant building is not part of the street's mood
                n++;
                lit += d.Level;
            }
            return n == 0 ? 0f : lit / n;
        }

        private void Update()
        {
            StreetTuning t = StreetTuning.Instance;
            _cut = Mathf.MoveTowards(_cut, StreetState.PowerCut ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, t.MoodSeconds));
            Apply(t, PoweredShare());
            if (Time.unscaledTime >= _nextLightCheck)
            {
                _nextLightCheck = Time.unscaledTime + t.LightCheckSeconds;
                BudgetLights(t);
            }
        }

        private void Apply(StreetTuning t, float poweredShare)
        {
            float warmth = _cut * poweredShare;
            Color ambient = Color.Lerp(t.MainsAmbient, t.CutAmbient, _cut) + t.PoweredAmbientBonus * warmth;
            RenderSettings.ambientLight = new Color(Mathf.Max(ambient.r, t.MinAmbient.r), Mathf.Max(ambient.g, t.MinAmbient.g), Mathf.Max(ambient.b, t.MinAmbient.b));   // dark, never black
            RenderSettings.fogColor = Color.Lerp(t.MainsFog, t.CutFog, _cut);
            RenderSettings.fogDensity = Mathf.Lerp(t.MainsFogDensity, t.CutFogDensity, _cut);
            if (Moon != null) { Moon.intensity = Mathf.Lerp(t.MainsMoon, t.CutMoon, _cut); }
            if (Warm != null) { Warm.weight = Mathf.Lerp(t.MainsWarmth, poweredShare, _cut); }
            if (Cold != null) { Cold.weight = _cut * (1f - poweredShare); }

            float mains = 1f - _cut;
            if (Mathf.Approximately(mains, _shownMains)) { return; }
            _shownMains = mains;
            // the two shared window materials are copied once, so the assets on disk never change
            if (MainsWindows != null && _mainsInstance == null) { _mainsInstance = Swap(MainsWindows); }
            if (OwnWindows != null && _ownInstance == null) { _ownInstance = Swap(OwnWindows); SetWindow(_ownInstance, t, 1f); }
            if (_mainsInstance != null) { SetWindow(_mainsInstance, t, mains); }
        }

        private static void SetWindow(Material m, StreetTuning t, float level)
        {
            m.SetColor(BaseColor, Color.Lerp(t.WindowDark, t.WindowLit, level));
            m.SetColor(EmissionColor, t.WindowLit * (t.WindowIntensity * level));
        }

        /// <summary>Every renderer under the street that uses the shared material gets one runtime copy of it.</summary>
        private Material Swap(Material shared)
        {
            var copy = new Material(shared) { name = shared.name + " (street)", hideFlags = HideFlags.DontSave };
            copy.EnableKeyword("_EMISSION");
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == shared) { r.sharedMaterial = copy; }
            }
            return copy;
        }

        /// <summary>Should this light be on by its power source (before the budget)?</summary>
        public static bool Powered(LightPower power, bool powerCut, bool buildingLit, bool generatorRunning)
        {
            switch (power)
            {
                case LightPower.Building: return !powerCut || buildingLit;
                case LightPower.Generator: return generatorRunning;
                default: return !powerCut;
            }
        }

        private void BudgetLights(StreetTuning t)
        {
            Camera cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            GeneratorNet gen = GeneratorNet.Instance;
            bool running = gen != null && gen.IsSpawned && gen.IsRunning;
            int budget = t.MaxRealtimeLights - StreetState.ExtraLights - FlashlightState.LightsOn;   // fires and flashlights count
            foreach (PowerSocket s in PowerSocket.All) { if (s != null && s.IsSpawned && s.Powered) { budget--; } }   // the socket lamps are lit by the sockets themselves

            for (int i = 0; i < Lights.Length; i++)
            {
                StreetLight l = Lights[i];
                BuildingDress dress = l.Power == LightPower.Building ? BuildingDress.For(l.Building) : null;
                _wanted[i] = l.Light != null && Powered(l.Power, StreetState.PowerCut, dress != null && dress.Level > 0.5f, running);
                _distance[i] = l.Light != null ? (l.Light.transform.position - eye).sqrMagnitude : float.MaxValue;
                SetGlow(l.Glow, _wanted[i]);
                if (l.Halo != null && l.Halo.activeSelf != _wanted[i]) { l.Halo.SetActive(_wanted[i]); }
            }
            // the nearest wanted lights get the budget; the rest stay off (their lamps still glow)
            int on = 0;
            for (int pick = 0; pick < Lights.Length; pick++)
            {
                int best = -1;
                for (int i = 0; i < Lights.Length; i++)
                {
                    if (_wanted[i] && (best < 0 || _distance[i] < _distance[best])) { best = i; }
                }
                if (best < 0) { break; }
                _wanted[best] = false;
                bool enable = on < budget;
                if (enable) { on++; }
                if (Lights[best].Light.enabled != enable) { Lights[best].Light.enabled = enable; }
                _distance[best] = -1f;   // handled
            }
            for (int i = 0; i < Lights.Length; i++)
            {
                if (_distance[i] >= 0f && Lights[i].Light != null && Lights[i].Light.enabled) { Lights[i].Light.enabled = false; }
            }
            LightsOn = on;
        }

        private void SetGlow(Renderer glow, bool on)
        {
            if (glow == null) { return; }
            StreetTuning t = StreetTuning.Instance;
            glow.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, on ? t.WindowLit : t.WindowDark);
            _block.SetColor(EmissionColor, on ? t.WindowLit * 2.4f : Color.black);
            glow.SetPropertyBlock(_block);
        }

        private void OnDestroy()
        {
            if (_mainsInstance != null) { Destroy(_mainsInstance); }
            if (_ownInstance != null) { Destroy(_ownInstance); }
        }
    }
}
