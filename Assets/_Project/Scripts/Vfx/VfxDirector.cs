using System.Collections.Generic;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Economy;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using UnityEngine;

namespace PowerCutCrew.Vfx
{
    /// <summary>
    /// Turns what happens in the game into particle effects, on every machine alike, from the same hooks and replicated state the sound uses: exhaust while the generator runs,
    /// a puff when it starts, coughs and sparks on breakdowns, shimmer over a warm cable, drips and sparks when one melts, snaps or pops out, a stream while fuel is poured,
    /// coins when a building pays, a burst when an upgrade is bought. It never sends anything.
    /// </summary>
    public class VfxDirector : MonoBehaviour
    {
        private static readonly Quaternion Up = Quaternion.LookRotation(Vector3.up);
        private static readonly Quaternion Down = Quaternion.LookRotation(Vector3.down);

        private VfxManager _vfx;
        private Transform _exhaust, _exhaustOwner;

        private void Awake() => _vfx = GetComponent<VfxManager>();

        private void OnEnable()
        {
            BreakdownNet.Sound += OnBreakdown;
            CableNet.Sound += OnCable;
            GeneratorNet.Pulled += OnPulled;
            BuildingNet.RequestPaid += OnPaid;
            UpgradeNet.Upgraded += OnUpgraded;
            Hazards.HazardNet.Spilled += OnSpilled;
            Hazards.HazardNet.Ignited += OnIgnited;
        }

        private void OnSpilled(Vector3 at) => _vfx.Play(VfxId.FuelSplash, at + Vector3.up * 0.05f, Up);
        private void OnIgnited(Vector3 at) => _vfx.Play(VfxId.FireIgnite, at, Up);

        private void UpdateHazards()
        {
            Hazards.HazardNet net = Hazards.HazardNet.Instance;
            _burning.Clear();
            if (net != null && net.IsSpawned)
            {
                for (int i = 0; i < net.PuddleCount; i++)
                {
                    Hazards.PuddleState p = net.GetPuddle(i);
                    if (!p.Burning) { continue; }
                    _burning.Add(p.Id);
                    // the flames cover the puddle (the effect is made for a 0.45 m one) and stay low
                    _vfx.Loop(VfxId.FireLoop, p.Id, true, p.Position + Vector3.up * 0.02f, Up, 1f, Mathf.Max(0.6f, p.Radius / 0.45f));
                }
            }
            foreach (int id in _wasBurning) { if (!_burning.Contains(id)) { _vfx.Loop(VfxId.FireLoop, id, false, default, Up); } }
            _wasBurning.Clear();
            _wasBurning.AddRange(_burning);
            foreach (Hazards.Extinguisher e in Hazards.Extinguisher.All)
            {
                if (e == null) { continue; }
                bool on = e.IsSpawned && e.Spraying;
                Vector3 origin = default, dir = Vector3.forward;
                if (on) { e.SprayPose(out origin, out dir); }
                _vfx.Loop(VfxId.ExtinguisherSprayLoop, e.GetInstanceID(), on, origin, Quaternion.LookRotation(dir));
            }
        }

        private readonly System.Collections.Generic.List<int> _burning = new System.Collections.Generic.List<int>();
        private readonly System.Collections.Generic.List<int> _wasBurning = new System.Collections.Generic.List<int>();

        private void OnDisable()
        {
            BreakdownNet.Sound -= OnBreakdown;
            CableNet.Sound -= OnCable;
            GeneratorNet.Pulled -= OnPulled;
            BuildingNet.RequestPaid -= OnPaid;
            UpgradeNet.Upgraded -= OnUpgraded;
            Hazards.HazardNet.Spilled -= OnSpilled;
            Hazards.HazardNet.Ignited -= OnIgnited;
        }

        /// <summary>The tip of the exhaust pipe of the generator model (or a point above a grey-box generator).</summary>
        private Transform Exhaust(GeneratorNet gen)
        {
            if (_exhaustOwner != gen.transform)
            {
                _exhaustOwner = gen.transform;
                _exhaust = gen.transform.Find("Body/Art/ExhaustPoint");
            }
            return _exhaust;
        }

