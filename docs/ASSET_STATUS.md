# Asset status (ledger)

Updated 2026-11-15 (Prompt 10, Beta 0.1). One row per asset or asset group that is **in the build**. The zero-cost rule holds:
everything is CC0, OFL, or made by our own scripts. Third-party rows are mirrored in `docs/THIRD_PARTY.md` and shown on the
credits screen (`LedgerTests` checks both, and that every file under `Assets/_Project/Audio`, `Art/Models` and `Art/Textures`
is covered by a `Files` pattern below; since Prompt 12 also `Art/Brand` and `Art/UI`).

Columns: **Files** are patterns relative to `Assets/_Project/` (`*` matches anything, also `/`). **Status** is `final` or
`placeholder`; a placeholder says what replaces it. **Ours** = made by a script in `tools/`, no license, no attribution.

## Third-party assets in the build

| Name | Source | License | Date | Files | Status | Replaced by |
|---|---|---|---|---|---|---|
| Kenney Impact Sounds 1.0 (52 of its 130 clips, for wrench hits and clangs, tin / metal / soft clunks, footsteps and landing) | https://kenney.nl/assets/impact-sounds | CC0 1.0 | 2026-11-15 | `Audio/SFX/Kenney/*` | final | - |
| Poly Haven "Asphalt 02" by Rob Tuytel (diffuse + normal, 1k): the road | https://polyhaven.com/a/asphalt_02 | CC0 1.0 | 2026-11-15 | `Art/Textures/Street/asphalt_02_*` | final | - |
| Poly Haven "Concrete Floor Worn 001" by Dimitrios Savva and Rico Cilliers (diffuse + normal, 1k): the pavements | https://polyhaven.com/a/concrete_floor_worn_001 | CC0 1.0 | 2026-11-15 | `Art/Textures/Street/concrete_floor_worn_001_*` | final | - |
| Poly Haven "Corrugated Iron" by Jenelle van Heerden and Dimitrios Savva (diffuse + normal, 1k): the corner fences | https://polyhaven.com/a/corrugated_iron | CC0 1.0 | 2026-11-15 | `Art/Textures/Street/corrugated_iron_*` | final | - |
| Poly Haven "Kloppenheim 02 (Pure Sky)" HDRI by Greg Zaal and Jarod Guest (1k): the night sky; license note kept next to the files | https://polyhaven.com/a/kloppenheim_02_puresky | CC0 1.0 | 2026-11-15 | `Art/Textures/Street/kloppenheim_02_puresky_1k.hdr`, `Art/Textures/Street/LICENSE-polyhaven.txt` | final | - |

## Our own assets (scripts in `tools/`)

