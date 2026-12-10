# Prompt 17: held cables ignore loose items, close the open failures, clean the repo

Self-contained prompt for Claude Code (Windows, Unity 6000.3.26f1). Read `CLAUDE.md`, `docs/DESIGN.md` ("Prompt 16 report", open questions) and the Prompt 16 rows of `docs/NETWORKING.md` first. Prompt 16 is the history: `docs/prompts/prompt-16-cables-and-upload.md`. Class and file names below come from the Prompt 16 final report and the code on `feature/prompt-16-cables-and-upload` (`3d4aa95`): **read the code and confirm each name before editing**, and say in the report where a name was different.

All rules from `CLAUDE.md` apply: game rules in plain C# classes, thin MonoBehaviours, every tunable in a `TuningConfig` asset, host-authoritative, all text through Localization in `en` and `ar`, free tools only. Unity batch runs need the Editor closed. **One Unity process at a time.**

**Honesty rule (as in Prompts 15 and 16).** "Done" means a test passed, a log you can point at, or a screenshot you opened with Read and looked at. Everything else goes in a list called "not verified". Do not write "not checked" and move on: check it, or say exactly why you could not.

**Cause before fix.** First make the problem happen in a test, name the cause (which collider, which body, which number), then change code. A fix whose test never failed does not count. If you cannot reproduce something, say so and stop on that item.

**Cleaning rule.** Nothing destructive without a list first. The report shows what was listed, what was deleted, how many files and how many MB. Delete only: untracked or ignored files that nothing references, and branches that `git branch -d` accepts (it refuses unmerged ones). **Never** rewrite history, force-push, push at all (unless asked), or `git clean -fdx`. Do not scan `Library/` (3 GB: `git status --ignored` and `du` on it time out); say `-- Library` or skip it.

**Order:** Part 0, then 1, 2, 3, 4. One commit per part (cleaning is its own commit, tracked changes only). Compile + EditMode + PlayMode after Parts 1 and 2.

---

## Where Prompt 16 ended (starting point)

Prompt 16 was **not merged**: `feature/prompt-16-cables-and-upload` holds 8 commits (`9dcd593` to `3d4aa95`). What it settled:

- Part 1a: cables no longer snap by themselves in `Street_01`. Four causes fixed: the plug was flung at the hand at 20 to 50 m/s (hold point now capped at `HoldBodyMaxSpeed` 8 m/s, spring lead `HoldSpringMaxLead` 1 m), the upper coils lay on top of the lower ones (`UpperCoilBehind` 3.2 m, later turned so the plug end lies on the generator side), the clipboard hooked outlet 1's rope (`CableNet.PassThrough`), the rope was too soft (`SegmentSpring` 1000 to 4000).
- Part 1b: the 122 cm corner pin was **not reproduced** (the plug reached the hand in 0.34 to 0.97 s from every side, also on the code before Prompt 16).
- Part 1c: 36 crossing paths, 0 snaps, peak stretch 11 %, until PlayMode run D.
- Part 2: upload broken down by category (`UploadBreakdown`); host average 85 to 115 kbps (before: about 108), peaks 250 to 360. Written budget in `docs/NETWORKING.md`.

What it left open:

- **Run D failed for real:** `ACarriedCable_CrossingThreePluggedOnes_NeverSnaps(17)`: a carried cable, dragged back from socket 6, caught on a **can lying on the ground**; one rope joint opened to 5.1 m (`hit_by_Can`, 34 % stretch). `hit_by_Can` is also the biggest snap bucket in the bot runs (P1 4, P2 3).
- The test failed 1 time in 5 runs after the upper coils were turned, 0 in about 6 before: too few runs to tell whether the turn matters.
- **Run C** was a false red: the laptop went to sleep mid-test (Windows logged sleep 09:17:56, Modern Standby until 09:21:58).
- `hit_by_CableSegments` still happens when a carried cable drags a cable **someone else is holding**; test 1c only covers plugged cables.
- Not explained: the **B2 late-join failure** (one `-verify` check, on an old build) and the **`SpareBelt_Client` hang** (seen once in Part 1, not reproduced).
- PlayMode was **not green twice in a row on the final code**; the last one-line JSON fix was never run through PlayMode. The 50-minute solo run and Part 2 case (c) were not run.
- Untracked leftovers: `Assets/InitTestScene*.unity` (+ `.meta`), `.claude/`, `Claude outputs/`.

---

## Part 0: decision, set-up

**Decision C (owner), default used if not changed:** the rope of a **held** cable ignores **loose items** (cans, wrench, extinguisher, spare belt: every grabbable item that is not a cable plug), including items in another player's hand and release ghosts. **Plugged cables keep colliding with items** (a can may sit on a plugged cable), so the `CLAUDE.md` rule "held items collide with the world and cables" stays true for everything except the one rope a player is carrying right now. Decision A (cables may catch on each other, but must not snap the carried cable) and Decision B (`"drum"` kept) stay as in Prompt 16. The alternative, a physics fix for the heavy-can-against-light-rope problem, is **not** in this prompt: if the owner prefers it, skip Part 1 and say so.

