# Prompt 14: prove what is built, fix the tests, finish the flashlight and the tutorial UI

Continue on `feature/prompt-13-beta-02`. Prompt 13 (project doc, and `docs/prompts/` if it was saved there) is still the spec for every slice; this prompt says what to do now and in what order. All rules from `CLAUDE.md` and Prompt 13 still apply (plain-C# rules, thin MonoBehaviours, every tunable in a `TuningConfig` asset, host-authoritative, `en` + `ar`, UiTheme, ReduceMotion, free tools only).

**Honesty rule for the final report.** An item is "done" only if there is a test or a screenshot you looked at (Read the image). Anything built from reasoning alone, or never run, goes in a separate list called "not verified". Do not write "not checked" and move on: check it.

Order: Part 1 first, nothing new until it is finished. Commit per part.

---

## Part 1: prove what is already built

**1.1 Screenshots to take and look at** (fix whatever looks wrong, then retake):
- Clipboard at 1 m, 2 m, 3 m, `en` and `ar`. It must stand straight or lean back. It was changed by reasoning about the rotation direction and never viewed.
- A wrench held by player A, seen from player B (two clients), and in A's own first-person view. Also a plug, the extinguisher, the fuel drum (two-handed), a full jerrycan being poured.
- Look pitch: up, level, down 60 degrees, down 85 degrees, holding nothing, the wrench and a full can, first person and from a second player. No arm clipping into body or floor.
- Marker overlap: an Angry building marker behind the generator panel, before (git stash or the old commit) and after, `en` and `ar`. It was never viewed.
- Pour stream with `-shot pour` at 0.5 m, 2 m, 6 m, night. Last time only Nov 18 screenshots were found, so nothing was checked. If it still looks like a straight, thin, horizontal ribbon with an upright can, fix it as in Prompt 13 slice A4 (can tilts, downward arc, splash, level drops, a miss leaves a puddle). If it looks right, say so with the screenshots.

**1.2 Wrench test.** The two-client hold-pose test passes with the can, but the original bug was the wrench. Add the same 6 cm assertion (client B sees client A's item within 6 cm of A's right-hand socket, not the midpoint of the hands) for the wrench, a plug and the extinguisher, and assert the drum sits between both hands.

**1.3 Test failures.**
- `ReturnToMenuCursorTests` (3 failures) and `NetUpgradeTests.ABiggerCableCarriesTheSameBuilding_WithoutMelting` (fails in the full run, passes alone). Check out `main` in a separate worktree and run the **full** PlayMode suite there, twice. Report which failures already exist on `main` and which we caused.
- Find the real cause of each (suspects: shared static state such as `HumanInput.UiCapture`, scenes not restored, test order after the `Net*` fixtures, timing). Fix it. If one cannot be fixed in a reasonable time, mark it with a reason and report it, do not hide it.
- Goal: PlayMode fully green on the branch in two full runs in a row.

**1.4 Tuning assets.** The new tuning classes (hold styles, flashlight, pacing, the Angry cooldown and building values, the growth values, tutorial) fall back to code defaults because no `.asset` exists. That breaks the project rule that every tunable lives in a `TuningConfig` asset the owner can edit in the Editor. Create the real assets in `Config/Resources/` through the existing setup scripts, make the code log one warning if an asset is missing, and add an EditMode test that every `TuningConfig` type has an asset in Resources.

**1.5 Bot runs and numbers** (none were run). Run solo `-solo -host -bot -shifts 5`, and host + 3 bots with `-netsim bad -shifts 5` with one client dropping mid-run; each also with `-pacing off` for comparison. Report: longest quiet stretch per shift (pacing on vs off), Angry count and recoveries, uptime, money, breakdowns, errors. Targets: longest quiet stretch under 40 s on shift 1 and under 25 s later. If pacing misses the targets, tune `PacingTuning` and rerun. Also report host upload against the Prompt 10 numbers (within +10 %) and write a `-perflog` report.

**1.6 Font SDF assets** were already modified when you started. Do not commit them. Report why they change (a dynamic atlas re-serialising on every open?) and whether they should be reset or excluded.

---

## Part 2: finish slice B, the flashlight

Spec: Prompt 13 slice B. The battery model and tuning exist. Still to build:
- The light: a spot light from the left hand aimed at the point under the crosshair (ray cast, clamp 14 m); the left arm raised in `HandsRig` and `CrewAvatar` while it is on.
- Input: one key (default `F`, check `PlayerControls` for conflicts) and one gamepad button, shown in the controls card; `en` + `ar` strings.
- Two-handed rule: it turns off while a `TwoHand` item is held or a can is pouring, and returns to its previous state on release, with a short HUD hint.
- HUD battery icon (not a number), flicker before it dies, 3 s lockout after it dies, sound cues through the existing `SoundLibrary` (a test already fails when an enum value has no cue; record new assets in `docs/ASSET_STATUS.md`).
- Replication: on / off in the existing player state (pitch is already replicated, reuse it). Remote players: raised arm and a beam with **no shadows**, `MaxRemoteLights` = 2 nearest, the rest as a cheap cone mesh. Count the local light and the remote lights in the `StreetMood` 8-light budget.
- Darkness stays readable: minimum ambient in `StreetTuning`, markers, bubbles, emissive windows and the generator work light stay readable; powered buildings visibly light the street. Screenshots at shift start: no flashlight, flashlight on, one building powered, `en` + `ar`.
- `-verify` asserts the flashlight state on a late joiner. Bots do not use it and `-bot` runs must still finish. Perf: `-perflog` with 4 players and flashlights on.

---

## Part 3: finish E1, the tutorial UI

Spec: Prompt 13 slice E1. The step machine, the one-time tips and `GameSettings.TutorialSeen` exist. Still to build:
- The tutorial UI: one short instruction at a time, advancing by itself from replicated state, per player, never blocking the shift; world highlights through the existing marker system (an arrow or pulse, respecting `ReduceMotion`); key names that follow the active device; `en` + `ar` with correct RTL; UiTheme only.
- Steps: 0 click the clipboard, 1 flashlight, 2 walk to the generator, 3 pick up the can and pour (skipped if the tank has fuel), 4 pull the cord, 5 take a plug, 6 plug into the glowing socket, 7 the building is powered and pays. Skipped if a teammate already did it; a late joiner jumps to the right step.
- Replace `TipLogic` with the tutorial and the contextual one-time tips (sputter, belt, breaker, spill and fire, Angry and its cooldown, a hot cable, the shop at the summary). Keep the controls card. The "new building joined" tip stays a stub until the growing street exists.
- A skip key shown on screen; a public "replay tutorial" method (clears `TutorialSeen`) that How to Play will call later.
- Gentler first shift: if the host has not seen the tutorial, shift 1 uses `TutorialTuning.PatienceMultiplier` (default 1.6) and the pacing director's first event comes later.
- Launch args `-tutorial` and `-notutorial`; `-bot` and batch runs default to off. A PlayMode test runs a bot through every step with `-tutorial`.
- Screenshots of every step in `en` and `ar`, looked at.

---

## Not in this prompt (Prompt 15)

Slice D (vacant building slots in `Street_01`, the replicated `Active` flag, the next-shift preview, the income model and peak-request numbers), slice E2 (How to Play and its seven screenshot modes), `docs/BETA_TEST_PLAN.md` and the folder READMEs. Do not start them.

## Docs and verification

- Update `CLAUDE.md` (`-tutorial`, `-notutorial`, `-pacing off`) and `docs/DESIGN.md`, and add the finished items to `docs/BETA_TEST_PLAN.md`.
- Every slice: compile with zero errors and no new `PowerCutCrew.*` warnings, EditMode and PlayMode green with `-testFilter PowerCutCrew`, UI checked in `en` and `ar`, bot runs with zero errors or exceptions, zero-cost rule.
- Final report: what changed per part, the numbers, every default chosen, and two lists: "verified" (with the screenshot or test) and "not verified".
