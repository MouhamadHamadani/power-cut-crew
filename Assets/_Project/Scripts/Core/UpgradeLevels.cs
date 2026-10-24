using System;

namespace PowerCutCrew.Core
{
    /// <summary>
    /// What the bought upgrades come to, as the systems that use them need it (resolved numbers, not levels). The economy implements it; the generator, the cables and
    /// the fuel tank read it through <see cref="UpgradeLevels.Current"/> so they do not reference the economy. Null means no shop: the tuning assets' own numbers.
    /// </summary>
    public interface IUpgradeLevels
    {
        /// <summary>How many generator outlets are open (the others are covered).</summary>
        int OutletCount { get; }

        /// <summary>The generator's rated amps.</summary>
        float RatedAmps { get; }

        /// <summary>The generator's tank (fuel units).</summary>
        float TankCapacity { get; }

        /// <summary>Multiplier on the cooling of a running generator (1 = the fan it came with).</summary>
        float CoolingFactor { get; }

        /// <summary>The tier of the cable on this outlet: 0 white 5 A, 1 orange 10 A, 2 black 20 A (counted from the start tier).</summary>
        int CableTier(int outlet);

        /// <summary>The rating of the cable on this outlet in amps.</summary>
        float CableAmps(int outlet);

        /// <summary>Raised on every machine when any level changes (a purchase, a new session, a preset).</summary>
        event Action Changed;
    }

    /// <summary>The upgrades of this process (the host's when two network managers live in one process, as in tests). Set by the economy.</summary>
    public static class UpgradeLevels
    {
        private static IUpgradeLevels _current;

        public static IUpgradeLevels Current
        {
            get
            {
                if (_current is UnityEngine.Object o && o == null) { _current = null; }   // its object was destroyed (a test world torn down)
                return _current;
            }
            set => _current = value;
        }
    }
}
