# Asset status (ledger)

Updated 2026-11-15 (Prompt 10, Beta 0.1). One row per asset or asset group that is **in the build**. The zero-cost rule holds:
everything is CC0, OFL, or made by our own scripts. Third-party rows are mirrored in `docs/THIRD_PARTY.md` and shown on the
credits screen (`LedgerTests` checks both, and that every file under `Assets/_Project/Audio`, `Art/Models` and `Art/Textures`
is covered by a `Files` pattern below).

Columns: **Files** are patterns relative to `Assets/_Project/` (`*` matches anything, also `/`). **Status** is `final` or
`placeholder`; a placeholder says what replaces it. **Ours** = made by a script in `tools/`, no license, no attribution.

## Third-party assets in the build

| Name | Source | License | Date | Files | Status | Replaced by |
|---|---|---|---|---|---|---|
| Kenney Impact Sounds 1.0 (52 of its 130 clips: wrench hits and clangs, tin / metal / soft clunks, footsteps, landing) | https://kenney.nl/assets/impact-sounds | CC0 1.0 | 2026-11-15 | `Audio/SFX/Kenney/*` | final | - |

## Our own assets (scripts in `tools/`)

| Name | Made by | Files | Status | Replaced by |
|---|---|---|---|---|
| Synthesised sound effects (generator start / loop / rattle / sputter / stop / overheat beep, fuel pour, belt squeal, breaker click / buzz / bang, sparks, cable sizzle / snap / creak / pop, plug in / out / pop-out, power on / lost, ka-ching, upgrade, countdown, stingers, jingles, UI blips, fire, extinguisher, splash) | `tools/audio-synth/synth.py` | `Audio/SFX/Synth/*` | placeholder | the Beirut generator recordings (`MISSING_ASSETS.md` 3.1) and Kenney Interface Sounds / Sci-Fi Sounds / Music Jingles / RPG Audio |
| Street and blackout ambience beds | `tools/audio-synth/synth.py` | `Audio/Ambience/*` | placeholder | `street_night_bed.wav` recorded in Beirut |
| Calm and tense music loops | `tools/audio-synth/synth.py` | `Audio/Music/*` | placeholder | a real CC0 or commissioned track |
| Neighbor mumbles (4 moods x 3) | `tools/audio-synth/synth.py` | `Audio/Voice/Placeholder/*` | placeholder | the recorded Lebanese voice lines (`MISSING_ASSETS.md` 3.2) |
| Sound cues and the audio mixer | `Editor/AudioSetup` | `Audio/Cues/*`, `Audio/Mixer/*` | final | - |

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
