using PowerCutCrew.Buildings;
using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Characters
{
    /// <summary>What a neighbor on a balcony is doing.</summary>
    public enum NeighborMood { Calm = 0, Waiting = 1, Waving = 2, Angry = 3 }

    /// <summary>
    /// A neighbor on a balcony or at a window of a gameplay building: only looks, from the building's replicated state. Calm with the mains on, leaning out when the building
    /// waits for power in the cut, waving for a few seconds when the power comes, and shaking a fist over the railing once the building is Angry.
    /// </summary>
    public class NeighborFigure : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public int Building;

        [Tooltip("The main menu's live street (Prompt 12): the menu sets the mood (no building on the network to read it from).")]
        public bool Demo;
        public NeighborMood DemoMood;
        [SerializeField] private Transform _body;
        [SerializeField] private Transform _armL;
        [SerializeField] private Transform _armR;

        private BuildingNet _net;
        private Renderer[] _renderers;
        private bool _home = true;
        private bool _wasPowered;
        private float _waveUntil;
        private float _lean, _raise;
        private Quaternion _bodyRest, _armLRest, _armRRest;

        public NeighborMood Mood { get; private set; }

        public void Bind(Transform body, Transform armL, Transform armR)
        {
            _body = body;
            _armL = armL;
            _armR = armR;
        }

        private void Start()
        {
            if (_body != null) { _bodyRest = _body.localRotation; }
            if (_armL != null) { _armLRest = _armL.localRotation; }
            if (_armR != null) { _armRRest = _armR.localRotation; }
            // a shirt of their own, a skin tone by building
            CharacterTuning t = CharacterTuning.Instance;
            Color shirt = Color.HSVToRGB((Building * 0.31f + transform.position.y * 0.07f) % 1f, 0.35f, 0.8f);
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] == null || !(shared[m].name.StartsWith("ArtTint") || shared[m].name.StartsWith("ArtSkin"))) { continue; }
                    r.GetPropertyBlock(block, m);
                    block.SetColor(BaseColor, shared[m].name.StartsWith("ArtSkin") ? t.SkinTones[(Building + 1) % t.SkinTones.Length] : shirt);
                    r.SetPropertyBlock(block, m);
                }
            }
        }

        /// <summary>The mood for a state (plain rule, unit tested).</summary>
        public static NeighborMood MoodFor(bool powerCut, bool requesting, bool powered, bool angry, bool justGotPower)
        {
            if (angry) { return NeighborMood.Angry; }
            if (justGotPower) { return NeighborMood.Waving; }
            if (powerCut && requesting && !powered) { return NeighborMood.Waiting; }
            return NeighborMood.Calm;
        }

        private BuildingNet Net()
        {
            if (_net != null && _net.IsSpawned && _net.Index == Building) { return _net; }
            _net = null;
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsSpawned && b.Index == Building && (_net == null || b.IsServer)) { _net = b; }
            }
            return _net;
        }

        private void Update()
        {
            CharacterTuning t = CharacterTuning.Instance;
            BuildingNet b = Net();
            bool home = Demo || b == null || b.Active;   // nobody lives in a vacant building yet
            if (_renderers == null) { _renderers = GetComponentsInChildren<Renderer>(true); }
            if (home != _home) { _home = home; foreach (Renderer r in _renderers) { if (r != null) { r.enabled = home; } } }
            bool powered = b != null && b.Powered, requesting = b != null && b.Requesting, angry = b != null && b.Angry;
            if (powered && !_wasPowered && requesting && StreetState.PowerCut) { _waveUntil = Time.time + t.WaveSeconds; }
            _wasPowered = powered;
            Mood = Demo ? DemoMood : MoodFor(StreetState.PowerCut, requesting, powered, angry, Time.time < _waveUntil);

            float lean = Mood == NeighborMood.Angry ? t.AngryLeanDegrees : (Mood == NeighborMood.Waiting ? t.AngryLeanDegrees * 0.5f : 0f);
            float raise = Mood == NeighborMood.Angry || Mood == NeighborMood.Waving ? 1f : 0f;
            _lean = Mathf.MoveTowards(_lean, lean, 60f * Time.deltaTime);
            _raise = Mathf.MoveTowards(_raise, raise, 4f * Time.deltaTime);
            float sway = Mathf.Sin(Time.time * 1.3f + Building) * 1.5f;
            if (_body != null) { _body.localRotation = _bodyRest * Quaternion.Euler(_lean, sway, 0f); }
            // an angry fist pumps forward and back; a wave swings side to side above the head
            float shake = Mood == NeighborMood.Angry ? Mathf.Sin(Time.time * 13f) * 22f : Mathf.Sin(Time.time * 7f) * 28f;
            Quaternion up = Mood == NeighborMood.Angry ? Quaternion.Euler(-125f + shake, 0f, 0f) : Quaternion.Euler(0f, 0f, 150f + shake);
            if (_armR != null) { _armR.localRotation = _armRRest * Quaternion.Slerp(Quaternion.identity, up, _raise); }
            if (_armL != null) { _armL.localRotation = _armLRest * Quaternion.Euler(Mood == NeighborMood.Waiting ? -25f : 0f, 0f, 0f); }
        }
    }
}
