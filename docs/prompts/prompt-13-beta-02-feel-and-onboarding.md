# Prompt 13: Beta 0.2, feel fixes, flashlight, growing street, tutorial

Self-contained prompt for Claude Code (Windows, Unity 6000.3.26f1). Read `CLAUDE.md` and `docs/DESIGN.md` first. Everything here comes from Mouhamad's playtest notes of Nov 20 to 29, 2026 and his decisions of Nov 29. Class and file names below come from `CLAUDE.md` and earlier prompts; **read the code and confirm each name before editing**, and say in the report where a name was different.

Rules that apply to every slice (from `CLAUDE.md`): game rules live in plain C# classes, MonoBehaviours and network behaviours stay thin, every tunable number lives in a `TuningConfig` asset (never hard-coded), host-authoritative, all player-facing text through Localization in `en` and `ar` (RTL correct, `farsi` off, Arabic-Indic digits), UI colours / fonts / sprites from `Resources/UiTheme`, every motion respects `GameSettings.ReduceMotion`, free tools only. Failure is funny, not frustrating. Readable in 3 seconds.

Work in the order A, B, C, D, E on one branch (`feature/prompt-13-beta-02`), one commit per slice, and run compile + EditMode + PlayMode after each slice. If time runs short, finish A, B, C and E1 first and say what is left; D and E2 can become Prompt 14.

---

## Slice A: hands, held items, clipboard, pour stream, marker overlap

