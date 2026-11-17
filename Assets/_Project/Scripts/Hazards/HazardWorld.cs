using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>
    /// Hooks the hazards into the session: registers the hazard manager and the extinguisher on every peer and, once the core loop's world exists on the host, spawns the
    /// manager at the generator and hangs the extinguisher on its hook by the spare-parts crate. With <c>-hazards off</c> nothing is spawned and the game plays as before.
    /// </summary>
    public static class HazardWorld
    {
        private static HazardCatalog _catalog;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            _catalog = Resources.Load<HazardCatalog>("HazardCatalog");
            if (_catalog == null || _catalog.Manager == null || _catalog.Extinguisher == null) { return; }
            NetSession.RegisterPrefabs += nm =>
            {
                nm.AddNetworkPrefab(_catalog.Manager.gameObject);
                nm.AddNetworkPrefab(_catalog.Extinguisher.gameObject);
            };
            CoreLoopWorld.WorldBuilt += OnWorldBuilt;
            BotExtensions.Factories.Insert(0, seed => new HazardBot());
        }

        private static void OnWorldBuilt(WorldSpawner spawner)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            if (HazardNet.Disabled || gen == null) { return; }
            spawner.Spawn(_catalog.Manager, gen.transform.position, gen.transform.rotation);
            Vector3 home = gen.transform.TransformPoint(HazardTuning.Instance.HomeOffset);
            NetworkObject extinguisher = spawner.Spawn(_catalog.Extinguisher, home, gen.transform.rotation);
            var body = extinguisher.GetComponent<Rigidbody>();
            if (body != null) { body.position = home; body.rotation = gen.transform.rotation; }   // the body starts where the prefab was made, not where it was put
            extinguisher.GetComponent<NetworkPhysicsItem>().ServerInit(Extinguisher.ItemIndex);
            Debug.Log($"[Hazard] hazards on: the extinguisher hangs at {home}");
        }
    }

    /// <summary>Host bot behaviour: when something burns, the bot nearest to the extinguisher fetches it, sprays the nearest fire from a couple of metres, refills an empty one at the hook, and puts it down when the fire is out.</summary>
    public class HazardBot : IBotBehaviour
    {
        private float _nextLog;

        private static Extinguisher TheExtinguisher()
        {
            foreach (Extinguisher e in Extinguisher.All) { if (e != null && e.IsSpawned) { return e; } }
            return null;
        }

        /// <summary>Am I the player who should go for it: the nearest one, by distance and then by id, among everybody?</summary>
        private static bool Nearest(PlayerController me, Vector3 at)
        {
            NetPlayer mine = NetPlayer.Local;
            if (mine == null) { return false; }
            float my = Vector3.Distance(me.transform.position, at);
            foreach (NetPlayer other in NetPlayer.ByClient.Values)
            {
                if (other == null || other == mine) { continue; }
                float d = Vector3.Distance(other.transform.position, at);
                if (d < my - 0.5f || (Mathf.Abs(d - my) <= 0.5f && other.OwnerClientId < mine.OwnerClientId)) { return false; }
            }
            return true;
        }

        public bool Act(PlayerController me, ref PlayerFrame f, float dt)
        {
            HazardNet net = HazardNet.Instance;
            Extinguisher ext = TheExtinguisher();
            if (net == null || !net.IsSpawned || ext == null) { return false; }
            NetworkPhysicsItem held = BotBrain.HeldByMe();
            bool mine = held != null && held.GetComponent<Extinguisher>() == ext;
            bool fire = net.NearestFire(me.transform.position, out PuddleState target);
            if (!fire)
            {
                if (mine) { f.Drop = true; return true; }   // done: put it down (it goes back to its hook by itself)
                return false;
            }
            if (Time.realtimeSinceStartup > _nextLog && LaunchArgs.Has("-botlog"))
            {
                _nextLog = Time.realtimeSinceStartup + 2f;
                Debug.Log($"[HazardBot] fire at ({target.X:F1}, {target.Z:F1}), extinguisher {(mine ? "in my hand" : (ext.Item.IsHeld ? "held by somebody" : "free"))}, charge {ext.Charge01:P0}");
            }
            if (mine)
            {
                if (ext.Charge01 <= 0.01f)
                {
                    Transform refill = net.RefillPoint;
                    Vector3 stand = refill.position + (me.transform.position - refill.position).normalized * 1.4f;
                    stand.y = 0f;
                    if (BotBrain.Walk(me, stand, ref f, dt, 0.5f) && BotBrain.AimAt(me, refill.position, ref f, dt) < 8f && InteractionFocus.Current is ExtinguisherRefill) { f.Interact = true; }
                    return true;
                }
                Vector3 firePos = target.Position;
                Vector3 away = me.transform.position - firePos;
                away.y = 0f;
                Vector3 from = firePos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * (target.Radius + 1.9f);
                // aim at the ground a little short of the fire's middle: the spray lands a few metres along the aim
                if (BotBrain.Walk(me, from, ref f, dt, 0.6f) && BotBrain.AimAt(me, firePos + Vector3.up * 0.2f, ref f, dt) < 10f) { f.UseHeld = true; }
                return true;
            }
            if (ext.Item.IsHeld || !Nearest(me, ext.transform.position)) { return false; }   // somebody else is on it
            if (held != null) { f.Drop = true; return true; }
            Vector3 to = ext.transform.position + (me.transform.position - ext.transform.position).normalized * 1.2f;
            to.y = 0f;
            if (BotBrain.Walk(me, to, ref f, dt, 0.6f) && BotBrain.AimAt(me, ext.transform.position, ref f, dt) < 8f)
            {
                Interactable focus = InteractionFocus.Current;
                if (focus != null && focus.GetComponentInParent<Extinguisher>() == ext) { f.Interact = true; }
            }
            return true;
        }
    }
}
