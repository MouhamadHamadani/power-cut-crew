using System;
using UnityEngine;

namespace PowerCutCrew.Vfx
{
    /// <summary>Every particle effect the game can ask for. New ones go at the end (the library stores the number).</summary>
    public enum VfxId
    {
        None = 0,
        // generator
        ExhaustLoop, StartPuff, CoughPuff, CoughSpark, BeltSmoke, BreakerSparks, BreakerArc,
        // cables
        CableShimmerLoop, CableSmoke, MeltDrip, SnapSparks, PopOutSpark, PlugSpark,
        // fuel
        PourStreamLoop, FillDripLoop,
        // money
        CoinPop, UpgradeBurst,
        // hazards
        FuelSplash, FireLoop, FireIgnite, ExtinguisherSprayLoop,
    }

    /// <summary>The effect prefabs by id, and the particle budget. Loaded from Resources/VfxLibrary; built by <c>Editor/VfxSetup</c>.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Vfx/Vfx Library", fileName = "VfxLibrary")]
    public class VfxLibrary : ScriptableObject
    {
        [Tooltip("The fuel stream's own material (unlit, alpha-blended amber with a darker core and a highlight). Never a particle material (Prompt 12).")]
        public Material FuelStream;

        [Serializable]
        public struct Entry
        {
            public VfxId Id;
            public ParticleSystem Prefab;
        }

        private static VfxLibrary _instance;

        public static VfxLibrary Instance => _instance != null ? _instance : (_instance = Resources.Load<VfxLibrary>("VfxLibrary"));

        public Entry[] Entries = new Entry[0];
        [Tooltip("No effect may hold more particles than this.")]
        public int MaxPerSystem = 60;
        [Tooltip("All effects that play at once may hold this many particles together; the oldest one-shot makes room.")]
        public int MaxLive = 600;

        private ParticleSystem[] _byId;

        public ParticleSystem Get(VfxId id)
        {
            if (_byId == null)
            {
                _byId = new ParticleSystem[Enum.GetValues(typeof(VfxId)).Length];
                foreach (Entry e in Entries)
                {
                    if ((int)e.Id >= 0 && (int)e.Id < _byId.Length) { _byId[(int)e.Id] = e.Prefab; }
                }
            }
            int i = (int)id;
            return i >= 0 && i < _byId.Length ? _byId[i] : null;
        }

        private void OnEnable() => _byId = null;
    }

    /// <summary>The particle budget (plain C#, unit tested): effects reserve their worst case before they play, so the street never holds more than the limit.</summary>
    public class VfxBudget
    {
        public VfxBudget(int maxLive) { MaxLive = maxLive; }

        public int MaxLive { get; }
        public int Reserved { get; private set; }

        public bool Fits(int particles) => Reserved + particles <= MaxLive;

        public bool Reserve(int particles)
        {
            if (!Fits(particles)) { return false; }
            Reserved += particles;
            return true;
        }

        public void Release(int particles) => Reserved = Math.Max(0, Reserved - particles);
    }
}
