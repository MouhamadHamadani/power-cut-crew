using System.Collections.Generic;
using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Buildings
{
    /// <summary>
    /// The dressed version of a gameplay building, placed in the street scene where building <see cref="Index"/> spawns. It is only looks: the networked building keeps the
    /// collider and the rules and hides its grey box when one of these stands in its place. The windows, the sign strip and the lights it owns are lit from the replicated
    /// state of the building: warm when it has power (or while the mains are still on), dark in the cut, flickering when the engine sputters or the neighbors are Angry.
    /// </summary>
    public class BuildingDress : MonoBehaviour
    {
        private static readonly Dictionary<int, BuildingDress> _byIndex = new Dictionary<int, BuildingDress>();
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public int Index;
        [Tooltip("Window panes (the Window material): emission follows the power.")]
        public Renderer[] Windows = new Renderer[0];
        [Tooltip("Lit strips of signs and lamps (the Glow material).")]
        public Renderer[] Glows = new Renderer[0];
        public Color LitColor = new Color(1f, 0.78f, 0.38f);
        public float LitIntensity = 2.2f;
        public Color DarkBase = new Color(0.07f, 0.09f, 0.13f);

        [Tooltip("The main menu's live street (Prompt 12): no network, the menu says whether this building has power in a cut.")]
        public bool Demo;
        public bool DemoPowered;
        public bool DemoAngry;

        private MaterialPropertyBlock _block;
        private BuildingNet _building;
        private float _level = -1f;
        private float _seed;

        public static BuildingDress For(int index) => _byIndex.TryGetValue(index, out BuildingDress d) ? d : null;

        /// <summary>How lit the building is right now, 0..1 (what the last frame showed).</summary>
        public float Level => Mathf.Max(0f, _level);

        /// <summary>Its building is a vacant slot this shift (dark, nobody home).</summary>
        public bool Vacant { get; private set; }

        private void OnEnable()
        {
            _byIndex[Index] = this;
            _block = new MaterialPropertyBlock();
            _seed = Index * 17.3f;
        }

        private void OnDisable()
        {
            if (For(Index) == this) { _byIndex.Remove(Index); }
        }

        private BuildingNet Building()
        {
            if (_building != null && _building.IsSpawned && _building.Index == Index) { return _building; }
            _building = null;
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsSpawned && b.Index == Index && (_building == null || b.IsServer)) { _building = b; }
            }
            return _building;
        }

        /// <summary>The light level for a state (plain rule, unit tested): the mains light everything before and after the cut; in the cut only power does; Angry flickers.</summary>
        public static float LevelFor(bool powerCut, bool powered, bool angry, float flicker01)
        {
            if (!powerCut) { return 1f; }
            if (!powered) { return 0f; }
            return angry ? (flicker01 > 0.45f ? 1f : 0.15f) : 1f;
        }

        private void Update()
        {
            BuildingNet b = Demo ? null : Building();
            bool powered = Demo ? DemoPowered : b != null && b.Powered;
            bool angry = Demo ? DemoAngry : b != null && b.Angry;
            float flicker = Mathf.PerlinNoise(Time.time * 9f, _seed);
            Vacant = b != null && !b.Active;
            float target = Vacant ? 0f : LevelFor(StreetState.PowerCut, powered, angry, flicker);   // a vacant building stays dark, mains or not
            // lights come on with a short warm-up and go out at once (a sputtering engine makes them blink through the powered state itself)
            float level = target >= _level ? Mathf.MoveTowards(Mathf.Max(0f, _level), target, Time.deltaTime * 6f) : target;
            if (Mathf.Approximately(level, _level)) { return; }
            _level = level;
            Color emission = LitColor * (LitIntensity * level);
            Color baseColor = Color.Lerp(DarkBase, LitColor, level);
            foreach (Renderer r in Windows) { Apply(r, baseColor, emission); }
            foreach (Renderer r in Glows) { Apply(r, baseColor, emission); }
        }

        private void Apply(Renderer r, Color baseColor, Color emission)
        {
            if (r == null) { return; }
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, baseColor);
            _block.SetColor(EmissionColor, emission);
            r.SetPropertyBlock(_block);
        }
    }
}
