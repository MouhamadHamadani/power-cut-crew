namespace PowerCutCrew.Economy
{
    /// <summary>The things that can be bought. The number is the id used on the wire and in <c>-upgradelevels</c>.</summary>
    public static class UpgradeId
    {
        public const int Outlets = 0;
        public const int Rating = 1;
        public const int Tank = 2;
        public const int Fan = 3;
        public const int Cable0 = 4;   // the cable on outlet 0; the other three follow
        public const int Count = 8;
        public const int CableSlots = 4;

        public static bool IsCable(int id) => id >= Cable0 && id < Count;
        public static int CableOutlet(int id) => id - Cable0;

        /// <summary>The key part of the strings and of <c>-upgradelevels</c>: "outlets", "rating", "tank", "fan", "cable0".."cable3".</summary>
        public static string Name(int id)
        {
            switch (id)
            {
                case Outlets: return "outlets";
                case Rating: return "rating";
                case Tank: return "tank";
                case Fan: return "fan";
                default: return "cable" + (id - Cable0);
            }
        }

        public static int Parse(string name)
        {
            for (int i = 0; i < Count; i++)
            {
                if (string.Equals(Name(i), name, System.StringComparison.OrdinalIgnoreCase)) { return i; }
            }
            return -1;
        }
    }

    /// <summary>Every upgrade number as plain values (built from the UpgradeTuning asset, or by tests).</summary>
    public struct UpgradeSettings
    {
        public int[] OutletCounts;       // the outlets at each level: 2, 3, 4
        public int[] OutletPrices;       // the price of each step up: 250, 500
        public float[] RatingAmps;       // 10, 15, 25
        public int[] RatingPrices;
        public float[] TankCapacities;   // 100, 150, 220
        public int[] TankPrices;
        public float CoolingPerFanLevel; // +25 % per level
        public int[] FanPrices;
        public float[] CableAmps;        // per tier: 5, 10, 20
        public int[] CablePrices;        // the price of each step up: 150 (to orange), 400 (to black)
        public int StartTier;            // the tier every cable starts on (0 = white)

        public static UpgradeSettings Defaults => new UpgradeSettings
        {
            OutletCounts = new[] { 2, 3, 4 },
            OutletPrices = new[] { 250, 500 },
            RatingAmps = new[] { 10f, 15f, 25f },
            RatingPrices = new[] { 300, 700 },
            TankCapacities = new[] { 100f, 150f, 220f },
            TankPrices = new[] { 120, 250 },
            CoolingPerFanLevel = 0.25f,
            FanPrices = new[] { 200, 400 },
            CableAmps = new[] { 5f, 10f, 20f },
            CablePrices = new[] { 150, 400 },
            StartTier = 0,
        };
    }
}
