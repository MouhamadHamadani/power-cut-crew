# Prompt 16: cables that stop snapping on their own, and where the host upload grew

Self-contained prompt for Claude Code (Windows, Unity 6000.3.26f1). Read `CLAUDE.md` and `docs/DESIGN.md` first (open questions, "Prompt 15: where a held cable plug sits") and the Cables and Net sections of `docs/NETWORKING.md`. Class and file names below come from those docs and the code as of `main` after the Prompt 15 merge (`dc7795`): **read the code and confirm each name before editing**, and say in the report where a name was different.

All rules from `CLAUDE.md` apply: game rules in plain C# classes, thin MonoBehaviours, every tunable in a `TuningConfig` asset, host-authoritative, all text through Localization in `en` and `ar`, free tools only. Unity batch runs need the Editor closed. **Run one Unity process at a time**: Claude Code's shells were killed for low memory twice in Prompt 15 (the bot runs with four players are the heavy ones), so do not run a bot run next to a test run, and say in the report if a run had to be shortened.

**Honesty rule (as in Prompt 15).** "Done" means a test passed or a screenshot you opened with Read and looked at. Everything else goes in a list called "not verified". Do not write "not checked" and move on: check it, or say exactly why you could not.

**Cause before fix.** For every item below, first make the problem happen in a test (or a log you can point at), name the cause (which collider, which body, which number), and only then change code. A fix without a test that failed before it does not count. If you cannot reproduce something, say so and stop on that item instead of guessing.

**Order:** Part 0, then 1 (a, b, c), then 2, then 3. One commit per part (Part 1 one per sub-item). Compile + EditMode + PlayMode after each part. Work on `feature/prompt-16-cables-and-upload`, created from `main`.

---

## Why this prompt exists

Prompt 15 ended with the game feature-complete for Beta 0.2 and the next gate outside the code (hand tests, playtests with friends, clips, the Steam page). Two things in the numbers will be felt in the first minutes of a playtest or in the first two-PC Steam test, so they are fixed before it:

