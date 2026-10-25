# Prompt 09: playtest-ready build (balance truth, solo, pause/settings, clip markers)

Branch: `feature/playtest-build` from `main`. Read `CLAUDE.md`, `docs/DESIGN.md` (Roadmap, gate 1: "friends ask for another
round; 10+ funny moments captured") and `docs/NETWORKING.md` (two-PC Steam test). Follow the CLAUDE.md verification checklist.
Merge into `main` with `--no-ff` when green. Do not push. No new gameplay systems in this prompt (no fire/spills, no events).

Goal: after this prompt Mouhamad can send a build to 3-5 friends, play a real session over Steam, and learn from it. The
prototype feature set is complete (07 breakdowns, 08 upgrades); what is missing is trustworthy balance, a way to play alone,
the basic menus a stranger expects, and a cheap way to capture what happened.

## 1. Balance from real numbers, not the simulation

Prompt 08's report: bots earned 150-430 per shift, the economy simulation assumed ~570, so prices are unvalidated. About 80 %
of dark time was cable handling ("no plug taken to that building yet" 1530 s, "plug in somebody's hand on its way" 1268 s).

- Add an **income model** to the EditMode simulation with three profiles in `UpgradeTuning` or a test fixture: `BotMeasured`
  (take it from the U1 logs), `Average` (60 % uptime) and `Good` (85 %). Print shifts-to-full-tree for each.
- Decide and implement, with the numbers in the report: (a) cable start tier white vs orange, (b) price scale so the full tree
  takes about 8 shifts at `Average`. Prefer changing one number over many. Explain the choice in `docs/DESIGN.md`.
- Wallet left after the final shift is useless: the summary on the last/any shift must show the shop button with a clear
  "buy now, applies next shift" state. Check that shopping is reachable right after every summary.
- Cable handling is the biggest loss for bots. Check with humans in mind: is walking to a reel, taking a plug, and carrying it
  to a socket slower than it should be? Report reel distance, carry speed, plug range, and whether a second player can hand over.
  Propose (do not silently apply) up to three tuning changes in `CableTuning`/`PlayerTuning`, and apply only the ones that are
  pure numbers and keep all existing tests green.

## 2. Solo play

Open question "Solo mode: bots, or a scaled-down street for one player".
- Implement the cheap option first: **Play solo** on the main menu starts a local host with no Steam, plus a tuning preset
  `SoloTuning` that scales demand (fewer simultaneous requests, lower breakdown rate, longer melt time). Do not add bot
  crewmates in this prompt.
- Solo must be winnable by one person on shift 1 (verify with a scripted bot in `-solo` mode: one bot, shift 1, at least 50 %
  uptime and no Angry building at the end; report the numbers).
- All existing multiplayer behaviour is unchanged when more than one player is connected.

## 3. Pause, settings, quit

Audit what exists in `UI`. A playtester needs, English and Arabic, RTL-checked:
- Pause menu (Esc): Resume, Settings, Leave session / Quit to menu (host leaving ends the session for everyone: show a clear
  message on clients instead of a hang). The game keeps running for others while one player pauses.
- Settings: master / music / SFX volume, mouse sensitivity, invert Y, language (en/ar), fullscreen/windowed, resolution,
  vsync, push-to-talk key placeholder disabled. Persist with PlayerPrefs. Rebinding is out of scope; show the controls card.
- Disconnect handling: host quits, a client drops, a client times out. No stuck screens, no exceptions; test each in PlayMode
  or with the bot launch args.

## 4. Clip and feedback markers

The gate counts funny moments. Make them cheap to collect, zero cost, no recording code (use OBS / Xbox Game Bar):
- **F8 = "that was funny"** marker: appends a line to `Logs/moments-<session>.txt` with local time, shift time, player name,
  and the last 5 notable events (breakdown started/fixed, cable melted, building angry, spill-free list for now). A small
  localized toast confirms it. Works for every player in their own log; the host also logs it with a network event so the
  timeline can be merged.
- **Session recap** file at the end of each shift in `Logs/session-<id>.json`: per shift uptime, money, purchases, breakdowns,
  melts, Angry count, players. Plain text, no personal data beyond the player display name.
- Add `docs/PLAYTEST.md`: how to send the build, what to ask friends (5 questions: confused moments, funniest moment, most
  annoying moment, wanted-to-quit moment, would you play another round), where the logs are, how to merge them.

## 5. Two-PC Steam test and build

- Follow `docs/NETWORKING.md` "Two-PC Steam join test" and make sure the steps are still correct for 07/08 (shop, solo,
  pause). Fix the doc where it is stale. You cannot run it yourself: leave a one-page checklist for Mouhamad in `docs/PLAYTEST.md`.
- `steam_appid.txt` rule stays: development builds only. Add a `BuildTools.PlaytestWindows` method that makes a development
  build into `Builds/Windows` and zips it to `Builds/PowerCutCrew-playtest-<date>.zip` without Library/Logs, with a short
  README.txt inside (controls, how to join, how to report). Update `docs/THIRD_PARTY.md` if any dependency changes.

## Verification

1. Compile clean, no new `PowerCutCrew.*` warnings.
2. EditMode + PlayMode green (`-testFilter PowerCutCrew`). New tests: income-model simulation, solo preset, settings persistence,
   moment marker log format, session recap, host-leaves message on clients, client-drop handling.
3. Screenshots en + ar in `docs/screenshots/`: main menu with Play solo, pause, settings, toast for F8.
4. Bot runs, `bad`: P1 solo bot, shifts 1-3; P2 host + 3 bots, 600 s, `-shifts 2`, with one bot disconnecting mid-shift and the
   run continuing cleanly; P3 host quits while 2 clients are connected: clients return to the menu with the message.
   Zero errors and exceptions. Report host upload avg/peak against the 08 U1 numbers (119.6 / 323.1 kbps; allowed +10 %).
5. Update `docs/DESIGN.md` (build log row, solo decision, final prices and start tier, open questions), the UI / Shift / Economy
   READMEs and `CLAUDE.md` launch args (`-solo`, any new ones).
