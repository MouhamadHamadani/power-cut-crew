# PowerCutCrew.Net

Sessions, Steam lobbies, networked players, grabbable physics items, the snapshot stream for many-body physics, bots and run metrics. See `docs/NETWORKING.md`.
May reference only `Core` and `Localization`; every assembly except `Core` and `Localization` references it.

- `NetSession`: start host / client over Local (UDP) or Steam, approval (`ConnectionRules`), scene flow (unloads extra scenes such as the menu backdrop first), spawning, disconnects.
- `Players/`: `NetPlayer` (slot, name, requests to the host, `HandPoint(style)` for the hold styles, look pitch as one byte `HandPitch`, `FlashlightOn`), `PlayerController` (owner movement and the interaction raycast), input sources (`HumanInput`, bot input), `HoldRegistry` (the host ticks hold interactions: pour, fill).
- `Items/`: `NetworkPhysicsItem` (host simulated, the holder sees a local copy in the hand; held items live on `HeldLayer`, Ignore Raycast, which no `PlayerController` collides with, so a carried item never blocks anybody; it still hits the world and cables), `ReleasePoseRule` (the host trusts the holder's hand pose within 2.5 m). A spring-held item (the plug) hangs from the holder's `HoldBody`, which starts at the item and moves at most `NetTuning.HoldBodyMaxSpeed`; the spring pulls toward a point at most `HoldSpringMaxLead` ahead. Every item's NetworkTransform uses `NetTuning.ItemPositionThreshold` / `ItemRotationThreshold`.
- `Snapshots/`: `SnapshotCodec`, `SnapshotInterpolator`, `SnapshotStream` (use this for cables and chains; `Label` names it in the upload breakdown).
- `Bots/`, `Verification/` (`-verify`, the late-join assertion), `NetMetrics`, `UploadBreakdown` (development builds: every byte the machine sends, by category, in `net-metrics-*.json`), `PerfLog` (`-perflog`), `NetDebugOverlay` (F1, development builds).
