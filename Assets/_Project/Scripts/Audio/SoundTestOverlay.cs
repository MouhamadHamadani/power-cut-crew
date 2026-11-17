#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerCutCrew.Audio
{
    /// <summary>
    /// F9 in development builds: the sound test. Lists every cue; a click plays it (a loop toggles), and the last sounds played are listed with their cue, clip, voice and source,
    /// so every cue can be auditioned by ear. Nobody has listened to the placeholders on purpose.
    /// </summary>
    public class SoundTestOverlay : MonoBehaviour
    {
        private static readonly SoundId[] Ids = (SoundId[])Enum.GetValues(typeof(SoundId));

        private bool _open;
        private Vector2 _scroll;
        private SoundId _loopOn = SoundId.None;
        private GUIStyle _small;

        public bool Open => _open;

        public void Toggle()
        {
            _open = !_open;
            PowerCutCrew.Net.HumanInput.UiCapture = _open;   // the list needs the mouse
            if (!_open) { StopLoop(); }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame) { Toggle(); }
        }

        private void StopLoop()
        {
            if (_loopOn != SoundId.None && AudioManager.Instance != null) { AudioManager.Instance.Loop(_loopOn, 0f); }
            _loopOn = SoundId.None;
        }

        private void OnGUI()
        {
            if (!_open || AudioManager.Instance == null) { return; }
            AudioManager audio = AudioManager.Instance;
            SoundLibrary lib = audio.Library;
            _small ??= new GUIStyle(GUI.skin.label) { fontSize = 12 };
            float scale = Mathf.Max(1f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(10f, 10f, 640f, Screen.height / scale - 20f), GUI.skin.box);
            GUILayout.Label($"SOUND TEST (F9)   voices {audio.ActiveVoices} / {audio.Limiter.MaxVoices}   stolen {audio.Limiter.Stolen}   throttled {audio.Limiter.Throttled}" + (lib == null ? "   NO SOUND LIBRARY" : ""));
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(Screen.height / scale * 0.62f));
            foreach (SoundId id in Ids)
            {
                if (id == SoundId.None) { continue; }
                SoundCue cue = lib != null ? lib.Get(id) : null;
                int clips = cue != null && cue.Clips != null ? cue.Clips.Length : 0;
                GUILayout.BeginHorizontal();
                bool loop = cue != null && cue.Loop;
                if (GUILayout.Button(loop ? (_loopOn == id ? "stop" : "loop") : "play", GUILayout.Width(50f)))
                {
                    if (loop)
                    {
                        bool start = _loopOn != id;
                        StopLoop();
                        if (start) { _loopOn = id; audio.Loop(id, 1f); }
                    }
                    else { audio.Play(id, Camera.main != null ? Camera.main.transform.position : Vector3.zero); }
                }
                GUILayout.Label($"{id}   [{(cue != null ? cue.Bus.ToString() : "-")}{(cue != null && cue.Spatial ? ", 3D" : "")}{(cue != null && cue.Placeholder ? ", placeholder" : "")}]   {clips} clip(s)   {(cue != null ? cue.Source : "NO CUE")}", _small);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label("Last played (cue | clip | voice | source):");
            for (int i = audio.Recent.Count - 1; i >= 0; i--)
            {
                AudioManager.PlayedSound p = audio.Recent[i];
                GUILayout.Label($"{p.Id} | {p.Clip} | voice {p.Voice}{(p.Spatial ? " at " + p.Position.ToString("F0") : " (2D)")} | {p.Source}", _small);
            }
            GUILayout.EndArea();
        }
    }
}
#endif
