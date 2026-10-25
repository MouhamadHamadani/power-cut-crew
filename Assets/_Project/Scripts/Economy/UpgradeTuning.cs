using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Economy
{
    /// <summary>Upgrade numbers: what each level gives and what it costs. Loaded from Resources/UpgradeTuning.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Upgrades", fileName = "UpgradeTuning")]
    public class UpgradeTuning : TuningConfig
    {
        private static UpgradeTuning _instance;

        public static UpgradeTuning Instance => _instance != null ? _instance : (_instance = Resources.Load<UpgradeTuning>("UpgradeTuning"));

        [Header("Outlets (cables that can be plugged in at once)")]
        public int[] OutletCounts = { 2, 3, 4 };
        [Tooltip("Price of each step up (2 to 3, 3 to 4).")]
        public int[] OutletPrices = { 250, 500 };

        [Header("Generator rating (amps)")]
        public float[] RatingAmps = { 10f, 15f, 25f };
        public int[] RatingPrices = { 300, 700 };

        [Header("Fuel tank")]
        public float[] TankCapacities = { 100f, 150f, 220f };
        public int[] TankPrices = { 120, 250 };

        [Header("Cooling fan")]
        [Tooltip("Extra cooling of a running generator per fan level (0.25 = +25 %).")]
        public float CoolingPerFanLevel = 0.25f;
        public int[] FanPrices = { 200, 400 };

        [Header("Cables (each outlet's cable is upgraded on its own)")]
        [Tooltip("Rating of each tier: white, orange, black.")]
        public float[] CableAmps = { 5f, 10f, 20f };
        [Tooltip("Price of each step up: to orange, to black.")]
        public int[] CablePrices = { 150, 400 };
        [Tooltip("The tier every cable starts on (0 = white 5 A).")]
        public int StartTier = 0;

        [Header("Balance")]
        [Tooltip("Every price in the tree is multiplied by this (rounded to 5). The one number that sets how many shifts the whole tree takes.")]
        public float PriceScale = 1f;

        [Header("Network")]
        [Tooltip("The shop is shown to everybody; this is how often (Hz) the host's wallet is published while money comes in.")]
        public float WalletSyncHz = 4f;

        private int[] Scaled(int[] prices)
        {
            var r = new int[prices.Length];
            for (int i = 0; i < r.Length; i++) { r[i] = Mathf.RoundToInt(prices[i] * PriceScale / 5f) * 5; }
            return r;
        }

        public UpgradeSettings ToSettings()
        {
            return new UpgradeSettings
            {
                OutletCounts = (int[])OutletCounts.Clone(),
                OutletPrices = Scaled(OutletPrices),
                RatingAmps = (float[])RatingAmps.Clone(),
                RatingPrices = Scaled(RatingPrices),
                TankCapacities = (float[])TankCapacities.Clone(),
                TankPrices = Scaled(TankPrices),
                CoolingPerFanLevel = CoolingPerFanLevel,
                FanPrices = Scaled(FanPrices),
                CableAmps = (float[])CableAmps.Clone(),
                CablePrices = Scaled(CablePrices),
                StartTier = StartTier,
            };
        }
    }
}
