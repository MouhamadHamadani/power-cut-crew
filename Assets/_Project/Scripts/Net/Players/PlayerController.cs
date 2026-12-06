using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Net
{
    /// <summary>
    /// First-person controller. Runs on the owner only (owner-authoritative movement); other machines receive the
    /// transform from NetworkTransform. Also does the interaction raycast and reports requests to the NetPlayer.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private Transform _cameraTarget;
        [SerializeField] private Transform _hand;

        private CharacterController _cc;
        private IPlayerInput _input;
        private NetPlayer _net;
        private float _pitch;
        private float _vy;
        private float _eyeHeight;
        private LayerMask _interactMask = Physics.DefaultRaycastLayers;
        private Interactable _holdTarget;
        private float _holdTimer;

        public Transform CameraTarget => _cameraTarget;

        /// <summary>Where the held item is shown on the owner's machine (child of the camera target).</summary>
        public Transform Hand => _hand;

        public float Pitch => _pitch;

        /// <summary>Doc screenshots: hold this look pitch (the owner's input no longer changes it).</summary>
        public float? DevPitch { get; set; }

        /// <summary>How far (degrees) the hands are turned against the camera: they follow the look pitch only in part and with a small lag (Prompt 13 A3). Negative lifts them when looking down.</summary>
        public float HandPitchRelative { get; private set; }

        private Vector3 _handSocket = new Vector3(0f, -0.3f, 1f), _handSocketNow = new Vector3(0f, -0.3f, 1f);
        private float _handWorld;

        public bool IsOwner { get; private set; }

        /// <summary>Dev only (F1 overlay, tests): the collider that last stopped this controller while it was pushing against it, or "" (Prompt 14b).</summary>
        public static string LastBlocker { get; private set; } = "";
        public static int BlockedHits { get; private set; }
        private float _nextBlockLog;
        private Collider _lastBlockCollider;

        /// <summary>Dev only: every collider that blocked a horizontal move this session, by path (tests read it, then clear it).</summary>
        public static readonly System.Collections.Generic.HashSet<string> BlockerPaths = new System.Collections.Generic.HashSet<string>();

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!(Debug.isDebugBuild || Application.isEditor) || !IsOwner) { return; }
            // only what stands in the way of a horizontal move: not the floor under the feet
            if (hit.normal.y > 0.5f || hit.collider == null) { return; }
            Vector3 flat = hit.moveDirection; flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f || Vector3.Dot(flat.normalized, new Vector3(hit.normal.x, 0f, hit.normal.z).normalized) > -0.2f) { return; }
            string path = PathOf(hit.collider.transform);
            string text = $"[Move] blocked by {path}, layer {LayerMask.LayerToName(hit.collider.gameObject.layer)}, normal {hit.normal}";
            LastBlocker = text;
            BlockedHits++;
            BlockerPaths.Add(path);
            if (Time.unscaledTime >= _nextBlockLog || hit.collider != _lastBlockCollider)
            {
                _nextBlockLog = Time.unscaledTime + 1f;
                _lastBlockCollider = hit.collider;
                Debug.Log(text);
            }
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) { path = p.name + "/" + path; }
            return path;
        }

        /// <summary>This machine's own player is slowed by this factor (1 = not at all): stumbling through a fire. Set every frame by whoever slows the player.</summary>
        public static float ExternalSpeedFactor { get; set; } = 1f;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.excludeLayers |= 1 << NetworkPhysicsItem.HeldLayer;   // nothing a player carries blocks any player (Prompt 14b)
            _net = GetComponent<NetPlayer>();
            _eyeHeight = PlayerTuning.Instance.EyeHeightStanding;
            if (_hand != null) { _handSocket = _handSocketNow = _hand.localPosition; }
        }

        public void SetOwner(bool owner, IPlayerInput input)
        {
            IsOwner = owner;
            _input = input;
            _cc.enabled = owner;
            enabled = owner;
        }

        /// <summary>Teleport an owner (spawn). The CharacterController must be off while the position is set.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            bool was = _cc.enabled;
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _cc.enabled = was;
        }

        private void Update()
        {
            if (_input == null) { return; }
            PlayerTuning t = PlayerTuning.Instance;
            PlayerFrame f = _input.Read(this, Time.deltaTime);

            transform.Rotate(0f, f.YawDelta, 0f);
            _pitch = Mathf.Clamp(_pitch + f.PitchDelta, -t.MaxPitch, t.MaxPitch);
            if (DevPitch.HasValue) { _pitch = Mathf.Clamp(DevPitch.Value, -t.MaxPitch, t.MaxPitch); }
            else if (LaunchArgs.Has("-pitchcycle")) { _pitch = Mathf.Sin(Time.time * 0.6f) * t.MaxPitch; }   // doc screenshots: the pitch sweeps up and down

            bool grounded = _cc.isGrounded;
            float targetHeight = f.Crouch ? t.CrouchHeight : t.StandHeight;
            _cc.height = Mathf.MoveTowards(_cc.height, targetHeight, 6f * Time.deltaTime);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
            _eyeHeight = Mathf.MoveTowards(_eyeHeight, f.Crouch ? t.EyeHeightCrouching : t.EyeHeightStanding, 4f * Time.deltaTime);
            _cameraTarget.localPosition = new Vector3(0f, _eyeHeight, 0f);
            _cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            float speed = (f.Crouch ? t.CrouchSpeed : (f.Sprint ? t.SprintSpeed : t.WalkSpeed)) * Mathf.Clamp(ExternalSpeedFactor, 0.1f, 1f);
            Vector3 move = transform.right * f.Move.x + transform.forward * f.Move.y;
            if (move.sqrMagnitude > 1f) { move.Normalize(); }
            if (grounded && _vy < 0f) { _vy = -2f; }
            if (f.Jump && grounded && !f.Crouch) { _vy = t.JumpSpeed; }
            _vy += t.Gravity * Time.deltaTime;
            _cc.Move((move * speed + Vector3.up * _vy) * Time.deltaTime);

            UpdateHand(Time.deltaTime);
            UpdateInteraction(t, f);
        }

        /// <summary>The hand (where the held copy sits) follows the view in part, with a small lag, and goes to the socket of the item's hold style.</summary>
        private void UpdateHand(float dt)
        {
            if (_hand == null) { return; }
            HoldStyleTuning h = HoldStyleTuning.Instance;
            float k = 1f - Mathf.Exp(-h.HandPitchCatchUp * dt);
            _handWorld = Mathf.Lerp(_handWorld, HandPitch.World(_pitch, h), k);
            HandPitchRelative = _handWorld - _pitch;
            NetworkPhysicsItem held = NetworkPhysicsItem.HeldByLocal();
            Vector3 socket = held != null && held.CurrentHoldStyle == HoldStyle.OneHandRight ? h.RightHandSocket : _handSocket;
            _handSocketNow = Vector3.Lerp(_handSocketNow, socket, k);
            Quaternion rel = Quaternion.Euler(HandPitchRelative, 0f, 0f);
            _hand.SetLocalPositionAndRotation(rel * _handSocketNow, rel);
        }

        private void UpdateInteraction(PlayerTuning t, PlayerFrame f)
        {
            Interactable focus = null;
            var ray = new Ray(_cameraTarget.position, _cameraTarget.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, t.InteractRange, _interactMask, QueryTriggerInteraction.Ignore))
            {
                focus = hit.collider.GetComponentInParent<Interactable>();
                if (focus != null && (hit.distance > focus.MaxRange || focus.CurrentPromptKey == null)) { focus = null; }
            }
            InteractionFocus.Set(focus);

            if (_net == null) { return; }
            UpdateHold(focus, f);
            if (f.Interact && focus != null && !focus.IsHold) { _net.RequestInteract(focus); }
            if (f.Drop) { _net.RequestDrop(); }
            // an item that works while the use button is held (the extinguisher) gets the button every frame and is never thrown
            NetworkPhysicsItem heldNow = NetworkPhysicsItem.HeldByLocal();
            IHoldUseItem holdUse = heldNow != null ? heldNow.GetComponent<IHoldUseItem>() : null;
            if (holdUse != null) { holdUse.OwnerUse(f.UseHeld || f.Throw, _cameraTarget); }
            else if (f.Throw)
            {
                // a usable item (the wrench) is used with the throw button; everything else is thrown
                NetworkPhysicsItem held = heldNow;
                IUsableItem usable = held != null ? held.GetComponent<IUsableItem>() : null;
                if (usable == null) { _net.RequestThrow(_cameraTarget.forward + Vector3.up * 0.15f); }
                else if (usable.BeginUse(_cameraTarget, out Component target, out Vector3 point)) { _net.RequestUse(held, target, point); }
            }
        }

        /// <summary>"Hold E" interactions: begin when E goes down on a hold target, keep alive while it stays down, end when released or the target changes.</summary>
        private void UpdateHold(Interactable focus, PlayerFrame f)
        {
            bool holding = focus != null && focus.IsHold && f.InteractHeld;
            if (!holding || focus != _holdTarget) { EndHold(); }
            if (!holding) { return; }
            if (_holdTarget == null)
            {
                _holdTarget = focus;
                _holdTimer = 0f;
                _net.RequestHold(focus, NetPlayer.HoldBegin);
                return;
            }
            _holdTimer += Time.deltaTime;
            if (_holdTimer >= NetTuning.Instance.HoldKeepAliveInterval)
            {
                _holdTimer = 0f;
                _net.RequestHold(focus, NetPlayer.HoldKeepAlive);
            }
        }

        private void EndHold()
        {
            if (_holdTarget == null) { return; }
            if (_net != null) { _net.RequestHold(_holdTarget, NetPlayer.HoldEnd); }
            _holdTarget = null;
        }

        private void OnDisable()
        {
            if (IsOwner) { EndHold(); InteractionFocus.Set(null); }
        }
    }
}
