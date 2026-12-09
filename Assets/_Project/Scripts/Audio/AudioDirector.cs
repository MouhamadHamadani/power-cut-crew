using System.Collections;
using System.Collections.Generic;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Economy;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.Audio
{
    /// <summary>
    /// Turns what happens in the game into sounds, on every machine alike. It listens to the events the thin network behaviours raise from replicated state (a breakdown started,
    /// a cable was plugged in, a building got power) and reads the rest every frame (the generator's load and heat for its loop, fuel flowing, who walks where). It never sends anything.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        private struct Steps
        {
            public Vector3 Last;
            public float Distance, Air;
            public bool Known;
        }

        private AudioManager _audio;
        private readonly Dictionary<NetPlayer, Steps> _steps = new Dictionary<NetPlayer, Steps>();
        private readonly List<NetPlayer> _walkers = new List<NetPlayer>();
        private float _sputterClock = -1f;
        private bool _wasPouring;
        private float _tense;
        private float _nextButtonScan;

        private void Awake() => _audio = GetComponent<AudioManager>();

        /// <summary>A themed menu control asked for a sound by its cue name (UiTheme).</summary>
        private void OnThemedSound(string cue)
        {
            if (System.Enum.TryParse(cue, out SoundId id)) { _audio.Play(id); }
        }

        private void OnEnable()
        {
            UI.ThemedUi.Sound += OnThemedSound;
            BreakdownNet.Sound += OnBreakdownSound;
            CableNet.Sound += OnCableSound;
            GeneratorNet.StateChanged += OnGeneratorState;
            GeneratorNet.Pulled += OnPulled;
            PowerSocket.PoweredChanged += OnSocketPowered;
            BuildingNet.BecameAngry += OnBuildingAngry;
            BuildingNet.BubbleShown += OnBubble;
            BuildingNet.RequestPaid += OnRequestPaid;
            ShiftNet.StateChanged += OnShiftState;
            ShiftNet.CountdownTick += OnCountdown;
            ShiftNet.MoneyEarned += OnMoney;
            UpgradeNet.Upgraded += OnUpgraded;
            MomentRecorder.MarkedMoment += OnMoment;
            NetworkPhysicsItem.HeldChanged += OnHeldChanged;
            Hazards.HazardNet.Spilled += OnSpilled;
            FlashlightState.Clicked += OnFlashlightClicked;
            FlashlightState.Died += OnFlashlightDied;
            Hazards.HazardNet.Ignited += OnIgnited;
            Hazards.HazardNet.Stumbled += OnStumbled;
            ShiftNet.EventChanged += OnEventChanged;
            ShiftNet.BonusPaid += OnBonusPaid;
        }

        private void OnFlashlightClicked(bool on) => _audio.Play(SoundId.FlashlightClick);
        private void OnFlashlightDied() => _audio.Play(SoundId.FlashlightDying);
        private void OnSpilled(Vector3 at) => _audio.Play(SoundId.FuelSplash, at);
        private void OnIgnited(Vector3 at) => _audio.Play(SoundId.FireIgnite, at);
        private void OnStumbled() => _audio.Play(SoundId.Bump, NetPlayer.Local != null ? NetPlayer.Local.transform.position : Vector3.zero);
        private void OnBonusPaid(int amount) => _audio.Play(SoundId.SummaryGood);

        private void OnEventChanged(ShiftEventKind kind, bool active)
        {
            if (!active) { return; }
            _audio.Play(SoundId.EventStinger);
            // the warning shout of the sabotage comes with the neighbor's bubble; a heatwave and a final get the street grumbling
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsSpawned && kind != ShiftEventKind.Sabotage) { Say(b, VoiceMood.Grumble); break; }
            }
        }

        private void UpdateHazards()
        {
            Hazards.HazardNet net = Hazards.HazardNet.Instance;
            Camera cam = Camera.main;
            Hazards.PuddleState nearest = default;
            bool fire = net != null && net.IsSpawned && net.NearestFire(cam != null ? cam.transform.position : Vector3.zero, out nearest);
            _audio.Loop(SoundId.FireLoop, fire ? 1f : 0f, 1f, fire ? nearest.Position + Vector3.up * 0.5f : default);
            bool spraying = false;
            Vector3 at = default;
            foreach (Hazards.Extinguisher e in Hazards.Extinguisher.All)
            {
                if (e == null || !e.IsSpawned || !e.Spraying) { continue; }
                spraying = true;
                at = e.transform.position;
            }
            _audio.Loop(SoundId.ExtinguisherLoop, spraying ? 1f : 0f, 1f, at);
        }

        private void OnDisable()
        {
            UI.ThemedUi.Sound -= OnThemedSound;
            BreakdownNet.Sound -= OnBreakdownSound;
            CableNet.Sound -= OnCableSound;
            GeneratorNet.StateChanged -= OnGeneratorState;
            GeneratorNet.Pulled -= OnPulled;
            PowerSocket.PoweredChanged -= OnSocketPowered;
            BuildingNet.BecameAngry -= OnBuildingAngry;
            BuildingNet.BubbleShown -= OnBubble;
            BuildingNet.RequestPaid -= OnRequestPaid;
            ShiftNet.StateChanged -= OnShiftState;
            ShiftNet.CountdownTick -= OnCountdown;
            ShiftNet.MoneyEarned -= OnMoney;
            UpgradeNet.Upgraded -= OnUpgraded;
            MomentRecorder.MarkedMoment -= OnMoment;
            NetworkPhysicsItem.HeldChanged -= OnHeldChanged;
            Hazards.HazardNet.Spilled -= OnSpilled;
            FlashlightState.Clicked -= OnFlashlightClicked;
            FlashlightState.Died -= OnFlashlightDied;
            Hazards.HazardNet.Ignited -= OnIgnited;
            Hazards.HazardNet.Stumbled -= OnStumbled;
            ShiftNet.EventChanged -= OnEventChanged;
            ShiftNet.BonusPaid -= OnBonusPaid;
        }

        // ---------- events (public: tests and other directors call them) ----------

        public void OnBreakdownSound(BreakdownSound sound, Vector3 at) => _audio.Play(CueMap.For(sound), at);

        public void OnCableSound(CableSound sound, Vector3 at) => _audio.Play(CueMap.For(sound), at);

        private static Vector3 GeneratorPosition => GeneratorNet.Instance != null ? GeneratorNet.Instance.transform.position + Vector3.up * 0.6f : Vector3.zero;

        private void OnGeneratorState(GeneratorState previous, GeneratorState now)
        {
            switch (now)
            {
                case GeneratorState.Running: _audio.Play(SoundId.GenStart, GeneratorPosition); break;
                case GeneratorState.OutOfFuel: _audio.Play(SoundId.GenOutOfFuel, GeneratorPosition); break;
                case GeneratorState.Overheated:
                    _audio.Play(SoundId.GenOverheatWarning, GeneratorPosition);
                    _audio.Play(SoundId.GenStop, GeneratorPosition);
                    break;
                case GeneratorState.Off:
                    if (previous == GeneratorState.Running) { _audio.Play(SoundId.GenStop, GeneratorPosition); }
                    break;
            }
        }

        private void OnPulled(PullResult result)
        {
            if (result == PullResult.Started) { return; }   // the start sound has the pull in it
            _audio.Play(SoundId.GenPull, GeneratorPosition);
            if (result == PullResult.Failed) { _audio.Play(SoundId.GenSputter, GeneratorPosition); }
        }

        private static bool Flickering => BreakdownNet.Instance != null && BreakdownNet.Instance.IsSpawned && BreakdownNet.Instance.IsActive(BreakdownType.Sputter);

        private void OnSocketPowered(PowerSocket socket, bool powered)
        {
            if (Flickering) { return; }   // a coughing engine makes every lamp blink: the cough is the sound of that
            Vector3 at = socket.transform.position + Vector3.up * 1.5f;
            _audio.Play(powered ? SoundId.BuildingPowered : SoundId.BuildingLostPower, at);
            if (!powered) { return; }
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsSpawned && b.Index == socket.Id && b.Requesting && !b.Angry) { Say(b, VoiceMood.Thanks); break; }
            }
        }

        private void Say(BuildingNet building, VoiceMood mood)
        {
            _audio.Play(CueMap.For(mood), building.transform.position + Vector3.up * 3f);
        }

        private void OnBuildingAngry(BuildingNet building) => Say(building, VoiceMood.Shout);

        private void OnBubble(BuildingNet building, BubbleTrigger trigger) => Say(building, CueMap.MoodOf(trigger));

        private void OnRequestPaid(BuildingNet building) => Say(building, VoiceMood.PayUp);

        private void OnShiftState(ShiftState previous, ShiftState now)
        {
            if (now == ShiftState.Running)
            {
                _audio.Play(SoundId.CountdownGo);
                _audio.Play(SoundId.ShiftStartStinger);
            }
            else if (now == ShiftState.Summary)
            {
                _audio.Play(SoundId.ShiftEndStinger);
                StartCoroutine(SummaryJingle());
            }
        }

        private IEnumerator SummaryJingle()
        {
            yield return new WaitForSecondsRealtime(AudioTuning.Instance.SummaryJingleDelay);
            ShiftNet shift = ShiftNet.Instance;
            if (shift == null || !shift.IsSpawned || shift.State != ShiftState.Summary) { yield break; }
            var verdict = (ShiftVerdict)shift.Summary.Verdict;
            _audio.Play(verdict == ShiftVerdict.Loved || verdict == ShiftVerdict.Good ? SoundId.SummaryGood : SoundId.SummaryBad);
        }

        private void OnCountdown(int number) => _audio.Play(SoundId.CountdownBeep);

        private void OnMoney(int amount)
        {
            ShiftNet shift = ShiftNet.Instance;
            if (shift != null && shift.State == ShiftState.Running) { _audio.Play(SoundId.Payment); }
        }

        private void OnUpgraded() => _audio.Play(SoundId.UpgradeBought);

        private void OnMoment() => _audio.Play(SoundId.MomentBlip);

        private void OnHeldChanged(NetworkPhysicsItem item, bool held)
        {
            if (item == null) { return; }
            if (held) { _audio.Play(SoundId.ItemPickup, item.transform.position); return; }
            var cable = item.GetComponent<CableNet>();
            if (cable != null && (cable.State == CableState.Plugged || cable.State == CableState.Snapped)) { return; }   // the plug-in and the snap have their own sound
            _audio.Play(CueMap.ForDrop(item.Kind), item.transform.position);
        }

        // ---------- every frame ----------

        private void Update()
        {
            UpdateGenerator();
            UpdateHazards();
            UpdateFuel();
            UpdateBeds();
            UpdateFootsteps();
            if (!Application.isBatchMode && Time.unscaledTime >= _nextButtonScan)
            {
                // ponytail: a scan once a second instead of a hook in every place that builds a button; a registry on the buttons themselves if this ever shows in a profile
                _nextButtonScan = Time.unscaledTime + 1f;
                foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    // themed buttons and switches play their own sounds through UI.ThemedUi (Prompt 12)
                    if (b.GetComponent<UiButtonSounds>() == null && b.GetComponent<UI.ThemedButton>() == null && b.GetComponent<UI.ThemedToggle>() == null) { b.gameObject.AddComponent<UiButtonSounds>(); }
                }
            }
        }

        private void UpdateGenerator()
        {
            AudioTuning t = AudioTuning.Instance;
            GeneratorNet gen = GeneratorNet.Instance;
            bool running = gen != null && gen.IsSpawned && gen.IsRunning;
            BreakdownNet breakdowns = BreakdownNet.Instance != null && BreakdownNet.Instance.IsSpawned ? BreakdownNet.Instance : null;
            if (!running)
            {
                _audio.Loop(SoundId.GenLoop, 0f);
                _audio.Loop(SoundId.GenRattleLoop, 0f);
                _audio.Loop(SoundId.BeltSquealLoop, 0f);
                _sputterClock = -1f;
            }
            else
            {
                float load = gen.RatedAmps > 0f ? gen.Load / gen.RatedAmps : 0f;
                float volume = Mathf.Lerp(t.GeneratorVolumeIdle, t.GeneratorVolumeRated, Mathf.Clamp01(load));
                float pitch = Mathf.LerpUnclamped(t.GeneratorPitchIdle, t.GeneratorPitchRated, Mathf.Clamp(load, 0f, 1.5f));
                if (breakdowns != null && breakdowns.IsActive(BreakdownType.Sputter))
                {
                    // the engine coughs on the breakdown's own rhythm; the dip is heard on every machine from its own clock
                    BreakdownTuning b = BreakdownTuning.Instance;
                    if (_sputterClock < 0f) { _sputterClock = 0f; }
                    float before = _sputterClock % b.DipEverySeconds;
                    _sputterClock += Time.deltaTime;
                    float phase = _sputterClock % b.DipEverySeconds;
                    float dipFrom = b.DipEverySeconds - b.DipSeconds;
                    if (phase >= dipFrom)
                    {
                        if (before < dipFrom) { _audio.Play(SoundId.GenSputter, GeneratorPosition); }
                        volume *= t.SputterDip;
                        pitch *= Mathf.Lerp(1f, t.SputterDip, 0.5f);
                    }
                }
                else { _sputterClock = -1f; }
                _audio.Loop(SoundId.GenLoop, volume, pitch, GeneratorPosition);
                _audio.Loop(SoundId.GenRattleLoop, Mathf.InverseLerp(t.RattleFromHeat, 100f, gen.Heat), 1f, GeneratorPosition);
                _audio.Loop(SoundId.BeltSquealLoop, breakdowns != null && breakdowns.IsActive(BreakdownType.Belt) ? 1f : 0f, 1f, GeneratorPosition);
                if (gen.Heat >= t.OverheatWarnHeat) { _audio.Play(SoundId.GenOverheatWarning, GeneratorPosition); }   // the cue's own interval makes it a slow beep
            }
            _audio.Loop(SoundId.BreakerBuzzLoop, breakdowns != null && breakdowns.IsActive(BreakdownType.Breaker) ? 1f : 0f, 1f, GeneratorPosition);
        }

        private void UpdateFuel()
        {
            bool flowing = false, pouring = false;
            Vector3 at = default;
            foreach (FuelCan can in FuelCan.All)
            {
                if (can == null || !can.IsSpawned || (!can.Pouring && !can.Filling)) { continue; }
                flowing = true;
                pouring |= can.Pouring;
                at = can.transform.position;
            }
            _audio.Loop(SoundId.FuelPourLoop, flowing ? 1f : 0f, 1f, at);
            if (pouring && !_wasPouring) { _audio.Play(SoundId.TankCap, GeneratorPosition + Vector3.up * 0.5f); }
            _wasPouring = pouring;
        }

        /// <summary>The share (0..1) of the buildings that want power and have none.</summary>
        public static float DarkShare()
        {
            int wanting = 0, dark = 0;
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b == null || !b.IsSpawned || !b.Requesting) { continue; }
                wanting++;
                if (!b.Powered) { dark++; }
            }
            return wanting == 0 ? 0f : dark / (float)wanting;
        }

        private void UpdateBeds()
        {
            AudioTuning t = AudioTuning.Instance;
            ShiftNet shift = ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned ? ShiftNet.Instance : null;
            bool inStreet = shift != null;
            bool blackout = inStreet && shift.State == ShiftState.Running;
            // the main menu's live street: a quieter night bed under the menu music (Prompt 12)
            _audio.Loop(SoundId.AmbStreet, inStreet ? t.StreetBedVolume : (Core.StreetState.MenuBackdrop ? t.StreetBedVolume * 0.6f : 0f));
            _audio.Loop(SoundId.AmbBlackout, blackout ? t.BlackoutBedVolume : 0f);

            float tenseTarget = blackout && DarkShare() >= t.TenseFromDarkShare ? 1f : 0f;
            _tense = Mathf.MoveTowards(_tense, tenseTarget, Time.unscaledDeltaTime / Mathf.Max(0.1f, t.MusicFadeSeconds));
            _audio.Loop(SoundId.MusicCalm, (1f - _tense) * t.CalmMusicVolume);
            _audio.Loop(SoundId.MusicTense, _tense * t.TenseMusicVolume);
        }

        private void UpdateFootsteps()
        {
            AudioTuning t = AudioTuning.Instance;
            if (_steps.Count > NetPlayer.ByClient.Count + 4) { _steps.Clear(); }   // players that left
            _walkers.Clear();
            foreach (NetPlayer p in NetPlayer.ByClient.Values) { if (p != null && p.IsSpawned) { _walkers.Add(p); } }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            foreach (NetPlayer p in _walkers)
            {
                Vector3 pos = p.transform.position;
                _steps.TryGetValue(p, out Steps s);
                if (!s.Known) { s.Known = true; s.Last = pos; _steps[p] = s; continue; }
                Vector3 moved = pos - s.Last;
                s.Last = pos;
                moved.y = 0f;
                float speed = moved.magnitude / dt;
                bool grounded = Physics.Raycast(pos + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (!grounded)
                {
                    s.Air += Time.deltaTime;
                }
                else
                {
                    SurfaceTag tag = hit.collider.GetComponentInParent<SurfaceTag>();
                    SurfaceKind surface = tag != null ? tag.Kind : SurfaceKind.Concrete;
                    if (s.Air >= t.LandAfterAirSeconds) { _audio.Play(SoundId.Land, pos); s.Distance = 0f; }
                    s.Air = 0f;
                    if (speed >= t.MinStepSpeed && speed < 30f)   // faster than that is a teleport, not a walk
                    {
                        s.Distance += moved.magnitude;
                        if (s.Distance >= t.StrideMeters + t.StridePerSpeed * speed)
                        {
                            s.Distance = 0f;
                            _audio.Play(CueMap.For(surface), pos);
                        }
                    }
                }
                _steps[p] = s;
            }
        }
    }
}