Set-up:

1. `git status`. Create `feature/prompt-17-can-rule-and-cleanup` from `feature/prompt-16-cables-and-upload`. This prompt's own file (`docs/prompts/prompt-17-can-rule-and-cleanup.md`) is already in the working tree: commit it as the first commit.
2. **Power.** The machine must be plugged in and must not sleep during runs. Write `tools/stay-awake.ps1` (a small PowerShell script that calls `SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED)` through `Add-Type` and holds it until a given process id exits, or for N minutes) and use it for every run longer than 2 minutes: `Start-Process` the script next to Unity, or wrap the Unity call. Do not change the user's Windows power plan.
3. Baseline logs: compile, EditMode, PlayMode on the untouched branch into `Logs/p17-baseline-*`. Say which tests (if any) are red before you start.

---

## Part 1: held cables ignore loose items

1. **Reproduce first.** Add to `StreetCableTests` a case that carries a cable (each open outlet) across a can lying on the ground, at several can positions and carry paths (fixed seeds), plus the exact path and seed of run D (path 17). Also: a can held by **another** player and the extinguisher and wrench on the ground. It must fail on the current branch with `hit_by_Can` or `hit_by_Extinguisher`; keep that log as `Logs/p17-can-unfixed.log` and name the contact (rope body index, can path, layer) from the snap probe.
2. **Implement Decision C.** Constraints:
   - Host only (the rope physics is host-only; no network change).
   - Only a cable in the **Held** state; plugged, snapped and piece states collide with items as before. When a carried cable is **plugged in with its rope lying through a can**, nothing explodes: no jump, no pop-out, no stretch spike (test it: plug in over a can, wait 10 s, assert the cable stays plugged and the can moved less than a set distance; a can shoved out slowly by depenetration is fine).
   - Still collides with the world, other cables' segments and plugs, and everything it collided with before except loose items.
   - No per-frame allocations; no `Physics.IgnoreCollision` pair explosion (items x 31 bodies x cables): prefer a layer or a collision-matrix entry, or a tiny pooled set updated on state change. Measure the host frame cost with `-perflog` against Prompt 16 (no visible change expected) and say how you did it.
   - Numbers and switches in `CableTuning` (for example `HeldRopeIgnoresLooseItems`, default on), so the owner can turn it off.
