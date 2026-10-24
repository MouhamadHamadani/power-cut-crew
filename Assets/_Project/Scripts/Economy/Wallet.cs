namespace PowerCutCrew.Economy
{
    /// <summary>The crew's money for the whole game session (plain C#, host only, unit tested). It never goes negative; it is kept as an exact number and shown rounded down.</summary>
    public class Wallet
    {
        public float Balance { get; private set; }

        public int Shown => (int)System.Math.Floor(Balance + 1e-4f);

        public void Set(float amount) => Balance = amount < 0f ? 0f : amount;

        /// <summary>Money comes in (a building paid). Negative amounts are ignored.</summary>
        public void Earn(float amount)
        {
            if (amount > 0f) { Balance += amount; }
        }

        public bool CanAfford(int price) => price >= 0 && Shown >= price;

        /// <summary>Pay a price. False (and nothing happens) when there is not enough.</summary>
        public bool TrySpend(int price)
        {
            if (!CanAfford(price)) { return false; }
            Balance -= price;
            if (Balance < 0f) { Balance = 0f; }
            return true;
        }
    }
}
