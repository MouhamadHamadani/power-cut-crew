# Prompt 10: Beta v1 (audio, art, street, effects, characters, fire and events, full test kit)

Branch: `feature/beta-v1` from `main`. Read `CLAUDE.md`, `docs/DESIGN.md`, `docs/NETWORKING.md`, `docs/PLAYTEST.md`,
`docs/THIRD_PARTY.md` and the Free Asset Sources doc summarised in section 1. Follow the CLAUDE.md verification checklist
after every slice. Merge into `main` with `--no-ff` when everything is green. Do not push.

Goal: after this prompt Mouhamad can send a **Beta 0.1** build to friends and test the whole game, not a few mechanics:
real sound, real props, a dressed Beirut street at night, smoke / sparks / fire, visible crewmates and hands, spills and
fire, shift events, a 5-shift run with an end screen, English + Arabic everywhere, and a written test plan that covers
every feature. Everything is still free: zero-cost rule stays.

## Working rules

- Work in **slices A to H** below, in order. One commit per slice (or more), each leaving compile clean and tests green.
  If a slice is blocked, write the reason into `docs/MISSING_ASSETS.md` or the report, use the fallback given, and go on.
- Never stop to ask unless a rule below says stop. Take the most reasonable reading, write it down in the report.
- **Stop and report** (do not work around) if: a locked decision in `docs/DESIGN.md` would have to change; a paid asset,
  service or login would be needed; a download is refused by the site (403, captcha, login, "not allowed"); an asset
  license is unclear or NC / SA / GPL.
- Unity Editor must be closed for batchmode; run Unity with `Start-Process -Wait -PassThru` (see `CLAUDE.md`).
- Host-authoritative networking, plain-C# rules + thin NetworkBehaviours, tunables in `TuningConfig` ScriptableObjects,
  one asmdef per folder, no cycles. Every new string in the `UI` string table, `en` + `ar` (MSA), RTL checked.
- Gameplay colliders, `Interactable` components, socket positions and network prefab hashes **do not change** when art is
  swapped in. Replace visuals only (child mesh objects), keep the grey-box collider objects. Existing tests must keep passing
  unchanged (cable reach 4.1 to 11.2 m from the outlets, rope 12 m, etc.).
- Never commit `Library`, `Builds`, zips of asset packs, raw recordings. Binary assets go through Git LFS. Only files
  actually used go into `Assets/`. Keep repo growth small (report the size added).
- AI-generated models (Meshy, Hunyuan, Tripo) are **not allowed** in this prompt (policy still open). Procedurally scripted
  models (Blender Python) and procedurally synthesised audio made by our own scripts are ours: no license, no attribution.