        private Vector3 ExhaustPosition(GeneratorNet gen)
        {
            Transform e = Exhaust(gen);
            return e != null ? e.position : gen.transform.position + new Vector3(0f, 1.4f, -0.4f);
        }

        // ---------- events (public: tests call them) ----------

        public void OnBreakdown(BreakdownSound sound, Vector3 at)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            BreakdownNet net = BreakdownNet.Instance;
            switch (sound)
            {
                case BreakdownSound.Cough:
                    if (gen != null) { _vfx.Play(VfxId.CoughPuff, ExhaustPosition(gen), Up); _vfx.Play(VfxId.CoughSpark, ExhaustPosition(gen), Up); }
                    break;
                case BreakdownSound.Squeal:
                    if (net != null && net.BeltSlot != null) { _vfx.Play(VfxId.BeltSmoke, net.BeltSlot.position, Up); }
                    break;
                case BreakdownSound.Spark:
                case BreakdownSound.Bang:
                    if (net != null && net.Lever != null)
                    {
                        _vfx.Play(VfxId.BreakerSparks, net.Lever.position, Up);
                        _vfx.Play(VfxId.BreakerArc, net.Lever.position + Vector3.up * 0.1f, Up);
                    }
                    break;
                case BreakdownSound.Hit:
                case BreakdownSound.Clang:
                    _vfx.Play(VfxId.PlugSpark, at, Up);
                    break;
            }
        }

        public void OnCable(CableSound sound, Vector3 at)
        {
            switch (sound)
            {
                case CableSound.PopOut: _vfx.Play(VfxId.PopOutSpark, at, Up); break;
                case CableSound.Snap: _vfx.Play(VfxId.SnapSparks, at, Up); break;
                case CableSound.Pop: _vfx.Play(VfxId.SnapSparks, at, Up); _vfx.Play(VfxId.MeltDrip, at, Down); break;
                case CableSound.Sizzle: _vfx.Play(VfxId.CableSmoke, at, Up); break;
                case CableSound.PlugIn: _vfx.Play(VfxId.PlugSpark, at, Up); break;
            }
        }

