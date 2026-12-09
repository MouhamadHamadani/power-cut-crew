# Prompt 15: close 14b, fix what was left open, build the rest of Beta 0.2

Self-contained prompt for Claude Code (Windows, Unity 6000.3.26f1). Read `CLAUDE.md` and `docs/DESIGN.md` first. Prompt 13 is still the spec for slice D (growing street) and slice E2 (How to Play); Prompts 14 and 14b are the history. Class and file names below come from `CLAUDE.md` and earlier prompts: **read the code and confirm each name before editing**, and say in the report where a name was different.

All rules from `CLAUDE.md` apply: game rules in plain C# classes, thin MonoBehaviours, every tunable in a `TuningConfig` asset, host-authoritative, all text through Localization in `en` and `ar` (RTL, `farsi` off, Arabic-Indic digits), colours / fonts / sprites from `Resources/UiTheme`, every motion respects `ReduceMotion`, free tools only. Unity batch runs need the Editor closed.

**Honesty rule.** "Done" means a test passed or a screenshot you opened with Read and looked at. Everything else goes in a list called "not verified". Do not write "not checked" and move on: check it, or say exactly why you could not.

**Order:** Part 0, then 1, 2, 3, 4, 5. Nothing new until Part 0 and Part 1 are finished. One commit per part (Part 0 may be several). Compile + EditMode + PlayMode after each part.

Session note (Dec 7, 2026): this session did Part 0 and Part 1 only; Parts 2 to 5 are for the next session. The bisect in Part 0 step 3 was dropped by the owner ("not bisected, cause proven directly").

---

## What the audit of Nov 29 to Dec 6 found (starting point)

- Branch `fix/14b-held-item-movement` has an **uncommitted** fix and test since Nov 30: `NetworkPhysicsItem.cs` (held items move to the Ignore Raycast layer, `HeldLayer`), `PlayerController.cs` (`excludeLayers` plus a dev-only `[Move] blocked by ...` log and `LastBlocker` / `BlockerPaths`), `NetDebugOverlay.cs`, the PlayMode asmdef (+ `Unity.Netcode.Components`), and the new `HeldItemMovementTests.cs`. Never committed, no report written.
- Nov 30 logs: EditMode 418 / 418, PlayMode 61 / 61 (18 `HeldItemMovementTests`), the two Prompt 14 failures (`ReturnToMenuCursorTests`, `NetUpgradeTests.ABiggerCableCarriesTheSameBuilding_WithoutMelting`) now pass, bot run host + 3 clients `-netsim bad` 120 s with 0 errors and 0 exceptions, no `PowerCutCrew.*` compile warnings or errors in those logs. That evidence is from logs only; **re-run everything yourself**.
- Walked distances with the item are 98 to 102 % of the distance without it in the cases the log shows. Good, but: the `[Move] blocked by ...` line never appears in the suite log (the fix was already in), so **the cause is not recorded anywhere**, and there is no proof the test failed before the fix.
- Prompt 14 Part 1 was only partly proven: `docs/screenshots/prompt14/` holds 15 images (clipboard 2 m only, two pitch shots, marker before / after, flashlight shots, two pour shots at mid range, no tutorial steps). The bot-run numbers asked for in 14 Part 1.5 (longest quiet stretch with pacing on / off, Angry and recoveries, host upload vs Prompt 10, `-perflog`) are **not in any doc**; only raw `Logs/perf/*.log` from Nov 29 exist.
- Uncommitted noise that must not be committed: the four `Art/Fonts/* SDF.asset` files and `addressables_content_state.bin`. Untracked: `.claude/`, `Claude outputs/` (not ours, leave alone).
- Prompts 13, 14 and 14b are only in the Claude Project, not in `docs/prompts/` (which stops at prompt 12).
- Not built (Prompt 13 slices): D (vacant slots in `Street_01`, replicated `Active` flag, next-shift preview, economy re-check, peak requests) and E2 (How to Play, seven `-shot howto*` modes, Replay tutorial). `docs/BETA_TEST_PLAN.md` section 21 still has unticked rows.

---

## Part 0: close 14b properly

