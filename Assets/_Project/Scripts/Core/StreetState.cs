namespace PowerCutCrew.Core
{
    /// <summary>What the street is doing, for the things that only look at it (lights, windows, mood). Set by the shift on every machine.</summary>
    public static class StreetState
    {
        /// <summary>The power cut is on: a shift is running, so the mains are off and only the generator lights anything.</summary>
        public static bool PowerCut { get; set; }

        /// <summary>The loaded street drives the ambient light, sun and fog itself (the dressed street); the shift HUD then leaves them alone.</summary>
        public static bool LightingManaged { get; set; }

        /// <summary>The main menu's live street (MenuBackdrop) is loaded: the audio plays a quiet night bed for it (Prompt 12).</summary>
        public static bool MenuBackdrop { get; set; }

        /// <summary>Realtime lights that are on outside the street's own lamps (a fire): they count against the street's light budget.</summary>
        public static int ExtraLights { get; set; }
    }
}