**A1. Clipboard.** The shift clipboard leans forward. Make it stand straight or lean slightly backwards (default: 8 degrees back) so the text faces the player. The angle is a tuning value (`ShiftTuning` or the clipboard's own config). Screenshot it from 1 m, 2 m and 3 m, in `en` and `ar`, and look at it.

**A2. One hold-style rule for first-person hands and other players' avatars.** Bug: for the holder a wrench appears in the right hand, but for other players it floats between the two hands.
- Add a hold style per grabbable item, stored in data (tuning or the item definition), not in code branches: `OneHandRight` (default for the wrench, plug, belt, extinguisher, jerrycan carried) and `TwoHand` (the fuel drum, and **pouring** a jerrycan).
- `HandsRig` (first person) and `CrewAvatar` (what everyone else sees) must both read the same hold style. `OneHandRight`: the item attaches to the right hand and the right arm reaches for it, the left arm stays relaxed. `TwoHand`: the item sits between both hands and both arms reach for the grips.
- The held-item rules in `CLAUDE.md` stay: the holder sees a local copy attached to the hand, the networked item is hidden for the holder, release uses the hand pose within `NetTuning.ReleasePoseTolerance`.
- Tests: EditMode test that every grabbable item has a hold style; PlayMode test with two clients where client B reads the world position of client A's held wrench and asserts it is within 6 cm of A's right-hand socket (not the midpoint of the hands). Screenshots from a second player's view of the wrench, plug, drum, jerrycan pour, and extinguisher. Read them.

**A3. Hands follow the camera pitch.** Today the hands do not move when the player looks up or down, so a held tank stays stuck in front of the view.
- `HandsRig` follows the camera pitch (and the held item with it), with a small lag / sway. Clamp so the arms never clip into the body or the floor when looking straight down or up; the clamp angles are tuning values.
- Other players must see the same pitch: replicate the look pitch in the existing player state (quantised to one byte, no new per-frame RPC) and drive the avatar's head / arm pitch from it.
- A throw or release must still use the real hand pose; re-run the cable settle tests and the release-pose tests.
- Screenshots: looking up, level, down at 60 degrees, down at 85 degrees, while holding nothing, the wrench and a full jerrycan, first person and from a second player.

**A4. Pour stream.** In a screenshot (Nov 20) the pour looked like a straight, thin, almost horizontal ribbon between the can and the tank cap with the can upright, so it reads as an automatic pipe. Prompt 12 already asked for an arc, a thin neck near the spout, a splash and drips. First check whether the current build still shows the pipe look (take close / mid / far screenshots with `-shot pour`). If it does, fix it:
- the can tilts while the pour button is held (tilt follows the pour amount), the stream falls from the spout in a downward arc, never a straight horizontal line;
- a small splash and ripple where it lands, the fuel level in the can visibly drops;
- aiming off the cap makes the stream miss and leave a puddle (existing hazard rule), so a missed pour is clearly the player's fault;
- pouring is a `TwoHand` action (see A2), so both arms hold the can.
If it already looks right, say so with the screenshots and change nothing. Keep the `Fuel.PourRule` and its tests.

**A5. Marker overlap.** A purple Angry building marker is drawn on top of the "10 / 10 A" text of the generator panel. World-space building markers and bubbles must not draw over the generator panel or other HUD text: fade them out or hide them where they overlap a HUD panel (screen-space rectangle test), or sort them below the HUD. Test in `en` and `ar` with a building behind the generator panel. Screenshot before / after.

---

## Slice B: flashlight

Shifts start dark, so every player gets a flashlight.

- **Hand and input.** Held in the **left hand**, so the right hand stays free. Toggle with one key (default `F`, check `PlayerControls` for conflicts; F1, F8, F9, F10 are dev keys) and one gamepad button; show it in the controls card. Both `en` and `ar` strings.
- **Two-handed items.** If the player holds a `TwoHand` item or is pouring (see A2) the flashlight cannot be used: it turns off, and returns to its previous state when the item is released. A short HUD hint says why.
- **Battery** (`FlashlightModel`, plain C#, EditMode tests): drains while on, recharges while off. Tuning in a new `FlashlightTuning` asset, defaults: 90 s from full to empty, recharge 1.5 times slower than drain (135 s), flicker below 20 %, when it dies it cannot be switched on again for 3 s, minimum 10 % charge to switch on. A small battery icon on the HUD (not a number), flickering light before it dies, a click sound on toggle and a "dying" sound.
- **Beam.** A spot light from the left hand aimed at the point under the crosshair (ray cast, clamp 14 m), not along the arm. The left arm is raised in the avatar pose while it is on (`HandsRig` and `CrewAvatar`).
- **Other players.** The on / off state and the pitch are replicated in the existing player state. Other players see the raised left arm and a beam. Light budget: `StreetMood` caps realtime lights at 8 near the player. The local flashlight always counts; remote flashlights have **no shadows** and at most `MaxRemoteLights` (default 2, nearest first), further ones fall back to a cheap cone mesh with no light.
- **Darkness stays readable.** Keep building markers, bubbles, emissive windows and the generator work light readable (readable in 3 seconds); set a minimum ambient value in `StreetTuning` so the street is dark but never black. Powered buildings, lamps and the generator work light should visibly light the street, so powering a building brightens the area. Screenshots at shift start: no flashlight, with flashlight, with one building powered, in `en` and `ar` HUD.
- **Stretch (only if everything else is green):** a Night brightness slider in Settings.
- Bots do not need the flashlight; `-bot` runs must still finish. `-verify` must assert the replicated flashlight state on a late joiner. Add sound cues through the existing `SoundLibrary` (a test already fails when an enum value has no cue). Record any new asset in `docs/ASSET_STATUS.md`.
- Perf: `-perflog` with 4 players and flashlights on; report fps and the 1 % low.

---

## Slice C: Angry cooldown and the pacing director

**C1. Angry cooldown.** Today an Angry building stays Angry and does not pay until the shift ends. With two buildings angry the game is no longer fun.
- Add a cooldown state to `BuildingModel` (plain C#, EditMode tests): Angry, then **Cooldown** for `AngryCooldownSeconds`, then Recovered. During the cooldown the building does not request power, does not pay and cannot get angrier; the payment of that window is lost. When it ends the building returns at `RecoveredHappiness` and opens a new demand window, so the player is back in the game.
- Defaults in the building tuning asset: cooldown 25 s, recovered happiness 0.5. Tune later; report the effect.
- Events keep their rules: the football final's doubled Angry penalty only doubles the money penalty, not the cooldown; fire still makes the adjacent building Angry faster.
- The marker shows a small cooldown ring or timer while on cooldown; a neighbor line when it recovers ("OK fine, give me power" style, `en` + `ar`, Lebanese dialect allowed). Replicate the state in `BuildingNet`; `-verify` checks it on a late joiner.
- The summary still reports the Angry count; add "recovered" to the session log.
- Not in scope: paying a reduced amount when powered during the cooldown.

**C2. Pacing director (no long silent moments).** When everything is plugged in, fuelled and nothing is broken, the player just waits. Add `PacingDirector` (plain C#, host only, tuning in `PacingTuning`, EditMode tests):
- A moment is **quiet** when there is no active breakdown, no hazard, no building with an unmet request and no Angry building. If the quiet time passes `QuietSeconds` (defaults: 35 s on shift 1, 22 s from shift 2, minimum 15 s between pacing events), the director triggers **one minor problem** chosen by the seeded RNG:
  1. a demand bump on a powered building (+30 % for 20 s, uses the existing spike rules),
  2. a small leak puddle near the generator (existing hazard model, does not ignite unless the generator is hot),
  3. a building opens its next demand window early,
  4. an early breakdown, only when `BreakdownDirector` allows it (60 s grace, 40 s minimum gap, max 2 active).
- It never overrides the rules of the other directors, and never fires during the countdown or in the first `PacingTuning.GraceSeconds` (default 20 s) of a shift.
- Write the **longest quiet stretch per shift** into the session log and the bot report. Goal: under 40 s on shift 1 and under 25 s later. Also report how often the fuel tank needs a refill at default settings; change at most one fuel number if the player is idle for long.
- Add `-pacing off` to turn it off for comparison runs.

---

## Slice D: growing street (moved from V2 to Beta 0.2)

Decided Nov 29: new buildings are added every new shift even if the player bought no upgrades. **Fixed number of buildings per shift, random amps.**

- **Schedule.** `ShiftTuning.BuildingsPerShift = {4, 5, 6, 6, 7}` for the five shifts of a run (an array so it is easy to change). Shift 1 keeps the four buildings as built (5, 5, 5, 10 A). Every new building rolls its amps from a weighted list in tuning (default 5 A 75 %, 10 A 25 %, **at most one new 10 A building per shift**) with the seeded RNG, on the host. Late shifts clamp to the number of free building slots in the scene (`Street_Greybox` keeps its four).
- **Vacant buildings.** `Street_01` gets **three more pre-placed vacant building slots** (7 in total), each with its own socket (`building i owns socket i`; the first four stay exactly where they are, the test that compares socket positions between scenes is updated so it only compares the first four). Vacant means: dark windows, no marker, socket cover closed. They are switched on, **not spawned**: a replicated `Active` flag in `BuildingNet`, so late join works. New sockets must be 4 to 11.5 m from the generator outlets (rope 12 m, max 15 m), each building visibly different (awning colour or sign), names in `en` + `ar` through the string table. Re-run the cable settle tests for the new sockets.
- **More buildings than outlets is intended.** The generator starts with 2 outlets and 10 A. Players choose who gets power and swap plugs; the Angry cooldown (C1) keeps that from being frustrating. No new rule, but check that unplugging and moving a cable between sockets still works for every socket.
- **Demand growth.** Reduce the per-shift demand growth (`ShiftTuning.Run*`, currently +8 % per shift) to **+4 %**. Keep the rule "extra simultaneous request every second shift" but report the peak simultaneous requests per shift with the new building counts; change at most one number if it is unfair.
- **Preview before the next shift.** At the start of the Summary the host rolls the next shift (new buildings, amps, the demand multiplier) and replicates it (a `NetworkList`), so the next shift is identical for everyone. The Summary / shop screen shows a **Next shift** panel: for each building its name, current amps and next amps (for example `5.0 A -> 5.2 A`, **one decimal**), a `+4 %` badge when it asks for more, a `NEW` badge for a new building, and the total amps. During the next shift, each building marker shows its amps with one decimal and a small up-arrow `+4 %` chip for the first 30 s, so players see that every building now requests more than before. Banner at shift start: "New building: <name> (X A)". `en` + `ar`.
- **Cables.** After Prompt 09 cables start at the orange 10 A tier. With growth, a 10 A building reaches about 11.7 A by shift 5, which overloads an orange cable: that is intended pressure to upgrade a cable. Report where cables melt in the bot runs.
- **Economy.** Re-run the income model with the new schedule: report income per shift against the upgrade tree and change at most one price or number if the tree no longer fits the run.
- **Bots.** The bot policy must handle up to 7 buildings; `-shifts 5` must still finish.
- Update `docs/DESIGN.md` (this moved from V2), and the V2 ideas note.

---

## Slice E: first-time tutorial and "How to Play"

New players say they do not know what to do after clicking the clipboard: neighbors scream for power but nobody knows how to start the generator. The first-shift tips from Prompt 06 are passive text. **Replace them** with the tutorial below (keep the controls card), so there is one system, not two.

**E1. Guided tutorial.**
- `TutorialModel`: plain C# step machine with EditMode tests. The UI is local to each player and never blocks the shift. A step advances **by itself** when replicated game state shows it is done (no Next button), and is skipped if it is already done, for example if a teammate already started the generator. A late joiner jumps to the right step.
- Steps (confirm the real start state of the tank before writing step 3): 0 click the clipboard to start the shift; 1 it is dark, switch on the flashlight; 2 walk to the generator (world highlight); 3 pick up a jerrycan and hold to pour into the tank (skipped if the tank has fuel); 4 pull the cord to start the generator; 5 take a plug from the cable reel; 6 plug it into the glowing socket of the building that wants power; 7 the building is powered and will pay, watch the load.
- After that, **contextual one-time tips** the first time each thing happens: sputter (wrench, sweet spot), broken belt (spare belt from the crate), tripped breaker (hold the lever), spill and fire (extinguisher), an Angry building and its cooldown, a cable getting hot, a new building joining, and the shop at the summary. Each tip shows once; the seen set is saved.
- Highlights reuse the building marker system (an arrow or pulse over the target); they respect `ReduceMotion`. Key names follow the active device (keyboard or gamepad), localized `en` + `ar`, RTL correct, UiTheme only.
- **Shows once.** A saved `TutorialSeen` flag in `GameSettings`; the tutorial runs on a player's first shift ever, can be skipped at any time (one key, shown on screen), and **can be replayed from How to Play** ("Replay tutorial" sets the flag back and it runs at the next shift).
- **Gentler first shift.** If the **host** has not seen the tutorial, shift 1 uses a patience multiplier (`TutorialTuning.PatienceMultiplier`, default 1.6, so Angry comes slower) and the pacing director's first event comes later. Clients who are first-timers still get the tutorial UI but not the gentler world.
- Launch args: `-tutorial` forces it on, `-notutorial` forces it off. **`-bot` and batch runs default to off** so no existing test or bot run changes; a dedicated PlayMode test runs a bot through every step with `-tutorial`.

**E2. How to Play.**
- A **How to Play** button in the main menu and the pause menu (mouse, keyboard and gamepad; Back / Escape goes back one screen). The page layout mirrors in Arabic.
- **Seven pages**, each with one screenshot and 2 to 3 short lines: 1 Goal of a shift; 2 Controls (including the flashlight and the two-handed rule); 3 Generator and fuel; 4 Cables and plugs; 5 Buildings, happiness, Angry and new buildings every shift; 6 Breakdowns and fire; 7 Upgrades. The last page has the **Replay tutorial** button.
- Screenshots are taken **automatically after slices A to D are done**, with new `-shot howto1` ... `-shot howto7` modes of the existing screenshot tool, so they show the flashlight, the new hands and the final look. Keep them small: 1280x720, at most 200 KB each, under `Assets/_Project/Art/HowToPlay/`, tracked by Git LFS rules in `.gitattributes`. **No text baked into the images**: callouts and arrows are live localized UI on top, placed from a ScriptableObject with normalized positions, so Arabic and RTL work. Record the images in `docs/ASSET_STATUS.md` (our own screenshots).
- Check every page in `en` and `ar` with screenshots and look at them.

---

## Docs, tests and version

- `Core.BuildInfo.Version` becomes **Beta 0.2** (one constant, shown on the main menu and written to every log).
- New launch args go in `CLAUDE.md`: `-tutorial`, `-notutorial`, `-pacing off`, and the new `-shot` names.
- Update `docs/DESIGN.md` (decisions, the Proposed items and defaults, open questions), `docs/BETA_TEST_PLAN.md` (new rows: hold styles and pitch, flashlight, Angry cooldown, pacing, growing street and the next-shift preview, tutorial, How to Play, in `en` and `ar`), the per-folder READMEs, and `docs/THIRD_PARTY.md` only if a dependency is added (none expected).
- Tests: EditMode for `FlashlightModel`, `BuildingModel` cooldown, `PacingDirector`, the building schedule and amp roll, the hold-style data, `TutorialModel`; PlayMode for two-client hold poses, the flashlight state on a late joiner, building `Active` flags on a late joiner, the full tutorial run, the How to Play pages. PlayMode tests that start the real game end with `TestScenes.Restore()` and sort after the `Net*` fixtures.

## Verification (every slice, then at the end)

1. Compile with zero errors and no new warnings from `PowerCutCrew.*`.
2. EditMode and PlayMode green with `-testFilter PowerCutCrew`.
3. Every UI change checked in `en` and `ar` with screenshots that you look at.
4. Bot runs with zero errors or exceptions: solo `-solo -host -bot -shifts 5`; host + 3 bots with `-netsim bad -shifts 5` and one client dropping mid-run. Host upload within +10 % of the Prompt 10 numbers (the menu backdrop must not load in game scenes).
5. `-perflog` report from a built player (fps average and 1 % low) with four flashlights on and seven buildings.
6. Zero-cost rule: no paid packages or services.
7. Final report: what changed per slice, the numbers (longest quiet stretch per shift, income per shift against the upgrade tree, peak simultaneous requests, where cables melt, perf), every default you chose, anything you could not do, and the screenshots you looked at.
