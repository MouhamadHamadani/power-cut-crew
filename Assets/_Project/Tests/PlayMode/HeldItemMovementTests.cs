#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Core;
using PowerCutCrew.Fuel;
using PowerCutCrew.Hazards;
using PowerCutCrew.Net;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Prompt 14b: nothing a player holds may block that player. These tests keep the real <see cref="PlayerController"/> on (the Net* fixtures switch it off):
    /// a scripted input walks it for a fixed time, and the distance walked with the item is compared with the distance walked without it.
    /// In one process every network manager shares one physics world, so the walker ignores everything that belongs to another manager (the copies that
    /// would live on other machines); what the walker's own manager has (its own item copy, the held copy, the other players' bodies) is the real thing.
    /// </summary>
    public class HeldItemMovementTests : NetcodeIntegrationTest
    {
        /// <summary>Walked distance with the item must be at least this share of the distance without it (no carry slow-down exists in PlayerTuning).</summary>
        public const float MinShare = 0.95f;
        private const float WalkSeconds = 0.8f;
        private const float SettleSeconds = 0.45f;

        /// <summary>
        /// About three times a case's normal length (Prompt 17, 2.2; measured in the Prompt 17 baseline run, Dec 10, 2026): a walking matrix takes 61 s, or 122 s when it
        /// is the first of the fixture and also measures the baselines; a release case 13 to 14 s, the two-player walk 7 s. A hang now fails with the last step in
        /// the log (<see cref="OnTearDown"/>) instead of stalling the run for 30 minutes.
        /// </summary>
        private const int MatrixTimeoutMs = 400000, ReleaseTimeoutMs = 60000;

        private NetPrefabCatalog _net;
        private BreakdownCatalog _breakdowns;
        private HazardCatalog _hazards;
        private CoreLoopCatalog _loop;
        private GameObject _registry;
        private GameObject _ground;
        private bool _ignoreOtherBodies;
        private readonly HashSet<long> _ignored = new HashSet<long>();

        protected override int NumberOfClients => 1;
        private NetworkManager Client => m_ClientNetworkManagers[0];

        private sealed class ScriptedInput : IPlayerInput
        {
            public Vector2 Move;
            public bool Sprint, InteractHeld;
            public PlayerFrame Read(PlayerController player, float deltaTime) => new PlayerFrame { Move = Move, Sprint = Sprint, InteractHeld = InteractHeld };
        }

        private static readonly (string name, Vector2 move)[] Directions =
        {
            ("forward", new Vector2(0f, 1f)), ("back", new Vector2(0f, -1f)), ("left", new Vector2(-1f, 0f)), ("right", new Vector2(1f, 0f)),
            ("forward-left", new Vector2(-1f, 1f)), ("forward-right", new Vector2(1f, 1f)), ("back-left", new Vector2(-1f, -1f)), ("back-right", new Vector2(1f, -1f)),
        };
        private static readonly (string name, float pitch)[] Pitches = { ("level", 0f), ("down60", 60f), ("up60", -60f) };

        // distances without an item, per role / direction / speed / pitch (they do not depend on the item)
        private static readonly Dictionary<string, float> Baseline = new Dictionary<string, float>();

        protected override void OnServerAndClientsCreated()
        {
            _net = AssetDatabase.LoadAssetAtPath<NetPrefabCatalog>("Assets/_Project/Config/NetPrefabCatalog.asset");
            _breakdowns = Resources.Load<BreakdownCatalog>("BreakdownCatalog");
            _hazards = Resources.Load<HazardCatalog>("HazardCatalog");
            _loop = Resources.Load<CoreLoopCatalog>("CoreLoopCatalog");
            var all = new List<NetworkManager> { m_ServerNetworkManager };
            all.AddRange(m_ClientNetworkManagers);
            foreach (NetworkManager nm in all)
            {
                nm.AddNetworkPrefab(_net.Player.gameObject);
                nm.AddNetworkPrefab(_net.Can.gameObject);
                nm.AddNetworkPrefab(_breakdowns.Wrench.gameObject);
                nm.AddNetworkPrefab(_breakdowns.Belt.gameObject);
                nm.AddNetworkPrefab(_hazards.Extinguisher.gameObject);
                nm.AddNetworkPrefab(_loop.Generator.gameObject);
                nm.AddNetworkPrefab(_loop.Cable.gameObject);
            }
            NetworkPhysicsItem.ResetStatics();
            PlayerController.BlockerPaths.Clear();
            _registry = new GameObject("HoldRegistry");
            _registry.AddComponent<HoldRegistry>();
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.transform.localScale = new Vector3(400f, 1f, 400f);
        }

        /// <summary>Where the test is (a case that hits its <c>Timeout</c> fails with this in the log instead of a silent half-hour stall; Prompt 17, 2.2).</summary>
        private static string _step = "";
        private static float _stepAt;
        private static void Step(string what) { _step = what; _stepAt = Time.realtimeSinceStartup; }

        protected override IEnumerator OnTearDown()
        {
            Debug.Log($"[HeldItemMovement] {TestContext.CurrentContext.Test.Name} ended {TestContext.CurrentContext.Result.Outcome.Status}; last step: {_step} ({Time.realtimeSinceStartup - _stepAt:F0} s before the tear-down)");
            if (m_ServerNetworkManager != null && m_ServerNetworkManager.IsListening)
            {
                foreach (NetworkObject spawned in new List<NetworkObject>(m_ServerNetworkManager.SpawnManager.SpawnedObjectsList))
                {
                    if (spawned != null && spawned.IsSpawned && !spawned.IsPlayerObject) { spawned.Despawn(true); }
                }
            }
            yield return null;
            NetworkPhysicsItem.ResetStatics();
            _ignored.Clear();
            if (_ground != null) { Object.Destroy(_ground); }
            if (_registry != null) { Object.Destroy(_registry); }
            yield return base.OnTearDown();
        }

        // ---------- helpers ----------

        private NetPlayer PlayerOf(NetworkManager nm)
        {
            foreach (NetPlayer p in Object.FindObjectsByType<NetPlayer>(FindObjectsSortMode.None)) { if (p.NetworkManager == nm && p.IsOwner) { return p; } }
            return null;
        }

        private static NetworkObject Mirror(NetworkManager nm, NetworkObject hostObject) =>
            nm.SpawnManager.SpawnedObjects.TryGetValue(hostObject.NetworkObjectId, out NetworkObject o) ? o : null;

        /// <summary>Spawns the player owned by this manager and puts a scripted input on its real controller.</summary>
        private IEnumerator SpawnWalker(NetworkManager nm, ScriptedInput input, System.Action<NetPlayer> done)
        {
            Step($"spawn the player of client {nm.LocalClientId}");
            SpawnObject(_net.Player.gameObject, nm);
            yield return WaitForConditionOrTimeOut(() => PlayerOf(nm) != null && NetPlayer.ByClient.ContainsKey(nm.LocalClientId));
            AssertOnTimeout("the player did not spawn");
            NetPlayer p = PlayerOf(nm);
            p.Controller.SetOwner(true, input);
            Assert.IsTrue(p.Controller.enabled, "the real PlayerController is on");
            done(p);
        }

        /// <summary>The walker's controller must not meet what lives on other machines (other network managers): ignore those colliders.</summary>
        private void Isolate(NetPlayer walker)
        {
            CharacterController cc = walker.GetComponent<CharacterController>();
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c == cc) { continue; }
                NetworkObject no = c.GetComponentInParent<NetworkObject>();
                // two-player test: the players' own bodies are not under test (their contact is a designed push), only what they hold
                if (_ignoreOtherBodies && no != null && no.IsPlayerObject && no.OwnerClientId != walker.OwnerClientId)
                {
                    long bodyKey = ((long)cc.GetInstanceID() << 32) ^ (uint)c.GetInstanceID();
                    if (_ignored.Add(bodyKey)) { Physics.IgnoreCollision(cc, c); }
                    continue;
                }
                if (no == null || no.NetworkManager == walker.NetworkManager) { continue; }
                long key = ((long)cc.GetInstanceID() << 32) ^ (uint)c.GetInstanceID();
                if (_ignored.Add(key)) { Physics.IgnoreCollision(cc, c); }
            }
        }

        /// <summary>
        /// Every item instance ignores what lives on other machines (other network managers, the holder's ghost copy): in one process they share one physics world
        /// and a client's kinematic copies would shove the host's can, which cannot happen in a real game (see CableSettleTests).
        /// </summary>
        private void IsolateItems()
        {
            Collider[] all = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (NetworkPhysicsItem item in new List<NetworkPhysicsItem>(NetworkPhysicsItem.All))
            {
                foreach (Collider mine in item.GetComponentsInChildren<Collider>(true))
                {
                    foreach (Collider c in all)
                    {
                        if (c == mine) { continue; }
                        NetworkObject no = c.GetComponentInParent<NetworkObject>();
                        bool foreign = no != null ? no.NetworkManager != item.NetworkManager : c.transform.root.name == "HeldCopy";
                        long key = ((long)mine.GetInstanceID() << 32) ^ (uint)c.GetInstanceID();
                        if (foreign && _ignored.Add(key)) { Physics.IgnoreCollision(mine, c); }
                    }
                }
            }
        }

        /// <summary>A jump of the owner: the other machines' copies of the player jump too (no interpolated sweep through whoever stands between).</summary>
        private static void Place(NetPlayer p, Vector3 position, float yaw)
        {
            p.Controller.Teleport(position, yaw);
            var nt = p.GetComponent<NetworkTransform>();
            if (nt != null && nt.CanCommitToTransform) { nt.Teleport(position, Quaternion.Euler(0f, yaw, 0f), nt.transform.localScale); }
        }

        private static void PlaceWalker(NetPlayer p, Vector3 position, float yaw, ScriptedInput input)
        {
            input.Move = Vector2.zero;
            p.Controller.DevPitch = 0f;
            Place(p, position, yaw);
        }

        private IEnumerator Walk(NetPlayer p, ScriptedInput input, Vector3 start, float yaw, Vector2 move, bool sprint, float pitch, System.Action<float> done, System.Action tick = null)
        {
            Step($"walk client {p.NetworkManager.LocalClientId} move {move} sprint {sprint} pitch {pitch}");
            PlaceWalker(p, start, yaw, input);
            p.Controller.DevPitch = pitch;
            Isolate(p);
            float settle = Time.time + SettleSeconds;
            while (Time.time < settle) { tick?.Invoke(); yield return null; }
            Isolate(p);
            Vector3 from = p.transform.position;
            input.Move = move;
            input.Sprint = sprint;
            float began = Time.time, end = began + WalkSeconds;
            while (Time.time < end) { tick?.Invoke(); yield return null; }
            float walked = Time.time - began;
            input.Move = Vector2.zero;
            input.Sprint = false;
            Vector3 d = p.transform.position - from;
            d.y = 0f;
            // the distance per WalkSeconds of time actually walked: the loop stops on the first frame past the end, so one slow frame (a hitch) used to add up to
            // speed x frame time to the distance (a sprint baseline once read 5.62 m instead of 5.31 m and failed every host case at 93 %); this compares speeds
            done(d.magnitude * WalkSeconds / Mathf.Max(0.0001f, walked));
        }

        private static string Key(string role, string dir, bool sprint, string pitch) => $"{role}|{dir}|{(sprint ? "sprint" : "walk")}|{pitch}";

        private IEnumerator MeasureBaseline(NetPlayer p, ScriptedInput input, string role)
        {
            foreach (var d in Directions)
            {
                foreach (bool sprint in new[] { false, true })
                {
                    foreach (var pitch in Pitches)
                    {
                        string key = Key(role, d.name, sprint, pitch.name);
                        if (Baseline.ContainsKey(key)) { continue; }
                        float dist = 0f;
                        yield return Walk(p, input, new Vector3(0f, 0f, 0f), 0f, d.move, sprint, pitch.pitch, x => dist = x);
                        Baseline[key] = dist;
                    }
                }
            }
        }

        /// <summary>Walks every direction / speed / pitch while holding the item and reports every case below <see cref="MinShare"/>.</summary>
        private IEnumerator MeasureWithItem(NetPlayer p, ScriptedInput input, string role, string label, StringBuilder table, List<string> failures, System.Action tick = null)
        {
            foreach (var d in Directions)
            {
                foreach (bool sprint in new[] { false, true })
                {
                    foreach (var pitch in Pitches)
                    {
                        float dist = 0f;
                        PlayerController.BlockerPaths.Clear();
                        yield return Walk(p, input, Vector3.zero, 0f, d.move, sprint, pitch.pitch, x => dist = x, tick);
                        float baseline = Baseline[Key(role, d.name, sprint, pitch.name)];
                        float share = baseline > 0.001f ? dist / baseline : 1f;
                        string row = $"{label} {role} {d.name} {(sprint ? "sprint" : "walk")} {pitch.name}: {dist:F2} m of {baseline:F2} m ({share * 100f:F0} %)";
                        string blockers = PlayerController.BlockerPaths.Count > 0 ? " blocked by " + string.Join("; ", PlayerController.BlockerPaths) : "";
                        table.AppendLine(row + blockers);
                        if (share < MinShare) { failures.Add(row + blockers); }
                    }
                }
            }
        }

        private IEnumerator GrabItem(NetPlayer p, GameObject prefab, string kind, System.Action<NetworkObject> done)
        {
            NetworkObject hostItem = NetworkObject.InstantiateAndSpawn(prefab, m_ServerNetworkManager, position: p.transform.position + new Vector3(0f, 0.5f, 1.5f), rotation: Quaternion.identity);
            NetworkManager nm = p.NetworkManager;
            Vector3 spawnedAt = hostItem.transform.position;
            Step($"wait for the {kind} to spawn on client {nm.LocalClientId}");
            yield return WaitForConditionOrTimeOut(() => { IsolateItems(); return Mirror(nm, hostItem) != null; });
            IsolateItems();
            AssertOnTimeout(kind + " did not spawn on the walker's machine");
            Place(p, p.transform.position, 0f);
            yield return new WaitForSeconds(0.3f);
            NetworkObject mine = Mirror(nm, hostItem);
            var item = mine.GetComponent<NetworkPhysicsItem>();
            Assert.AreEqual(kind, item.Kind);
            p.RequestInteract(mine.GetComponentInChildren<Interactable>());
            Step($"wait for the {kind} grab of client {nm.LocalClientId}");
            yield return WaitForConditionOrTimeOut(() => item.HolderClientId == nm.LocalClientId);
            AssertOnTimeout($"{kind} was not picked up through the interaction path (player at {p.transform.position}, host copy of the player at {NetPlayer.ByClient[nm.LocalClientId].transform.position}, item spawned at {spawnedAt} now at {hostItem.transform.position}, holder {item.HolderClientId}, holds anything {NetworkPhysicsItem.PlayerHoldsAnything((int)nm.LocalClientId)})");
            yield return new WaitForSeconds(0.4f);
            done(hostItem);
        }

        private IEnumerator Matrix(GameObject prefab, string kind, bool onHost, float fuel = -1f, bool pour = false)
        {
            string role = onHost ? "host" : "client";
            NetworkManager nm = onHost ? m_ServerNetworkManager : Client;
            var input = new ScriptedInput();
            NetPlayer walker = null;
            yield return SpawnWalker(nm, input, p => walker = p);
            yield return MeasureBaseline(walker, input, role);
            NetworkObject hostItem = null;
            Place(walker, Vector3.zero, 0f);
            yield return GrabItem(walker, prefab, kind, o => hostItem = o);
            if (fuel >= 0f) { hostItem.GetComponent<FuelCan>().HostSet(fuel); }
            var table = new StringBuilder();
            var failures = new List<string>();
            System.Action tick = null;
            if (pour)
            {
                // a pouring can is held with both hands: the host's pour state drives it every frame, as the pour button would
                var can = hostItem.GetComponent<FuelCan>();
                tick = () => can.HostPouring(PourTarget.Tank);
                float until = Time.time + 8f;
                var seen = Mirror(nm, hostItem).GetComponent<NetworkPhysicsItem>();
                while (Time.time < until && seen.CurrentHoldStyle != HoldStyle.TwoHand) { tick(); yield return null; }
                Assert.AreEqual(HoldStyle.TwoHand, seen.CurrentHoldStyle, "the pouring can is two-handed");
            }
            yield return MeasureWithItem(walker, input, role, kind + (pour ? " pouring" : fuel > 0f ? " full" : ""), table, failures, tick);
            Debug.Log("[Move] walked distances:\n" + table);
            Assert.IsEmpty(failures, $"holding the {kind} on the {role} blocked walking in {failures.Count} case(s):\n" + string.Join("\n", failures));
        }


        // ---------- two players: what one holds never blocks the other ----------

        private IEnumerator LineWalk(NetPlayer p, ScriptedInput input, Vector3 origin, System.Action<float> done)
        {
            // along x through the spot where the other player's item is held (1 m in front of them), passing the player's side
            yield return Walk(p, input, origin + new Vector3(-4f, 0f, 1.1f), 90f, new Vector2(0f, 1f), false, 0f, done);
        }

        [UnityTest, Timeout(ReleaseTimeoutMs)]
        public IEnumerator APlayerWalksThroughAndAround_AnotherPlayersHeldItem_AndTheOtherWayRound()
        {
            var inB = new ScriptedInput();
            var inA = new ScriptedInput();
            NetPlayer b = null, a = null;
            yield return SpawnWalker(m_ServerNetworkManager, inB, p => b = p);   // B: the host's player
            yield return SpawnWalker(Client, inA, p => a = p);                    // A: the client's player (the local player of this process)
            _ignoreOtherBodies = true;
            Vector3 originA = new Vector3(0f, 0f, 0f), originB = new Vector3(0f, 0f, 0f);
            // B stands far away at first; baselines: each walks the line past a bare player
            Place(b, originB + new Vector3(0f, 0f, 20f), 0f);
            Place(a, originA, 0f);
            float baseB = 0f;
            Isolate(a); Isolate(b);
            yield return Walk(b, inB, originA + new Vector3(-4f, 0f, 1.1f), 90f, new Vector2(0f, 1f), false, 0f, d => baseB = d);
            // A holds the can, standing still; B walks the line through the can and around A
            NetworkObject can = null;
            yield return GrabItem(a, _net.Can.gameObject, "can", o => can = o);
            Place(a, originA, 0f);
            yield return new WaitForSeconds(0.4f);
            float withCan = 0f;
            Isolate(a); Isolate(b);
            yield return LineWalk(b, inB, originA, d => withCan = d);
            Assert.GreaterOrEqual(withCan, baseB * MinShare, $"B was blocked by A's held can: {withCan:F2} m of {baseB:F2} m (blocked by {string.Join("; ", PlayerController.BlockerPaths)})");
            // the other way round: B holds a wrench, A (still holding the can) walks the line through it
            Place(a, new Vector3(60f, 0f, 30f), 0f);   // A (and the can in A's hands) steps out of the way
            yield return new WaitForSeconds(0.4f);
            Place(b, originB, 0f);
            yield return GrabItem(b, _breakdowns.Wrench.gameObject, "wrench", o => { });
            Place(b, originB, 0f);
            yield return new WaitForSeconds(0.4f);
            Isolate(a); Isolate(b);
            yield return Walk(a, inA, originB + new Vector3(-4f, 0f, 1.1f), 90f, new Vector2(0f, 1f), false, 0f, d => withCan = d);
            Assert.GreaterOrEqual(withCan, baseB * MinShare, $"A was blocked by B's held wrench: {withCan:F2} m (blocked by {string.Join("; ", PlayerController.BlockerPaths)})");
        }


        // ---------- after letting go: normal movement, and the item is a world object again ----------

        private IEnumerator ReleaseCase(bool onHost, bool throwIt)
        {
            string role = onHost ? "host" : "client";
            NetworkManager nm = onHost ? m_ServerNetworkManager : Client;
            var input = new ScriptedInput();
            NetPlayer p = null;
            yield return SpawnWalker(nm, input, x => p = x);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0f, 1.5f, 9f);
            wall.transform.localScale = new Vector3(10f, 3f, 0.5f);
            try
            {
                var dirs = new[] { Directions[0], Directions[1], Directions[2], Directions[3] };
                var baseline = new float[4];
                Place(p, Vector3.zero, 0f);
                for (int i = 0; i < 4; i++) { int k = i; yield return Walk(p, input, Vector3.zero, 0f, dirs[i].move, false, 0f, d => baseline[k] = d); }
                NetworkObject hostItem = null;
                Place(p, Vector3.zero, 0f);
                yield return GrabItem(p, _net.Can.gameObject, "can", o => hostItem = o);
                Rigidbody body = hostItem.GetComponent<NetworkPhysicsItem>().Body;
                IsolateItems();
                if (throwIt) { p.RequestThrow(Vector3.forward + Vector3.up * 0.15f); } else { p.RequestDrop(); }
                yield return WaitForConditionOrTimeOut(() => !hostItem.GetComponent<NetworkPhysicsItem>().IsHeld);
                AssertOnTimeout("the item was not released");
                float still = 0f, end = Time.time + 8f;
                while (Time.time < end && still < 0.6f) { IsolateItems(); still = body.linearVelocity.sqrMagnitude < 0.01f ? still + Time.deltaTime : 0f; yield return null; }
                Assert.GreaterOrEqual(still, 0.6f, $"the {(throwIt ? "thrown" : "dropped")} can never came to rest (v {body.linearVelocity.magnitude:F2})");
                Vector3 at = body.position;
                Assert.That(at.y, Is.InRange(-0.05f, 1.0f), "the can is on the ground, not through it");
                if (throwIt) { Assert.Less(at.z, 8.7f, "a thrown can stops at the wall (still collides with the world)"); Assert.Greater(at.z, 2f, "a thrown can flies away"); }
                // normal movement away from it, on the same machine
                for (int i = 1; i < 4; i++)
                {
                    float dist = 0f;
                    PlayerController.BlockerPaths.Clear();
                    yield return Walk(p, input, Vector3.zero, 0f, dirs[i].move, false, 0f, d => dist = d);
                    Assert.GreaterOrEqual(dist, baseline[i] * MinShare, $"{role}: {dirs[i].name} after {(throwIt ? "throwing" : "dropping")}: {dist:F2} m of {baseline[i]:F2} m (blocked by {string.Join("; ", PlayerController.BlockerPaths)})");
                }
                // pick it up again, and walk forward with it
                Place(p, at - new Vector3(0f, at.y, 1.2f), 0f);
                yield return new WaitForSeconds(0.4f);
                var item = Mirror(nm, hostItem).GetComponent<NetworkPhysicsItem>();
                p.RequestInteract(item.GetComponentInChildren<Interactable>());
                yield return WaitForConditionOrTimeOut(() => item.HolderClientId == nm.LocalClientId);
                AssertOnTimeout("the released can could not be picked up again");
                float again = 0f;
                yield return Walk(p, input, Vector3.zero, 0f, dirs[0].move, false, 0f, d => again = d);
                Assert.GreaterOrEqual(again, baseline[0] * MinShare, $"{role}: forward with the can picked up again: {again:F2} m of {baseline[0]:F2} m");
            }
            finally { Object.Destroy(wall); }
        }

        [UnityTest, Timeout(ReleaseTimeoutMs)] public IEnumerator Drop_Host() { yield return ReleaseCase(true, false); }
        [UnityTest, Timeout(ReleaseTimeoutMs)] public IEnumerator Drop_Client() { yield return ReleaseCase(false, false); }
        [UnityTest, Timeout(ReleaseTimeoutMs)] public IEnumerator Throw_Host() { yield return ReleaseCase(true, true); }
        [UnityTest, Timeout(ReleaseTimeoutMs)] public IEnumerator Throw_Client() { yield return ReleaseCase(false, true); }

        // ---------- the matrix: every item kind, host and client ----------

        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator EmptyCan_Host() { yield return Matrix(_net.Can.gameObject, "can", true, 0f); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator EmptyCan_Client() { yield return Matrix(_net.Can.gameObject, "can", false, 0f); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator FullCan_Host() { yield return Matrix(_net.Can.gameObject, "can", true, 20f); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator FullCan_Client() { yield return Matrix(_net.Can.gameObject, "can", false, 20f); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator PouringCan_Host() { yield return Matrix(_net.Can.gameObject, "can", true, 20f, pour: true); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator PouringCan_Client() { yield return Matrix(_net.Can.gameObject, "can", false, 20f, pour: true); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator Wrench_Host() { yield return Matrix(_breakdowns.Wrench.gameObject, "wrench", true); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator Wrench_Client() { yield return Matrix(_breakdowns.Wrench.gameObject, "wrench", false); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator Extinguisher_Host() { yield return Matrix(_hazards.Extinguisher.gameObject, "extinguisher", true); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator Extinguisher_Client() { yield return Matrix(_hazards.Extinguisher.gameObject, "extinguisher", false); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator SpareBelt_Host() { yield return Matrix(_breakdowns.Belt.gameObject, "belt", true); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator SpareBelt_Client() { yield return Matrix(_breakdowns.Belt.gameObject, "belt", false); }

        // ---------- the plug: taken from a generator reel, carried away on its rope ----------

        private IEnumerator PlugCase(bool onHost)
        {
            string role = onHost ? "host" : "client";
            NetworkManager nm = onHost ? m_ServerNetworkManager : Client;
            var input = new ScriptedInput();
            NetPlayer walker = null;
            yield return SpawnWalker(nm, input, p => walker = p);
            yield return MeasureBaseline(walker, input, role);
            // a generator off to the side (the baselines were measured without it), its first reel, the rope trailing behind the walker
            Vector3 genAt = new Vector3(-9f, 0f, 6f);
            NetworkObject generator = NetworkObject.InstantiateAndSpawn(_loop.Generator.gameObject, m_ServerNetworkManager, position: genAt, rotation: Quaternion.identity);
            GeneratorNet gen = generator.GetComponent<GeneratorNet>();
            NetworkObject cable = NetworkObject.InstantiateAndSpawn(_loop.Cable.gameObject, m_ServerNetworkManager, position: gen.Outlets[0].position, rotation: Quaternion.identity);
            CableNet hostCable = cable.GetComponent<CableNet>();
            hostCable.HostInit(0);
            yield return WaitForConditionOrTimeOut(() => Mirror(nm, generator) != null && Mirror(nm, cable) != null);
            AssertOnTimeout("the generator and cable did not spawn on the walker's machine");
            Place(walker, genAt + new Vector3(0f, 0f, -1.5f), 0f);
            yield return new WaitForSeconds(0.4f);
            walker.RequestInteract(Mirror(nm, generator).GetComponentsInChildren<CableReel>(true)[0]);
            yield return WaitForConditionOrTimeOut(() => hostCable.Item.HolderClientId == nm.LocalClientId);
            AssertOnTimeout("the plug was not taken from the reel");
            Assert.AreEqual("plug", hostCable.Item.Kind);
            // the rope never stops a walking player, the holder included: the segment under a raised hand used to block a sprint at 88 % (Prompt 15)
            CharacterController body = walker.GetComponentInChildren<CharacterController>();
            var solid = new List<string>();
            foreach (Transform b in hostCable.Bodies)
            {
                Collider c = b != null ? b.GetComponent<Collider>() : null;
                if (c != null && c.gameObject.layer != NetworkPhysicsItem.HeldLayer && !Physics.GetIgnoreCollision(c, body)) { solid.Add(b.name); }
            }
            Assert.IsEmpty(solid, $"rope segments that collide with the {role} holder's CharacterController");
            Place(walker, Vector3.zero, 0f);
            yield return new WaitForSeconds(0.6f);
            var table = new StringBuilder();
            var failures = new List<string>();
            yield return MeasureWithItem(walker, input, role, "plug", table, failures);
            Debug.Log("[Move] walked distances:\n" + table);
            Assert.IsEmpty(failures, $"holding the plug on the {role} blocked walking in {failures.Count} case(s):\n" + string.Join("\n", failures));
        }

        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator Plug_Host() { yield return PlugCase(true); }
        [UnityTest, Timeout(MatrixTimeoutMs)] public IEnumerator Plug_Client() { yield return PlugCase(false); }
    }
}
#endif
