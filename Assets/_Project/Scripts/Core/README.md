# PowerCutCrew.Core

Shared types, settings and small rules that several systems need. Every system assembly references this one; it references none of ours.

- `TuningConfig`: base class of all tuning assets (every type has an asset in `Config/Resources`; `Power Cut Crew > Setup > Tuning assets` makes a missing one, a test checks it).
- `Interaction/`: `Interactable` (anything a player can interact with; `IsHold` for pour / fill), `InteractionFocus` (what the local player looks at), `InteractionArbiter` (host-side exclusive claims).
- `GameSettings` (PlayerPrefs: volumes, sensitivity, invert Y, Reduce motion, the tutorial flag `TutorialSeen`), `SoloMode` and `SoloTuning`, `BuildInfo.Version` (menu, logs, the network handshake), `ActiveDevice` (keyboard or gamepad, for the key names in the HUD).
- `IUpgradeLevels` / `UpgradeLevels.Current`: how Generator, Cables and Fuel read the upgrade levels without referencing Economy.
- `StreetState` (power cut, menu backdrop), `SurfaceTag`, `Billboard`.

## Beta 0.2

- `HoldStyleTuning`: per item kind, one hand (right) or both; a pouring can is two-handed. `HandsRig`, `CrewAvatar` and the host's item follow all read it (`Net.NetPlayer.HandPoint(style)`).
- `FlashlightModel` (plain C#, unit tested: battery, drain, recharge, flicker when low, a 3 s lockout after it dies) with `FlashlightTuning`; `FlashlightState` (is the local light on, how many lights count against the street's light budget).
- `ScreenAvoid`: screen rectangles markers fade over (the generator panel).
