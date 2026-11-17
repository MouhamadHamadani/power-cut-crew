# PowerCutCrew.Hazards

Spills, fire and the extinguisher (Proposed in Prompt 10; every number in `HazardTuning`). Host-authoritative: the host runs the rules, every machine draws them from replicated state.

- `HazardModel` (plain C#, unit tested): fuel on the ground lies in puddles (they grow with what lands in them, at most 12, dry after 60 s). A spark within 1 m of a puddle's edge lights it (breaker bang, plug popping out, a melting cable); so does a generator hotter than 90 within 1.2 m. Fire walks to touching puddles after 1.5 s and burns out after 20 s. A fire within 2.5 m heats the generator by 2 a second; buildings within 7 m lose patience twice as fast. Nobody is hurt: players in a fire only stumble (45 % speed).
- Where fuel comes from: pouring from more than 2.2 m from the tank cap (`GeneratorTank.PourEfficiency`, up to 60 % lost at twice the distance), and a nearly full can landing faster than 4.2 m/s (`CanSpillSensor`).
- `HazardNet` (spawned at the generator by `HazardWorld`): the puddles go out as one small `NetworkList` (id, position, radius, burning), written only on a change, so a late joiner sees them; each machine draws the puddle decals, one flickering fire light (counted against the street's light budget), and slows its own player in a fire. Events for sound and effects: `Spilled`, `Ignited`, `PutOut`, `Stumbled`.
- `Extinguisher`: a grabbable item (index 60, ignored by the wander bots). Holding the use button sprays: the holder sends the aim a few times a second, the host checks the holder and the pose (`ReleasePoseRule`), empties the 6 s charge and puts out what lies 3 m ahead (1.3 m radius, about 1.6 s per fire). `ExtinguisherRefill` is the hook by the crate. A lost extinguisher is back on its hook after 30 s.
- `HazardBot`: the bot nearest to the extinguisher fetches it when something burns, sprays the nearest fire, refills it when empty and puts it down when all is out.
- `-hazards off` spawns nothing; `-spill -spillat <s>` makes a puddle by the generator that many seconds into each shift and sparks it 1.5 s later (the fire bot run).
- Prefabs and the HUD pieces are built by `Editor/BuildingsSetup.RunBeta`.
