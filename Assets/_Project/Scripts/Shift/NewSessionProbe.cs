using System.Collections;
using PowerCutCrew.Economy;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Bot-run check that upgrades last for one session only (-newsession, on the host): once the shopping bots have bought something in the summary, the host quits to the menu and hosts
    /// again in the same process. The new session must start with no levels and an empty wallet (it logs both). Development tool, off unless asked for.
    /// </summary>
    public class NewSessionProbe : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (!LaunchArgs.Has("-newsession")) { return; }
            var go = new GameObject("NewSessionProbe");
            DontDestroyOnLoad(go);
            go.AddComponent<NewSessionProbe>();
        }

        private IEnumerator Start()
        {
            // the first session: wait until the bots have bought something in the shop
            UpgradeNet up = null;
            while (true)
            {
                ShiftNet shift = ShiftNet.Instance;
                up = shift != null && shift.IsServer ? shift.Upgrades : null;
                if (up != null && up.Model != null && shift.State == ShiftState.Summary && Bought(up)) { break; }
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[NewSession] leaving: wallet {up.Wallet.Shown}, levels {up.Model.Describe()}");
            NetSession.Instance.LeaveToMenu();
            float until = Time.realtimeSinceStartup + 20f;
            while ((SceneManager.GetActiveScene().name != NetTuning.Instance.MenuScene || NetSession.Instance.IsRunning) && Time.realtimeSinceStartup < until) { yield return null; }
            yield return new WaitForSeconds(2f);
            Debug.Log("[NewSession] hosting again");
            NetSession.Instance.StartHost(ConnectionMode.Local);
            while (ShiftNet.Instance == null || !ShiftNet.Instance.IsSpawned || ShiftNet.Instance.Upgrades == null || ShiftNet.Instance.Upgrades.Model == null) { yield return null; }
            yield return new WaitForSeconds(3f);
            UpgradeNet again = ShiftNet.Instance.Upgrades;
            Debug.Log($"[NewSession] new session: wallet {again.Wallet.Shown} (money shown {ShiftNet.Instance.Money}), levels {again.Model.Describe()}, outlets {again.OutletCount}, rating {again.RatedAmps:F0} A, tank {again.TankCapacity:F0}");
        }

        private static bool Bought(UpgradeNet up)
        {
            for (int id = 0; id < UpgradeId.Count; id++) { if (up.Model.Level(id) > 0) { return true; } }
            return false;
        }
    }
}