3. The test from step 1 passes with 0 snaps in 3 repeated runs; the pop-out tests, `ThePlug_OnATautRope_StaysInTheHand_UntilTheCableSnaps` and its outlet-1 twin stay green (a real over-stretch must still snap).
4. **The cable held by someone else.** Add the two-holder test (one carried cable dragged across a cable another player holds, both host-side poses only). If it snaps, find the cause and fix it with the same kind of switch only if it is the same mechanism; if not, report the cause and leave it (Decision A allows catching, not snapping).
5. **Pop-outs by cause.** After the rule, run the P2 bot configuration (host + 3 bots, `-netsim bad -verify -shifts 5 -shiftseconds 150`) and report snaps **and pop-outs** by cause per outlet, next to Prompt 16's P1 and P2. If plugged cables still pop out because of cans, say how often and stop there (owner decides).
6. **Settle the upper-coil question with numbers.** Add a soak variant of the crossing test (category `Soak`, left out of the normal run) that repeats the 36 paths with 10 seeds each and prints snaps by cause and the peak stretch. Run it on `5630302` (before the coils were turned, a separate worktree if the machine can afford a Library import, otherwise by toggling `UpperCoilBehind` / the turn in a local edit and say so) and on the final code. Keep the turn if it is not worse; revert it only if the soak shows it is. Either way report both rates.
7. `CLAUDE.md`: replace the held-layer sentence about cables with the exact rule (a carried cable's rope ignores loose items; everything else collides). Update `Scripts/Cables/README.md`.

---

## Part 2: the open failures

1. **B2 late-join failure.** Find it: the Prompt 16 B2 row in `docs/NETWORKING.md` and the log folder it names. Quote the failing check and field. Re-run the late-joiner configuration (host + 3 bots `-netsim bad -verify -shifts 5`, a late joiner `-verify` at about 500 s, as in Prompt 15 F1) **three times** on the final build. All three clean: report "not reproduced in 3 runs" with the original failure quoted. If it reproduces, name the field and fix the cause (not the tolerance), with a test.
2. **`SpareBelt_Client` hang.** Run the `SpareBelt_Client` case (it lives in `HeldItemMovementTests`; confirm) **20 times in isolation and 5 times inside the full PlayMode order**. The `HeldItemMovementTests` cases carry `[Timeout(1800000)]`, i.e. 30 minutes, so a hang looks like a stalled run for half an hour: measure each net PlayMode test's normal duration and set a timeout of about three times that, so a hang fails with a message (and a log of where it waited) instead. If it hangs, find where (the awaited condition) and fix the cause. If not, say "not reproduced in 25 runs" and keep the timeouts.
3. **No false reds from sleep.** With `tools/stay-awake.ps1` in place, add a line to the PlayMode runner docs in `CLAUDE.md` (run C was a sleep). Do not add test code that tries to detect sleep.
4. **`[Move] blocked by ...` log spam.** One bot run produced 54 000 of these lines (host logs of 116 MB, `Logs/` is 1.4 GB). Rate-limit the dev log to one line per blocker per second (keep `LastBlocker` / `BlockerPaths` as they are; `HeldItemMovementTests` read them). No other behaviour change.

---

## Part 3: cleaning

Do all of it, in this order, one list per item in the report (found / removed / kept and why). Only the first and last items are committed; the rest is the local disk.

1. **`Assets/InitTestScene*.unity` and `.meta`.** They are written by the Unity Test Framework (`CreateBootstrapSceneTask`, `Assets/InitTestScene<guid>.unity`) and normally deleted at the end of a run; an interrupted run (sleep, kill, low memory) leaves them. Delete the untracked ones. Add `/Assets/InitTestScene*.unity*` to `.gitignore`. Write `tools/clean-test-leftovers.ps1` (deletes only files matching that pattern that are untracked) and call it at the start of the run recipe in `CLAUDE.md` ("after an interrupted run, run it before the next one"). Do not patch the package.
2. **`.claude/` (67 MB) and `Claude outputs/` (8.5 MB)** are untracked tool folders, not part of the game. Do not delete them. Add both to `.git/info/exclude` (local, not committed) so `git status` is clean; list the top level of each in the report so the owner can judge.
3. **Merged branches.** `git branch --merged main` lists 20 local branches (`feature/beta-v1`, `feature/breakdowns`, `feature/buildings-shift`, `feature/core-loop`, `feature/net-foundation`, `feature/playtest-build`, `feature/prompt-13-beta-02`, `feature/prompt-15-beta-02-finish`, `feature/ribbon-and-menu`, `feature/upgrades`, `fix/06c-playsolo-nre`, `fix/14b-held-item-movement`, `fix/beta-0.1-bugs`, `fix/cable-visuals`, `fix/menu-cursor`, `fix/plug-prongs`, `fix/readability-followup`, `fix/shift-tuning`, `fix/verify-recheck`, plus `main`). Delete them with `git branch -d` **after** this prompt's merge (Part 4), keep `main`. `git remote -v` first: delete no remote branch. The two spike branches (`spike/ngo`, `spike/fishnet`) are unmerged by design: **keep them** (default; the owner can drop them) and note in `docs/DESIGN.md` that NGO was chosen on Oct 11.
4. **Dead worktrees.** `git worktree list` shows two entries marked prunable (`C:/Dev/pcc-spike-fishnet`, `C:/Dev/pcc-spike-ngo`; the folders are gone). Run `git worktree prune`, and say whether any other worktree you made (Prompt 15 bisect, Prompt 16 baseline) is left over; remove those with `git worktree remove`.
5. **`Logs/` (1.4 GB, git-ignored).** The October folders (`B1` to `V2`, `R06*`, `K1` to `K7`, `P1`..`P3`, `S1`..`S4`, `U1`..`U4`, `Soak`, `Q1`, `C06`, `P1.out`, `Packages-Update.log`) are Prompt 04 to 09 runs. First `grep` every `Logs/...` path named in `docs/*.md` and `CLAUDE.md`; **keep those**, keep everything from Prompt 15 and 16 that the docs cite (the Prompt 16 run C and run D logs, `held-unfixed.log`, `held-fixed.log`, `shots-p14.log`), and keep the last two days. List the rest with sizes, then delete them. Report MB before and after.
6. **`Builds/` (2.7 GB, git-ignored).** List its contents with dates. Keep the newest development build of the branch, plus any zip that was sent to a tester (`PowerCutCrew-playtest*.zip`) or is named in `docs/PLAYTEST.md`. Delete older builds.
7. **`docs/screenshots/` (163 MB, 84 entries).** Do not delete anything referenced from any `docs/*.md`, `CLAUDE.md` or a README. List the unreferenced images by folder; delete only those that are clearly superseded retakes (same name in a later `prompt1x/` folder). Say plainly that the images are Git LFS objects already in history, so this tidies the tree but does **not** free LFS quota. Run `git lfs ls-files --size` and `git lfs status`, report the LFS size against the 10 GiB limit in `CLAUDE.md`, and the biggest ten files.
8. **Git housekeeping.** `git count-objects -vH` shows about 5 600 loose objects: run `git gc` (not `--aggressive`, no pruning of reflog). `git fsck --no-dangling` must print nothing.
9. **Docs that now say something untrue.** `grep` `CLAUDE.md`, `docs/DESIGN.md`, `docs/BETA_TEST_PLAN.md`, `docs/PLAYTEST.md` and every `Scripts/*/README.md` for "Not built", "Proposed", "stub", "not investigated", "open (", and lines about outlet 1, the generator corner, cables on cables and the drum; fix each to match the code as of this prompt. Tick or rewrite the matching open questions in `DESIGN.md` (outlet 1 and the corner: closed with the causes from Prompt 16; cables on each other: Decisions A and C; drum: kept). `docs/PLAYTEST.md` must list the hand tests of the "needs Mouhamad" list below. `docs/prompts/` must hold Prompts 13 to 17.
10. **Dev-only code.** Check that everything added in Prompts 15 to 17 for measuring (the snap probe, `UploadBreakdown`, the stretch logging, the `[Move]` blocker log) is behind `DEVELOPMENT_BUILD || UNITY_EDITOR` or is allocation-free in a release player, and say how you checked. Check `BuildTools` for a **release** (non-development) Windows build; if there is none, add one line to `DESIGN.md` open questions ("no release build target yet; needed before the Steam page"), and do **not** build one now. `steam_appid.txt` stays out of release builds.
11. **Compile warnings.** Zero from `PowerCutCrew.*`. The one `com.unity.pipeline` package warning is not ours; leave it and say so.
12. Last: `git status` must show no untracked files and no modified tracked files other than the hidden Unity churn (`tools/git-hide-unity-churn.ps1`; re-run it if a font SDF asset shows up again). Commit the tracked cleaning changes (`.gitignore`, the two scripts, docs, `CLAUDE.md`) as one commit "Prompt 17 part 3: cleaning".

---

## Part 4: final verification, merge

1. Compile with zero errors and zero new `PowerCutCrew.*` warnings. EditMode green.
2. **PlayMode green twice in a row on the final code**, `-testFilter PowerCutCrew`, plugged in, `tools/stay-awake.ps1` running. If a test is red, find the cause: do not rerun until it passes. Keep all four logs.
3. Bot runs with 0 errors and 0 exceptions: host + 3 bots `-netsim bad -verify -shifts 5 -shiftseconds 150` with a client leaving and a late joiner (as Prompt 15 F1; late-join checks 100 % OK); one solo run `-solo -host -bot -autostart -shifts 5 -shiftseconds 150`; report snaps and pop-outs by cause per outlet and the host upload (average / peak, twice) to show the can rule did not raise it.
4. The **50-minute solo run** once, if the machine can stay up (plugged in): report snaps by cause. The lone bot is weak, so no snaps is a regression check only.
5. Windows development build, log without errors, exe and `Managed` DLLs newer than the commit.
6. If everything is green: merge `feature/prompt-16-cables-and-upload` into `main` (`--no-ff`), then `feature/prompt-17-can-rule-and-cleanup` into `main` (`--no-ff`); no squash, no push. Then delete the merged local branches listed in Part 3 item 3 plus the two feature branches of Prompts 16 and 17 with `git branch -d`. If anything is red, leave both unmerged and say why.

---

## Not in this prompt (parked)

- Weak bots (the lone solo bot powers nothing in some shifts); `PerfLog`'s negative CPU column with vsync.
- A physics fix for how heavy items and the light rope push each other (the alternative to Decision C).
- A release build target and the Steam page work.

---

## Final report

Per part: what changed, the numbers, every default (Decisions A, B, C), where a name in this prompt did not match the code. For Part 1: the failing and passing logs, snaps and pop-outs by cause before and after, the soak rates for the upper coils. For Part 2: the B2 field and what the three runs showed, the hang runs (25). For Part 3: one line per item (found / removed / kept, MB freed). Then two lists:

- **Verified**: each item with the test name, the log, or the screenshot you opened.
- **Not verified**: anything built from reasoning alone, never run, or that needs a human.

End with a short "needs Mouhamad" list: carry a cable past dropped cans, a wrench and a friend's held cable, and sprint and turn with it (the stiffer rope and the 8 m/s hold cap change the feel of every cable); walk off with a cable wrapped round the skip bin; take a plug from in front of the generator; walk with the fuel can, pour while walking, the flashlight with a friend; the tutorial and How to Play in Arabic (a native reader); the two-PC Steam test against the Part 2 numbers; keep the laptop plugged in; and, before the store page goes up, the trademark check and the Steam store search for "Power Cut Crew".