1. `git status` first. Commit **only** the fix, the test, the overlay and the asmdef change. Leave the fonts and `addressables_content_state.bin` out (`git checkout` them or `git update-index --assume-unchanged`, your call, but report which and why they change).
2. **Prove the cause.** Stash the fix (keep the test and the `[Move]` logging), run `HeldItemMovementTests` on the unfixed code, and watch it fail. Read the `[Move] blocked by <collider path>, layer <name>, normal <v>` lines and name: the collider, its layer, who owns it (local copy, networked item, hand object, ghost copy), and why forward is blocked while sideways slides. Then re-apply the fix and watch it pass. Keep both logs in `Logs/`.
3. **Bisect.** Run the same test on `main` and on each commit of `feature/prompt-13-beta-02` in a separate worktree. Report the first bad commit, or "already on `main`".
4. **Check the layer choice.** The fix reuses Unity's built-in Ignore Raycast layer (index 2) as the held layer. Confirm nothing else depends on layer 2 or is now wrongly skipped (interaction ray, flashlight aim ray, extinguisher / pour aim, `HandsRig` copies, a plugged plug, `CableModel` collisions, release ghost). If something is affected, use a dedicated `HeldItem` layer in the collision matrix instead and say so. A thrown or dropped item must still collide with the world, the cables and other players as before.
5. Extend the test only where a gap shows: the drum and the plug next to the existing can / wrench / extinguisher / belt cases, the four diagonals while pouring, and a player standing still while another walks into the held item. Re-run the cable settle tests and the release-pose tests.
6. Merge `fix/14b-held-item-movement` into `feature/prompt-13-beta-02`, then create `feature/prompt-15-beta-02-finish` from it. Copy Prompts 13, 14, 14b and this prompt from the Project into `docs/prompts/` (`prompt-13-beta-02-feel-and-onboarding.md`, `prompt-14-verify-flashlight-tutorial.md`, `prompt-14b-held-item-movement.md`, `prompt-15-finish-beta-02.md`).
7. Write the 14b report into `docs/DESIGN.md` (short: cause, first bad commit, fix, numbers) and add the held-item rule to `CLAUDE.md` (held items live on the held layer and never block any player; they collide with the world and cables).

---

## Part 1: finish the proof Prompt 14 asked for

Take every screenshot below, **open each one with Read and look at it**, fix what looks wrong, retake. Save them in `docs/screenshots/prompt15/`.

- Clipboard at 1 m, 2 m, 3 m, `en` and `ar` (only 2 m exists).
- A wrench, a plug, the extinguisher, the fuel drum (two-handed) and a full jerrycan being poured: in the holder's first person and from a second player. The drum must sit between both hands, one-hand items at the right hand.
- Look pitch: up 60, level, down 60, down 85, holding nothing, the wrench and a full can, first person and second player. No arm clipping into the body or floor.
- Pour stream with `-shot pour` at 0.5 m, 2 m, 6 m at night. If it still reads as a straight thin ribbon with an upright can, fix it as in Prompt 13 slice A4.
- Flashlight: no light, light on, one building powered, hands busy, remote beams, `en` and `ar`.
- **Tutorial: every step 0 to 7 in `en` and `ar`** (none exist yet), plus two one-time tips (sputter and Angry).
- Marker overlap before / after in `en` and `ar` (exists; re-check after Part 0 changes).

Then the numbers nobody recorded. Run and report in `docs/NETWORKING.md` (new rows, same table style):
- Solo `-solo -host -bot -shifts 5`; host + 3 bots `-netsim bad -shifts 5` with one client dropping mid-run; each with and without `-pacing off`.
- Longest quiet stretch per shift (targets: under 40 s on shift 1, under 25 s later; if missed, tune `PacingTuning` and rerun), Angry count and recoveries, uptime, money, breakdowns, errors and exceptions (must be 0), host upload against the Prompt 10 numbers (within +10 %).
- A `-perflog` report from a built player (fps average and 1 % low) with four flashlights on.

Also:
- The fonts: say why the SDF assets change on every open and add whatever stops them showing up in `git status` (Git rule or documented workflow). Do not commit them.
- Two full PlayMode runs in a row, `-testFilter PowerCutCrew`, both green. If a flaky test shows up (the earlier `NetUpgradeTests` case passed alone and failed in the full run), find the real cause; do not retry until it passes.
- Compile log: zero errors, zero warnings from `PowerCutCrew.*`.

---

## Part 2: slice D, the growing street

Spec: Prompt 13 slice D, unchanged. Short form of what has to exist at the end:

- `Street_01` has **7** building slots (the first four exactly where they are; 3 new pre-placed vacant slots, each with its own socket, `building i owns socket i`, 4 to 11.5 m from the generator outlets, each visibly different, names in `en` + `ar`). `Street_Greybox` keeps its four.
- Vacant = dark windows, no marker, socket cover closed. Switched on by a replicated `Active` flag in `BuildingNet`, never spawned, so late join works.
- `ShiftTuning.BuildingsPerShift = {4, 5, 6, 6, 7}`; newcomers roll 5 A 75 % / 10 A 25 %, at most one new 10 A per shift, seeded on the host. `Shift.BuildingSchedule` already exists with tests: use it, do not write a second one.
- Demand growth +4 % per shift (check the value really is +4 %, compounding, and the "extra simultaneous request every second shift" rule still holds).
- At the start of the Summary the host rolls the next shift and replicates it (`NetworkList`). The Summary shows a **Next shift** panel (name, current A to next A with one decimal, `+4 %` badge, `NEW` badge, total amps). During the shift each marker shows its amps with one decimal and a `+4 %` chip for 30 s; banner "New building: <name> (X A)". `en` + `ar`. Turn the "new building joined" tutorial tip from a stub into the real tip.
- More buildings than outlets is intended. Check unplugging and moving a cable between sockets for **every** socket.
- Bots handle up to 7 buildings; `-shifts 5` finishes.
- Tests: EditMode (schedule, amp roll, one-10 A rule, next-shift roll, replication data), PlayMode (`Active` flags and the next-shift list on a late joiner, `-verify` extended), cable settle tests for the new sockets. Update the test that compares sockets between scenes so it compares only the first four.
- Report: income per shift against the upgrade tree (change at most one price or number if it no longer fits), peak simultaneous requests per shift, where cables melt in the bot runs.
- Screenshots (`en` and `ar`): the street with 4 and with 7 buildings, a vacant slot, the Next shift panel, the new-building banner, the marker chip.

