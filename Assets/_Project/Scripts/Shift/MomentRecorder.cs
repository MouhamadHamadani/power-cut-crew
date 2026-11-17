using System;
using System.IO;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Economy;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// F8 = "that was funny": appends a line to Logs/moments-&lt;session&gt;.txt (local time, shift time, player, the last 5 notable events) and shows a small toast. Every machine keeps its
    /// own log; a client's marker also goes to the host as a network event so the host's file has the whole timeline. Every machine watches the same networked state (breakdowns,
    /// melted cables, angry buildings), so each one knows the same recent events without any extra traffic. The host also writes Logs/session-&lt;id&gt;.json at the end of each shift.
    /// Bot runs press F8 themselves with <c>-f8at &lt;shift seconds&gt;</c>.
    /// </summary>
    public class MomentRecorder : MonoBehaviour
    {
        private const float ToastSeconds = 2f;

        public static MomentRecorder Instance { get; private set; }

        private readonly NotableRing _ring = new NotableRing(5);
        private string _sessionId;
        private SessionRecap _recap;
        private byte _lastMask;
        private readonly bool[] _melted = new bool[4];
        private readonly bool[] _angry = new bool[8];
        private ShiftState _lastState = ShiftState.Lobby;
        private int _breakdownsAtStart;
        private bool _botMarked;
        private GameObject _toast;
        private float _toastUntil;

        /// <summary>This machine: the player pressed F8 (a blip plays).</summary>
        public static event Action MarkedMoment;

        private readonly System.Collections.Generic.List<(int shift, float clock)> _marks = new System.Collections.Generic.List<(int, float)>();

        /// <summary>The shift clock (seconds) of the first F8 marker of a shift of this session (this machine's own and, on the host, the clients'); negative when there is none.</summary>
        public float FirstMarkIn(int shiftNumber)
        {
            foreach ((int shift, float clock) in _marks) { if (shift == shiftNumber) { return clock; } }
            return -1f;
        }

        public SessionRecap Recap => _recap;
        public int Marked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var go = new GameObject("MomentRecorder") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<MomentRecorder>();
        }

        public static string LogDirectory => Path.Combine(Application.dataPath, "..", "Logs");

        private void Awake()
        {
            Instance = this;
            UpgradeNet.Bought += OnBought;
            BreakdownNet.Started += OnBreakdownStarted;
        }

        private void OnDestroy()
        {
            UpgradeNet.Bought -= OnBought;
            BreakdownNet.Started -= OnBreakdownStarted;
            if (Instance == this) { Instance = null; }
        }

        private void Update()
        {
            if (_toast != null && Time.unscaledTime >= _toastUntil) { Destroy(_toast); _toast = null; }
            ShiftNet shift = ShiftNet.Instance;
            if (shift == null || !shift.IsSpawned) { _sessionId = null; _recap = null; return; }
            if (_sessionId == null) { StartSession(shift); }

            ShiftState state = shift.State;
            if (state != _lastState) { OnStateChanged(shift, _lastState, state); _lastState = state; }
            if (state == ShiftState.Running) { Watch(); }

            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) { Mark(); }
            float botAt = LaunchArgs.GetFloat("-f8at", -1f);
            if (botAt >= 0f && !_botMarked && state == ShiftState.Running && ShiftSeconds(shift) >= botAt) { _botMarked = true; Mark(); }
        }

        private void StartSession(ShiftNet shift)
        {
            _sessionId = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            Append("# Power Cut Crew " + PowerCutCrew.Core.BuildInfo.Version);
            _ring.Clear();
            _marks.Clear();
            _lastMask = 0;
            Array.Clear(_melted, 0, _melted.Length);
            Array.Clear(_angry, 0, _angry.Length);
            _lastState = shift.State;
            _botMarked = false;
            _recap = shift.IsServer ? new SessionRecap { sessionId = _sessionId, solo = PowerCutCrew.Core.SoloMode.Requested } : null;
        }

        private static float ShiftSeconds(ShiftNet shift) => Mathf.Max(0f, shift.Duration - shift.TimeLeft);

        private void OnStateChanged(ShiftNet shift, ShiftState from, ShiftState to)
        {
            if (to == ShiftState.Running)
            {
                _lastMask = 0;
                Array.Clear(_melted, 0, _melted.Length);
                Array.Clear(_angry, 0, _angry.Length);
                _breakdownsAtStart = NetMetrics.GetCount("breakdownsStarted");
            }
            if (to == ShiftState.Summary && from == ShiftState.Running && shift.IsServer && _recap != null) { RecordShift(shift); }
        }

        // ---------- what happened ----------

        private void Watch()
        {
            BreakdownNet breakdowns = BreakdownNet.Instance;
            if (breakdowns != null && breakdowns.IsSpawned)
            {
                byte mask = breakdowns.ActiveMask;
                for (int t = 0; t < BreakdownTypes.Count; t++)
                {
                    var type = (BreakdownType)t;
                    bool was = BreakdownTypes.Has(_lastMask, type), now = BreakdownTypes.Has(mask, type);
                    if (now && !was) { Note("breakdown started: " + BreakdownTypes.Name(type)); }
                    else if (was && !now) { Note("breakdown fixed: " + BreakdownTypes.Name(type)); }
                }
                _lastMask = mask;
            }
            for (int outlet = 0; outlet < _melted.Length; outlet++)
            {
                CableNet cable = CableNet.ForOutlet(outlet);
                bool now = cable != null && cable.IsSpawned && cable.HasMelted;
                if (now && !_melted[outlet]) { Note("cable melted: outlet " + outlet); }
                _melted[outlet] = now;
            }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b == null || !b.IsSpawned || b.Index < 0 || b.Index >= _angry.Length) { continue; }
                if (b.Angry && !_angry[b.Index]) { Note("building angry: " + b.Index); }
                _angry[b.Index] = b.Angry;
            }
        }

        private void OnBreakdownStarted(BreakdownType type) => NetMetrics.Count("breakdownsStarted");

        private void Note(string text)
        {
            _ring.Add(text);
        }

        // ---------- the marker ----------

        /// <summary>This player pressed F8.</summary>
        public void Mark()
        {
            ShiftNet shift = ShiftNet.Instance;
            if (shift == null || !shift.IsSpawned) { return; }
            string player = LocalName();
            Append(MomentLog.Line(DateTime.Now, shift.ShiftNumber, ShiftSeconds(shift), player, _ring.Items));
            _marks.Add((shift.ShiftNumber, ShiftSeconds(shift)));
            Marked++;
            NetMetrics.Count("moments");
            ShowToast();
            MarkedMoment?.Invoke();
            if (!shift.IsServer) { shift.MomentRpc(player); }
        }

        /// <summary>Host: another player pressed F8; the host's file gets the line too.</summary>
        public void HostLogRemote(string player)
        {
            ShiftNet shift = ShiftNet.Instance;
            if (shift == null) { return; }
            Append(MomentLog.Line(DateTime.Now, shift.ShiftNumber, ShiftSeconds(shift), player, _ring.Items, "(sent to host)"));
            _marks.Add((shift.ShiftNumber, ShiftSeconds(shift)));
        }

        private static string LocalName()
        {
            NetPlayer local = NetPlayer.Local;
            return local != null ? local.LogName : LaunchArgs.Role;
        }

        private void Append(string line)
        {
            Debug.Log("[Moment] " + line);
            try
            {
                Directory.CreateDirectory(LogDirectory);
                File.AppendAllText(Path.Combine(LogDirectory, $"moments-{_sessionId}.txt"), line + Environment.NewLine);
            }
            catch (Exception e) { Debug.LogWarning("[Moment] could not write the log: " + e.Message); }
        }

        private void ShowToast()
        {
            if (Application.isBatchMode) { return; }
            if (_toast == null)
            {
                GameObject prefab = Resources.Load<GameObject>("MomentToast");
                if (prefab != null) { _toast = Instantiate(prefab); }
            }
            _toastUntil = Time.unscaledTime + ToastSeconds;
        }

        // ---------- the recap ----------

        private void RecordShift(ShiftNet shift)
        {
            ShiftSummaryData s = shift.Summary;
            var r = new ShiftRecap
            {
                shift = shift.ShiftNumber,
                uptimePercent = s.UptimePercent,
                money = s.Money,
                angryBuildings = s.AngryBuildings,
                breakdownsStarted = NetMetrics.GetCount("breakdownsStarted") - _breakdownsAtStart,
                breakdownsFixed = s.BreakdownsFixed,
                cablesMelted = s.CablesMelted,
                overheats = s.Overheats,
            };
            foreach (var pair in NetPlayer.ByClient) { if (pair.Value != null) { r.players.Add(pair.Value.LogName); } }
            _recap.AddShift(r);
            WriteRecap();
        }

        private void OnBought(int id, int level)
        {
            if (_recap == null) { return; }
            _recap.AddPurchase(UpgradeId.Name(id) + " " + level);
            WriteRecap();
        }

        private void WriteRecap()
        {
            try { _recap.Write(LogDirectory); }
            catch (Exception e) { Debug.LogWarning("[Recap] could not write the session file: " + e.Message); }
        }
    }
}
