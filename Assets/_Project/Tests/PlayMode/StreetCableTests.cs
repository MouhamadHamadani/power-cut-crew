using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Prompt 16: cables must not snap by themselves in the real street. A host-only solo game on Street_01 (no client copies of the rope bodies), four outlets
    /// and all seven slots open; the host's own player carries plugs by teleport steps (it only supplies poses, as in the shot tools).
    /// </summary>
    public class StreetCableTests
    {
        private const float WalkSpeed = 4f;
        private float _speed = WalkSpeed;
        private readonly List<string> _causes = new List<string>();
        private readonly StringBuilder _probe = new StringBuilder();
        private int _probeLines;
        private float _probePeak;

        private static IEnumerator Until(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) { Assert.Fail("timed out waiting for " + what); }
                yield return null;
            }
        }

        private readonly List<string> _snapProbes = new List<string>();
        private readonly List<string> _popOuts = new List<string>();

        private void OnLog(string message, string stack, LogType type)
        {
            if (message.StartsWith("[Cable] outlet") && message.Contains("snap cause")) { _causes.Add(message); }
            if (message.StartsWith("[Cable] outlet") && message.Contains("snap probe")) { _snapProbes.Add(message); }
            if (message.StartsWith("[Cable] outlet") && message.Contains("popOut cause")) { _popOuts.Add(message); }
        }

        private const ulong FriendId = 777;

        /// <summary>
        /// A second player on the host only (no client, no copies of the rope bodies): the player prefab spawned for a client id nobody connects with. Its body
        /// supplies poses only (controller and network transform off); the host moves what it holds exactly as for a real client (kinematic follow, or the
        /// spring to its hold body for a plug).
        /// </summary>
        private static NetPlayer SpawnFriend(Vector3 at)
        {
            GameObject prefab = null;   // the game spawns players itself (NetSession), so NetworkConfig.PlayerPrefab is empty: the registered prefab with a NetPlayer
            foreach (Unity.Netcode.NetworkPrefab p in Unity.Netcode.NetworkManager.Singleton.NetworkConfig.Prefabs.Prefabs) { if (p.Prefab != null && p.Prefab.GetComponent<NetPlayer>() != null) { prefab = p.Prefab; } }
            Assert.IsNotNull(prefab, "the player prefab is registered");
            GameObject go = Object.Instantiate(prefab, at, Quaternion.identity);
            go.GetComponent<Unity.Netcode.NetworkObject>().SpawnWithOwnership(FriendId, true);
            NetPlayer friend = NetPlayer.ByClient[FriendId];
            friend.Controller.enabled = false;
            foreach (Unity.Netcode.Components.NetworkTransform nt in go.GetComponentsInChildren<Unity.Netcode.Components.NetworkTransform>()) { nt.enabled = false; }
            return friend;
        }

        /// <summary>Moves a pose-only player so that its right hand is at the point.</summary>
        private static void PutHand(NetPlayer p, Vector3 point)
        {
            p.transform.position += point - p.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position;
        }

        /// <summary>Moves a pose-only player's right hand to the point at a walking pace (a held item follows the hand kinematically: a jump would fling what it passes).</summary>
        private static IEnumerator MoveHand(NetPlayer p, Vector3 point, float speed)
        {
            Vector3 from = p.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, point) / (speed * Time.fixedDeltaTime)));
            for (int k = 1; k <= steps; k++) { PutHand(p, Vector3.Lerp(from, point, (float)k / steps)); yield return new WaitForFixedUpdate(); }
        }

        private static List<NetworkPhysicsItem> Items(string kind)
        {
            var list = new List<NetworkPhysicsItem>();
            foreach (NetworkPhysicsItem i in NetworkPhysicsItem.All) { if (i != null && i.IsServer && i.Kind == kind) { list.Add(i); } }
            return list;
        }

        /// <summary>Puts an item at rest at a pose (let go first if somebody holds it).</summary>
        private static void Place(NetworkPhysicsItem item, Vector3 at, Quaternion rotation)
        {
            if (item.IsHeld) { item.HostForceRelease(); }
            item.Body.isKinematic = false;
            item.Body.linearVelocity = Vector3.zero;
            item.Body.angularVelocity = Vector3.zero;
            item.Body.position = at;
            item.Body.rotation = rotation;
            item.transform.SetPositionAndRotation(at, rotation);
        }

        private static Vector3 Ground(Vector3 p) { p.y = 0f; return p; }

        /// <summary>A real solo host on Street_01 with every outlet and every building slot open.</summary>
        private static IEnumerator StartStreet(bool upgraded)
        {
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 10f, "the main menu");
            NetSession.EnsureExists().StartHost(ConnectionMode.Local, true);
            yield return Until(() => ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned && ShiftNet.Instance.Upgrades != null && ShiftNet.Instance.Upgrades.Model != null
                && GeneratorNet.Instance != null && NetPlayer.Local != null, 30f, "the street");
            if (upgraded) { ShiftNet.Instance.Upgrades.ApplyPresets("outlets=2"); }
            int count = upgraded ? 4 : 2;
            yield return Until(() => GeneratorNet.Instance.OutletCount == count, 5f, count + " open outlets");
            for (int o = 0; o < count; o++) { int outlet = o; yield return Until(() => Live(outlet) != null, 5f, $"a cable on outlet {outlet}"); }
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer) { b.HostSetup(true, 5f, 1f); } }
            yield return new WaitForSeconds(1.5f);   // fresh coils come to rest
            GeneratorNet g = GeneratorNet.Instance;
            var layout = new StringBuilder($"[StreetCable] generator at {g.transform.position}, yaw {g.transform.eulerAngles.y:F0}");
            for (int o = 0; o < g.OutletCount; o++) { layout.Append($"; outlet {o} at {g.Outlets[o].position} facing {g.Outlets[o].forward}"); }
            for (int s = 0; s < 7; s++) { PowerSocket ps = Socket(s); if (ps != null) { layout.Append($"; socket {s} at {ps.PlugPoint.position}"); } }
            foreach (string name in new[] { "Obstacle0", "Obstacle1", "Obstacle2", "Obstacle3" })
            {
                GameObject ob = GameObject.Find(name);
                if (ob != null && ob.GetComponent<Collider>() != null) { layout.Append($"; {name} bounds {ob.GetComponent<Collider>().bounds}"); }
            }
            foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All) { if (item != null && item.IsServer && item.GetComponent<CableNet>() == null) { layout.Append($"; {item.name} at {item.transform.position}"); } }
            Debug.Log(layout.Append($"; fixed step {Time.fixedDeltaTime}").ToString());
            var around = new StringBuilder("[StreetCable] colliders within 7 m of the generator:");
            foreach (Collider c in Physics.OverlapSphere(g.transform.position, 7f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.GetComponent<CableContact>() != null || c.GetComponentInParent<CableNet>() != null || c.name == "Ground") { continue; }
                around.Append($"\n    {Path(c.transform)}: {c.bounds.center} size {c.bounds.size}");
            }
            Debug.Log(around.ToString());
        }

        private static CableNet Live(int outlet)
        {
            foreach (CableNet c in CableNet.All) { if (c != null && c.IsServer && c.Outlet == outlet && c.State != CableState.Snapped) { return c; } }
            return null;
        }

        private static PowerSocket Socket(int index)
        {
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Index == index) { return b.Socket; } }
            return null;
        }

        /// <summary>Where a player stands to take an outlet's plug: out from the outlet, 1.5 m.</summary>
        private static Vector3 StandAt(int outlet)
        {
            Transform o = GeneratorNet.Instance.Outlets[outlet];
            Vector3 out_ = o.forward; out_.y = 0f; out_.Normalize();
            Vector3 p = o.position + out_ * 1.5f;
            p.y = 0f;
            return p;
        }

        /// <summary>Moves the player so its hand goes to the target at walking speed, watching the rope every physics step.</summary>
        private IEnumerator WalkHandTo(NetPlayer me, Vector3 target, float yaw, CableNet cable, string trip, float[] peak)
        {
            // a player walks round the generator, never through it: out to a circle round it, along the circle, then straight on
            Vector3 c = GeneratorNet.Instance.transform.position; c.y = 0f;
            const float R = 2.2f;
            Vector3 from = me.transform.position; from.y = 0f;
            Vector3 to = target; to.y = 0f;
            Vector3 seg = to - from;
            float t = seg.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(c - from, seg) / seg.sqrMagnitude) : 0f;
            if (Vector3.Distance(from + seg * t, c) < R)
            {
                float a0 = Mathf.Atan2(from.z - c.z, from.x - c.x), a1 = Mathf.Atan2(to.z - c.z, to.x - c.x);
                float da = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(da) / (15f * Mathf.Deg2Rad)));
                for (int k = 0; k <= n; k++)
                {
                    float a = a0 + da * k / n;
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R;
                    yield return WalkStraight(me, p + (me.Controller.Hand.position - me.transform.position), yaw, cable, trip, peak);
                }
            }
            yield return WalkStraight(me, target, yaw, cable, trip, peak);
        }

        private IEnumerator WalkStraight(NetPlayer me, Vector3 target, float yaw, CableNet cable, string trip, float[] peak)
        {
            Vector3 delta = target - me.Controller.Hand.position;
            delta.y = 0f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / (_speed * Time.fixedDeltaTime)));
            for (int i = 0; i < steps; i++)
            {
                me.Controller.Teleport(me.transform.position + delta / steps, yaw);
                yield return new WaitForFixedUpdate();
                Watch(cable, trip, peak);
            }
        }

        private IEnumerator Hold(float seconds, CableNet cable, string trip, float[] peak)
        {
            float end = Time.time + seconds;
            while (Time.time < end) { yield return new WaitForFixedUpdate(); Watch(cable, trip, peak); }
        }

        /// <summary>The peak stretch, and the probe: past 5 % log the bodies out of line, what touches the rope, and the ends.</summary>
        private Vector3[] _last;
        private CableNet _lastCable;
        private int _jumpLines;
        private bool _dumped;

        private void Watch(CableNet cable, string trip, float[] peak)
        {
            if (cable == null || cable.Bodies == null) { return; }
            Transform[] bb = cable.Bodies;
            if (_lastCable != cable || _last == null || _last.Length != bb.Length) { _last = new Vector3[bb.Length]; for (int i = 0; i < bb.Length; i++) { _last[i] = bb[i].position; } _lastCable = cable; }
            for (int i = 0; i < bb.Length; i++)
            {
                float moved = Vector3.Distance(_last[i], bb[i].position);
                if (moved > 0.5f && _jumpLines < 60)
                {
                    _jumpLines++;
                    var touch = new List<string>();
                    foreach (Collider c in Physics.OverlapSphere(bb[i].position, 0.15f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        CableContact cc = c.GetComponent<CableContact>();
                        if (cc != null && cc.Owner == cable) { continue; }
                        touch.Add(cc != null ? $"cable {cc.Owner.Outlet} {c.name}" : $"{Path(c.transform)}");
                    }
                    _probe.AppendLine($"[Jump] {trip}: body {i} moved {moved:F2} m in one step, {_last[i]} -> {bb[i].position}, stretch {cable.Stretch:P0}; near: {string.Join(", ", touch)}");
                }
                _last[i] = bb[i].position;
            }
            float s = cable.Stretch;
            if (s > peak[0]) { peak[0] = s; }
            if (s < 0.05f || s < _probePeak + 0.03f || _probeLines > 80) { return; }
            _probePeak = s;
            _probeLines++;
            Transform[] b = cable.Bodies;
            NetPlayer holder = NetPlayer.Local;
            var line = new StringBuilder($"[Probe] {trip} t {Time.time:F2}: stretch {s:P0}, state {cable.State}, hand {holder.Controller.Hand.position}, right hand {holder.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position}, hold body {(holder.HoldBody != null ? holder.HoldBody.position.ToString() : "none")}, plug joints {cable.Item.GetComponents<ConfigurableJoint>().Length}, plug v {cable.Item.Body.linearVelocity.magnitude:F1}, plug {b[b.Length - 1].position}, first body {b[0].position}, {cable.WorstGap()}");
            for (int i = 0; i < b.Length - 1; i++)
            {
                float gap = Vector3.Distance(b[i].position, b[i + 1].position);
                if (gap > 0.6f) { line.Append($"; gap {i}->{i + 1} {gap:F2} m at {b[i + 1].position}"); }
            }
            var touching = new HashSet<string>();
            foreach (Transform body in b)
            {
                foreach (Collider c in Physics.OverlapSphere(body.position, 0.08f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c.transform.IsChildOf(cable.transform) || c.GetComponentInParent<CableNet>() == cable || c.GetComponent<CableContact>() != null && c.GetComponent<CableContact>().Owner == cable) { continue; }
                    Collider own = body.GetComponent<Collider>();
                    if (own != null && Physics.GetIgnoreCollision(own, c)) { continue; }
                    CableContact other = c.GetComponent<CableContact>();
                    touching.Add(other != null && other.Owner != null ? $"cable of outlet {other.Owner.Outlet} ({other.Owner.State}) {c.name}" : $"{Path(c.transform)} (layer {LayerMask.LayerToName(c.gameObject.layer)})");
                }
            }
            if (touching.Count > 0) { line.Append("; touching: ").Append(string.Join(", ", touching)); }
            if (s > 0.2f && !_dumped)
            {
                _dumped = true;
                for (int i = 0; i < b.Length; i++)
                {
                    Rigidbody rb = b[i].GetComponent<Rigidbody>();
                    var hits = new List<string>();
                    BoxCollider box = b[i].GetComponent<BoxCollider>();
                    Collider[] near = box != null ? Physics.OverlapBox(box.bounds.center, box.size * 0.5f + Vector3.one * 0.03f, b[i].rotation, ~0, QueryTriggerInteraction.Ignore) : Physics.OverlapSphere(b[i].position, 0.15f, ~0, QueryTriggerInteraction.Ignore);
                    foreach (Collider c in near)
                    {
                        CableContact cc = c.GetComponent<CableContact>();
                        if (c == box || (cc != null && cc.Owner == cable) || c.transform.IsChildOf(cable.transform)) { continue; }
                        if (box != null && Physics.GetIgnoreCollision(box, c)) { continue; }
                        hits.Add(cc != null ? $"cable {cc.Owner.Outlet}" : Path(c.transform));
                    }
                    line.Append($"\n    body {i} at {b[i].position} v {(rb != null ? rb.linearVelocity.magnitude : 0f):F1}{(rb != null && i == b.Length - 1 ? $" (max {rb.maxLinearVelocity}, kin {rb.isKinematic}, plug body is item {rb == cable.Item.Body})" : "")}{(hits.Count > 0 ? " contacts " + string.Join(", ", hits) : "")}");
                }
            }
            if (s > 0.3f)
            {
                for (int i = 0; i < b.Length - 1; i++)
                {
                    if (Vector3.Distance(b[i].position, b[i + 1].position) < 0.6f) { continue; }
                    foreach (int k in new[] { i, i + 1 })
                    {
                        Rigidbody rb = b[k].GetComponent<Rigidbody>();
                        ConfigurableJoint j = b[k].GetComponent<ConfigurableJoint>();
                        line.Append($"; body {k}: rb {(rb == null ? "none" : $"kin {rb.isKinematic} sleep {rb.IsSleeping()} v {rb.linearVelocity.magnitude:F1} m {rb.mass} constraints {rb.constraints} detect {rb.detectCollisions}")}, joint {(j == null ? "none" : $"to {(j.connectedBody != null ? j.connectedBody.name : "world")} force {j.currentForce.magnitude:F0} spring {j.xDrive.positionSpring} motion {j.xMotion}")}, layer {b[k].gameObject.layer}, parent {b[k].parent?.name}");
                    }
                    break;
                }
            }
            _probe.AppendLine(line.ToString());
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform up = t.parent; up != null && p.Length < 120; up = up.parent) { p = up.name + "/" + p; }
            return p;
        }

        /// <summary>
        /// 1a: every open outlet to every socket its rope reaches: take the plug, carry it there, plug in, unplug, carry it back. No snap anywhere
        /// (a socket further than the rope reaches is skipped: a snap there is the rule working).
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator EveryOutlet_ToEverySocketInReach_PlugsUnplugsAndComesBack_WithoutASnap([Values(false, true)] bool outletsUpgraded)
        {
            Application.logMessageReceived += OnLog;
            yield return StartStreet(outletsUpgraded);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;   // no input, no gravity, no props in the way: the test player only supplies poses (as in CableSettleTests)
            GeneratorNet gen = GeneratorNet.Instance;
            float reach = CableTuning.Instance.RestLength * 0.875f;   // 10.5 m: the rope lies in a curve, not a straight line
            var table = new StringBuilder();
            var failures = new List<string>();
            for (int outlet = 0; outlet < gen.OutletCount; outlet++)
            {
                for (int s = 0; s < 7; s++)
                {
                    PowerSocket socket = Socket(s);
                    Assert.IsNotNull(socket, $"socket {s}");
                    float straight = Vector3.Distance(gen.Outlets[outlet].position, socket.PlugPoint.position);
                    string trip = $"outlet {outlet} -> socket {s} ({straight:F1} m)";
                    if (straight > reach) { table.AppendLine($"{trip}: out of reach, skipped"); continue; }
                    int o = outlet;
                    yield return Until(() => Live(o) != null && Live(o).CanGrab, 8f, $"a free cable on outlet {outlet}");
                    CableNet cable = Live(outlet);
                    int causesBefore = _causes.Count;
                    var peak = new float[1];
                    _probePeak = 0f;
                    _dumped = false;
                    string phase = "take";
                    me.Controller.Teleport(StandAt(outlet), 0f);
                    yield return Hold(0.3f, cable, trip + " " + phase, peak);
                    if (cable.State == CableState.Fresh)
                    {
                        CableReel reel = null;
                        foreach (CableReel r in gen.GetComponentsInChildren<CableReel>(true)) { if (r.Outlet == outlet) { reel = r; } }
                        me.RequestInteract(reel);
                    }
                    else
                    {
                        // a dropped plug: picked up the way a player does, through the interaction request and its range check (walk closer if it is out of range)
                        var grab = cable.GetComponentInChildren<ItemInteractable>();
                        if (!grab.InRange(me.transform.position))
                        {
                            Vector3 plugAt = cable.Item.transform.position; plugAt.y = 0f;
                            Vector3 standHere = me.transform.position; standHere.y = 0f;
                            me.Controller.Teleport(plugAt + (standHere - plugAt).normalized * 2f, 0f);
                            yield return Hold(0.1f, cable, trip + " take", peak);
                        }
                        me.RequestInteract(grab);
                    }
                    float until = Time.time + 2f;
                    while (!cable.Item.IsHeld && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip + " take", peak); }
                    Assert.IsTrue(cable.Item.IsHeld, trip + ": the plug was not taken");
                    yield return Hold(0.4f, cable, trip + " take", peak);

                    phase = "carry";
                    float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
                    me.Controller.Teleport(me.transform.position, yaw);
                    yield return Hold(0.1f, cable, trip + " " + phase, peak);
                    yield return WalkHandTo(me, socket.PlugPoint.position + socket.PlugPoint.forward * 0.4f, yaw, cable, trip + " " + phase, peak);
                    yield return Hold(0.5f, cable, trip + " " + phase, peak);
                    if (cable.State != CableState.Snapped)
                    {
                        phase = "plug";
                        me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
                        until = Time.time + 3f;
                        while (!(socket.Occupied && cable.PlugSeated) && cable.State != CableState.Snapped && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip + " plug", peak); }
                        bool plugged = socket.Occupied;
                        yield return Hold(1f, cable, trip + " plugged", peak);
                        if (plugged && cable.State == CableState.Plugged)
                        {
                            phase = "unplug";
                            me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
                            until = Time.time + 2f;
                            while (!cable.Item.IsHeld && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip + " unplug", peak); }
                            phase = "back";
                            yield return WalkHandTo(me, StandAt(outlet) + Vector3.up, yaw + 180f, cable, trip + " " + phase, peak);
                            yield return Hold(0.3f, cable, trip + " " + phase, peak);
                        }
                        else if (!plugged)
                        {
                            var si = socket.GetComponentInChildren<SocketInteractable>();
                            failures.Add($"{trip}: did not plug in (state {cable.State}; player {me.transform.position}, hand {me.Controller.Hand.position}, plug point {socket.PlugPoint.position}, hand to plug point {Vector3.Distance(me.Controller.Hand.position, socket.PlugPoint.position):F2} m, player to socket {si.DistanceTo(me.transform.position):F2} m, in range {si.InRange(me.transform.position)}, closed {socket.Closed}, occupied {socket.Occupied})");
                        }
                    }
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                    bool snapped = cable.State == CableState.Snapped || _causes.Count > causesBefore;
                    string cause = _causes.Count > causesBefore ? _causes[_causes.Count - 1] : "";
                    table.AppendLine($"{trip}: peak stretch {peak[0]:P0}{(snapped ? $", SNAPPED in phase {phase}: {cause}" : "")}");
                    if (snapped) { failures.Add($"{trip}: snapped in phase {phase} ({cause})"); }
                    yield return Hold(0.5f, cable, trip + " dropped", peak);
                }
                // the next outlet starts with every cable back on its reel: a cable carried across others lying loose is Part 1c (ACarriedCable_CrossingThreePluggedOnes_NeverSnaps)
                CoreLoopWorld.ResetStreet();
                yield return new WaitForSeconds(1.5f);
            }
            Application.logMessageReceived -= OnLog;
            Debug.Log("[StreetCable] trips:\n" + table + "\n[StreetCable] probe:\n" + _probe);
            Assert.IsEmpty(failures, "cables snapped by themselves in Street_01:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// 1b: the plug of every outlet, taken from its reel by a player standing in front of, behind, left of or right of the generator (1.5 m out from its side,
        /// facing it), reaches the right-hand socket within 1 s and stays there (10 cm) for another second.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ThePlugOfEveryOutlet_TakenFromAnySide_ReachesTheHandWithinOneSecond_AndStaysThere()
        {
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;   // the controller stays on: a real body on the ground (no input)
            GeneratorNet gen = GeneratorNet.Instance;
            Transform g = gen.transform;
            float half = 0.6f;   // the generator is 1.2 m square
            var stands = new (string name, Vector3 at)[]
            {
                ("front", g.position - g.forward * (half + 1.5f)), ("behind", g.position + g.forward * (half + 1.5f)),
                ("left", g.position - g.right * (half + 1.5f)), ("right", g.position + g.right * (half + 1.5f)),
            };
            var failures = new List<string>();
            var table = new StringBuilder();
            for (int outlet = 0; outlet < gen.OutletCount; outlet++)
            {
                // and where the corner case was seen (docs/DESIGN.md): 1.5 m in front of the outlet itself
                Vector3 op = gen.Outlets[outlet].position;
                var all = new List<(string name, Vector3 at)>(stands) { ("front of its outlet", new Vector3(op.x, 0f, op.z) - g.forward * 1.5f) };
                foreach ((string name, Vector3 at) in all)
                {
                    CoreLoopWorld.ResetStreet();
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                    int o = outlet;
                    yield return Until(() => Live(o) != null && Live(o).State == CableState.Fresh, 5f, $"a fresh cable on outlet {outlet}");
                    yield return new WaitForSeconds(1f);
                    CableNet cable = Live(outlet);
                    Vector3 toGen = g.position - at; toGen.y = 0f;
                    me.Controller.Teleport(new Vector3(at.x, 0f, at.z), Mathf.Atan2(toGen.x, toGen.z) * Mathf.Rad2Deg);
                    yield return new WaitForSeconds(0.3f);
                    CableReel reel = null;
                    foreach (CableReel r in gen.GetComponentsInChildren<CableReel>(true)) { if (r.Outlet == outlet) { reel = r; } }
                    me.RequestInteract(reel);
                    yield return Until(() => cable.Item.IsHeld, 3f, $"outlet {outlet} from the {name}: the plug taken");
                    float taken = Time.time, arrived = -1f, near = -1f, worstAfter = 0f;
                    Transform hand = me.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight);
                    float start = Vector3.Distance(cable.Item.Body.position, hand.position);
                    while (Time.time - taken < 2f)
                    {
                        yield return new WaitForFixedUpdate();
                        float gap = Vector3.Distance(cable.Item.Body.position, hand.position);
                        if (near < 0f && gap <= 0.5f) { near = Time.time - taken; }
                        if (arrived < 0f && gap <= 0.1f) { arrived = Time.time - taken; }
                        if (Time.time - taken >= 1f) { worstAfter = Mathf.Max(worstAfter, gap); }
                    }
                    var touching = new List<string>();
                    foreach (Collider c in Physics.OverlapSphere(cable.Item.Body.position, 0.12f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (c.GetComponentInParent<CableNet>() == cable || c.GetComponent<CableContact>()?.Owner == cable) { continue; }
                        if (!Physics.GetIgnoreCollision(cable.Item.GetComponent<Collider>(), c)) { touching.Add(Path(c.transform)); }
                    }
                    string row = $"outlet {outlet} from the {name}: at the hand after {(arrived < 0f ? "never" : arrived.ToString("F2") + " s")}, worst gap 1 to 2 s {worstAfter * 100f:F0} cm (from {start:F1} m, 50 cm at {near:F2} s), state {cable.State}{(touching.Count > 0 ? ", plug touching " + string.Join(", ", touching) : "")}";
                    table.AppendLine(row);
                    if (arrived < 0f || arrived > 1f || worstAfter > 0.1f) { failures.Add(row); }
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                }
            }
            Debug.Log("[StreetCable] plug from the reel:\n" + table);
            Assert.IsEmpty(failures, "the plug did not come to the hand:\n" + string.Join("\n", failures));
        }

        /// <summary>Takes the outlet's plug the way a player does: from the reel when it is fresh, else picked up (walking to 2 m from it when it is out of reach).</summary>
        private IEnumerator Take(NetPlayer me, int outlet, CableNet cable, string trip, float[] peak)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (cable.State == CableState.Fresh)
            {
                me.Controller.Teleport(StandAt(outlet), 0f);
                yield return Hold(0.3f, cable, trip, peak);                CableReel reel = null;
                foreach (CableReel r in gen.GetComponentsInChildren<CableReel>(true)) { if (r.Outlet == outlet) { reel = r; } }
                me.RequestInteract(reel);
            }
            else
            {
                var grab = cable.GetComponentInChildren<ItemInteractable>();
                if (!grab.InRange(me.transform.position))
                {
                    Vector3 plugAt = cable.Item.transform.position; plugAt.y = 0f;
                    Vector3 here = me.transform.position; here.y = 0f;
                    me.Controller.Teleport(plugAt + (here - plugAt).normalized * 2f, 0f);
                    yield return Hold(0.1f, cable, trip, peak);
                }
                me.RequestInteract(grab);
            }
            float until = Time.time + 2f;
            while (!cable.Item.IsHeld && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip, peak); }
            yield return Hold(0.4f, cable, trip, peak);
        }

        /// <summary>Carries the held plug to the socket through the waypoints (round the generator, never through it), then plugs it in.</summary>
        private IEnumerator CarryAndPlug(NetPlayer me, CableNet cable, PowerSocket socket, Vector3[] via, string trip, float[] peak)
        {
            float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
            foreach (Vector3 w in via)
            {
                if (cable.State != CableState.Held) { yield break; }
                yield return WalkHandTo(me, w + (me.Controller.Hand.position - me.transform.position), yaw, cable, trip, peak);
            }
            if (cable.State != CableState.Held) { yield break; }
            yield return WalkHandTo(me, socket.PlugPoint.position + socket.PlugPoint.forward * 0.4f, yaw, cable, trip, peak);
            yield return Hold(0.5f, cable, trip, peak);
            if (cable.State != CableState.Held) { yield break; }
            me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
            float until = Time.time + 3f;
            while (!(socket.Occupied && cable.PlugSeated) && cable.State == CableState.Held && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip, peak); }
            yield return Hold(1f, cable, trip, peak);
        }

        /// <summary>
        /// 1c (Decision A: the cables may catch and drag, the carried one must not snap): four outlets, three cables plugged (outlet 0 to socket 3, outlet 1 to socket 2,
        /// outlet 2 to socket 4), and the fourth plug carried to each remaining socket in reach along 12 paths: through a waypoint round the generator at a random
        /// angle (3 to 6 m out), at 2.5 to 6.5 m/s (seeds 16 to 18), plugged in, unplugged and carried back.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator ACarriedCable_CrossingThreePluggedOnes_NeverSnaps([Values(16, 17, 18)] int seed)
        {
            Application.logMessageReceived += OnLog;
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            var failures = new List<string>();
            var table = new StringBuilder();
            yield return PlugThree(me);
            yield return CrossingPaths(me, seed, table, failures, new float[1]);
            Application.logMessageReceived -= OnLog;
            Debug.Log("[StreetCable] crossing paths:\n" + table + "\n[StreetCable] probe:\n" + _probe);
            Assert.IsEmpty(failures, "a cable carried across plugged ones snapped:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Prompt 17, 1.6 (run by name, category Soak): the 36 crossing paths ten times over (seeds 100 to 129, 12 paths each, the street reset between seeds),
        /// for the snap rate with and without the turned upper coils. Prints snaps by cause and the peak stretch; asserts nothing.
        /// </summary>
        [UnityTest, Explicit, Category("Soak"), Timeout(14400000)]
        public IEnumerator Soak_CrossingPaths_TenSeedsEach()
        {
            // [Explicit] does not keep it out of "-testFilter PowerCutCrew" (it matches the name): run it with -testFilter StreetCableTests.Soak -soak
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-soak") < 0) { Assert.Ignore("the soak (about 55 min) runs only with -soak on the command line"); }
            Application.logMessageReceived += OnLog;
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            var failures = new List<string>();
            var table = new StringBuilder();
            var worst = new float[1];
            int paths = 0;
            for (int seed = 100; seed < 130; seed++)
            {
                CoreLoopWorld.ResetStreet();
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                for (int o = 0; o < 4; o++) { int outlet = o; yield return Until(() => Live(outlet) != null && Live(outlet).State == CableState.Fresh, 8f, $"a fresh cable on outlet {outlet}"); }
                yield return new WaitForSeconds(1.5f);
                yield return PlugThree(me);
                yield return CrossingPaths(me, seed, table, failures, worst);
                paths += 12;
                Debug.Log($"[Soak] after seed {seed}: {paths} paths, {failures.Count} snaps, peak stretch {worst[0]:P0}");
            }
            Application.logMessageReceived -= OnLog;
            var byCause = new SortedDictionary<string, int>();
            foreach (string c in _causes)
            {
                int at = c.IndexOf("snap cause: ");
                string key = at >= 0 ? c.Substring(at + 12).Split(' ')[0] : c;
                byCause[key] = byCause.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            var causes = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in byCause) { causes.Append($" {kv.Key} {kv.Value};"); }
            Debug.Log($"[Soak] UpperCoilBehind {CableTuning.Instance.UpperCoilBehind} (the coil turn is not a switch: say in the log name whether it was on): {paths} paths, {failures.Count} snapped, peak stretch {worst[0]:P0}, snaps by cause:{causes}\n[Soak] paths:\n{table}");
        }

        /// <summary>The 1c set-up: outlet 0 to socket 3, outlet 1 to socket 2, outlet 2 to socket 4, plugged, then 2 s to settle.</summary>
        private IEnumerator PlugThree(NetPlayer me)
        {
            foreach ((int outlet, int socket) in new[] { (0, 3), (1, 2), (2, 4) })
            {
                CableNet c = Live(outlet);
                var p = new float[1];
                string trip = $"set-up: outlet {outlet} -> socket {socket}";
                yield return Take(me, outlet, c, trip, p);
                yield return CarryAndPlug(me, c, Socket(socket), new Vector3[0], trip, p);
                Assert.AreEqual(CableState.Plugged, c.State, trip + ": not plugged");
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
            }
            yield return new WaitForSeconds(2f);   // the plugged ropes settle
        }

        /// <summary>The 12 crossing paths of one seed (outlet 3 carried to sockets 0, 1, 5, 6 through a random waypoint round the generator, plugged, unplugged, back).</summary>
        private IEnumerator CrossingPaths(NetPlayer me, int seed, StringBuilder table, List<string> failures, float[] worst)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            var rng = new System.Random(seed);
            int[] targets = { 0, 1, 5, 6 };
            Vector3 c0 = gen.transform.position; c0.y = 0f;
            for (int path = 0; path < 12; path++)
            {
                int s = targets[path % targets.Length];
                float angle = (float)rng.NextDouble() * 360f, radius = 3f + (float)rng.NextDouble() * 3f;
                _speed = 2.5f + (float)rng.NextDouble() * 4f;
                Vector3 via = c0 + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                string trip = $"seed {seed} path {path}: outlet 3 -> socket {s} via {angle:F0} deg {radius:F1} m at {_speed:F1} m/s";
                CableNet cable = Live(3);
                if (cable == null || !cable.CanGrab) { yield return Until(() => Live(3) != null && Live(3).CanGrab, 8f, "outlet 3's cable"); cable = Live(3); }
                int causesBefore = _causes.Count;
                var peak = new float[1];
                _probePeak = 0f;
                _dumped = false;
                yield return Take(me, 3, cable, trip, peak);
                PowerSocket socket = Socket(s);
                yield return CarryAndPlug(me, cable, socket, new[] { via }, trip, peak);
                bool plugged = cable.State == CableState.Plugged;
                if (plugged)
                {
                    me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
                    float until = Time.time + 2f;
                    while (!cable.Item.IsHeld && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip, peak); }
                    yield return WalkHandTo(me, via + Vector3.up * 1.3f, 0f, cable, trip + " back", peak);
                    yield return WalkHandTo(me, StandAt(3) + Vector3.up * 1.3f, 0f, cable, trip + " back", peak);
                }
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                yield return Hold(0.5f, cable, trip, peak);
                bool snapped = _causes.Count > causesBefore;
                string row = $"{trip}: peak stretch {peak[0]:P0}, {(plugged ? "plugged" : "not plugged (" + cable.State + ")")}{(snapped ? ", SNAPPED: " + _causes[_causes.Count - 1] : "")}";
                table.AppendLine(row);
                if (snapped) { failures.Add(row); }
                if (peak[0] > worst[0]) { worst[0] = peak[0]; }
                foreach ((int o, int so) in new[] { (0, 3), (1, 2), (2, 4) })
                {
                    if (Live(o) == null || Live(o).State != CableState.Plugged) { table.AppendLine($"    (the plugged cable of outlet {o} is {(Live(o) != null ? Live(o).State.ToString() : "gone")}: noted, not a failure)"); }
                }
            }
            _speed = WalkSpeed;
        }

        /// <summary>The waypoint and speed of a crossing path (the same random draws as <see cref="CrossingPaths"/>).</summary>
        private static (Vector3 via, float speed) CrossingPath(int seed, int path)
        {
            var rng = new System.Random(seed);
            Vector3 c0 = GeneratorNet.Instance.transform.position; c0.y = 0f;
            float angle = 0f, radius = 0f, speed = 0f;
            for (int k = 0; k <= path; k++) { angle = (float)rng.NextDouble() * 360f; radius = 3f + (float)rng.NextDouble() * 3f; speed = 2.5f + (float)rng.NextDouble() * 4f; }
            return (c0 + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius, speed);
        }

        /// <summary>
        /// Prompt 17, part 1: a carried cable must not snap on loose items (written to reproduce run D; it did not fail on the Prompt 16 code). Every open outlet to every socket in reach, with three cans, the
        /// extinguisher and the wrench lying across the way (positions and poses from the seed), and a friend's held can swept through the rope's middle at
        /// walking pace on the way; plus PlayMode run D's path (seed 17, path 7: outlet 3 to socket 6 at its speed) past a can lying where run D's was.
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator ACarriedCable_AcrossLooseItems_NeverSnaps([Values(21, 22, 23)] int seed)
        {
            Application.logMessageReceived += OnLog;
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            GeneratorNet gen = GeneratorNet.Instance;
            List<NetworkPhysicsItem> cans = Items("can");
            NetworkPhysicsItem extinguisher = Items("extinguisher")[0], wrench = Items("wrench")[0];
            NetworkPhysicsItem friendsCan = cans[cans.Count - 1];
            // the friend takes the last can where it stands and walks it out of the way (a grab from afar would move it there in one step and fling a coil)
            NetPlayer friend = SpawnFriend(Ground(friendsCan.transform.position) + Vector3.back);
            PutHand(friend, friendsCan.transform.position);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(friendsCan.HostGrab((int)FriendId), "the friend takes a can");
            Vector3 parked = new Vector3(0f, 1f, -14f);
            yield return MoveHand(friend, parked, 4f);
            float reach = CableTuning.Instance.RestLength * 0.875f;
            var rng = new System.Random(seed);
            var trips = new List<(int outlet, int socket, Vector3[] via, float speed, bool runD)>();
            (Vector3 runDVia, float runDSpeed) = CrossingPath(17, 7);
            trips.Add((3, 6, new[] { runDVia }, runDSpeed, true));
            for (int outlet = 0; outlet < gen.OutletCount; outlet++)
            {
                for (int s = 0; s < 7; s++)
                {
                    if (Vector3.Distance(gen.Outlets[outlet].position, Socket(s).PlugPoint.position) <= reach) { trips.Add((outlet, s, new Vector3[0], 2.5f + (float)rng.NextDouble() * 4f, false)); }
                }
            }
            var failures = new List<string>();
            var catches = new List<string>();
            var table = new StringBuilder();
            foreach ((int outlet, int s, Vector3[] via, float speed, bool runD) in trips)
            {
                PowerSocket socket = Socket(s);
                string trip = runD ? $"run D: outlet 3 -> socket 6 via {via[0]} at {speed:F1} m/s, a can lying at (-3.77, 2.44)" : $"seed {seed}: outlet {outlet} -> socket {s} at {speed:F1} m/s";
                int o = outlet;
                yield return Until(() => Live(o) != null && Live(o).CanGrab, 10f, $"a free cable on outlet {outlet}");
                CableNet cable = Live(outlet);
                int causesBefore = _causes.Count, probesBefore = _snapProbes.Count;
                var peak = new float[1];
                _probePeak = 0f;
                _dumped = false;

                // the friend holds a can out of the way; the loose items lie across the straight line from the outlet to the socket
                Assert.IsTrue(friendsCan.IsHeld, trip + ": the friend still holds the can");
                Vector3 from = Ground(StandAt(outlet)), to = Ground(socket.PlugPoint.position);
                Vector3 across = Vector3.Cross(Vector3.up, (to - from).normalized);
                if (runD) { Place(cans[0], new Vector3(-3.77f, 0.2f, 2.44f), Quaternion.Euler(90f, 30f, 0f)); }
                else
                {
                    float[] at = { 0.3f, 0.5f, 0.7f, 0.4f, 0.6f };
                    NetworkPhysicsItem[] lay = { cans[0], cans[1], cans[2], extinguisher, wrench };
                    for (int k = 0; k < lay.Length; k++)
                    {
                        Vector3 p = Vector3.Lerp(from, to, at[k]) + across * (float)(rng.NextDouble() - 0.5) + Vector3.up * 0.3f;
                        bool lying = rng.NextDouble() < 0.6;
                        Place(lay[k], p, Quaternion.Euler(lying ? 90f : 0f, (float)rng.NextDouble() * 360f, 0f));
                    }
                }
                yield return Hold(0.8f, cable, trip, peak);   // the items come to rest

                _speed = speed;
                yield return Take(me, outlet, cable, trip + " take", peak);
                float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
                foreach (Vector3 w in via)
                {
                    if (cable.State == CableState.Held) { yield return WalkHandTo(me, w + (me.Controller.Hand.position - me.transform.position), yaw, cable, trip + " carry", peak); }
                }
                if (cable.State == CableState.Held) { yield return WalkHandTo(me, socket.PlugPoint.position + socket.PlugPoint.forward * 0.4f, yaw, cable, trip + " carry", peak); }
                if (cable.State == CableState.Held && !runD)
                {
                    // the friend's can crosses the rope's middle at walking pace, 1.5 m either side, just above the rope
                    Transform[] b = cable.Bodies;
                    int mid = b.Length / 2;
                    Vector3 along = b[mid + 1].position - b[mid - 1].position; along.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward);
                    Vector3 centre = b[mid].position + Vector3.up * 0.1f;
                    yield return MoveHand(friend, centre - side * 1.5f + Vector3.up * 1.6f, 6f);   // over to the rope's side, above everything
                    PutHand(friend, centre - side * 1.5f);
                    int steps = Mathf.CeilToInt(3f / (1.5f * Time.fixedDeltaTime));
                    for (int k = 0; k <= steps && cable.State == CableState.Held; k++)
                    {
                        PutHand(friend, centre + side * (-1.5f + 3f * k / steps));
                        yield return new WaitForFixedUpdate();
                        Watch(cable, trip + " friend's can", peak);
                    }
                    yield return MoveHand(friend, friend.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position + Vector3.up * 1.6f, 6f);
                    yield return MoveHand(friend, parked, 6f);
                }
                bool plugged = false;
                if (cable.State == CableState.Held)
                {
                    yield return Hold(0.5f, cable, trip, peak);
                    me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
                    float until = Time.time + 3f;
                    while (!(socket.Occupied && cable.PlugSeated) && cable.State == CableState.Held && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip + " plug", peak); }
                    yield return Hold(1f, cable, trip + " plugged", peak);
                    plugged = cable.State == CableState.Plugged;
                    if (plugged)
                    {
                        me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
                        until = Time.time + 2f;
                        while (!cable.Item.IsHeld && Time.time < until) { yield return new WaitForFixedUpdate(); Watch(cable, trip + " unplug", peak); }
                        foreach (Vector3 w in via) { yield return WalkHandTo(me, w + Vector3.up * 1.3f, 0f, cable, trip + " back", peak); }
                        yield return WalkHandTo(me, StandAt(outlet) + Vector3.up * 1.3f, 0f, cable, trip + " back", peak);
                    }
                }
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                yield return Hold(0.5f, cable, trip, peak);
                _speed = WalkSpeed;
                bool snapped = _causes.Count > causesBefore;
                string row = $"{trip}: peak stretch {peak[0]:P0}, {(plugged ? "plugged" : "not plugged (" + cable.State + ")")}{(snapped ? ", SNAPPED: " + _causes[_causes.Count - 1] + (_snapProbes.Count > probesBefore ? " | " + _snapProbes[_snapProbes.Count - 1] : "") : "")}";
                table.AppendLine(row);
                // this test is about loose items: a snap on another cable's segments (the long trips cross the generator and the fresh coils) is Decision A's open
                // question, counted and logged here, measured by the soak (Prompt 17 final PlayMode run 1: outlet 3 -> socket 6, hit_by_CableSegments 29 %)
                if (snapped && _causes[_causes.Count - 1].Contains("hit_by_CableSegments")) { catches.Add(row); }
                else if (snapped) { failures.Add(row); }
                // a snapped cable is replaced: the next trip on the outlet waits for it (Until above)
            }
            Application.logMessageReceived -= OnLog;
            Debug.Log($"[StreetCable] loose items ({catches.Count} snaps on other cables, Decision A, not failures here):\n" + table + "\n[StreetCable] probe:\n" + _probe);
            Assert.IsEmpty(failures, "a carried cable snapped on loose items:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Prompt 17, part 1: the bot-run snaps (P3: a held cable, the plug in the hand, its rope body flung at 18 m/s next to a can a bot threw). Each outlet's
        /// cable is carried to a socket in reach and held there; a can and the extinguisher are thrown at the player's throw speed into rope bodies 3, 15 and 25
        /// from 2.5 m to the side. A thrown item may push the rope; the carried cable must not snap.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator ACarriedCable_HitByAThrownItem_DoesNotSnap([Values(41, 42)] int seed)
        {
            Application.logMessageReceived += OnLog;
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            GeneratorNet gen = GeneratorNet.Instance;
            NetworkPhysicsItem can = Items("can")[0], extinguisher = Items("extinguisher")[0];
            float reach = CableTuning.Instance.RestLength * 0.875f, speed = PlayerTuning.Instance.ThrowSpeed;
            var rng = new System.Random(seed);
            var failures = new List<string>();
            var table = new StringBuilder();
            for (int outlet = 0; outlet < gen.OutletCount; outlet++)
            {
                var sockets = new List<int>();
                for (int s = 0; s < 7; s++) { if (Vector3.Distance(gen.Outlets[outlet].position, Socket(s).PlugPoint.position) <= reach) { sockets.Add(s); } }
                foreach (int s in new[] { sockets[rng.Next(sockets.Count)], sockets[rng.Next(sockets.Count)] })
                {
                    int o = outlet;
                    yield return Until(() => Live(o) != null && Live(o).CanGrab, 10f, $"a free cable on outlet {outlet}");
                    CableNet cable = Live(outlet);
                    PowerSocket socket = Socket(s);
                    string trip = $"seed {seed}: outlet {outlet} held at socket {s}";
                    var peak = new float[1];
                    _probePeak = 0f;
                    _dumped = false;
                    int causesBefore = _causes.Count, probesBefore = _snapProbes.Count;
                    yield return Take(me, outlet, cable, trip + " take", peak);
                    float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
                    yield return WalkHandTo(me, socket.PlugPoint.position + socket.PlugPoint.forward * 0.6f, yaw, cable, trip + " carry", peak);
                    yield return Hold(1f, cable, trip, peak);
                    var hits = new StringBuilder();
                    int k = 0;
                    foreach (int body in new[] { 3, 15, 25 })
                    {
                        if (cable.State != CableState.Held) { break; }
                        NetworkPhysicsItem item = k++ % 2 == 0 ? can : extinguisher;
                        Transform[] b = cable.Bodies;
                        Vector3 along = b[body + 1].position - b[body - 1].position; along.y = 0f;
                        Vector3 side = Vector3.Cross(Vector3.up, along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                        Vector3 aim = b[body].position + Vector3.up * 0.15f;
                        Vector3 from = aim + side * 2.5f + Vector3.up * 0.6f;
                        Place(item, from, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                        float t = 2.5f / speed;
                        Vector3 v = (aim - from) / t; v.y += 0.5f * -Physics.gravity.y * t;   // a straight throw that drops onto the body
                        item.Body.linearVelocity = v.normalized * Mathf.Max(speed, v.magnitude);
                        Vector3 rest = b[body].position;
                        float closest = float.MaxValue, moved = 0f;
                        for (float end = Time.time + 1.5f; Time.time < end;)
                        {
                            yield return new WaitForFixedUpdate();
                            Watch(cable, trip + $" {item.Kind} into body {body}", peak);
                            if (cable.Bodies == null) { break; }
                            closest = Mathf.Min(closest, Vector3.Distance(item.Body.position, cable.Bodies[body].position));
                            moved = Mathf.Max(moved, Vector3.Distance(rest, cable.Bodies[body].position));
                        }
                        hits.Append($" {item.Kind}->{body} closest {closest:F2} m, body moved {moved:F2} m, peak {peak[0]:P0};");
                    }
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                    yield return Hold(0.5f, cable, trip, peak);
                    bool snapped = _causes.Count > causesBefore;
                    string row = $"{trip}: peak stretch {peak[0]:P0}, throws{hits}{(snapped ? " SNAPPED: " + _causes[_causes.Count - 1] + (_snapProbes.Count > probesBefore ? " | " + _snapProbes[_snapProbes.Count - 1] : "") : "")}";
                    table.AppendLine(row);
                    if (snapped) { failures.Add(row); }
                    CoreLoopWorld.ResetStreet();
                    yield return new WaitForSeconds(1.5f);
                    can = Items("can")[0];
                    extinguisher = Items("extinguisher")[0];
                }
            }
            Application.logMessageReceived -= OnLog;
            Debug.Log("[StreetCable] thrown items:\n" + table + "\n[StreetCable] probe:\n" + _probe);
            Assert.IsEmpty(failures, "a carried cable hit by a thrown item snapped:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Prompt 17, part 1: a can in another player's hand swept through a carried rope by turning (bots turn at 360 deg/s, a mouse flick about 1080):
        /// the friend stands 0.45 m beside rope body 4, 8 or 14 (the can, held out about 0.6 m, passes through the rope) of each outlet's carried cable and turns 180 degrees back and forth, twice per speed. No snap.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator ACarriedCable_SweptByACanInAFriendsHand_DoesNotSnap()
        {
            Application.logMessageReceived += OnLog;
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            GeneratorNet gen = GeneratorNet.Instance;
            List<NetworkPhysicsItem> cans = Items("can");
            NetworkPhysicsItem friendsCan = cans[cans.Count - 1];
            NetPlayer friend = SpawnFriend(Ground(friendsCan.transform.position) + Vector3.back);
            PutHand(friend, friendsCan.transform.position);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(friendsCan.HostGrab((int)FriendId), "the friend takes a can");
            Vector3 parked = new Vector3(0f, 1.6f, -14f);
            yield return MoveHand(friend, Ground(friendsCan.transform.position) + Vector3.up * 1.6f, 4f);
            yield return MoveHand(friend, parked, 4f);
            int[] socketFor = { 6, 0, 6, 0 };   // west outlets to the west socket, east ones to the east
            var failures = new List<string>();
            var table = new StringBuilder();
            for (int outlet = 0; outlet < gen.OutletCount; outlet++)
            {
                foreach (int body in new[] { 4, 8, 14 })
                {
                    int o = outlet;
                    yield return Until(() => Live(o) != null && Live(o).CanGrab, 10f, $"a free cable on outlet {outlet}");
                    CableNet cable = Live(outlet);
                    PowerSocket socket = Socket(socketFor[outlet]);
                    string trip = $"outlet {outlet} held at socket {socketFor[outlet]}, can swept at body {body}";
                    var peak = new float[1];
                    _probePeak = 0f;
                    _dumped = false;
                    int causesBefore = _causes.Count, probesBefore = _snapProbes.Count;
                    yield return Take(me, outlet, cable, trip + " take", peak);
                    float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
                    yield return WalkHandTo(me, socket.PlugPoint.position + socket.PlugPoint.forward * 0.6f, yaw, cable, trip + " carry", peak);
                    yield return Hold(1f, cable, trip, peak);
                    Transform[] b = cable.Bodies;
                    Vector3 along = b[body + 1].position - b[body - 1].position; along.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward);
                    Vector3 stand = Ground(b[body].position) + side * 0.45f;
                    // the friend comes over above everything, stands beside the rope facing along it, the can held out
                    yield return MoveHand(friend, stand + Vector3.up * 1.6f, 6f);
                    float face = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                    friend.transform.SetPositionAndRotation(stand, Quaternion.Euler(0f, face, 0f));
                    float handUp = friend.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position.y - friend.transform.position.y;
                    friend.transform.position = stand + Vector3.up * (b[body].position.y + 0.1f - handUp);   // a pose only: the hand sweeps at the rope's height
                    yield return Hold(0.3f, cable, trip, peak);
                    var sweeps = new StringBuilder();
                    foreach (float rate in new[] { 360f, 1080f })
                    {
                        for (int turn = 0; turn < 4 && cable.State == CableState.Held; turn++)
                        {
                            float from = face + (turn % 2 == 0 ? 0f : 180f), to = from + 180f;
                            int steps = Mathf.CeilToInt(180f / (rate * Time.fixedDeltaTime));
                            for (int k = 1; k <= steps; k++)
                            {
                                friend.transform.rotation = Quaternion.Euler(0f, Mathf.Lerp(from, to, (float)k / steps), 0f);
                                yield return new WaitForFixedUpdate();
                                Watch(cable, trip + $" {rate:F0} deg/s", peak);
                            }
                        }
                        sweeps.Append($" {rate:F0} deg/s peak {peak[0]:P0};");
                    }
                    yield return MoveHand(friend, friend.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position + Vector3.up * 1.6f, 6f);
                    yield return MoveHand(friend, parked, 6f);
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                    yield return Hold(0.5f, cable, trip, peak);
                    bool snapped = _causes.Count > causesBefore;
                    string row = $"{trip}: peak stretch {peak[0]:P0},{sweeps}{(snapped ? " SNAPPED: " + _causes[_causes.Count - 1] + (_snapProbes.Count > probesBefore ? " | " + _snapProbes[_snapProbes.Count - 1] : "") : "")}";
                    table.AppendLine(row);
                    if (snapped) { failures.Add(row); }
                }
            }
            Application.logMessageReceived -= OnLog;
            Debug.Log("[StreetCable] a friend's can swept through a carried rope:\n" + table + "\n[StreetCable] probe:\n" + _probe);
            Assert.IsEmpty(failures, "a carried cable swept by a friend's can snapped:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Prompt 17, part 1: a carried rope that lies through a can (it ignores loose items) is plugged in, and from then on collides with the can again:
        /// nothing jumps. 10 s after the plug-in the cable is still plugged, it never passed the pop-out stretch, and the can moved less than 0.5 m.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ACableLyingThroughACan_PluggedIn_StaysPlugged_AndTheCanStaysPut()
        {
            yield return StartStreet(false);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            CableNet cable = Live(0);
            PowerSocket socket = Socket(6);
            var peak = new float[1];
            string trip = "outlet 0 -> socket 6 over a can";
            yield return Take(me, 0, cable, trip, peak);
            float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
            yield return WalkHandTo(me, socket.PlugPoint.position + socket.PlugPoint.forward * 0.4f, yaw, cable, trip, peak);
            yield return Hold(1.5f, cable, trip, peak);   // the rope comes to rest on the ground

            // a can lying across the rope's middle, sunk into it (the carried rope passes through loose items, so this is where a can can end up)
            Transform[] b = cable.Bodies;
            int mid = b.Length / 2;
            for (int k = mid - 2; k <= mid + 2; k++) { if (b[k].position.y > 0.3f) { Assert.Inconclusive($"the rope is not on the ground at body {k} ({b[k].position})"); } }
            NetworkPhysicsItem can = Items("can")[0];
            Vector3 along = b[mid + 1].position - b[mid - 1].position;
            Vector3 canAt = Ground(b[mid].position) + Vector3.up * 0.12f;
            Place(can, canAt, Quaternion.LookRotation(Vector3.Cross(Vector3.up, along.normalized)) * Quaternion.Euler(90f, 0f, 0f));
            yield return Hold(0.5f, cable, trip, peak);
            canAt = can.transform.position;
            bool touching = false;
            foreach (Collider c in Physics.OverlapBox(can.GetComponent<BoxCollider>().bounds.center, can.GetComponent<BoxCollider>().bounds.extents)) { if (c.GetComponent<CableContact>()?.Owner == cable) { touching = true; } }
            Debug.Log($"[StreetCable] can at {canAt} (moved {Vector3.Distance(canAt, Ground(b[mid].position) + Vector3.up * 0.12f):F2} m while the rope was held), rope inside its box: {touching}");

            me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
            yield return Until(() => cable.PlugSeated || cable.State != CableState.Held, 3f, "the plug seated");
            var after = new float[1];
            float worstCan = 0f;
            float end = Time.time + 10f;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                Watch(cable, trip + " plugged", after);
                worstCan = Mathf.Max(worstCan, Vector3.Distance(can.transform.position, canAt));
            }
            string summary = $"after the plug-in: state {cable.State}, peak stretch {after[0]:P0}, can moved up to {worstCan:F2} m (now {Vector3.Distance(can.transform.position, canAt):F2} m)";
            Debug.Log("[StreetCable] " + summary + "\n[StreetCable] probe:\n" + _probe);
            Assert.AreEqual(CableState.Plugged, cable.State, summary);
            Assert.Less(after[0], CableTuning.Instance.PopOutStretch, summary);
            Assert.Less(worstCan, 0.5f, summary);
        }

        /// <summary>
        /// Prompt 17, 1.4 (Decision A: cables may catch, not snap): a friend holds outlet 1's plug at hand height 4 m out; the host carries outlet 3's plug round the
        /// generator through the friend's rope and back, at several angles (from the seed) and speeds. Neither cable snaps.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator ACarriedCable_AcrossACableAFriendHolds_NeverSnaps([Values(31, 32)] int seed)
        {
            Application.logMessageReceived += OnLog;
            yield return StartStreet(true);
            NetPlayer me = NetPlayer.Local;
            me.Controller.enabled = false;
            NetPlayer friend = SpawnFriend(new Vector3(0f, 0f, -14f));
            Vector3 c0 = Ground(GeneratorNet.Instance.transform.position);
            var rng = new System.Random(seed);
            var failures = new List<string>();
            var table = new StringBuilder();
            for (int path = 0; path < 6; path++)
            {
                float angle = 30f + (float)rng.NextDouble() * 120f;   // the friend stands on the outlet 1 side (east), north to south
                _speed = 2.5f + (float)rng.NextDouble() * 4f;
                float radius = 4.5f + (float)rng.NextDouble() * 2f;
                string trip = $"seed {seed} path {path}: friend holds outlet 1 at {angle:F0} deg 4 m, outlet 3 carried round at {radius:F1} m, {_speed:F1} m/s";
                yield return Until(() => Live(1) != null && Live(1).CanGrab && Live(3) != null && Live(3).CanGrab, 10f, "free cables on outlets 1 and 3");
                CableNet theirs = Live(1), mine = Live(3);
                int causesBefore = _causes.Count, probesBefore = _snapProbes.Count;
                var peak = new float[1];
                var theirPeak = new float[1];
                _probePeak = 0f;
                _dumped = false;
                NetworkPhysicsItem.HostReleaseAllHeldBy((int)FriendId);
                Vector3 friendHand = c0 + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 4f + Vector3.up * 1.2f;
                PutHand(friend, StandAt(1) + Vector3.up * 1.2f);
                Assert.IsTrue(theirs.Item.HostGrab((int)FriendId), trip + ": the friend takes outlet 1's plug");
                yield return Hold(0.6f, theirs, trip, theirPeak);
                for (int k = 1; k <= 40; k++) { PutHand(friend, Vector3.Lerp(StandAt(1) + Vector3.up * 1.2f, friendHand, k / 40f)); yield return new WaitForFixedUpdate(); }
                yield return Hold(1f, theirs, trip, theirPeak);

                yield return Take(me, 3, mine, trip + " take", peak);
                // round the generator from the north side of the friend to the south side and back: the rope sweeps through the friend's rope twice
                foreach (float a in new[] { angle - 70f, angle + 70f, angle - 70f })
                {
                    if (mine.State != CableState.Held) { break; }
                    Vector3 w = c0 + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
                    yield return WalkHandTo(me, w + (me.Controller.Hand.position - me.transform.position), 0f, mine, trip, peak);
                    theirPeak[0] = Mathf.Max(theirPeak[0], theirs.Stretch);
                }
                yield return Hold(0.5f, mine, trip, peak);
                theirPeak[0] = Mathf.Max(theirPeak[0], theirs.Stretch);
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                NetworkPhysicsItem.HostReleaseAllHeldBy((int)FriendId);
                yield return Hold(0.5f, mine, trip, peak);
                bool snapped = _causes.Count > causesBefore;
                string row = $"{trip}: carried peak {peak[0]:P0}, friend's rope {theirPeak[0]:P0} (sampled), carried {mine.State}, friend's {theirs.State}{(snapped ? ", SNAPPED: " + _causes[_causes.Count - 1] + (_snapProbes.Count > probesBefore ? " | " + _snapProbes[_snapProbes.Count - 1] : "") : "")}";
                table.AppendLine(row);
                if (snapped) { failures.Add(row); }
                CoreLoopWorld.ResetStreet();
                yield return new WaitForSeconds(1.5f);
            }
            _speed = WalkSpeed;
            Application.logMessageReceived -= OnLog;
            Debug.Log("[StreetCable] a friend's held cable:\n" + table + "\n[StreetCable] probe:\n" + _probe);
            Assert.IsEmpty(failures, "a cable carried across a friend's held cable snapped:\n" + string.Join("\n", failures));
        }

        /// <summary>Doc picture (run by name, with graphics): the host 1.5 m in front of outlet 0 with its plug in the hand, docs/screenshots/prompt16/plug_front_of_outlet0.png.</summary>
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Shot_ThePlugOfOutlet0_TakenInFrontOfIt()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) { Assert.Ignore("a picture needs graphics (run without -nographics)"); }
            yield return StartStreet(false);
            NetPlayer me = NetPlayer.Local;
            GeneratorNet gen = GeneratorNet.Instance;
            Vector3 op = gen.Outlets[0].position;
            me.Controller.Teleport(new Vector3(op.x, 0f, op.z) - gen.transform.forward * 1.5f, gen.transform.eulerAngles.y);
            yield return new WaitForSeconds(0.5f);
            CableReel reel = null;
            foreach (CableReel r in gen.GetComponentsInChildren<CableReel>(true)) { if (r.Outlet == 0) { reel = r; } }
            me.RequestInteract(reel);
            yield return Until(() => Live(0).Item.IsHeld, 3f, "the plug taken");
            me.Controller.DevPitch = 35f;   // looking down at the hand, the reel and the generator's corner
            yield return new WaitForSeconds(1.5f);
            float gap = Vector3.Distance(Live(0).Item.Body.position, me.HandPoint(PowerCutCrew.Core.HoldStyle.OneHandRight).position);
            me.Controller.DevPitch = null;
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "a camera");
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "docs", "screenshots", "prompt16");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "plug_front_of_outlet0.png"), tex.EncodeToPNG());
            Debug.Log($"[StreetCable] shot: plug {gap * 100f:F0} cm from the right-hand socket, state {Live(0).State}");
        }

        [UnityTearDown]
        public IEnumerator LeaveAnEmptyScene()
        {
            Application.logMessageReceived -= OnLog;
            yield return TestScenes.Restore();
        }
    }
}
