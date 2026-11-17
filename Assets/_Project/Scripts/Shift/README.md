# PowerCutCrew.Shift

Shift timer and score, the shift screen and the help.

- `ShiftModel` (Lobby, Countdown, Running, Summary; plain C#), `ShiftNet` (host-owned money, state, "Another shift"), `ShiftHud` (strip, countdown, summary), `ShiftBot`, `ShiftVerify`, `ShiftShots` (doc screenshots, `-shot shift`), `BreakdownShots` (`-shot breakdowns`).
- **Help (Prompt 06), local to each machine.** `HelpHud`: the marker legend in Lobby and Countdown, the controls card (action `Help`, H / gamepad Select, bindings read from the Input System, a button hides the
  corner hint, which is remembered in PlayerPrefs), the small "H: controls" hint during a shift, and the tips. `TipLogic` (plain C#, unit tested) decides which tip shows: plug, unpowered, fuel, overheat, each once per session
  (a new session = a new HUD; "Another shift" keeps it), one at a time. Numbers in `HelpTuning`.
- Arabic mirrors the card, the legend and the hint (rows, icons and the corner swap sides). RTLTMPro only shapes a string whose first letter is Arabic, so Arabic strings with a key name start with the Arabic words ("إغلاق: {0}").
- **Breakdowns (Prompt 07).** `BreakdownMarkers`: the generator's three screen-space markers (wrench, belt, breaker lever), drawn by the same overlay as the buildings'. `ShiftNet` starts and ends the breakdowns with the shift, makes a neighbour shout one of its two lines 1 s after a breakdown starts, and puts `BreakdownsFixed` and `AvgFixSeconds` in the summary (shown on the summary screen and compared by `-verify`). `TipLogic` has one tip per breakdown kind.
- **Arabic numbers.** Every number goes through `ArabicNumbers.ForRtl` (Localization): RTLTMPro flips a decimal, a clock time and a percentage between Arabic-range digits, so the logical string is written the way its fixer reverses it and the screen shows "١٩٫٨٪".
- **Wallet and shop (Prompt 08).** The money is the session wallet (`UpgradeNet.Wallet`); `ShiftNet` pays into it and mirrors it as `Money`; "Another shift" keeps it. The summary has three host buttons (Upgrade shop, Another shift, Back to menu); `ShopPanel` and eight `ShopCard`s are the shop page (everybody sees it, only the host presses). `CableHeatMarkers` puts a heat icon on the marker system for a cable past 70. `ShiftBot` shops between shifts with `BotShopPolicy`. `UpgradeShots` (`-shot upgrades`) and `NewSessionProbe` (`-newsession`) are development tools.

## Prompt 09: moments and recap

- `MomentRecorder` (created at startup, every machine): every machine watches the same networked state (breakdowns, melted cables, angry buildings) and keeps the last 5 notable events (`NotableRing`). F8 (`Keyboard.f8Key`, or `-f8at <s>` for bots) appends a line made by `MomentLog.Line` to `Logs/moments-<session>.txt`, shows the toast (`Resources/MomentToast`) and, on a client, sends `ShiftNet.MomentRpc` so the host's file has the marker too. The host writes `SessionRecap` (`Logs/session-<id>.json`: one `ShiftRecap` per shift plus the shop purchases after it) at the end of every shift and after each purchase.
- `PlaytestShots` (`-shot playtest`): pause, settings and the toast in English and Arabic.

## Prompt 10: the run and shift events (Proposed)

- `RunModel` (plain C#): a run is `ShiftTuning.RunShifts` (5) shifts. Shift n draws `1 + 0.08 (n - 1)` times the amps and lets `(n - 1) / 2` more buildings ask at once (`BuildingDirector(seed, extraRequesting)`). It adds up money, uptime, fixes, melts and fires; after the last shift `ShiftNet` publishes `RunSummaryData` and the host gets a "Run results" button (`HostShowRun`). "Play again" (`HostAnotherShift` after the last shift) starts a new run; the wallet and the upgrades stay for the session.
- `ShiftEventDirector` (plain C#, seeded): none on the first shift of a run, then one of Heatwave / Football / Sabotage per shift, never twice in a row; it starts between 20 % and 50 % of the shift and always fits. Heatwave scales demand and cooling, Football makes every building ask (`BuildingModel.ForceRequest`) and lose patience faster and pays a bonus at 90 % uptime, Sabotage shows a neighbor's warning bubble (`BubbleTrigger.Sabotage`) and then cuts a plugged cable (`CableNet.HostCut`) or trips the breaker. `-event heatwave|football|sabotage` forces one (also on shift 1), `-eventat <s>` times it.
- Replicated: `EventKind` / `EventActive` (`ShiftNet.EventChanged` on every machine: banner, stinger, chip), `BonusPaid`, `RunShift` / `RunLength` ("Shift n/5" in the HUD), `RunOver` / `RunScreen` / `Run`. The shift summary gained `FiresPutOut`, `Event` and `Bonus`.
- `BetaShots` (`-shot street`, with one bot client for the crew shots): the dressed street lit / dark / powered / flickering, the event banner, the fire warning, a crewmate from behind, the hands holding a can, the shift summary and the end-of-run screen.

## Prompt 11: Beta 0.1 bug fixes

- The shop: a click on a card used to do nothing (`UpgradeNet.RequestBuy` wrapped the purchase in `Refused?.Invoke(HostTryBuy(id))`, which skips the call when nobody listens). Clicks now log `[UI] shop opened` / `[UI] buy clicked <id>`; a card that cannot be bought says why (`ShopCard.ButtonText`: only the host, shop closed, need N more, locked: buy outlet N first, maxed); the summary's Shop button is first, lit when something is affordable, and has the keyboard / gamepad focus. Guarded by `Tests/PlayMode/ShopClickTests` (real raycast and click on Street_01).
- `FixShots` (`-shot fixes -shotdir <dir>`, a host with graphics, two bot clients started about a minute later): the Prompt 11 pictures in `docs/screenshots/fixes`.
