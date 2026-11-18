using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Tests that start the real game (Bootstrap, MainMenu, a street) drop the session and leave an empty scene behind. They must run after the Netcode-harness fixtures (the
    /// fixtures run in name order: keep their names after "Net"): Netcode's helpers sync every loaded scene to their clients and cannot cope with a scene that has no path (Prompt 12).
    /// </summary>
    public static class TestScenes
    {
        /// <summary>Kept for the callers; nothing to remember any more.</summary>
        public static void Remember() { }

        public static IEnumerator Restore()
        {
            if (PowerCutCrew.Net.NetSession.Instance != null) { PowerCutCrew.Net.NetSession.Instance.Shutdown(); }
            yield return null;
            foreach (var nm in Object.FindObjectsByType<Unity.Netcode.NetworkManager>(FindObjectsSortMode.None)) { Object.Destroy(nm.gameObject); }
            if (PowerCutCrew.Net.NetSession.Instance != null) { Object.Destroy(PowerCutCrew.Net.NetSession.Instance.gameObject); }
            yield return null;
            Scene empty = SceneManager.CreateScene("EmptyAfterGameTest" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty) { yield return SceneManager.UnloadSceneAsync(scene); }
            }
            yield return null;
        }
    }
}
