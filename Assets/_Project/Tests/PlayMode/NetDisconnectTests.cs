#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>In-process host + two clients and the ways a session can lose somebody: a client drops, the host quits. Nobody hangs and nothing throws.</summary>
    public class NetDisconnectTests : NetcodeIntegrationTest
    {
        protected override int NumberOfClients => 2;

        private NetworkManager A => m_ClientNetworkManagers[0];
        private NetworkManager B => m_ClientNetworkManagers[1];

        [UnityTest]
        public IEnumerator AClientThatDropsLeavesTheHostAndTheOtherClientRunning()
        {
            Assert.AreEqual(3, m_ServerNetworkManager.ConnectedClientsIds.Count);
            ulong dropped = B.LocalClientId;
            B.Shutdown();

            yield return WaitForConditionOrTimeOut(() => m_ServerNetworkManager.ConnectedClientsIds.Count == 2);
            AssertOnTimeout("the host still counts the client that dropped");
            Assert.IsFalse(m_ServerNetworkManager.ConnectedClientsIds.Contains(dropped));
            Assert.IsTrue(m_ServerNetworkManager.IsListening, "the host keeps running");
            Assert.IsTrue(A.IsConnectedClient, "the other client keeps playing");
        }

        [UnityTest]
        public IEnumerator AClientThatTimesOutIsDroppedByTheHostTheSameWay()
        {
            ulong silent = B.LocalClientId;
            // the host loses the connection without the client saying goodbye
            m_ServerNetworkManager.DisconnectClient(silent);

            yield return WaitForConditionOrTimeOut(() => !m_ServerNetworkManager.ConnectedClientsIds.Contains(silent));
            AssertOnTimeout("the host kept a client it disconnected");
            yield return WaitForConditionOrTimeOut(() => !B.IsConnectedClient);
            AssertOnTimeout("the dropped client still thinks it is connected");
            Assert.IsTrue(A.IsConnectedClient);
        }

        [UnityTest]
        public IEnumerator WhenTheHostQuitsBothClientsAreToldAtOnce()
        {
            int toldA = 0, toldB = 0;
            A.OnClientDisconnectCallback += id => { if (id == A.LocalClientId) { toldA++; } };
            B.OnClientDisconnectCallback += id => { if (id == B.LocalClientId) { toldB++; } };

            m_ServerNetworkManager.Shutdown();

            yield return WaitForConditionOrTimeOut(() => !A.IsConnectedClient && !B.IsConnectedClient);
            AssertOnTimeout("a client is still connected to a host that quit");
            Assert.AreEqual(1, toldA, "client A hears about it once");
            Assert.AreEqual(1, toldB, "client B hears about it once");
        }
    }
}
#endif
