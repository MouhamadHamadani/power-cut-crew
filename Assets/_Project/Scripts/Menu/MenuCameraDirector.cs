using PowerCutCrew.Core;
using PowerCutCrew.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerCutCrew.Menu
{
    /// <summary>
    /// The camera of the main menu's live street (Prompt 12): one named shot per menu screen and an eased move between them (0.75 s).
    /// Title: a slow dolly along the street with a little mouse parallax. Play: the crew standing in a row. Settings: a slow orbit round the motor.
    /// Credits: a high wide view of the lit street. "Reduce motion" cuts between still shots.
    /// </summary>
    public class MenuCameraDirector : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private Transform _title, _play, _settings, _credits;
        [Tooltip("The motor: the Settings shot orbits round it.")]
        [SerializeField] private Transform _motor;
        [SerializeField] private float _blendSeconds = 0.75f;
        [Tooltip("How far the Title shot drifts (m) and how long one drift takes (s).")]
        [SerializeField] private float _dolly = 0.8f, _dollySeconds = 40f;
        [Tooltip("Mouse parallax on the Title shot (m and degrees at the screen edge).")]
        [SerializeField] private float _parallaxMeters = 0.12f, _parallaxDegrees = 1.2f;
        [Tooltip("The Settings orbit: degrees either way and seconds for one swing.")]
        [SerializeField] private float _orbitDegrees = 14f, _orbitSeconds = 30f;

        private MenuScreen _shot;
        private float _blendStart = -10f;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private Vector2 _mouse;

        public MenuScreen Shot => _shot;
        public bool Blending => Time.unscaledTime - _blendStart < _blendSeconds;
        public Camera Camera => _camera;

        private void OnEnable()
        {
            MenuScreens.Changed += OnScreen;
            _shot = MenuScreens.Current;
            Pose(_shot, Time.unscaledTime, out Vector3 p, out Quaternion r);
            _camera.transform.SetPositionAndRotation(p, r);
        }

        private void OnDisable() => MenuScreens.Changed -= OnScreen;

        private void OnScreen(MenuScreen screen)
        {
            if (screen == _shot) { return; }
            _shot = screen;
            _fromPos = _camera.transform.position;
            _fromRot = _camera.transform.rotation;
            _blendStart = GameSettings.ReduceMotion ? -10f : Time.unscaledTime;
        }

        public Transform Anchor(MenuScreen screen)
        {
            switch (screen)
            {
                case MenuScreen.Play: return _play;
                case MenuScreen.Settings: return _settings;
                case MenuScreen.Credits:
                case MenuScreen.HowToPlay: return _credits;   // the calm high view: the pages fill the screen
                default: return _title;
            }
        }

        /// <summary>Where the camera is for a shot at a moment (the slow moves are part of the shot).</summary>
        private void Pose(MenuScreen screen, float t, out Vector3 pos, out Quaternion rot)
        {
            Transform a = Anchor(screen);
            pos = a != null ? a.position : Vector3.up;
            rot = a != null ? a.rotation : Quaternion.identity;
            if (GameSettings.ReduceMotion || a == null) { return; }
            switch (screen)
            {
                case MenuScreen.Title:
                    pos += a.right * Mathf.Sin(t * Mathf.PI * 2f / _dollySeconds) * _dolly;
                    pos += a.right * _mouse.x * _parallaxMeters + a.up * _mouse.y * _parallaxMeters * 0.5f;
                    rot *= Quaternion.Euler(-_mouse.y * _parallaxDegrees, _mouse.x * _parallaxDegrees, 0f);
                    break;
                case MenuScreen.Settings when _motor != null:
                    float angle = Mathf.Sin(t * Mathf.PI * 2f / _orbitSeconds) * _orbitDegrees;
                    Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);
                    pos = _motor.position + turn * (pos - _motor.position);
                    rot = turn * rot;
                    break;
                case MenuScreen.Play:
                    pos += a.up * Mathf.Sin(t * 0.4f) * 0.03f;
                    break;
            }
        }

        private void LateUpdate()
        {
            Mouse m = Mouse.current;
            if (m != null && Screen.width > 0)
            {
                Vector2 p = m.position.ReadValue();
                Vector2 want = new Vector2(p.x / Screen.width * 2f - 1f, p.y / Screen.height * 2f - 1f);
                _mouse = Vector2.Lerp(_mouse, new Vector2(Mathf.Clamp(want.x, -1f, 1f), Mathf.Clamp(want.y, -1f, 1f)), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f));
            }
            Pose(_shot, Time.unscaledTime, out Vector3 pos, out Quaternion rot);
            float k = (Time.unscaledTime - _blendStart) / Mathf.Max(0.01f, _blendSeconds);
            if (k < 1f)
            {
                float e = k * k * (3f - 2f * k);   // ease in and out
                pos = Vector3.Lerp(_fromPos, pos, e);
                rot = Quaternion.Slerp(_fromRot, rot, e);
            }
            _camera.transform.SetPositionAndRotation(pos, rot);
        }
    }
}
