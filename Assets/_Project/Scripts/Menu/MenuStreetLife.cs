using System.Collections.Generic;
using PowerCutCrew.Audio;
using PowerCutCrew.Buildings;
using PowerCutCrew.Characters;
using PowerCutCrew.Core;
using PowerCutCrew.Vfx;
using UnityEngine;

namespace PowerCutCrew.Menu
{
    /// <summary>
    /// Keeps the main menu's street alive without any network (Prompt 12): the motor idles (it trembles, puffs exhaust and hums, now and then it coughs and sparks),
    /// the mains power comes and goes (StreetState.PowerCut: the street's own lighting follows), in a cut some buildings stay lit on the motor and others go dark,
    /// the neighbors lean out, wave when their lights come back and shake a fist when they stay dark, the overhead cables sway, a street lamp buzzes and flickers.
    /// "Reduce motion" keeps the motor still and the lights steady (the sounds stay).
    /// </summary>
    public class MenuStreetLife : MonoBehaviour
    {
        [SerializeField] private Transform _motor;
        [SerializeField] private Transform _exhaust;
        [SerializeField] private Transform[] _sway = new Transform[0];
        [SerializeField] private Light _buzzingLamp;
        [Tooltip("Mains on for this long, then a cut for that long (s, random within).")]
        [SerializeField] private Vector2 _mainsSeconds = new Vector2(9f, 16f), _cutSeconds = new Vector2(10f, 18f);
        [SerializeField] private Vector2 _coughEvery = new Vector2(9f, 20f);

        private readonly List<BuildingDress> _buildings = new List<BuildingDress>();
        private readonly List<NeighborFigure> _neighbors = new List<NeighborFigure>();
        private Vector3 _motorRest;
        private Quaternion[] _swayRest = new Quaternion[0];
        private float _nextSwitch, _nextCough, _lampBase, _waveUntil;
        private bool _cut;

        private void OnEnable()
        {
            StreetState.MenuBackdrop = true;
            _buildings.Clear();
            _buildings.AddRange(FindObjectsByType<BuildingDress>(FindObjectsSortMode.None));
            foreach (BuildingDress d in _buildings) { d.Demo = true; d.DemoPowered = true; }
            _neighbors.Clear();
            _neighbors.AddRange(FindObjectsByType<NeighborFigure>(FindObjectsSortMode.None));
            foreach (NeighborFigure n in _neighbors) { n.Demo = true; n.DemoMood = NeighborMood.Calm; }
            if (_motor != null) { _motorRest = _motor.localPosition; }
            _swayRest = new Quaternion[_sway.Length];
            for (int i = 0; i < _sway.Length; i++) { _swayRest[i] = _sway[i] != null ? _sway[i].localRotation : Quaternion.identity; }
            if (_buzzingLamp != null) { _lampBase = _buzzingLamp.intensity; }
            _cut = false;
            StreetState.PowerCut = false;
            _nextSwitch = Time.unscaledTime + Random.Range(4f, 7f);
            _nextCough = Time.unscaledTime + Random.Range(_coughEvery.x, _coughEvery.y);
        }

        private void OnDisable()
        {
            // the game must not start in the menu's power cut
            StreetState.MenuBackdrop = false;
            StreetState.PowerCut = false;
            VfxManager vfx = VfxManager.Instance;
            if (vfx != null) { vfx.Loop(VfxId.ExhaustLoop, 4242, false, default, Quaternion.identity); }
            AudioManager audio = AudioManager.Instance;
            if (audio != null) { audio.Loop(SoundId.GenLoop, 0f, 1f, Vector3.zero); }
        }

        private void SwitchMains()
        {
            _cut = !_cut;
            StreetState.PowerCut = _cut;
            _nextSwitch = Time.unscaledTime + (_cut ? Random.Range(_cutSeconds.x, _cutSeconds.y) : Random.Range(_mainsSeconds.x, _mainsSeconds.y));
            // in a cut the motor feeds about half the street; the rest stays dark and gets cross
            for (int i = 0; i < _buildings.Count; i++)
            {
                _buildings[i].DemoPowered = !_cut || Random.value < 0.5f;
                _buildings[i].DemoAngry = _cut && !_buildings[i].DemoPowered && Random.value < 0.5f;
            }
            _waveUntil = _cut ? 0f : Time.unscaledTime + 2.5f;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            bool still = GameSettings.ReduceMotion;
            if (now >= _nextSwitch) { SwitchMains(); }

            // the motor idles
            if (_motor != null)
            {
                _motor.localPosition = still ? _motorRest : _motorRest + new Vector3(Mathf.PerlinNoise(now * 23f, 0.1f) - 0.5f, Mathf.PerlinNoise(now * 29f, 0.7f) - 0.5f, 0f) * 0.004f;
            }
            VfxManager vfx = VfxManager.Instance;
            if (vfx != null && _exhaust != null) { vfx.Loop(VfxId.ExhaustLoop, 4242, true, _exhaust.position, Quaternion.LookRotation(Vector3.up), 0.5f); }
            AudioManager audio = AudioManager.Instance;
            if (audio != null && _motor != null) { audio.Loop(SoundId.GenLoop, 0.5f, 0.95f, _motor.position); }
            if (now >= _nextCough && _exhaust != null)
            {
                _nextCough = now + Random.Range(_coughEvery.x, _coughEvery.y);
                if (vfx != null) { vfx.Play(VfxId.CoughPuff, _exhaust.position, Quaternion.LookRotation(Vector3.up)); vfx.Play(VfxId.CoughSpark, _exhaust.position, Quaternion.LookRotation(Vector3.up)); }
                if (audio != null) { audio.Play(SoundId.GenSputter, _exhaust.position); }
            }

            // the neighbors react to their building
            for (int i = 0; i < _neighbors.Count; i++)
            {
                NeighborFigure n = _neighbors[i];
                BuildingDress d = BuildingDress.For(n.Building);
                bool lit = d == null || d.DemoPowered || !_cut;
                n.DemoMood = now < _waveUntil ? NeighborMood.Waving : (!_cut || lit ? NeighborMood.Calm : (d.DemoAngry ? NeighborMood.Angry : NeighborMood.Waiting));
            }

            // cables in the wind and a buzzing lamp
            for (int i = 0; i < _sway.Length; i++)
            {
                if (_sway[i] == null) { continue; }
                float a = still ? 0f : Mathf.Sin(now * 0.8f + i * 1.7f) * 0.35f;
                _sway[i].localRotation = _swayRest[i] * Quaternion.Euler(a, 0f, a * 0.5f);
            }
            if (_buzzingLamp != null)
            {
                float flick = still ? 1f : (Mathf.PerlinNoise(now * 13f, 3.1f) > 0.82f ? 0.35f : 1f);
                _buzzingLamp.intensity = _lampBase * flick;
            }
        }
    }
}
