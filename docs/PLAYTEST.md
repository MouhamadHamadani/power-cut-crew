# Playtest guide

How to send a build to 3-5 friends, what to ask, where the logs are, and how to merge them. Gate 1 of the roadmap: friends ask for another round and 10+ funny moments are captured.

**Beta 0.2:** the full test matrix, the bug report template, the severity guide and the one-page "first 10 minutes" script for testers are in
[`docs/BETA_TEST_PLAN.md`](BETA_TEST_PLAN.md). Give testers section 0 of it with the zip; use the rest yourself. The version on the main menu must read "Version Beta 0.2" on every PC.

**Hand tests (no test or bot covers them):** every row marked **Needs a human** in `BETA_TEST_PLAN.md` section 21 (the five-shift run with friends, gamepad on How to Play, Replay tutorial, carrying each outlet's plug to the far sockets by hand), How to Play and the tutorial read in Arabic by a native reader, solo winnability on shift 1, and whether a carried cable catching on a held one is funny or frustrating (`DESIGN.md` open questions).

## 1. Make and send the build

```powershell
$u = 'C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe'; $p = 'C:\Dev\power-cut-crew'
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-quit','-projectPath',$p,'-executeMethod','PowerCutCrew.Editor.BuildTools.PlaytestWindows','-logFile',"$p\Logs\playtest-build.log"
```

(The Editor must be closed.) Result: `Builds/PowerCutCrew-playtest-<date>.zip`. It is a **development build** (the folder in `Builds/Windows` has `steam_appid.txt`, but the zip never does: the README tells testers to create it with `480` for Steam play), zipped without `Logs` and without the Burst debug folder, with a `README.txt` inside (controls, how to join, how to report).
Send the zip with any file share (Google Drive, Discord up to its limit, a private link). Friends unzip it completely, make sure Steam is running, and run `PowerCutCrew.exe`.
A release build must never ship `steam_appid.txt`.

## 2. What to tell them

- Steam must be running. Steam may show "Spacewar": that is the test App ID.
- Alone: **Play solo**. With friends: one person **Play > Host (Steam)**, the others join from the Steam friends list (right-click the host, **Join Game**) or accept an invite.
- Press **F8** whenever something funny happens (it only saves a note).
- When you are done, send me the `Logs` folder next to the exe and your answers to the five questions.

## 3. The five questions

1. Where were you **confused**? (What did you not know what to do, and for how long?)
2. What was the **funniest** moment?
3. What was the most **annoying** moment?
4. Was there a moment you **wanted to quit**? What was happening?
5. Would you **play another round**? (Tonight? Tomorrow? Never?)

Watch for (do not ask): who explains the game to whom, how long until the first cable is plugged in, how many times someone says "wait, what do I do".

## 4. Where the logs are

All files are next to the exe, in `Logs/` (dev build: `Logs/Player.log` is Unity's own).

| File | Written by | Content |
|---|---|---|
| `moments-<session>.txt` | every player, on F8 | one line per press: `2026-10-25 21:14:03 \| shift 2 03:12 \| Name \| last 5: breakdown started: belt; cable melted: outlet 1`. The host's file also gets a line for every marker a client pressed (`Name (sent to host)`), so the host's file is the whole timeline |
| `session-<id>.json` | the host, at the end of every shift and after every purchase | per shift: uptime, money, Angry buildings, breakdowns started and fixed, cables melted, overheats, the players, and what was bought in the shop afterwards |
| `net-metrics-*.json` | every player, on quit | bandwidth, RTT, error counts |
| `Player.log` | Unity | everything the game printed (the first line names the version); search for `[Moment]`, `[Shift]`, `[Run]`, `[Event]`, `[Hazard]`, `[Net]` |
| `perf-<role>-<time>.txt` | every player started with `-perflog` | average fps, 1 % low and the worst frame every 10 s, and a total for the time in the street. Add `-uncap` to measure without the 60 fps cap |

No personal data is written beyond the Steam display name the player already has. Nothing is uploaded: friends send the folder by hand.

## 5. Merge the logs

1. Put each friend's `Logs` folder in its own folder: `Playtest-<date>/<name>/Logs`.
2. The **host's** `moments-*.txt` already has every marker (their own and the clients', tagged `(sent to host)`). Use the clients' files for the clock they saw.
3. Sort all lines of all `moments-*.txt` files by the first column (local time; PC clocks can differ by a few seconds, the shift clock in the second column is the same for everybody):
   `Get-Content */Logs/moments-*.txt | Sort-Object | Out-File merged-moments.txt`
4. For each marker, open the recording (OBS / Xbox Game Bar, `Win+Alt+R`) at that time. The "last 5" column says what the game thinks just happened.
5. `session-<id>.json` of the host gives the numbers per shift (with the version): use them for the balance table in `docs/DESIGN.md`.
6. Performance: put the `perf-*.txt` lines of each PC side by side by their time column; the test plan (section 16) wants the start, the middle and the end of a shift.

Recording: use OBS or Windows Game Bar. The game has no recording code.

## 6. Two-PC Steam test: one-page checklist

Needs two PCs with **two different Steam accounts** (the same account cannot run App 480 twice), both with Steam running and logged in. Build with `PlaytestWindows` (or `WindowsDevelopment`) and copy the unzipped folder to PC B. A firewall prompt may appear on first launch: allow it.

Host (PC A):
- [ ] Run `PowerCutCrew.exe`. Main menu shows **Play solo**, **Play**, **Settings**, **Quit**; the language button flips English/Arabic (check Arabic once).
- [ ] **Play > Host (Steam)**. You load into the street. The lobby id is in `Logs\steam-lobby.txt` (or press F1).
- [ ] Walk to the clipboard, start a shift only after PC B has joined.

Client (PC B), pick one:
- [ ] by id: `PowerCutCrew.exe -steamclient <lobbyId>`
- [ ] by invite: on PC A in Steam, Friends > right-click > **Invite to Game**; accept on PC B.

Checks, in order:
- [ ] PC B loads into the street and sees PC A (capsule, Steam name).
- [ ] A held jerrycan stays glued to the hand on the holder's screen.
- [ ] Start the shift (host): both see the countdown, the clock, money, the same buildings asking for power.
- [ ] Fuel the generator, pull the cord, plug a cable into a building (either player).
- [ ] A breakdown appears (sputter, belt, breaker): both see the marker; the fix works for either player.
- [ ] Press **F8** on PC B: toast shows; `Logs\moments-*.txt` has a line on B **and** a line `(sent to host)` on A.
- [ ] Press **Esc** on PC B: pause menu, game keeps running for A. Open **Settings**, change something, close. **Resume**.
- [ ] End of shift: both see the summary; the host sees **Upgrade shop** ("buy now, applies next shift"); a buy on the host shows on PC B. `Logs\session-*.json` exists on A.
- [ ] **Another shift**: the wallet and levels stay, the street resets.
- [ ] PC B: Esc, **Leave session**. A keeps playing. B rejoins.
- [ ] PC A: Esc, **Leave session** (the pause menu warns that this ends the session). PC B returns to the main menu with "The host left the game."
- [ ] Kill PC B's game with Task Manager while it holds a can: A sees the can dropped in place after about 5 s.
- [ ] F1 shows RTT and kbps; send back both `Logs` folders.

## 7. After the session

Fill the build-log row and the open questions in `docs/DESIGN.md` with what you learned, and put the five answers of every friend in one list. The first things to read: the "wanted to quit" moments and whether anybody said "one more round".
