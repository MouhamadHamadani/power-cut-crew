using System;
using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>The numbers of the flashlight battery (filled from <see cref="FlashlightTuning"/>, or by tests).</summary>
    public struct FlashlightSettings
    {
        /// <summary>Seconds from full to empty while on.</summary>
        public float DrainSeconds;
        /// <summary>The recharge while off is this many times slower than the drain.</summary>
        public float RechargeSlowdown;
        /// <summary>Below this charge (0..1) the light flickers.</summary>
        public float FlickerBelow;
        /// <summary>After it dies the light cannot be switched on for this long (s).</summary>
        public float DeadLockSeconds;
        /// <summary>The least charge (0..1) the light needs to be switched on.</summary>
        public float MinChargeToSwitchOn;

        public static FlashlightSettings Defaults => new FlashlightSettings { DrainSeconds = 90f, RechargeSlowdown = 1.5f, FlickerBelow = 0.2f, DeadLockSeconds = 3f, MinChargeToSwitchOn = 0.1f };
    }

    /// <summary>What a tick of the flashlight did.</summary>
    [Flags]
    public enum FlashlightEvent { None = 0, SwitchedOn = 1, SwitchedOff = 2, Died = 4, Blocked = 8, Unblocked = 16 }

    /// <summary>
    /// The flashlight's battery (plain C#, unit tested). It drains while on and recharges (slower) while off; it flickers when low; when it dies it cannot be switched on again for a
    /// moment, and a minimum charge is needed to switch it on. While the hands are busy (a two-handed item, a pour) it is off, and it comes back on by itself when they are free,
    /// if the player had it on.
    /// </summary>
    public class FlashlightModel
    {
        private readonly FlashlightSettings _s;
        private bool _wanted;
        private bool _blocked;

        public FlashlightModel(FlashlightSettings settings, float charge01 = 1f)
        {
            _s = settings;
            Charge = Mathf.Clamp01(charge01);
        }

        /// <summary>Battery, 0..1.</summary>
        public float Charge { get; private set; }

        /// <summary>The light is shining right now.</summary>
        public bool On { get; private set; }

        /// <summary>The player wants it on (it may be off anyway: blocked by the hands, or dead).</summary>
        public bool Wanted => _wanted;

        public bool Blocked => _blocked;

        /// <summary>Seconds left of the lock after the light died.</summary>
        public float LockLeft { get; private set; }

        public bool Locked => LockLeft > 0f;

        /// <summary>The light is low and should flicker.</summary>
        public bool Flickering => On && Charge < _s.FlickerBelow;

        public float RechargeSeconds => _s.DrainSeconds * _s.RechargeSlowdown;

        /// <summary>The toggle key: switch on (when allowed) or off. Returns false when a switch-on was refused (dead lock, too little charge, hands busy).</summary>
        public bool Toggle()
        {
            if (_wanted)
            {
                _wanted = false;
                On = false;
                return true;
            }
            if (Locked || Charge < _s.MinChargeToSwitchOn || _blocked) { return false; }
            _wanted = true;
            On = true;
            return true;
        }

        public FlashlightEvent Tick(float dt, bool handsBusy)
        {
            FlashlightEvent events = FlashlightEvent.None;
            if (LockLeft > 0f) { LockLeft = Mathf.Max(0f, LockLeft - dt); }
            if (handsBusy != _blocked)
            {
                _blocked = handsBusy;
                events |= handsBusy ? FlashlightEvent.Blocked : FlashlightEvent.Unblocked;
            }
            bool shouldBeOn = _wanted && !_blocked && !Locked;
            if (shouldBeOn && !On) { On = true; events |= FlashlightEvent.SwitchedOn; }
            else if (!shouldBeOn && On) { On = false; events |= FlashlightEvent.SwitchedOff; }

            if (On)
            {
                Charge = Mathf.Max(0f, Charge - dt / Mathf.Max(0.01f, _s.DrainSeconds));
                if (Charge <= 0f)
                {
                    On = false;
                    _wanted = false;
                    LockLeft = _s.DeadLockSeconds;
                    events |= FlashlightEvent.Died | FlashlightEvent.SwitchedOff;
                }
            }
            else
            {
                Charge = Mathf.Min(1f, Charge + dt / Mathf.Max(0.01f, RechargeSeconds));
            }
            return events;
        }
    }
}
