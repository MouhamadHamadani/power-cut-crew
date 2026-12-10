# PowerCutCrew.Cables

Physics rope from generator to building: attach, detach, snap. May reference `Core`, `Net`, `Fuel`, `Generator` and `Localization`; `Buildings`, `Hazards`, `Characters`, `Street`, `Shift`, `Audio`, `Vfx`, `Editor` and the tests reference it.

- `CableModel` (plain C#, unit tested: grab, plug, snap, pop-out, respawn timers), `PlugRules` (may this plug go in), `CableNet` (thin; the rope is host-only, `SnapshotStream` sends it), `CableSpline` + `CableTubeMesh` (one tube per cable on every machine), `PowerSocket` / `SocketInteractable` (a socket of a vacant building is `Closed`: it refuses plugs and bots), `CableReel`. All numbers in `CableTuning`.
- `CoreLoopWorld` (spawns the core loop), the core-loop bots and `-verify` hooks, `CoreLoopShots` (`-shot coreloop`).

## Rating, heat and melting (Prompt 08)

- `CableHeatModel` (plain C#, unit tested): each cable carries the amps of the building it feeds; above its rating it heats by `base + (load / rating - 1) x perRatio` per second, at or below it (or unplugged / unpowered) it cools; at the melt heat it melts. `SecondsToMelt` prints the time-to-melt table. Numbers in `CableTuning` (heat, tier colours and thickness, warning stages 40 / 70 / 90).
- `CableNet` keeps the tier and the heat as two bytes of NetworkVariable (heat in steps of 2) and draws the look from them: the tube is thin white, medium orange or thick black, tints orange when warm, glows red when hot, smokes and throws sparks near the melt. A melt runs the snap path (`CableModel.Melt`): the generator end of the rope drops, the plug stays pinned in its socket (collider off, socket free), the building goes dark and the usual timers bring a fresh cable.
- A cable's rating belongs to its outlet (the upgrade), not to the cable object: a new cable on the reel has the outlet's tier. `CableReelTag` is the small "5A / 10A / 20A" tag by each outlet.

## Rope in the street (Prompt 16)

- The fresh coils of outlets 2 and 3 lie `CableTuning.UpperCoilBehind` (3.2 m) behind the generator, so they never lie on the lower coils, and are turned so the plug (the spiral's outer end) lies on the generator side. The rope's `SegmentSpring` is 4000 (stiff enough that drag round props does not read as stretch).
- `CableNet.PassThrough(collider)`: a collider every rope ignores (the shift manager's clipboard hooked outlet 1's rope); `ShiftWorld` registers it.
- A snap's cause (`[Cable] outlet N snap cause: ...`): the plug past the rope's length is always `holderN_dragged_past_reach`, else a hit in the last second (`hit_by_<object>`), else a player touching the rope, else `rope_stretched_in_reach`. Development builds also log a `snap probe` line: the two bodies at the broken joint, what they touch, and the holder's hand.
- Tests: `StreetCableTests` (Street_01: every outlet to every socket, the plug from any side, a cable carried across three plugged ones).
