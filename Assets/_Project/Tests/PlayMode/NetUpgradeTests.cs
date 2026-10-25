#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Economy;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// In-process host + two clients and the upgrades: the host buys each kind and the clients see the new levels (and the generator's new numbers); a client's buy request is refused
    /// with a reason; an overloaded cable heats, melts, drops its generator end and gets a fresh cable on the reel; a late joiner sees the levels and a hot cable.
    /// </summary>
    public class NetUpgradeTests : NetcodeIntegrationTest
    {
        private NetPrefabCatalog _net;
        private CoreLoopCatalog _loop;
        private BuildingsCatalog _buildings;
        private GameObject _ground;
        private GameObject _registry;
        private NetworkObject _hostGenerator;
        private NetworkObject _hostSocket;
        private NetworkObject _hostManager;
        private CableTuning _fastHeat;
        private Economy.UpgradeTuning _baseline;

        protected override int NumberOfClients => 2;

        private NetworkManager A => m_ClientNetworkManagers[0];
        private NetworkManager B => m_ClientNetworkManagers[1];
        private UpgradeNet Host => _hostManager.GetComponent<UpgradeNet>();
        private GeneratorNet HostGen => _hostGenerator.GetComponent<GeneratorNet>();

        private void AddPrefabs(NetworkManager nm)
        {
            nm.AddNetworkPrefab(_net.Player.gameObject);
            nm.AddNetworkPrefab(_loop.Generator.gameObject);
            nm.AddNetworkPrefab(_loop.Socket.gameObject);
            nm.AddNetworkPrefab(_loop.Cable.gameObject);
            nm.AddNetworkPrefab(_buildings.ShiftManager.gameObject);
        }

        protected override void OnServerAndClientsCreated()
        {
            _net = AssetDatabase.LoadAssetAtPath<NetPrefabCatalog>("Assets/_Project/Config/NetPrefabCatalog.asset");
            _loop = Resources.Load<CoreLoopCatalog>("CoreLoopCatalog");
            _buildings = Resources.Load<BuildingsCatalog>("BuildingsCatalog");
            AddPrefabs(m_ServerNetworkManager);
            foreach (NetworkManager nm in m_ClientNetworkManagers) { AddPrefabs(nm); }
            NetworkPhysicsItem.ResetStatics();
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
            _registry = new GameObject("HoldRegistry");
            _registry.AddComponent<HoldRegistry>();
            CableNet.RespawnRequested += OnRespawn;
            // a hot cable in seconds instead of minutes: the same rules, heating about 8 times as fast
            _fastHeat = Object.Instantiate(CableTuning.Instance);
            _fastHeat.OverloadBaseHeat = 5f;
            _fastHeat.HeatPerOverloadRatio = 12f;
            // client body copies stretch the host rope in one process: nothing pops out or snaps from tension here
            _fastHeat.PopOutStretch = 10f;
            _fastHeat.SnapStretch = 10f;
            SetTuning(_fastHeat);
            // these tests are about the mechanics, not the shipped balance: white cables and the base price table
            _baseline = Object.Instantiate(UpgradeTuning.Instance);
            _baseline.StartTier = 0;
            _baseline.PriceScale = 1f;
            SetTuning(_baseline);
        }

        protected override void OnNewClientCreated(NetworkManager networkManager)
        {
            AddPrefabs(networkManager);
            base.OnNewClientCreated(networkManager);
        }

        protected override IEnumerator OnTearDown()
        {
            CableNet.RespawnRequested -= OnRespawn;
            SetTuning<CableTuning>(null);
            SetTuning<UpgradeTuning>(null);
            if (_baseline != null) { Object.Destroy(_baseline); }
            if (_fastHeat != null) { Object.Destroy(_fastHeat); }
            if (m_ServerNetworkManager != null && m_ServerNetworkManager.IsListening)
            {
                foreach (NetworkObject spawned in new System.Collections.Generic.List<NetworkObject>(m_ServerNetworkManager.SpawnManager.SpawnedObjectsList))
                {
                    if (spawned != null && spawned.IsSpawned && !spawned.IsPlayerObject) { spawned.Despawn(true); }
                }
            }
            yield return null;
            NetworkPhysicsItem.ResetStatics();
            UpgradeLevels.Current = null;
            if (_ground != null) { Object.Destroy(_ground); }
            if (_registry != null) { Object.Destroy(_registry); }
            yield return base.OnTearDown();
            foreach (CableNet c in Object.FindObjectsByType<CableNet>(FindObjectsSortMode.None)) { Object.Destroy(c.gameObject); }
            foreach (GeneratorNet g in Object.FindObjectsByType<GeneratorNet>(FindObjectsSortMode.None)) { Object.Destroy(g.gameObject); }
            foreach (PowerSocket p in Object.FindObjectsByType<PowerSocket>(FindObjectsSortMode.None)) { Object.Destroy(p.gameObject); }
            foreach (ShiftNet n in Object.FindObjectsByType<ShiftNet>(FindObjectsSortMode.None)) { Object.Destroy(n.gameObject); }
            yield return null;
        }

        private static void SetTuning<T>(T instance) where T : ScriptableObject
        {
            typeof(T).GetField("_instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, instance);
        }

        // ---------- world ----------

        private NetworkObject SpawnAt(NetworkObject prefab, Vector3 position)
        {
            return NetworkObject.InstantiateAndSpawn(prefab.gameObject, m_ServerNetworkManager, position: position, rotation: Quaternion.identity);
        }

        private void OnRespawn(int outlet)
        {
            NetworkObject c = SpawnAt(_loop.Cable, HostGen.Outlets[outlet].position);
            c.GetComponent<CableNet>().HostInit(outlet);
        }

        private static NetworkObject Mirror(NetworkManager nm, NetworkObject hostObject)
        {
            return nm.SpawnManager.SpawnedObjects.TryGetValue(hostObject.NetworkObjectId, out NetworkObject o) ? o : null;
        }

        private IEnumerator SpawnWorld()
        {
            SpawnObject(_net.Player.gameObject, A);
            SpawnObject(_net.Player.gameObject, B);
            _hostManager = SpawnAt(_buildings.ShiftManager, Vector3.zero);
            _hostGenerator = SpawnAt(_loop.Generator, new Vector3(0f, 0f, 6f));
            _hostSocket = SpawnAt(_loop.Socket, new Vector3(5f, 1f, 8f));
            _hostSocket.GetComponent<PowerSocket>().ServerInit(0, 5f);
            for (int i = 0; i < HostGen.OutletCount; i++) { OnRespawn(i); }
            yield return WaitForConditionOrTimeOut(() => NetPlayer.ByClient.ContainsKey(A.LocalClientId) && NetPlayer.ByClient.ContainsKey(B.LocalClientId)
                && Mirror(A, _hostGenerator) != null && Mirror(B, _hostGenerator) != null && Mirror(B, _hostSocket) != null && Mirror(A, _hostManager) != null && Mirror(B, _hostManager) != null);
            AssertOnTimeout("world did not spawn on the clients");
            foreach (NetPlayer anyPlayer in Object.FindObjectsByType<NetPlayer>(FindObjectsSortMode.None))
            {
                if (anyPlayer.IsOwner) { anyPlayer.Controller.enabled = false; }
                foreach (Collider c in anyPlayer.GetComponentsInChildren<Collider>()) { if (!(c is CharacterController)) { c.enabled = false; } }
            }
        }

        private static NetPlayer PlayerOf(NetworkManager nm)
        {
            foreach (NetPlayer p in Object.FindObjectsByType<NetPlayer>(FindObjectsSortMode.None))
            {
                if (p.NetworkManager == nm && p.IsOwner) { return p; }
            }
            return null;
        }

        private T Find<T>(NetworkManager nm, NetworkObject hostObject) where T : Component
        {
            NetworkObject o = Mirror(nm, hostObject);
            return o != null ? o.GetComponentInChildren<T>(true) : null;
        }

        private static void Teleport(NetPlayer p, Vector3 position) => p.Controller.Teleport(position, 0f);

        private IEnumerator StartGenerator()
        {
            NetPlayer pa = PlayerOf(A);
            Teleport(pa, new Vector3(0f, 0f, 4.5f));
            yield return new WaitForSeconds(0.3f);
            var sw = Find<GeneratorSwitch>(A, _hostGenerator);
            for (int i = 0; i < 6 && !HostGen.IsRunning; i++)
            {
                pa.RequestInteract(sw);
                yield return new WaitForSeconds(0.3f);
            }
            Assert.IsTrue(HostGen.IsRunning, "generator did not start");
        }

        /// <summary>Player A takes the plug from outlet 0 and plugs it into the socket.</summary>
        private IEnumerator PlugOutlet0()
        {
            NetPlayer p = PlayerOf(A);
            Teleport(p, new Vector3(0f, 0f, 4.5f));
            yield return new WaitForSeconds(0.3f);
            CableNet hostCable = CableNet.ForOutlet(0);
            CableReel[] reels = Mirror(A, _hostGenerator).GetComponentsInChildren<CableReel>(true);
            p.RequestInteract(reels[0]);
            yield return WaitForConditionOrTimeOut(() => hostCable.Item.HolderClientId == A.LocalClientId);
            AssertOnTimeout("plug was not taken from the reel");
            var hostSocket = _hostSocket.GetComponent<PowerSocket>();
            Teleport(p, p.transform.position + (hostSocket.PlugPoint.position - p.Controller.Hand.position));
            yield return new WaitForSeconds(0.4f);
            p.RequestInteract(Find<SocketInteractable>(A, _hostSocket));
            yield return WaitForConditionOrTimeOut(() => hostSocket.Occupied && hostSocket.Powered);
            AssertOnTimeout("socket not plugged and powered");
        }

        // ---------- tests ----------

        [UnityTest]
        public IEnumerator TheHostBuysEveryKind_AndTheClientsSeeTheLevelsAndTheGeneratorsNewNumbers()
        {
            yield return SpawnWorld();
            Host.Wallet.Set(100000f);
            Host.ShopAllowed = () => true;
            UpgradeNet seenByA = Find<UpgradeNet>(A, _hostManager), seenByB = Find<UpgradeNet>(B, _hostManager);
            Assert.AreEqual(2, HostGen.OutletCount);
            Assert.AreEqual(10f, HostGen.RatedAmps);

            Assert.AreEqual(PurchaseResult.Ok, Host.HostTryBuy(UpgradeId.Outlets));
            Assert.AreEqual(PurchaseResult.Ok, Host.HostTryBuy(UpgradeId.Rating));
            Assert.AreEqual(PurchaseResult.Ok, Host.HostTryBuy(UpgradeId.Tank));
            Assert.AreEqual(PurchaseResult.Ok, Host.HostTryBuy(UpgradeId.Fan));
            Assert.AreEqual(PurchaseResult.Ok, Host.HostTryBuy(UpgradeId.Cable0));
            Assert.AreEqual(PurchaseResult.Ok, Host.HostTryBuy(UpgradeId.Cable0 + 2), "the third outlet is open now");
            Assert.AreEqual(100000 - (250 + 300 + 120 + 200 + 150 + 150), Host.Wallet.Shown);

            yield return WaitForConditionOrTimeOut(() => seenByA.OutletCount == 3 && seenByB.OutletCount == 3 && seenByA.RatedAmps == 15f && seenByB.TankCapacity == 150f
                && Mathf.Approximately(seenByA.CoolingFactor, 1.25f) && seenByB.CableAmps(0) == 10f && seenByB.CableAmps(2) == 10f && seenByA.CableAmps(1) == 5f);
            AssertOnTimeout("the clients do not see the levels");
            yield return new WaitForSeconds(0.3f);   // the generator applies them in its next physics step
            // what the generator makes of them, on every machine
            Assert.AreEqual(15f, HostGen.RatedAmps);
            Assert.AreEqual(150f, HostGen.Capacity);
            Assert.AreEqual(15f, HostGen.Model.RatedAmps, "the model on the host follows");
            Assert.AreEqual(150f, HostGen.Model.Capacity);
            Assert.AreEqual(3, HostGen.OutletCount);
            Assert.AreEqual(15f, Find<GeneratorNet>(A, _hostGenerator).RatedAmps);
        }

        [UnityTest]
        public IEnumerator AClientsBuyRequestIsRefusedWithAReason_AndChangesNothing()
        {
            yield return SpawnWorld();
            Host.Wallet.Set(5000f);
            Host.ShopAllowed = () => true;
            UpgradeNet seenByA = Find<UpgradeNet>(A, _hostManager);
            PurchaseResult answer = PurchaseResult.Ok;
            bool answered = false;
            System.Action<PurchaseResult> handler = r => { answer = r; answered = true; };
            UpgradeNet.Refused += handler;
            int refused = NetMetrics.GetCount("buyRefused_NotTheHost");
            seenByA.RequestBuy(UpgradeId.Rating);
            yield return WaitForConditionOrTimeOut(() => answered && NetMetrics.GetCount("buyRefused_NotTheHost") > refused);
            UpgradeNet.Refused -= handler;
            AssertOnTimeout("the client's request was not answered");
            Assert.AreEqual(PurchaseResult.NotTheHost, answer);
            Assert.AreEqual(0, Host.Level(UpgradeId.Rating));
            Assert.AreEqual(5000, Host.Wallet.Shown, "nothing was spent");
        }

        [UnityTest]
        public IEnumerator TheHostIsRefusedWhenItCannotAffordIt_OrTheShopIsClosed_OrItIsMaxed()
        {
            yield return SpawnWorld();
            Host.ShopAllowed = () => false;
            Host.Wallet.Set(5000f);
            Assert.AreEqual(PurchaseResult.ShopClosed, Host.HostTryBuy(UpgradeId.Tank), "a shift is running");
            Host.ShopAllowed = () => true;
            Host.Wallet.Set(100f);
            Assert.AreEqual(PurchaseResult.NotEnoughMoney, Host.HostTryBuy(UpgradeId.Tank));
            Host.Wallet.Set(5000f);
            Assert.AreEqual(PurchaseResult.Locked, Host.HostTryBuy(UpgradeId.Cable0 + 3));
            Host.HostTryBuy(UpgradeId.Tank);
            Host.HostTryBuy(UpgradeId.Tank);
            Assert.AreEqual(PurchaseResult.MaxLevel, Host.HostTryBuy(UpgradeId.Tank));
            Assert.AreEqual(5000 - 120 - 250, Host.Wallet.Shown);
        }

        [UnityTest]
        public IEnumerator AnOverloadedCableHeats_Melts_DropsItsGeneratorEnd_AndAFreshCableComesOnTheReel()
        {
            yield return SpawnWorld();
            yield return StartGenerator();
            yield return PlugOutlet0();
            CableNet hostCable = CableNet.ForOutlet(0);
            Assert.AreEqual(5f, hostCable.RatingAmps, "a white cable");
            var hostSocket = _hostSocket.GetComponent<PowerSocket>();
            int melted = NetMetrics.GetCount("cablesMelted");
            int meltedOutlet = -1, meltedSocket = -1;
            System.Action<int, int> onMelt = (o, s) => { meltedOutlet = o; meltedSocket = s; };
            CableNet.Melted += onMelt;
            HostGen.Grid.SetDraw(0, 10f);   // a 10 A building on a 5 A cable: twice its rating

            CableNet seenByB = null;
            foreach (CableNet c in CableNet.All) { if (c.NetworkManager == B && c.Outlet == 0) { seenByB = c; } }
            yield return WaitForConditionOrTimeOut(() => hostCable.Heat > 30f);
            AssertOnTimeout($"the cable does not heat (load {hostCable.LoadAmps}, rating {hostCable.RatingAmps}, state {hostCable.State}, socket {hostCable.SocketId}, feeds {HostGen.Feeds(0)}, draw {HostGen.Grid.DrawOnOutlet(0)}, heat {hostCable.Heat})");
            Assert.AreEqual(CableState.Plugged, hostCable.State);
            yield return WaitForConditionOrTimeOut(() => seenByB != null && seenByB.Heat > 20f);
            AssertOnTimeout("the other client does not see the heat");

            yield return WaitForConditionOrTimeOut(() => hostCable.State == CableState.Snapped);
            CableNet.Melted -= onMelt;
            AssertOnTimeout("the cable never melted");
            Assert.AreEqual(melted + 1, NetMetrics.GetCount("cablesMelted"));
            Assert.AreEqual(0, meltedOutlet);
            Assert.AreEqual(0, meltedSocket, "the melted cable's building");
            Assert.IsTrue(hostCable.HasMelted);
            Assert.IsFalse(hostSocket.Occupied, "the socket is free for the next cable");
            yield return WaitForConditionOrTimeOut(() => !hostSocket.Powered);
            AssertOnTimeout("the building is still powered");
            Assert.IsFalse(HostGen.Grid.IsFed(0));
            yield return WaitForConditionOrTimeOut(() => seenByB.State == CableState.Snapped && seenByB.Heat >= 99f);
            AssertOnTimeout("the other client does not see the melted cable");
            // the usual timers: a fresh cable on the reel
            yield return WaitForConditionOrTimeOut(() => { CableNet c = CableNet.ForOutlet(0); return c != null && c != hostCable && c.State == CableState.Fresh; });
            AssertOnTimeout("no fresh cable after the melt");
            Assert.AreEqual(0f, CableNet.ForOutlet(0).Heat, "a new cable is cold");
        }

        [UnityTest]
        public IEnumerator ABiggerCableCarriesTheSameBuilding_WithoutMelting()
        {
            yield return SpawnWorld();
            Host.Wallet.Set(1000f);
            Host.ShopAllowed = () => true;
            Host.HostTryBuy(UpgradeId.Cable0);   // orange 10 A on outlet 0
            yield return StartGenerator();
            yield return PlugOutlet0();
            CableNet hostCable = CableNet.ForOutlet(0);
            yield return WaitForConditionOrTimeOut(() => hostCable.Tier == 1 && hostCable.RatingAmps == 10f);
            AssertOnTimeout("the cable did not become orange");
            HostGen.Grid.SetDraw(0, 10f);
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(CableState.Plugged, hostCable.State);
            Assert.AreEqual(0f, hostCable.Heat, "10 A on a 10 A cable is nothing");
        }

        [UnityTest]
        public IEnumerator ALateJoinerSeesTheLevelsAndAHotCable()
        {
            yield return SpawnWorld();
            Host.Wallet.Set(1000f);
            Host.ShopAllowed = () => true;
            Host.HostTryBuy(UpgradeId.Rating);
            Host.HostTryBuy(UpgradeId.Fan);
            yield return StartGenerator();
            yield return PlugOutlet0();
            CableNet hostCable = CableNet.ForOutlet(0);
            HostGen.Grid.SetDraw(0, 6.5f);   // 1.3x: heats, but takes a while to melt even at this speed
            yield return WaitForConditionOrTimeOut(() => hostCable.Heat > 25f);
            AssertOnTimeout($"the cable does not heat (load {hostCable.LoadAmps}, rating {hostCable.RatingAmps}, state {hostCable.State}, heat {hostCable.Heat})");

            CreateAndStartNewClient();
            NetworkManager late = m_ClientNetworkManagers[m_ClientNetworkManagers.Length - 1];
            yield return WaitForConditionOrTimeOut(() => late.IsConnectedClient && Mirror(late, _hostManager) != null && Mirror(late, _hostGenerator) != null);
            AssertOnTimeout("the late joiner did not get the world");
            UpgradeNet seen = Find<UpgradeNet>(late, _hostManager);
            yield return WaitForConditionOrTimeOut(() => seen.Level(UpgradeId.Rating) == 1 && seen.Level(UpgradeId.Fan) == 1);
            AssertOnTimeout("the late joiner does not see the levels");
            Assert.AreEqual(15f, seen.RatedAmps);
            CableNet theirs = null;
            yield return WaitForConditionOrTimeOut(() =>
            {
                foreach (CableNet c in CableNet.All) { if (c.NetworkManager == late && c.Outlet == 0 && c.State == CableState.Plugged) { theirs = c; } }
                return theirs != null && theirs.Heat > 15f;
            });
            AssertOnTimeout("the late joiner does not see the hot cable");
            Assert.AreEqual(hostCable.Tier, theirs.Tier);
            Assert.AreEqual(hostCable.Heat, theirs.Heat, 20f, "the same heat within the sync lag");
        }
    }
}
#endif
