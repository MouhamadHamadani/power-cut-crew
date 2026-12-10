using System;
using System.Collections.Generic;
using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Cables
{
    /// <summary>
    /// One power cable. The prefab root is the plug (a spring-held NetworkPhysicsItem); the rope is a chain of rigidbody
    /// segments created at runtime (host: physics and joints, clients: visual-only transforms driven by the
    /// SnapshotStream together with the plug). The host runs the <see cref="CableModel"/> (tension, snap, pop-out,
    /// respawn timers); state, socket and snap index are NetworkVariables so late joiners see everything.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(NetworkPhysicsItem), typeof(SnapshotStream))]
    public class CableNet : NetworkBehaviour, IGrabGate
    {
        public static readonly List<CableNet> All = new List<CableNet>();

        /// <summary>Host: a snapped cable asks for a fresh one on this outlet (raised after the reel delay).</summary>
        public static event Action<int> RespawnRequested;

        /// <summary>Host: a cable melted (outlet, the socket it was plugged into).</summary>
        public static event Action<int, int> Melted;

        /// <summary>Every machine: a sound should play (no sounds in the project yet: the hook).</summary>
        public static event Action<CableSound, Vector3> Sound;

        [SerializeField] private Mesh _segmentMesh;
        [SerializeField] private Material _segmentMaterial;
        [Tooltip("The plug look for each tier: white, orange, black.")]
        [SerializeField] private Material[] _plugTierMaterials;
        [Tooltip("Smoke and sparks of a cable that is about to melt (an unlit particle material).")]
        [SerializeField] private Material _fxMaterial;

        private readonly NetworkVariable<int> _outlet = new NetworkVariable<int>(-1);
        private readonly NetworkVariable<byte> _state = new NetworkVariable<byte>((byte)CableState.Fresh);
        private readonly NetworkVariable<int> _socket = new NetworkVariable<int>(-1);
        private readonly NetworkVariable<int> _snapIndex = new NetworkVariable<int>(-1);
        private readonly NetworkVariable<byte> _tier = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<byte> _heat = new NetworkVariable<byte>(0);

        private Transform[] _bodies;        // segments 0..N-1, then the plug (this transform)
        private Rigidbody[] _rbs;
        private ConfigurableJoint[] _joints;
        private Renderer[] _segmentRenderers;
        private GameObject _segmentRoot;
        private CableTubeMesh _tube;
        private Mesh _mesh;
        private Material _tubeMaterial;
        private readonly List<Vector3> _points = new List<Vector3>(64);
        private readonly List<Vector3> _samples = new List<Vector3>(256);
        private readonly List<Vector3> _pieceB = new List<Vector3>(64);
        private readonly System.Diagnostics.Stopwatch _meshTimer = new System.Diagnostics.Stopwatch();
        private int _tubeFrames;

        // host: how the plug sits in a socket (it slides in first and is pinned when it arrives)
        private enum Seat { None, Sliding, Seated }
        private Seat _seat;
        private Vector3 _slidePosition;
        private Quaternion _slideRotation;
        private ConfigurableJoint _anchorJoint;
        private Collider[] _colliders;
        private readonly List<(Collider rope, Collider other)> _socketIgnores = new List<(Collider, Collider)>();
        private float _restLength;
        private float _lengthScale = 1f;
        private float _seatedAt;
        private bool _settleReported;
        private NetworkPhysicsItem _item;
        private SnapshotStream _stream;
        private CableModel _model;
        private PowerSocket _socketRef;
        private float _stretch;
        private CableHeatModel _heatModel;
        private int _tubeLongest;
        private int _shownTier = -1;
        private float _shownHeat = -1f;
        private float _loadAmps;
        private bool _melted;
        private ParticleSystem _smoke, _sparks;
        // diagnostics: why a cable came loose (see Cause)
        private float _plugInAt, _lastHitAt = -100f, _nextTrace;
        private Transform _lastHitRoot;   // the name is built only when a cause is logged (a string per hit allocated in release builds too)
        private readonly bool _debug = LaunchArgs.Has("-botlog");
        private float _nextLog;

        /// <summary>A plugged cable is only freed through its socket (unplug); a snapped one is dead.</summary>
        public bool CanGrab => State != CableState.Plugged && State != CableState.Snapped;

        public int Outlet => _outlet.Value;
        public int SocketId => IsServer && _model != null ? _model.SocketId : _socket.Value;
        public CableState State => IsServer && _model != null ? _model.State : (CableState)_state.Value;
        public NetworkPhysicsItem Item => _item;
        public float Stretch => _stretch;
        public int SnapIndex => _snapIndex.Value;
        public Transform[] Bodies => _bodies;

        /// <summary>The tier of this cable: 0 white 5 A, 1 orange 10 A, 2 black 20 A (counted from the start tier).</summary>
        public int Tier => _tier.Value;

        /// <summary>How hot the cable is, 0 to 100 (the host exact value, the synced one elsewhere).</summary>
        public float Heat => IsServer && _heatModel != null ? _heatModel.Heat : _heat.Value;

        public CableHeatStage HeatStage => CableHeatModel.StageOf(CableTuning.Instance.ToHeatSettings(), Heat);

        /// <summary>Host: the amps this cable carries right now.</summary>
        public float LoadAmps => _loadAmps;

        /// <summary>This cable rating in amps.</summary>
        public float RatingAmps => RatingOf(Outlet, Tier);

        public bool HasMelted => _melted;

        /// <summary>The rating of the cable on an outlet: from the upgrades when there is a shop, else from the tuning.</summary>
        public static float RatingOf(int outlet, int tier)
        {
            IUpgradeLevels levels = UpgradeLevels.Current;
            if (levels != null && outlet >= 0) { return levels.CableAmps(outlet); }
            float[] amps = CableTuning.Instance.TierAmps;
            return amps[Mathf.Clamp(tier, 0, amps.Length - 1)];
        }

        private static int TierOf(int outlet)
        {
            IUpgradeLevels levels = UpgradeLevels.Current;
            return levels != null ? levels.CableTier(outlet) : 0;
        }

        /// <summary>The newest cable of an outlet that is not a dead pile of pieces.</summary>
        public static CableNet ForOutlet(int outlet)
        {
            CableNet best = null;
            foreach (CableNet c in All)
            {
                if (c.Outlet != outlet || c.State == CableState.Snapped) { continue; }
                if (best == null || c.IsServer || !best.IsServer) { best = c; }   // prefer the host's instance
            }
            return best;
        }

        private void Awake()
        {
            _item = GetComponent<NetworkPhysicsItem>();
            _stream = GetComponent<SnapshotStream>();
            BuildSegments();
        }

        /// <summary>Segment objects exist on every machine (visuals); the host adds rigidbodies and joints in <see cref="HostInit"/>.</summary>
        private void BuildSegments()
        {
            CableTuning t = CableTuning.Instance;
            int n = t.SegmentCount;
            _segmentRoot = new GameObject("CableSegments");
            _bodies = new Transform[n + 1];
            _segmentRenderers = new Renderer[n];
            float length = t.RestLength / n;
            for (int i = 0; i < n; i++)
            {
                var seg = new GameObject($"Seg{i:D2}");
                seg.transform.SetParent(_segmentRoot.transform, false);
                var mesh = new GameObject("Mesh");
                mesh.transform.SetParent(seg.transform, false);
                mesh.transform.localScale = new Vector3(t.SegmentThickness, t.SegmentThickness, length * 0.95f);
                mesh.AddComponent<MeshFilter>().sharedMesh = _segmentMesh;
                var r = mesh.AddComponent<MeshRenderer>();
                r.sharedMaterial = _segmentMaterial;
                r.enabled = false;   // the cable is drawn as one tube mesh, not as boxes
                _segmentRenderers[i] = r;
                _bodies[i] = seg.transform;
            }
            _bodies[n] = transform;
            _stream.SetBodies(_bodies);

            int longest = CableSpline.SampleCount(t.SegmentCount + 3, t.SplineSubdivisions) + 2 + t.SplineSubdivisions * 4;   // outlet + every segment + plug end (two tubes share this)
            _tubeLongest = longest;
            _tube = new CableTubeMesh(t.TubeSides, t.TubeRadius, longest);
            _points.Capacity = Mathf.Max(_points.Capacity, t.SegmentCount + 3);
            _pieceB.Capacity = Mathf.Max(_pieceB.Capacity, t.SegmentCount + 3);
            _samples.Capacity = Mathf.Max(_samples.Capacity, longest);
            _mesh = new Mesh { name = "CableTube" };
            _mesh.MarkDynamic();
            _tubeMaterial = new Material(_segmentMaterial);
            _tubeMaterial.SetColor("_BaseColor", t.CableColor);
            _tubeMaterial.color = t.CableColor;
            if (_tubeMaterial.HasProperty("_Smoothness")) { _tubeMaterial.SetFloat("_Smoothness", 0.25f); }
            var tubeObject = new GameObject("Tube");
            tubeObject.transform.SetParent(_segmentRoot.transform, false);
            tubeObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            tubeObject.AddComponent<MeshRenderer>().sharedMaterial = _tubeMaterial;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            // a plugged plug must not block the look-ray: the socket behind it is what you interact with to unplug
            _state.OnValueChanged += (previous, now) => _item.SetRaycastable((CableState)now != CableState.Plugged);
            _state.OnValueChanged += (previous, now) => StateSound((CableState)previous, (CableState)now);
            _heat.OnValueChanged += (previous, now) =>
            {
                float smoke = CableTuning.Instance.SmokeHeat;
                if (previous < smoke && now >= smoke && now < 100 && Speaks) { Sound?.Invoke(CableSound.Sizzle, transform.position); }
            };
            if ((CableState)_state.Value == CableState.Plugged) { _item.SetRaycastable(false); }
            // metric: how far the plug in the holder's hand (local copy) is from the socket when the host confirms the plug-in
            _socket.OnValueChanged += (previous, now) =>
            {
                if (IsServer || now < 0 || !_item.TryGetCopyPosition(out Vector3 copy)) { return; }
                PowerSocket s = PowerSocket.ById(now);
                if (s != null) { NetMetrics.Sample("plugGapCm", Vector3.Distance(copy, s.PlugPoint.position) * 100.0); }
            };
            if (!IsServer)
            {
                foreach (Transform b in _bodies)
                {
                    var rb = b.GetComponent<Rigidbody>();
                    if (rb != null) { rb.isKinematic = true; }
                }
            }
        }

        /// <summary>The copy that makes the sounds in this process (the host's when two network managers share it, as in tests).</summary>
        private bool Speaks => IsServer || NetworkManager == null || !NetworkManager.IsServer;

        private float _snapSoundAt;

        /// <summary>Every machine: what a change of state sounds like (plug in, unplug, pop-out; a snap is told from a melt a moment later).</summary>
        private void StateSound(CableState previous, CableState now)
        {
            if (!Speaks) { return; }
            if (now == CableState.Plugged) { Sound?.Invoke(CableSound.PlugIn, transform.position); }
            else if (previous == CableState.Plugged && now == CableState.Held) { Sound?.Invoke(CableSound.PlugOut, transform.position); }
            else if (previous == CableState.Plugged && now == CableState.Loose) { Sound?.Invoke(CableSound.PopOut, transform.position); }
            else if (now == CableState.Snapped) { _snapSoundAt = Time.time + 0.25f; }
        }

        /// <summary>Players walk through cables: their kinematic push capsule would fling the light rope and pop the plug out of its socket, and the segment
        /// hanging under a carried plug stopped its holder's CharacterController (Prompt 15: sprinting while looking up, `Seg29` blocked the walk at 88 %).</summary>
        private void IgnorePlayer(Collider push)
        {
            if (push == null || _colliders == null) { return; }
            CharacterController body = push.GetComponentInParent<CharacterController>();
            foreach (Collider rope in _colliders)
            {
                if (rope == null) { continue; }
                Physics.IgnoreCollision(rope, push);
                if (body != null) { Physics.IgnoreCollision(rope, body); }
            }
        }

        private static readonly List<Collider> PassThroughColliders = new List<Collider>();

        /// <summary>
        /// Host: every rope, now and later, passes through this collider, as through the generator. For light props right next to the generator that a rope rising
        /// to the hand hooks on: the clipboard board (Prompt 16, 1a: outlet 1's rope caught on it and snapped on the way to socket 2).
        /// </summary>
        public static void PassThrough(Collider other)
        {
            if (other == null || PassThroughColliders.Contains(other)) { return; }
            PassThroughColliders.RemoveAll(c => c == null);
            PassThroughColliders.Add(other);
            foreach (CableNet cable in All) { cable.IgnoreAll(other); }
        }

        private void IgnoreAll(Collider other)
        {
            if (other == null || _colliders == null) { return; }
            foreach (Collider rope in _colliders) { if (rope != null) { Physics.IgnoreCollision(rope, other); } }
        }

        // ---------- Decision C (Prompt 17): the rope of a carried cable passes through loose items ----------

        private readonly List<Collider> _itemIgnores = new List<Collider>(32);
        private bool _ignoresItems;

        /// <summary>
        /// Host, every physics step (it does work only when the answer changes): while somebody carries this cable (<see cref="CableState.Held"/>) its rope segments
        /// ignore every loose item (cans, wrench, extinguisher, belts; held ones too): a can lying on the light rope pinned it and snapped it (Prompt 16, run D).
        /// Plugged, loose and snapped ropes and the plug itself collide with items as before. <see cref="CableTuning.HeldRopeIgnoresLooseItems"/> turns it off.
        /// </summary>
        private void SyncLooseItems()
        {
            bool want = _model.State == CableState.Held && CableTuning.Instance.HeldRopeIgnoresLooseItems;
            if (want == _ignoresItems) { return; }
            _ignoresItems = want;
            if (want)
            {
                foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All) { IgnoreItem(item); }
                return;
            }
            foreach (Collider other in _itemIgnores) { SetRopeIgnores(other, false); }
            _itemIgnores.Clear();
        }

        /// <summary>A belt spawned from the crate while this cable is carried joins the ignored items.</summary>
        private void OnItemSpawned(NetworkPhysicsItem item)
        {
            if (_ignoresItems) { IgnoreItem(item); }
        }

        private void IgnoreItem(NetworkPhysicsItem item)
        {
            if (item == null || item.GetComponent<CableNet>() != null) { return; }   // a plug is a cable, not a loose item
            foreach (Collider c in item.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || _itemIgnores.Contains(c)) { continue; }
                _itemIgnores.Add(c);
                SetRopeIgnores(c, true);
            }
        }

        private void SetRopeIgnores(Collider other, bool ignore)
        {
            if (other == null || _colliders == null) { return; }
            for (int i = 0; i < _colliders.Length - 1; i++)   // the segments; the last collider is the plug
            {
                if (_colliders[i] != null) { Physics.IgnoreCollision(_colliders[i], other, ignore); }
            }
        }

        public override void OnNetworkDespawn()
        {
            NetworkPhysicsItem.Spawned -= OnItemSpawned;
            PlayerPushCollider.Added -= IgnorePlayer;
            All.Remove(this);
            if (_segmentRoot != null) { Destroy(_segmentRoot); }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            NetworkPhysicsItem.Spawned -= OnItemSpawned;
            PlayerPushCollider.Added -= IgnorePlayer;
            if (_segmentRoot != null) { Destroy(_segmentRoot); }
            if (_mesh != null) { Destroy(_mesh); }
            if (_tubeMaterial != null) { Destroy(_tubeMaterial); }
        }

        // ---------- host: build ----------

        /// <summary>Host: lay the cable coiled on the ground by the outlet and create the rope physics.</summary>
        public void HostInit(int outlet)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            CableTuning t = CableTuning.Instance;
            _outlet.Value = outlet;
            if (TryGetComponent(out SnapshotStream stream)) { stream.Label = "Cable" + outlet; }   // the upload breakdown names it per outlet
            _model = new CableModel(t.ToSettings());
            _heatModel = new CableHeatModel(t.ToHeatSettings());
            _tier.Value = (byte)TierOf(outlet);
            _state.Value = (byte)CableState.Fresh;

            int n = t.SegmentCount;
            float length = t.RestLength / n;
            Transform outletT = gen.Outlets[outlet];
            Vector3 outwards = outletT.forward;
            outwards.y = 0f;
            outwards.Normalize();
            // the third and fourth cable (their outlets are above the first two) are coiled behind the generator, not on the first two coils:
            // a coil lying on another pins the lower rope, and carrying that one out snaps it (Prompt 16, 1a)
            Vector3 shift = outlet >= 2 ? gen.transform.forward * t.UpperCoilBehind : Vector3.zero;
            Vector3[] pos = Coil(outletT.position, outwards, n + 1, length, shift);

            _rbs = new Rigidbody[n + 1];
            _joints = new ConfigurableJoint[n + 1];
            var colliders = new Collider[n + 1];
            for (int i = 0; i <= n; i++)
            {
                Vector3 dir = i < n ? pos[i + 1] - pos[i] : pos[i] - pos[i - 1];
                Quaternion rot = Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : outwards);
                Transform body = _bodies[i];
                body.SetPositionAndRotation(pos[i], rot);
                Rigidbody rb = i < n ? body.gameObject.AddComponent<Rigidbody>() : _item.Body;
                rb.mass = i < n ? t.SegmentMass : Mathf.Min(t.PlugMass, t.SegmentMass * t.MaxPlugToSegmentMassRatio);
                rb.linearDamping = t.LinearDamping;
                rb.angularDamping = t.AngularDamping;
                rb.solverIterations = Mathf.Max(20, t.SolverIterations);
                rb.solverVelocityIterations = Mathf.Max(10, t.SolverVelocityIterations);
                rb.sleepThreshold = t.SleepThreshold;
                rb.maxDepenetrationVelocity = t.MaxDepenetrationVelocity;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.position = pos[i];
                rb.rotation = rot;
                if (i < n)
                {
                    var box = body.gameObject.AddComponent<BoxCollider>();
                    box.size = new Vector3(t.SegmentThickness, t.SegmentThickness, length * 0.95f);
                    box.sharedMaterial = RopeMaterial(t);
                    body.gameObject.AddComponent<CableContact>().Owner = this;
                    colliders[i] = box;
                }
                else
                {
                    colliders[i] = GetComponent<Collider>();
                }
                _rbs[i] = rb;
            }
            _rbs[0].isKinematic = true;
            for (int i = 1; i <= n; i++)
            {
                _joints[i] = _bodies[i].gameObject.AddComponent<ConfigurableJoint>();
                ConfigureJoint(_joints[i], _rbs[i - 1], length, t, i == n);
            }
            _colliders = colliders;
            foreach (Collider push in PlayerPushCollider.All) { IgnorePlayer(push); }
            PlayerPushCollider.Added += IgnorePlayer;
            NetworkPhysicsItem.Spawned += OnItemSpawned;
            _restLength = t.RestLength;
            // segments must not collide with each other (or the plug)
            for (int i = 0; i <= n; i++)
            {
                for (int j = i + 1; j <= n; j++) { Physics.IgnoreCollision(colliders[i], colliders[j]); }
            }
            // ... nor with the generator they are attached to
            foreach (Collider g in gen.GetComponentsInChildren<Collider>())
            {
                foreach (Collider c in colliders) { Physics.IgnoreCollision(c, g); }
            }
            foreach (Collider other in PassThroughColliders) { IgnoreAll(other); }
        }

        private static PhysicsMaterial _ropeMaterial;

        private static PhysicsMaterial RopeMaterial(CableTuning t)
        {
            if (_ropeMaterial == null)
            {
                _ropeMaterial = new PhysicsMaterial("Rope")
                {
                    bounciness = 0f, dynamicFriction = t.SegmentFriction, staticFriction = t.SegmentFriction + 0.1f,
                    bounceCombine = PhysicsMaterialCombine.Minimum, frictionCombine = PhysicsMaterialCombine.Minimum,   // never grippier than the rope's own value: no stick-slip
                };
            }
            return _ropeMaterial;
        }

        private static void ConfigureJoint(ConfigurableJoint j, Rigidbody previous, float length, CableTuning t, bool plugEnd)
        {
            j.connectedBody = previous;
            j.autoConfigureConnectedAnchor = false;
            // the rope's end is attached to the back of the plug, not to its middle
            j.anchor = new Vector3(0f, 0f, plugEnd ? -t.PlugBackOffset : -length * 0.5f);
            j.connectedAnchor = new Vector3(0f, 0f, length * 0.5f);
            j.enablePreprocessing = false;
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Free;
            var drive = new JointDrive { positionSpring = t.SegmentSpring, positionDamper = t.SegmentDamper, maximumForce = float.MaxValue };
            j.xDrive = j.yDrive = j.zDrive = drive;
            var bend = new JointDrive { positionSpring = 0f, positionDamper = t.JointAngularDamper, maximumForce = float.MaxValue };
            j.angularXDrive = bend;
            j.angularYZDrive = bend;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            var lim = new SoftJointLimit { limit = t.AngularLimitDegrees };
            j.angularYLimit = lim;
            j.angularZLimit = lim;
            j.lowAngularXLimit = new SoftJointLimit { limit = -t.AngularLimitDegrees };
            j.highAngularXLimit = lim;
        }

        /// <summary>
        /// A flat spiral on the ground starting at the outlet: bodies spaced one segment length apart. With a shift the spiral lies that far away, and a lead
        /// runs to it from inside the generator (ropes ignore the generator's colliders), above the outlet's lower neighbour's coil.
        /// </summary>
        private static Vector3[] Coil(Vector3 outlet, Vector3 outwards, int count, float step, Vector3 shift)
        {
            const float height = 0.05f;
            var pos = new Vector3[count];
            pos[0] = outlet;
            Vector3 side = Vector3.Cross(Vector3.up, outwards);
            Vector3 ground = new Vector3(outlet.x, height, outlet.z);
            Vector3 centre = ground + outwards * 0.9f + shift;
            float theta0 = Mathf.PI;              // start on the generator side of the coil
            int i = 1;
            if (shift.sqrMagnitude > 1e-4f)
            {
                i = CoilPath(pos, outlet, ground, outwards, side, centre, shift, step, theta0);
                // turn the spiral so its outer end, the plug, lies on the generator side: on the far side it was 6.1 m from a player
                // in front of the generator and reached the hand only after 1 s (Prompt 16 part 3)
                Vector3 home = -shift.normalized;
                float want = Mathf.Atan2(Vector3.Dot(home, side), Vector3.Dot(home, outwards));
                float end = theta0;
                for (float rr = 0.5f, k = i; k < count; k++) { end += step / rr; rr = 0.5f + 0.09f * (end - theta0); }
                theta0 += Mathf.DeltaAngle(end * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                i = CoilPath(pos, outlet, ground, outwards, side, centre, shift, step, theta0);
            }
            float theta = theta0;
            float r = 0.5f;
            for (; i < count; i++)
            {
                theta += step / r;
                r = 0.5f + 0.09f * (theta - theta0);
                Vector3 p = centre + (outwards * Mathf.Cos(theta) + side * Mathf.Sin(theta)) * r;
                p.y = height;
                pos[i] = p;
            }
            return pos;
        }

        /// <summary>The rope of an upper outlet: into the generator (0.56 m in from the outlet: 0.1 m from its middle), up over the lower coil, along the shift, out to the spiral's start at angle theta0. Returns the first spiral index.</summary>
        private static int CoilPath(Vector3[] pos, Vector3 outlet, Vector3 ground, Vector3 outwards, Vector3 side, Vector3 centre, Vector3 shift, float step, float theta0)
        {
            Vector3 inner = ground - outwards * 0.56f;
            Vector3[] path = { outlet, inner + Vector3.up * 0.2f, inner + shift, centre + (outwards * Mathf.Cos(theta0) + side * Mathf.Sin(theta0)) * 0.5f };
            int i = 1;
            float along = step;
            for (int k = 0; k < path.Length - 1 && i < pos.Length; k++)
            {
                float len = Vector3.Distance(path[k], path[k + 1]);
                while (along <= len && i < pos.Length) { pos[i++] = Vector3.Lerp(path[k], path[k + 1], along / len); along += step; }
                along -= len;
            }
            return i;
        }

        // ---------- host: rules ----------

        /// <summary>For the log lines: where the rope is stretched most ("joint 27: 3.21 m").</summary>
        public string WorstGap()
        {
            int worst = 0; float gap = 0f;
            for (int i = 0; i < _bodies.Length - 1; i++)
            {
                float d = Vector3.Distance(_bodies[i].position, _bodies[i + 1].position);
                if (d > gap) { gap = d; worst = i; }
            }
            return $"widest gap after body {worst}: {gap:F2} m";
        }

        private float ComputeStretch()
        {
            float path = 0f;
            for (int i = 0; i < _bodies.Length - 1; i++) { path += Vector3.Distance(_bodies[i].position, _bodies[i + 1].position); }
            return Mathf.Max(0f, path / (_restLength > 0f ? _restLength : CableTuning.Instance.RestLength) - 1f);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private float _testYankUntil;

        /// <summary>Test hook for the bot runs (development builds only): nothing in the street pulls a plugged cable taut, so
        /// this feeds the real tension state machine a 25 % stretch for 0.8 s and the normal pop-out path does the rest.</summary>
        public void TestYank()
        {
            if (IsServer && State == CableState.Plugged) { _testYankUntil = Time.time + 0.8f; }
        }
#endif

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || _model == null) { return; }
            bool held = _item.IsHeld;
            if (held && (_model.State == CableState.Fresh || _model.State == CableState.Loose)) { _model.Grab(); PublishState(); }
            else if (!held && _model.State == CableState.Held) { _model.Release(); PublishState(); }
            SyncLooseItems();

            if (_model.State == CableState.Plugged && _socketRef != null) { TickSeat(); }

            TickHeat();
            _stretch = ComputeStretch();
            if (_plugInAt > 0f && Time.time - _plugInAt < 4f && Time.time >= _nextTrace && LaunchArgs.Has("-cabletrace"))
            {
                _nextTrace = Time.time + 0.5f;
                GeneratorNet g = GeneratorNet.Instance;
                float straightNow = g != null ? Vector3.Distance(g.Outlets[Outlet].position, transform.position) : 0f;
                Debug.Log($"[CableTrace] outlet {Outlet} t+{Time.time - _plugInAt:F1} s seat {_seat} raw stretch {_stretch:P0}, outlet to plug {straightNow:F2} m, rest {_restLength:F2} m, {WorstGap()}, rope energy {RopeKineticEnergy():F2} J");
            }
            if (_seat == Seat.Sliding || (_seat == Seat.Seated && Time.time - _seatedAt < CableTuning.Instance.SeatGraceSeconds)) { _stretch = 0f; }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Time.time < _testYankUntil) { _stretch = Mathf.Max(_stretch, 0.25f); }
