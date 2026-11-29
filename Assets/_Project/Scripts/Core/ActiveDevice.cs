using UnityEngine;
using UnityEngine.InputSystem;

namespace PowerCutCrew.Core
{
    /// <summary>Which device the player used last (keyboard and mouse, or a gamepad): the HUD shows key names for it.</summary>
    public static class ActiveDevice
    {
        public static bool Gamepad { get; private set; }

        private static int _frame = -1;

        /// <summary>Call once a frame by anything that shows key names (cheap; repeated calls in the same frame do nothing).</summary>
        public static void Tick()
        {
            if (_frame == Time.frameCount) { return; }
            _frame = Time.frameCount;
            Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (pad != null && pad.wasUpdatedThisFrame) { Gamepad = true; }
            else if ((kb != null && kb.wasUpdatedThisFrame) || (mouse != null && mouse.wasUpdatedThisFrame && mouse.delta.ReadValue().sqrMagnitude > 0f)) { Gamepad = false; }
        }

        /// <summary>The key or button name of an action for the active device: a pair such as ("F", "Y").</summary>
        public static string Name(string keyboard, string gamepad) { Tick(); return Gamepad ? gamepad : keyboard; }
    }
}
