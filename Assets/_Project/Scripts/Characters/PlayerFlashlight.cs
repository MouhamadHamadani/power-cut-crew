using System.Collections.Generic;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerCutCrew.Characters
{
    /// <summary>
    /// A player's flashlight (Prompt 13 B), added to every player body by <see cref="CrewAvatar"/>. On the owner's machine it reads the key, runs the battery
    /// (<see cref="FlashlightModel"/>), shines a spot light from the left hand at the point under the crosshair and publishes the on / off state in the player's replicated state.
    /// On every other machine it reads that state and shows the raised arm and a beam: a real light (no shadows) for the nearest few players, a cheap cone for the rest.
    /// The left arm comes up while it is on (<see cref="Raise01"/>).
    /// </summary>
    public class PlayerFlashlight : MonoBehaviour
    {
        public const string KeyboardBinding = "<Keyboard>/f";
        public const string GamepadBinding = "<Gamepad>/buttonNorth";

        private static readonly List<PlayerFlashlight> All = new List<PlayerFlashlight>();
        private static Material _coneMaterial;
        private static Mesh _coneMesh;

        private NetPlayer _player;
        private FlashlightModel _model;
        private InputAction _toggle;
        private Light _light;
        private GameObject _cone;
        private bool _lightCounted;
        private float _raise, _flicker, _nextFlicker;
        private bool _wasBusy;

        /// <summary>0..1: how far the left arm is up with the light (the avatar and the first-person hands read it).</summary>
        public float Raise01 => _raise;

        /// <summary>This player's flashlight is shining (owner: the battery; others: the replicated state).</summary>
        public bool Shining { get; private set; }

        /// <summary>The light on this machine is a real light (not the cone).</summary>
        public bool HasRealLight => _light != null && _light.enabled;

        public FlashlightModel Model => _model;

        public static IReadOnlyList<PlayerFlashlight> Instances => All;

        private void Awake() => _player = GetComponentInParent<NetPlayer>();

        private void OnEnable() { if (!All.Contains(this)) { All.Add(this); } }

        private void OnDisable()
        {
            All.Remove(this);
            Count(false);
            if (_toggle != null) { _toggle.Disable(); _toggle.Dispose(); _toggle = null; }
            if (_player != null && _player.IsOwner) { FlashlightState.Reset(); }
        }

        private void Count(bool on)
        {
            if (on == _lightCounted) { return; }
            _lightCounted = on;
            FlashlightState.LightsOn = Mathf.Max(0, FlashlightState.LightsOn + (on ? 1 : -1));
        }

        private bool Graphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        private void Update()
        {
            if (_player == null || !_player.IsSpawned) { return; }
            float dt = Time.deltaTime;
            if (_player.IsOwner) { LocalTick(dt); } else { Shining = _player.FlashlightOn; }
            _raise = Mathf.MoveTowards(_raise, Shining ? 1f : 0f, dt * 5f);
        }

        private void LateUpdate()
        {
            if (_player == null || !_player.IsSpawned || !Graphics) { return; }
            if (_player.IsOwner) { PlaceLocal(); } else { PlaceRemote(); }
        }

        // ---------- the owner ----------

        private bool HumanControlled => !LaunchArgs.Bot || LaunchArgs.Has("-botlights");

        private void LocalTick(float dt)
        {
            if (!HumanControlled) { return; }
            if (_model == null)
            {
                _model = new FlashlightModel(FlashlightTuning.Instance.ToSettings());
                FlashlightState.Active = !LaunchArgs.Bot;
                if (!LaunchArgs.Bot)
                {
                    _toggle = new InputAction("Flashlight", InputActionType.Button);
                    _toggle.AddBinding(KeyboardBinding);
                    _toggle.AddBinding(GamepadBinding);
                    _toggle.Enable();
                }
            }
            bool pressed = _toggle != null && _toggle.WasPressedThisFrame() && !HumanInput.UiCapture && !HumanInput.PauseOpen;
            if (LaunchArgs.Bot && Time.timeSinceLevelLoad > 5f && !_model.Wanted) { pressed = true; }   // -botlights: the bots keep theirs on (perf runs)
            NetworkPhysicsItem held = NetworkPhysicsItem.HeldByLocal();
            bool busy = held != null && held.CurrentHoldStyle == HoldStyle.TwoHand;
            if (pressed)
            {
                bool wasWanted = _model.Wanted;
                if (_model.Toggle()) { FlashlightState.RaiseClicked(_model.Wanted); }
                else if (!wasWanted)
                {
                    FlashlightState.RaiseRefused(busy ? FlashlightState.Refusal.HandsBusy : _model.Locked ? FlashlightState.Refusal.Locked : FlashlightState.Refusal.TooLow);
                }
            }
            FlashlightEvent e = _model.Tick(dt, busy);
            if ((e & FlashlightEvent.Died) != 0) { FlashlightState.RaiseDied(); }
            if ((e & FlashlightEvent.Blocked) != 0 && _model.Wanted) { FlashlightState.RaiseHandsBusy(true); }
            if ((e & FlashlightEvent.Unblocked) != 0 && _model.Wanted) { FlashlightState.RaiseHandsBusy(false); }
            Shining = _model.On;
            if (_player.FlashlightOn != Shining) { _player.SetFlashlight(Shining); }
            FlashlightState.Charge01 = _model.Charge;
            FlashlightState.On = _model.On;
            FlashlightState.Wanted = _model.Wanted;
            FlashlightState.Blocked = _model.Blocked;
            FlashlightState.Locked = _model.Locked;
            FlashlightState.Flickering = _model.Flickering;
        }

        /// <summary>The beam of this machine's own player: a spot light by the left hand, aimed at the point under the crosshair.</summary>
        private void PlaceLocal()
        {
            if (_model == null) { return; }
            EnsureLight(true);
            Transform eye = _player.Controller.CameraTarget;
            FlashlightTuning t = FlashlightTuning.Instance;
            float flicker = FlickerFactor(_model.Flickering, _model.Charge, t.FlickerBelow);
            bool on = Shining && flicker > 0.001f && Graphics;
            _light.enabled = on;
            Count(on);
            if (!on) { return; }
            _light.intensity = t.Intensity * flicker;
            Vector3 origin = eye.TransformPoint(new Vector3(-0.22f, -0.26f, 0.28f));
            Vector3 aim = AimPoint(eye.position, eye.forward, t.AimMaxDistance);
            _light.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(aim - origin, Vector3.up));
        }

        /// <summary>Where the beam points: the first thing the eye ray hits, except what somebody holds (the item in the hands sits in front of the camera).</summary>
        public static Vector3 AimPoint(Vector3 from, Vector3 forward, float maxDistance)
        {
            return Physics.Raycast(from, forward, out RaycastHit hit, maxDistance, ~(1 << NetworkPhysicsItem.HeldLayer), QueryTriggerInteraction.Ignore)
                ? hit.point : from + forward * maxDistance;
        }

        /// <summary>1 while steady; a stutter while the battery is low (and a last flicker as it dies).</summary>
        public float FlickerFactor(bool flickering, float charge, float below)
        {
            if (!flickering) { return 1f; }
            if (Time.time >= _nextFlicker)
            {
                _nextFlicker = Time.time + Random.Range(0.05f, 0.25f);
                float depth = 1f - Mathf.Clamp01(charge / Mathf.Max(0.01f, below));   // 0 at the flicker line, 1 when empty
                _flicker = Random.value < 0.25f + 0.5f * depth ? Random.Range(0f, 0.25f) : 1f;
            }
            return _flicker;
        }

        // ---------- the other players ----------

        private void PlaceRemote()
        {
            bool on = Shining;
            if (!on) { Count(false); if (_light != null) { _light.enabled = false; } if (_cone != null) { _cone.SetActive(false); } return; }
            FlashlightTuning t = FlashlightTuning.Instance;
            Transform body = _player.transform;
            Vector3 origin = body.position + Vector3.up * 1.2f + body.right * -0.25f + body.forward * 0.3f;
            Quaternion dir = body.rotation * Quaternion.Euler(Mathf.Clamp(_player.LookPitch, -60f, 60f), 0f, 0f);
            bool real = RankAmongRemotes() < t.MaxRemoteLights;
            if (real)
            {
                EnsureLight(false);
                _light.enabled = true;
                _light.intensity = t.Intensity * 0.8f;
                _light.transform.SetPositionAndRotation(origin, dir);
                if (_cone != null) { _cone.SetActive(false); }
                Count(true);
            }
            else
            {
                if (_light != null) { _light.enabled = false; }
                Count(false);
                EnsureCone();
                _cone.SetActive(true);
                _cone.transform.SetPositionAndRotation(origin, dir);
                _cone.transform.localScale = new Vector3(1f, 1f, t.AimMaxDistance * 0.6f);
            }
        }

        /// <summary>0 = the nearest shining remote flashlight to this machine's camera.</summary>
        private int RankAmongRemotes()
        {
            Camera cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            float mine = (_player.transform.position - eye).sqrMagnitude;
            int rank = 0;
            foreach (PlayerFlashlight other in All)
            {
                if (other == this || other == null || other._player == null || other._player.IsOwner || !other.Shining) { continue; }
                float d = (other._player.transform.position - eye).sqrMagnitude;
                if (d < mine || (Mathf.Approximately(d, mine) && other.GetInstanceID() < GetInstanceID())) { rank++; }
            }
            return rank;
        }

        // ---------- objects ----------

        private void EnsureLight(bool local)
        {
            if (_light != null) { return; }
            var go = new GameObject(local ? "FlashlightLocal" : "FlashlightRemote");
            go.transform.SetParent(null);
            _light = go.AddComponent<Light>();
            _light.type = LightType.Spot;
            _light.color = new Color(1f, 0.93f, 0.75f);
            FlashlightTuning t = FlashlightTuning.Instance;
            _light.range = t.Range;
            _light.spotAngle = t.SpotAngle;
            _light.innerSpotAngle = t.SpotAngle * 0.5f;
            _light.shadows = LightShadows.None;   // no shadows: the light budget is for many players
            _light.enabled = false;
        }

        private void EnsureCone()
        {
            if (_cone != null) { return; }
            if (_coneMesh == null) { _coneMesh = MakeConeMesh(); }
            if (_coneMaterial == null)
            {
                _coneMaterial = new Material(Shader.Find("Sprites/Default")) { name = "FlashlightCone", color = new Color(1f, 0.95f, 0.7f, 0.1f) };
            }
            _cone = new GameObject("FlashlightCone");
            _cone.AddComponent<MeshFilter>().sharedMesh = _coneMesh;
            _cone.AddComponent<MeshRenderer>().sharedMaterial = _coneMaterial;
            _cone.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A unit cone: tip at the origin, opening along +z to a radius of 0.5 at z = 1 (scaled by the caller).</summary>
        private static Mesh MakeConeMesh()
        {
            const int sides = 12;
            var verts = new Vector3[sides + 1];
            var tris = new int[sides * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, 1f);
                tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = (i + 1) % sides + 1;
            }
            var mesh = new Mesh { name = "FlashlightCone", vertices = verts, triangles = tris };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            Count(false);
            if (_light != null) { Destroy(_light.gameObject); }
            if (_cone != null) { Destroy(_cone); }
        }
    }
}
