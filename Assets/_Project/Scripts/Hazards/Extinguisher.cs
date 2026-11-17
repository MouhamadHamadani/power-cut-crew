using System.Collections.Generic;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>
    /// The extinguisher: a grabbable item that sprays for as long as the use button is held. The holder tells the host where it is aiming (a few times a second while the
    /// button is down); the host checks who holds it, empties the charge and puts out what the spray reaches. Six seconds of spray; refilled at the hook by the crate.
    /// Whether it sprays and how full it is are NetworkVariables, so everybody sees and hears it.
    /// </summary>
    [RequireComponent(typeof(NetworkPhysicsItem))]
    public class Extinguisher : NetworkBehaviour, IHoldUseItem
    {
        public const string Kind = "extinguisher";
        public const int ItemIndex = 60;

        public static readonly List<Extinguisher> All = new List<Extinguisher>();

        private readonly NetworkVariable<bool> _spraying = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<byte> _charge = new NetworkVariable<byte>(100);

        private NetworkPhysicsItem _item;
        private ExtinguisherCharge _model;
        private ItemRespawnRule _lost;
        private float _sprayUntil, _nextSend;
        private Vector3 _origin, _direction = Vector3.forward;
        private bool _sending;

        public NetworkPhysicsItem Item => _item != null ? _item : (_item = GetComponent<NetworkPhysicsItem>());
        public bool Spraying => _spraying.Value;
        public float Charge01 => _charge.Value / 100f;

        /// <summary>The player who holds it (null when it lies around).</summary>
        public NetPlayer Holder => Item.IsHeld && NetPlayer.ByClient.TryGetValue(Item.HolderClientId, out NetPlayer p) ? p : null;

        /// <summary>Where the spray leaves the nozzle and which way it goes, as this machine can tell (the holder's hand and the way they face).</summary>
        public void SprayPose(out Vector3 origin, out Vector3 direction)
        {
            NetPlayer holder = Holder;
            direction = holder != null ? holder.transform.forward : transform.forward;
            origin = (holder != null ? holder.HoldPoint.position : transform.position) + direction * 0.25f;
            direction = (direction + Vector3.down * 0.35f).normalized;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (!IsServer) { return; }
            HazardTuning t = HazardTuning.Instance;
            _model = new ExtinguisherCharge(t.ChargeSeconds);
            _lost = new ItemRespawnRule(t.RespawnSeconds, t.LostDistance, -2f);
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        // ---------- the holder ----------

        /// <summary>Holder's machine, every frame: the trigger. While it is down the aim goes to the host a few times a second; letting go says stop once.</summary>
        public void OwnerUse(bool held, Transform eye)
        {
            if (!held)
            {
                if (_sending) { _sending = false; if (IsServer) { HostStop(); } else { StopRpc(); } }
                return;
            }
            if (Time.time < _nextSend && _sending) { return; }
            _sending = true;
            _nextSend = Time.time + HazardTuning.Instance.SprayKeepAlive;
            if (IsServer) { HostSpray(NetworkManager.LocalClientId, eye.position, eye.forward); }
            else { SprayRpc(eye.position, eye.forward); }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SprayRpc(Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
        {
            HostSpray(rpcParams.Receive.SenderClientId, origin, direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StopRpc(RpcParams rpcParams = default)
        {
            if (Item.IsHeld && Item.HolderClientId == rpcParams.Receive.SenderClientId) { HostStop(); }
        }

        // ---------- host ----------

        private void HostSpray(ulong sender, Vector3 origin, Vector3 direction)
        {
            // only the holder sprays, and only from about where the host knows them to be
            if (!Item.IsHeld || Item.HolderClientId != sender) { NetMetrics.Count("sprayRejected"); return; }
            NetPlayer holder = Holder;
            if (holder == null || !ReleasePoseRule.Accept(origin, holder.HoldPoint.position, NetTuning.Instance.ReleasePoseTolerance)) { NetMetrics.Count("sprayRejected"); return; }
            if (direction.sqrMagnitude < 0.01f) { return; }
            _origin = origin;
            _direction = direction.normalized;
            _sprayUntil = Time.time + HazardTuning.Instance.SprayTimeout;
        }

        private void HostStop() => _sprayUntil = 0f;

        /// <summary>Host: full again (the hook by the crate).</summary>
        public void HostRefill()
        {
            if (!IsServer || _model == null) { return; }
            _model.Refill();
            PublishCharge();
            NetMetrics.Count("extinguisherRefills");
            Debug.Log("[Hazard] the extinguisher was refilled");
        }

        /// <summary>Host: back on its hook, full (the street is reset between shifts).</summary>
        public void HostHome()
        {
            if (!IsServer || _model == null) { return; }
            _model.Refill();
            _sprayUntil = 0f;
            PublishCharge();
            Item.HostResetToHome();
            _lost.Reset();
        }

        private void PublishCharge()
        {
            byte shown = (byte)(Mathf.CeilToInt(_model.Fraction * 20f) * 5);
            if (_charge.Value != shown) { _charge.Value = shown; }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || _model == null) { return; }
            HazardTuning t = HazardTuning.Instance;
            bool spraying = Item.IsHeld && Time.time < _sprayUntil && !_model.Empty;
            if (spraying)
            {
                float used = _model.Spray(Time.fixedDeltaTime);
                // the spray lands on the ground a few metres along the aim
                Vector3 at = _origin + _direction * t.SprayReach;
                HazardNet net = HazardNet.Instance;
                if (net != null && used > 0f) { net.HostExtinguish(at, used); }
                PublishCharge();
                NetMetrics.Accumulate("spraySeconds", used);
            }
            if (_spraying.Value != spraying) { _spraying.Value = spraying; }

            GeneratorNet gen = GeneratorNet.Instance;
            Vector3 home = gen != null ? gen.transform.TransformPoint(t.HomeOffset) : transform.position;
            if (_lost.Tick(Time.fixedDeltaTime, Item.IsHeld, transform.position, home))
            {
                Debug.Log("[Hazard] the lost extinguisher goes back to its hook");
                HostHome();
            }
        }
    }
}
