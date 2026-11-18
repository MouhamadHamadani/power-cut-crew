using System.Collections.Generic;
using UnityEngine;

namespace PowerCutCrew.Vfx
{
    /// <summary>
    /// Plays the pooled particle effects on this machine. Like the sound, nothing here is networked: <see cref="VfxDirector"/> asks for effects from state every machine already has.
    /// Every effect reserves its worst case with the <see cref="VfxBudget"/> before it plays; when the street is full the oldest one-shot stops to make room.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        private class Live
        {
            public VfxId Id;
            public ParticleSystem System;
            public int Reserved;
            public long Key;
            public float BaseRate;
            public float Touched;
            public int TouchedFrame;
            public Vector3 Position;
        }

        /// <summary>A loop whose owner has not asked for it for this long is an orphan (its can, cable or extinguisher is gone) and stops.</summary>
        public const float OrphanSeconds = 0.25f;

        private readonly List<long> _stale = new List<long>();
        private float _nextReport;
        private static readonly bool Report = PowerCutCrew.Net.LaunchArgs.Has("-vfxlog");

        public static VfxManager Instance { get; private set; }

        private readonly Dictionary<VfxId, Stack<ParticleSystem>> _free = new Dictionary<VfxId, Stack<ParticleSystem>>();
        private readonly List<Live> _shots = new List<Live>();
        private readonly Dictionary<long, Live> _loops = new Dictionary<long, Live>();
        private VfxBudget _budget;

        public VfxBudget Budget => _budget;
        public int ActiveSystems => _shots.Count + _loops.Count;
        public int Requests { get; private set; }

        /// <summary>Is a loop of this effect running for this owner key (tests, the -vfxlog report)?</summary>
        public bool HasLoop(VfxId id, int key) => _loops.ContainsKey(((long)id << 32) | (uint)key);

        public int LoopCount => _loops.Count;

        /// <summary>One line per live loop for the census: effect, owner key, position, age.</summary>
        public void DescribeLoops(List<string> into)
        {
            foreach (Live live in _loops.Values)
            {
                into.Add($"loop {live.Id} owner #{(int)(live.Key & 0xFFFFFFFF)} at ({live.Position.x:F1}, {live.Position.y:F1}, {live.Position.z:F1}), last asked {Time.unscaledTime - live.Touched:F2} s ago");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null) { return; }
            var go = new GameObject("Vfx") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<VfxManager>();
            go.AddComponent<VfxDirector>();
            if (Debug.isDebugBuild) { go.AddComponent<VfxCensus>(); }
        }

        private void Awake()
        {
            Instance = this;
            // a new street: whatever was playing belonged to the old one
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (from, to) => StopAllLoops("the scene changed");
            VfxLibrary lib = VfxLibrary.Instance;
            _budget = new VfxBudget(lib != null ? lib.MaxLive : 600);
        }

        private void OnDestroy()
        {
            if (Instance == this) { Instance = null; }
        }

        private ParticleSystem Take(VfxId id)
        {
            if (_free.TryGetValue(id, out Stack<ParticleSystem> stack))
            {
                while (stack.Count > 0)
                {
                    ParticleSystem pooled = stack.Pop();
                    if (pooled != null) { pooled.gameObject.SetActive(true); return pooled; }
                }
            }
            VfxLibrary lib = VfxLibrary.Instance;
            ParticleSystem prefab = lib != null ? lib.Get(id) : null;
            if (prefab == null) { return null; }
            ParticleSystem made = Instantiate(prefab, transform);
            made.name = id.ToString();
            return made;
        }

        private void Return(Live live)
        {
            _budget.Release(live.Reserved);
            if (live.System == null) { return; }
            live.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            live.System.gameObject.SetActive(false);
            if (!_free.TryGetValue(live.Id, out Stack<ParticleSystem> stack)) { _free[live.Id] = stack = new Stack<ParticleSystem>(); }
            stack.Push(live.System);
        }

        private bool MakeRoom(int particles)
        {
            while (!_budget.Fits(particles) && _shots.Count > 0)
            {
                Return(_shots[0]);   // the oldest one-shot
                _shots.RemoveAt(0);
            }
            return _budget.Reserve(particles);
        }

        /// <summary>Play a one-shot effect at a place; its z axis is the direction it blows.</summary>
        public bool Play(VfxId id, Vector3 position, Quaternion rotation)
        {
            Requests++;
            if (Application.isBatchMode) { return false; }   // nobody is looking
            ParticleSystem ps = Take(id);
            if (ps == null) { return false; }
            int reserve = Particles(ps);
            if (!MakeRoom(reserve)) { ps.gameObject.SetActive(false); Push(id, ps); return false; }
            ps.transform.SetPositionAndRotation(position, rotation);
            ps.Clear(true);
            ps.Play(true);
            _shots.Add(new Live { Id = id, System = ps, Reserved = reserve });
            return true;
        }

