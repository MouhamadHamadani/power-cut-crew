using System.Collections.Generic;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Buildings
{
    /// <summary>What a neighbor shouts about.</summary>
    public enum BubbleTrigger : byte { Request = 0, Unpowered = 1, Spike = 2, Angry = 3, Sputter = 4, Belt = 5, Breaker = 6, Melt = 7, Sabotage = 8, Recovered = 9 }

    /// <summary>How a marker looks: a building's four moods, or a generator breakdown (the shift puts these on the generator).</summary>
    public enum MarkerState : byte { Quiet = 0, Powered = 1, Unpowered = 2, Angry = 3, Breakdown = 4 }

    /// <summary>
    /// A building: the host runs its <see cref="BuildingModel"/> (the <see cref="BuildingDirector"/> ticks it), the state goes out as NetworkVariables
    /// (changes at once, happiness quantised and at most 4 Hz), and every machine draws the marker, the window lights and the speech bubble from them.
    /// Building i owns socket i.
    /// </summary>
    public class BuildingNet : NetworkBehaviour
    {
        public static readonly List<BuildingNet> All = new List<BuildingNet>();
        public const int LinesPerTrigger = 4;

        /// <summary>Every machine: a building turned Angry.</summary>
        public static event System.Action<BuildingNet> BecameAngry;

        /// <summary>Every machine: a neighbor says a line.</summary>
        public static event System.Action<BuildingNet, BubbleTrigger> BubbleShown;

        /// <summary>Every machine: a request window ended and the building was not Angry (it paid).</summary>
        public static event System.Action<BuildingNet> RequestPaid;

        /// <summary>The copy that counts in this process (the host's when two network managers live in one process, as in tests).</summary>
        private bool Primary
        {
            get
            {
                if (IsServer) { return true; }
                foreach (BuildingNet b in All) { if (b != this && b.Index == Index && b.IsServer) { return false; } }
                return true;
            }
        }

        [SerializeField] private BuildingMarker _marker;
        [SerializeField] private BuildingBubble _bubble;
        [SerializeField] private Renderer[] _windows;
        [SerializeField] private Material _windowLit;
        [SerializeField] private Material _windowDark;
        [Header("Layout (the height comes from the tuning entry)")]
        [SerializeField] private Transform _body;
        [Tooltip("The world anchor of the screen-space marker and bubble (the marker UI follows it).")]
        [SerializeField] private Transform _markerRoot;
        [SerializeField] private int _windowColumns = 3;
        [SerializeField] private float _windowRowSpacing = 1.5f;

        private readonly NetworkVariable<int> _index = new NetworkVariable<int>(-1);
        // _angry is declared before _window: when both change in one tick, the window callback already sees the new mood (no "paid" for a window lost to anger)
        private readonly NetworkVariable<bool> _angry = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<byte> _window = new NetworkVariable<byte>((byte)DemandWindow.Quiet);
        private readonly NetworkVariable<bool> _spiking = new NetworkVariable<bool>(false);
        // seconds of Angry cooldown that are left, in quarter seconds (0 when not cooling down)
        private readonly NetworkVariable<byte> _cooldown = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<byte> _happiness = new NetworkVariable<byte>(70);
        private readonly NetworkVariable<int> _bubbleId = new NetworkVariable<int>(0);
        private readonly NetworkVariable<byte> _bubbleTrigger = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<byte> _bubbleLine = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<float> _bubbleStart = new NetworkVariable<float>(-1000f);
        // the growing street (Prompt 13 D): a vacant building stands in the street but is switched off (never spawned or despawned, so a late joiner sees the same)
        private readonly NetworkVariable<bool> _active = new NetworkVariable<bool>(true);
        // what it has subscribed to (the run's schedule rolls it), and what it asks for in this shift of the run (+4 % a shift); 0 = the tuning entry's
        private readonly NetworkVariable<float> _subscription = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<float> _demand = new NetworkVariable<float>(1f);
        // the "+4 %" chip on the marker in the first seconds of a shift (0 = no chip)
        private readonly NetworkVariable<byte> _growthPercent = new NetworkVariable<byte>(0);

        private float _nextHappinessSync;
        private bool _lit;
        private bool _litKnown;

        public int Index => _index.Value;
        public DemandWindow Window => (DemandWindow)_window.Value;
        public bool Spiking => _spiking.Value;
        public bool Angry => _angry.Value;

        /// <summary>Seconds of the Angry cooldown left on this machine (the host: exact), 0 when it is not cooling down.</summary>
        public float CooldownLeft => IsServer && Model != null ? Model.CooldownLeft : _cooldown.Value * 0.25f;
        public float Happiness => IsServer && Model != null ? Model.Happiness : _happiness.Value;
        public float SubscriptionAmps => _subscription.Value > 0f ? _subscription.Value : Entry.SubscriptionAmps;
        public bool Requesting => Window == DemandWindow.Requesting;

        /// <summary>Open for business this shift (false: a vacant slot, dark, no marker, its socket covered).</summary>
        public bool Active => _active.Value;

        /// <summary>The run's demand factor of this shift (1.04 in shift 2 ...): what the marker shows is the subscription times this.</summary>
        public float DemandFactor => _demand.Value;

        /// <summary>The amps the marker shows (one decimal): the subscription at this shift's demand.</summary>
        public float ShownAmps => SubscriptionAmps * DemandFactor;

        /// <summary>The "+4 %" chip on the marker (0 = none).</summary>
        public int GrowthPercent => _growthPercent.Value;

        /// <summary>Every machine: a building opened (true) or was closed again (a new run).</summary>
        public static event System.Action<BuildingNet, bool> ActiveChanged;

        /// <summary>Host: the rules.</summary>
        public BuildingModel Model { get; private set; }

        public BuildingEntry Entry
        {
            get
            {
                BuildingEntry[] all = BuildingTuning.Instance.Buildings;
                int i = Mathf.Clamp(Index, 0, all.Length - 1);
                return all[i];
            }
        }

        public PowerSocket Socket => PowerSocket.ById(Index);   // a handful of sockets: no cache (a cached copy can outlive a respawn, or be a client copy when the host's exists)
        public bool Powered => Socket != null && Socket.Powered;

        public MarkerState Marker
        {
            get
            {
                if (Angry) { return MarkerState.Angry; }
                if (!Requesting) { return MarkerState.Quiet; }
                return Powered ? MarkerState.Powered : MarkerState.Unpowered;
            }
        }

        /// <summary>Seconds of the current speech bubble that are left (0 when there is none).</summary>
        public float BubbleSecondsLeft
        {
            get
            {
                if (_bubbleId.Value == 0 || NetworkManager == null) { return 0f; }
                float shown = (float)NetworkManager.ServerTime.Time - _bubbleStart.Value;
                return Mathf.Max(0f, BuildingTuning.Instance.BubbleSeconds - shown);
            }
        }

        public bool HasBubble => _bubbleId.Value != 0;
        public string BubbleKey => $"bld.line.{BubbleName((BubbleTrigger)_bubbleTrigger.Value)}.{_bubbleLine.Value}";

        public static string BubbleName(BubbleTrigger t)
        {
            switch (t)
            {
                case BubbleTrigger.Request: return "request";
                case BubbleTrigger.Unpowered: return "unpowered";
                case BubbleTrigger.Spike: return "spike";
                case BubbleTrigger.Sputter: return "sputter";
                case BubbleTrigger.Belt: return "belt";
                case BubbleTrigger.Breaker: return "breaker";
                case BubbleTrigger.Melt: return "melt";
                case BubbleTrigger.Sabotage: return "sabotage";
                case BubbleTrigger.Recovered: return "recovered";
                default: return "angry";
            }
        }

        /// <summary>How many lines a trigger has: four for the street's own moods, two for each breakdown.</summary>
        public static int LinesFor(BubbleTrigger t) => t >= BubbleTrigger.Sputter ? 2 : LinesPerTrigger;

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) { All.Add(this); }
            _litKnown = false;
            ApplyLayout();
            _index.OnValueChanged += (previous, now) => ApplyLayout();
            _angry.OnValueChanged += (previous, now) => { if (now && Primary) { BecameAngry?.Invoke(this); } };
            _bubbleId.OnValueChanged += (previous, now) => { if (now != 0 && Primary) { BubbleShown?.Invoke(this, (BubbleTrigger)_bubbleTrigger.Value); } };
            _active.OnValueChanged += (previous, now) => { _socketArtShown = false; if (Primary) { ActiveChanged?.Invoke(this, now); } };
            _subscription.OnValueChanged += (previous, now) => _socketArtShown = false;
            _window.OnValueChanged += (previous, now) =>
            {
                if ((DemandWindow)previous == DemandWindow.Requesting && (DemandWindow)now == DemandWindow.Quiet && !Angry && Primary) { RequestPaid?.Invoke(this); }
            };
        }

        /// <summary>A mixed skyline: the body is as tall as its tuning entry says, only the window rows that fit are there, the marker and bubble sit above the roof.</summary>
        private void ApplyLayout()
        {
            if (Index < 0 || _body == null) { return; }
            float height = Mathf.Max(2f, Entry.HeightMeters);
            _body.localScale = new Vector3(4f, height, 4f);
            _body.localPosition = new Vector3(0f, height * 0.5f, 0f);
            int rows = Mathf.Max(1, Mathf.FloorToInt((height - 1f) / _windowRowSpacing));
            for (int i = 0; i < _windows.Length; i++)
            {
                if (_windows[i] == null) { continue; }
                int row = i / _windowColumns;
                _windows[i].gameObject.SetActive(row < rows);
                if (row < rows)
                {
                    Vector3 p = _windows[i].transform.localPosition;
                    _windows[i].transform.localPosition = new Vector3(p.x, 0.8f + row * _windowRowSpacing, p.z);
                }
            }
            BuildingTuning t = BuildingTuning.Instance;
            if (_markerRoot != null) { _markerRoot.localPosition = new Vector3(0f, height + t.MarkerAnchorAboveRoof, -t.MarkerAnchorFront); }   // the front edge of the roof
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
        }

        // ---------- host ----------

        /// <summary>Host: call right after Spawn(). The building owns the socket with the same index.</summary>
        public void ServerInit(int index)
        {
            BuildingTuning t = BuildingTuning.Instance;
            _index.Value = index;
            ApplyLayout();
            BuildingEntry e = t.Buildings[index];
            Model = new BuildingModel(t.ToSettings(), e.SubscriptionAmps, LaunchArgs.Seed * 1009 + e.SeedOffset);
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen != null) { gen.Grid.SetDraw(index, 0f); }   // nothing is drawn until the shift runs
            Debug.Log($"[Building] {index} ready: {e.NameKey}, {e.SubscriptionAmps} A");
        }

        /// <summary>Host: copy the rules' state into the NetworkVariables (state at once, happiness at most 4 Hz and only when its value changed).</summary>
        public void HostPublish()
        {
            if (Model == null) { return; }
            byte window = (byte)Model.Window;
            if (_window.Value != window) { _window.Value = window; }
            if (_spiking.Value != Model.Spiking) { _spiking.Value = Model.Spiking; }
            if (_angry.Value != Model.Angry) { _angry.Value = Model.Angry; }
            byte cooldown = (byte)Mathf.Clamp(Mathf.CeilToInt(Model.CooldownLeft * 4f), 0, 255);
            if (_cooldown.Value != cooldown && (cooldown == 0 || _cooldown.Value == 0 || Mathf.Abs(_cooldown.Value - cooldown) >= 4)) { _cooldown.Value = cooldown; }   // about once a second
            if (Time.unscaledTime >= _nextHappinessSync)
            {
                _nextHappinessSync = Time.unscaledTime + 1f / Mathf.Max(0.1f, BuildingTuning.Instance.SyncRateHz);
                byte h = (byte)Mathf.Clamp(Mathf.RoundToInt(Model.Happiness), 0, 100);
                if (_happiness.Value != h) { _happiness.Value = h; }
            }
        }

        /// <summary>
        /// Host, between shifts: open or close the building for the coming shift, with the amps the run's schedule rolled for it and the run's demand factor.
        /// A closed building's socket gets its cover (no plug goes in). Called after the street reset, so no cable is plugged in.
        /// </summary>
        public void HostSetup(bool active, float subscriptionAmps, float demandFactor)
        {
            if (!IsServer) { return; }
            if (_active.Value != active) { _active.Value = active; }
            if (!Mathf.Approximately(_subscription.Value, subscriptionAmps)) { _subscription.Value = subscriptionAmps; }
            if (!Mathf.Approximately(_demand.Value, demandFactor)) { _demand.Value = demandFactor; }
            if (Model != null) { Model.Subscription = subscriptionAmps; }
            PowerSocket socket = Socket;
            if (socket != null) { socket.HostSetClosed(!active); }
        }

        /// <summary>Host: the "+4 %" chip on (the percent) or off (0).</summary>
        public void HostSetGrowthChip(int percent)
        {
            byte p = (byte)Mathf.Clamp(percent, 0, 255);
            if (IsServer && _growthPercent.Value != p) { _growthPercent.Value = p; }
        }

        /// <summary>Doc screenshots, in the lobby (nothing ticks the model): show this building as Angry.</summary>
        public void HostDevAngry(bool angry) { if (IsServer) { _angry.Value = angry; } }

        public void HostPublishNow()
        {
            _nextHappinessSync = 0f;
            HostPublish();
        }

        /// <summary>Host: a neighbor shouts one of its lines.</summary>
        public void HostShowBubble(BubbleTrigger trigger, System.Random rng)
        {
            _bubbleTrigger.Value = (byte)trigger;
            _bubbleLine.Value = (byte)rng.Next(LinesFor(trigger));
            _bubbleStart.Value = (float)NetworkManager.ServerTime.Time;
            _bubbleId.Value++;
            NetMetrics.Count("bubbles");
        }

        public void HostClearBubble()
        {
            if (_bubbleId.Value != 0) { _bubbleStart.Value = -1000f; _bubbleId.Value = 0; }
        }

        // ---------- everybody: what it looks like ----------

        private bool _socketArtShown;
        private BuildingDress _dress;

        /// <summary>The dressed street has its own building here: the grey box and its windows make room (the collider stays).</summary>
        private void UseDress()
        {
            if (_dress != null || Index < 0) { return; }
            _dress = BuildingDress.For(Index);
            if (_dress == null) { return; }
            if (_body != null && _body.TryGetComponent(out Renderer body)) { body.enabled = false; }
            foreach (Renderer r in _windows) { if (r != null) { r.enabled = false; } }
        }

        private void Update()
        {
            if (!IsSpawned) { return; }
            UseDress();
            if (!_socketArtShown && Index >= 0)
            {
                PowerSocket socket = Socket;
                if (socket != null) { socket.ShowAmps(SubscriptionAmps); _socketArtShown = true; }
            }
            bool powered = Powered;
            if (!_litKnown || powered != _lit)
            {
                _lit = powered;
                _litKnown = true;
                Material m = powered ? _windowLit : _windowDark;
                foreach (Renderer r in _windows)
                {
                    if (r != null) { r.sharedMaterial = m; }
                }
            }
            if (_marker != null)
            {
                if (!Active) { if (!_marker.Hidden) { _marker.Hide(); } }   // a vacant slot has no marker
                else { _marker.Show(Marker, ShownAmps * (Spiking ? BuildingTuning.Instance.SpikeMultiplier : 1f), Spiking, Entry.NameKey, Angry ? CooldownLeft : -1f, GrowthPercent); }
            }
            if (_bubble != null)
            {
                float left = BubbleSecondsLeft;
                if (left > 0f) { _bubble.Show(BubbleKey); } else { _bubble.Hide(); }
            }
        }
    }
}
