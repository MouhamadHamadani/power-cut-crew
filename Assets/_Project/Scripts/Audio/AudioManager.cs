using System;
using System.Collections.Generic;
using PowerCutCrew.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace PowerCutCrew.Audio
{
    /// <summary>
    /// Plays the game's sounds on this machine. Nothing here is networked: every machine plays its own sounds from the state it already has (see <see cref="AudioDirector"/>).
    /// One-shots come from a pool of sources behind a <see cref="VoiceLimiter"/>; loops (the generator, the beds, the music) have a source each and fade.
    /// The mixer's Music / SFX / Ambience / Voice volumes follow the player's sliders in <see cref="GameSettings"/>; stingers and voice lines duck the music.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        /// <summary>What was played last (the F9 sound test shows it).</summary>
        public struct PlayedSound
        {
            public SoundId Id;
            public string Clip;
            public string Source;
            public int Voice;
            public Vector3 Position;
            public bool Spatial;
            public float Time;
        }

        private class LoopVoice
        {
            public AudioSource Source;
            public float Target, TargetPitch = 1f, Gain;
        }

        public const string MusicParam = "MusicVol", SfxParam = "SfxVol", AmbienceParam = "AmbienceVol", VoiceParam = "VoiceVol";
        private const float SilentDb = -80f;

        public static AudioManager Instance { get; private set; }

        /// <summary>Every request, whether it was played or not (tests, the sound test).</summary>
        public static event Action<SoundId, Vector3> Requested;

        private AudioSource[] _voices;
        private SoundCue[] _voiceCues;
        private VoiceLimiter _limiter;
        private readonly Dictionary<SoundId, LoopVoice> _loops = new Dictionary<SoundId, LoopVoice>();
        private readonly List<LoopVoice> _loopList = new List<LoopVoice>();
        private readonly Dictionary<SoundId, ClipPicker> _pickers = new Dictionary<SoundId, ClipPicker>();
        private readonly List<PlayedSound> _recent = new List<PlayedSound>();
        private float _duckUntil, _duck;
        private float _musicDb = float.NaN, _sfxDb = float.NaN, _ambienceDb = float.NaN, _voiceDb = float.NaN;
        private bool _settingsDirty = true;

        public SoundLibrary Library => SoundLibrary.Instance;
        public IReadOnlyList<PlayedSound> Recent => _recent;
        public VoiceLimiter Limiter => _limiter;
        public int ActiveVoices => _limiter != null ? _limiter.Active(Time.unscaledTime) : 0;

        /// <summary>One-shot sources that are really playing right now.</summary>
        public int PlayingSources
        {
            get
            {
                int n = 0;
                if (_voices != null) { foreach (AudioSource s in _voices) { if (s != null && s.isPlaying) { n++; } } }
                return n;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null) { return; }
            var go = new GameObject("Audio") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>();
            go.AddComponent<AudioDirector>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            go.AddComponent<SoundTestOverlay>();
#endif
        }

        private void Awake()
        {
            Instance = this;
            AudioTuning t = AudioTuning.Instance;
            _limiter = new VoiceLimiter(t.MaxVoices);
            _voices = new AudioSource[_limiter.MaxVoices];
            _voiceCues = new SoundCue[_voices.Length];
            for (int i = 0; i < _voices.Length; i++) { _voices[i] = NewSource("Voice" + i); }
            GameSettings.Applied += OnSettingsApplied;
        }

        private void OnDestroy()
        {
            GameSettings.Applied -= OnSettingsApplied;
            if (Instance == this) { Instance = null; }
        }

        private void OnSettingsApplied() => _settingsDirty = true;

        private AudioSource NewSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            return s;
        }

        private void Configure(AudioSource s, SoundCue cue)
        {
            AudioTuning t = AudioTuning.Instance;
            SoundLibrary lib = Library;
            s.outputAudioMixerGroup = lib != null ? lib.Group(cue.Bus) : null;
            s.spatialBlend = cue.Spatial ? 1f : 0f;
            s.minDistance = t.MinDistance;
            s.maxDistance = t.MaxDistance;
            s.loop = cue.Loop;
        }

        /// <summary>Without a mixer (a test project, a missing asset) the bus volume is applied on the source itself.</summary>
        private float BusGain(AudioBus bus)
        {
            SoundLibrary lib = Library;
            if (lib != null && lib.Mixer != null) { return 1f; }
            AudioTuning t = AudioTuning.Instance;
            switch (bus)
            {
                case AudioBus.Music: return GameSettings.MusicVolume / (float)GameSettings.MaxVolume * t.MusicTrim;
                case AudioBus.Ambience: return GameSettings.SfxVolume / (float)GameSettings.MaxVolume * t.AmbienceTrim;
                case AudioBus.Voice: return GameSettings.SfxVolume / (float)GameSettings.MaxVolume * t.VoiceTrim;
                case AudioBus.Sfx: return GameSettings.SfxVolume / (float)GameSettings.MaxVolume * t.SfxTrim;
                default: return 1f;
            }
        }

        // ---------- one-shots ----------

        /// <summary>Play a cue at a place (a 2D cue ignores the place). False when it was not played: no clips, or asked for again too soon.</summary>
        public bool Play(SoundId id, Vector3 position, float volumeScale = 1f)
        {
            Requested?.Invoke(id, position);
            SoundLibrary lib = Library;
            SoundCue cue = lib != null ? lib.Get(id) : null;
            if (cue == null || !cue.HasClips) { return false; }
            if (!_pickers.TryGetValue(id, out ClipPicker picker)) { _pickers[id] = picker = new ClipPicker((int)id * 7919 + 17); }
            AudioClip clip = cue.Clips[picker.Next(cue.Clips.Length)];
            if (clip == null) { return false; }
            AudioTuning t = AudioTuning.Instance;
            float now = Time.unscaledTime;
            int voice = _limiter.TryAcquire((int)id, now, clip.length, cue.MinInterval >= 0f ? cue.MinInterval : t.DefaultMinInterval);
            if (voice < 0) { return false; }
            AudioSource s = _voices[voice];
            s.Stop();
            Configure(s, cue);
            s.loop = false;
            s.transform.position = position;
            s.clip = clip;
            s.volume = Mathf.Clamp01(cue.Volume * (1f + UnityEngine.Random.Range(-cue.VolumeJitter, cue.VolumeJitter)) * volumeScale * BusGain(cue.Bus));
            s.pitch = 1f + UnityEngine.Random.Range(-cue.PitchJitter, cue.PitchJitter);
            s.Play();
            _voiceCues[voice] = cue;
            if (cue.DucksMusic) { _duckUntil = Mathf.Max(_duckUntil, now + clip.length); }
            _recent.Add(new PlayedSound { Id = id, Clip = clip.name, Source = cue.Source, Voice = voice, Position = position, Spatial = cue.Spatial, Time = now });
            if (_recent.Count > 12) { _recent.RemoveAt(0); }
            return true;
        }

        /// <summary>Play a cue that has no place (UI, stingers).</summary>
        public bool Play(SoundId id) => Play(id, transform.position);

        // ---------- loops ----------

        /// <summary>Set how loud a looping cue should be (0 fades it out and stops it), its pitch and where it is.</summary>
        public void Loop(SoundId id, float volume01, float pitch = 1f, Vector3 position = default)
        {
            if (!_loops.TryGetValue(id, out LoopVoice loop))
            {
                if (volume01 <= 0f) { return; }
                SoundLibrary lib = Library;
                SoundCue cue = lib != null ? lib.Get(id) : null;
                if (cue == null || !cue.HasClips) { return; }
                loop = new LoopVoice { Source = NewSource("Loop " + id) };
                Configure(loop.Source, cue);
                loop.Source.loop = true;
                loop.Source.clip = cue.Clips[0];
                loop.Source.volume = 0f;
                loop.Gain = cue.Volume;
                _loops[id] = loop;
                _loopList.Add(loop);
                Requested?.Invoke(id, position);
            }
            loop.Target = Mathf.Clamp01(volume01);
            loop.TargetPitch = pitch;
            if (loop.Source.spatialBlend > 0f) { loop.Source.transform.position = position; }
        }

        public bool IsLooping(SoundId id) => _loops.TryGetValue(id, out LoopVoice loop) && loop.Source.isPlaying;

        private void Update()
        {
            AudioTuning t = AudioTuning.Instance;
            float fade = Time.unscaledDeltaTime / Mathf.Max(0.01f, t.LoopFadeSeconds);
            for (int i = 0; i < _loopList.Count; i++)
            {
                LoopVoice loop = _loopList[i];
                AudioSource s = loop.Source;
                float target = loop.Target * loop.Gain * BusGain(BusOf(s));
                s.volume = Mathf.MoveTowards(s.volume, target, fade);
                s.pitch = Mathf.MoveTowards(s.pitch, loop.TargetPitch, Time.unscaledDeltaTime * 2f);
                if (s.volume > 0f && !s.isPlaying) { s.Play(); }
                else if (s.volume <= 0f && loop.Target <= 0f && s.isPlaying) { s.Stop(); }
            }
            UpdateMixer(t);
        }

        private static AudioBus BusOf(AudioSource s)
        {
            AudioMixerGroup g = s.outputAudioMixerGroup;
            SoundLibrary lib = SoundLibrary.Instance;
            if (g == null || lib == null) { return AudioBus.Sfx; }
            for (int i = 0; i < lib.Groups.Length; i++) { if (lib.Groups[i] == g) { return (AudioBus)i; } }
            return AudioBus.Sfx;
        }

        // ---------- the mixer ----------

        /// <summary>A slider step (0..10) and a trim as decibels: 0 is silent, 10 at full trim is 0 dB.</summary>
        public static float StepToDb(int step, float trim)
        {
            float linear = Mathf.Clamp01(step / (float)GameSettings.MaxVolume) * Mathf.Clamp01(trim);
            return linear <= 0.0001f ? SilentDb : Mathf.Max(SilentDb, 20f * Mathf.Log10(linear));
        }

        private void UpdateMixer(AudioTuning t)
        {
            SoundLibrary lib = Library;
            if (lib == null || lib.Mixer == null) { return; }
            float duckTarget = Time.unscaledTime < _duckUntil ? t.DuckDb : 0f;
            float before = _duck;
            _duck = Mathf.MoveTowards(_duck, duckTarget, Mathf.Abs(t.DuckDb) * Time.unscaledDeltaTime / Mathf.Max(0.01f, t.DuckFadeSeconds));
            if (!_settingsDirty && Mathf.Approximately(before, _duck) && !float.IsNaN(_musicDb)) { return; }
            _settingsDirty = false;
            Set(lib.Mixer, MusicParam, ref _musicDb, Mathf.Max(SilentDb, StepToDb(GameSettings.MusicVolume, t.MusicTrim) + _duck));
            Set(lib.Mixer, SfxParam, ref _sfxDb, StepToDb(GameSettings.SfxVolume, t.SfxTrim));
            Set(lib.Mixer, AmbienceParam, ref _ambienceDb, StepToDb(GameSettings.SfxVolume, t.AmbienceTrim));
            Set(lib.Mixer, VoiceParam, ref _voiceDb, StepToDb(GameSettings.SfxVolume, t.VoiceTrim));
        }

        private static void Set(AudioMixer mixer, string name, ref float shown, float db)
        {
            if (shown == db) { return; }
            shown = db;
            mixer.SetFloat(name, db);
        }

        /// <summary>The music volume the mixer was last given, in dB (tests).</summary>
        public float MusicDb => _musicDb;
        public float SfxDb => _sfxDb;
        public bool Ducking => Time.unscaledTime < _duckUntil;
    }
}
