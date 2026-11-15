using System;
using UnityEngine;
using UnityEngine.Audio;

namespace PowerCutCrew.Audio
{
    /// <summary>The enum-to-cue table, the mixer and its groups. Loaded from Resources/SoundLibrary.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Audio/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SoundId Id;
            public SoundCue Cue;
        }

        private static SoundLibrary _instance;

        public static SoundLibrary Instance => _instance != null ? _instance : (_instance = Resources.Load<SoundLibrary>("SoundLibrary"));

        public Entry[] Entries = new Entry[0];
        public AudioMixer Mixer;
        [Tooltip("Indexed by AudioBus: Master, Music, SFX, Ambience, Voice.")]
        public AudioMixerGroup[] Groups = new AudioMixerGroup[0];

        private SoundCue[] _byId;

        public SoundCue Get(SoundId id)
        {
            if (_byId == null)
            {
                _byId = new SoundCue[Enum.GetValues(typeof(SoundId)).Length];
                foreach (Entry e in Entries)
                {
                    if ((int)e.Id >= 0 && (int)e.Id < _byId.Length) { _byId[(int)e.Id] = e.Cue; }
                }
            }
            int i = (int)id;
            return i >= 0 && i < _byId.Length ? _byId[i] : null;
        }

        public AudioMixerGroup Group(AudioBus bus) => Groups != null && (int)bus < Groups.Length ? Groups[(int)bus] : null;

        private void OnEnable() => _byId = null;
    }
}
