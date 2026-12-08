using System.Globalization;
using PowerCutCrew.Economy;
using PowerCutCrew.Generator;
using PowerCutCrew.Localization;
using PowerCutCrew.Net;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// The shift's screen: the HUD strip at the top (time left, crew money, generator load against its rating), the lobby hint, the big 3-2-1,
    /// and the summary screen with its verdict (everyone sees the same numbers; only the host gets the buttons). Also dims the street while the
    /// power cut runs. Everything is localized and RTL-correct.
    /// </summary>
    public class ShiftHud : MonoBehaviour
    {
        [Header("HUD strip")]
        [SerializeField] private LocalizedRtlText _time;
        [SerializeField] private LocalizedRtlText _money;
        [SerializeField] private LocalizedRtlText _load;
        [SerializeField] private LocalizedRtlText _lobbyHint;
        [SerializeField] private TMP_Text _countdown;

        [Header("Summary")]
        [SerializeField] private GameObject _summaryRoot;
        [SerializeField] private LocalizedRtlText _sumUptime;
        [SerializeField] private LocalizedRtlText _sumMoney;
        [SerializeField] private LocalizedRtlText _sumAngry;
        [SerializeField] private LocalizedRtlText _sumOverheats;
        [SerializeField] private LocalizedRtlText _sumSnaps;
        [SerializeField] private LocalizedRtlText _sumPulls;
        [SerializeField] private LocalizedRtlText _sumFixed;
        [SerializeField] private LocalizedRtlText _sumFixTime;
        [SerializeField] private LocalizedRtlText _sumMelted;
        [SerializeField] private GameObject _summaryCard;
        [SerializeField] private Button _shopButton;
        [SerializeField] private ShopPanel _shopPanel;
        [SerializeField] private LocalizedRtlText _sumVerdict;
        [SerializeField] private GameObject _hostButtons;
        [SerializeField] private GameObject _waiting;
        [SerializeField] private Button _againButton;
        [SerializeField] private Button _menuButton;

        [Header("Beta (Prompt 10): fires, events, the run")]
        [SerializeField] private LocalizedRtlText _sumFires;
        [SerializeField] private GameObject _eventBanner;
        [SerializeField] private LocalizedRtlText _eventTitle;
        [SerializeField] private LocalizedRtlText _eventText;
        [SerializeField] private GameObject _eventChip;
        [SerializeField] private LocalizedRtlText _eventChipText;
        [SerializeField] private GameObject _fireWarning;
        [SerializeField] private LocalizedRtlText _runLabel;
        [SerializeField] private Button _runButton;
        [SerializeField] private GameObject _runPanel;
        [SerializeField] private LocalizedRtlText[] _runLines = new LocalizedRtlText[0];
        [SerializeField] private GameObject _runHostButtons;
        [SerializeField] private GameObject _runWaiting;
        [SerializeField] private Button _runAgain;
        [SerializeField] private Button _runMenu;

        private float _bannerUntil;
        private string _runLabelShown, _sumFiresShown, _runShown;

        public bool EventBannerVisible => _eventBanner != null && _eventBanner.activeSelf;
        public bool FireWarningVisible => _fireWarning != null && _fireWarning.activeSelf;
        public bool RunPanelVisible => _runPanel != null && _runPanel.activeSelf;

        private ShiftNet _shift;
        private string _timeShown, _moneyShown, _loadShown;
        private ShiftState _stateShown = (ShiftState)255;
        private ShiftSummaryData _summaryShown;
        private bool _captured;
        private float _mood;
        private Light _sun;
        private float _sunDay;
        private Color _ambientDay;
        private UnityEngine.Rendering.AmbientMode _ambientModeDay;

        public bool SummaryVisible => _summaryRoot != null && _summaryRoot.activeSelf;
        public bool SummaryCardVisible => SummaryVisible && _summaryCard != null && _summaryCard.activeSelf;

        /// <summary>The growing street's panel and banner (Prompt 13 D).</summary>
        public GrowthHud Growth { get; private set; }
        public bool ShopVisible => _shopPanel != null && _shopPanel.gameObject.activeSelf;
        public ShopPanel Shop => _shopPanel;
        public Button ShopButton => _shopButton;
        public string ShownTime => _timeShown;
        public string ShownMoney => _moneyShown;

        public void Bind(ShiftNet shift)
        {
            _shift = shift;
            if (_againButton != null) { _againButton.onClick.AddListener(() => _shift.HostAnotherShift()); }
            if (_shopButton != null)
            {
                _shopButton.onClick.AddListener(() =>
                {
                    Debug.Log("[UI] shop opened");
                    if (_shift.Upgrades != null) { _shift.Upgrades.HostSetShop(true); }
                });
                _shopButton.gameObject.SetActive(!UpgradeNet.Disabled);
            }
            if (_shopPanel != null) { _shopPanel.Bind(shift); _shopPanel.gameObject.SetActive(false); }
            if (_menuButton != null) { _menuButton.onClick.AddListener(() => { if (NetSession.Instance != null) { NetSession.Instance.LeaveToMenu(); } }); }
            if (_runButton != null) { _runButton.onClick.AddListener(() => _shift.HostShowRun()); _runButton.gameObject.SetActive(false); }
            if (_runAgain != null) { _runAgain.onClick.AddListener(() => _shift.HostAnotherShift()); }
            if (_runMenu != null) { _runMenu.onClick.AddListener(() => { if (NetSession.Instance != null) { NetSession.Instance.LeaveToMenu(); } }); }
            foreach (GameObject go in new[] { _eventBanner, _eventChip, _fireWarning, _runPanel }) { if (go != null) { go.SetActive(false); } }
            ShiftNet.EventChanged += OnEventChanged;
            ShiftNet.BonusPaid += OnBonusPaid;
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            _sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            if (_sun != null) { _sunDay = _sun.intensity; }
            _ambientDay = RenderSettings.ambientLight;
            _ambientModeDay = RenderSettings.ambientMode;
            _summaryRoot.SetActive(false);
            _countdown.gameObject.SetActive(false);
            var help = GetComponent<HelpHud>();
            if (help != null) { help.Bind(shift); }
            Growth = gameObject.AddComponent<GrowthHud>();
            Growth.Bind(shift, this);
        }

        // ---------- events, fire, the run ----------

        public static string EventKey(ShiftEventKind kind) => "shift.event." + ShiftEventDirector.Name(kind);

        private void OnEventChanged(ShiftEventKind kind, bool active)
        {
            if (!active || _eventBanner == null || kind == ShiftEventKind.None) { return; }
            _eventTitle.Format = null;
            _eventTitle.SetKey(EventKey(kind) + ".title");
            _eventText.SetKey(EventKey(kind) + ".text");
            _eventChipText.SetKey(EventKey(kind) + ".title");
            _bannerUntil = Time.time + ShiftTuning.Instance.EventBannerSeconds;
        }

        private void OnBonusPaid(int amount)
        {
            if (_eventBanner == null) { return; }
            _eventTitle.Format = text => string.Format(CultureInfo.InvariantCulture, text, amount);
            _eventTitle.SetKey("shift.event.bonus.title");
            _eventText.SetKey("shift.event.bonus.text");
            _bannerUntil = Time.time + ShiftTuning.Instance.EventBannerSeconds;
        }

        private void UpdateBeta(ShiftState state)
        {
            bool running = state == ShiftState.Running;
            bool banner = running && Time.time < _bannerUntil;
            if (_eventBanner != null && _eventBanner.activeSelf != banner) { _eventBanner.SetActive(banner); }
            bool chip = running && _shift.EventActive && !banner;
            if (_eventChip != null && _eventChip.activeSelf != chip) { _eventChip.SetActive(chip); }

            Hazards.HazardNet hazards = Hazards.HazardNet.Instance;
            bool fire = running && hazards != null && hazards.IsSpawned && hazards.BurningCount > 0;
            if (_fireWarning != null && _fireWarning.activeSelf != fire) { _fireWarning.SetActive(fire); }

            if (_runLabel != null)
            {
                bool show = state != ShiftState.Summary;
                if (_runLabel.gameObject.activeSelf != show) { _runLabel.gameObject.SetActive(show); }
                SetValues(_runLabel, ref _runLabelShown, _shift.RunShift + "/" + _shift.RunLength, _shift.RunShift, _shift.RunLength);
            }

            bool summary = state == ShiftState.Summary;
            bool runScreen = summary && _shift.RunScreen;
            if (_runPanel != null && _runPanel.activeSelf != runScreen)
            {
                _runPanel.SetActive(runScreen);
                if (runScreen) { _runShown = null; }
            }
            if (summary && _runButton != null)
            {
                bool over = _shift.RunOver && _shift.IsServer;
                if (_runButton.gameObject.activeSelf != over) { _runButton.gameObject.SetActive(over); }
                if (_againButton != null && _againButton.gameObject.activeSelf == over) { _againButton.gameObject.SetActive(!over); }
            }
            if (!runScreen) { return; }
            if (_summaryCard != null && _summaryCard.activeSelf) { _summaryCard.SetActive(false); }
            if (_runHostButtons != null) { _runHostButtons.SetActive(_shift.IsServer); }
            if (_runWaiting != null) { _runWaiting.SetActive(!_shift.IsServer); }
            RunSummaryData run = _shift.Run;
            string shown = $"{run.TotalMoney}/{run.AverageUptime}/{run.BreakdownsFixed}/{run.CablesMelted}/{run.FiresPutOut}/{run.BestShift}/{run.WorstShift}";
            if (shown == _runShown || _runLines.Length < 7) { return; }
            _runShown = shown;
            RunLine(0, "run.money", run.TotalMoney);
            RunLine(1, "run.uptime", run.AverageUptime.ToString("0.#", CultureInfo.InvariantCulture));
            RunLine(2, "run.fixed", run.BreakdownsFixed);
            RunLine(3, "run.melted", run.CablesMelted);
            RunLine(4, "run.fires", run.FiresPutOut);
            if (run.BestMoment >= 0f) { RunLine(5, "run.best_moment", run.BestShift, MomentLog.Clock(run.BestMoment)); }
            else { RunLine(5, "run.best_shift", run.BestShift, run.BestUptime.ToString("0.#", CultureInfo.InvariantCulture)); }
            if (run.WorstMoment >= 0f) { RunLine(6, "run.worst_moment", run.WorstShift, MomentLog.Clock(run.WorstMoment)); }
            else { RunLine(6, "run.worst_shift", run.WorstShift, run.WorstUptime.ToString("0.#", CultureInfo.InvariantCulture)); }
        }

        private void RunLine(int line, string key, params object[] args)
        {
            _runLines[line].Format = text => string.Format(CultureInfo.InvariantCulture, text, args);
            _runLines[line].SetKey(key);
        }

        private static Light FindSun()
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { return l; }
            }
            return null;
        }

        private static void SetValues(LocalizedRtlText label, ref string shown, string value, params object[] args)
        {
            if (shown == value) { return; }
            shown = value;
            label.Format = text => string.Format(CultureInfo.InvariantCulture, text, args);
            label.Refresh();
        }

        private string _sumUptimeShown, _sumMoneyShown, _sumAngryShown, _sumOverheatsShown, _sumSnapsShown, _sumPullsShown, _sumFixedShown, _sumFixTimeShown, _sumMeltedShown, _verdictShown;

        private void Update()
        {
            if (_shift == null || !_shift.IsSpawned) { return; }
            ShiftState state = _shift.State;

            // strip
            int seconds = Mathf.Max(0, Mathf.CeilToInt(state == ShiftState.Lobby ? _shift.Duration : _shift.TimeLeft));
            string time = $"{seconds / 60}:{seconds % 60:00}";
            if (time != _timeShown)
            {
                _timeShown = time;
                _time.Format = text => string.Format(CultureInfo.InvariantCulture, text, time);
                _time.Refresh();
            }
            string money = _shift.Money.ToString(CultureInfo.InvariantCulture);
            if (money != _moneyShown)
            {
                _moneyShown = money;
                _money.Format = text => string.Format(CultureInfo.InvariantCulture, text, money);
                _money.Refresh();
            }
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen != null)
            {
                string load = $"{gen.Load.ToString("0.#", CultureInfo.InvariantCulture)}|{gen.RatedAmps.ToString("0.#", CultureInfo.InvariantCulture)}";
                if (load != _loadShown)
                {
                    _loadShown = load;
                    string[] parts = load.Split('|');
                    _load.Format = text => string.Format(CultureInfo.InvariantCulture, text, parts[0], parts[1]);
                    _load.Refresh();
                }
            }

            bool lobbyHint = state == ShiftState.Lobby && !TutorialController.StepCardShowing;   // the tutorial card says the same thing in the first shift
            if (_lobbyHint.gameObject.activeSelf != lobbyHint) { _lobbyHint.gameObject.SetActive(lobbyHint); }
            if (state != _stateShown)
            {
                _stateShown = state;
                bool summary = state == ShiftState.Summary;
                _summaryRoot.SetActive(summary);
                bool host = _shift.IsServer;
                _hostButtons.SetActive(summary && host);
                _waiting.SetActive(summary && !host);
                SetCapture(summary && host);
            }
            if (state == ShiftState.Countdown)
            {
                _countdown.gameObject.SetActive(true);
                _countdown.text = _shift.Countdown.ToString(CultureInfo.InvariantCulture);
            }
            else if (_countdown.gameObject.activeSelf)
            {
                _countdown.gameObject.SetActive(false);
            }
            if (state == ShiftState.Summary)
            {
                bool shop = _shift.ShopOpen && !UpgradeNet.Disabled && !_shift.RunScreen;
                if (_summaryCard != null && _summaryCard.activeSelf == shop) { _summaryCard.SetActive(!shop); }
                if (_shopPanel != null && _shopPanel.gameObject.activeSelf != shop) { _shopPanel.gameObject.SetActive(shop); }
                if (!shop) { UpdateSummary(); UpdateShopButton(); }
            }
            else { _shopFocused = false; }
            UpdateBeta(state);
            UpdateMood(state);
        }

        private bool _shopFocused;
        private Color _shopColor = new Color(-1f, 0f, 0f);

        /// <summary>The summary's Shop button: first in the row, lit when the wallet buys something, and focused for keyboard / gamepad (Enter or South opens it).</summary>
        private void UpdateShopButton()
        {
            if (_shopButton == null || !_shopButton.gameObject.activeInHierarchy || !_shift.IsServer) { _shopFocused = false; return; }
            UpgradeNet up = _shift.Upgrades;
            bool affordable = false;
            if (up != null && up.Model != null)
            {
                for (int id = 0; id < UpgradeId.Count && !affordable; id++) { affordable = up.Model.Check(id, _shift.Money) == PurchaseResult.Ok; }
            }
            if (_shopColor.r < 0f) { _shopColor = _shopButton.image.color; }
            _shopButton.image.color = affordable ? new Color32(0xB8, 0x86, 0x10, 0xFF) : _shopColor;
            if (_shopButton.transform.GetSiblingIndex() != 0) { _shopButton.transform.SetAsFirstSibling(); }
            if (!_shopFocused && EventSystem.current != null)
            {
                _shopFocused = true;
                GameObject first = affordable || _againButton == null || !_againButton.gameObject.activeInHierarchy ? _shopButton.gameObject : _againButton.gameObject;
                EventSystem.current.SetSelectedGameObject(first);
            }
        }

        private void UpdateSummary()
        {
            ShiftSummaryData s = _shift.Summary;
            if (_sumFires != null) { SetValues(_sumFires, ref _sumFiresShown, s.FiresPutOut.ToString(CultureInfo.InvariantCulture), s.FiresPutOut); }
            SetValues(_sumUptime, ref _sumUptimeShown, s.UptimePercent.ToString("0.#", CultureInfo.InvariantCulture), s.UptimePercent.ToString("0.#", CultureInfo.InvariantCulture));
            SetValues(_sumMoney, ref _sumMoneyShown, s.Money.ToString(CultureInfo.InvariantCulture), s.Money);
            SetValues(_sumAngry, ref _sumAngryShown, s.AngryBuildings.ToString(CultureInfo.InvariantCulture), s.AngryBuildings);
            SetValues(_sumOverheats, ref _sumOverheatsShown, s.Overheats.ToString(CultureInfo.InvariantCulture), s.Overheats);
            SetValues(_sumSnaps, ref _sumSnapsShown, s.Snaps.ToString(CultureInfo.InvariantCulture), s.Snaps);
            SetValues(_sumPulls, ref _sumPullsShown, s.FailedPulls.ToString(CultureInfo.InvariantCulture), s.FailedPulls);
            SetValues(_sumMelted, ref _sumMeltedShown, s.CablesMelted.ToString(CultureInfo.InvariantCulture), s.CablesMelted);
            SetValues(_sumFixed, ref _sumFixedShown, s.BreakdownsFixed.ToString(CultureInfo.InvariantCulture), s.BreakdownsFixed);
            string fixTime = s.AvgFixSeconds.ToString("0.#", CultureInfo.InvariantCulture);
            SetValues(_sumFixTime, ref _sumFixTimeShown, fixTime, fixTime);
            string verdictKey = VerdictKey((ShiftVerdict)s.Verdict);
            if (verdictKey != _verdictShown)
            {
                _verdictShown = verdictKey;
                _sumVerdict.SetKey(verdictKey);
            }
        }

        public static string VerdictKey(ShiftVerdict v)
        {
            switch (v)
            {
                case ShiftVerdict.Loved: return "shift.verdict.loved";
                case ShiftVerdict.Good: return "shift.verdict.good";
                case ShiftVerdict.Meh: return "shift.verdict.meh";
                default: return "shift.verdict.bad";
            }
        }

        private void SetCapture(bool on)
        {
            if (_captured == on) { return; }
            _captured = on;
            HumanInput.UiCapture = on;   // the summary's buttons need the mouse
        }

        /// <summary>While the power cut runs the street goes dark.</summary>
        private void UpdateMood(ShiftState state)
        {
            if (PowerCutCrew.Core.StreetState.LightingManaged) { return; }   // the dressed street lights itself (StreetMood)
            ShiftTuning t = ShiftTuning.Instance;
            float target = state == ShiftState.Running ? 1f : 0f;
            _mood = Mathf.MoveTowards(_mood, target, Time.deltaTime / Mathf.Max(0.1f, t.MoodSeconds));
            if (_mood <= 0f && target <= 0f)
            {
                if (RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Flat)
                {
                    RenderSettings.ambientMode = _ambientModeDay;
                    RenderSettings.ambientLight = _ambientDay;
                    if (_sun != null) { _sun.intensity = _sunDay; }
                }
                return;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(t.DayAmbient, t.NightAmbient, _mood);
            if (_sun != null) { _sun.intensity = Mathf.Lerp(_sunDay, _sunDay * t.NightSunIntensity, _mood); }
        }

        private void OnDestroy()
        {
            ShiftNet.EventChanged -= OnEventChanged;
            ShiftNet.BonusPaid -= OnBonusPaid;
            if (_captured) { HumanInput.UiCapture = false; }
            if (_mood > 0f)
            {
                RenderSettings.ambientMode = _ambientModeDay;
                RenderSettings.ambientLight = _ambientDay;
                if (_sun != null) { _sun.intensity = _sunDay; }
            }
        }
    }
}
