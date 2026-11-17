using System;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Economy
{
    /// <summary>The upgrade levels as one small NetworkVariable: a byte per upgrade.</summary>
    public struct UpgradeLevelsData : INetworkSerializable, IEquatable<UpgradeLevelsData>
    {
        public byte Outlets, Rating, Tank, Fan, Cable0, Cable1, Cable2, Cable3;

        public byte Get(int id)
        {
            switch (id)
            {
                case UpgradeId.Outlets: return Outlets;
                case UpgradeId.Rating: return Rating;
                case UpgradeId.Tank: return Tank;
                case UpgradeId.Fan: return Fan;
                case UpgradeId.Cable0: return Cable0;
                case UpgradeId.Cable0 + 1: return Cable1;
                case UpgradeId.Cable0 + 2: return Cable2;
                default: return Cable3;
            }
        }

        public void Set(int id, byte level)
        {
            switch (id)
            {
                case UpgradeId.Outlets: Outlets = level; break;
                case UpgradeId.Rating: Rating = level; break;
                case UpgradeId.Tank: Tank = level; break;
                case UpgradeId.Fan: Fan = level; break;
                case UpgradeId.Cable0: Cable0 = level; break;
                case UpgradeId.Cable0 + 1: Cable1 = level; break;
                case UpgradeId.Cable0 + 2: Cable2 = level; break;
                default: Cable3 = level; break;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Outlets);
            serializer.SerializeValue(ref Rating);
            serializer.SerializeValue(ref Tank);
            serializer.SerializeValue(ref Fan);
            serializer.SerializeValue(ref Cable0);
            serializer.SerializeValue(ref Cable1);
            serializer.SerializeValue(ref Cable2);
            serializer.SerializeValue(ref Cable3);
        }

        public bool Equals(UpgradeLevelsData o) =>
            Outlets == o.Outlets && Rating == o.Rating && Tank == o.Tank && Fan == o.Fan && Cable0 == o.Cable0 && Cable1 == o.Cable1 && Cable2 == o.Cable2 && Cable3 == o.Cable3;
    }

    /// <summary>
    /// The upgrades on the network. The host owns the session's wallet and the levels (<see cref="UpgradeModel"/>); every machine keeps its own copy of the model, filled from
    /// one small NetworkVariable, so the numbers the game needs (outlets, rating, tank, fan, each cable's tier) come out the same everywhere and a late joiner gets them with
    /// the spawn. A purchase is a request: only the host buys, a client's request is refused with a reason. The same object tells everybody whether the shop is open.
    /// </summary>
    public class UpgradeNet : NetworkBehaviour, IUpgradeLevels
    {
        /// <summary>The upgrades of this process (the host's when two network managers live in one process, as in tests).</summary>
        public static UpgradeNet Instance { get; private set; }

        private readonly NetworkVariable<UpgradeLevelsData> _levels = new NetworkVariable<UpgradeLevelsData>();
        private readonly NetworkVariable<bool> _shopOpen = new NetworkVariable<bool>(false);

        private static bool _launchPresetsUsed;

        private UpgradeModel _model;
        private Wallet _wallet;

        public event Action Changed;

        /// <summary>Host: somebody bought this upgrade (id, new level).</summary>
        public static event Action<int, int> Bought;

        /// <summary>Every machine: an upgrade was bought (the levels changed during the session).</summary>
        public static event Action Upgraded;

        /// <summary>Everybody who asked: a request came back refused.</summary>
        public static event Action<PurchaseResult> Refused;

        /// <summary>Host: may anything be bought right now? The shift sets it (only between shifts).</summary>
        public Func<bool> ShopAllowed;

        public UpgradeModel Model => _model;
        public Wallet Wallet => _wallet;
        public bool ShopOpen => _shopOpen.Value;

        /// <summary>-upgrades off: no shop, the levels stay at the start.</summary>
        public static bool Disabled => LaunchArgs.Get("-upgrades") == "off";

        public int Level(int id) => _model != null ? _model.Level(id) : 0;
        public int OutletCount => _model != null ? _model.OutletCount : 2;
        public float RatedAmps => _model != null ? _model.RatedAmps : 10f;
        public float TankCapacity => _model != null ? _model.TankCapacity : 100f;
        public float CoolingFactor => _model != null ? _model.CoolingFactor : 1f;
        public int CableTier(int outlet) => _model != null ? _model.CableTier(outlet) : 0;
        public float CableAmps(int outlet) => _model != null ? _model.CableAmps(outlet) : 5f;

        private void EnsureModel()
        {
            if (_model == null) { _model = new UpgradeModel(UpgradeTuning.Instance.ToSettings()); }
        }

        private void Awake() => EnsureModel();

        public override void OnNetworkSpawn()
        {
            EnsureModel();
            // the host's instance wins if two network managers live in one process (in-process tests)
            if (IsServer || Instance == null || !Instance.IsServer)
            {
                Instance = this;
                UpgradeLevels.Current = this;
            }
            if (IsServer)
            {
                _wallet = new Wallet();
                if (!_launchPresetsUsed)
                {
                    // -money and -upgradelevels start the first session of this process only: a new session (quit to the menu, host again) starts from zero
                    _launchPresetsUsed = true;
                    _wallet.Set(LaunchArgs.GetFloat("-money", 0f));
                    ApplyPresets(LaunchArgs.Get("-upgradelevels"));
                }
                Publish();
                Debug.Log($"[Upgrades] session starts: wallet {_wallet.Shown}, levels {_model.Describe()}{(Disabled ? " (shop off)" : "")}");
            }
            else
            {
                Pull();
                _levels.OnValueChanged += (previous, now) => { Pull(); if (Instance == this) { Upgraded?.Invoke(); } };
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) { Instance = null; }
            if (UpgradeLevels.Current == (IUpgradeLevels)this) { UpgradeLevels.Current = null; }
        }

        /// <summary>-upgradelevels outlets=2,rating=1,cable0=2: levels bought (0 = none), for tests and screenshots.</summary>
        public void ApplyPresets(string spec)
        {
            if (string.IsNullOrEmpty(spec)) { return; }
            foreach (string part in spec.Split(','))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2 || !int.TryParse(kv[1], out int level)) { continue; }
                if (kv[0].Trim().ToLowerInvariant() == "cables")
                {
                    for (int i = 0; i < UpgradeId.CableSlots; i++) { _model.SetLevel(UpgradeId.Cable0 + i, level); }
                    continue;
                }
                int id = UpgradeId.Parse(kv[0].Trim());
                if (id >= 0) { _model.SetLevel(id, level); }
            }
        }

        // ---------- host ----------

        private void Publish()
        {
            var data = new UpgradeLevelsData();
            for (int id = 0; id < UpgradeId.Count; id++) { data.Set(id, (byte)_model.Level(id)); }
            if (!data.Equals(_levels.Value)) { _levels.Value = data; }
            Changed?.Invoke();
        }

        private void Pull()
        {
            UpgradeLevelsData data = _levels.Value;
            for (int id = 0; id < UpgradeId.Count; id++) { _model.SetLevel(id, data.Get(id)); }
            Changed?.Invoke();
        }

        /// <summary>Host: the shop page opens or closes for everybody.</summary>
        public void HostSetShop(bool open)
        {
            if (IsServer && _shopOpen.Value != open) { _shopOpen.Value = open; }
        }

        /// <summary>Host: buy an upgrade with the session's money. Anything but Ok changes nothing.</summary>
        public PurchaseResult HostTryBuy(int id)
        {
            if (!IsServer || _model == null) { Debug.Log($"[Upgrades] {UpgradeId.Name(id)} not bought here: server {IsServer}, model {_model != null}"); return PurchaseResult.NotTheHost; }
            if (Disabled || (ShopAllowed != null && !ShopAllowed())) { return Count(PurchaseResult.ShopClosed, id); }
            int price = _model.NextPrice(id);
            PurchaseResult r = _model.TryBuy(id, _wallet);
            if (r != PurchaseResult.Ok) { return Count(r, id); }
            Publish();
            NetMetrics.Count("upgradesBought");
            NetMetrics.Count("upgrade_" + UpgradeId.Name(id));
            Debug.Log($"[Upgrades] bought {UpgradeId.Name(id)} level {_model.Level(id)} for {price}: wallet {_wallet.Shown}, outlets {_model.OutletCount}, rating {_model.RatedAmps:F0} A, tank {_model.TankCapacity:F0}, fan x{_model.CoolingFactor:F2}, cables {_model.CableAmps(0):F0}/{_model.CableAmps(1):F0}/{_model.CableAmps(2):F0}/{_model.CableAmps(3):F0} A");
            Bought?.Invoke(id, _model.Level(id));
            Upgraded?.Invoke();
            return PurchaseResult.Ok;
        }

        private static PurchaseResult Count(PurchaseResult r, int id)
        {
            NetMetrics.Count("buyRefused_" + r);
            Debug.Log($"[Upgrades] refused {UpgradeId.Name(id)}: {r}");
            return r;
        }

        // ---------- requests ----------

        /// <summary>Anybody: ask to buy. The host does it; a client's request is refused (only the host buys).</summary>
        public void RequestBuy(int id)
        {
            // not "Refused?.Invoke(HostTryBuy(id))": with nobody listening, ?. skips its arguments and nothing was ever bought (Prompt 11, bug 3)
            if (IsServer) { Report(HostTryBuy(id)); return; }
            BuyRpc((byte)id);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void BuyRpc(byte id, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != NetworkManager.ServerClientId)
            {
                Count(PurchaseResult.NotTheHost, id);
                RefusedRpc((byte)PurchaseResult.NotTheHost, RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }
            Report(HostTryBuy(id));
        }

        private static void Report(PurchaseResult result)
        {
            if (result != PurchaseResult.Ok) { Refused?.Invoke(result); }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void RefusedRpc(byte reason, RpcParams rpcParams)
        {
            Refused?.Invoke((PurchaseResult)reason);
        }
    }
}
