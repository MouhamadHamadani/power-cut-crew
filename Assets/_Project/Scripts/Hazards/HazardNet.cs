using System;
using System.Collections.Generic;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>A puddle as every machine knows it: where, how big, on fire or not. Burn time and flame strength stay on the host.</summary>
    public struct PuddleState : INetworkSerializable, IEquatable<PuddleState>
    {
        public ushort Id;
        public float X, Z;
        public byte RadiusSteps;   // 2 cm steps: up to 5.1 m
        public bool Burning;

        public float Radius => RadiusSteps * 0.02f;
        public Vector3 Position => new Vector3(X, 0f, Z);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref X);
            serializer.SerializeValue(ref Z);
            serializer.SerializeValue(ref RadiusSteps);
            serializer.SerializeValue(ref Burning);
        }

        public bool Equals(PuddleState o) => Id == o.Id && X.Equals(o.X) && Z.Equals(o.Z) && RadiusSteps == o.RadiusSteps && Burning == o.Burning;
    }

    /// <summary>
    /// Spills and fire on the network. The host runs the <see cref="HazardModel"/>: fuel that misses the tank or leaves a can that lands hard becomes a puddle, sparks and a
    /// nearly overheated generator light puddles, fire heats the generator and makes the buildings next to it lose patience faster. The puddles go out as one small
    /// NetworkList (written only when one changes), so a late joiner sees them; every machine draws the puddles and slows its own player in a fire from that list.
    /// </summary>
    public class HazardNet : NetworkBehaviour
    {
        public static HazardNet Instance { get; private set; }

        /// <summary>Every machine: fuel landed here / a puddle caught fire here / a fire was sprayed out here.</summary>
        public static event Action<Vector3> Spilled;
        public static event Action<Vector3> Ignited;
        public static event Action<Vector3> PutOut;

        /// <summary>This machine: its own player walked into a fire.</summary>
        public static event Action Stumbled;

        /// <summary>-hazards off: no puddles, no fire, no extinguisher.</summary>
        public static bool Disabled => LaunchArgs.Get("-hazards") == "off";

        [SerializeField] private Material _puddleMaterial;
        private ExtinguisherRefill _refill;

        private NetworkList<PuddleState> _puddles;
        private HazardModel _model;
        private readonly Dictionary<ushort, Transform> _decals = new Dictionary<ushort, Transform>();
        private readonly Dictionary<ushort, bool> _burning = new Dictionary<ushort, bool>();
        private readonly Stack<Transform> _spare = new Stack<Transform>();
        private readonly List<ushort> _gone = new List<ushort>();
        private readonly Light[] _fireLights = new Light[2];
        private readonly List<PuddleState> _fireOrder = new List<PuddleState>();
        private float _nextSync, _nextCans, _cutClock, _spillAt = -1f, _sparkAt = -1f;
        private bool _wasCut, _inFire;
        private float _pourMissed;

        /// <summary>The hook by the crate where the extinguisher is refilled (on the generator).</summary>
        public Transform RefillPoint
        {
            get
            {
                if (_refill == null) { _refill = FindFirstObjectByType<ExtinguisherRefill>(); }
                return _refill != null ? _refill.transform : transform;
            }
        }
        public int PuddleCount => _puddles != null ? _puddles.Count : 0;
        public PuddleState GetPuddle(int i) => _puddles[i];

        /// <summary>Host: the rules and the numbers for the summary.</summary>
        public HazardModel Model => _model;
        public int FiresPutOut => _model != null ? _model.FiresPutOut : 0;
        public int FiresStarted => _model != null ? _model.FiresStarted : 0;

        public int BurningCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < PuddleCount; i++) { if (_puddles[i].Burning) { n++; } }
                return n;
            }
        }

        /// <summary>The burning puddle nearest to a point (false when nothing burns).</summary>
        public bool NearestFire(Vector3 from, out PuddleState fire)
        {
            fire = default;
            float best = float.MaxValue;
            for (int i = 0; i < PuddleCount; i++)
            {
                PuddleState p = _puddles[i];
                float d = (p.Position - from).sqrMagnitude;
                if (p.Burning && d < best) { best = d; fire = p; }
            }
            return best < float.MaxValue;
        }

        private void Awake()
        {
            _puddles = new NetworkList<PuddleState>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer || Instance == null || !Instance.IsServer) { Instance = this; }
            _puddles.OnListChanged += OnListChanged;
            if (!IsServer) { return; }
            HazardTuning t = HazardTuning.Instance;
            _model = new HazardModel(t.ToSettings());
            GeneratorTank.PourEfficiency = PourEfficiency;
            GeneratorTank.Spilled += OnPourSpilled;
            CableNet.Sound += OnCableSound;
            BreakdownNet.Sound += OnBreakdownSound;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                GeneratorTank.PourEfficiency = null;
                GeneratorTank.Spilled -= OnPourSpilled;
                CableNet.Sound -= OnCableSound;
                BreakdownNet.Sound -= OnBreakdownSound;
                GeneratorNet gen = GeneratorNet.Instance;
                if (gen != null && gen.Model != null) { gen.Model.ExternalHeatPerSecond = 0f; }
            }
            if (Instance == this)
            {
                Instance = null;
                PlayerController.ExternalSpeedFactor = 1f;
                StreetState.ExtraLights = 0;
            }
            foreach (Transform d in _decals.Values) { if (d != null) { Destroy(d.gameObject); } }
            _decals.Clear();
        }

        private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

        // ---------- host: where fuel and sparks come from ----------

        private static float PourEfficiency(Vector3 player)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            return gen == null ? 1f : HazardTuning.Instance.PourEfficiency(Vector2.Distance(Flat(player), Flat(gen.transform.position)));
        }

        private void OnPourSpilled(Vector3 player, float liters)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            // what misses the tank lands between the player and the generator
            Vector3 at = gen != null ? Vector3.Lerp(gen.transform.position, player, 0.55f) : player;
            NetMetrics.Accumulate("spilledPouring", liters);
            // a pour misses a little every tick: it lands as one puddle once a litre has come together
            _pourMissed += liters;
            if (_pourMissed < 1f) { return; }
            HostSpill(at, _pourMissed);
            _pourMissed = 0f;
        }

        private void OnCableSound(CableSound sound, Vector3 at)
        {
            if (sound == CableSound.Pop || sound == CableSound.PopOut) { HostSpark(at); }
        }

        private void OnBreakdownSound(BreakdownSound sound, Vector3 at)
        {
            if (sound != BreakdownSound.Bang) { return; }
            BreakdownNet net = BreakdownNet.Instance;
            HostSpark(net != null && net.Lever != null ? net.Lever.position : at);
        }

        /// <summary>Host: fuel lands on the ground here.</summary>
        public void HostSpill(Vector3 at, float liters)
        {
            if (!IsServer || _model == null) { return; }
            if (_model.Spill(Flat(at), liters) == null) { return; }
            NetMetrics.Count("spills");
            Debug.Log($"[Hazard] {liters:F1} of fuel spilled at ({at.x:F1}, {at.z:F1}): {_model.Puddles.Count} puddle(s)");
            Publish();
        }

        /// <summary>Host: a spark here. A puddle beside it catches fire.</summary>
        public bool HostSpark(Vector3 at)
        {
            if (!IsServer || _model == null || !_model.Spark(Flat(at))) { return false; }
            NetMetrics.Count("fires");
            Debug.Log($"[Hazard] a spark at ({at.x:F1}, {at.z:F1}) lit a puddle: {_model.BurningCount} burning");
            Publish();
            return true;
        }

        /// <summary>Host: spray lands here for dt seconds.</summary>
        public bool HostExtinguish(Vector3 at, float dt)
        {
            if (!IsServer || _model == null) { return false; }
            HazardTuning t = HazardTuning.Instance;
            bool hit = _model.Extinguish(Flat(at), t.SprayRadius, dt, out HazardEvent events);
            if ((events & HazardEvent.PutOut) != 0)
            {
                NetMetrics.Count("firesPutOut");
                Debug.Log($"[Hazard] a fire was put out: {_model.FiresPutOut} so far, {_model.BurningCount} still burning");
                PutOutRpc(at);
                Publish();
            }
            return hit;
        }

        /// <summary>Host: the shift begins (clean street, fresh numbers) or the street is reset between shifts.</summary>
        public void HostBeginShift()
        {
            if (!IsServer || _model == null) { return; }
            _model.Clear();
            _model.ResetStats();
            _spillAt = LaunchArgs.Has("-spill") ? LaunchArgs.GetFloat("-spillat", 25f) : -1f;
            _sparkAt = -1f;
            _cutClock = 0f;
            Publish();
        }

        public void HostReset()
        {
            if (!IsServer || _model == null) { return; }
            _model.Clear();
            Publish();
            foreach (Extinguisher e in Extinguisher.All) { if (e != null && e.IsServer) { e.HostHome(); } }
        }

        // ---------- host: every physics step ----------

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || _model == null) { return; }
            HazardTuning t = HazardTuning.Instance;
            float dt = Time.fixedDeltaTime;
            GeneratorNet gen = GeneratorNet.Instance;
            Vector2 genAt = gen != null ? Flat(gen.transform.position) : new Vector2(9999f, 9999f);
            HazardEvent events = _model.Tick(dt, genAt, gen != null ? gen.Heat : 0f);
            if ((events & HazardEvent.Ignited) != 0) { NetMetrics.Count("fires"); Debug.Log("[Hazard] the hot generator lit the puddle beside it"); }
            if ((events & HazardEvent.Spread) != 0) { NetMetrics.Count("fires"); NetMetrics.Count("fireSpread"); }
            if ((events & HazardEvent.BurnedOut) != 0) { NetMetrics.Count("firesBurnedOut"); }
            if (gen != null && gen.Model != null) { gen.Model.ExternalHeatPerSecond = _model.GeneratorHeat(genAt); }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsServer && b.Model != null) { b.Model.FireFallScale = _model.FireNear(Flat(b.transform.position), t.BuildingAngerRange) ? t.BuildingAngerFactor : 1f; }
            }
            if (events != HazardEvent.None || Time.unscaledTime >= _nextSync) { Publish(); }

            if (Time.time >= _nextCans)
            {
                _nextCans = Time.time + 1f;
                foreach (FuelCan can in FuelCan.All)
                {
                    if (can != null && can.IsServer && can.GetComponent<CanSpillSensor>() == null) { can.gameObject.AddComponent<CanSpillSensor>(); }
                }
            }
            TickForcedSpill(dt, gen);
        }

        /// <summary>-spill: a puddle beside the generator a while into each shift, and a spark on it a moment later (the bots then fetch the extinguisher).</summary>
        private void TickForcedSpill(float dt, GeneratorNet gen)
        {
            if (!StreetState.PowerCut) { _wasCut = false; return; }
            if (!_wasCut) { _wasCut = true; _cutClock = 0f; }
            _cutClock += dt;
            if (gen == null) { return; }
            Vector3 at = gen.transform.position + new Vector3(2.6f, 0f, 1.4f);
            if (_spillAt >= 0f && _cutClock >= _spillAt)
            {
                _spillAt = -1f;
                _sparkAt = _cutClock + 1.5f;
                HostSpill(at, 8f);
            }
            if (_sparkAt >= 0f && _cutClock >= _sparkAt)
            {
                _sparkAt = -1f;
                HostSpark(at);
            }
        }

        private void Publish()
        {
            _nextSync = Time.unscaledTime + 1f / Mathf.Max(0.5f, HazardTuning.Instance.SyncRateHz);
            IReadOnlyList<Puddle> puddles = _model.Puddles;
            for (int i = 0; i < puddles.Count; i++)
            {
                Puddle p = puddles[i];
                var state = new PuddleState { Id = (ushort)p.Id, X = Mathf.Round(p.Position.x * 20f) / 20f, Z = Mathf.Round(p.Position.y * 20f) / 20f, RadiusSteps = (byte)Mathf.Clamp(Mathf.RoundToInt(p.Radius / 0.02f), 1, 255), Burning = p.Burning };
                if (i >= _puddles.Count) { _puddles.Add(state); }
                else if (!_puddles[i].Equals(state)) { _puddles[i] = state; }
            }
            while (_puddles.Count > puddles.Count) { _puddles.RemoveAt(_puddles.Count - 1); }
        }

        [Rpc(SendTo.Everyone)]
        private void PutOutRpc(Vector3 at)
        {
            if (Instance == this) { PutOut?.Invoke(at); }
        }

        // ---------- every machine: what it looks like, and stumbling through a fire ----------

        private void OnListChanged(NetworkListEvent<PuddleState> change)
        {
            // the list is small and changes rarely: the pictures are simply brought in line with it
            Draw();
        }

        private Transform Decal()
        {
            if (_spare.Count > 0)
            {
                Transform spare = _spare.Pop();
                spare.gameObject.SetActive(true);
                return spare;
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "FuelPuddle";
            Destroy(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            if (_puddleMaterial != null) { renderer.sharedMaterial = _puddleMaterial; }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private void Draw()
        {
            bool speaks = Instance == this;
            _gone.Clear();
            foreach (ushort id in _decals.Keys) { _gone.Add(id); }
            for (int i = 0; i < _puddles.Count; i++)
            {
                PuddleState p = _puddles[i];
                _gone.Remove(p.Id);
                if (!_decals.TryGetValue(p.Id, out Transform decal))
                {
                    decal = Decal();
                    _decals[p.Id] = decal;
                    _burning[p.Id] = false;
                    if (speaks) { Spilled?.Invoke(p.Position); }
                }
                decal.position = new Vector3(p.X, 0.016f + (p.Id % 5) * 0.001f, p.Z);
                decal.localScale = new Vector3(p.Radius * 2f, 0.003f, p.Radius * 2f);
                if (p.Burning && !_burning[p.Id] && speaks) { Ignited?.Invoke(p.Position); }
                _burning[p.Id] = p.Burning;
            }
            foreach (ushort id in _gone)
            {
                Transform decal = _decals[id];
                _decals.Remove(id);
                _burning.Remove(id);
                if (decal == null) { continue; }
                decal.gameObject.SetActive(false);
                _spare.Push(decal);
            }
        }

        private void Update()
        {
            if (!IsSpawned || Instance != this) { return; }
            HazardTuning t = HazardTuning.Instance;
            // a flickering warm light on each fire, the two nearest the camera at most (the street's light budget)
            Camera cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            int lit = 0;
            _fireOrder.Clear();
            for (int i = 0; i < PuddleCount; i++) { if (_puddles[i].Burning) { _fireOrder.Add(_puddles[i]); } }
            _fireOrder.Sort((a, b) => (a.Position - eye).sqrMagnitude.CompareTo((b.Position - eye).sqrMagnitude));
            for (int n = 0; n < _fireLights.Length; n++)
            {
                bool on = n < _fireOrder.Count && !Application.isBatchMode;
                if (on && _fireLights[n] == null)
                {
                    Light l = _fireLights[n] = new GameObject("FireLight" + n).AddComponent<Light>();
                    l.transform.SetParent(transform, false);
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.55f, 0.18f);
                    l.shadows = LightShadows.None;
                }
                if (_fireLights[n] == null) { continue; }
                _fireLights[n].enabled = on;
                if (!on) { continue; }
                PuddleState fire = _fireOrder[n];
                _fireLights[n].transform.position = fire.Position + Vector3.up * 0.55f;
                _fireLights[n].range = 5f + fire.Radius * 3f;
                _fireLights[n].intensity = (9f + Mathf.PerlinNoise(Time.time * 11f, n * 3.7f) * 7f) * Mathf.Clamp(fire.Radius / 0.6f, 0.7f, 1.6f);
                lit++;
            }
            StreetState.ExtraLights = lit;

            // nobody is hurt by fire: this machine's own player just cannot run through it
            NetPlayer me = NetPlayer.Local;
            bool inFire = false;
            if (me != null)
            {
                Vector3 at = me.transform.position;
                for (int i = 0; i < _puddles.Count && !inFire; i++)
                {
                    PuddleState p = _puddles[i];
                    inFire = p.Burning && Vector2.Distance(Flat(at), new Vector2(p.X, p.Z)) <= p.Radius + t.StumbleRange;
                }
            }
            PlayerController.ExternalSpeedFactor = inFire ? t.StumbleFactor : 1f;
            if (inFire && !_inFire) { Stumbled?.Invoke(); NetMetrics.Count("stumbles"); }
            _inFire = inFire;
        }
    }
}
