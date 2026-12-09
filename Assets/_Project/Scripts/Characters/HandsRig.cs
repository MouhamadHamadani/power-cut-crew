using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Characters
{
    /// <summary>
    /// The owner's first-person arms (a child of the camera target). Nothing is authored: each forearm points from a shoulder point at a target that follows what the player
    /// is doing. Idle they hang low and sway with the walk; they reach out when something can be used; they go to the item in the hand (the local copy stays where it was:
    /// the hands come to it, so a wrench swing or a carried can takes the hands along); the right hand yanks back on a pull of the cord; both press forward while a fix or a pour is held.
    /// </summary>
    public class HandsRig : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Transform _armL;
        [SerializeField] private Transform _armR;

        private NetPlayer _player;
        private Vector3 _targetL, _targetR;
        private Vector3 _lastPosition;
        private float _phase, _pullStart = -10f, _speed;
        private bool _looked;
        private PlayerFlashlight _flash;

        /// <summary>What the hands are doing (tests and the screenshots read it).</summary>
        public string State { get; private set; } = "idle";

        private void Awake()
        {
            _player = GetComponentInParent<NetPlayer>();
            Show(false);
        }

        private void OnEnable() => GeneratorNet.Pulled += OnPulled;
        private void OnDisable() => GeneratorNet.Pulled -= OnPulled;

        private void OnPulled(PullResult result)
        {
            // the player who looks at the cord while it is pulled is the one pulling
            if (_player != null && _player.IsOwner && InteractionFocus.Current is GeneratorSwitch) { _pullStart = Time.time; }
        }

        private void Show(bool visible)
        {
            if (_armL != null && _armL.gameObject.activeSelf != visible) { _armL.gameObject.SetActive(visible); }
            if (_armR != null && _armR.gameObject.activeSelf != visible) { _armR.gameObject.SetActive(visible); }
        }

        private void Look()
        {
            _looked = true;
            CharacterTuning t = CharacterTuning.Instance;
            Color sleeve = NetPlayer.SlotColor(_player.Slot), skin = t.SkinTones[Mathf.Abs(_player.Slot) % t.SkinTones.Length];
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] == null) { continue; }
                    r.GetPropertyBlock(block, m);
                    block.SetColor(BaseColor, shared[m].name.StartsWith("ArtSkin") ? skin : sleeve);
                    r.SetPropertyBlock(block, m);
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Where a hand should be (camera-target space) for what the player is doing. Plain rule: unit tested.</summary>
        public static Vector3 HandTarget(bool right, string state, float pull01, float bob, CharacterTuning t)
        {
            float side = right ? 1f : -1f;
            Vector3 rest = new Vector3(side * t.RestHandLocal.x, t.RestHandLocal.y + bob * (right ? 1f : -1f), t.RestHandLocal.z);
            switch (state)
            {
                case "reach": return right ? rest + new Vector3(-0.05f, 0.1f, t.ReachForward) : rest;
                case "press": return new Vector3(side * 0.12f, -0.22f, 0.62f);
                case "pull":
                    if (!right) { return rest; }
                    // out to the handle, then back past the hip
                    return Vector3.Lerp(new Vector3(0.1f, -0.2f, 0.72f), new Vector3(0.3f, -0.42f, 0.22f), Mathf.SmoothStep(0f, 1f, pull01));
                default: return rest;
            }
        }

        private void LateUpdate()
        {
            bool mine = _player != null && _player.IsSpawned && _player.IsOwner && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            Show(mine);
            if (!mine) { return; }
            if (!_looked) { Look(); }
            CharacterTuning t = CharacterTuning.Instance;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);

            Vector3 moved = _player.transform.position - _lastPosition;
            _lastPosition = _player.transform.position;
            moved.y = 0f;
            _speed = Mathf.Lerp(_speed, Mathf.Min(8f, moved.magnitude / dt), 1f - Mathf.Exp(-10f * dt));
            _phase += moved.magnitude * 4.2f;
            float bob = Mathf.Sin(_phase) * t.HandBobMeters * Mathf.Clamp01(_speed / 4f) + Mathf.Sin(Time.time * 1.6f) * 0.004f;

            NetworkPhysicsItem held = NetworkPhysicsItem.HeldByLocal();
            // a client holds a local copy in the hand; the host holds the item itself
            Transform copy = held == null ? null : (held.HeldCopy != null ? held.HeldCopy.transform : (held.VisualRoot != null ? held.VisualRoot : (held.Body != null ? held.Body.transform : held.transform)));   // the plug's item root is not the plug: the body is
            Interactable focus = InteractionFocus.Current;
            float pull = (Time.time - _pullStart) / Mathf.Max(0.05f, t.PullSeconds);
            Vector3 left, right;
            if (copy != null)
            {
                // the hands go to the thing in the hand: both for a can, the right one for a tool or a plug
                State = "hold";
                Vector3 item = transform.InverseTransformPoint(copy.position);
                bool twoHands = held.CurrentHoldStyle == HoldStyle.TwoHand;   // the same style the avatar reads (HoldStyleTuning)
                right = item + new Vector3(twoHands ? 0.17f : 0.03f, twoHands ? 0.02f : -0.03f, -0.12f);
                left = twoHands ? item + new Vector3(-0.17f, 0.02f, -0.12f) : HandTarget(false, "idle", 0f, bob, t);
                if (focus != null && focus.IsHold) { State = "press"; }
            }
            else if (pull >= 0f && pull < 1f)
            {
                State = "pull";
                left = HandTarget(false, State, pull, bob, t);
                right = HandTarget(true, State, pull, bob, t);
            }
            else
            {
                State = focus == null ? "idle" : (focus.IsHold ? "press" : "reach");
                left = HandTarget(false, State, 0f, bob, t);
                right = HandTarget(true, State, 0f, bob, t);
            }
            // the flashlight is in the left hand: it comes up, to the left of the view
            if (_flash == null) { _flash = _player.GetComponentInChildren<PlayerFlashlight>(); }
            if (_flash != null && _flash.Raise01 > 0.001f && !(copy != null && held.CurrentHoldStyle == HoldStyle.TwoHand))
            {
                left = Vector3.Lerp(left, new Vector3(-0.3f, -0.2f, 0.55f), _flash.Raise01);
            }
            // the hands follow the look pitch only in part (clamped, with a small lag): rest and reach poses turn against the view
            if (copy == null)
            {
                Quaternion rel = Quaternion.Euler(_player.Controller.HandPitchRelative, 0f, 0f);
                left = rel * left;
                right = rel * right;
            }
            else if (!(held.CurrentHoldStyle == HoldStyle.TwoHand))
            {
                left = Quaternion.Euler(_player.Controller.HandPitchRelative, 0f, 0f) * left;
            }
            float k = 1f - Mathf.Exp(-t.HandFollowPerSecond * dt);
            _targetL = Vector3.Lerp(_targetL, left, k);
            _targetR = Vector3.Lerp(_targetR, right, k);
            Aim(_armL, new Vector3(-t.ShoulderLocal.x, t.ShoulderLocal.y, t.ShoulderLocal.z), _targetL);
            Aim(_armR, t.ShoulderLocal, _targetR);
        }

        /// <summary>The forearm's fingertips are 0.46 m from its elbow: the elbow sits that far back from the target, on the line from the shoulder.</summary>
        private static void Aim(Transform arm, Vector3 shoulder, Vector3 target)
        {
            if (arm == null) { return; }
            Vector3 dir = target - shoulder;
            if (dir.sqrMagnitude < 0.0001f) { dir = Vector3.forward; }
            dir.Normalize();
            arm.localPosition = target - dir * 0.42f;
            arm.localRotation = Quaternion.LookRotation(dir, Vector3.up);
        }
    }
}
