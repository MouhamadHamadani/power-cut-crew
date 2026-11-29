using System;

namespace PowerCutCrew.Core
{
    /// <summary>
    /// What the flashlight looks like to the rest of the game, published by the local player's flashlight (Characters) and read by the HUD (Shift), the audio and the street's
    /// light budget. Static, like <see cref="StreetState"/>: there is one local player per machine.
    /// </summary>
    public static class FlashlightState
    {
        /// <summary>A local human player has a flashlight (the HUD shows its battery).</summary>
        public static bool Active;
        public static float Charge01 = 1f;
        public static bool On, Flickering, Locked, Blocked, Wanted;

        /// <summary>Realtime lights the flashlights of this machine have on right now (the local one and the nearest remote ones): they count in the street's light budget.</summary>
        public static int LightsOn;

        public enum Refusal { Locked, TooLow, HandsBusy }

        /// <summary>The toggle key was pressed: the light was switched on or off.</summary>
        public static event Action<bool> Clicked;

        /// <summary>The battery just died.</summary>
        public static event Action Died;

        /// <summary>A switch-on was refused (the HUD says why).</summary>
        public static event Action<Refusal> Refused;

        /// <summary>It was switched off because the hands got busy, or came back when they were free (the HUD says why).</summary>
        public static event Action<bool> HandsBusyChanged;

        public static void RaiseClicked(bool on) => Clicked?.Invoke(on);
        public static void RaiseDied() => Died?.Invoke();
        public static void RaiseRefused(Refusal why) => Refused?.Invoke(why);
        public static void RaiseHandsBusy(bool busy) => HandsBusyChanged?.Invoke(busy);

        public static void Reset()
        {
            Active = On = Flickering = Locked = Blocked = Wanted = false;
            Charge01 = 1f;
            LightsOn = 0;
        }
    }
}
