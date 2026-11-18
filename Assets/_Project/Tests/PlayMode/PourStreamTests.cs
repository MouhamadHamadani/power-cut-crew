using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using PowerCutCrew.Vfx;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>Prompt 12, slice A: the fuel stream is a thin line from the spout to where the fuel lands, only while the can genuinely pours (the orange ribbon was not).</summary>
    public class PourStreamTests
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

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) { return root; }
            foreach (Transform c in root) { Transform f = Find(c, name); if (f != null) { return f; } }
            return null;
        }

        private static bool On(LineRenderer l) => l != null && l.enabled && l.gameObject.activeInHierarchy;

        private static float Length(LineRenderer l)
        {
            float n = 0f;
            for (int i = 1; i < l.positionCount; i++) { n += Vector3.Distance(l.GetPosition(i - 1), l.GetPosition(i)); }
            return n;
        }

        private static float MaxWidth(LineRenderer l)
        {
            float w = 0f;
            for (int i = 0; i <= 10; i++) { w = Mathf.Max(w, l.widthCurve.Evaluate(i / 10f) * l.widthMultiplier); }
            return w;
        }

        /// <summary>Every frame of a phase: the stream (if any) is thin, no longer than the way from the spout to where it lands (plus 10 cm), and only there when wanted.</summary>
        private static IEnumerator Phase(FuelCan can, VfxDirector director, float seconds, System.Action everyFrame, bool streamWanted, System.Func<Vector3, bool> landingOk, string what)
        {
            bool seen = false;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                everyFrame?.Invoke();
                yield return null;
                LineRenderer l = director.StreamFor(can);
                if (!On(l)) { continue; }
                Assert.IsTrue(streamWanted, $"{what}: a stream is drawn although the can is not pouring");
                seen = true;
                Vector3 a = l.GetPosition(0), b = l.GetPosition(l.positionCount - 1);
                Assert.LessOrEqual(MaxWidth(l), 0.05f, $"{what}: the stream is {MaxWidth(l) * 100f:F1} cm wide");
                Assert.LessOrEqual(Length(l), Vector3.Distance(a, b) + 0.1f, $"{what}: the stream is {Length(l):F2} m long for {Vector3.Distance(a, b):F2} m");
                Assert.IsTrue(landingOk(b), $"{what}: it lands at {b}");
            }
            if (streamWanted) { Assert.IsTrue(seen, $"{what}: no stream while pouring"); }
        }

        [UnityTest]
        public IEnumerator TheStreamOnlyFlowsWhileACanPours_AndGoesFromTheSpoutToWhereItLands()
        {
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 10f, "the main menu");
            NetSession.EnsureExists().StartHost(ConnectionMode.Local, true);
            yield return Until(() => ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned && FuelCan.All.Count > 0 && GeneratorNet.Instance != null && NetPlayer.Local != null && VfxManager.Instance != null, 30f, "the street");
            var director = VfxManager.Instance.GetComponent<VfxDirector>();
            GeneratorNet gen = GeneratorNet.Instance;
            Transform cap = Find(gen.transform, "PourPoint");
            FuelCan can = FuelCan.All[0];
            can.HostSet(20f);
            Assert.IsTrue(can.Item.HostGrab(NetPlayer.Local.PlayerId), "the host takes the can");
            yield return new WaitForSeconds(0.3f);

            // carrying it and a spill (a hard landing takes fuel out): no stream
            yield return Phase(can, director, 0.8f, () => can.HostTake(0.05f), false, _ => true, "spill while carried");

            // at the tank: into the cap
            NetPlayer.Local.Controller.Teleport(gen.transform.position + new Vector3(0f, 0f, 1.05f), 180f);
            yield return Phase(can, director, 1.5f, () => { can.HostPouring(PourTarget.Tank); can.HostTake(0.03f); }, true, b => Vector3.Distance(b, cap.position) < 0.15f, "pour into the tank");

            // it stops with the pour
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(On(director.StreamFor(can)), "the stream outlived the pour");

            // three metres away: onto the ground
            NetPlayer.Local.Controller.Teleport(gen.transform.position + new Vector3(0f, 0f, 3.5f), 180f);
            yield return Phase(can, director, 1.5f, () => { can.HostPouring(PourTarget.Ground); can.HostTake(0.03f); }, true, b => b.y < 0.15f, "pour onto the ground");

            // dropped mid-pour: no stream
            NetworkPhysicsItem.HostReleaseAllHeldBy(NetPlayer.Local.PlayerId);
            yield return Phase(can, director, 0.6f, () => can.HostTake(0.02f), false, _ => true, "dropped mid-pour");
        }

        [UnityTearDown]
        public IEnumerator LeaveAnEmptyScene()
        {
            if (NetSession.Instance != null) { NetSession.Instance.Shutdown(); }
            yield return null;
            Scene empty = SceneManager.CreateScene("EmptyAfterPourTest");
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
