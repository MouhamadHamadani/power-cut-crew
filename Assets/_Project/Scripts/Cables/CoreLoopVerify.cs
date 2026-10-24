using System.Globalization;
using System.Text;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Cables
{
    /// <summary>
    /// Bot-run assertion for the core loop (see <see cref="NetVerifyExtras"/>): a client reports the generator state / fuel / heat,
    /// the fuel of every can and the state of every cable it sees; the host compares with its own values field by field. Values that move
    /// all the time (fuel, heat) get a tolerance, a discrete state is skipped (on its own, the rest is still compared) while the host has changed it in the last few seconds.
    /// </summary>
    public class CoreLoopVerify : MonoBehaviour
    {
        private const float QuietSeconds = 3f;
        private static readonly ChangeClock Clock = new ChangeClock();
        private static readonly RateTracker HeatRate = new RateTracker();
        private static readonly RateTracker FuelRate = new RateTracker();
        private static readonly System.Collections.Generic.Dictionary<ulong, RateTracker> CableHeatRate = new System.Collections.Generic.Dictionary<ulong, RateTracker>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (!LaunchArgs.Verify) { return; }
            NetVerifyExtras.AddFields(BuildReport, HostCheck);
            var go = new GameObject("CoreLoopVerify") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<CoreLoopVerify>();
        }

        private static string F(float v) => v.ToString("F1", CultureInfo.InvariantCulture);

        private static string BuildReport()
        {
            GeneratorNet gen = GeneratorNet.Instance;
            var sb = new StringBuilder();
            if (gen != null) { sb.Append($"gen={gen.State},{F(gen.Fuel)},{F(gen.Heat)}"); }
            sb.Append(";cans=");
            foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All)
            {
                var can = item.GetComponent<FuelCan>();
                if (can != null && item.Index >= 0) { sb.Append($"{item.Index}:{F(can.Amount)}|"); }
            }
            sb.Append(";cables=");
            foreach (CableNet c in CableNet.All) { sb.Append($"{c.NetworkObjectId}:{c.State}:{c.SocketId}:{c.Tier}:{c.Heat.ToString("F0", CultureInfo.InvariantCulture)}|"); }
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

        private static bool Changing(string key) => Clock.Changing(key, Time.time, QuietSeconds);

        private static void HostCheck(string report, VerifyFields v)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            string[] g = Part(report, "gen").Split(',');
            if (gen != null && g.Length == 3)
            {
                float fuel = float.Parse(g[1], CultureInfo.InvariantCulture);
                float heat = float.Parse(g[2], CultureInfo.InvariantCulture);
                v.Field("gen.state", Changing("gen.state"), g[0] == gen.State.ToString(), $"generator state {g[0]} vs host {gen.State}");
                // heat and fuel keep moving: the tolerance grows with how fast they changed during the age of the client report
                NetTuning nt = NetTuning.Instance;
                float fuelTolerance = VerifyTolerance.For(nt.VerifyFuelBase, FuelRate.MaxAbsRate(Time.time), nt.VerifySnapshotAgeSeconds);
                float heatTolerance = VerifyTolerance.For(nt.VerifyHeatBase, HeatRate.MaxAbsRate(Time.time), nt.VerifySnapshotAgeSeconds);
                v.Field("gen.fuel", false, Mathf.Abs(fuel - gen.Fuel) <= fuelTolerance, $"generator fuel {fuel:F1} vs host {gen.Fuel:F1} (tolerance {fuelTolerance:F1})");
                v.Field("gen.heat", false, Mathf.Abs(heat - gen.Heat) <= heatTolerance, $"generator heat {heat:F0} vs host {gen.Heat:F0} (tolerance {heatTolerance:F1})");
            }
            foreach (string entry in Part(report, "cans").Split('|'))
            {
                string[] kv = entry.Split(':');
                if (kv.Length != 2) { continue; }
                int index = int.Parse(kv[0], CultureInfo.InvariantCulture);
                float amount = float.Parse(kv[1], CultureInfo.InvariantCulture);
                foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All)
                {
                    var can = item.GetComponent<FuelCan>();
                    if (can != null && item.Index == index) { v.Field($"can{index}", Changing($"can{index}"), Mathf.Abs(can.Amount - amount) <= 1.5f, $"can {index} fuel {amount:F1} vs host {can.Amount:F1}"); }
                }
            }
            foreach (string entry in Part(report, "cables").Split('|'))
            {
                string[] kv = entry.Split(':');
                if (kv.Length != 5) { continue; }
                ulong id = ulong.Parse(kv[0], CultureInfo.InvariantCulture);
                CableNet host = null;
                foreach (CableNet c in CableNet.All)
                {
                    if (c.NetworkObjectId == id) { host = c; break; }
                }
                if (host == null) { continue; }   // despawned on the host while the report was on its way
                v.Field($"cable{id}", Changing($"cable{id}"), kv[1] == host.State.ToString() && kv[2] == host.SocketId.ToString(), $"cable {id} {kv[1]}/{kv[2]} vs host {host.State}/{host.SocketId}");
                v.Field($"cable{id}.tier", Changing($"cable{id}.tier"), kv[3] == host.Tier.ToString(), $"cable {id} tier {kv[3]} vs host {host.Tier}");
                float heat = float.Parse(kv[4], CultureInfo.InvariantCulture);
                NetTuning net = NetTuning.Instance;
                float rate = CableHeatRate.TryGetValue(id, out RateTracker tracker) ? tracker.MaxAbsRate(Time.time) : 0f;
                float heatTolerance = VerifyTolerance.For(net.VerifyHeatBase, rate, net.VerifySnapshotAgeSeconds);
                v.Field($"cable{id}.heat", Changing($"cable{id}"), Mathf.Abs(heat - host.Heat) <= heatTolerance, $"cable {id} heat {heat:F0} vs host {host.Heat:F0} (tolerance {heatTolerance:F1})");
            }
        }

        /// <summary>Host: note when each discrete value last changed, so a report is compared for the fields that have been quiet.</summary>
        private void Update()
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (gen == null || !gen.IsServer) { return; }
            HeatRate.Add(Time.time, gen.Heat);
            FuelRate.Add(Time.time, gen.Fuel);
            Clock.Observe("gen.state", gen.State.ToString(), Time.time);
            foreach (CableNet c in CableNet.All)
            {
                Clock.Observe($"cable{c.NetworkObjectId}", $"{c.Outlet}:{c.State}:{c.SocketId}:{c.GetInstanceID()}", Time.time);
                Clock.Observe($"cable{c.NetworkObjectId}.tier", c.Tier.ToString(), Time.time);
                if (!CableHeatRate.TryGetValue(c.NetworkObjectId, out RateTracker tracker)) { CableHeatRate[c.NetworkObjectId] = tracker = new RateTracker(); }
                tracker.Add(Time.time, c.Heat);
            }
            foreach (NetworkPhysicsItem item in NetworkPhysicsItem.All)
            {
                var can = item.GetComponent<FuelCan>();
                if (can != null && item.Index >= 0) { Clock.Observe($"can{item.Index}", $"{item.HolderClientId}:{Mathf.Round(can.Amount)}", Time.time); }
            }
        }
    }
}