#endif
            if (_debug && held && Time.time > _nextLog)
            {
                _nextLog = Time.time + 1f;
                NetPlayer holder = NetPlayer.ByClient.TryGetValue(_item.HolderClientId, out NetPlayer hp) ? hp : null;
                float toHold = holder != null ? Vector3.Distance(transform.position, holder.HoldPoint.position) : -1f;
                Debug.Log($"[Cable] held: plug to hold point {toHold:F2} m, stretch {_stretch:P0}, plug speed {_item.Body.linearVelocity.magnitude:F1}, kinematic {_item.Body.isKinematic}, holdJoint {_item.gameObject.GetComponents<ConfigurableJoint>().Length}");
            }
            switch (_model.Tick(Time.fixedDeltaTime, _stretch))
            {
                case CableEvent.Snapped: HostOnSnapped(); break;
                case CableEvent.PoppedOut: HostOnPoppedOut(); break;
                case CableEvent.ReelReady: RespawnRequested?.Invoke(Outlet); break;
                case CableEvent.DespawnPieces:
                    NetworkObject.Despawn(true);
                    break;
            }
        }

        /// <summary>Host: the cable tier follows its outlet upgrade; the load heats it above its rating; at the melt heat it melts.</summary>
        private float _pinnedHeat = -1f;

        /// <summary>Host, doc screenshots and tests: hold the cable at this heat (a negative value lets it heat and cool by the rules again).</summary>
        public void HostDevPinHeat(float heat)
        {
            _pinnedHeat = heat;
            if (heat >= 0f && _heatModel != null) { _heatModel.Set(heat); }
        }

        /// <summary>Host, doc screenshots and tests: melt this cable now (it has to be plugged in).</summary>
        public void HostDevMelt()
        {
            if (IsServer && _model != null && _model.State == CableState.Plugged) { HostOnMelted(); }
        }

        private void TickHeat()
        {
            if (_heatModel == null || _melted) { return; }
            if (_pinnedHeat >= 0f)
            {
                _heatModel.Set(_pinnedHeat);
                _heat.Value = (byte)Mathf.Clamp(Mathf.RoundToInt(_pinnedHeat), 0, 100);
                int pinnedTier = TierOf(Outlet);
                if (_tier.Value != pinnedTier) { _tier.Value = (byte)pinnedTier; }
                return;
            }
            int tier = TierOf(Outlet);
            if (_tier.Value != tier) { _tier.Value = (byte)tier; }
            GeneratorNet gen = GeneratorNet.Instance;
            float load = 0f;
            if (_model.State == CableState.Plugged && gen != null && gen.Feeds(_model.SocketId)) { load = gen.Grid.DrawOnOutlet(Outlet); }
            _loadAmps = load;
            if (_heatModel.Tick(Time.fixedDeltaTime, load, RatingOf(Outlet, tier), SoloTuning.MeltTimeScale) && _model.State == CableState.Plugged) { HostOnMelted(); }
            float step = Mathf.Max(1f, CableTuning.Instance.HeatSyncStep);
            byte shown = (byte)Mathf.Clamp(Mathf.RoundToInt(_heatModel.Heat / step) * Mathf.RoundToInt(step), 0, 100);
            if (_heat.Value != shown) { _heat.Value = shown; }
        }

        /// <summary>Host: too many amps for too long. The snap path runs with another reason: the generator end of the rope drops, the plug stays in its socket (dead, no longer blocking it), the building goes dark, and the usual timers bring a fresh cable.</summary>
        /// <summary>Host: somebody cut this plugged cable (the rival crew). It drops like a melted one, but it is a snap, not a melt: nothing was overloaded.</summary>
        public bool HostCut()
        {
            if (!IsServer || _model == null || _model.State != CableState.Plugged) { return false; }
            HostOnMelted(true);
            return true;
        }

        private void HostOnMelted(bool cut = false)
        {
            int socketId = _model.SocketId;
            if (!_model.Melt()) { return; }
            _melted = !cut;
            ulong holder = _item.HolderClientId;
            if (_joints[1] != null) { Destroy(_joints[1]); _joints[1] = null; }
            _item.ServerSetLocked(true);
            ReleaseSocket();
            _item.Body.isKinematic = true;
            foreach (Collider c in GetComponents<Collider>()) { c.enabled = false; }
            _snapIndex.Value = 1;
            PublishState();
            if (cut)
            {
                NetMetrics.Count("cablesCut");
                NetMetrics.Count("snaps");
                Debug.Log($"[Cable] outlet {Outlet} CUT (sabotage), plug stays in the socket");
                return;
            }
            _heat.Value = 100;
            NetMetrics.Count("cablesMelted");
            NetMetrics.Count("cableMelted_outlet" + Outlet);
            Debug.Log($"[Cable] outlet {Outlet} MELTED: {_loadAmps:F1} A on a {RatingAmps:F0} A cable (tier {Tier}), plug stays in the socket (holder {holder})");
            Melted?.Invoke(Outlet, socketId);
            MeltedRpc();
        }

        [Rpc(SendTo.Everyone)]
        private void MeltedRpc()
        {
            _melted = true;
            Sound?.Invoke(CableSound.Pop, transform.position);
            EnsureFx();
            EmitFx(_sparks, transform.position, 40);
            EmitFx(_smoke, transform.position, 25);
        }

        private static void EmitFx(ParticleSystem ps, Vector3 at, int count)
        {
            if (ps == null) { return; }
            ps.transform.position = at;
            ps.Emit(count);
        }

        /// <summary>The smoke and spark emitters, made the first time a cable gets that hot.</summary>
        private void EnsureFx()
        {
            if (_smoke != null || _fxMaterial == null) { return; }
            _smoke = MakeFx("HeatSmoke", new Color(0.35f, 0.35f, 0.36f, 0.8f), 1.2f, 0.9f, 0.18f, 0f, -0.05f, 25f);
            _sparks = MakeFx("HeatSparks", new Color(1f, 0.75f, 0.2f, 1f), 0.5f, 2.5f, 0.04f, 0f, 0.8f, 55f);
        }

        private ParticleSystem MakeFx(string name, Color color, float life, float speed, float size, float rate, float gravity, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_segmentRoot.transform, false);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.03f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = _fxMaterial;
            return ps;
        }

        private void PublishState()
        {
            _state.Value = (byte)_model.State;
            _socket.Value = _model.SocketId;
        }

        /// <summary>Host: the released plug slides into the socket; only when it has arrived is it pinned and the rope's last joint moved to the socket.</summary>
        private void TickSeat()
        {
            CableTuning t = CableTuning.Instance;
            if (_seat == Seat.Sliding)
            {
                Pose target = _socketRef.SeatedPose;
                _slidePosition = Vector3.MoveTowards(_slidePosition, target.position, t.PlugSlideSpeed * Time.fixedDeltaTime);
                _slideRotation = Quaternion.RotateTowards(_slideRotation, target.rotation, 720f * Time.fixedDeltaTime);
                _item.Body.MovePosition(_slidePosition);
                _item.Body.MoveRotation(_slideRotation);
                if ((_slidePosition - target.position).sqrMagnitude < 1e-6f && Quaternion.Angle(_slideRotation, target.rotation) < 0.5f) { SeatPlug(); }
            }
            else if (_seat == Seat.Seated && !_settleReported)
            {
                float energy = RopeKineticEnergy();
                if (energy < t.SettleEnergy)
                {
                    _settleReported = true;
                    NetMetrics.Sample("ropeSettleSeconds", Time.time - _seatedAt);
                }
                else if (Time.time - _seatedAt > t.SettleWithinSeconds + 2f)
                {
                    _settleReported = true;
                    NetMetrics.Count("ropeUnsettled");
                    Debug.Log($"[Cable] outlet {Outlet} rope still moving {Time.time - _seatedAt:F1} s after plug-in (energy {energy:F3} J)");
                }
            }
        }

        private void SeatPlug()
        {
            CableTuning t = CableTuning.Instance;
            Pose target = _socketRef.SeatedPose;
            _item.Body.position = target.position;
            _item.Body.rotation = target.rotation;
            transform.SetPositionAndRotation(target.position, target.rotation);
            // the last rope joint goes from the segment to the socket's anchor point: nothing that moves is attached to the rope any more
            int n = _bodies.Length - 1;
            if (_joints[n] != null) { Destroy(_joints[n]); _joints[n] = null; }
            float length = t.RestLength / t.SegmentCount;
            _anchorJoint = _bodies[n - 1].gameObject.AddComponent<ConfigurableJoint>();
            ConfigureJoint(_anchorJoint, _socketRef.AnchorBody, length, t, false);
            _anchorJoint.anchor = new Vector3(0f, 0f, length * _lengthScale * 0.5f);
            _anchorJoint.connectedAnchor = Vector3.zero;
            // the anchor body is not rotated like the rope: its angular limits would whip the last segment into range
            _anchorJoint.angularXMotion = _anchorJoint.angularYMotion = _anchorJoint.angularZMotion = ConfigurableJointMotion.Free;
            _seat = Seat.Seated;
            _seatedAt = Time.time;
            _settleReported = false;
        }

        /// <summary>Host: undo everything plugging did to the rope (joint, collisions, extra length).</summary>
        private void LeaveSocket()
        {
            CableTuning t = CableTuning.Instance;
            int n = _bodies.Length - 1;
            if (_anchorJoint != null) { Destroy(_anchorJoint); _anchorJoint = null; }
            if (_seat == Seat.Seated && _joints[n] == null && _rbs != null)
            {
                _joints[n] = _bodies[n].gameObject.AddComponent<ConfigurableJoint>();
                ConfigureJoint(_joints[n], _rbs[n - 1], t.RestLength / t.SegmentCount, t, true);
            }
            _seat = Seat.None;
            foreach ((Collider rope, Collider other) in _socketIgnores)
            {
                if (rope != null && other != null) { Physics.IgnoreCollision(rope, other, false); }
            }
            _socketIgnores.Clear();
            SetLengthScale(1f);
        }

        /// <summary>The rope gets a little longer when the socket is nearly as far away as the rope is long, so it sags instead of hanging tight.</summary>
        private void SetLengthScale(float scale)
        {
            CableTuning t = CableTuning.Instance;
            _lengthScale = scale;
            _restLength = t.RestLength * scale;
            float length = t.RestLength / t.SegmentCount * scale;
            int n = _bodies.Length - 1;
            for (int i = 1; i <= n; i++)
            {
                if (_joints[i] == null) { continue; }
                if (i < n) { _joints[i].anchor = new Vector3(0f, 0f, -length * 0.5f); }
                _joints[i].connectedAnchor = new Vector3(0f, 0f, length * 0.5f);
            }
            if (_anchorJoint != null) { _anchorJoint.anchor = new Vector3(0f, 0f, length * 0.5f); }
        }

        /// <summary>The plug, the rope and the socket's wall must not fight over the same space.</summary>
        private void IgnoreAround(PowerSocket socket)
        {
            Vector3 point = socket.PlugPoint.position;
            foreach (Collider other in Physics.OverlapSphere(point, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                // only what the plug actually touches (the socket plate and the wall behind it): never the floor under it
                if (Vector3.Distance(other.ClosestPoint(point), point) > 0.3f) { continue; }
                if (other is CharacterController || other.GetComponentInParent<NetPlayer>() != null) { continue; }
                bool ours = other.GetComponentInParent<NetworkObject>() == socket.NetworkObject;
                if (!ours && other.attachedRigidbody != null) { continue; }   // walls and the socket only, not cans or other bodies
                foreach (Collider rope in _colliders)
                {
                    if (rope == null || rope == other) { continue; }
                    Physics.IgnoreCollision(rope, other, true);
                    _socketIgnores.Add((rope, other));
                }
            }
        }

        /// <summary>Host: total kinetic energy of the free rope segments (J). The settle check watches this after plug-in.</summary>
        public float RopeKineticEnergy()
        {
            float energy = 0f;
            if (_rbs == null) { return energy; }
            for (int i = 1; i < _rbs.Length - 1; i++)
            {
                if (_rbs[i] != null && !_rbs[i].isKinematic) { energy += 0.5f * _rbs[i].mass * _rbs[i].linearVelocity.sqrMagnitude; }
            }
            return energy;
        }

        /// <summary>Host: true once the plug is pinned in its socket.</summary>
        public bool PlugSeated => _seat == Seat.Seated;

        public bool HostPlugIn(PowerSocket socket)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (_model == null || _model.State != CableState.Held || socket.Occupied || socket.Closed) { return false; }
            if (!gen.Grid.Connect(Outlet, socket.Id)) { return false; }
            _item.HostForceRelease();
            _item.Body.isKinematic = true;
            _model.PlugIn(socket.Id);
            _socketRef = socket;
            socket.HostSetOccupied(true, this);

            CableTuning t = CableTuning.Instance;
            float straight = Vector3.Distance(gen.Outlets[Outlet].position, socket.AnchorPoint);
            float stretchAtPlugIn = ComputeStretch();
            _plugInAt = Time.time;
            NetMetrics.Sample("stretchAtPlugInPct", stretchAtPlugIn * 100f);
            NetMetrics.Count(straight * (1f + t.SlackFraction) <= t.RestLength * t.MaxSlackScale ? "socketReachable" : "socketOutOfReach");
            Debug.Log($"[Cable] outlet {Outlet} plug-in: socket {socket.Id} {straight:F1} m from the outlet (rope {t.RestLength:F1} m, {t.SlackFraction:P0} slack needs {straight * (1f + t.SlackFraction):F1} m, longest allowed {t.RestLength * t.MaxSlackScale:F1} m), rope stretch {stretchAtPlugIn:P0}");
            SetLengthScale(Mathf.Clamp(straight * (1f + t.SlackFraction) / t.RestLength, 1f, t.MaxSlackScale));
            IgnoreAround(socket);
            _seat = Seat.Sliding;
            _slidePosition = _item.Body.position;
            _slideRotation = _item.Body.rotation;

            PublishState();
            NetMetrics.Count("plugIns");
            Debug.Log($"[Cable] outlet {Outlet} plugged into socket {socket.Id}");
            return true;
        }

        /// <summary>Host: take the cable out of the world (plugged or not): the street is being reset between shifts.</summary>
        public void HostRemove()
        {
            if (!IsServer || !IsSpawned) { return; }
            if (_socketRef != null) { ReleaseSocket(); }
            _item.HostForceRelease();
            NetworkObject.Despawn(true);
        }

        /// <summary>Unplug into somebody's hands.</summary>
        public bool HostUnplug(int playerId)
        {
            if (_model == null || _model.State != CableState.Plugged) { return false; }
            ReleaseSocket();
            _model.Unplug();
            _item.Body.isKinematic = false;
            _item.HostGrab(playerId);
            PublishState();
            NetMetrics.Count("unplugs");
            Debug.Log($"[Cable] outlet {Outlet} unplugged by player {playerId}");
            return true;
        }

        private void ReleaseSocket()
        {
            if (_plugInAt > 0f)
            {
                NetMetrics.Sample("plugSeconds", Time.time - _plugInAt);
                Debug.Log($"[Cable] outlet {Outlet} stayed plugged {Time.time - _plugInAt:F1} s");
                _plugInAt = 0f;
            }
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen != null) { gen.Grid.Disconnect(Outlet); }
            if (_socketRef != null) { _socketRef.HostSetOccupied(false, null); }
            LeaveSocket();
            _socketRef = null;
        }

        /// <summary>Host: why the rope is over its limit right now (a log line and a metric per pop-out and snap).</summary>
        private string Cause(bool snap, ulong holder)
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Time.time < _testYankUntil) { return "yanked_test_hook"; }
#endif
            GeneratorNet g = GeneratorNet.Instance;
            float reach = g != null && g.Outlets != null ? Vector3.Distance(g.Outlets[Outlet].position, transform.position) : 0f;
            if (snap && reach > _restLength) { return $"holder{holder}_dragged_past_reach"; }   // a hit on the way does not change that (Prompt 16: two hits labelled snaps 15 and 16 m out)
            if (Time.time - _lastHitAt < 1f) { return "hit_by_" + (_lastHitRoot != null ? _lastHitRoot.name.Replace("(Clone)", "").Replace(' ', '-') : "gone"); }
            foreach (NetPlayer p in NetPlayer.ByClient.Values)
            {
                if (p == null || p.OwnerClientId == holder) { continue; }   // the holder's own hand is next to the rope by definition
                for (int i = 0; i < _bodies.Length; i += 2)
                {
                    if (Vector3.Distance(p.transform.position + Vector3.up * 0.5f, _bodies[i].position) < 0.8f) { return $"touched_by_player{p.OwnerClientId}"; }
                }
            }
            return snap ? "rope_stretched_in_reach" : "rope_stretched_alone";
        }

        private void NoteCause(string kind, string cause, string extra)
        {
            var key = new System.Text.StringBuilder();
            foreach (char ch in cause) { if (!char.IsDigit(ch)) { key.Append(ch); } }   // "holder3_dragged..." counts as "holder_dragged..."
            NetMetrics.Count(kind + "Cause_" + key);
            Debug.Log($"[Cable] outlet {Outlet} {kind} cause: {cause} ({extra})");
        }

        /// <summary>Collisions of the plug and the rope segments with other bodies (cans, players) feed the cause of the next pop-out or snap.</summary>
        public void NoteHit(Collision c)
        {
            if (!IsServer || c.impulse.sqrMagnitude < 0.25f) { return; }
            Collider o = c.collider;
            if (o == null || o.transform.IsChildOf(transform)) { return; }
            NetPlayer who = o.GetComponentInParent<NetPlayer>();
            if (who != null && _item.IsHeld && who.OwnerClientId == _item.HolderClientId) { return; }
            bool dynamic = c.rigidbody != null || who != null;
            if (!dynamic) { return; }
            _lastHitAt = Time.time;
            _lastHitRoot = o.transform.root;
        }

        private void OnCollisionEnter(Collision c) { NoteHit(c); }

        private void HostOnPoppedOut()
        {
            string cause = Cause(false, 0);
            NoteCause("popOut", cause, $"stretch {_stretch:P0}, plugged {Time.time - _plugInAt:F1} s");
            ReleaseSocket();
            _item.Body.isKinematic = false;
            _item.Body.AddForce((Vector3.up + UnityEngine.Random.insideUnitSphere * 0.3f) * 3f, ForceMode.VelocityChange);
            PublishState();
            NetMetrics.Count("popOuts");
            Debug.Log($"[Cable] outlet {Outlet} popped out of its socket (stretch {_stretch:P0}, {WorstGap()}, restLength {_restLength:F2} m)");
        }

        private void HostOnSnapped()
        {
            ulong holder = _item.HolderClientId;
            string cause = Cause(true, holder);
            NoteCause("snap", cause, $"stretch {_stretch:P0}, holder client {holder}");
            // the joint under the most strain breaks: the one whose neighbours are furthest apart
            int worst = 1;
            float worstGap = 0f;
            for (int i = 1; i < _bodies.Length; i++)
            {
                float gap = Vector3.Distance(_bodies[i].position, _bodies[i - 1].position);
                if (gap > worstGap) { worstGap = gap; worst = i; }
            }
            if (_joints[worst] != null) { Destroy(_joints[worst]); _joints[worst] = null; }
            _item.HostForceRelease();
            _item.ServerSetLocked(true);
            ReleaseSocket();
            _snapIndex.Value = worst;
            PublishState();
            NetMetrics.Count("snaps");
            Debug.Log($"[Cable] outlet {Outlet} SNAPPED at joint {worst} (stretch {_stretch:P0}, {WorstGap()})");
            if (Debug.isDebugBuild) { Debug.Log($"[Cable] outlet {Outlet} snap probe: {SnapProbe(worst, holder)}"); }
        }

        /// <summary>Development builds: the two bodies at the broken joint (where, how fast, what they touch) and the holder's hand, for the snap's cause.</summary>
        private string SnapProbe(int joint, ulong holder)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = Mathf.Max(0, joint - 1); i <= joint && i < _bodies.Length; i++)
            {
                Rigidbody rb = _bodies[i].GetComponent<Rigidbody>();
                sb.Append($"body {i} at {_bodies[i].position:F2} v {(rb != null ? rb.linearVelocity.magnitude : 0f):F1} touches [");
                foreach (Collider c in Physics.OverlapSphere(_bodies[i].position, 0.15f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c.transform.IsChildOf(transform) || c.transform.IsChildOf(_segmentRoot.transform)) { continue; }   // its own rope
                    sb.Append(c.transform.root.name.Replace("(Clone)", "")).Append('/').Append(c.name).Append(' ');
                }
                sb.Append("]; ");
            }
            if (NetPlayer.ByClient.TryGetValue(holder, out NetPlayer p) && p != null)
            {
                Vector3 hand = p.HandPoint(HoldStyle.OneHandRight).position;
                sb.Append($"holder {holder} at {p.transform.position:F2}, plug {Vector3.Distance(hand, _item.Body.position):F2} m from the hand, outlet {Vector3.Distance(GeneratorNet.Instance.Outlets[Outlet].position, hand):F1} m from the hand");
            }
            return sb.ToString();
        }

        // ---------- clients (and host display): orientation, hand rope ----------

        private void LateUpdate()
        {
            if (_bodies == null) { return; }
            int snap = _snapIndex.Value;
            if (!IsServer && _stream.HasData)
            {
                int n = _bodies.Length - 1;
                for (int i = 0; i < n; i++)
                {
                    Vector3 d = (i == snap - 1 && i > 0) ? _bodies[i].position - _bodies[i - 1].position : _bodies[i + 1].position - _bodies[i].position;
                    if (d.sqrMagnitude > 1e-6f) { _bodies[i].rotation = Quaternion.LookRotation(d); }
                }
                if (State == CableState.Plugged && PowerSocket.ById(_socket.Value) is PowerSocket s) { transform.rotation = s.SeatedPose.rotation; }
                else
                {
                    Vector3 d = _bodies[n].position - _bodies[n - 1].position;
                    if (d.sqrMagnitude > 1e-6f) { transform.rotation = Quaternion.LookRotation(d); }
                }
            }
            UpdateLook();
            RebuildTube();
        }

        /// <summary>The cable look: thickness and colour of its tier, tinted orange when warm, glowing red when hot, smoking and sparking just before it melts. All from the synced tier and heat.</summary>
        private void UpdateLook()
        {
            if (_tubeMaterial == null) { return; }
            CableTuning t = CableTuning.Instance;
            int tier = Mathf.Clamp(_tier.Value, 0, t.TierColors.Length - 1);
            if (tier != _shownTier)
            {
                _shownTier = tier;
                _tube = new CableTubeMesh(t.TubeSides, t.TubeRadius * t.TierRadius[Mathf.Clamp(tier, 0, t.TierRadius.Length - 1)], _tubeLongest);
                if (_item.VisualRoot != null && _item.VisualRoot.Find("PlugTier0") != null)
                {
                    // the plug models: one child per tier (white thin, orange, thick black); a copy in the hand is made from the visual, so it shows the same one
                    for (int i = 0; i < t.TierColors.Length; i++)
                    {
                        Transform art = _item.VisualRoot.Find("PlugTier" + i);
                        if (art != null && art.gameObject.activeSelf != (i == tier)) { art.gameObject.SetActive(i == tier); }
                    }
                }
                else if (_plugTierMaterials != null && tier < _plugTierMaterials.Length && _plugTierMaterials[tier] != null && _item.VisualRoot != null)
                {
                    foreach (Renderer r in _item.VisualRoot.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = _plugTierMaterials[tier]; }
                }
                _shownHeat = -1f;
            }
            float heat = Heat;
            if (Mathf.Approximately(heat, _shownHeat)) { return; }
            _shownHeat = heat;
            Color baseColor = t.TierColors[tier];
            Color warm = new Color(1f, 0.45f, 0.1f);
            Color hot = new Color(1f, 0.12f, 0.05f);
            float w = Mathf.InverseLerp(t.WarmHeat, t.GlowHeat, heat);
            float g = Mathf.InverseLerp(t.GlowHeat, t.MeltHeat, heat);
            Color color = Color.Lerp(Color.Lerp(baseColor, warm, w), hot, g);
            _tubeMaterial.SetColor("_BaseColor", color);
            _tubeMaterial.color = color;
            bool glowing = heat >= t.GlowHeat;
            // a cold cable still glows a little: playable cables must stand out from the street's dead overhead wires
            Color idle = Color.Lerp(baseColor, new Color(1f, 0.79f, 0.24f), 0.5f) * t.IdleGlow;
            if (glowing || t.IdleGlow > 0f) { _tubeMaterial.EnableKeyword("_EMISSION"); } else { _tubeMaterial.DisableKeyword("_EMISSION"); }
            _tubeMaterial.SetColor("_EmissionColor", glowing ? hot * (1f + 2.5f * g) : idle);
            if (heat >= t.SmokeHeat) { EnsureFx(); }
        }

        private void Update()
        {
            if (_snapSoundAt > 0f && Time.time >= _snapSoundAt)
            {
                _snapSoundAt = 0f;
                if (!_melted) { Sound?.Invoke(CableSound.Snap, transform.position); }   // a melt already made its pop
            }
            if (_smoke == null || _bodies == null) { return; }
            bool smoking = Heat >= CableTuning.Instance.SmokeHeat && State != CableState.Snapped;
            ParticleSystem.EmissionModule se = _smoke.emission, pe = _sparks.emission;
            se.rateOverTime = smoking ? 14f : 0f;
            pe.rateOverTime = smoking ? 18f : 0f;
            if (smoking)
            {
                // from the middle of the rope: the part that is hot
                Vector3 at = _bodies[_bodies.Length / 2].position + Vector3.up * 0.1f;
                _smoke.transform.position = at;
                _sparks.transform.position = at;
                if (!_smoke.isPlaying) { _smoke.Play(); _sparks.Play(); }
                if (Time.time > _nextCreak) { _nextCreak = Time.time + 2f; Sound?.Invoke(CableSound.Creak, at); }
            }
        }

        private float _nextCreak;

        /// <summary>
        /// One continuous tube: a Catmull-Rom spline through the rope points, from exactly the generator outlet to exactly the back of the plug
        /// (or of the holder's local copy while it is in their hand). A snapped cable is two tubes. Same code on the host and on clients.
        /// </summary>
        private void RebuildTube()
        {
            if (_tube == null || _bodies == null) { return; }
            _meshTimer.Restart();
            CableTuning t = CableTuning.Instance;
            int n = _bodies.Length - 1;
            GeneratorNet gen = GeneratorNet.Instance;
            Vector3 start = gen != null && gen.Outlets != null && Outlet >= 0 && Outlet < gen.Outlets.Length ? gen.Outlets[Outlet].position : _bodies[0].position;

            bool inHand = !IsServer && _item.HeldByLocalClient && _item.HeldCopy != null && _stream.HasData;
            Vector3 end;
            int lastBody = n - 1;
            if (inHand)
            {
                Transform copy = _item.HeldCopy.transform;
                end = copy.position - copy.forward * t.PlugBackOffset;
                lastBody = n - 4;          // the networked plug lags behind the hand: the cable ends at the hand's copy instead
            }
            else
            {
                end = transform.position - transform.forward * t.PlugBackOffset;
            }

            _tube.Clear();
            int snap = State == CableState.Snapped ? Mathf.Clamp(_snapIndex.Value, 1, n) : -1;
            _points.Clear();
            _points.Add(start);
            if (snap < 0)
            {
                int[] sent = _stream.SentIndices;
                int perInterval = t.SplineSubdivisions;
                if (!IsServer && sent != null && _stream.HasData)
                {
                    // a client only has the points the host sent (every 2nd one): the spline goes through exactly those
                    for (int k = 0; k < sent.Length; k++)
                    {
                        int body = sent[k];
                        if (body >= 1 && body <= lastBody && body < n) { _points.Add(_bodies[body].position); }
                    }
                    perInterval *= Mathf.Max(1, sent.Length > 1 ? sent[1] - sent[0] : 1);   // the intervals are longer: keep the same density
                }
                else
                {
                    for (int i = 1; i <= lastBody; i++) { _points.Add(_bodies[i].position); }
                }
                _points.Add(end);
                AddPiece(_points, perInterval);
            }
            else
            {
                for (int i = 1; i < snap; i++) { _points.Add(_bodies[i].position); }
                AddPiece(_points, t.SplineSubdivisions);
                _pieceB.Clear();
                for (int i = snap; i < n; i++) { _pieceB.Add(_bodies[i].position); }
                _pieceB.Add(end);
                AddPiece(_pieceB, t.SplineSubdivisions);
            }
            _tube.Apply(_mesh);
            if (++_tubeFrames > 120)   // the first frames include one-off JIT and page-in costs
            {
                double ms = _meshTimer.Elapsed.TotalMilliseconds;
                NetMetrics.Sample("cableMeshMs", ms);
                if (ms > 1.0) { NetMetrics.Count("cableMeshOver1ms"); }
            }
        }

        private void AddPiece(List<Vector3> points, int subdivisions)
        {
            if (points.Count < 2) { return; }
            CableSpline.Sample(points, subdivisions, _samples);
            _tube.AddTube(_samples);
        }
    }

    /// <summary>What a cable sounds like (no sounds in the project yet: <see cref="CableNet.Sound"/> is where audio plugs in).</summary>
    public enum CableSound : byte { Creak, Pop, PlugIn, PlugOut, PopOut, Snap, Sizzle }

    /// <summary>Forwards collisions of a rope segment to its cable (host diagnostics).</summary>
    public class CableContact : MonoBehaviour
    {
        public CableNet Owner;
        private void OnCollisionEnter(Collision c) { if (Owner != null) { Owner.NoteHit(c); } }
    }
}
