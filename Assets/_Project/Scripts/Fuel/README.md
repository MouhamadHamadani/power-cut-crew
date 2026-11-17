# PowerCutCrew.Fuel

Jerrycans, refill point, spills and fire.

Spills: pouring far from the cap loses fuel (`GeneratorTank.PourEfficiency`, set by Hazards) and raises `GeneratorTank.Spilled`; a can that lands hard spills some (`Hazards/CanSpillSensor`). The puddles and fire live in `PowerCutCrew.Hazards`.
