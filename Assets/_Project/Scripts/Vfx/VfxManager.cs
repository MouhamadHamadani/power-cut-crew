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
        }

        public static VfxManager Instance { get; private set; }

        private readonly Dictionary<VfxId, Stack<ParticleSystem>> _free = new Dictionary<VfxId, Stack<ParticleSystem>>();
        private readonly List<Live> _shots = new List<Live>();
        private readonly Dictionary<long, Live> _loops = new Dictionary<long, Live>();
        private VfxBudget _budget;

        public VfxBudget Budget => _budget;
        public int ActiveSystems => _shots.Count + _loops.Count;
        public int Requests { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null) { return; }
            var go = new GameObject("Vfx") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<VfxManager>();
            go.AddComponent<VfxDirector>();
        }

        private void Awake()
        {
            Instance = this;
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
            int reserve = ps.main.maxParticles;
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
        public void Loop(VfxId id, int key, bool on, Vector3 position, Quaternion rotation, float rate01 = 1f)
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
                if (Application.isBatchMode) { return; }
                ParticleSystem ps = Take(id);
                if (ps == null) { return; }
                int reserve = ps.main.maxParticles;
                if (!MakeRoom(reserve)) { ps.gameObject.SetActive(false); Push(id, ps); return; }
                live = new Live { Id = id, System = ps, Reserved = reserve, Key = k, BaseRate = VfxLibrary.Instance.Get(id).emission.rateOverTimeMultiplier };
                _loops[k] = live;
                ps.Clear(true);
                ps.Play(true);
            }
            live.System.transform.SetPositionAndRotation(position, rotation);
            ParticleSystem.EmissionModule emission = live.System.emission;
            emission.rateOverTimeMultiplier = live.BaseRate * Mathf.Clamp01(rate01);
        }

        private void Update()
        {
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
