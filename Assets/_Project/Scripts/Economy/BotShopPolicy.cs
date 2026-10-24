namespace PowerCutCrew.Economy
{
    /// <summary>
    /// What a shopping bot buys next (plain C#, unit tested): the upgrade of the cable that melted or was overloaded the most, otherwise the rating, then the tank, the outlets,
    /// the fan and the other cables. Returns -1 when it can afford nothing it wants.
    /// </summary>
    public static class BotShopPolicy
    {
        /// <param name="meltsByOutlet">How many times the cable on each outlet melted this shift.</param>
        /// <param name="peakOverloadByOutlet">The highest load / rating ratio the cable on each outlet saw this shift.</param>
        public static int Choose(UpgradeModel model, int money, int[] meltsByOutlet, float[] peakOverloadByOutlet)
        {
            int worst = -1;
            float worstScore = 0f;
            for (int o = 0; o < UpgradeId.CableSlots; o++)
            {
                float melts = meltsByOutlet != null && o < meltsByOutlet.Length ? meltsByOutlet[o] : 0f;
                float over = peakOverloadByOutlet != null && o < peakOverloadByOutlet.Length ? peakOverloadByOutlet[o] : 0f;
                float score = melts * 10f + (over > 1.05f ? over : 0f);
                if (score > worstScore && model.Check(UpgradeId.Cable0 + o, money) == PurchaseResult.Ok) { worstScore = score; worst = o; }
            }
            if (worst >= 0) { return UpgradeId.Cable0 + worst; }
            int[] order = { UpgradeId.Rating, UpgradeId.Tank, UpgradeId.Outlets, UpgradeId.Fan, UpgradeId.Cable0, UpgradeId.Cable0 + 1, UpgradeId.Cable0 + 2, UpgradeId.Cable0 + 3 };
            foreach (int id in order)
            {
                if (model.Check(id, money) == PurchaseResult.Ok) { return id; }
            }
            return -1;
        }
    }
}
