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
                    _vfx.Loop(VfxId.FireLoop, p.Id, true, p.Position, Up, Mathf.Clamp01(0.5f + p.Radius * 0.4f));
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

            foreach (FuelCan can in FuelCan.All)
            {
                if (can == null) { continue; }
                bool pouring = can.IsSpawned && can.Pouring;
                _vfx.Loop(VfxId.PourStreamLoop, can.GetInstanceID(), pouring, can.transform.position + Vector3.up * 0.25f, Down);
                _vfx.Loop(VfxId.FillDripLoop, can.GetInstanceID(), can.IsSpawned && can.Filling, can.transform.position + Vector3.up * 0.3f, Down);
            }
        }
    }
}
