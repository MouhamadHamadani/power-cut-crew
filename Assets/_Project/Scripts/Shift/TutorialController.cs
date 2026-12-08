using System.Globalization;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Localization;
using PowerCutCrew.Net;
using PowerCutCrew.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// The first-time tutorial on this player's screen (Prompt 13 E1): one short instruction at a time that advances by itself from replicated state (<see cref="TutorialModel"/>),
    /// a pulsing arrow over what to use next, then one-time tips the first time each thing happens. Local to each player, never blocks the shift, one key skips it. It replaces
    /// the old first-shift tips. Off for bots and batch runs unless <c>-tutorial</c>; <c>-notutorial</c> forces it off.
    /// </summary>
    public class TutorialController : MonoBehaviour
    {
        public static TutorialController Instance { get; private set; }

        /// <summary>The steps run on this machine: forced by -tutorial, off by -notutorial, otherwise on for a human who has not seen them (never in bot and batch runs).</summary>
        public static bool StepsEnabled
        {
            get
            {
                if (LaunchArgs.Has("-notutorial")) { return false; }
                if (LaunchArgs.Has("-tutorial")) { return true; }
                return !LaunchArgs.Bot && !Application.isBatchMode && !GameSettings.TutorialSeen;
            }
        }

        /// <summary>The tips run (after the steps, or when the steps were seen): the same switches.</summary>
        public static bool TipsEnabled => !LaunchArgs.Has("-notutorial") && (LaunchArgs.Has("-tutorial") || (!LaunchArgs.Bot && !Application.isBatchMode));

        /// <summary>This machine is the host of a player who has not seen the tutorial: the first shift is gentler (patience, a later first pacing event).</summary>
        public static bool GentleFirstShift => StepsEnabled;

        /// <summary>What was seen is saved, except for a forced run (-tutorial is a developer switch: it must not change the saved settings).</summary>
        private static bool Persist => !LaunchArgs.Has("-tutorial");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterReplay() => UI.HowToPlayPanel.ReplayHandler = Replay;   // UI does not reference Shift: the button calls this through the handler

        /// <summary>"Replay tutorial" (How to Play): the steps and the tips run again from the next shift.</summary>
        public static void Replay()
        {
            GameSettings.TutorialSeen = false;
            GameSettings.TutorialTipsSeen = 0;
            if (Instance != null) { Instance.Restart(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null && !LaunchArgs.Has("-tutorial")) { return; }
            var go = new GameObject("TutorialController");
            DontDestroyOnLoad(go);
            go.AddComponent<TutorialController>();
        }

        private TutorialModel _model;
        private InputAction _skip;
        private Canvas _canvas;
        private RectTransform _card, _arrow;
        private Image _cardImage, _arrowImage;
        private LocalizedRtlText _text, _skipText;
        private TutorialTip? _tip;
        private float _tipUntil;
        private string _keyShown;
        private bool _built;

        public TutorialModel Model => _model;
        public TutorialStep Step => _model != null ? _model.Step : TutorialStep.StartShift;

        /// <summary>Development tool (doc screenshots): the step stays where <see cref="DevForceStep"/> put it.</summary>
        public bool DevFrozen { get; set; }

        public void DevForceStep(TutorialStep step) { if (_model != null) { _model.ForceStep(step); DevFrozen = true; } }
        /// <summary>The step card is on this player's screen (so the plain lobby hint would only say the same thing twice).</summary>
        public static bool StepCardShowing => Instance != null && Instance._model != null && StepsEnabled && !Instance._model.Finished;
        /// <summary>The one-time tip on screen now, or null (the doc screenshots wait for it).</summary>
        public TutorialTip? CurrentTip => _tip;

        private void Awake() => Instance = this;

        private void OnDestroy() { if (Instance == this) { Instance = null; } if (_skip != null) { _skip.Disable(); _skip.Dispose(); } }

        private void Restart() { _model = null; _tip = null; }

        private bool InStreet => SceneManager.GetActiveScene().name.StartsWith("Street_");

        private void Update()
        {
            if (!TipsEnabled && !StepsEnabled) { Hide(); return; }
            ShiftNet shift = ShiftNet.Instance;
            NetPlayer me = NetPlayer.Local;
            if (!InStreet || shift == null || !shift.IsSpawned || me == null || GeneratorNet.Instance == null) { Hide(); return; }
            if (_model == null)
            {
                _model = new TutorialModel(TutorialTuning.Instance.ToSettings(), GameSettings.TutorialTipsSeen);
                if (!StepsEnabled) { _model.FinishSteps(); }
                if (_skip == null && !LaunchArgs.Bot)
                {
                    _skip = new InputAction("SkipTutorial", InputActionType.Button);
                    _skip.AddBinding("<Keyboard>/t");
                    _skip.AddBinding("<Gamepad>/select");
                    _skip.Enable();
                }
                Debug.Log($"[Tutorial] starts (steps {(StepsEnabled ? "on" : "off")}, tips seen {_model.SeenTips})");
            }
            if (_skip != null && _skip.WasPressedThisFrame() && !_model.Finished && !HumanInput.PauseOpen) { SkipAll(); }

            TutorialInputs inputs = Gather(shift, me);
            TutorialStep before = _model.Step;
            if (!DevFrozen) { _model.Tick(Time.deltaTime, inputs); }
            if (_model.Step != before)
            {
                Debug.Log($"[Tutorial] step {(int)before} done -> {_model.Step}");
                if (_model.Step == TutorialStep.Done && StepsEnabled && Persist && !GameSettings.TutorialSeen) { GameSettings.TutorialSeen = true; }
            }
            if (!_built) { Build(); }
            ActiveDevice.Tick();
            _canvas.enabled = true;
            ShowStepOrTip(inputs);
            PlaceArrow(shift, me);
        }

        private void SkipAll()
        {
            Debug.Log("[Tutorial] skipped");
            _model.Skip();
            if (Persist) { GameSettings.TutorialSeen = true; GameSettings.TutorialTipsSeen = 255; }
        }

        private static TutorialInputs Gather(ShiftNet shift, NetPlayer me)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            var i = new TutorialInputs
            {
                ShiftStarted = shift.State != ShiftState.Lobby,
                ShiftRunning = shift.State == ShiftState.Running,
                FlashlightOn = FlashlightState.On,
                DistanceToGenerator = Vector3.Distance(me.transform.position, gen.transform.position),
                TankFuelFraction = gen.Capacity > 0f ? gen.Fuel / gen.Capacity : 0f,
                GeneratorRunning = gen.IsRunning,
                ShopOpen = shift.State == ShiftState.Summary && shift.ShopOpen,
                BuildingJoined = shift.NewBuildingsMask != 0 && shift.State != ShiftState.Summary,   // a building opened for this shift (the banner says which)
            };
            NetworkPhysicsItem held = NetworkPhysicsItem.HeldByLocal();
            i.PlugHeldOrPlugged = held != null && held.Kind == "plug";
            foreach (CableNet c in CableNet.All)
            {
                if (c == null || !c.IsSpawned) { continue; }
                if (c.State == CableState.Plugged) { i.PlugHeldOrPlugged = true; }
                if (c.Heat >= CableTuning.Instance.MarkerHeat || c.HasMelted) { i.CableHot = true; }
            }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b == null || !b.IsSpawned) { continue; }
                if (b.Powered && b.Requesting) { i.AnyBuildingPowered = true; }
                if (b.Angry) { i.AngryBuilding = true; }
            }
            BreakdownNet breakdowns = BreakdownNet.Instance;
            if (breakdowns != null && breakdowns.IsSpawned)
            {
                i.SputterActive = breakdowns.IsActive(BreakdownType.Sputter);
                i.BeltActive = breakdowns.IsActive(BreakdownType.Belt);
                i.BreakerActive = breakdowns.IsActive(BreakdownType.Breaker);
            }
            Hazards.HazardNet hazards = Hazards.HazardNet.Instance;
            i.FireActive = hazards != null && hazards.IsSpawned && (hazards.BurningCount > 0 || hazards.PuddleCount > 0);
            return i;
        }

        // ---------- the card ----------

        private void Build()
        {
            _built = true;
            UiTheme theme = UiTheme.Instance;
            _canvas = HudKit.MakeCanvas("TutorialCanvas", 14);
            _canvas.transform.SetParent(transform, false);
            RectTransform card = HudKit.MakeRect(_canvas.transform, "Card", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1180f, 130f));
            _card = card;
            _cardImage = card.gameObject.AddComponent<Image>();
            _cardImage.sprite = theme.Round;
            _cardImage.type = Image.Type.Sliced;
            _cardImage.color = theme.Scrim;
            _cardImage.raycastTarget = false;
            _text = HudKit.MakeText(card, "Text", "tut.step.0", 38f, theme.Cream, TextAlignmentOptions.Center, new Vector2(1120f, 84f));
            ((RectTransform)_text.transform).anchoredPosition = new Vector2(0f, 10f);
            _skipText = HudKit.MakeText(card, "Skip", "tut.skip", 24f, theme.GreyLight, TextAlignmentOptions.Center, new Vector2(1120f, 30f));
            ((RectTransform)_skipText.transform).anchoredPosition = new Vector2(0f, -48f);
            _arrowImage = HudKit.MakeImage(_canvas.transform, "Arrow", theme.Bulb, theme.Lamp, new Vector2(96f, 96f));
            _arrow = (RectTransform)_arrowImage.transform;
            _arrowImage.sprite = theme.Bulb;
            _arrowImage.type = Image.Type.Simple;
            _arrowImage.preserveAspect = true;
            _arrow.gameObject.SetActive(false);
        }

        private void Hide() { if (_canvas != null) { _canvas.enabled = false; } }

        private static string Key(string keyboard, string gamepad) => ActiveDevice.Name(keyboard, gamepad);

        /// <summary>"@click" is the mouse button: its name is a localized string (key.rightclick), every other key name is the same in every language.</summary>
        private static string KeyLabel(string key)
        {
            if (key != "@click") { return key; }
            string name = LocalizationSettings.StringDatabase.GetLocalizedString("UI", "key.rightclick");
            return string.IsNullOrEmpty(name) ? "Right click" : name;
        }

        /// <summary>The words of a step or tip with the key names of the active device filled in.</summary>
        private static string Fill(string text, string key) => string.Format(CultureInfo.InvariantCulture, text, key);

        private void ShowStepOrTip(TutorialInputs inputs)
        {
            bool steps = !_model.Finished;
            string key = null, format = null;
            if (steps)
            {
                key = TutorialModel.StepKey(_model.Step);
                format = _model.Step == TutorialStep.StartShift || _model.Step == TutorialStep.PullCord || _model.Step == TutorialStep.TakePlug || _model.Step == TutorialStep.Fuel ? Key("E", "X")
                    : _model.Step == TutorialStep.Flashlight ? Key("F", "Y") : "";
            }
            else
            {
                if (_tip.HasValue && Time.time > _tipUntil)
                {
                    _model.MarkSeen(_tip.Value);
                    if (Persist) { GameSettings.TutorialTipsSeen = _model.SeenTips; }
                    _tip = null;
                }
                if (!_tip.HasValue)
                {
                    TutorialTip? next = _model.NextTip(inputs);
                    if (next.HasValue) { _tip = next; _tipUntil = Time.time + TutorialTuning.Instance.TipSeconds; }
                }
                if (_tip.HasValue)
                {
                    key = TutorialModel.TipKey(_tip.Value);
                    format = _tip.Value == TutorialTip.Sputter ? (ActiveDevice.Name("@click", "RT")) : Key("E", "X");
                }
            }
            bool show = key != null;
            if (_card.gameObject.activeSelf != show) { _card.gameObject.SetActive(show); }
            if (!show) { _keyShown = null; return; }
            string combined = key + "|" + format;
            if (combined != _keyShown)
            {
                _keyShown = combined;
                _text.SetKey(key);
                string f = format;
                _text.Format = text => Fill(text, KeyLabel(f));   // resolved per refresh: it follows the language
                _text.Refresh();
                string skipKey = Key("T", "Select");
                _skipText.Format = text => Fill(text, skipKey);
                _skipText.Refresh();
                _skipText.gameObject.SetActive(steps);
                Debug.Log($"[Tutorial] showing {key}");
            }
        }

        // ---------- the arrow over what to use next ----------

        private Transform TargetFor(ShiftNet shift, NetPlayer me)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            switch (_model.Step)
            {
                case TutorialStep.StartShift: return shift.transform;
                case TutorialStep.WalkToGenerator: return gen.transform;
                case TutorialStep.Fuel:
                    NetworkPhysicsItem held = NetworkPhysicsItem.HeldByLocal();
                    if (held != null && held.Kind == "can") { return gen.transform; }
                    return Nearest(FuelCan.All, me.transform.position);
                case TutorialStep.PullCord: return gen.CordPoint != null ? gen.CordPoint : gen.transform;
                case TutorialStep.TakePlug:
                    CableNet nearest = null;
                    float best = float.MaxValue;
                    foreach (CableNet c in CableNet.All)
                    {
                        if (c == null || !c.IsSpawned || c.Item == null || c.Item.IsHeld || c.State == CableState.Plugged) { continue; }
                        float d = (c.transform.position - me.transform.position).sqrMagnitude;
                        if (d < best) { best = d; nearest = c; }
                    }
                    return nearest != null ? nearest.transform : gen.transform;
                case TutorialStep.PlugIn:
                    foreach (BuildingNet b in BuildingNet.All)
                    {
                        if (b != null && b.IsSpawned && b.Requesting && !b.Powered && b.Socket != null) { return b.Socket.transform; }
                    }
                    foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Active && !b.Powered && b.Socket != null) { return b.Socket.transform; } }
                    return null;
                default: return null;
            }
        }

        private static Transform Nearest(System.Collections.Generic.List<FuelCan> cans, Vector3 from)
        {
            FuelCan best = null;
            float bd = float.MaxValue;
            foreach (FuelCan c in cans)
            {
                if (c == null || !c.IsSpawned || c.Item.IsHeld) { continue; }
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            return best != null ? best.transform : null;
        }

        private void PlaceArrow(ShiftNet shift, NetPlayer me)
        {
            Transform target = _model.Finished ? null : TargetFor(shift, me);
            Camera cam = Camera.main;
            if (target == null || cam == null) { _arrow.gameObject.SetActive(false); return; }
            Vector3 world = target.position + Vector3.up * (_model.Step == TutorialStep.StartShift ? 1.7f : 1.2f);
            Vector3 sp = cam.WorldToScreenPoint(world);
            float margin = 90f;
            bool behind = sp.z < 0f;
            if (behind) { sp.x = Screen.width - sp.x; sp.y = margin; }
            sp.x = Mathf.Clamp(sp.x, margin, Screen.width - margin);
            sp.y = Mathf.Clamp(sp.y, margin + 200f, Screen.height - margin);
            float pulse = GameSettings.ReduceMotion ? 1f : 1f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f);
            _arrow.gameObject.SetActive(true);
            _arrow.position = sp;
            _arrow.localScale = Vector3.one * pulse;
        }
    }
}
