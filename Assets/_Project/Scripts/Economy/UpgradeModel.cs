using System;

namespace PowerCutCrew.Economy
{
    public enum PurchaseResult : byte
    {
        Ok,
        Unknown,
        MaxLevel,
        /// <summary>Needs something else first (a cable needs its outlet).</summary>
        Locked,
        NotEnoughMoney,
        /// <summary>Only the host buys.</summary>
        NotTheHost,
        /// <summary>The shop is closed (a shift is running).</summary>
        ShopClosed,
    }

    /// <summary>
    /// The upgrade levels and the rules for buying them (plain C#, host only, unit tested): price, maximum level, prerequisites (a cable needs its outlet), money. Everything the
    /// game needs from the levels comes out as a resolved number (<see cref="OutletCount"/>, <see cref="RatedAmps"/>, <see cref="CableAmps"/> ...).
    /// </summary>
    public class UpgradeModel
    {
        private readonly UpgradeSettings _s;
        private readonly int[] _level = new int[UpgradeId.Count];

        public UpgradeModel(UpgradeSettings settings)
        {
            _s = settings;
            Reset();
        }

        public UpgradeSettings Settings => _s;

        public int Level(int id) => id >= 0 && id < UpgradeId.Count ? _level[id] : 0;

        /// <summary>The level a purchase of this upgrade stops at.</summary>
        public int MaxLevel(int id)
        {
            int[] prices = Prices(id);
            return prices != null ? prices.Length : 0;
        }

        private int[] Prices(int id)
        {
            switch (id)
            {
                case UpgradeId.Outlets: return _s.OutletPrices;
                case UpgradeId.Rating: return _s.RatingPrices;
                case UpgradeId.Tank: return _s.TankPrices;
                case UpgradeId.Fan: return _s.FanPrices;
                default: return UpgradeId.IsCable(id) ? CableSteps : null;
            }
        }

        /// <summary>The cable price steps still ahead of the start tier (a cable that starts orange has one step left, to black).</summary>
        private int[] CableSteps
        {
            get
            {
                int skip = Math.Max(0, Math.Min(_s.CablePrices.Length, _s.StartTier));
                var steps = new int[_s.CablePrices.Length - skip];
                Array.Copy(_s.CablePrices, skip, steps, 0, steps.Length);
                return steps;
            }
        }

        /// <summary>The price of the next level, or -1 when there is none (maxed or unknown).</summary>
        public int NextPrice(int id)
        {
            int[] prices = Prices(id);
            if (prices == null) { return -1; }
            int level = Level(id);
            return level < prices.Length ? prices[level] : -1;
        }

        public bool IsMaxed(int id) => Prices(id) != null && Level(id) >= MaxLevel(id);

        /// <summary>The sum of every price in the tree.</summary>
        public int TotalCost()
        {
            int sum = 0;
            for (int id = 0; id < UpgradeId.Count; id++)
            {
                int[] prices = Prices(id);
                if (prices != null) { foreach (int p in prices) { sum += p; } }
            }
            return sum;
        }

        /// <summary>Is it possible to buy this now with this money? The reason when not.</summary>
        public PurchaseResult Check(int id, int money)
        {
            if (Prices(id) == null) { return PurchaseResult.Unknown; }
            if (IsMaxed(id)) { return PurchaseResult.MaxLevel; }
            if (UpgradeId.IsCable(id) && UpgradeId.CableOutlet(id) >= OutletCount) { return PurchaseResult.Locked; }
            if (money < NextPrice(id)) { return PurchaseResult.NotEnoughMoney; }
            return PurchaseResult.Ok;
        }

        /// <summary>Buy it: checks, takes the price from the wallet and raises the level. Nothing changes unless the result is Ok.</summary>
        public PurchaseResult TryBuy(int id, Wallet wallet)
        {
            PurchaseResult r = Check(id, wallet.Shown);
            if (r != PurchaseResult.Ok) { return r; }
            if (!wallet.TrySpend(NextPrice(id))) { return PurchaseResult.NotEnoughMoney; }
            _level[id]++;
            return PurchaseResult.Ok;
        }

        public void SetLevel(int id, int level)
        {
            if (id < 0 || id >= UpgradeId.Count) { return; }
            _level[id] = Math.Max(0, Math.Min(MaxLevel(id), level));
        }

        public void Reset()
        {
            Array.Clear(_level, 0, _level.Length);
        }

        // ---------- what the levels come to ----------

        public int OutletCount => _s.OutletCounts[Math.Min(Level(UpgradeId.Outlets), _s.OutletCounts.Length - 1)];
        public float RatedAmps => _s.RatingAmps[Math.Min(Level(UpgradeId.Rating), _s.RatingAmps.Length - 1)];
        public float TankCapacity => _s.TankCapacities[Math.Min(Level(UpgradeId.Tank), _s.TankCapacities.Length - 1)];
        public float CoolingFactor => 1f + _s.CoolingPerFanLevel * Level(UpgradeId.Fan);

        public int CableTier(int outlet)
        {
            if (outlet < 0 || outlet >= UpgradeId.CableSlots) { return Math.Max(0, _s.StartTier); }
            return Math.Min(_s.CableAmps.Length - 1, _s.StartTier + Level(UpgradeId.Cable0 + outlet));
        }

        public float CableAmps(int outlet) => _s.CableAmps[CableTier(outlet)];

        /// <summary>What this upgrade comes to at a level, as a number to show: outlets, amps, fuel, extra cooling in percent, cable amps.</summary>
        public float ValueAt(int id, int level)
        {
            level = Math.Max(0, Math.Min(MaxLevel(id), level));
            switch (id)
            {
                case UpgradeId.Outlets: return _s.OutletCounts[Math.Min(level, _s.OutletCounts.Length - 1)];
                case UpgradeId.Rating: return _s.RatingAmps[Math.Min(level, _s.RatingAmps.Length - 1)];
                case UpgradeId.Tank: return _s.TankCapacities[Math.Min(level, _s.TankCapacities.Length - 1)];
                case UpgradeId.Fan: return (1f + _s.CoolingPerFanLevel * level) * 100f;   // cooling power as a percentage of the fan it came with: 100, 125, 150
                default: return _s.CableAmps[Math.Min(_s.CableAmps.Length - 1, _s.StartTier + level)];
            }
        }

        /// <summary>The levels as a string for the logs: "outlets 1, rating 0, ...".</summary>
        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            for (int id = 0; id < UpgradeId.Count; id++) { sb.Append(UpgradeId.Name(id)).Append(' ').Append(_level[id]).Append(id < UpgradeId.Count - 1 ? ", " : ""); }
            return sb.ToString();
        }
    }
}
