# PowerCutCrew.Core

Shared types, bootstrap and utilities. Every system assembly references this one.

- `TuningConfig`: base class of all tuning assets.
- `Interaction/`: `Interactable` (anything a player can interact with), `InteractionFocus` (what the local player looks at), `InteractionArbiter` (host-side exclusive claims).

- `GameSettings` (PlayerPrefs, whole-step volumes and sensitivity), `SoloMode` (requested + only while one player is connected) and `SoloTuning` (fewer simultaneous requests, lower breakdown chance, longer melt time; read by the host at the start of a shift and while a cable heats).
