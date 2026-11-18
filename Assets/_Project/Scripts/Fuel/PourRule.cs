namespace PowerCutCrew.Fuel
{
    /// <summary>Where a pour goes, as the host decides it in the tank's hold tick and every machine draws it.</summary>
    public enum PourTarget : byte { None = 0, Tank = 1, Ground = 2 }

    /// <summary>
    /// When a can shows a fuel stream (Prompt 12: the orange ribbon). Only while it is genuinely pouring: the host says a pour is running (the tank's hold interaction moved
    /// fuel this moment), the can has fuel, it is tipped past the pour angle, and it is in a player's hands or over the tank. Carrying, holding it up, a can resting on its
    /// side, a thrown or dropped can, the moment after a pour, and a spill when a can lands hard never show a stream.
    /// </summary>
    public static class PourRule
    {
        public static bool ShowStream(PourTarget pouring, float tiltDegrees, float pourAngle, float fuel, bool held, bool overTank)
        {
            return pouring != PourTarget.None && fuel > 0.001f && tiltDegrees >= pourAngle && (held || overTank);
        }

        /// <summary>The can's tilt one frame on: towards the pour tilt while pouring, back to upright otherwise.</summary>
        public static float Tilt(float current, bool pouring, float pourTilt, float speed, float dt)
        {
            float target = pouring ? pourTilt : 0f;
            float step = speed * dt;
            return current < target ? System.Math.Min(target, current + step) : System.Math.Max(target, current - step);
        }
    }
}
