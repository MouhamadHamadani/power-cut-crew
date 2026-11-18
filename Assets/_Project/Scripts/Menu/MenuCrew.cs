using PowerCutCrew.Characters;
using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Menu
{
    /// <summary>
    /// The four crew bodies standing in a row for the Play shot of the main menu (Prompt 12), each in its slot colour, idling: breathing, a little weight shift,
    /// now and then a glance about. The bodies are the Player prefab's crew (assembled by Editor/CharacterSetup); this only turns their parts.
    /// </summary>
    public class MenuCrew : MonoBehaviour
    {
        [SerializeField] private Transform[] _bodies = new Transform[0];

        private Transform[][] _parts;
        private Quaternion[][] _rest;
        private Vector3[] _hips;

        private void Awake()
        {
            int n = CrewAvatar.PartNames.Length;
            _parts = new Transform[_bodies.Length][];
            _rest = new Quaternion[_bodies.Length][];
            _hips = new Vector3[_bodies.Length];
            for (int b = 0; b < _bodies.Length; b++)
            {
                _parts[b] = new Transform[n];
                _rest[b] = new Quaternion[n];
                for (int i = 0; i < n; i++)
                {
                    _parts[b][i] = CrewAvatar.Find(_bodies[b], CrewAvatar.PartNames[i]);
                    _rest[b][i] = _parts[b][i] != null ? _parts[b][i].localRotation : Quaternion.identity;
                }
                if (_parts[b][0] != null) { _hips[b] = _parts[b][0].localPosition; }
                Tint(_bodies[b], b);
            }
        }

        /// <summary>Shirt and sleeves in the slot colour, like CrewAvatar does in the game (a property block, so it is set at run time).</summary>
        private static void Tint(Transform body, int slot)
        {
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] == null || !shared[m].name.StartsWith("ArtTint")) { continue; }
                    r.GetPropertyBlock(block, m);
                    block.SetColor("_BaseColor", PowerCutCrew.Net.NetPlayer.SlotColor(slot));
                    r.SetPropertyBlock(block, m);
                }
            }
        }

        private void Update()
        {
            if (GameSettings.ReduceMotion) { return; }
            CharacterTuning t = CharacterTuning.Instance;
            float now = Time.unscaledTime;
            for (int b = 0; b < _bodies.Length; b++)
            {
                if (_parts[b][0] == null) { continue; }
                CrewPoseAngles pose = CrewPose.Evaluate(0f, 0f, 0f, t);
                float seed = b * 1.37f;
                pose.Lean += Mathf.Sin(now * 1.7f + seed) * 1.5f;                     // breathing
                pose.ArmL += Mathf.Sin(now * 0.9f + seed) * 4f;
                pose.ArmR += Mathf.Sin(now * 0.8f + seed + 1f) * 4f;
                pose.LegL = Mathf.Sin(now * 0.5f + seed) * 2f;                          // weight shift
                pose.LegR = -pose.LegL;
                CrewAvatar.ApplyPose(_parts[b], _rest[b], _hips[b], pose);
                if (_parts[b][2] != null)
                {
                    float look = Mathf.PerlinNoise(now * 0.25f, seed) * 2f - 1f;          // a glance about
                    _parts[b][2].localRotation = _rest[b][2] * Quaternion.Euler(0f, look * 25f, 0f);
                }
            }
        }
    }
}
