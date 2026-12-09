# Prompt 14b: a player holding the fuel can cannot walk forward

Small, focused bug fix. Do not start anything from Prompt 14 or 15 here. Work on a branch `fix/14b-held-item-movement` created from `feature/prompt-13-beta-02` (the branch Mouhamad is playtesting). All rules from `CLAUDE.md` apply. Confirm class and file names in the code before editing.

## Symptom (Mouhamad, fully tested by hand, Nov 30)

When a player grabs the fuel can ("the fuel tank"), they **cannot walk forward**. Only sideways and small diagonal movement works. Releasing the can makes movement normal again.

## What I suspect (verify, do not assume)

Forward is blocked but sideways slides, which looks like a **collider in front of the player that moves with the player**, so the controller keeps pushing against it. The can is held in front of the body, so the likely cause is that the held can (or its local copy, the host's kinematic networked item, a ghost copy after release, the `HandsRig` / hold-point objects, or a pour / interact trigger that is not a trigger) has a non-trigger collider that the holder's own `PlayerController` collides with. Also suspect:
- **A regression from Prompt 13**: the new hold styles (A2) and the hands following the look pitch (A3) moved the held item's local copy and hold point. Compare against `main` and against each commit of the branch to find out whether `main` has the bug too.
- Layers: the held copy, the networked item and the player may all be on layers that collide with each other.
- A movement rule that treats "carrying" or "pouring" (a `TwoHand` action) as a speed multiplier or an input lock, with a bug that zeroes the forward axis.
- The item colliding with the ground or the player's capsule when the pitch is clamped.

## Part 1: reproduce and find the real cause first

1. Write a PlayMode test first and watch it fail: a **real** player (do not disable `PlayerController`; the `Net*` fixtures normally disable it, so build a small dedicated fixture, host + 1 client) picks up a jerrycan through the real interaction path, then walks forward for 2 s at full input. Measure the distance travelled against the same walk without the can. Run it for: empty and full can, then each other item kind (drum, wrench, plug, extinguisher, spare belt), directions forward, backward, left, right and the four diagonals, walking and sprinting, **on the host and on the client** (movement is owner-authoritative), and while looking level, 60 degrees down and 60 degrees up.
2. Find the exact blocker. Add a dev-only line (throttled, shown in the F1 debug overlay and written to the log as `[Move] blocked by <collider path>, layer <name>, normal <v>`) that reports the collider that stopped the controller (`OnControllerColliderHit` or the collision flags / `ComputePenetration`, whichever the controller type uses). Reproduce, read the log, and name the collider and the cause.
3. Bisect: run the same test on `main` and on each commit of `feature/prompt-13-beta-02`. Report the first bad commit, or say it was already on `main`.
4. Report the cause before fixing it (in the final report).

## Part 2: fix the cause

Fix the root cause, not the symptom. Do not shrink the movement speed, do not add a speed boost while holding, do not widen tolerances.
- A held item (the holder's local copy, the hand objects, the hold point and the host's networked item for that holder) must **never block its own holder**. Preferred: put held items on a layer that does not collide with player controllers (physics layer collision matrix) or make their colliders triggers while held, and restore them on release. Keep their collisions with the world and cables only if that does not cause pushing; otherwise ignore them too while held.
- Keep every existing rule from `CLAUDE.md` unchanged: the host owns the real item and follows the hold point kinematically, the holder sees a local copy attached to the hand, the release pose rule (`NetTuning.ReleasePoseTolerance`), and the ghost copy after release. A thrown or dropped can must still collide with the world, with other players and with the cables as before. A can held by another player must not block **me** either: check this too.
- If a movement rule (speed multiplier, input lock for carrying or pouring) is involved, fix that rule and keep the slow-down only if it is a designed tuning value in `PlayerTuning`; say what it is.
- No networking changes beyond what the fix needs. Re-run the cable settle tests and the release-pose tests.

## Part 3: regression tests and checks

- Keep the Part 1 PlayMode test as a regression test: for every item kind, every direction (including diagonals), walking and sprinting, level / down / up pitch, host and client, the walked distance with the item must be at least 95 % of the distance without it (a tuned carry slow-down, if one exists, is taken into account and named in the test).
- A second test: player A holds the can, player B walks through and around A: B is not blocked by A's can, and A is not blocked by B's held item.
- A third test: after releasing, dropping or throwing, movement is normal and the item behaves as before (lands, can be picked up again).
- Pouring: walk while the pour button is held (two-handed action) and confirm nothing blocks or locks forward movement beyond the designed behaviour.
- EditMode / existing PlayMode suites stay green (`-testFilter PowerCutCrew`). The earlier failures (`ReturnToMenuCursorTests`, `NetUpgradeTests.ABiggerCableCarriesTheSameBuilding_WithoutMelting`) are Prompt 14 work: report their state, do not hide them, do not fix them here.
- Bot run, host + 3 bots, `-netsim bad`, 120 s, zero errors or exceptions.

## Honesty rule

Say "done" only for what a test or a screenshot you looked at proves. Anything you could not run, or built from reasoning alone, goes in a "not verified" list.

## Final report

The cause (collider name, layer, why it blocked forward only), the first bad commit or "already on `main`", what changed, the walked-distance numbers with and without each item, and the two lists: verified and not verified.
