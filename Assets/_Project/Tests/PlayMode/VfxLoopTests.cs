using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Fuel;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using PowerCutCrew.Vfx;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>Bug 1 (Prompt 11): an effect loop never outlives its owner (the orange ribbon in the street was a pour stream left behind).</summary>
    public class VfxLoopTests
    {
        private static IEnumerator Until(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) { Assert.Fail("timed out waiting for " + what); }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ACanDespawnedWhilePouring_LeavesNoStreamBehind()
        {
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 10f, "the main menu");
            NetSession.EnsureExists().StartHost(ConnectionMode.Local, true);
            yield return Until(() => ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned && FuelCan.All.Count > 0 && VfxManager.Instance != null && NetPlayer.Local != null, 30f, "the street and the cans");
            FuelCan can = FuelCan.All[0];
            int key = can.GetInstanceID();
            can.HostSet(15f);
            Assert.IsTrue(can.Item.HostGrab(NetPlayer.Local.PlayerId), "the host takes the can");
            yield return new WaitForSeconds(0.3f);
            // pour (Prompt 12: the host's pour state, as the tank's hold tick sets it; the can tips over first)
            for (int i = 0; i < 40 && !VfxManager.Instance.HasLoop(VfxId.PourStreamLoop, key); i++)
            {
                can.HostPouring(PourTarget.Tank);
                can.HostTake(0.05f);
                yield return new WaitForSeconds(0.02f);
            }
            Assert.IsTrue(can.Pouring, "the can pours");
            Assert.IsTrue(VfxManager.Instance.HasLoop(VfxId.PourStreamLoop, key), "the pour stream plays");
            can.NetworkObject.Despawn(true);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(VfxManager.Instance.HasLoop(VfxId.PourStreamLoop, key), "the stream of a despawned can is still playing");
        }

        [UnityTearDown]
        public IEnumerator LeaveAnEmptyScene()
        {
            if (NetSession.Instance != null) { NetSession.Instance.Shutdown(); }
            yield return null;
            Scene empty = SceneManager.CreateScene("EmptyAfterVfxTest");
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty) { yield return SceneManager.UnloadSceneAsync(scene); }
            }
            foreach (var nm in Object.FindObjectsByType<Unity.Netcode.NetworkManager>(FindObjectsSortMode.None)) { Object.Destroy(nm.gameObject); }
            if (NetSession.Instance != null) { Object.Destroy(NetSession.Instance.gameObject); }
            yield return null;
        }
    }
}
