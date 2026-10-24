# Prompt 08: upgrades between shifts + per-cable ratings and melting

Branch: `feature/upgrades` from `main` (after 07 is merged). Read `CLAUDE.md` and `docs/DESIGN.md` first (Locked decisions:
"Overloaded cable", "Upgrade buyer", "Upgrade persistence"). Follow the CLAUDE.md verification checklist. Merge into `main`
with `--no-ff` when everything is green. Do not push.

Goal: money from a shift buys upgrades that change how the next shift plays, and every cable has its own amp rating, so
"which building gets the thick cable" is a real choice. An overloaded cable heats, glows, smokes and melts: funny, never
a refusal to plug in. This is the "one more round" pull. Design rules apply: failure is funny, not frustrating; clip-worthy;
readable in 3 seconds.

## 0. Carry-over from Prompt 07

- Generator panel hidden behind marker / prompt UI in some 07 screenshots: find the cause (marker anchor, prompt position or
  render order) and fix it so the panel is readable while a breakdown marker is active. Retake the affected shots.
- B1 never produced a breaker breakdown. Run one forced soak: `-breakdown breaker -breakdownat 30`, 600 s, host + 3 bots, `bad`.
  Report trips, resets, re-trips under overload, average fix time, zero errors.
- Bot uptime was 42.7 %. Find out in the bot logs whether the loss is breakdowns, cable handling (plug / pop-out / respawn)
  or fuel runs, and report it in three lines. Do not tune anything for it in this prompt.

## 1. Session wallet and the shop phase

- Money is a session wallet, host-owned (`ShiftNet` already owns money). Check what "Another shift" does to it today. It must
  now carry over between shifts and reset only when a new session starts. Money never goes negative.
- Flow: Summary -> **Upgrade shop** (same screen or a second page; your call, keep it readable) -> "Another shift" (host only).
  Clients see the shop read-only (owned levels, prices, "Host is shopping") and update live as the host buys.
- Upgrades last for the session only. No save system.
- Plain C# in `PowerCutCrew.Economy` (`UpgradeCatalog`/`UpgradeModel`/`Wallet`): purchase rules, levels, prices, prerequisites.
  `UpgradeNet` thin. All numbers in a new `UpgradeTuning` asset in `Config/Resources/`.
  `Economy` may reference `Core`; `Shift` and `UI` reference `Economy`; the systems that consume levels (Generator, Cables,
  Fuel) read them through a small interface in `Core` (e.g. `IUpgradeLevels`) so they do not reference `Economy`.

## 2. Upgrades (defaults, tune in `UpgradeTuning`)

| Upgrade | Levels | Effect | Price |
|---|---|---|---|
| Outlets | 2 -> 3 -> 4 | More cables can be plugged into the generator at once. Breaker breakdown picks among the existing outlets | 250, 500 |
| Rating | 10 -> 15 -> 25 A | `RatedAmps` | 300, 700 |
| Fuel tank | 100 -> 150 -> 220 | `Capacity` | 120, 250 |
| Cooling fan | 0 -> 1 -> 2 | `CoolPerSecond` +25 % per level while running | 200, 400 |
| Cable (each cable separately) | white 5 A -> orange 10 A -> black 20 A | That cable's rating, thickness and colour | 150 (to orange), 400 (to black) |

- Outlets limits how many cables can be plugged in at once (check how the generator side works today; if there are fixed
  outlets in the prefab, add the extra ones as visible, initially covered sockets that open on purchase).
- Cables start at **white 5 A** (`StartTier` in `UpgradeTuning`). The three 5 A buildings run fine on white; the 10 A building
  needs orange, so there is an obvious first purchase. If this makes shift 1 feel punishing in the bot runs, say so in the report
  and propose a number instead of silently changing it.
- Identify "each cable" by its reel / cable slot, whatever the code already uses. Upgrading is per slot, not per building.
- Prices, `RatedAmps` and the shift income must be balanced by an EditMode simulation: with the average bot income per shift
  (~540-600 at the moment), a player should be able to afford 1-2 upgrades after shift 1 and the full tree in about 6-8 shifts.
  Print the table (shift -> money -> purchases) in the report and in `docs/DESIGN.md`.

## 3. Cable ratings, heat and melting

Rules in plain C# (`CableModel` or a new `CableHeatModel`, unit-tested), numbers in `CableTuning`:

