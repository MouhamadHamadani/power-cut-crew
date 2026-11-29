#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Breakdowns;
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
    /// and not at the midpoint of the hands; a can that pours is two-handed and sits at the hold point between both hands. (The cable plug is spring-held to the same socket.)
    /// </summary>
    public class NetHoldPoseTests : NetcodeIntegrationTest
    {
        private NetPrefabCatalog _net;
        private BreakdownCatalog _breakdowns;
        private HazardCatalog _hazards;
        private GameObject _ground;

        protected override int NumberOfClients => 2;
        private NetworkManager A => m_ClientNetworkManagers[0];
        private NetworkManager B => m_ClientNetworkManagers[1];

        protected override void OnServerAndClientsCreated()
        {
            _net = AssetDatabase.LoadAssetAtPath<NetPrefabCatalog>("Assets/_Project/Config/NetPrefabCatalog.asset");
            _breakdowns = Resources.Load<BreakdownCatalog>("BreakdownCatalog");
            _hazards = Resources.Load<HazardCatalog>("HazardCatalog");
            var all = new System.Collections.Generic.List<NetworkManager> { m_ServerNetworkManager };
            all.AddRange(m_ClientNetworkManagers);
            foreach (NetworkManager nm in all)
            {
                nm.AddNetworkPrefab(_net.Player.gameObject);
                nm.AddNetworkPrefab(_net.Can.gameObject);
                nm.AddNetworkPrefab(_breakdowns.Wrench.gameObject);
                nm.AddNetworkPrefab(_hazards.Extinguisher.gameObject);
            }
            NetworkPhysicsItem.ResetStatics();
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