        private void OnPulled(PullResult result)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen == null) { return; }
            _vfx.Play(result == PullResult.Started ? VfxId.StartPuff : VfxId.CoughPuff, ExhaustPosition(gen), Up);
        }

        private void OnPaid(BuildingNet building)
        {
            _vfx.Play(VfxId.CoinPop, building.transform.position + Vector3.up * 2.2f - building.transform.forward * 2.4f, Up);
        }

        private void OnUpgraded()
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen != null) { _vfx.Play(VfxId.UpgradeBurst, gen.transform.position + Vector3.up * 1.4f, Up); }
        }

        // ---------- every frame ----------

        private void Update()
        {
            UpdateHazards();
            GeneratorNet gen = GeneratorNet.Instance;
            bool running = gen != null && gen.IsSpawned && gen.IsRunning;
            float load = running && gen.RatedAmps > 0f ? gen.Load / gen.RatedAmps : 0f;
            _vfx.Loop(VfxId.ExhaustLoop, 0, running, running ? ExhaustPosition(gen) : default, Up, 0.45f + 0.55f * Mathf.Clamp01(load));

            CableTuning t = CableTuning.Instance;
            foreach (CableNet cable in CableNet.All)
            {
                if (cable == null || cable.Bodies == null || cable.Bodies.Length == 0) { continue; }
                // the air shimmers over a cable that is warm and not yet smoking (its own smoke takes over from there)
                bool warm = cable.IsSpawned && cable.Heat >= t.WarmHeat && cable.Heat < t.SmokeHeat && cable.State != CableState.Snapped;
                Vector3 mid = cable.Bodies[cable.Bodies.Length / 2].position;
                _vfx.Loop(VfxId.CableShimmerLoop, cable.GetInstanceID(), warm, mid, Up, Mathf.InverseLerp(t.WarmHeat, t.SmokeHeat, cable.Heat));
            }

            _streamsSeen.Clear();
            foreach (FuelCan can in FuelCan.All)
            {
                if (can == null) { continue; }
                bool pouring = can.IsSpawned && can.Pouring;
                Vector3 landing = default;
                if (pouring) { landing = Stream(can, gen); }
                // the splash and drips where it lands (the stream is the line)
                _vfx.Loop(VfxId.PourStreamLoop, can.GetInstanceID(), pouring, landing, Up);
                _vfx.Loop(VfxId.FillDripLoop, can.GetInstanceID(), can.IsSpawned && can.Filling, can.transform.position + Vector3.up * 0.3f, Down);
            }
            foreach (KeyValuePair<int, LineRenderer> kv in _streams)
            {
                if (kv.Value != null && !_streamsSeen.Contains(kv.Key) && kv.Value.enabled) { kv.Value.enabled = false; }   // stopped pouring, or the can is gone
            }
        }

        // ---------- the pour stream (Prompt 11, bug 1) ----------

        /// <summary>Where the spout is on the can (can space, from tools/blender/props.py jerrycan).</summary>
        private static readonly Vector3 SpoutLocal = new Vector3(0.16f, 0.25f, 0f);

        private readonly Dictionary<int, LineRenderer> _streams = new Dictionary<int, LineRenderer>();
        private readonly HashSet<int> _streamsSeen = new HashSet<int>();
        private Transform _pourPoint;
        private GeneratorNet _pourPointOf;

        /// <summary>
        /// A thin fuel-coloured stream from the spout to where the fuel lands: into the tank cap when the can is over it and close enough for nothing to spill,
        /// otherwise onto the ground under the spout (where the puddle forms). Returns the landing point.
        /// </summary>
        private Vector3 Stream(FuelCan can, GeneratorNet gen)
        {
            Vector3 spout = can.transform.TransformPoint(SpoutLocal);
            Vector3 landing = new Vector3(spout.x, 0.02f, spout.z);
            if (gen != null)
            {
                if (_pourPointOf != gen) { _pourPointOf = gen; _pourPoint = Find(gen.transform, "PourPoint"); }
                if (_pourPoint != null)
                {
                    Vector2 flat = new Vector2(spout.x - _pourPoint.position.x, spout.z - _pourPoint.position.z);
                    float fromGenerator = Vector2.Distance(new Vector2(can.transform.position.x, can.transform.position.z), new Vector2(gen.transform.position.x, gen.transform.position.z));
                    bool clean = Hazards.HazardTuning.Instance.PourEfficiency(fromGenerator) > 0.99f;
                    if (clean && flat.magnitude < 0.9f && spout.y > _pourPoint.position.y) { landing = _pourPoint.position; }
                }
            }
            int key = can.GetInstanceID();
            _streamsSeen.Add(key);
            if (!_streams.TryGetValue(key, out LineRenderer line) || line == null)
            {
                line = new GameObject("PourStream").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.positionCount = 6;
                line.useWorldSpace = true;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(1f, 0.016f));
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                ParticleSystem splash = VfxLibrary.Instance != null ? VfxLibrary.Instance.Get(VfxId.PourStreamLoop) : null;
                if (splash != null) { line.sharedMaterial = splash.GetComponent<ParticleSystemRenderer>().sharedMaterial; }
                line.startColor = new Color(0.95f, 0.66f, 0.18f, 0.9f);
                line.endColor = new Color(0.9f, 0.55f, 0.12f, 0.75f);
                _streams[key] = line;
            }
            line.enabled = true;
            // a short arc: it leaves the spout sideways and falls
            Vector3 out1 = spout + can.transform.right * 0.06f;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (float)(line.positionCount - 1);
                Vector3 a = Vector3.Lerp(spout, out1, t), b = Vector3.Lerp(out1, landing, t);
                line.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.right * (Mathf.Sin(Time.time * 37f + i) * 0.004f));
            }
            return landing;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) { return root; }
            foreach (Transform child in root)
            {
                Transform found = Find(child, name);
                if (found != null) { return found; }
            }
            return null;
        }
    }
}
