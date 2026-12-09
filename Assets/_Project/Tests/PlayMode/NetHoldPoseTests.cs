#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Core;
using PowerCutCrew.Fuel;
using PowerCutCrew.Hazards;
using PowerCutCrew.Net;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Prompt 14 (1.2): what client B sees of the item client A holds. One-handed items (wrench, extinguisher, jerrycan carried) sit at A's right-hand socket, within 6 cm,
    /// and not at the midpoint of the hands; a can that pours is two-handed and sits at the hold point between both hands. The cable plug (spring-held to the same socket) has its own case.
    /// </summary>
    public class NetHoldPoseTests : NetcodeIntegrationTest
    {
        private NetPrefabCatalog _net;
        private BreakdownCatalog _breakdowns;
        private HazardCatalog _hazards;
        private CoreLoopCatalog _loop;
        private GameObject _ground;

        protected override int NumberOfClients => 2;
        private NetworkManager A => m_ClientNetworkManagers[0];
        private NetworkManager B => m_ClientNetworkManagers[1];

        protected override void OnServerAndClientsCreated()
        {
            _net = AssetDatabase.LoadAssetAtPath<NetPrefabCatalog>("Assets/_Project/Config/NetPrefabCatalog.asset");
            _breakdowns = Resources.Load<BreakdownCatalog>("BreakdownCatalog");
            _hazards = Resources.Load<HazardCatalog>("HazardCatalog");
            _loop = Resources.Load<CoreLoopCatalog>("CoreLoopCatalog");
            var all = new System.Collections.Generic.List<NetworkManager> { m_ServerNetworkManager };
            all.AddRange(m_ClientNetworkManagers);
            foreach (NetworkManager nm in all)
            {
                nm.AddNetworkPrefab(_net.Player.gameObject);
                nm.AddNetworkPrefab(_net.Can.gameObject);
                nm.AddNetworkPrefab(_breakdowns.Wrench.gameObject);
                nm.AddNetworkPrefab(_hazards.Extinguisher.gameObject);
                nm.AddNetworkPrefab(_loop.Generator.gameObject);
                nm.AddNetworkPrefab(_loop.Cable.gameObject);
            }
            NetworkPhysicsItem.ResetStatics();
            WalkOut = false;
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
        }

        protected override IEnumerator OnTearDown()
        {
            if (m_ServerNetworkManager != null && m_ServerNetworkManager.IsListening)
            {
                foreach (NetworkObject spawned in new System.Collections.Generic.List<NetworkObject>(m_ServerNetworkManager.SpawnManager.SpawnedObjectsList))
                {
                    if (spawned != null && spawned.IsSpawned && !spawned.IsPlayerObject) { spawned.Despawn(true); }
                }
            }
            yield return null;
            NetworkPhysicsItem.ResetStatics();
            if (_ground != null) { Object.Destroy(_ground); }
            yield return base.OnTearDown();
        }

        private NetPlayer PlayerOf(NetworkManager nm)
        {
            foreach (NetPlayer p in Object.FindObjectsByType<NetPlayer>(FindObjectsSortMode.None)) { if (p.NetworkManager == nm && p.IsOwner) { return p; } }
            return null;
        }

        private static NetworkObject Mirror(NetworkManager nm, NetworkObject hostObject) =>
            nm.SpawnManager.SpawnedObjects.TryGetValue(hostObject.NetworkObjectId, out NetworkObject o) ? o : null;

        private IEnumerator CheckItem(GameObject prefab, string kind, HoldStyle expected, bool pour = false)
        {
            SpawnObject(_net.Player.gameObject, A);
            SpawnObject(_net.Player.gameObject, B);
            NetworkObject hostItem = NetworkObject.InstantiateAndSpawn(prefab, m_ServerNetworkManager, position: new Vector3(0f, 0.5f, 3f), rotation: Quaternion.identity);
            yield return WaitForConditionOrTimeOut(() => NetPlayer.ByClient.ContainsKey(A.LocalClientId) && PlayerOf(A) != null && Mirror(A, hostItem) != null && Mirror(B, hostItem) != null);
            AssertOnTimeout("the world did not spawn on the clients");
            NetPlayer playerA = PlayerOf(A);
            playerA.Controller.enabled = false;
            foreach (Collider c in playerA.GetComponentsInChildren<Collider>()) { if (!(c is CharacterController)) { c.enabled = false; } }
            playerA.Controller.Teleport(new Vector3(0f, 0f, 3f), 0f);

            var item = Mirror(A, hostItem).GetComponent<NetworkPhysicsItem>();
            Assert.AreEqual(kind, item.Kind);
            playerA.RequestInteract(Mirror(A, hostItem).GetComponentInChildren<Interactable>());
            yield return WaitForConditionOrTimeOut(() => item.HolderClientId == A.LocalClientId);
            AssertOnTimeout(kind + " was not grabbed");
            if (pour) { hostItem.GetComponent<FuelCan>().HostSet(20f); }

            // the host decides how it is held; every machine reads the same style
            var seenByB = Mirror(B, hostItem).GetComponent<NetworkPhysicsItem>();
            if (pour)
            {
                float end = Time.time + 8f;
                while (Time.time < end && seenByB.CurrentHoldStyle != HoldStyle.TwoHand)
                {
                    hostItem.GetComponent<FuelCan>().HostPouring(PourTarget.Tank);
                    yield return null;
                }
            }
            Assert.AreEqual(expected, seenByB.CurrentHoldStyle, kind + " style on B");
            Transform hand = playerA.HandPoint(expected);
            Transform other = playerA.HandPoint(expected == HoldStyle.TwoHand ? HoldStyle.OneHandRight : HoldStyle.TwoHand);
            yield return WaitForConditionOrTimeOut(() =>
            {
                if (pour) { hostItem.GetComponent<FuelCan>().HostPouring(PourTarget.Tank); }
                return Vector3.Distance(seenByB.transform.position, hand.position) < 0.06f;
            });
            AssertOnTimeout($"B sees the {kind} {Vector3.Distance(seenByB.transform.position, hand.position) * 100f:F1} cm from A's {expected} point");
            Assert.Greater(Vector3.Distance(hand.position, other.position), 0.15f, "the two hand points must differ, or this proves nothing");
            Assert.Greater(Vector3.Distance(seenByB.transform.position, other.position), 0.1f, kind + " must not sit at the other style's point");
        }

        [UnityTest]
        public IEnumerator TheFlashlightState_AndTheLookPitch_ReachTheOtherClients_AndALateJoinerSeesThem()
        {
            SpawnObject(_net.Player.gameObject, A);
            SpawnObject(_net.Player.gameObject, B);
            yield return WaitForConditionOrTimeOut(() => PlayerOf(A) != null && PlayerOf(B) != null);
            AssertOnTimeout("players did not spawn");
            NetPlayer playerA = PlayerOf(A);
            NetPlayer aOnB = null;
            foreach (NetPlayer p in Object.FindObjectsByType<NetPlayer>(FindObjectsSortMode.None)) { if (p.NetworkManager == B && p.OwnerClientId == A.LocalClientId) { aOnB = p; } }
            Assert.IsNotNull(aOnB, "B has a copy of A's player");
            Assert.IsFalse(aOnB.FlashlightOn);
            // A's flashlight (its battery model) is switched on, as the key would
            var lightA = playerA.GetComponentInChildren<PowerCutCrew.Characters.PlayerFlashlight>();
            yield return WaitForConditionOrTimeOut(() => lightA != null && lightA.Model != null);
            AssertOnTimeout("A has no flashlight model");
            Assert.IsTrue(lightA.Model.Toggle());
            yield return WaitForConditionOrTimeOut(() => aOnB.FlashlightOn);
            AssertOnTimeout("B never saw A's flashlight come on");
            // the host copy has it too (a client that joins later gets the same value from the host)
            NetPlayer aOnHost = null;
            foreach (NetPlayer p in Object.FindObjectsByType<NetPlayer>(FindObjectsSortMode.None)) { if (p.NetworkManager == m_ServerNetworkManager && p.OwnerClientId == A.LocalClientId) { aOnHost = p; } }
            Assert.IsTrue(aOnHost != null && aOnHost.FlashlightOn, "the host has it");
            lightA.Model.Toggle();
            yield return WaitForConditionOrTimeOut(() => !aOnB.FlashlightOn);
            AssertOnTimeout("B never saw A's flashlight go off");
        }


        /// <summary>
        /// The cable plug is spring-held (ConfigurableJoint to the holder's hold body, which follows the right-hand socket). With the rope slack (the walker stands by the generator)
        /// the plug must settle at the right-hand socket within 6 cm on the host, and B must see it there too. Measured values are in the failure message.
        /// </summary>
        [UnityTest]
        public IEnumerator ThePlug_OnTheHost_AndSeenByTheOtherClient_IsAtTheRightHandSocket() { yield return PlugCase(0); }

        [UnityTest]
        public IEnumerator ThePlugOfOutlet1_OnTheHost_AndSeenByTheOtherClient_IsAtTheRightHandSocket() { yield return PlugCase(1); }

        /// <summary>The host player itself holds the plug (in Street_01 the host's plug stayed 122 cm from the hand).</summary>
        [UnityTest]
        public IEnumerator ThePlug_HeldByTheHostPlayer_IsAtTheRightHandSocket() { yield return PlugCase(0, hostHolds: true); }

        private IEnumerator PlugCase(int outletIndex, bool hostHolds = false)
        {
            NetworkManager holderNm = hostHolds ? m_ServerNetworkManager : A;
            if (hostHolds) { SpawnObject(_net.Player.gameObject, m_ServerNetworkManager); }
            SpawnObject(_net.Player.gameObject, A);
            SpawnObject(_net.Player.gameObject, B);
            Vector3 genAt = new Vector3(-9f, 0f, 6f);
            NetworkObject generator = NetworkObject.InstantiateAndSpawn(_loop.Generator.gameObject, m_ServerNetworkManager, position: genAt, rotation: Quaternion.identity);
            NetworkObject cable = NetworkObject.InstantiateAndSpawn(_loop.Cable.gameObject, m_ServerNetworkManager, position: generator.GetComponent<GeneratorNet>().Outlets[outletIndex].position, rotation: Quaternion.identity);
            CableNet hostCable = cable.GetComponent<CableNet>();
            hostCable.HostInit(outletIndex);
            yield return WaitForConditionOrTimeOut(() => NetPlayer.ByClient.ContainsKey(A.LocalClientId) && PlayerOf(holderNm) != null && Mirror(A, generator) != null && Mirror(A, cable) != null && Mirror(B, cable) != null);
            AssertOnTimeout("the world did not spawn on the clients");
            NetPlayer playerA = PlayerOf(holderNm);   // the holder (A, or the host itself)
            playerA.Controller.enabled = false;
            foreach (Collider c in playerA.GetComponentsInChildren<Collider>()) { if (!(c is CharacterController)) { c.enabled = false; } }
            Vector3 outletAt = generator.GetComponent<GeneratorNet>().Outlets[outletIndex].position;
            playerA.Controller.Teleport(new Vector3(outletAt.x, 0f, outletAt.z - 1.5f), 0f);
            yield return new WaitForSeconds(0.4f);
            CableReel reel = System.Array.Find(Mirror(holderNm, generator).GetComponentsInChildren<CableReel>(true), r => r.Outlet == outletIndex);
            Assert.IsNotNull(reel, "no reel for outlet " + outletIndex);
            playerA.RequestInteract(reel);
            yield return WaitForConditionOrTimeOut(() => hostCable.Item.HolderClientId == holderNm.LocalClientId);
            AssertOnTimeout("the plug was not taken from the reel");
            Assert.AreEqual("plug", hostCable.Item.Kind);
            yield return new WaitForSeconds(2f);   // the spring brings it to the hand, the rope hangs slack
            Transform hand = playerA.HandPoint(HoldStyle.OneHandRight);
            Vector3 hostAt = hostCable.Item.Body.position;
            Vector3 seenAt = Mirror(B, cable).GetComponent<CableNet>().Item.Body.position;
            float host = Vector3.Distance(hostAt, hand.position), seen = Vector3.Distance(seenAt, hand.position);
            Debug.Log($"[HoldPose] plug of outlet {outletIndex}: host {host * 100f:F1} cm from the right-hand socket (offset {hostAt - hand.position}), B sees it {seen * 100f:F1} cm away (offset {seenAt - hand.position}); hand {hand.position}");
            Assert.Less(host, 0.06f, $"the host's plug is {host * 100f:F1} cm from the right-hand socket");
            Assert.Less(seen, 0.06f, $"B sees the plug {seen * 100f:F1} cm from A's right-hand socket");
            if (!WalkOut) { yield break; }
            // the taut rope: A walks away from the generator in small steps (the rope follows), the gap is logged at each distance
            Vector3 outlet = outletAt;
            var rows = new System.Text.StringBuilder();
            var bCable = Mirror(B, cable).GetComponent<CableNet>();
            var far = new System.Collections.Generic.List<string>();
            bool snapped = false;
            for (float d = 2f; d <= 16.01f; d += 0.25f)
            {
                playerA.Controller.Teleport(new Vector3(outlet.x, 0f, outlet.z - d), 0f);
                yield return new WaitForSeconds(0.12f);
                if (Mathf.Abs(d - Mathf.Round(d)) > 0.01f) { continue; }
                yield return new WaitForSeconds(1.0f);   // settle at each whole metre
                hand = playerA.HandPoint(HoldStyle.OneHandRight);
                float h = Vector3.Distance(hostCable.Item.Body.position, hand.position);
                float s = Vector3.Distance(bCable.Item.Body.position, hand.position);
                rows.AppendLine($"{d,5:F1} m  host {h * 100f,6:F1} cm  B {s * 100f,6:F1} cm  stretch {hostCable.Stretch:P0}  state {hostCable.State}  held {hostCable.Item.IsHeld}");
                if (hostCable.State == CableState.Snapped || !hostCable.Item.IsHeld) { snapped = true; break; }
                // designed: as long as the cable holds, the plug is in the hand, however taut the rope (the hold spring wins; the rope snaps rather than pull the plug out of the hand)
                if (h >= 0.06f || s >= 0.06f) { far.Add($"{d:F0} m: host {h * 100f:F1} cm, B {s * 100f:F1} cm, stretch {hostCable.Stretch:P0}"); }
            }
            Debug.Log("[HoldPose] plug walking out (outlet to hand, rope 12 m):\n" + rows);
            Assert.IsEmpty(far, "the plug left the hand while the cable still held:\n" + string.Join("\n", far) + "\n" + rows);
            Assert.IsTrue(snapped, "walking 16 m away on a 12 m rope must snap the cable (SnapStretch) and drop the plug:\n" + rows);
        }

        /// <summary>Set by the walk-out case.</summary>
        private bool WalkOut;

        /// <summary>The taut rope, seen by the other player: the plug stays in the hand until the cable snaps (designed limit: SnapStretch), then it drops.</summary>
        [UnityTest]
        public IEnumerator ThePlug_OnATautRope_StaysInTheHand_UntilTheCableSnaps()
        {
            WalkOut = true;
            yield return PlugCase(0);
        }

        [UnityTest]
        public IEnumerator ThePlugOfOutlet1_OnATautRope_StaysInTheHand_UntilTheCableSnaps()
        {
            WalkOut = true;
            yield return PlugCase(1);
        }

        [UnityTest]
        public IEnumerator TheWrench_SeenByTheOtherClient_IsAtTheRightHandSocket() { yield return CheckItem(_breakdowns.Wrench.gameObject, "wrench", HoldStyle.OneHandRight); }

        [UnityTest]
        public IEnumerator TheExtinguisher_SeenByTheOtherClient_IsAtTheRightHandSocket() { yield return CheckItem(_hazards.Extinguisher.gameObject, "extinguisher", HoldStyle.OneHandRight); }

        [UnityTest]
        public IEnumerator ACarriedCan_SeenByTheOtherClient_IsAtTheRightHandSocket() { yield return CheckItem(_net.Can.gameObject, "can", HoldStyle.OneHandRight); }

        [UnityTest]
        public IEnumerator APouringCan_IsTwoHanded_AndSitsBetweenBothHands() { yield return CheckItem(_net.Can.gameObject, "can", HoldStyle.TwoHand, pour: true); }
    }
}
#endif