- Do not touch anything outside `C:\Dev\power-cut-crew` except the download folder `C:\Dev\asset-downloads\`.

## 1. Slice A: asset intake and ledger

Downloads go to `C:\Dev\asset-downloads\<source>\`, outside the repo.
- Already there: `kenney\kenney_impact-sounds.zip` (extracted to `kenney\impact-sounds\`, 130 OGG, CC0, License.txt present).
- Kenney's site refuses scripted downloads (403). **Do not try to get around it.** Use whatever zips Mouhamad has put in
  `C:\Dev\asset-downloads\kenney\` (look for: interface-sounds, ui-audio, sci-fi-sounds, music-jingles, rpg-audio,
  city-kit-commercial, city-kit-roads, car-kit, particle-pack, mini-characters). Use what exists, list what is missing.
- You may fetch directly (PowerShell `Invoke-WebRequest`, check each page's license text first, keep the license file):
  GitHub releases and raw files, Poly Haven (API, CC0), ambientCG (API, CC0), OpenGameArt (CC0 items only), Quaternius
  packs if the direct download works without a login. Mixamo needs an Adobe login: **skip it**.
- Freesound needs a login for downloads: skip it. Synthesise instead (slice B fallback).
- Create `docs/ASSET_STATUS.md`: one row per asset used (name, source URL, license, date, file(s) used, status
  `final` / `placeholder`, what would replace a placeholder). Mirror every third-party row into `docs/THIRD_PARTY.md`.
- Create `docs/MISSING_ASSETS.md`: exact pack names, URLs and which slice wants them, so Mouhamad can download them by hand.
  Also list what only he can provide: Beirut generator recordings (idle, load change, start, sputter, belt squeal),
  neighbor voice lines in Lebanese dialect (a short recording guide with 20 suggested lines, EN + AR).

## 2. Slice B: audio

New assembly `PowerCutCrew.Audio` (references Core, Breakdowns, Cables, Generator, Fuel, Buildings, Shift; nobody references
it except the scene wiring, Bootstrap and tests). `Assets/_Project/Audio/{SFX,Music,Ambience,Voice,Mixer}`.
- `AudioTuning` ScriptableObject: bus volumes, max simultaneous voices (default 24), per-cue min interval, pitch / volume
  jitter, 3D distances (min 2 m, max 35 m, logarithmic rolloff).
- `AudioManager` (not networked; every machine plays its own sounds from replicated state): pooled `AudioSource`s, a
  `SoundCue` ScriptableObject (clips, no-immediate-repeat random pick, volume / pitch range, bus, 2D / 3D) and one
  `SoundLibrary` asset mapping enum to cue. An `AudioMixer` with Master / Music / SFX / Ambience / Voice, exposed volumes
  driven by the existing settings sliders (`GameSettings`; add Music and SFX values and the settings UI rows, persist).
- Subscribe to the existing hooks and map **every** enum value: `BreakdownNet.Sound` (Cough, Clang, Hit, Fixed, Squeal,
  BeltFit, Bang, Spark, LeverUp, LeverDown) and `CableNet.Sound` (Creak, Pop). A test fails if an enum value has no cue.
- Add the missing hooks (events on the thin NetworkBehaviours, raised on all machines from replicated state):
  generator start / pull cord, generator running loop (pitch and volume follow load fraction; extra rattle when heat is high;
  sputter dips follow the breakdown), overheat warning, out of fuel, fuel pour loop, can pick-up / drop clunk, tank cap,
  plug in / plug out, plug pop-out, cable snap and melt sizzle (heat stages), breaker click and buzz, building powered /
  lost power, building angry shout (neighbor grumble), payment ka-ching, upgrade bought, shift countdown beeps,
  shift start and end stingers, summary good / bad jingle, UI hover / click / back, footsteps by surface (player-owned,
  heard by others in 3D), land / bump, F8 marker blip.
- Ambience: night street bed (distant generators hum, crickets, far traffic), louder generator hum bed in blackouts.
  Music: one calm low-volume loop in menu and lobby, a tenser loop that fades in when the street is mostly dark. Ducking:
  stingers and voice lines duck music by 6 dB.
- Neighbor voice: build the system (`VoiceCue` list per mood: grumble, shout, thanks, pay-up) wired to the building
  happiness events, with generic mumble placeholder cues until Mouhamad records real lines. Drop-in folder + naming guide in
  `docs/MISSING_ASSETS.md`.
- Source order: (1) Kenney clips in `C:\Dev\asset-downloads\kenney\` (impact-sounds covers wrench clang, plate / tin clunks,
  wood thumps, footsteps by surface, glass); (2) anything else CC0 you may fetch under slice A; (3) **procedural synthesis**:
  write `tools/audio-synth/synth.py` (Python 3.13 is installed; `pip install numpy` is allowed; stdlib `wave` for output) that
  generates our own placeholders: generator idle loop (seamless, filtered noise + low harmonics + piston pulse), sputter,
  belt squeal, breaker buzz and click, cable sizzle, snap and spark, fuel pour, street ambience bed, simple music loops,
  UI blips. Commit the script and the generated WAV / OGG (small). Mark these `placeholder` in `ASSET_STATUS.md`.
- Verification: EditMode tests for cue mapping, no-repeat picking, voice limiting, settings persistence; a PlayMode test that
  a breakdown start and a cable creak request a cue and the voice limit holds under spam; no audio errors with
  `-nographics`. You cannot hear the result, so do not claim any cue "sounds right". Instead list every cue name in the report
  and add an `F9` debug "sound test" overlay (dev builds only: plays any cue by name, shows cue + clip + source) so Mouhamad
  can audition them.

## 3. Slice C: hero props with Blender (scripted)

Blender 5.2 LTS is installed: `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe`. Use it headless:
`blender.exe -b --python tools/blender/<script>.py -- <args>`. Keep every script in `tools/blender/` (source of truth; the
models must be re-creatable from them). Shared `common.py`: palette, unit scale (1 Blender unit = 1 m), flat-shaded low-poly
helpers, bevel, mirrored parts, export to GLB or FBX with correct axes for Unity, apply transforms, origin at the sensible
pivot. Style: chunky, readable, slightly exaggerated low-poly 3D, flat colors from one shared palette (brand colors from
`CLAUDE.md` plus rust orange, olive green generator, jerrycan red, steel grey), **no textures required**; one URP Lit material
per palette color, or one 64x64 palette texture.
- Models (silhouette must read in 3 seconds; sizes real-ish, exaggerated 10 to 20 %):
  generator (rated-plate, fuel cap, pull-cord handle, exhaust pipe, fan belt visible, breaker box with a lever, **empties named**
  `SweetSpot`, `BeltSlot`, `LeverPivot`, `OutletSocket_0..3`, `ExhaustPoint`, `PourPoint` so prefabs can attach logic and VFX),
  jerrycan (red, spout), fuel drum (blue or rusty, bung), wrench (big, chunky), spare belt, spare-belt crate, cable reel,
  three plug / socket pairs matching the 5 / 10 / 20 A tiers (white thin, orange, thick black), clipboard, extinguisher
  (red, for slice G), sand bucket (optional), rooftop water tank, satellite dish, AC unit, balcony chair, plastic stool,
  traffic cone, trash bin, utility pole, streetlight, parked car (two boxy variants), shop sign boards, flower pot.
- Replace the grey-box visuals in `Generator`, `FuelDrum`, `Can`, `Wrench`, `SpareBelt`, `PowerSocket`, `Cable` plug ends and the
  clipboard prefabs by child visual meshes; keep their colliders and components. Hold-point and held-copy behaviour must not
  change (the holder's local copy uses the same visual). Re-run the cable settle tests.
- Render a preview PNG of every model with Blender (`-b`, Eevee or Workbench, a fixed camera) into
  `docs/screenshots/art/` and **look at each one yourself** (Read the image) before importing. Fix silhouettes that do not read.
- Record in `ASSET_STATUS.md`: our own, Blender script, no license needed.

## 4. Slice D: the street (Beirut at night) and lighting

Build `Street_01` from `Street_Greybox` (keep the grey-box scene untouched, still launchable with `-scene Street_Greybox` if a
scene arg exists, otherwise add one). Gameplay layout identical: same four building sockets, generator spot, reels, crate,
drum positions and distances; a test compares socket positions between the two scenes.
- Blender-scripted modular building kit: 4 to 6 concrete block building variants of different heights (3 to 8 floors) with
  balconies, shutters, stairwell windows, flat roofs with rebar, water tanks, dishes, AC units, laundry lines, shop fronts
  with EN + AR sign text (TextMeshPro, RTL correct). The four **gameplay buildings** must be visibly different from each other
  and readable from the generator (unique colored awning or sign, size matches amps: 5 / 5 / 5 / 10 A).
- Street furniture: poles, streetlights, parked cars, bins, cones, plants, planters, a small corner shop, a barber sign,
  a mosque minaret or tall tower silhouette in the skyline backdrop (generic, no real building copies).
- **Overhead cable spaghetti** as the signature visual: purely visual cables strung between poles and buildings with the
  existing `CableSpline` + `CableTubeMesh` (static, no physics, sag from a catenary helper); 30 to 60 of them; they must not
  collide and must not be confused with the playable cables (playable cables glow slightly or have a distinct color).
- Ground and road: road, sidewalks with curbs, patched asphalt, manhole, puddles (smooth glossy decals). Textures from
  ambientCG / Poly Haven (CC0) if downloadable (concrete, asphalt, rust, corrugated metal), otherwise flat colors with vertex
  noise from the Blender scripts. Keep texture sizes at or below 1024.
- Lighting (URP): night sky or HDRI (Poly Haven CC0 dusk / night if available), low-intensity moonlight, warm point lights for
  streetlights, **emissive windows**: each building window material uses an emission property block driven by that building's
  replicated powered state (lit = warm yellow, dark = off, flicker on sputter and on happiness Angry). Streetlights and shop
  signs are lit only while the grid powers their building. Generator has a warm work light. Fog (light), bloom (low), vignette,
  color grading cooler in blackout, warmer when powered (`unity:urp-postprocessing`). Baked lighting is not needed: use
  mixed or realtime lights, cap realtime lights at 8 near the player.
- Performance: static batching, GPU instancing, no per-frame allocations from the street, LODs not needed. Target 60 fps on
  an RTX 4060 at 1080p and report the measured average and 1 % low from a built player (`-perflog` writes fps stats every
  10 s; add it). Soft target 30 fps on integrated graphics: report if it fails, do not block.
- Add a simple minimap-free orientation aid only if the readability markers (Prompt 06) are no longer readable against the new
  scene; verify markers, bubbles and legend on the new street in en + ar and fix contrast.

## 5. Slice E: effects (VFX)

Pooled particle prefabs in `Assets/_Project/Prefabs/VFX/`, driven only by replicated state (never network the particles):
generator exhaust puff and idle shake, sputter cough puff + spark, belt smoke and squeal steam, breaker sparks and blue arc,
cable heat stages (warm shimmer, glow, smoke, melt drip, snap spark burst), plug pop-out spark, fuel pour stream and drips,
fuel puddle (slice G decal), fire (slice G), neighbor lights flicker, payment coin pop, upgrade bought burst, lamp-light bloom
sprites. Sprites: Kenney particle pack if present (CC0), else generated soft circle / smoke textures from a script
(`tools/` Python, ours). Keep each system at or below 60 particles, total live at or below 600. Time-box: do not chase
polish beyond readable, funny, clippable.

## 6. Slice F: characters, hands, neighbors

- First-person **hands and arms**: a low-poly pair built in Blender (mitten-style hands are fine), three skin tones, sleeve
  color follows the player slot. Animate procedurally in Unity (idle sway, reach, grab, hold, carry, pull-cord, wrench swing,
  hold-reset), driven by the existing interaction states, no Animator authoring needed. The held item's local copy stays
  attached to the hand.
- **Crew characters** (what other players see): 4 distinguishable low-poly crew members (different cap or hair, shirt color,
  build) with a simple humanoid rig. Source order: Quaternius characters + animation library if the download works (CC0);
  else build a simple rigged character in Blender (box limbs, armature, walk / idle / carry / pull / hit / hold as keyframed
  clips exported to GLB). Animate from replicated player state (speed, carrying, interacting). Name tag above heads (existing
  display names). Colors assigned by player slot; tested with 4 players.
- **Neighbors**: balcony silhouettes (static low-poly person in window or balcony) that lean out, wave or shout when their
  building is Angry or just got power; ties to existing building events, purely visual.
- Mixamo is skipped (login). Record this in `ASSET_STATUS.md`.

## 7. Slice G: gameplay completion for the beta

Everything here is host-authoritative with a plain-C# model, thin NetworkBehaviours, tuning in a new `HazardTuning` asset,
EditMode tests for the models, PlayMode / bot coverage, `en` + `ar` strings, and a bot policy so `-bot` runs still finish.
These are **proposals**: mark them "Proposed (Prompt 10)" in `docs/DESIGN.md` for Mouhamad to confirm; defaults below.
- **Spills and fire.** Pouring with a bad aim, dropping or throwing a full can, or a cable melt over a puddle leaves a fuel
  puddle (decal + trigger, size from spilled liters, evaporates after 60 s). A puddle ignites if a spark (breaker bang, plug
  pop-out, melting cable) or fire touches it, or if it is within 1.2 m of an overheated generator (heat above 90 %). Fire
  spreads along puddles, burns 20 s per puddle, heats the generator if near it (+heat per second), makes nearby players
  stumble (slow, not damage: **no player death, failure is funny**), and makes the adjacent building Angry faster. Put out
  by the **extinguisher** (grab, hold to spray, 6 s of charge, refill at the crate) or by covering with sand (optional),
  or it burns out. Defaults in `HazardTuning`; show a clear warning icon on the HUD legend, localize.
- **Shift events** (`ShiftEventDirector`, plain C#, one per shift at most, shown with a banner and a sound stinger):
  1. *Heatwave*: every building's demand x1.35 for 90 s and generator cooling x0.8.
  2. *Football final*: for 60 s all buildings demand at once and Angry penalty doubles; payout x1.5 if uptime stays at 90 % or more.
  3. *Rival crew sabotage*: one cable is cut or one breaker trips on a timer, signalled by a neighbor shout.
  Chosen per shift by a seeded RNG, never the same event twice in a row, first shift has no event.
- **Run structure**: a **run is 5 shifts** with rising demand (+8 % per shift, extra simultaneous request every second shift),
  events from shift 2, the upgrade shop between shifts (existing), then an **end-of-run screen** (total money, average uptime,
  breakdowns fixed, cables melted, fires put out, best and worst moment from the F8 log if any, "Play again" / "Menu").
  Solo uses the solo preset on every shift. Existing single-shift behaviour and prices stay valid: report income per shift
  against the upgrade economy and re-run the income model; change at most one number if the tree no longer fits the run.
- **Breakdown variety** (optional, only if time remains after everything else is green): one new typed breakdown (for example
  *clogged fuel filter*: pull and replace the filter from the crate).
- Credits screen: reachable from the main menu, EN + AR, lists every third-party asset from `ASSET_STATUS.md` marked
  CC-BY (none expected) and thanks the CC0 sources anyway (Kenney, Quaternius, Poly Haven, ambientCG, Blender).

## 8. Slice H: beta build and test kit

- Version string **Beta 0.1** from one constant, shown on the main menu and written to every log.
- `BuildTools.PlaytestWindows` still makes `Builds/PowerCutCrew-playtest-<date>.zip` without `steam_appid.txt`, Library, Logs;
  README.txt inside updated (controls, how to join, F8, F9 dev-only, how to report).
- Write `docs/BETA_TEST_PLAN.md`: a **full test matrix** with checkboxes and expected results for every feature in the game:
  movement and interaction, generator (start, fuel, heat, overheat, upgrades), cables (every tier, snap, melt, pop-out),
  buildings (demand windows, spikes, Angry, payment), the 3 breakdowns plus any added, spills and fire, extinguisher, each
  event, shop and every upgrade, 5-shift run and end screen, solo, 2 / 3 / 4 players over Steam and LAN, late join, host
  leaves, client drops, pause and settings (every setting), English / Arabic (every screen RTL), audio (list every cue to
  audition), visuals (blackout vs lit, flicker, windows), performance (fps at start / mid / end of a shift on 2 PCs), 30-minute
  soak. Include a bug report template (what, where, shift time, session id, F8 marker, screenshot), a severity guide, and
  a one-page "first 10 minutes" script for testers.
- Update `docs/PLAYTEST.md` (links to the test plan, the five questions, how logs merge, where `perf` logs are).
- Automated full-run checks (record numbers in the report): solo bot `-solo -host -bot -shifts 5`; host + 3 bots `-netsim bad`
  `-shifts 5` with one client dropping mid-run; one run per event forced with a new `-event heatwave|football|sabotage` arg;
  a fire run (`-spill` forces a puddle and a spark, the bot uses the extinguisher). Zero errors, zero exceptions.
- Update `docs/DESIGN.md` (build log, Proposed items, open questions), the per-folder READMEs and `CLAUDE.md` (new launch args:
  `-event`, `-spill`, `-perflog`, `-scene`, any others).

## Verification (every slice, then at the end)

1. Compile clean; no new `PowerCutCrew.*` warnings.
2. EditMode + PlayMode green with `-testFilter PowerCutCrew`. New tests: cue mapping complete, voice limiting, settings
   persistence (music / sfx), socket positions equal between scenes, hazard model (puddle, ignite, spread, extinguish),
   event director (seeded, no repeat, first shift clean), run structure and end-of-run numbers, credits list = ledger.
3. Screenshots en + ar in `docs/screenshots/` for every new or changed screen (settings with Music / SFX, event banner,
   fire warning, end-of-run, credits, main menu with the version), plus 6 or more street shots (blackout, lit, flicker,
   fire, crew from behind, hands holding the can). **Look at the images yourself** and fix what is broken before reporting.
4. Bot runs as in slice H, `bad` network: zero errors and exceptions. Host upload avg / peak against 119.6 / 323.1 kbps from
   Prompt 08: allowed +10 %; report the new state (fire, events, puddles) separately and say if it needs trimming.
5. Playtest zip rebuilt, size reported, opens and reaches the menu (`-batchmode -nographics` smoke run), no
   `steam_appid.txt` inside.
6. `docs/ASSET_STATUS.md`, `docs/THIRD_PARTY.md`, `docs/MISSING_ASSETS.md` complete and consistent (a test or script checks
   every file under `Assets/_Project/{Audio,Art/Models,Art/Textures}` appears in the ledger or is marked ours).

## Report back

Short: what is done per slice, what is placeholder, test counts, bot numbers, fps, zip size, repo growth, decisions taken
(and the Proposed ones to confirm), and the exact list Mouhamad must do next (download these packs, record these sounds,
audition these cues, run the test plan).
