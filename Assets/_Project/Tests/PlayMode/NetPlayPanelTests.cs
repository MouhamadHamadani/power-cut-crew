#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using PowerCutCrew.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Prompt 06c: the main menu opened directly (no Bootstrap scene, so no NetSession yet) must still start a solo session. Before the fix PlaySolo threw a NullReferenceException on
    /// <c>NetSession.Instance</c>. Named so that it runs before the fixtures that leave a session behind.
    /// </summary>
    public class NetPlayPanelTests
    {
        private static void DestroySession()
        {
            NetSession session = NetSession.Instance;
            if (session == null) { return; }
            session.Shutdown();
            Object.DestroyImmediate(session.gameObject);
        }

        [SetUp]
        public void NoSessionLikeAColdMainMenu() => DestroySession();

        // The solo host this fixture starts must be completely gone (its NetworkManager too) before the next Netcode fixture builds its own: otherwise the first test of
        // NetUpgradeTests found a half-dead host and "client 1 does not have an assigned player" (it failed on main too).
        [UnityTearDown]
        public IEnumerator Clean()
        {
            DestroySession();
            SoloMode.Reset();
            yield return null;
            foreach (var nm in Object.FindObjectsByType<Unity.Netcode.NetworkManager>(FindObjectsSortMode.None)) { nm.Shutdown(); Object.Destroy(nm.gameObject); }
            yield return null;
            yield return null;
        }

        [Test]
        public void TheSessionIsCreatedOnDemandFromResources()
        {
            Assert.IsNull(NetSession.Instance, "a cold start has no session");
            NetSession made = NetSession.EnsureExists();
            Assert.IsNotNull(made);
            Assert.AreSame(made, NetSession.Instance);
            Assert.AreSame(made, NetSession.EnsureExists(), "asking again gives the same one");
        }

        [UnityTest]
        public IEnumerator PlaySoloFromAColdMainMenuStartsASoloHostWithoutAnException()
        {
            var go = new GameObject("NetPanelUnderTest");
            var panel = go.AddComponent<NetPlayPanel>();   // no serialized references at all: the worst case
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"NetPlayPanel._panel is not assigned"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"NetPlayPanel._mainButtons is not assigned"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"NetPlayPanel._message is not assigned"));
            yield return null;

            panel.PlaySolo();

            Assert.IsNotNull(NetSession.Instance, "PlaySolo creates the session");
            Assert.IsTrue(NetSession.Instance.IsRunning, "and the host is up");
            Assert.AreEqual(ConnectionMode.Local, NetSession.Instance.Mode, "no Steam");
            Assert.IsTrue(SoloMode.Requested);
            Object.Destroy(go);
            yield return null;
        }
    }
}
#endif
