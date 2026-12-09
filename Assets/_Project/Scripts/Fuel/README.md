# PowerCutCrew.Fuel

Jerrycans, the fuel drum and the refill point. May reference `Core` and `Net`; `Generator`, `Cables`, `Hazards`, `Shift`, `Audio`, `Vfx`, `Editor` and the tests reference it.

- `FuelContainer` (plain C#, unit tested), `FuelCan` (a grabbable can; pour and fill are hold interactions), `FuelDrum` (fills cans; drips). The tank they pour into is `Generator.GeneratorTank`. Numbers in `FuelTuning`.

Spills: pouring far from the cap loses fuel (`GeneratorTank.PourEfficiency`, set by Hazards) and raises `GeneratorTank.Spilled`; a can that lands hard spills some (`Hazards/CanSpillSensor`). The puddles and fire live in `PowerCutCrew.Hazards`.

Pouring (Prompt 12): `PourRule` (plain C#) decides when a stream shows (a pour target, fuel in the can, tipped past `PourAngle`, held or over the tank) and how the can tips. The host sets the `FuelCan` pour state (`HostPouring`, replicated as one byte) on every pour tick and clears it after `PourHoldSeconds`. Numbers in `FuelTuning`.
