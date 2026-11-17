using System;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Generator
{
    /// <summary>
    /// Thin network wrapper of the <see cref="GeneratorModel"/>: the host runs the model every physics step and
    /// publishes the state at once and fuel / heat / load as quantised values at a low rate, only when they changed.
    /// Clients just read the NetworkVariables (panel, prompts).
    /// </summary>
    public class GeneratorNet : NetworkBehaviour
    {
        public static GeneratorNet Instance { get; private set; }

        /// <summary>Every machine: the state changed (previous, now). Sound and effects hang on this.</summary>
        public static event Action<GeneratorState, GeneratorState> StateChanged;

        /// <summary>Every machine: somebody pulled the cord and this came of it.</summary>
        public static event Action<PullResult> Pulled;

        [SerializeField] private Transform[] _outlets;
        [SerializeField] private Transform _cordPoint;
        [SerializeField] private ParticleSystem _sputter;

        private readonly NetworkVariable<byte> _state = new NetworkVariable<byte>((byte)GeneratorState.Off);
        private readonly NetworkVariable<float> _fuel = new NetworkVariable<float>();
        private readonly NetworkVariable<float> _heat = new NetworkVariable<float>();
        private readonly NetworkVariable<float> _load = new NetworkVariable<float>();

        private GeneratorModel _model;
        private System.Random _rng;
        private float _nextSync;
        private float _shake;

        /// <summary>Host: which cable feeds which socket.</summary>
        public PowerGrid Grid { get; } = new PowerGrid();

        [SerializeField] private GameObject[] _outletCovers;

        /// <summary>Host: an outlet was opened (an upgrade); a fresh cable belongs on it.</summary>
        public event Action<int> OutletOpened;

        /// <summary>All the outlets of the housing; only the first <see cref="OutletCount"/> are open.</summary>
        public Transform[] Outlets => _outlets;

        /// <summary>How many outlets are open: the upgrade, or the start count when there is no shop.</summary>
        public int OutletCount
        {
            get
            {
                IUpgradeLevels levels = UpgradeLevels.Current;
                int open = levels != null ? levels.OutletCount : GeneratorTuning.Instance.StartOutlets;
                return Mathf.Clamp(open, 1, _outlets.Length);
            }
        }
        public Transform CordPoint => _cordPoint;

        public GeneratorState State => IsServer && _model != null ? _model.State : (GeneratorState)_state.Value;
        public float Fuel => IsServer && _model != null ? _model.Fuel : _fuel.Value;
        public float Heat => IsServer && _model != null ? _model.Heat : _heat.Value;
        public float Load => IsServer && _model != null ? _model.LoadAmps : _load.Value;
        public float Capacity => UpgradeLevels.Current != null ? UpgradeLevels.Current.TankCapacity : GeneratorTuning.Instance.Capacity;
        public float RatedAmps => UpgradeLevels.Current != null ? UpgradeLevels.Current.RatedAmps : GeneratorTuning.Instance.RatedAmps;
        public bool IsRunning => State == GeneratorState.Running;

        /// <summary>Every machine: the heat bar pulses red (the breakdowns set it while the fan belt is gone).</summary>
        public bool HeatAlarm { get; set; }

        /// <summary>Host: running and not coughing (a sputtering engine delivers nothing for a moment).</summary>
        public bool OutputLive => _model != null && _model.OutputLive;

        /// <summary>Host: the engine is running but coughing right now.</summary>
        public bool InDip => _model != null && _model.State == GeneratorState.Running && _model.OutputDip;

        /// <summary>Host: does this socket have power right now (a cable from a live outlet, the output alive).</summary>
        public bool Feeds(int socketId) => Grid.IsPowered(socketId, OutputLive);
        public GeneratorModel Model => _model;

        private void Awake()
        {
            if (Instance == null) { Instance = this; }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) { Instance = null; }
        }

        public override void OnNetworkSpawn()
        {
            // the host's instance wins if two network managers live in one process (in-process tests)
            if (IsServer || Instance == null || !Instance.IsServer) { Instance = this; }
            _state.OnValueChanged += (previous, now) =>
            {
                if (Instance != this) { return; }
                if ((GeneratorState)now == GeneratorState.Running && (GeneratorState)previous != GeneratorState.Running) { Pulled?.Invoke(PullResult.Started); }
                StateChanged?.Invoke((GeneratorState)previous, (GeneratorState)now);
            };
            if (!IsServer) { return; }
            GeneratorTuning t = GeneratorTuning.Instance;
            _model = new GeneratorModel(t.ToSettings(), t.StartFuel);
            _rng = new System.Random(LaunchArgs.Seed * 7919 + 13);
            _openOutlets = OutletCount;
            ApplyUpgrades();
            Publish(true);
        }

        /// <summary>Host: back to the scene defaults (off, start fuel, cold, nothing plugged in) for the next shift.</summary>
        public void HostReset()
        {
            GeneratorTuning t = GeneratorTuning.Instance;
            _model = new GeneratorModel(t.ToSettings(), t.StartFuel);
            Grid.DisconnectAll();
            Grid.ResetTrips();
            _tuned = default;
            ApplyUpgrades();
            Publish(true);
        }

        public Vector3 OutletPosition(int outlet) => _outlets[outlet].position;

        // ---------- host actions ----------

        public PullResult HostPull(int playerId)
        {
            PullResult r = _model.Pull(_rng.NextDouble());
            switch (r)
            {
                case PullResult.Started:
                    NetMetrics.Count("pullsOk");
                    Debug.Log($"[Gen] started by player {playerId}");
                    break;
                case PullResult.Failed:
                case PullResult.NoFuel:
                case PullResult.Locked:
                    NetMetrics.Count("pullsFail");
                    SputterRpc((byte)r);
                    break;
            }
            Publish(true);
            return r;
        }

        public bool HostStop()
        {
            bool stopped = _model.Stop();
            if (stopped) { Debug.Log("[Gen] turned off"); Publish(true); }
            return stopped;
        }

        public float HostAddFuel(float amount)
        {
            float accepted = _model.AddFuel(amount);
            if (accepted > 0f) { Publish(false); }
            return accepted;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || _model == null) { return; }
            ApplyUpgrades();
            GeneratorState before = _model.State;
            _model.Tick(Time.fixedDeltaTime, Grid.Load);
            if (_model.State != before)
            {
                if (_model.State == GeneratorState.Overheated) { NetMetrics.Count("overheats"); Debug.Log("[Gen] overheated"); }
                if (_model.State == GeneratorState.OutOfFuel) { NetMetrics.Count("outOfFuel"); Debug.Log("[Gen] out of fuel"); }
                Publish(true);
            }
            else
            {
                Publish(false);
            }
        }

        /// <summary>State goes out at once when it changed; the numbers at most 4 Hz and only when their quantised value changed.</summary>
        private void Publish(bool force)
        {
            byte state = (byte)_model.State;
            if (_state.Value != state) { _state.Value = state; }
            if (!force && Time.unscaledTime < _nextSync) { return; }
            _nextSync = Time.unscaledTime + 1f / Mathf.Max(0.1f, GeneratorTuning.Instance.SyncRateHz);
            float fuel = Mathf.Round(_model.Fuel * 2f) / 2f;
            float heat = Mathf.Round(_model.Heat);
            float load = Mathf.Round(_model.LoadAmps * 10f) / 10f;
            if (!Mathf.Approximately(fuel, _fuel.Value)) { _fuel.Value = fuel; }
            if (!Mathf.Approximately(heat, _heat.Value)) { _heat.Value = heat; }
            if (!Mathf.Approximately(load, _load.Value)) { _load.Value = load; }
        }

        // ---------- everybody: sputter ----------

        [Rpc(SendTo.Everyone)]
        private void SputterRpc(byte result)
        {
            Debug.Log($"[Gen] sputter ({(PullResult)result})");
            if (Instance == this) { Pulled?.Invoke((PullResult)result); }
            if (_sputter != null) { _sputter.Play(); }
            _shake = 0.35f;
        }

        // ---------- upgrades ----------

        private int _openOutlets;
        private Vector3 _tuned;

        /// <summary>Host: the tank, the rating and the fan of the model follow the upgrades; a newly opened outlet is announced.</summary>
        private void ApplyUpgrades()
        {
            IUpgradeLevels levels = UpgradeLevels.Current;
            if (levels != null)
            {
                var now = new Vector3(levels.TankCapacity, levels.RatedAmps, levels.CoolingFactor);
                if (now != _tuned)
                {
                    _tuned = now;
                    _model.Tune(now.x, now.y, now.z);
                }
            }
            int open = OutletCount;
            if (open > _openOutlets)
            {
                for (int i = _openOutlets; i < open; i++) { OutletOpened?.Invoke(i); }
                _openOutlets = open;
            }
        }

        /// <summary>Every machine: the covers sit on the outlets that are not open yet.</summary>
        private void ShowOutlets()
        {
            int open = OutletCount;
            for (int i = 0; i < _outlets.Length; i++)
            {
                if (_outlets[i] != null && _outlets[i].gameObject.activeSelf != (i < open)) { _outlets[i].gameObject.SetActive(i < open); }
                if (_outletCovers != null && i < _outletCovers.Length && _outletCovers[i] != null && _outletCovers[i].activeSelf != (i >= open)) { _outletCovers[i].SetActive(i >= open); }
            }
        }

        private void Update()
        {
            ShowOutlets();
            if (_shake > 0f)
            {
                _shake -= Time.deltaTime;
                float k = Mathf.Max(0f, _shake) / 0.35f;
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 3f * k);
            }
            else if (transform.localRotation != Quaternion.identity)
            {
                transform.localRotation = Quaternion.identity;
            }
        }
    }
}
