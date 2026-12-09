using System;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Economy;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>The numbers on the summary screen, as a NetworkVariable (written once when the shift ends).</summary>
    public struct ShiftSummaryData : INetworkSerializable, IEquatable<ShiftSummaryData>
    {
        public float UptimePercent;
        public int Money;
        public int AngryBuildings;
        public int Overheats;
        public int Snaps;
        public int FailedPulls;
        public byte Verdict;
        public int BreakdownsFixed;
        public float AvgFixSeconds;
        public int CablesMelted;
        public int FiresPutOut;
        public byte Event;
        public int Bonus;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref FiresPutOut);
            serializer.SerializeValue(ref Event);
            serializer.SerializeValue(ref Bonus);
            serializer.SerializeValue(ref UptimePercent);
            serializer.SerializeValue(ref Money);
            serializer.SerializeValue(ref AngryBuildings);
            serializer.SerializeValue(ref Overheats);
            serializer.SerializeValue(ref Snaps);
            serializer.SerializeValue(ref FailedPulls);
            serializer.SerializeValue(ref Verdict);
            serializer.SerializeValue(ref BreakdownsFixed);
            serializer.SerializeValue(ref AvgFixSeconds);
            serializer.SerializeValue(ref CablesMelted);
        }

        public bool Equals(ShiftSummaryData o)
        {
            return UptimePercent.Equals(o.UptimePercent) && Money == o.Money && AngryBuildings == o.AngryBuildings && Overheats == o.Overheats
                && Snaps == o.Snaps && FailedPulls == o.FailedPulls && Verdict == o.Verdict && BreakdownsFixed == o.BreakdownsFixed && AvgFixSeconds.Equals(o.AvgFixSeconds) && CablesMelted == o.CablesMelted
                && FiresPutOut == o.FiresPutOut && Event == o.Event && Bonus == o.Bonus;
        }
    }

    /// <summary>The numbers on the end-of-run screen, as a NetworkVariable (written once when the last shift of a run ends).</summary>
    public struct RunSummaryData : INetworkSerializable, IEquatable<RunSummaryData>
    {
        public int Shifts, TotalMoney, BreakdownsFixed, CablesMelted, FiresPutOut;
        public float AverageUptime, BestUptime, WorstUptime;
        public byte BestShift, WorstShift;
        /// <summary>Shift clock (seconds) of an F8 marker in the best / worst shift; negative when nobody pressed F8 in it.</summary>
        public float BestMoment, WorstMoment;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Shifts);
            serializer.SerializeValue(ref TotalMoney);
            serializer.SerializeValue(ref BreakdownsFixed);
            serializer.SerializeValue(ref CablesMelted);
            serializer.SerializeValue(ref FiresPutOut);
            serializer.SerializeValue(ref AverageUptime);
            serializer.SerializeValue(ref BestUptime);
            serializer.SerializeValue(ref WorstUptime);
            serializer.SerializeValue(ref BestShift);
            serializer.SerializeValue(ref WorstShift);
            serializer.SerializeValue(ref BestMoment);
            serializer.SerializeValue(ref WorstMoment);
        }

        public bool Equals(RunSummaryData o)
        {
            return Shifts == o.Shifts && TotalMoney == o.TotalMoney && BreakdownsFixed == o.BreakdownsFixed && CablesMelted == o.CablesMelted && FiresPutOut == o.FiresPutOut
                && AverageUptime.Equals(o.AverageUptime) && BestUptime.Equals(o.BestUptime) && WorstUptime.Equals(o.WorstUptime) && BestShift == o.BestShift && WorstShift == o.WorstShift
                && BestMoment.Equals(o.BestMoment) && WorstMoment.Equals(o.WorstMoment);
        }
    }

    /// <summary>
    /// The shift on the network. The host runs the <see cref="ShiftModel"/> (Lobby, countdown, Running, Summary) and the <see cref="BuildingDirector"/>
    /// and owns the crew's money; everything goes out as NetworkVariables (state and countdown at once, time left 4 Hz, money whenever it changes),
    /// so a late joiner sees the right time, money and buildings. The same object draws the HUD and the summary on every machine.
    /// </summary>
    public class ShiftNet : NetworkBehaviour
    {
        /// <summary>The shift of this process (the host's when two network managers live in one process, as in tests).</summary>
        public static ShiftNet Instance { get; private set; }

        /// <summary>Every machine: the shift went from one state to another.</summary>
        public static event Action<ShiftState, ShiftState> StateChanged;

        /// <summary>Every machine: the countdown shows a new number (3, 2, 1).</summary>
        public static event Action<int> CountdownTick;

        /// <summary>Every machine: the wallet grew by this much (a building paid).</summary>
        public static event Action<int> MoneyEarned;

        /// <summary>Every machine: the shift's event started (true) or ended (false).</summary>
        public static event Action<ShiftEventKind, bool> EventChanged;

        /// <summary>Every machine: the football final paid its bonus.</summary>
        public static event Action<int> BonusPaid;

        [SerializeField] private ShiftHud _hudPrefab;

        private readonly NetworkVariable<byte> _state = new NetworkVariable<byte>((byte)ShiftState.Lobby);
        private readonly NetworkVariable<float> _timeLeft = new NetworkVariable<float>(600f);
        private readonly NetworkVariable<int> _countdown = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> _money = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> _shiftNumber = new NetworkVariable<int>(0);
        private readonly NetworkVariable<ShiftSummaryData> _summary = new NetworkVariable<ShiftSummaryData>();

        private readonly NetworkVariable<byte> _eventKind = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<bool> _eventActive = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<byte> _runShift = new NetworkVariable<byte>(1);
        private readonly NetworkVariable<byte> _runLength = new NetworkVariable<byte>(5);
        private readonly NetworkVariable<bool> _runOver = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<bool> _runScreen = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<RunSummaryData> _runSummary = new NetworkVariable<RunSummaryData>();

        // the growing street (Prompt 13 D): the buildings that open this shift (bit i = building i joined), and the summary's "Next shift" panel
        private readonly NetworkVariable<byte> _newBuildings = new NetworkVariable<byte>(0);
        private NetworkList<NextShiftRow> _nextShift;
        private BuildingSchedule _schedule;
        private int _scheduleSlots = -1;
        private int _runsStarted;
        private float _chipUntil;

        private ShiftModel _model;
        private BuildingDirector _director;
        private RunModel _run;
        private ShiftEventDirector _events;
        private ShiftEventKind _lastEvent;
        private readonly System.Collections.Generic.List<int> _runSessionShifts = new System.Collections.Generic.List<int>();
        private int _bonusPaid;
        private int _normalRequesting = -1;

        /// <summary>The event of the current shift (None before it is announced) and whether it is on right now.</summary>
        public ShiftEventKind EventKind => (ShiftEventKind)_eventKind.Value;
        public bool EventActive => _eventActive.Value;

        /// <summary>The shift of the run that is being played (1 to <see cref="RunLength"/>).</summary>
        public int RunShift => _runShift.Value;
        public int RunLength => _runLength.Value;

        /// <summary>The last shift of the run is over: the end-of-run screen can be shown.</summary>
        public bool RunOver => _runOver.Value;
        public bool RunScreen => _runScreen.Value;
        public RunSummaryData Run => _runSummary.Value;

        /// <summary>Host: the event rules (tests and the bots look).</summary>
        public ShiftEventDirector Events => _events;
        private float _moneyExact;   // what the buildings paid this shift
        private int _baseMelts;
        public readonly int[] MeltsByOutlet = new int[UpgradeId.CableSlots];
        public readonly float[] PeakOverloadByOutlet = new float[UpgradeId.CableSlots];
        private int _baseOverheats, _baseSnaps, _baseFailedPulls;
        private float _nextTimeSync;
        private ShiftHud _hud;
        private int _shiftsStarted;

        public ShiftState State => IsServer && _model != null ? _model.State : (ShiftState)_state.Value;
        public float TimeLeft => IsServer && _model != null ? _model.TimeLeft : _timeLeft.Value;
        public int Countdown => IsServer && _model != null ? _model.CountdownNumber : _countdown.Value;
        /// <summary>The session wallet (host-owned, carried from shift to shift): what the buildings paid, minus what the upgrades cost.</summary>
        public int Money => _money.Value;

        /// <summary>The upgrades of this session (on the same object).</summary>
        public UpgradeNet Upgrades => GetComponent<UpgradeNet>();

        /// <summary>The shop page is open for everybody (between shifts, the host opens it from the summary).</summary>
        public bool ShopOpen => Upgrades != null && Upgrades.ShopOpen;
        public int ShiftNumber => _shiftNumber.Value;
        public ShiftSummaryData Summary => _summary.Value;
        public ShiftHud Hud => _hud;
        public float Duration => ShiftTuning.Instance.Duration;

        /// <summary>Host: the buildings' rules, while a shift runs.</summary>
        public BuildingDirector Director => _director;

        /// <summary>The buildings that opened for this shift (bit i = building i); 0 in the first shift of a run.</summary>
        public int NewBuildingsMask => _newBuildings.Value;

        /// <summary>The summary's "Next shift" rows (empty while a shift runs and after the last shift of a run).</summary>
        public NetworkList<NextShiftRow> NextShift => _nextShift;

        /// <summary>Host: the run's building schedule (tests and the bots look).</summary>
        public BuildingSchedule Schedule => _schedule;

        private void Awake()
        {
            _nextShift = new NetworkList<NextShiftRow>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer || Instance == null || !Instance.IsServer) { Instance = this; }
            _state.OnValueChanged += (previous, now) =>
            {
                if (Instance != this) { return; }
                StreetState.PowerCut = (ShiftState)now == ShiftState.Running;
                if (UploadBreakdown.Enabled) { UploadBreakdown.SetPhase((ShiftState)now == ShiftState.Running ? "shift" + _runShift.Value : "between"); }
                StateChanged?.Invoke((ShiftState)previous, (ShiftState)now);
            };
            if (Instance == this) { StreetState.PowerCut = (ShiftState)_state.Value == ShiftState.Running; }
            _countdown.OnValueChanged += (previous, now) => { if (Instance == this && now > 0) { CountdownTick?.Invoke(now); } };
            _money.OnValueChanged += (previous, now) => { if (Instance == this && now > previous) { MoneyEarned?.Invoke(now - previous); } };
            if (IsServer)
            {
                _model = new ShiftModel(ShiftTuning.Instance.Duration, ShiftTuning.Instance.CountdownSeconds);
                _timeLeft.Value = _model.TimeLeft;
                _run = new RunModel(ShiftTuning.Instance.ToRunSettings());
                _events = new ShiftEventDirector(ShiftTuning.Instance.ToEventSettings(), LaunchArgs.Seed * 97 + 3);
                _runLength.Value = (byte)_run.Length;
                _runShift.Value = (byte)_run.ShiftInRun;
            }
            _eventActive.OnValueChanged += (previous, now) => { if (Instance == this) { EventChanged?.Invoke(EventKind, now); } };
            if (IsServer)
            {
                BreakdownNet.Started += OnBreakdownStarted;
                CableNet.Melted += OnCableMelted;
                if (Upgrades != null) { Upgrades.ShopAllowed = () => _model != null && _model.State == ShiftState.Summary; }
                ApplySchedule(_run.ShiftInRun);
            }
            if (_hudPrefab != null)
            {
                _hud = Instantiate(_hudPrefab);
                _hud.Bind(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) { BreakdownNet.Started -= OnBreakdownStarted; CableNet.Melted -= OnCableMelted; }
            if (Instance == this) { Instance = null; StreetState.PowerCut = false; }
            if (_hud != null) { Destroy(_hud.gameObject); }
        }

        // ---------- host actions ----------

        /// <summary>Host: somebody pressed "Start shift" at the clipboard.</summary>
        public bool HostStart()
        {
            if (!IsServer || _model == null || !_model.Start()) { return false; }
            _shiftsStarted++;
            _shiftNumber.Value = _shiftsStarted;
            Debug.Log($"[Shift] starting shift {_shiftsStarted}: countdown");
            PublishState(true);
            return true;
        }

        /// <summary>Host: "Another shift": the street goes back to the scene defaults and everybody is back in the lobby.</summary>
        public bool HostAnotherShift()
        {
            if (!IsServer || _model == null || _model.State != ShiftState.Summary) { return false; }
            if (Upgrades != null) { Upgrades.HostSetShop(false); }
            if (_run.Finished)
            {
                // "Play again": a new run in the same session (the wallet and the upgrades are the session's and stay)
                _run.Reset();
                _runsStarted++;
                _schedule = null;   // a new run rolls a new street
                _runSessionShifts.Clear();
                _lastEvent = ShiftEventKind.None;
                _runOver.Value = false;
                _runScreen.Value = false;
                Debug.Log("[Run] a new run begins");
            }
            ResetEverything();
            return true;
        }

        /// <summary>Host: show everybody the end-of-run screen (only after the last shift of a run).</summary>
        public bool HostShowRun()
        {
            if (!IsServer || !_runOver.Value) { return false; }
            _runScreen.Value = true;
            return true;
        }

        // ---------- host: the growing street (Prompt 13 D) ----------

        private static System.Collections.Generic.List<BuildingNet> HostBuildings()
        {
            var list = new System.Collections.Generic.List<BuildingNet>();
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Model != null) { list.Add(b); } }
            list.Sort((a, b) => a.Index.CompareTo(b.Index));
            return list;
        }

        private static int HostBuildingCount()
        {
            int n = 0;
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Model != null) { n++; } }
            return n;
        }

        /// <summary>
        /// Host: open the buildings the run's schedule has for this shift and close the rest (vacant slots), with their rolled amps and the shift's demand factor.
        /// The schedule is rolled once per run (seeded); a scene with four slots keeps its four.
        /// </summary>
        private void ApplySchedule(int shiftInRun)
        {
            System.Collections.Generic.List<BuildingNet> buildings = HostBuildings();
            if (buildings.Count == 0) { return; }
            if (_schedule == null || _scheduleSlots != buildings.Count)
            {
                _scheduleSlots = buildings.Count;
                _schedule = new BuildingSchedule(ShiftTuning.Instance.ToScheduleSettings(), LaunchArgs.Seed * 61 + 17 + _runsStarted * 7919, _scheduleSlots);
                var amps = new System.Text.StringBuilder();
                for (int i = 0; i < _schedule.CountFor(_schedule.Shifts); i++) { amps.Append(_schedule.AmpsOf(i).ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(' '); }
                Debug.Log($"[Run] street schedule for {_scheduleSlots} slots: buildings per shift {string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(1, _schedule.Shifts), s => _schedule.CountFor(s)))}, amps {amps}");
            }
            float demand = _run.DemandScale(shiftInRun);
            int last = _schedule.CountFor(_schedule.Shifts);
            foreach (BuildingNet b in buildings)
            {
                float amps = b.Index < last ? _schedule.AmpsOf(b.Index) : b.Entry.SubscriptionAmps;
                b.HostSetup(_schedule.IsActive(b.Index, shiftInRun), amps, demand);
            }
            int mask = 0;
            if (shiftInRun > 1) { foreach (int i in _schedule.NewIn(shiftInRun)) { if (i < 8) { mask |= 1 << i; } } }
            if (_newBuildings.Value != (byte)mask) { _newBuildings.Value = (byte)mask; }
        }

        /// <summary>Host, when the summary opens: roll out what the next shift of the run asks for (nothing after the last shift).</summary>
        private void PublishNextShift(int shiftJustPlayed)
        {
            _nextShift.Clear();
            if (_run.Finished || _schedule == null) { return; }
            float total = 0f;
            foreach (PreviewRow r in _schedule.Preview(shiftJustPlayed, _run.DemandScale(shiftJustPlayed), _run.DemandScale(shiftJustPlayed + 1)))
            {
                _nextShift.Add(NextShiftRow.From(r));
                total += r.NextAmps;
            }
            Debug.Log($"[Run] next shift {shiftJustPlayed + 1}: {_nextShift.Count} buildings, {total:F1} A in all, demand x{_run.DemandScale(shiftJustPlayed + 1):F3}");
        }

        private bool _chipsOn;

        private void SetGrowthChips(bool on)
        {
            int percent = on ? Mathf.RoundToInt(ShiftTuning.Instance.RunDemandPerShift * 100f) : 0;
            foreach (BuildingNet b in HostBuildings())
            {
                bool isNew = (_newBuildings.Value & (1 << b.Index)) != 0;
                b.HostSetGrowthChip(on && b.Active && !isNew ? percent : 0);
            }
            _chipsOn = on;
        }

        private void ResetEverything()
        {
            if (_director != null) { _director.End(); _director = null; }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsServer && b.Model != null) { b.Model.Stop(); b.HostClearBubble(); b.HostPublishNow(); }
            }
            CoreLoopWorld.ResetStreet();
            if (BreakdownNet.Instance != null) { BreakdownNet.Instance.HostReset(); }
            if (Hazards.HazardNet.Instance != null && Hazards.HazardNet.Instance.IsServer) { Hazards.HazardNet.Instance.HostReset(); }
            StopEvent();
            _eventKind.Value = 0;
            _runShift.Value = (byte)_run.ShiftInRun;
            SetGrowthChips(false);
            _nextShift.Clear();
            ApplySchedule(_run.ShiftInRun);
            _model.Reset();
            _moneyExact = 0f;
            _summary.Value = default;
            if (Upgrades != null) { Upgrades.HostSetShop(false); }   // the wallet and the levels stay: they last for the session
            _timeLeft.Value = _model.TimeLeft;
            NetMetrics.Count("shiftResets");
            int heldAfter = 0, bubblesAfter = 0;
            foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All) { if (item != null && item.IsHeld) { heldAfter++; } }
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Model != null && b.HasBubble) { bubblesAfter++; } }
            Debug.Log($"[Shift] back in the lobby (street reset): money {_money.Value}, held items {heldAfter}, bubbles {bubblesAfter}");
            PublishState(true);
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || _model == null) { return; }
            // buildings that spawn after this manager (scene spawn order is not fixed) still get their slot's state before anybody plays
            if (_model.State == ShiftState.Lobby && HostBuildingCount() != _scheduleSlots) { ApplySchedule(_run.ShiftInRun); }
            float dt = Time.fixedDeltaTime;
            float modelDt = dt;
            if (_forceEnd && _model.State == ShiftState.Running) { modelDt = _model.TimeLeft + 0.01f; _forceEnd = false; }
            ShiftEvent e = _model.Tick(modelDt);
            if ((e & ShiftEvent.Started) != 0) { BeginShift(); }
            if (_model.State == ShiftState.Running && _director != null)
            {
                Uptime(out float wantedBefore, out float poweredBefore);
                float paid = _director.Tick(dt);
                _moneyExact += paid;
                if (Upgrades != null && Upgrades.Wallet != null) { Upgrades.Wallet.Earn(paid); }
                TrackOverload();
                _peakRequesting = Mathf.Max(_peakRequesting, _director.Group.RequestingCount);
                if (_chipsOn && _model.Duration - _model.TimeLeft >= ShiftTuning.Instance.GrowthChipSeconds) { SetGrowthChips(false); }
                TickPacing(dt);
                Uptime(out float wantedAfter, out float poweredAfter);
                TickEvent(dt, wantedAfter - wantedBefore, poweredAfter - poweredBefore, paid);
            }
            if ((e & ShiftEvent.Ended) != 0) { EndShift(); }
            PublishState(e != ShiftEvent.None);
        }

        private bool _forceEnd;
        private int _peakRequesting;

        // ---------- host: the pacing director (Prompt 13 C2) ----------

        private PacingDirector _pacing;
        private float _patience = 1f;
        private System.Random _pacingRng;
        private int _pacingShift;

        /// <summary>Host: the longest quiet stretch of the shift that is running or just ran (s).</summary>
        public float LongestQuiet => _pacing != null ? _pacing.LongestQuiet : 0f;

        private PacingInputs BuildPacingInputs()
        {
            var i = new PacingInputs { Running = _model.State == ShiftState.Running, ShiftSeconds = _model.Duration - _model.TimeLeft, ShiftInRun = _run.ShiftInRun };
            BreakdownNet breakdowns = BreakdownNet.Instance;
            Hazards.HazardNet hazards = Hazards.HazardNet.Instance;
            i.BreakdownActive = breakdowns != null && breakdowns.IsSpawned && breakdowns.ActiveCount > 0;
            i.HazardActive = hazards != null && hazards.IsSpawned && hazards.PuddleCount > 0;
            i.CanBreakdown = breakdowns != null && breakdowns.HostCanStartPacing;
            i.CanLeak = hazards != null && hazards.IsSpawned && hazards.IsServer && !Hazards.HazardNet.Disabled;
            bool room = _director != null && _director.Group.RequestingCount < _director.Group.MaxRequesting;
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b == null || !b.IsServer || !b.IsSpawned || b.Model == null || !b.Model.Running) { continue; }
                BuildingModel m = b.Model;
                if (m.Angry) { i.AngryBuilding = true; continue; }
                if (m.Requesting)
                {
                    if (!b.Powered) { i.UnmetRequest = true; }
                    else if (!m.Spiking) { i.CanBump = true; }
                }
                else if (room) { i.CanOpenWindow = true; }
            }
            return i;
        }

        private void TickPacing(float dt)
        {
            if (_pacing == null) { return; }
            PacingAction action = _pacing.Tick(dt, BuildPacingInputs());
            if (action == PacingAction.None) { return; }
            bool done = false;
            switch (action)
            {
                case PacingAction.DemandBump:
                    foreach (BuildingNet b in BuildingNet.All)
                    {
                        if (b != null && b.IsServer && b.IsSpawned && b.Model != null && b.Powered && b.Model.ForceSpike(BuildingTuning.Instance.SpikeSeconds)) { done = true; break; }
                    }
                    break;
                case PacingAction.Leak:
                    Generator.GeneratorNet gen = Generator.GeneratorNet.Instance;
                    if (gen != null)
                    {
                        PacingTuning pt = PacingTuning.Instance;
                        float angle = (float)_pacingRng.NextDouble() * Mathf.PI * 2f;
                        Vector3 at = gen.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * pt.LeakOffset;
                        Hazards.HazardNet.Instance.HostSpill(at, pt.LeakLiters);
                        done = true;
                    }
                    break;
                case PacingAction.EarlyWindow:
                    foreach (BuildingModel m in _director.Group.Models)
                    {
                        if (m.Running && !m.Requesting && !m.Angry && m.ForceRequest(0f)) { done = true; break; }
                    }
                    break;
                case PacingAction.EarlyBreakdown:
                    done = BreakdownNet.Instance.HostStartPacing(_pacingRng.Next(BreakdownTypes.Count));
                    break;
            }
            NetMetrics.Count(done ? "pacingEvents" : "pacingMissed");
            if (done) { NetMetrics.Count("pacing_" + action); }
            Debug.Log($"[Pacing] {action} at {_model.Duration - _model.TimeLeft:F0} s after {_pacing.Quiet:F0} s of quiet ({(done ? "done" : "could not")})");
        }

        /// <summary>Host, doc screenshots: the shift ends at the next step (the summary, the shop).</summary>
        public void HostDevEndNow() => _forceEnd = true;

        /// <summary>Host, doc screenshots: start this event right now.</summary>
        public void HostDevEvent(ShiftEventKind kind)
        {
            if (IsServer && _events != null && _model.State == ShiftState.Running) { _events.Begin(kind, _model.TimeLeft + 1f, 0f); }
        }

        // ---------- host: the run and the shift's event ----------

        private void Uptime(out float wanted, out float powered)
        {
            wanted = powered = 0f;
            foreach (BuildingModel m in _director.Group.Models)
            {
                wanted += m.RequestingSeconds;
                powered += m.PoweredRequestingSeconds;
            }
        }

        private void ApplyScales()
        {
            float demand = _run.DemandScale(_run.ShiftInRun) * _events.DemandScale;
            foreach (BuildingModel m in _director.Group.Models)
            {
                m.DemandScale = demand;
                m.FallScale = _events.AngerScale / _patience;
            }
            Generator.GeneratorNet gen = Generator.GeneratorNet.Instance;
            if (gen != null && gen.Model != null) { gen.Model.CoolingScale = _events.CoolingScale; }
        }

        private void TickEvent(float dt, float wanted, float powered, float paid)
        {
            EventStep step = _events.Tick(dt, wanted, powered, paid);
            ApplyScales();
            if (step.Started)
            {
                _eventKind.Value = (byte)_events.Kind;
                _eventActive.Value = true;
                NetMetrics.Count("events");
                NetMetrics.Count("event_" + ShiftEventDirector.Name(_events.Kind));
                Debug.Log($"[Event] {_events.Kind} starts at {_model.Duration - _model.TimeLeft:F0} s for {_events.TimeLeft:F0} s");
                if (_events.Kind == ShiftEventKind.Football)
                {
                    // everybody watches the final: every building asks at once, however many usually may
                    _normalRequesting = _director.Group.MaxRequesting;
                    _director.Group.MaxRequesting = _director.Group.Count;
                    foreach (BuildingModel m in _director.Group.Models) { m.ForceRequest(_events.TimeLeft); }
                }
                else if (_events.Kind == ShiftEventKind.Sabotage)
                {
                    // the warning: a neighbor saw somebody at the cables
                    foreach (BuildingNet b in BuildingNet.All)
                    {
                        if (b != null && b.IsServer && b.IsSpawned && b.Model != null && b.Active) { b.HostShowBubble(BubbleTrigger.Sabotage, _bubbleRng); break; }
                    }
                }
            }
            if (step.Strike) { Sabotage(); }
            if (step.Bonus > 0f)
            {
                _moneyExact += step.Bonus;
                _bonusPaid += Mathf.FloorToInt(step.Bonus);
                if (Upgrades != null && Upgrades.Wallet != null) { Upgrades.Wallet.Earn(step.Bonus); }
                NetMetrics.Count("footballBonus");
                Debug.Log($"[Event] the final stayed lit ({_events.EventUptime:F0} % uptime): bonus {step.Bonus:F0}");
                BonusRpc(Mathf.FloorToInt(step.Bonus));
            }
            if (step.Ended)
            {
                Debug.Log($"[Event] {_events.Kind} is over (uptime during it {_events.EventUptime:F0} %)");
                StopEvent();
            }
        }

        /// <summary>The rival crew strikes: a plugged cable is cut, or, when none is plugged in, the breaker trips.</summary>
        private void Sabotage()
        {
            var plugged = new System.Collections.Generic.List<CableNet>();
            foreach (CableNet c in CableNet.All)
            {
                if (c != null && c.IsServer && c.State == CableState.Plugged) { plugged.Add(c); }
            }
            if (plugged.Count > 0 && plugged[_bubbleRng.Next(plugged.Count)].HostCut())
            {
                NetMetrics.Count("sabotageCuts");
                Debug.Log("[Event] sabotage: a cable was cut");
                return;
            }
            BreakdownNet breakdowns = BreakdownNet.Instance;
            bool tripped = breakdowns != null && breakdowns.IsServer && breakdowns.HostForce(BreakdownType.Breaker);
            NetMetrics.Count(tripped ? "sabotageTrips" : "sabotageNothing");
            Debug.Log(tripped ? "[Event] sabotage: the breaker was tripped" : "[Event] sabotage: nothing to cut and the breaker is already down");
        }

        private void StopEvent()
        {
            if (_events != null) { _events.Stop(); }
            if (_eventActive.Value) { _eventActive.Value = false; }
            if (_director != null)
            {
                if (_normalRequesting >= 0) { _director.Group.MaxRequesting = _normalRequesting; }
                foreach (BuildingModel m in _director.Group.Models) { m.FallScale = 1f; }
            }
            _normalRequesting = -1;
            Generator.GeneratorNet gen = Generator.GeneratorNet.Instance;
            if (gen != null && gen.Model != null) { gen.Model.CoolingScale = 1f; }
        }

        [Rpc(SendTo.Everyone)]
        private void BonusRpc(int amount)
        {
            if (Instance == this) { BonusPaid?.Invoke(amount); }
        }

        private void BeginShift()
        {
            int shiftInRun = _run.ShiftInRun;
            _runShift.Value = (byte)shiftInRun;
            _nextShift.Clear();
            ApplySchedule(shiftInRun);   // (already done in the lobby; again here for buildings that spawned after the shift)
            SetGrowthChips(shiftInRun > 1);
            _peakRequesting = 0;
            _director = new BuildingDirector(LaunchArgs.Seed * 31 + 7 + (shiftInRun - 1) * 1013, _run.ExtraRequests(shiftInRun));
            _director.Begin();
            ShiftEventKind forced = ShiftEventDirector.Parse(LaunchArgs.Get("-event"));
            ShiftEventKind kind = _events.Pick(shiftInRun, _lastEvent, forced);
            _events.Begin(kind, _model.Duration, forced != ShiftEventKind.None || LaunchArgs.Has("-eventat") ? LaunchArgs.GetFloat("-eventat", 20f) : -1f);
            _lastEvent = kind;
            _eventKind.Value = 0;   // a surprise until it starts
            _bonusPaid = 0;
            ApplyScales();
            if (Hazards.HazardNet.Instance != null && Hazards.HazardNet.Instance.IsServer) { Hazards.HazardNet.Instance.HostBeginShift(); }
            Debug.Log($"[Run] shift {shiftInRun} of {_run.Length}: demand x{_run.DemandScale(shiftInRun):F2}, {_director.Group.MaxRequesting} buildings may ask at once, event {kind}{(kind != ShiftEventKind.None ? $" at {_events.StartsAt:F0} s" : "")}");
            _bubbleRng = new System.Random(LaunchArgs.Seed * 71 + 5);
            _pacing = new PacingDirector(PacingTuning.Instance.ToSettings(), LaunchArgs.Seed * 83 + 11 + shiftInRun);
            _pacingRng = new System.Random(LaunchArgs.Seed * 89 + 13 + shiftInRun);
            // the host has not seen the tutorial: the first shift of the run is gentler (buildings lose patience slower, the first pacing event comes later)
            _patience = shiftInRun == 1 && TutorialController.GentleFirstShift ? Mathf.Max(0.1f, TutorialTuning.Instance.PatienceMultiplier) : 1f;
            if (_patience > 1f) { _pacing.FirstEventScale = TutorialTuning.Instance.PacingFirstEventScale; Debug.Log($"[Tutorial] gentle first shift: patience x{_patience:F1}, first pacing event x{_pacing.FirstEventScale:F1} later"); }
            _pacing.Muted = PacingTuning.Disabled;   // -pacing off: the quiet stretches are still measured, nothing is triggered
            _pacingShift = shiftInRun;
            if (BreakdownNet.Instance != null && BreakdownNet.Instance.IsServer) { BreakdownNet.Instance.HostBeginShift(); }
            _moneyExact = 0f;
            _baseMelts = NetMetrics.GetCount("cablesMelted");
            System.Array.Clear(MeltsByOutlet, 0, MeltsByOutlet.Length);
            System.Array.Clear(PeakOverloadByOutlet, 0, PeakOverloadByOutlet.Length);
            _baseOverheats = NetMetrics.GetCount("overheats");
            _baseSnaps = NetMetrics.GetCount("snaps");
            _baseFailedPulls = NetMetrics.GetCount("pullsFail");
            int bubbles = 0, held = 0;
            var happy = new System.Text.StringBuilder();
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b == null || !b.IsSpawned) { continue; }
                if (b.HasBubble) { bubbles++; }
                happy.Append(b.Happiness.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
            }
            foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All)
            {
                if (item != null && item.IsHeld) { held++; }
            }
            string breakdownState = "";
            BreakdownNet breakdowns = BreakdownNet.Instance;
            if (breakdowns != null && breakdowns.IsSpawned)
            {
                WrenchItem wrench = WrenchItem.Instance;
                float fromHook = wrench != null && breakdowns.WrenchHook != null ? Vector3.Distance(wrench.transform.position, breakdowns.WrenchHook.position) : -1f;
                breakdownState = $", breakdowns active {breakdowns.ActiveCount}, loose belts {SpareBelt.CountIn(NetworkManager)}, wrench {fromHook:F2} m from its hook";
            }
            Debug.Log($"[Shift] start state: money {_money.Value}, happiness {happy}, bubbles {bubbles}, held items {held}{breakdownState}");
            Debug.Log($"[Shift] the power cut begins ({_model.Duration:F0} s, {_director.Buildings.Count} buildings)");
            int active = 0;
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Active) { active++; } }
            PerfLog.Context = $"shift {_shiftsStarted}, {active} buildings";
        }

        private void EndShift()
        {
            ShiftTuning t = ShiftTuning.Instance;
            float uptime = _director != null ? _director.Group.UptimePercent : 100f;
            BreakdownNet breakdowns = BreakdownNet.Instance != null && BreakdownNet.Instance.IsServer ? BreakdownNet.Instance : null;
            var summary = new ShiftSummaryData
            {
                CablesMelted = NetMetrics.GetCount("cablesMelted") - _baseMelts,
                BreakdownsFixed = breakdowns != null ? breakdowns.FixedCount : 0,
                AvgFixSeconds = breakdowns != null ? Mathf.Round(breakdowns.AverageFixSeconds * 10f) / 10f : 0f,
                UptimePercent = Mathf.Round(uptime * 10f) / 10f,
                Money = Mathf.FloorToInt(_moneyExact),
                AngryBuildings = _director != null ? _director.Group.AngryCount : 0,
                Overheats = NetMetrics.GetCount("overheats") - _baseOverheats,
                Snaps = NetMetrics.GetCount("snaps") - _baseSnaps,
                FailedPulls = NetMetrics.GetCount("pullsFail") - _baseFailedPulls,
                Verdict = (byte)ShiftModel.Verdict(uptime, t.LovedFrom, t.GoodFrom, t.MehFrom),
                FiresPutOut = Hazards.HazardNet.Instance != null && Hazards.HazardNet.Instance.IsServer ? Hazards.HazardNet.Instance.FiresPutOut : 0,
                Event = (byte)_lastEvent,
                Bonus = _bonusPaid,
            };
            StopEvent();
            SetGrowthChips(false);
            _summary.Value = summary;
            _runSessionShifts.Add(_shiftsStarted);
            int played = _runShift.Value;
            NetMetrics.Sample("peakRequesting_shift" + played, _peakRequesting);
            Debug.Log($"[Run] shift {played}: {(_director != null ? _director.Buildings.Count : 0)} buildings, at most {_peakRequesting} asked at once (allowed {(_director != null ? _director.Group.MaxRequesting : 0)})");
            if (_run.Add(summary.UptimePercent, summary.Money, summary.BreakdownsFixed, summary.CablesMelted, summary.FiresPutOut))
            {
                RunTotals totals = _run.Totals;
                MomentRecorder moments = MomentRecorder.Instance;
                _runSummary.Value = new RunSummaryData
                {
                    Shifts = totals.Shifts, TotalMoney = totals.TotalMoney, BreakdownsFixed = totals.BreakdownsFixed, CablesMelted = totals.CablesMelted, FiresPutOut = totals.FiresPutOut,
                    AverageUptime = Mathf.Round(totals.AverageUptime * 10f) / 10f,
                    BestShift = (byte)totals.BestShift, BestUptime = totals.BestUptime, WorstShift = (byte)totals.WorstShift, WorstUptime = totals.WorstUptime,
                    BestMoment = moments != null ? moments.FirstMarkIn(_runSessionShifts[totals.BestShift - 1]) : -1f,
                    WorstMoment = moments != null ? moments.FirstMarkIn(_runSessionShifts[totals.WorstShift - 1]) : -1f,
                };
                _runOver.Value = true;
                Debug.Log($"[Run] over after {totals.Shifts} shifts: money {totals.TotalMoney}, average uptime {totals.AverageUptime:F1} %, breakdowns fixed {totals.BreakdownsFixed}, cables melted {totals.CablesMelted}, fires put out {totals.FiresPutOut}, best shift {totals.BestShift} ({totals.BestUptime:F1} %), worst shift {totals.WorstShift} ({totals.WorstUptime:F1} %)");
            }
            PublishNextShift(played);
            PerfLog.Context = "summary";
            NetMetrics.Sample("shiftUptimePct", summary.UptimePercent);
            NetMetrics.Sample("shiftMoney", summary.Money);
            NetMetrics.Sample("shiftAngry", summary.AngryBuildings);
            if (breakdowns != null) { breakdowns.HostEndShift(); }
            if (_pacing != null)
            {
                NetMetrics.Sample("longestQuietSeconds", _pacing.LongestQuiet);
                NetMetrics.Sample("longestQuiet_shift" + _pacingShift, _pacing.LongestQuiet);
                Debug.Log($"[Pacing] shift {_pacingShift}: longest quiet stretch {_pacing.LongestQuiet:F0} s, {_pacing.Events} pacing events{(PacingTuning.Disabled ? " (pacing is off: nothing was triggered)" : "")}");
            }
            Debug.Log($"[Shift] over: uptime {summary.UptimePercent:F1} %, money {summary.Money}, angry {summary.AngryBuildings}, overheats {summary.Overheats}, snaps {summary.Snaps}, failed pulls {summary.FailedPulls}, breakdowns fixed {summary.BreakdownsFixed} (average fix {summary.AvgFixSeconds:F1} s), cables melted {summary.CablesMelted}, fires put out {summary.FiresPutOut}, event {(ShiftEventKind)summary.Event}, bonus {summary.Bonus}, wallet {(Upgrades != null && Upgrades.Wallet != null ? Upgrades.Wallet.Shown : 0)}");
            if (_director != null) { _director.End(); _director = null; }
        }

        /// <summary>A client pressed F8: the host writes the marker into its own log too, so the timelines can be merged.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void MomentRpc(Unity.Collections.FixedString64Bytes player)
        {
            if (MomentRecorder.Instance != null) { MomentRecorder.Instance.HostLogRemote(player.ToString()); }
        }

        private System.Random _bubbleRng = new System.Random(5);

        /// <summary>Host: a breakdown started, so a neighbour shouts about it a moment later (one of the buildings that want power, or any).</summary>
        private void OnBreakdownStarted(BreakdownType type)
        {
            StartCoroutine(NeighbourLine(type));
        }

        private System.Collections.IEnumerator NeighbourLine(BreakdownType type)
        {
            yield return new WaitForSeconds(BreakdownTuning.Instance.NeighbourLineDelay);
            if (_model == null || _model.State != ShiftState.Running) { yield break; }
            var candidates = new System.Collections.Generic.List<BuildingNet>();
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsServer && b.IsSpawned && b.Model != null && b.Requesting && !b.HasBubble) { candidates.Add(b); }
            }
            if (candidates.Count == 0)
            {
                foreach (BuildingNet b in BuildingNet.All)
                {
                    if (b != null && b.IsServer && b.IsSpawned && b.Model != null && b.Active) { candidates.Add(b); }
                }
            }
            if (candidates.Count == 0) { yield break; }
            BuildingNet speaker = candidates[_bubbleRng.Next(candidates.Count)];
            speaker.HostShowBubble((BubbleTrigger)((int)BubbleTrigger.Sputter + (int)type), _bubbleRng);   // the triggers follow the breakdown types: sputter, belt, breaker
        }

        /// <summary>Host: a cable melted: its building shouts, and the bots shopping afterwards know which cable it was.</summary>
        private void OnCableMelted(int outlet, int socketId)
        {
            if (outlet >= 0 && outlet < MeltsByOutlet.Length) { MeltsByOutlet[outlet]++; }
            NetMetrics.Count("melt_socket" + socketId);   // where cables melt (Prompt 15 report)
            Debug.Log($"[Run] shift {_runShift.Value}: the cable of outlet {outlet} melted at socket {socketId}");
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsServer && b.IsSpawned && b.Model != null && b.Index == socketId) { b.HostShowBubble(BubbleTrigger.Melt, _bubbleRng); break; }
            }
        }

        /// <summary>Host: how far over its rating each cable got this shift (what a shopping bot looks at).</summary>
        private void TrackOverload()
        {
            foreach (CableNet c in CableNet.All)
            {
                if (c == null || !c.IsServer || c.Outlet < 0 || c.Outlet >= PeakOverloadByOutlet.Length || c.RatingAmps <= 0f) { continue; }
                PeakOverloadByOutlet[c.Outlet] = Mathf.Max(PeakOverloadByOutlet[c.Outlet], c.LoadAmps / c.RatingAmps);
            }
        }


        private void PublishState(bool force)
        {
            UpgradeNet up = Upgrades;
            if (up != null && up.Wallet != null && _money.Value != up.Wallet.Shown) { _money.Value = up.Wallet.Shown; }
            byte state = (byte)_model.State;
            if (_state.Value != state) { _state.Value = state; }
            if (_countdown.Value != _model.CountdownNumber) { _countdown.Value = _model.CountdownNumber; }
            if (!force && Time.unscaledTime < _nextTimeSync) { return; }
            _nextTimeSync = Time.unscaledTime + 1f / Mathf.Max(0.1f, ShiftTuning.Instance.SyncRateHz);
            float shown = Mathf.Ceil(_model.TimeLeft * 4f) / 4f;
            if (!Mathf.Approximately(shown, _timeLeft.Value)) { _timeLeft.Value = shown; }
        }
    }
}