1. **Cables snap by themselves** (three separate causes, all seen in Prompt 15's runs).
2. **Host upload is 40 % above Prompt 10** (F1: 108.3 kbps average / 330.6 peak against R2: 77 / 279), the number that matters for two PCs on Steam.

Weak bots and the negative perf-log CPU column are known and **not** in this prompt (see the end).

---

## Part 0: owner decisions and set-up

Two open questions from `docs/DESIGN.md` decide what Part 1c builds. The owner (Mouhamad) can change them before the run; if he has not, **use these defaults** and write them into the report:

- **Decision A, cables catching on each other:** default = *fix the snap, keep the tangling.* A cable lying across another may still catch, drag and look messy (that is part of the comedy); it must not snap the cable a player is carrying. If the owner chooses "keep the snap as comedy", skip Part 1c's fix, keep its test as a measurement, and say so.
- **Decision B, the unused `"drum"` entry in `HoldStyleTuning`:** default = *keep it, change nothing.* There is no carriable drum (`FuelDrum` is the fixed refill point). Tick the question in `DESIGN.md` with "kept for a possible carriable drum, unused in Beta 0.2".

Set-up:

1. `git status`. The untracked `Assets/InitTestScene*.unity` files and `.claude/`, `Claude outputs/` are not ours: leave them out of every commit (find out which test writes the `InitTestScene` files and say so in the report; do not fix it here). The four `Art/Fonts/* SDF.asset` files and `addressables_content_state.bin` stay out too (`tools/git-hide-unity-churn.ps1`).
2. Run compile, EditMode and PlayMode once on the untouched branch and keep the logs in `Logs/` as the baseline (`-testFilter PowerCutCrew`). Everything below is compared against them.
3. Build a development build of the branch point for the Part 2 baseline runs (do not reuse an old exe; check the DLL dates against the commit).

---

## Part 1: cables that snap by themselves

Numbers that matter (`CableTuning`): rope 12 m, 30 segments of 0.4 m, snap = more than 15 % stretch for 0.5 s while held (`SnapStretch`, `SnapSeconds`), pop-out = more than 10 % for 0.5 s while plugged, plug reach 2 m. Every snap and pop-out already logs `[Cable] outlet N snap cause: ...` (`CableNet.Cause`) and counts `snapCause_*` / `popOutCause_*` in `NetMetrics`; use them.

Physics rule from `CLAUDE.md`: in one process all network managers share one physics world, so tests of rope behaviour must be **host-only** (test players only supply poses). Use the real `Street_01` scene (`TestScenes`), not the empty test world: Prompt 15 showed the empty world hides all three problems.

### 1a. Outlet 1 snaps in `Street_01`

Evidence (Prompt 15, `docs/DESIGN.md` and `docs/NETWORKING.md`):

- Every snap of the 50-minute solo bot run was on outlet 1: 6 snaps, 5 `rope_stretched_in_reach` and 1 `hit_by_Can`. The three that were checked came within a moment of a bot taking a plugged outlet-1 plug out of its socket, stretch 26 to 37 % (largest 153 %).
- `Logs/shots-p14.log`: the outlet-1 cable snapped **0.01 s** after the plug was taken from its reel, `rope_stretched_in_reach (stretch 247 %)`.
- The same moves in the empty test world (`NetHoldPoseTests`, outlet 1) are fine: 0.6 cm from the hand while the cable holds, and it snaps only when the holder walks out to about 10 m (17 % stretch).

A stretch of 247 % in 0.01 s is not a walking player: look for a **jump** (a teleport of the plug or of a rope body, an anchor that is not where the coil was laid, a rope body spawned inside a collider and depenetrated at `MaxDepenetrationVelocity`) before you look at forces. Leads, not facts: a prop the rope catches on near outlet 1, the reel / starting coil path (`CableNet.Coil`, `StreetSetup`), the outlet-1 anchor against the socket path.

Do:

1. Write a host-only PlayMode test in `Street_01`: for **each open outlet (0, 1 and, with `-upgradelevels outlets=2` equivalent, 2 and 3)** take the plug from the reel, walk to each of the 7 sockets (and each closed one that opens in later shifts), plug in, unplug, and carry it back; record the maximum stretch and any snap. It must fail on outlet 1 today. Add a probe that, whenever stretch passes 5 %, logs every collider touching a rope body (path, layer) and the positions of the plug and the first and last rope bodies.
2. Name the cause in the report (which object, which layer, or which jump), with the log lines.
3. Fix it at the cause (move or reshape the prop, fix the anchor or coil, fix the spawn). Do not raise `SnapStretch` or `SnapSeconds` to hide it. If the cause is a street prop, change it in `StreetSetup` (the scene is built by the editor script) and keep the first four building slots where they are.
4. The test passes for all outlets and sockets, and `Street_Greybox` is unchanged.

### 1b. A plug taken from in front of the generator catches on its corner

Evidence: in `Street_01`, host standing in front of the generator (outlet 0 on its left side, x -0.66), the plug taken from outlet 0's reel stopped **122 cm from the hand**, pinned on the generator's corner (`OverlapSphere`: `Generator(Clone)` main collider; cable Held, stretch 0 %, hold joint to `HoldBody0` intact, spring 600, about 730 N at that gap). From the outlet's side it reached the hand in 0.52 s and settled 5 cm from the socket. First suspect: the starting coil (`CableNet.Coil` starts "on the generator side of the coil", `theta = PI`).

Do:

1. Test (host-only, `Street_01`): take the plug of **each outlet from four stand points** (in front of, behind, left of and right of the generator, 1.5 m out); within 1 s the plug must be within 10 cm of the right-hand socket, and stay there. It must fail today for at least outlet 0 in front.
2. Name the cause (what the plug is wedged against, and why the hold spring cannot pull it free).
3. Fix at the cause. Options, pick the simplest that the test proves: change the coil start direction or the reel spot per outlet; or let a held plug ignore the generator's own collider while it is being pulled out of the coil (it must still collide with the world, the cables and cans, as the held-layer rule in `CLAUDE.md` says). Do not add a teleport to the hand.
4. Take one screenshot of the corner case after the fix (plug in the hand, host in front of the generator) in `docs/screenshots/prompt16/`, open it with Read, and look at it.

### 1c. A fourth cable carried across three plugged ones snaps

Evidence: in 3 of 5 How to Play shot runs the fourth cable (four outlets open) snapped while being carried across the three plugged cables, `hit_by_CableSegments`, stretch 16 to 57 %. (The shot tool now tries the next socket, which hides it in the screenshots.)

Do, under **Decision A (Part 0)**:

1. Measurement test (host-only, `Street_01`, four outlets open, three cables plugged to three sockets): carry the fourth plug to each remaining socket along at least 8 different paths that cross the plugged cables at different angles and speeds (fixed seed). Record stretch, contacts and snaps. It must reproduce the snap today.
2. Name the cause. Likely shape (check, do not assume): the carried rope drags over another rope (`SegmentFriction` 0.3, contact between rope bodies), stays pinned while the holder keeps walking, and the stretch builds past 15 %.
3. Fix so that crossing a plugged cable never snaps the carried one. Choose the simplest thing the test proves: for example, no snap while the stretch comes from a rope-on-rope contact and the holder keeps moving (a short grace in `CableTuning`), or lower friction between ropes, or ropes of plugged cables lying lower. Every number in `CableTuning`. The cables may still visibly catch and slide off; a player must be able to free a caught cable by walking the other way without it snapping.
4. 0 snaps in all paths, in 3 repeated runs of the test. Check that a genuine over-stretch (the holder walks away from the generator past the rope's length) still snaps: `ThePlug_OnATautRope_StaysInTheHand_UntilTheCableSnaps` and its outlet-1 twin must stay green, and the pop-out tests too.

---

## Part 2: where the host upload grew

Evidence (`docs/NETWORKING.md`, development builds, `-netsim bad`, host + 3 bot clients, `-shifts 5 -shiftseconds 150`, one client leaves late):

| Run | Host upload average / peak |
|---|---|
| Prompt 08 U1 (3 shifts, bots shopping) | 119.6 / 323.1 kbps |
| Prompt 10 R2 (4 buildings, no flashlight, no look pitch) | **77 / 279** |
| Prompt 15 G1 (4 / 5 / 6 / 6 / 7 buildings) | 106 / 336 |
| Prompt 15 F1 (same, a late joiner) | **108.3 / 330.6** (+40 % average, +18 % peak against R2) |

Two cautions before you chase it: (1) run to run the average moves a lot with how the bots happen to move the cables (Prompt 07's B1 control was 154.6 against 117.0 for the same build), so R2 may be a low outlier, not the norm; (2) R2 had four buildings, F1 had up to seven, and between them came the flashlight (`NetPlayer.FlashlightOn`), the look pitch (`HandPitch`, one byte), hold styles, the growing street (`BuildingNet` `Active` / amps / demand, the `NextShift` `NetworkList`) and players walking through cables. Some growth is the price of features and is fine. The goal is to **know**, not to hit 77.

Do:

1. **Measure by category.** `MeteredUnityTransport` only counts total payload bytes. Add a breakdown to `NetMetrics` and the `net-metrics-*.json` (dev builds): bytes and messages sent per second by kind, at least: each `SnapshotStream` name (`pcc.snap` per cable and per chain, the cans and other bodies), NetworkVariable / NetworkList deltas per NetworkBehaviour type (`BuildingNet`, `ShiftNet`, `GeneratorNet`, `CableNet`, `NetPlayer`, ...), RPCs by name, player transform sync, and connection / full-snapshot traffic. The categories must sum to the transport total within 5 %; say what the rest is. Per-shift figures too (the street grows from shift to shift). Keep it off in release builds.
2. **Get a controlled baseline.** Run the same configuration at least **twice** per case and report both numbers, not one: (a) the current build, `-shifts 5` as above; (b) the current build, shift 1 only (4 buildings), which compares with R2 without the growing street; (c) if the machine can afford one more Library import, the commit that closed Prompt 10 built in a separate worktree with the same instrumentation cherry-picked (if it cannot, say so and skip it; do not guess the old breakdown).
3. **Explain the difference** in a table in `docs/NETWORKING.md`: per category, what it costs now per client per second, what it should cost from the design (rate x bytes x clients, as `docs/NETWORKING.md` does for the cable streams), and whether it is necessary. Look first at: cable streams with more plugged cables and the `CableSlowRateHz` / heartbeat settings (are resting ropes really silent?), whether `NetPlayer` fields (pitch, flashlight, hold style) send on change or every tick, `BuildingNet` NetworkVariables that change every frame (a float that wobbles, happiness, a timer) and the number of them x 7 buildings, and any `NetworkList` that is dirtied without a change.
4. **Fix what is avoidable** (send on change, round or quantize, lower the rate of a value nobody needs at 20 Hz, stop dirtying a value that did not change) with the number in `NetTuning` or the relevant tuning asset. Do not reduce what players see: late-join `-verify` (24 core + 24 extras per client) must still pass with 0 failed fields, and the held-item and cable pose tests must stay green.
5. **State the number the Steam test should expect.** Final measurement (same config, twice): host upload average and peak, client download average and peak, with the per-category table. Acceptance: either the average is within +10 % of R2 (84.7 kbps or less), or, if the instrumentation shows the extra bytes are the necessary cost of the features, a written per-category budget with the measured figure against it. The peak was already above the 250 kbps budget in Prompt 04; say what makes the peaks (cable streams moving at once, full snapshots on a join) and whether it matters on Steam relay.

---

## Part 3: docs, final verification

1. Update `docs/NETWORKING.md` (new rows in the same table style, each with the build date and commit it was made from; the per-category table), `docs/DESIGN.md` (open questions ticked or rewritten with the decision and the cause: outlet 1, the generator corner, cables on cables, the drum; a short "Prompt 16 report" like the 14b one), `docs/BETA_TEST_PLAN.md` (rows for the three cable cases, marked "needs a human" where only a person can judge), `CLAUDE.md` only if a launch arg or a rule was added, and the README of every `Scripts/*` folder you changed (Cables, Net).
2. Compile with zero errors and zero new `PowerCutCrew.*` warnings. EditMode green. PlayMode green **twice in a row**, `-testFilter PowerCutCrew`. If a test is flaky, find the cause; do not retry until it passes.
3. Bot runs with 0 errors and 0 exceptions: host + 3 bots `-netsim bad -verify -shifts 5 -shiftseconds 150` (snaps and pop-outs by cause per outlet in the report; target: none `rope_stretched_in_reach`, none from the three cases above), and one solo run `-solo -host -bot -autostart -shifts 5 -shiftseconds 150`. If the machine can run the **50-minute solo run** that first showed the outlet-1 snaps, run it once at the end; the lone bot is weak (it often powers nothing), so its absence of snaps is a regression check only, and the Part 1 tests are the proof.
4. Windows development build (`BuildTools.WindowsDevelopment`), build log without errors, exe and `Managed` DLLs newer than the commit. An old exe does not count as a result.
5. Zero-cost rule. Merge `feature/prompt-16-cables-and-upload` into `main` with a merge commit only if everything is green (no squash, no push unless asked); if anything is red, leave it unmerged and say why.

---

## Not in this prompt (known, parked)

- **Weak bots** (the lone solo bot gets stuck at the generator and powers nothing in some shifts; 54k `[Move] blocked by Generator...` lines in G2; F2 had 19.2 / 0 / 14 / 0 / 29.3 % uptime). Bot runs exercise the systems but say little about balance. Do it when balance matters.
- **`PerfLog` CPU column is negative with vsync** (it subtracts `cpuMainThreadPresentWaitTime`, which is larger than the main thread's time when the frame waits for vsync). fps and GPU ms are right; there is no CPU number yet.

---

## Final report

Per part: what changed, the numbers, every default you chose (Decisions A and B), and where a name in this prompt did not match the code. For 1a to 1c: the cause (object, layer or jump, with the log lines), the test that failed before and passed after, and the snaps-by-cause table from the bot runs. For Part 2: the per-category table, both numbers of each repeated run, and the figure the Steam test should expect. Then two lists:

- **Verified**: each item with the test name, the log, or the screenshot you opened.
- **Not verified**: anything built from reasoning alone, never run, or that needs a human.

End with a short "needs Mouhamad" list for what code cannot do: carry cables across each other in play and say whether the catching is funny or annoying (Decision A); the hand tests (walk forward with the fuel can, pour while walking, flashlight with a friend, the tutorial and How to Play in Arabic); the two-PC Steam test against the Part 2 numbers; and, before the store page goes up, the trademark check and the Steam store search for "Power Cut Crew".
