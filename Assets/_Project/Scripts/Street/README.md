# PowerCutCrew.Street

The dressed street (`Scenes/Street_01`): only looks, on every machine, from state it already has. Nothing here is networked and nothing references this assembly except the editor setup and the tests.

- `StreetMood` (on the `StreetArt` root): the mains go off when the shift starts (`Core.StreetState.PowerCut`, set by `ShiftNet`): darker and cooler ambient, moon and fog, a cold grade; every powered building warms the picture up again (two global volumes, weights from `BuildingDress.Level`). Background windows that follow the mains go dark, the ones with their own generator stay lit (two shared materials, copied once at run time). It also keeps at most `StreetTuning.MaxRealtimeLights` (8) realtime lights on: the nearest to the camera of the lamps that have power (street lamps on the mains, one lamp per gameplay building that is lit while the grid powers that building, the generator's work lamp while it runs); the socket lamps count against the budget.
- `OverheadCables`: 30 to 60 dead wires between poles, facades and roofs, each a catenary (`Cables.CableSag`) drawn once into one mesh with the playable cables' `CableSpline` and `CableTubeMesh`. No physics, no colliders, never lower than 3.9 m. Playable cables glow a little (`CableTuning.IdleGlow`) so they are not mistaken for these.
- `Buildings.BuildingDress` (in the Buildings assembly, because `BuildingNet` looks for it): the dressed version of gameplay building i, standing where the networked building spawns; the networked building hides its grey box and keeps the collider and the rules. Its windows and sign light up from the building's replicated power, blink when the engine sputters and flicker when the neighbors are Angry.
- `StreetTuning` (`Config/Resources`): every number.

## Building it

`Editor/StreetSetup.Run` (menu **Power Cut Crew > Setup > Build Street_01**) makes `Street_01` from a fresh copy of `Street_Greybox` every time: the gameplay layout (anchors, ground, walls, obstacles) is the copy's and is not moved (`StreetTests` compares the two scenes). Everything added hangs under `StreetArt`. Solid things are only added further than 15.5 m from the generator, out of reach of the cables; everything nearer is without colliders. `Street_Greybox` is never written and still loads with `-scene Street_Greybox`.

Models come from `tools/blender` (`street.py`, `props.py`), road and pavement textures and the sky from Poly Haven (CC0, see `docs/ASSET_STATUS.md`).

`-perflog` (Net/`PerfLog`) writes fps lines every 10 s to `Logs/perf-*.txt`; add `-uncap` to measure without the 60 fps cap. `-shot street -shotdir <dir>` (Shift/`BetaShots`) takes the doc screenshots.
