# PowerCutCrew.Fuel

Jerrycans, refill point, spills and fire.

Spills: pouring far from the cap loses fuel (`GeneratorTank.PourEfficiency`, set by Hazards) and raises `GeneratorTank.Spilled`; a can that lands hard spills some (`Hazards/CanSpillSensor`). The puddles and fire live in `PowerCutCrew.Hazards`.

Pouring (Prompt 12): `PourRule` (plain C#) decides when a stream shows (a pour target, fuel in the can, tipped past `PourAngle`, held or over the tank) and how the can tips. The host sets the `FuelCan` pour state (`HostPouring`, replicated as one byte) on every pour tick and clears it after `PourHoldSeconds`. Numbers in `FuelTuning`.