---

## Part 3: slice E2, How to Play

Spec: Prompt 13 slice E2, unchanged.

- A **How to Play** button in the main menu and the pause menu (mouse, keyboard, gamepad; Esc / East goes back one screen; layout mirrors in Arabic).
- Seven pages, one screenshot and 2 to 3 short lines each: 1 goal of a shift, 2 controls (flashlight and the two-handed rule), 3 generator and fuel, 4 cables and plugs, 5 buildings, happiness, Angry and new buildings every shift, 6 breakdowns and fire, 7 upgrades. The last page has **Replay tutorial** (calls the existing replay method that clears `TutorialSeen`).
- Screenshots come from new `-shot howto1` to `-shot howto7` modes, taken **after Part 2** so they show the flashlight, the new hands and the 7-building street. 1280x720, at most 200 KB each, in `Assets/_Project/Art/HowToPlay/`, covered by the Git LFS rules. **No text baked into the images:** callouts and arrows are live localized UI placed from a ScriptableObject with normalized positions. Record the images in `docs/ASSET_STATUS.md` (`LedgerTests` must stay green).
- PlayMode test that opens every page from both menus and the Replay button; EditMode test that every page has `en` and `ar` strings.
- Look at every page in `en` and `ar`.

---

## Part 4: docs and housekeeping

- `docs/BETA_TEST_PLAN.md`: add rows for Part 2 and Part 3; tick only what a test or screenshot proves, leave the hand-test rows unticked and mark them "needs a human".
- Folder READMEs: every `Assets/_Project/Scripts/*` folder has an up-to-date `README.md` (what it owns, the main classes, what may reference it). Add the missing ones and update the ones that changed in Beta 0.2 (Characters, Shift, Core, Buildings, Net, UI).
- `CLAUDE.md`: new launch args and `-shot` names (`howto1` to `howto7`, anything added in Part 1), the Beta 0.2 "what is in" paragraph updated (remove "Not built (Prompt 15)"), the held-layer rule.
- `docs/DESIGN.md`: Beta 0.2 section updated (growing street and How to Play now built; status lines corrected), open questions list refreshed. Leave `V2 Ideas (parked)` alone.
- `docs/THIRD_PARTY.md` only if a dependency was added (none expected).

---

## Part 5: final verification and build

1. Compile with zero errors and zero new `PowerCutCrew.*` warnings.
2. EditMode green, PlayMode green **twice in a row**, `-testFilter PowerCutCrew`.
3. Bot runs with zero errors or exceptions: solo 5 shifts; host + 3 bots `-netsim bad` 5 shifts with a client dropping; `-verify` clean on a late joiner (flashlight, `Active` flags, next-shift list, tutorial step).
4. `-perflog` from a built player with 7 buildings and four flashlights.
5. Windows development build (`BuildTools.WindowsDevelopment`), check the build log has no errors, and that the exe and `PowerCutCrew_Data/Managed` DLLs are newer than the commit you built from. Do not let an old exe count as a result.
6. Zero-cost rule: no paid packages or services; `steam_appid.txt` development builds only.
7. If everything is green, merge `feature/prompt-15-beta-02-finish` into `main` with a merge commit as in earlier prompts (do not squash, do not push unless asked). If anything is red, leave it unmerged and say why.

---

## Final report

Per part: what changed, the numbers, every default you chose, and where a name in this prompt did not match the code. For 14b: the cause (collider, layer, why forward only), the first bad commit, the walked distances with and without each item. Then two lists:

- **Verified**: each item with the test name or the screenshot you opened.
- **Not verified**: anything built from reasoning alone, never run, or that needs a human.

End with a short "needs Mouhamad" list for the hand checks that code cannot do: walk forward holding the fuel can (host and client), pour while walking, flashlight with a friend, the tutorial on a fresh profile in Arabic, How to Play pages in Arabic, a two-PC Steam test.
