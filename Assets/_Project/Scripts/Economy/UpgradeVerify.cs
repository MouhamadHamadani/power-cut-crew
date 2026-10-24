using System.Globalization;
using System.Text;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Economy
{
    /// <summary>
    /// Bot-run assertion for the upgrades (see <see cref="NetVerifyExtras"/>): a client reports every upgrade level, the wallet and whether the shop is open; the host compares with
    /// its own, field by field. A field the host changed in the last moment is skipped on its own. (The cable tiers and heat are in the core-loop report.)
    /// </summary>
    public class UpgradeVerify : MonoBehaviour
    {
        private const float QuietSeconds = 1.5f;
        private static readonly ChangeClock Clock = new ChangeClock();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (!LaunchArgs.Verify) { return; }
            NetVerifyExtras.AddFields(BuildReport, HostCheck);
            var go = new GameObject("UpgradeVerify") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<UpgradeVerify>();
        }

        private static string BuildReport()
        {
            UpgradeNet up = UpgradeNet.Instance;
            if (up == null || !up.IsSpawned) { return string.Empty; }
            var sb = new StringBuilder("upg=");
            for (int id = 0; id < UpgradeId.Count; id++) { sb.Append(up.Level(id)).Append(','); }
            sb.Append(up.ShopOpen ? 1 : 0);
            return sb.ToString();
        }

        private static string Part(string report, string key)
        {
            foreach (string part in report.Split(';'))
            {
                if (part.StartsWith(key + "=")) { return part.Substring(key.Length + 1); }
            }
            return "";
        }

        private static void HostCheck(string report, VerifyFields v)
        {
            UpgradeNet up = UpgradeNet.Instance;
            string[] f = Part(report, "upg").Split(',');
            if (up == null || !up.IsSpawned || f.Length != UpgradeId.Count + 1) { return; }
            for (int id = 0; id < UpgradeId.Count; id++)
            {
                int level = int.Parse(f[id], CultureInfo.InvariantCulture);
                v.Field("upg." + UpgradeId.Name(id), Clock.Changing("upg." + UpgradeId.Name(id), Time.time, QuietSeconds), level == up.Level(id), $"upgrade {UpgradeId.Name(id)} level {level} vs host {up.Level(id)}");
            }
            v.Field("upg.shop", Clock.Changing("upg.shop", Time.time, QuietSeconds), f[UpgradeId.Count] == (up.ShopOpen ? "1" : "0"), $"shop open {f[UpgradeId.Count]} vs host {up.ShopOpen}");
        }

        private void Update()
        {
            UpgradeNet up = UpgradeNet.Instance;
            if (up == null || !up.IsSpawned || !up.IsServer) { return; }
            for (int id = 0; id < UpgradeId.Count; id++) { Clock.Observe("upg." + UpgradeId.Name(id), up.Level(id).ToString(), Time.time); }
            Clock.Observe("upg.shop", up.ShopOpen.ToString(), Time.time);
        }
    }
}