        public bool Play(VfxId id, Vector3 position) => Play(id, position, Quaternion.LookRotation(Vector3.up));

        private void Push(VfxId id, ParticleSystem ps)
        {
            if (!_free.TryGetValue(id, out Stack<ParticleSystem> stack)) { _free[id] = stack = new Stack<ParticleSystem>(); }
            stack.Push(ps);
        }

        /// <summary>Keep a looping effect going (or stop it): one per id and key (the key tells two cables or two cans apart). Rate scales its emission.</summary>
        /// <summary>The worst case of an effect: its own particles and those of its layers.</summary>
        public static int Particles(ParticleSystem ps)
        {
            int n = 0;
            foreach (ParticleSystem layer in ps.GetComponentsInChildren<ParticleSystem>(true)) { n += layer.main.maxParticles; }
            return n;
        }

        /// <summary>Start, move or stop a looping effect owned by <paramref name="key"/>. <paramref name="patch"/> sizes the emitting area of an effect built for it (a fire to its puddle).</summary>
        public void Loop(VfxId id, int key, bool on, Vector3 position, Quaternion rotation, float rate01 = 1f, float patch = 1f)
        {
            long k = ((long)id << 32) | (uint)key;
            _loops.TryGetValue(k, out Live live);
            if (!on)
            {
                if (live == null) { return; }
                _loops.Remove(k);
                Return(live);
                return;
            }
            if (live == null)
            {
                Requests++;
                // in batch mode nobody is looking: the loop is only kept in the books (tests, -vfxlog)
                ParticleSystem ps = Application.isBatchMode ? null : Take(id);
                if (ps == null && !Application.isBatchMode) { return; }
                int reserve = ps != null ? Particles(ps) : 0;
                if (!MakeRoom(reserve)) { ps.gameObject.SetActive(false); Push(id, ps); return; }
                live = new Live { Id = id, System = ps, Reserved = reserve, Key = k, BaseRate = ps != null ? VfxLibrary.Instance.Get(id).emission.rateOverTimeMultiplier : 0f };
                _loops[k] = live;
                if (ps != null) { ps.Clear(true); ps.Play(true); }
            }
            live.Touched = Time.unscaledTime;
            live.TouchedFrame = Time.frameCount;
            live.Position = position;
            if (live.System == null) { return; }
            live.System.transform.SetPositionAndRotation(position, rotation);
            live.System.transform.localScale = new Vector3(patch, patch, 1f);
            ParticleSystem.EmissionModule emission = live.System.emission;
            emission.rateOverTimeMultiplier = live.BaseRate * Mathf.Clamp01(rate01);
        }

        /// <summary>Stops every loop (a new scene: their owners are gone).</summary>
        public void StopAllLoops(string why)
        {
            if (_loops.Count == 0) { return; }
            Debug.Log($"[Vfx] {_loops.Count} loop(s) stopped: {why}");
            foreach (Live live in _loops.Values) { Return(live); }
            _loops.Clear();
        }

        /// <summary>Loops nobody asked for lately: their owner was despawned or destroyed without saying stop (Prompt 11, bug 1: a pour stream left standing in the street).</summary>
        private void StopOrphans()
        {
            _stale.Clear();
            foreach (KeyValuePair<long, Live> kv in _loops)
            {
                // both a while and a few frames: one long frame (a load hitch) does not make an orphan
                if (Time.unscaledTime - kv.Value.Touched > OrphanSeconds && Time.frameCount - kv.Value.TouchedFrame > 3) { _stale.Add(kv.Key); }
            }
            foreach (long k in _stale)
            {
                Live live = _loops[k];
                Debug.Log($"[Vfx] stopped an orphaned {live.Id} (owner {(int)(k & 0xFFFFFFFF)} gone) at ({live.Position.x:F1}, {live.Position.y:F1}, {live.Position.z:F1})");
                _loops.Remove(k);
                Return(live);
            }
            if (Report && Time.unscaledTime >= _nextReport)
            {
                _nextReport = Time.unscaledTime + 1f;
                var sb = new System.Text.StringBuilder($"[Vfx] live: {_loops.Count} loop(s), {_shots.Count} shot(s)");
                foreach (Live live in _loops.Values) { sb.Append($"; {live.Id}#{(int)(live.Key & 0xFFFFFFFF)} at ({live.Position.x:F1}, {live.Position.y:F1}, {live.Position.z:F1})"); }
                Debug.Log(sb.ToString());
            }
        }

        private void Update()
        {
            StopOrphans();
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                Live live = _shots[i];
                if (live.System != null && live.System.IsAlive(true)) { continue; }
                Return(live);
                _shots.RemoveAt(i);
            }
        }
    }
}