| Name | Made by | Files | Status | Replaced by |
|---|---|---|---|---|
| Synthesised sound effects (generator start / loop / rattle / sputter / stop / overheat beep, fuel pour, belt squeal, breaker click / buzz / bang, sparks, cable sizzle / snap / creak / pop, plug in / out / pop-out, power on / lost, ka-ching, upgrade, countdown, stingers, jingles, UI blips, fire, extinguisher, splash) | `tools/audio-synth/synth.py` | `Audio/SFX/Synth/*` | placeholder | the Beirut generator recordings (`MISSING_ASSETS.md` 3.1) and Kenney Interface Sounds / Sci-Fi Sounds / Music Jingles / RPG Audio |
| Street and blackout ambience beds | `tools/audio-synth/synth.py` | `Audio/Ambience/*` | placeholder | `street_night_bed.wav` recorded in Beirut |
| Calm and tense music loops | `tools/audio-synth/synth.py` | `Audio/Music/*` | placeholder | a real CC0 or commissioned track |
| Neighbor mumbles (4 moods x 3) | `tools/audio-synth/synth.py` | `Audio/Voice/Placeholder/*` | placeholder | the recorded Lebanese voice lines (`MISSING_ASSETS.md` 3.2) |
| Sound cues and the audio mixer | `Editor/AudioSetup` | `Audio/Cues/*`, `Audio/Mixer/*` | final | - |
| Hero props: generator, jerrycan, fuel drum with pump, wrench, spare belt, spare-parts crate, cable reel, three plugs and three sockets (5 / 10 / 20 A: white, orange, black), clipboard stand, extinguisher, sand bucket | `tools/blender/props.py` (Blender 5.2, headless) | `Art/Models/Props/*` | final | a later art pass, if the playtests ask for one |
| Street props: water tank, satellite dish, AC unit, balcony chair, plastic stool, traffic cone, trash bin, utility pole, streetlight, two boxy cars, shop sign board, flower pot, barber pole, manhole, and the four pieces that stand where the grey obstacles stood (planter, skip, road barriers, transformer cabinet) | `tools/blender/props.py`, `tools/blender/street.py` | `Art/Models/Street/*` | final | optionally Kenney Car Kit / City Kit |
| Characters: first-person forearms with mitten hands, four crew bodies (rigid limbs with the pivots at the joints, animated in Unity), the balcony neighbor. Mixamo was skipped (Adobe login) and the Quaternius download is not a plain file, so these are ours | `tools/blender/characters.py` | `Art/Models/Characters/*` | placeholder | Quaternius characters + Universal Animation Library (CC0) or Kenney Mini Characters, once downloaded by hand: skinned bodies with real clips |
| Palette texture (64 x 64, one cell per colour; every model shares one material) | `tools/blender/common.py` | `Art/Textures/palette.png` | final | - |
| Particle sprites (soft circle, glow, smoke, spark, drip, coin, flame, arc; 64 x 64, white with the shape in alpha) | `tools/vfx/sprites.py` | `Art/Textures/Vfx/*` | placeholder | Kenney Particle Pack (CC0), if a later pass wants richer smoke and fire |
| The street kit: the seven gameplay buildings (one shop each, 3.6 to 8 m; buildings 4 to 6 are the growing street's slots, Prompt 15), six background block buildings (3 to 8 floors, balconies, shutters, stairwell windows, rebar on the roofs, laundry), a minaret for the skyline, the corner kiosk | `tools/blender/street.py` | `Art/Models/Buildings/*` | final | optionally Kenney City Kit for more background variety |
| Logo and icon (main logo 2048 wide, its four layers swag / bulb / text / spark for the animated menu logo, the app icon at 512 / 64 / 32 px), drawn from the docs/brand source with Bowlby One and Lalezar (OFL, already in the build) | `tools/brand/make_logo.py` (Pillow) | `Art/Brand/*` | final | - |
| UI kit sprites (rounded face, border, shade, slider track, plug handle, focus bulb, divider, toggle knob, spark end) and the menu theme | `Editor/MenuSetup.cs` (procedural, Prompt 12) | `Art/UI/*` | final | - |
| How to Play pictures (seven 1280 x 720 JPGs, at most 200 KB, no text in them: the callouts are live UI) and the pages asset | the game with `-shot howto1` .. `-shot howto7` (`Shift/HowToShots.cs`), then `Editor/MenuSetup.HowToPlay.cs` (Prompt 15) | `Art/HowToPlay/*` | final | retaken with the same modes when the street or the props change |
| Fuel stream texture (64 x 16, a bright core scrolling down the stream; its material is Art/Materials/FuelStream.mat) | `Editor/VfxSetup.cs` | `Art/Textures/Vfx/fuel_stream.png` | final | - |

## Intake log (2026-11-15)

| Source | Result |
|---|---|
| Kenney (`C:\Dev\asset-downloads\kenney\`) | only `kenney_impact-sounds.zip` is there (130 OGG, CC0, `License.txt` kept). The other ten packs are listed in `docs/MISSING_ASSETS.md`; the site refuses scripted downloads and that was not worked around |
| Poly Haven (API, CC0) | fetched to `C:\Dev\asset-downloads\polyhaven\`: `kloppenheim_02_puresky` HDRI 1k, `asphalt_02`, `concrete_floor_worn_001`, `corrugated_iron` (diffuse + GL normal, 1k JPG). License note `LICENSE-polyhaven.txt` kept next to them |
| ambientCG | not needed: Poly Haven covered the three surfaces |
| OpenGameArt | nothing fetched (nothing was needed that the two sources above and our scripts do not cover) |
| Quaternius | the download buttons are script-driven and lead to external storage, not a plain file: skipped, crew characters are Blender-scripted |
| Mixamo, Freesound | skipped (login) |
| AI model generators | not used (policy open) |
