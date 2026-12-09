using PowerCutCrew.Breakdowns;
using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Characters
{
    /// <summary>The angles of a crew member's limbs (degrees about each joint's sideways axis; negative swings forward).</summary>
    public struct CrewPoseAngles
    {
        public float LegL, LegR, ShinL, ShinR, ArmL, ArmR, ForearmL, ForearmR, Lean, Bob, Head;
    }

    /// <summary>What a crew member is doing with their hands right now, beyond walking and carrying.</summary>
    public enum CrewAction { None = 0, Pull = 1, Hit = 2, Hold = 3 }

    /// <summary>The walk, carry and action poses as plain numbers (unit tested): no Animator, no clips.</summary>
    public static class CrewPose
    {
        /// <summary>Phase is in radians (one stride = 2 pi); speed01 is the share of the full swing; carry01 blends the arms up to hold something.</summary>
        public static CrewPoseAngles Evaluate(float phase, float speed01, float carry01, CharacterTuning t)
        {
            float swing = Mathf.Sin(phase) * speed01;
            var p = new CrewPoseAngles
            {
                LegL = -swing * t.LegSwing,
                LegR = swing * t.LegSwing,
                // the knee bends while the leg comes forward from behind
                ShinL = Mathf.Max(0f, Mathf.Sin(phase + 1.2f)) * t.KneeBend * speed01,
                ShinR = Mathf.Max(0f, Mathf.Sin(phase + 1.2f + Mathf.PI)) * t.KneeBend * speed01,
                ArmL = swing * t.ArmSwing,
                ArmR = -swing * t.ArmSwing,
                ForearmL = -12f - Mathf.Abs(swing) * 14f,
                ForearmR = -12f - Mathf.Abs(swing) * 14f,
                Lean = speed01 * t.FullSwingSpeed * t.LeanDegreesPerSpeed,
                Bob = Mathf.Abs(Mathf.Cos(phase)) * t.BobMeters * speed01,
            };
            p.ArmL = Mathf.Lerp(p.ArmL, -t.CarryArmDegrees, carry01);
            p.ArmR = Mathf.Lerp(p.ArmR, -t.CarryArmDegrees, carry01);
            p.ForearmL = Mathf.Lerp(p.ForearmL, -t.CarryForearmDegrees, carry01);
            p.ForearmR = Mathf.Lerp(p.ForearmR, -t.CarryForearmDegrees, carry01);
            return p;
        }

        /// <summary>The right arm during an action, t01 from 0 to 1: a pull reaches forward and yanks back, a hit comes down from above, a hold keeps both hands on the part.</summary>
        public static void Apply(CrewAction action, float t01, ref CrewPoseAngles p)
        {
            switch (action)
            {
                case CrewAction.Pull:
                    p.ArmR = Mathf.Lerp(-85f, 35f, Mathf.SmoothStep(0f, 1f, t01));
                    p.ForearmR = Mathf.Lerp(-10f, -70f, t01);
                    p.Lean += 6f * (1f - t01);
                    break;
                case CrewAction.Hit:
                    p.ArmR = Mathf.Lerp(-165f, -35f, t01 * t01);
                    p.ForearmR = Mathf.Lerp(-60f, -5f, t01);
                    break;
                case CrewAction.Hold:
                    p.ArmL = p.ArmR = -58f + Mathf.Sin(t01 * 40f) * 3f;
                    p.ForearmL = p.ForearmR = -25f;
                    p.Lean += 8f;
                    break;
            }
        }

        /// <summary>
        /// Two-bone reach: the arm and forearm angles (degrees from hanging down, negative swings forward) that put a hand on a point
        /// <paramref name="forward"/> in front of and <paramref name="up"/> above the shoulder, for an arm of the given segment lengths. Out of reach the arm is straight.
        /// </summary>
        public static void Reach(float up, float forward, float upper, float lower, out float arm, out float forearm)
        {
            float dist = Mathf.Max(0.05f, Mathf.Sqrt(up * up + forward * forward));
            float theta = Mathf.Atan2(forward, -up) * Mathf.Rad2Deg;   // from straight down, forward positive
            if (dist >= upper + lower - 0.001f) { arm = -theta; forearm = 0f; return; }
            dist = Mathf.Max(dist, Mathf.Abs(upper - lower) + 0.001f);
            float elbow = Mathf.Acos(Mathf.Clamp((upper * upper + lower * lower - dist * dist) / (2f * upper * lower), -1f, 1f)) * Mathf.Rad2Deg;
            float shoulder = Mathf.Acos(Mathf.Clamp((upper * upper + dist * dist - lower * lower) / (2f * upper * dist), -1f, 1f)) * Mathf.Rad2Deg;
            arm = -(theta - shoulder);
            forearm = -(180f - elbow);
        }

        /// <summary>Which of the four crew bodies a slot wears, and which skin tone.</summary>
        public static int Variant(int slot, int variants) => variants <= 0 ? 0 : Mathf.Abs(slot) % variants;
    }

    /// <summary>
    /// What the other players see of a player: one of four low-poly crew bodies in the slot's colour, animated here from replicated state only (how fast the player moves,
    /// whether they carry something, and the pulls, hits and fixes that happen next to them). The owner does not see their own body (first person: see <see cref="HandsRig"/>).
    /// </summary>
    public class CrewAvatar : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly string[] PartNames = { "Hips", "Torso", "Head", "ArmL", "ArmR", "ForearmL", "ForearmR", "LegL", "LegR", "ShinL", "ShinR" };

        [SerializeField] private GameObject[] _variants = new GameObject[0];
        [Tooltip("The grey-box capsule: hidden while a crew body is shown.")]
        [SerializeField] private Renderer _capsule;

        private NetPlayer _player;
        private readonly Transform[] _parts = new Transform[PartNames.Length];
        private readonly Quaternion[] _rest = new Quaternion[PartNames.Length];
        private Vector3 _hipsRest;
        private int _shown = -1;
        private Vector3 _last;
        private bool _lastKnown;
        private float _speed, _phase, _carry;
        private CrewAction _action;
        private float _actionStart;
        private MaterialPropertyBlock _block;
        private PlayerFlashlight _flash;

        public float Speed => _speed;
        public CrewAction Action => _action;
        public int ShownVariant => _shown;
        public static string[] Parts => PartNames;

        private void Awake()
        {
            _player = GetComponentInParent<NetPlayer>();
            _block = new MaterialPropertyBlock();
            if (_player != null && _player.GetComponentInChildren<PlayerFlashlight>() == null) { _flash = gameObject.AddComponent<PlayerFlashlight>(); }
        }

        private void OnEnable()
        {
            GeneratorNet.Pulled += OnPulled;
            BreakdownNet.Sound += OnBreakdownSound;
        }

        private void OnDisable()
        {
            GeneratorNet.Pulled -= OnPulled;
            BreakdownNet.Sound -= OnBreakdownSound;
        }

        /// <summary>Is this player the one nearest to a place where something was just done (within reach)?</summary>
        private bool Nearest(Vector3 at)
        {
            if (_player == null) { return false; }
            float mine = Vector3.Distance(_player.transform.position, at);
            if (mine > CharacterTuning.Instance.ActorRange) { return false; }
            foreach (NetPlayer other in NetPlayer.ByClient.Values)
            {
                if (other != null && other != _player && other.NetworkManager == _player.NetworkManager && Vector3.Distance(other.transform.position, at) < mine) { return false; }
            }
            return true;
        }

        private void Begin(CrewAction action)
        {
            _action = action;
            _actionStart = Time.time;
        }

        private void OnPulled(PullResult result)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen != null && gen.CordPoint != null && Nearest(gen.CordPoint.position)) { Begin(CrewAction.Pull); }
        }

        private void OnBreakdownSound(BreakdownSound sound, Vector3 at)
        {
            if ((sound == BreakdownSound.Hit || sound == BreakdownSound.Clang) && Nearest(at)) { Begin(CrewAction.Hit); }
        }

        private void Show(int slot)
        {
            int variant = CrewPose.Variant(slot, _variants.Length);
            if (variant == _shown) { return; }
            _shown = variant;
            CharacterTuning t = CharacterTuning.Instance;
            for (int i = 0; i < _variants.Length; i++) { if (_variants[i] != null) { _variants[i].SetActive(i == variant); } }
            Transform root = _variants[variant].transform;
            for (int i = 0; i < PartNames.Length; i++)
            {
                _parts[i] = Find(root, PartNames[i]);
                _rest[i] = _parts[i] != null ? _parts[i].localRotation : Quaternion.identity;
            }
            if (_parts[0] != null) { _hipsRest = _parts[0].localPosition; }
            Color shirt = NetPlayer.SlotColor(slot), skin = t.SkinTones[Mathf.Abs(slot) % t.SkinTones.Length];
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] == null) { continue; }
                    bool tint = shared[m].name.StartsWith("ArtTint"), isSkin = shared[m].name.StartsWith("ArtSkin");
                    if (!tint && !isSkin) { continue; }
                    r.GetPropertyBlock(_block, m);
                    _block.SetColor(BaseColor, tint ? shirt : skin);
                    r.SetPropertyBlock(_block, m);
                }
            }
        }

        public static Transform Find(Transform root, string name)
        {
            if (root.name == name) { return root; }
            foreach (Transform child in root)
            {
                Transform found = Find(child, name);
                if (found != null) { return found; }
            }
            return null;
        }

        private NetworkPhysicsItem HeldItem()
        {
            foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All)
            {
                if (item != null && item.IsSpawned && item.IsHeld && item.HolderClientId == _player.OwnerClientId && item.NetworkManager == _player.NetworkManager) { return item; }
            }
            return null;
        }

        /// <summary>The arm reaches for the item's hand point: the hold style (HoldStyleTuning) says which arms. Segment lengths come from the rig itself.</summary>
        private void ReachForHeld(NetworkPhysicsItem item, float amount, ref CrewPoseAngles pose)
        {
            HoldStyle style = item.CurrentHoldStyle;
            Transform socket = _player.HandPoint(style);
            Transform shoulderR = _parts[4], elbowR = _parts[6], shoulderL = _parts[3];
            if (socket == null || shoulderR == null || elbowR == null) { return; }
            float upper = Mathf.Max(0.1f, Vector3.Distance(shoulderR.position, elbowR.position));
            float lower = upper * 0.95f;
            Transform root = _player.transform;
            void Arm(Transform shoulder, ref float arm, ref float fore)
            {
                Vector3 d = root.InverseTransformPoint(socket.position) - root.InverseTransformPoint(shoulder.position);
                CrewPose.Reach(d.y, d.z, upper, lower, out float a, out float f);
                arm = Mathf.Lerp(arm, a, amount);
                fore = Mathf.Lerp(fore, f, amount);
            }
            Arm(shoulderR, ref pose.ArmR, ref pose.ForearmR);
            if (style == HoldStyle.TwoHand && shoulderL != null) { Arm(shoulderL, ref pose.ArmL, ref pose.ForearmL); }
        }

        /// <summary>Is this player holding a fix right now (next to the belt slot or the lever while its bar fills)?</summary>
        private bool Fixing()
        {
            BreakdownNet net = BreakdownNet.Instance;
            if (net == null || !net.IsSpawned) { return false; }
            if (net.BeltProgress01 > 0.01f && net.BeltProgress01 < 1f && net.BeltSlot != null && Nearest(net.BeltSlot.position)) { return true; }
            return net.ResetProgress01 > 0.01f && net.ResetProgress01 < 1f && net.Lever != null && Nearest(net.Lever.position);
        }

        private void LateUpdate()
        {
            if (_player == null || !_player.IsSpawned || _variants.Length == 0) { return; }
            bool firstPerson = _player.IsOwner && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (firstPerson)
            {
                if (_shown >= 0) { foreach (GameObject v in _variants) { if (v != null) { v.SetActive(false); } } _shown = -1; }
                return;
            }
            Show(_player.Slot);
            if (_capsule != null && _capsule.enabled) { _capsule.enabled = false; }

            CharacterTuning t = CharacterTuning.Instance;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 pos = _player.transform.position;
            Vector3 moved = _lastKnown ? pos - _last : Vector3.zero;
            _last = pos;
            _lastKnown = true;
            moved.y = 0f;
            float speed = moved.magnitude / dt;
            if (speed > 30f) { speed = 0f; }   // a teleport is not a sprint
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-t.SpeedSmoothing * dt));
            _phase += moved.magnitude / Mathf.Max(0.1f, t.StrideMeters) * Mathf.PI * 2f;
            NetworkPhysicsItem held = HeldItem();
            _carry = Mathf.MoveTowards(_carry, held != null ? 1f : 0f, t.CarryBlendPerSecond * dt);

            // no generic carry pose any more: the arms reach for the item's hand point (see ReachForHeld), so what everybody sees is where the host holds the item
            CrewPoseAngles pose = CrewPose.Evaluate(_phase, Mathf.Clamp01(_speed / Mathf.Max(0.1f, t.FullSwingSpeed)), 0f, t);
            if (held != null) { ReachForHeld(held, _carry, ref pose); }
            pose.Head = Mathf.Clamp(_player.LookPitch, -60f, 60f) * 0.8f;
            // the flashlight is in the left hand: the arm comes up (and follows where the player looks)
            if (_flash != null && _flash.Raise01 > 0.001f)
            {
                float k = _flash.Raise01;
                pose.ArmL = Mathf.Lerp(pose.ArmL, -78f + Mathf.Clamp(_player.LookPitch, -40f, 40f) * -0.5f, k);
                pose.ForearmL = Mathf.Lerp(pose.ForearmL, -12f, k);
            }
            if (_action == CrewAction.None && Fixing()) { CrewPose.Apply(CrewAction.Hold, Time.time % 1f, ref pose); }
            else if (_action != CrewAction.None)
            {
                float length = _action == CrewAction.Pull ? t.PullSeconds : t.HitSeconds;
                float k = (Time.time - _actionStart) / Mathf.Max(0.05f, length);
                if (k >= 1f) { _action = CrewAction.None; } else { CrewPose.Apply(_action, k, ref pose); }
            }
            // idle breathing on top of everything
            pose.Lean += Mathf.Sin(Time.time * 1.7f + _player.Slot) * 1.2f;

            ApplyPose(_parts, _rest, _hipsRest, pose);
        }

        /// <summary>Turns the parts (in <see cref="PartNames"/> order) to a pose from their rest rotations; the hips bob from their rest position.</summary>
        public static void ApplyPose(Transform[] parts, Quaternion[] rest, Vector3 hipsRest, CrewPoseAngles pose)
        {
            void Set(int part, float degrees, float roll)
            {
                if (parts[part] != null) { parts[part].localRotation = rest[part] * Quaternion.Euler(degrees, 0f, roll); }
            }
            Set(3, pose.ArmL, -4f);
            Set(4, pose.ArmR, 4f);
            Set(2, pose.Head, 0f);
            Set(5, pose.ForearmL, 0f);
            Set(6, pose.ForearmR, 0f);
            Set(7, pose.LegL, 0f);
            Set(8, pose.LegR, 0f);
            Set(9, pose.ShinL, 0f);
            Set(10, pose.ShinR, 0f);
            if (parts[1] != null) { parts[1].localRotation = rest[1] * Quaternion.Euler(pose.Lean, 0f, 0f); }
            if (parts[0] != null) { parts[0].localPosition = hipsRest + Vector3.up * pose.Bob; }
        }
    }
}