- Each cable carries the amps of the subscription it feeds (use the same load the generator already sums per socket).
- Load above rating: heat rises by `(load / rating - 1) * HeatPerOverloadRatio` per second. Load at or below rating: heat falls
  at `CoolPerSecond`. At `MeltHeat` (100) the cable **melts**: the existing snap path runs with reason `Melt`, sparks and a
  loud pop, the plug stays in the socket and the generator end drops, then the usual respawn timers apply. The building goes
  unpowered, never refuses a new cable.
- Defaults to tune: a cable at 1.5x its rating melts in about 20 s, at 2x in about 10 s, at 1.1x in about 60 s.
  Print a time-to-melt table from the unit test.
- Warning stages (cosmetic, driven from the synced heat): 40 warm (tube tints orange), 70 glowing red with a creaking sound hook,
  90 smoke and sparks. Use the existing spline renderer's colour/width inputs. Tier look: white thin, orange medium, black thick.
- Heat on a cable that is unplugged or unpowered cools normally.
- Summary: add `Cables melted` (localized, in `-verify`).

## 4. Networking

- Host owns levels, wallet and heat. Purchases are requests: only the host can buy (a client request is refused with a reason,
  covered by a test). Host validates price, prerequisites and max level.
- Levels live in NetworkVariables on `UpgradeNet` (small bytes). Late joiners get them; `-verify` compares levels and each
  cable's tier and heat (heat with the existing rate-aware tolerance).
- Cable heat travels with data the cable already sends (one byte per cable in the existing snapshot or state) rather than a
  new per-frame RPC. Report the host upload avg/peak against the Prompt 07 B1 control (154.6 / 303.8 kbps); allowed growth 10 %.

## 5. Readability and localization (English + Arabic, MSA; dialect in neighbour lines)

- Rating is visible on the cable: a small tag on the plug or reel (`5A`, `10A`, `20A`) plus the colour. Generator panel shows
  rating and outlet count.
- A heating cable shows a heat icon on the Prompt 06 marker system when it passes 70 (off-screen arrow included).
- Shop: card per upgrade with icon, level pips, price, "Can't afford" state, MSA strings, RTL checked, numbers via
  `ArabicNumbers.ForRtl`. Keyboard / gamepad navigable.
- Add the new icon to the legend and controls card. One first-shift tip for melting, and one for the shop. Two neighbour lines
  for a melted cable, e.g. "My AC just died, Abu Ali's wire is a toaster!" / «سلك أبو علي صار سخّانة!».
- Optional sounds: hooks only, no new packages.

## 6. Bots and launch args

- Bots shop between shifts with a simple policy (`-botbuy` default on): cheapest upgrade that fixes the most-melted or
  most-overloaded socket first, otherwise rating, then tank. Bots must replug after a melt.
- `-upgrades off` disables the shop; `-money <n>` sets starting wallet (tests, screenshots); `-upgradelevels outlets=3,rating=2,...`
  presets levels; `-shot upgrades` takes the doc screenshots. Add all to CLAUDE.md launch args.

## Verification

1. Compile clean, no new `PowerCutCrew.*` warnings.
2. EditMode + PlayMode green (`-testFilter PowerCutCrew`). New EditMode tests: wallet, purchase rules (price, max level,
   prerequisites, not enough money), tuning application to generator / fuel / cable, cable heat and melt (time-to-melt table),
   outlet limit, economy simulation, Arabic shop numbers. New PlayMode net test (host + 2 clients): host buys each kind and
   clients see it; a client buy request is refused; a cable melts and respawns; a late joiner sees levels and a hot cable.
3. Screenshots en + ar in `docs/screenshots/`: shop (affordable and not), cable tiers side by side, warm / glowing / melting
   cable, melt moment, generator panel with new rating, legend. Check the panel is not occluded.
4. Bot runs, `bad`, 600 s shifts, `-autostart`:
   - U1: host + 3 bots, `-shifts 3`, bots shopping. Zero errors. Report per shift: money, purchases, melts, breakdowns, uptime,
     host upload avg/peak.
   - U2: host + 2 bots + late joiner at 300 s of shift 2 with `-verify`: zero mismatches, at least 5 comparisons, levels and
     cable tiers included.
   - U3: `-shifts 2` with `-upgradelevels` maxed: second shift starts clean, levels persist, wallet carried over.
   - U4: new session after quitting to menu: levels and wallet back to zero.
5. Update `docs/DESIGN.md` (upgrades section with final numbers, economy table, open question "Upgrade prices vs. shift income"),
   the Economy / Cables / Generator / Shift READMEs and `docs/NETWORKING.md` (new NetworkVariables, heat byte, bandwidth).
