# Power Cut Crew — Project Knowledge Base

Updated Nov 17, 2026 · @Mouhamad
(Formerly working title "Generator Guys".)

## Overview

**Power Cut Crew** (Arabic: **شباب الموتور**, "Shabab el-Motor") is a 1–4 player online co-op physics game where friends run a neighborhood electricity generator and try to keep the lights on as blackouts get worse. Everything physical goes wrong: cables tangle, diesel spills, neighbors yell and stop paying.

| Item | Value |
|---|---|
| Title | Power Cut Crew (EN) / شباب الموتور (AR) |
| Genre | Co-op physics job-sim ("friendslop" style) |
| Players | 1–4, online, friends via Steam lobbies |
| View / art | First-person, stylized low-poly 3D |
| Platform | Steam (PC) first; console only after a hit |
| Price | $5.99–7.99 |
| Languages | English + Arabic from day one |
| Session | One shift = 10–15 minutes |
| Setting | A Lebanese/Arab neighborhood street during power cuts |

Why it exists: in Lebanon almost every home depends on the neighborhood generator ("motor"), so the theme is real and fresh, while "keep the lights on" is understood everywhere. The tone is playful chaos, never a complaint about the crisis.

## Locked decisions

These are settled; reopen only with a clear reason.

| Decision | Choice | Why |
|---|---|---|
| Concept | Generator Guys concept over the other shortlisted ideas | Highest score (22/25): fresh, clip-friendly, fits the co-op trend |
| Name | **Power Cut Crew** / **شباب الموتور** (decided Oct 11, 2026) | Clear to anyone in 3 seconds; the Arabic title is an instant in-joke for Lebanese players. Pending trademark check (see Open questions) |
| Dimension | 3D low-poly | Every 2025–26 co-op hit is simple 3D; 2D platform/arcade sells poorly on Steam |
| Platform | Steam PC | Premium games are ~78% of Steam revenue; mobile needs UA budget |
| Engine | Unity 6.3 LTS (6000.3.26f1), URP 3D | Existing skills and the Claude Code + Unity CLI pipeline |
| Multiplayer | Host-authoritative P2P via Steam lobbies, Netcode for GameObjects 2.13 + Steamworks.NET | No server costs; standard for friends co-op |
| Price band | $5.99–7.99 | Impulse price that pulls friends in (Meccha Chameleon $5.99, How to Fish $7.99) |
| Localization | English + Arabic at launch | Only ~3.5% of Steam games have Arabic; regional edge |
| Process | Prototype first, then validate with clips and wishlists before full production | Median Steam game earns ~$249; data decides, not hope |
| Overloaded cable (Oct 17) | A cable carrying more amps than its rating heats up, glows, smokes, then melts and snaps. It never refuses to plug in | Failure is funny, not frustrating; clip-worthy; every Lebanese player has seen a thin wire melt |
| Upgrade buyer (Oct 17) | The host buys upgrades | Simple authority; matches host-owned money |
| Upgrade persistence (Oct 17) | Upgrades last for one game session only; a new session starts from zero. A host "Save game" button may come later | Keeps sessions fresh; no save system needed for the prototype |
| Build order (Oct 17) | Prompt 06 readability fix → Prompt 07 breakdowns → Prompt 08 upgrades + cable ratings | Readability blocks playtests; breakdowns are MVP and the best clip source; upgrades give the "one more round" pull |

Published history for context: The Listener, Full Contact (fighting game) and Breakout are on itch.io with modest numbers; this is the first game built to a market-tested formula.

## Name and brand

**Chosen:** Power Cut Crew (English), شباب الموتور / Shabab el-Motor (Arabic). The English name is readable worldwide; the Arabic name uses the Lebanese word for the neighborhood generator, so local players get the joke instantly.

**Why the working title was dropped:** "Generator Guys" reads like a knockoff of Fall Guys / Stumble Guys, and web searches for it are flooded with "Stumble Guys generator" free-gems scam spam, which would bury the game.

**Names considered and rejected:**

| Name | Why not |
|---|---|
| Generator Guys | Knockoff feel; search results polluted by scam spam |
| Blackout Crew | Taken: Drifters: Blackout Crew (4-player VR co-op) |
| Keep the Lights On | Already used as the Steam tagline of another upcoming co-op game, Patch and Pray |
| Wired Up! | Good runner-up; more generic |
| Keep It Running | Clear but generic |
| 5 Amps | Great Lebanese joke (subscriptions are sold by the amp) but fails the "readable in 3 seconds" rule abroad |

Note: these were quick web searches, not a trademark clearance.

### Logo (v1, Oct 11, 2026)

Design canvas: https://claude.ai/artifact/C372YPLJt6DWDiJLyvzwTN (private until shared)

- **Main lockup (1200×675):** "POWER CUT" in chunky, slightly wobbly lamp-yellow letters with a warm glow, under a sagging street cable with a hanging glowing bulb. "CREW" in cream white sits between a cable ending in a plug (left) and a snapped, sparking cable end (right). شباب الموتور underneath in matching chunky Arabic lettering.
- **Icon (512×512):** the knotted cable holding a glowing bulb, with a red spark at the snapped end. For Steam's small capsule sizes and the app icon.
- **Colors:** night blue background #0F1630, lamp yellow #FFC93C (alternates #FFB020, #F5E663), extrude/orange #C2661A, cream #FFF4DC, cable black #05070F, spark red #FF4D3D.
- **Fonts:** Bowlby One (English), Lalezar (Arabic), both free on Google Fonts.
- **Rules:** the tangled cable is the signature motif; the cable knot alone must read at the smallest Steam capsule size; Arabic lockup is drawn to match, not a plain font swap.

## Game design

One shift: a power cut hits, buildings call for power, and the crew races to wire, fuel and fix before the street goes dark.

Core loop (one shift):
1. Power cut starts; buildings light up on the map with requests (how many amps, how urgent).
2. Run cables from the generator to rooftops and balconies; cables are physics ropes that tangle, snap and trip players.
3. Refuel with diesel jerrycans; spills can catch fire.
4. Handle breakdowns before overload: smack the right spot, swap a part, reset the breaker.
5. Neighbors call, complain, haggle and sometimes refuse to pay.
6. Shift ends; collect money; buy upgrades; take on more streets.

Systems:

| System | What it does | Status |
|---|---|---|
| Generator | Pull cord, fuel, load (amps), heat, overheat | Built (Prompts 01–04). Rated 10 A, 2 outlets |
| Cables | Physics rope generator → building socket, plug / pop-out / snap | Built (Prompt 04) |
| Buildings / subscribers | Demand windows, subscription amps, spikes, happiness, Angry, payment | Built (Prompt 05). 4 buildings: 5 + 5 + 5 + 10 A |
| Fuel | Jerrycans, fuel drum; spills and fire | Built; spills, fire and the extinguisher built in Prompt 10 (on by default, to confirm in playtests) |
| Shift timer + score | Lobby → Countdown → Running → Summary, uptime, money, Angry count | Built (Prompt 05) |
| Readability | Screen-space building markers, status icons, legend, controls card, first-shift tips | Built (Prompt 06) |
| Breakdowns | Typed failures with a physical fix (3 types) | Built (Prompt 07): sputtering engine, broken fan belt, tripped breaker |
| Economy / upgrades | Session wallet, upgrade shop between shifts, per-cable ratings, cable heat and melting | Built (Prompt 08) |
| Events | Football final, wedding, heatwave, hospital, rival crew sabotage | Heatwave, football final, rival crew built (Prompt 10, to confirm in playtests); wedding and hospital later |
| Run | Five shifts that get harder, then an end screen | Built (Prompt 10, to confirm in playtests) |
| Voice | Proximity voice chat | Later, optional |

### UI and readability (Prompt 06)

- **Building markers** are screen-space, not world-space: one overlay canvas, one marker per building that follows a world anchor (1.2 m above the roof, at its front edge). Nothing covers them and the size barely changes with distance (full size within 14 m, 85 % at 55 m).
  Each marker shows a status icon, the amps wanted (and the spike badge) and the building name; the speech bubble stacks directly above its marker; when two markers overlap the farther one is pushed up. Quiet buildings are faded so the eye goes to the ones that need power.
- **Off screen:** a building that needs power (Unpowered) or is Angry sticks to the screen edge as a compact icon with an arrow towards it; Quiet and Powered buildings hide. A building behind you lands on the bottom edge (or the nearer side) pointing that way, never at the top;
  the icons and their arrows stay out of the HUD strip, the tip panel and the interaction prompt.
- **Far away:** beyond 40 m a marker is compact (icon and amps, half the width) and a Quiet building is only a small dot. Overlapping markers are pushed up (never below their building) and a marker that was nudged far gets a thin leader line to its building.
- **Icons instead of glyphs:** a moon (Quiet, grey), a lit bulb (Powered, lamp yellow), a flashing lightning bolt (Unpowered, spark red), an angry face (Angry, purple). Drawn by an editor script, no external assets.
- **Help:** a legend of the four icons in the lobby and countdown; a controls card on `H` (gamepad Select) that lists the actions with their current bindings (read from the Input System) and the legend, with a button to hide the corner hint "H: controls";
  first-shift tips, local to each player and each shown once per session: grab a free plug, a building in the dark, low fuel, a hot generator, and one per kind of breakdown. The legend and the card list eight icons: the four moods, the three breakdowns and the hot cable. Two more tips (a cable melts, the shop).
- **Arabic:** the UI is MSA (neighbor lines and building names stay in dialect). Numbers use Arabic-Indic digits everywhere. `RtlBinding.Compose` puts a key name next to a text so the Arabic text comes first (the key ends up on the left end of the line); the card, the legend and the corner hint mirror (rows and icons on the right, hint in the bottom right). Key names (E, Space, LMB) come from Unity's Input System and are not translated. RTLTMPro only shapes a string whose first letter is Arabic, so Arabic strings that carry a key name start with the Arabic words.

### Breakdowns (Prompt 07, MVP: 3 types)

Typed failures that hit the generator during a shift. Each has a visible, funny symptom and a physical fix someone has to walk over and do. Nothing here ever ends the shift on its own, and nothing gets worse in a way that cannot be recovered (an unfixed belt overheats the generator, which is a lockout the crew already knows, not a new one).

| Breakdown | What everybody sees | Effect on the game | Fix |
|---|---|---|---|
| **Sputtering engine** (`sputter`) | the generator coughs black smoke and shakes in puffs; every building's lights flicker; a glowing spot on the housing | output is dead for 0.6 s every 2.5 s (the first cough 1.9 s after it starts); every building counts as unpowered during a dip | hit the glowing **sweet spot** with the **wrench** 3 times. The spot is 1 of 4 points on the housing, picked at random per breakdown. A hit elsewhere: loud clang, the wrench bounces in the hand, no progress |
| **Broken fan belt** (`belt`) | squeal, grey smoke from the side, the heat bar pulses red; the belt slot pulses | no cooling while running, and +3 heat per second on top (an idle generator is overheated in about 33 s) | take a **spare belt** from the spare-parts crate (Interact, hands must be empty), carry it to the belt slot and hold Interact for 2 s. The old belt flies out of the slot and is gone after 20 s |
| **Tripped breaker** (`breaker`) | spark and a bang, the lever flops over, one outlet's lamp goes red; the lever pulses | one outlet (one with a cable plugged in, if any) delivers no power, so its building drops | hold Interact on the **lever** for 1.5 s. If the load that would come back is above the rated amps the lever stays up for 1 s and falls back (funny, and it teaches overload): unplug something first |

**When.** `BreakdownDirector` (host only, deterministic with `-seed`): only while the shift runs and the generator runs; none in the first 60 s; at least 40 s between two new ones; at most 2 active, never two of a kind. Every second each type rolls: sputter 0.004 (x3 below 25 % fuel), belt 0.003 (x3 above heat 70), breaker 0.002 (x6 while the load is above the rated amps). With average play a 10-minute shift sees about 3 to 5 (the unit test simulates 300 shifts with a low tank, a hot generator and an overload now and then, every breakdown fixed within 20 to 30 s: 4.9 per shift, 2.0 sputter, 1.4 belt, 1.5 breaker).

**Items.** The **wrench** hangs on a shelf by the generator (it goes back after 30 s when it is lost: below the floor or 20 m from its hook). It is a grabbable item that is *used* instead of thrown: RMB / LT (the use button) swings it; Q (drop) *tosses* it forward at 5 m/s instead of letting it fall, so throwing it is still possible (decision: Q with velocity, not a long press, because the throw button is the swing). The **spare belt** comes out of the crate into your hands (at most 2 belts lie around; the crate is empty-handed only). The **belt slot** and the **breaker lever** are hold interactions with one player at a time (`InteractionArbiter`).

**Readability.** The generator gets a flashing screen-space marker per active breakdown (wrench, snapped belt, breaker; off-screen arrow included), the same overlay as the buildings. The sweet spot glows lamp yellow; the belt slot and the lever pulse while they are what needs doing; a thin bar fills while somebody holds a fix. Legend, controls card, one first-shift tip per kind and two neighbour lines per kind (dialect in Arabic). Sounds are not in the project yet: `BreakdownNet.Sound` is the hook.

**Summary.** `Breakdowns fixed` and `Average fix time` are on the summary screen and in `-verify`.

### Upgrades and cable ratings (Prompt 08)

The host buys upgrades between shifts with the **session wallet**; they last for the game session only (a new session starts from zero money and zero levels; `-money` / `-upgradelevels` only start the first session of a process).
Money is one wallet owned by the host: what the buildings pay goes in, purchases come out, it never goes negative and it carries over from shift to shift ("Another shift" no longer empties it). The summary still shows what the shift earned.

| Upgrade | Levels | Effect | Price |
|---|---|---|---|
| Outlets | 2, 3, 4 | more cables can be plugged in at once: covered outlets open, a fresh cable goes on the reel (the breaker picks among the open outlets) | 250, 500 |
| Rating | 10, 15, 25 A | the generator's rated amps | 300, 700 |
| Fuel tank | 100, 150, 220 | tank capacity | 120, 250 |
| Cooling fan | +0, +25 %, +50 % | cooling of a running generator | 200, 400 |
| Cable (each cable on its own) | white 5 A, orange 10 A, black 20 A | that cable's rating, thickness and colour | 150, 400 |

**Prompt 09 final numbers (supersede the prices in the table above).** Every price is multiplied by `PriceScale` 1.2 (rounded to 5) and cables **start orange 10 A** (`StartTier` 1), so each cable has one step left, to black. Prices: outlets 300 / 600, rating 360 / 840, tank 145 / 300, fan 240 / 480, each cable to black 480; whole tree 5185.
Why orange: the 08 bot logs say about 80 % of dark time is cable handling, and a white 5 A cable was the first thing to melt for people who are still learning the plugs; the 10 A building now runs from the first shift and the melt is something you meet when you push a spike, not at once. Why 1.2: the income-profile simulation (`EconomySimulationTests`, income per shift x (1 + 6 % per upgrade), cheapest-first buyer) gives the whole tree in **16 shifts at BotMeasured (247 per shift, the mean of the 08 U1 shifts), 8 at Average (60 % uptime, 540) and 6 at Good (85 %, 765)**; one number (`PriceScale`) sets it. The bots are far below a person, so 8 at Average is the target; re-check with the first real session logs (`session-*.json`).
The summary on every shift has the shop button (host) and the shop page says "buy now, applies next shift"; there is no dead wallet after the last shift only if the host shops before leaving.

Original (Prompt 08) text: whole tree 4920. A cable needs its outlet open first. Cables started **white 5 A**: the three 5 A buildings run on white, the 10 A building needs orange. A 1.5x demand spike on a white cable needs about 22 s to melt it, a spike lasts 20 s: it ends in a scare, not a melt.
The shop is the page after the summary (host: "Upgrade shop" button; everybody sees it live, only the host's buttons work); keyboard and gamepad move between the cards.

**Cables heat and melt.** Each cable carries the amps of the building it feeds. Above its rating it heats by `0.6 + (load / rating - 1) x 7.8` per second, at or below it cools by 4 (also while unplugged or unpowered). At 100 it **melts**: a pop and sparks, the rope drops from the generator, the plug stays in the socket (dead, out of the way), the building goes dark and the usual timers bring a fresh cable (3 s). It never refuses a new cable.

| Load / rating | 1.05x | 1.1x | 1.25x | 1.5x | 2x | 3x |
|---|---|---|---|---|---|---|
| Seconds to melt | 101 | 72 | 39 | 22 | 12 | 6 |

Stages from the synced heat: 40 warm (orange tint), 70 glowing red (a creak sound hook, a heat icon on the marker system, with an edge arrow when out of view), 90 smoke and sparks. Tiers look different: white thin, orange medium, black thick; the plug and a tag by the reel ("5A", "10A", "20A") show the rating; the generator panel shows rating and outlets ("10 / 15 A", "Outlets 3 / 4").

**Economy by numbers** (`EconomySimulationTests`): a shift pays 570 (the bots' average) plus 6 % per upgrade bought (more buildings served, fewer dark minutes); the player buys the cheapest thing he can afford.

| Shift | Income | Wallet before | Bought | Wallet after |
|---|---|---|---|---|
| 1 | 570 | 570 | tank 1, cable 0 and 1 to orange | 150 |
| 2 | 673 | 822 | fan 1, outlets 1, cable 2 | 222 |
| 3 | 775 | 997 | tank 2, rating 1, fan 2 | 47 |
| 4 | 878 | 925 | cables 0 and 1 to black | 125 |
| 5 | 946 | 1071 | cable 2 black, outlets 2, cable 3 | 21 |
| 6 | 1049 | 1070 | cable 3 black | 670 |
| 7 | 1083 | 1753 | rating 2 (the last) | 1053 |

After the first shift the cheapest-first player has bought 3 things; a player who saves for the rating (300) and one cable (150) has bought 2. The whole tree is done in 7 shifts.

Escalation ideas (the How to Fish lesson: keep getting more absurd): bigger and louder generators, whole districts, a heatwave where every AC turns on, a wedding that must not lose power during the zaffe, the whole street watching a football final, a rival generator crew cutting your cables, and a "mega-blackout" boss shift.

Design rules:
- Failure must be funny, not frustrating.
- Every mechanic should produce a moment worth clipping.
- Readable in 3 seconds by someone who has never seen a Lebanese generator.

## Tech stack and architecture

Unity 6 URP 3D, host-authoritative online co-op over Steam, with the host simulating all physics. The repo's `CLAUDE.md` is the source of truth for technical details.

| Layer | Choice | Notes |
|---|---|---|
| Engine | Unity 6.3 LTS (6000.3.26f1), URP 3D, Mono | Dev machine: Windows 11, RTX 4060 |
| Networking | Netcode for GameObjects 2.13.3 + Unity Transport 2.7.4 | Decided during the prototype |
| Transport / lobbies | Steam P2P (community SteamNetworkingSockets transport) + Steam lobbies, Steamworks.NET | Invite friends, no dedicated servers |
| Ropes / cables | Custom host-only rope, synced via `SnapshotStream`; one spline tube mesh per cable | See `docs/NETWORKING.md` |
| Arabic text | TextMeshPro + RTLTMPro | TMP alone does not shape Arabic |
| Localization | Unity Localization package | String tables: en, ar |
| Voice (later) | Steam voice or Dissonance | Proximity falloff |
| Version control | Git + Git LFS, repo `power-cut-crew` at `C:\Dev\power-cut-crew` | Binary assets in LFS |

Networking rules:
- The host owns the simulation: generator state, cables, fuel, fires, buildings, money.
- Clients send input and interaction requests (grab, attach cable, refuel, hit); the host validates and applies.
- Players' own movement is owner-authoritative (no client prediction); everything physical is host-simulated and synced.
- Build networking into every feature, never retrofit it.

Code structure: one folder and assembly per system (Core, Generator, Cables, Buildings, Fuel, Breakdowns, Shift, Economy, Net, UI, Localization, Editor). Game rules live in plain C# classes; MonoBehaviours and network behaviours stay thin. Tunable numbers live in ScriptableObjects, never hard-coded.

## Art, audio and Arabic localization

Low-poly, colorful, slightly exaggerated: mostly bought or free packs, with unique Lebanese props made in-house. The logo palette (night blue + lamp yellow, see Name and brand) sets the tone for menus and key art.

| Need | Source | Cost |
|---|---|---|
| Base props, buildings | Kenney, Quaternius | Free (CC0) |
| Consistent city style | Synty POLYGON City / Town packs | Paid, low (zero-cost rule applies to the prototype) |
| Characters + animations | Synty characters or Quaternius; Mixamo animations | Free / low |
| Unique props (generator, jerrycans, balcony clutter, cable spaghetti, water tanks, satellite dishes) | Own pipeline: Meshy / Hunyuan3D + auto-rigging where needed | Time |
| Sound effects | Sonniss GDC bundles, freesound | Free |
| Generator rumble, sputter, breaker clicks | Record real generators in Beirut | Free, authentic |

Art direction rules: a dense street of mixed-height buildings, tangled overhead cables as the signature visual, warm lamp light against dark blackouts, and readable silhouettes for every interactive object. Avoid the bleak look of crisis photos.

Arabic rules: Modern Standard Arabic for UI text; Lebanese dialect is welcome in neighbor voice lines and jokes (the Arabic title شباب الموتور is deliberately colloquial). Test right-to-left layout in every UI screen. The Steam page ships in English and Arabic.

## Workflow with Claude Code

Mouhamad directs, playtests and curates art; Claude Code writes and verifies most of the code through the Unity CLI.

The loop:
1. In the Claude Project chat: plan the next slice and draft a self-contained Claude Code prompt (exact scope, tuning defaults, verification steps). Prompts are saved in `docs/prompts/`.
2. Run it in local Claude Code on Windows; it drives the Unity CLI and the Editor to build and verify.
3. Playtest by hand (with friends for multiplayer), note what feels wrong.
4. Bring the report back to the Project chat; update this knowledge base when a decision changes.

| Area | Claude Code | Mouhamad |
|---|---|---|
| Gameplay systems in C# | Writes and verifies | Reviews, tunes |
| Networking + lobbies | Writes scaffolding, fixes bugs | Tests with real clients |
| Scene building (grey-box) | Editor scripts | Adjusts layout |
| UI, localization, save, builds | Writes | Reviews Arabic text |
| Physics feel, difficulty, fun | Adjusts numbers on request | Decides |
| Art, models, animation | Imports, sets up materials | Picks, generates, curates |
| Trailer, clips, marketing | Drafts copy | Records, edits, posts |

### Build log

| Prompt | Content | Status |
|---|---|---|
| 01–03 | Project setup, net foundation (sessions, Steam lobbies, players, grabbable items, bots, metrics), core content | Done |
| 04 | Core loop: generator, fuel, physics cables, sockets | Done |
| 05 | Buildings, shift, neighbors, HUD, summary; plug pop-out fix | Done (Oct 17): 128 EditMode + 13 PlayMode tests green, host + 3 bots on `bad` clean |
| 06 | Readability: screen-space building markers, status icons, legend, controls card, first-shift tips | Done (Oct 18): see `docs/prompts/prompt-06-readability.md` |
| 07 | Breakdowns (3 types) | Done (Oct 18-24): see `docs/prompts/prompt-07-breakdowns.md` |
| 08 | Upgrades between shifts + per-cable ratings and melting | Done (Oct 24): see `docs/prompts/prompt-08-upgrades.md`; U1 host upload 119.6 avg / 323.1 peak kbps |
| 09 | Playtest build: balance from income profiles, solo, pause / settings, F8 markers + recap, playtest zip | Done (Oct 25): EditMode 286 + PlayMode 28 green. Bot runs on `bad`: P2 host + 2 bots, 2 shifts of 240 s, one bot leaves at 300 s: run continues, verify OK, 0 errors, host upload 28.7 avg / 110.7 peak kbps (2 clients and 4-minute shifts, so not comparable with U1's 3 clients); P3 host quits with 2 clients: both back at the menu with "host left", 0 exceptions; P1 solo bot: see the solo decision |
| 11 | Beta 0.1 bug fixes: orphaned effect loops (the orange ribbon) and the fire / pour look, Arabic-Indic digits (RTLTMPro farsi off), shop clicks that never bought (a skipped call), crew bodies assembled in Unity, whole neighbors on checked spots | Done (Nov 17): regression checklist in `docs/BETA_TEST_PLAN.md` |
| 10 | Beta 0.1: audio (mixer, 68 cues, F9 sound test), Blender-scripted props, Street_01 (Beirut at night, overhead cables, mood lighting), VFX, crew bodies and hands, spills / fire / extinguisher, shift events, five-shift run, credits, test plan | Done (Nov 17): see the Prompt 10 report and `docs/BETA_TEST_PLAN.md` |
| 12 | The orange ribbon for real: the census found a pour line drawn whenever fuel left a can (spills too) and down to the ground in front of the face; now a host-set pour state (`PourRule`), a tipped can and its own 2-3 cm stream material. UI kit from the logo (`UiTheme`, themed button / panel / slider / toggle / header, animated logo, Reduce motion), a live main menu over the MenuBackdrop street, every menu screen restyled, app icon, window title and splash | Done (Nov 18): EditMode 378 + PlayMode 35 green; main menu in the player: CPU main thread 1.2 ms, GPU 0.8 ms at 1080p (RTX 4060 laptop) |
| 06c | Play Solo NullReferenceException fix: `NetSession` only existed after the Bootstrap scene; now created on demand from `Resources/NetworkSession`, readable error + Arabic string, validation of the Play panel | Done (Oct 25): EditMode 286 + PlayMode 30 green, host + 3 bots `bad` clean |

### Beta 0.1 (Prompt 10): built, for Mouhamad to confirm after playtests

Everything below is built and on by default; every number is in a tuning asset. Confirm, change or drop each one after the first playtests.

- **Spills and fire** (`HazardTuning`). Pouring from more than 2.2 m from the tank cap spills part of the fuel (60 % at twice the distance); a nearly full can (60 %+) that lands faster than 4.2 m/s spills 12 % (more when faster). Fuel lies in puddles (radius 0.45 to 1.6 m, at most 12) that dry after 60 s. A spark within 1 m (breaker bang, plug popping out, a melting cable) or a generator over heat 90 within 1.2 m lights a puddle; fire walks to touching puddles after 1.5 s and burns out after 20 s. A fire within 2.5 m heats the generator by 2 a second; buildings within 7 m lose patience twice as fast; players in a fire stumble (45 % speed). **Nobody is ever hurt.** The extinguisher hangs by the crate: hold right click to spray (3 m ahead, 1.3 m wide), about 1.6 s puts a fire out, 6 s of charge, refilled at the red hook. The HUD shows a red FIRE bar while anything burns, and the legend has a fire row.
- **Shift events** (`ShiftTuning`, `ShiftEventDirector`): one per shift at most, none on the first shift of a run, never the same twice in a row, seeded. Heatwave: demand x1.35 and generator cooling x0.8 for 90 s. Football final: for 60 s every building asks at once and loses patience twice as fast; at 90 % uptime during it the final pays a bonus of half what it earned. Rival crew: a neighbor shouts a warning, 8 s later a plugged cable is cut (or the breaker trips when nothing is plugged in). Banner (5 s) and stinger, then a chip while it lasts.
- **The run**: 5 shifts; every shift the buildings draw 8 % more than in the first (they pay the same), every second shift one more building may ask at the same time; after the last shift the host opens the end-of-run screen (money, average uptime, breakdowns fixed, cables melted, fires put out, best and worst shift with their first F8 moment). "Play again" starts a new run in the same session (wallet and upgrades stay). Solo uses the solo preset on every shift.
- **Economy against the run** (`BetaTests.AFiveShiftRunLeavesUpgradesForTheNextRun`): at the Average profile (540 a shift, +6 % per upgrade) the cheapest-first buyer has most but not all of the tree after a 5-shift run and finishes it in the second run (shift 6 to 10 of the session). Payment does not depend on the demand scale, so the run's harder shifts do not change income; **no price was changed**.
- **Neighbors' voices**: grumble, shout, thanks, pay-up moods with mumble placeholders until real lines are recorded (`docs/MISSING_ASSETS.md`).

### Solo mode (Prompt 09)

Decision: the cheap option. **Play solo** starts a local host (no Steam) with `SoloMode.Requested`; `SoloTuning` (only while exactly one player is connected, read at the start of each shift) allows 2 simultaneous requests instead of 3, halves every breakdown chance and makes an overloaded cable take 1.5x longer to melt. No bot crewmates. When a friend joins, the next shift is the normal street.
Scripted check (one bot, `-host -solo`, 3 full shifts of 600 s): **uptime 25.3 / 16.9 / 3.8 %, 3-4 Angry buildings each**, so the "50 % uptime and no Angry on shift 1" bar is **not met by the bot**. The bot is the limit, not the preset: a lone bot does about as badly as the four-bot runs of 08 (18-37 %); dark time was generator off or overheated (about 1070 s over three shifts), no plug taken (1390 s) and the cable in hand (106 s). A stricter preset (one request at a time) gave 17 % in a one-shift run, so it was not kept. Solo winnability must be confirmed by a human; this is the first thing to ask in the playtest.

### Cable handling by numbers (Prompt 09)

Walk 4 m/s, sprint 6.5, carrying a plug does not slow you down; interact range 3.5 m; the rope is 12 m (allowed 15 m) and the sockets are 4.1-11.2 m from the outlets; a held item cannot be taken from another player, so a plug cannot be handed over (drop it and let the other player grab it). Applied (pure numbers): plug-in reach 1.5 to 2.0 m and a fresh cable on the reel after 2 s instead of 3 s. Proposed, not applied: a longer rope (12 to 14 m) so the far sockets are not at the limit (needs the settle tests re-run), letting a second player take a plug out of a hand, and showing the way to the nearest wanted socket.

### UI style guide (Prompt 12)

Everything comes from `Resources/UiTheme` (`UI/UiTheme.cs`); no UI script holds a colour (`MenuThemeTests`).
- **Look:** the logo's. Night blue `#0F1630` behind, lamp yellow `#FFC93C` for the main action and headings, cream `#FFF4DC` for the other buttons, a hard shadow straight below every face (the logo's extrusion), round corners, cable lines as dividers.
- **Buttons:** Primary (yellow) once per screen, Cream for the rest, Danger (red) for Quit / Leave, Quiet for small things. Hover lifts the face, a press pushes it onto its shadow, focus shows the bulb on the reading side. Hover / click / back sounds go through `ThemedUi.Sound`.
- **Type:** Bowlby One (EN headings and buttons), Lalezar (AR headings and buttons), Noto Sans / Noto Sans Arabic for body text. Nothing below 18 px at 720p; text contrast at least 4.5:1 on its face or panel.
- **Arabic:** the layout mirrors (`RtlLayout`), sliders fill right to left, icons and the focus bulb change side, the header does not wobble per letter, digits are Arabic-Indic. Lalezar has no isolated letter forms: `Localization/IsolatedForms` maps them to the letters' own glyphs so a word never mixes two weights.
- **Motion:** short (0.12-0.75 s), eased, and all of it off with Settings > Reduce motion.

## Roadmap and validation gates

Each phase ends in a gate; miss it and rethink instead of pushing on.

1. **Prototype (weeks 1–2):** grey-box street, 4 buildings, 1 generator, fuel, 1–3 breakdowns, physics cables, 2–4 players online. Gate: friends ask for another round; 10+ funny moments captured.
2. **Clip test (weeks 3–6):** post 15–30 s clips 3x a week on TikTok, Shorts, Reddit, X, in English and Arabic. Gate: clear engagement and "where can I buy this?" comments.
3. **Steam page (weeks 6–8):** capsule art (built from the logo), short trailer, English + Arabic page. Gate: visit-to-wishlist conversion of at least 12–17%; 18–25% is good.
4. **Demo (months 3–6):** polished 15–20 minute demo, released months before a Steam Next Fest (they run each February, June and October). Gate: ~2,000 wishlists before the fest.
5. **Launch:** when wishlists justify it; around 12% of wishlists buy on day one.

Stop rule: under 1,000 wishlists three months after the Steam page goes live, despite regular clips, means stop and switch ideas.

Backup ideas if it stalls: "Wedding Crashers" (hide-and-seek at an Arab wedding, blending in by copying the guests' dabke) and an Arabic/English Jackbox-style party pack built from the quiz game.

## Market context

Steam is a hits market, and cheap social co-op games are where small teams hit hardest. Full research: New Game Market Research — Oct 2026.

- Steam grossed ~$17.7B in 2025; indies took about a quarter, but the median game earned ~$249 and ~66% earned under $1,000.
- 700+ games launch on Steam each week; only ~13% reach 50 reviews.
- Co-op games had the highest average revenue on Steam in 2025.
- Comparable hits: Meccha Chameleon ($5.99, 2 devs, ~2 months, 15M copies), How to Fish ($7.99, 6.3M copies in its first month), R.E.P.O., PEAK, Schedule I.
- Crowded: survivors-likes, deckbuilders, cozy/shop-keeper, 2D platformers, and "monster hears your microphone" co-op horror.
- Similar-theme games seen during the name check: Patch and Pray (1–4 couch co-op, keep a falling-apart space station powered), Red Wire (co-op wire-cutting bomb defusal).
- MENA: only ~3.5% of Steam games are in Arabic, while ~41% of regional players prefer localized games.

Figures are third-party estimates as of October 2026; sources are listed in the research doc.

## Open questions

- [x] Final game name → **Power Cut Crew / شباب الموتور** (Oct 11, 2026)
- [x] FishNet or Netcode for GameObjects → **Netcode for GameObjects 2.13** (chosen Oct 11, 2026 after the two spikes; the branches `spike/ngo` and `spike/fishnet` are kept as the record)
- [x] Steamworks.NET or Facepunch.Steamworks → **Steamworks.NET**
- [x] Unity project location and repo name → `C:\Dev\power-cut-crew`, repo `power-cut-crew`
- [x] Who buys upgrades, and do they persist → host buys; session only (Oct 17)
- [ ] Trademark and Steam store search for "Power Cut Crew" before the store page goes up
- [ ] Logo v1 feedback: test the icon at Steam's smallest capsule size; refine before capsule art
- [ ] Steam payout and tax setup from Lebanon
- [ ] Camera: first-person only, or optional third-person for better clips
- [x] Solo mode: scaled-down street for one player (Prompt 09); the bot does not reach 50 % uptime, so a human must confirm it is winnable on shift 1
- [ ] Hand-over of a plug between two players, and a longer rope (proposed in the Prompt 09 cable notes)
- [ ] Real shift income of humans (`session-*.json`) vs the Average profile (60 % uptime) that sets the prices
- [ ] Host "Save game" button for upgrades (later)
- [x] Upgrade prices vs. shift income: set by the economy simulation (full tree in 7 shifts at 570 + 6 % per upgrade); re-check with real playtests, the bots earn little today
- [ ] Who are the 3–5 friends for weekly playtests
- [ ] Prompt 10 items (built, on by default): spills and fire, the three events, the five-shift run (see "Beta 0.1" above): keep, tune or drop?
- [ ] AI-generated models (Meshy, Hunyuan, Tripo): allowed or not? Beta 0.1 uses only scripted models
- [ ] Skinned characters: download Quaternius (or Kenney Mini Characters) by hand to replace the box-limb crew?
- [x] Outlet 1 snaps in `Street_01` → four causes, fixed at the cause (Prompt 16 part 1a, `9ddeb50`): the hold spring flung the plug at the hand, the upper outlets' coils lay on the lower coils, the clipboard hooked outlet 1's rope, and the soft rope read drag as stretch. The test `StreetCableTests.EveryOutlet_ToEverySocketInReach_...` failed before and passes after. Only partly an outlet-1 problem: the test's failure before the fix was on outlet 0.
- [x] A plug taken from in front of the generator hung on its corner → **not reproduced** (Prompt 16 part 1b): 20 stand points (four sides and in front of each outlet, the player's controller on) reach the hand in 0.34 to 0.97 s on the code before Prompt 16 too. Nothing changed for it; the test `ThePlugOfEveryOutlet_TakenFromAnySide_...` guards it. Picture: `docs/screenshots/prompt16/plug_front_of_outlet0.png`.
- [ ] Cables catch on each other (Decision A, default: fix the snap, keep the tangling). A carried cable crossing three plugged ones no longer snaps (Prompt 16 part 1c: 36 paths, 0 snaps; it snapped before 1a). **Still open:** in the bot runs a cable carried past another *held* cable can drag that one off (`hit_by_CableSegments`, 0 to 2 per 18-minute run, the probe shows the victim's middle 5 m from its standing holder). Funny or frustrating? Needs a human to judge in play.
- [x] The "drum" entry of `HoldStyleTuning` is unused (the drum is a fixed refill point) → kept for a possible carriable drum, unused in Beta 0.2 (Prompt 16, Decision B, default)
- [ ] How to Play in Arabic and the tutorial on a fresh profile in Arabic, by a native reader.
- [ ] Release build: `BuildTools` has only Development targets (`WindowsDevelopment`, `PlaytestWindows`), so there is no release build yet. A release target must leave out `steam_appid.txt`, the dev-only logs (`UploadBreakdown`, `[Move]`, the snap probe are gated on `Debug.isDebugBuild`) and the F1 / F9 / F10 tools. Who decides when, and with which App ID?

## Beta 0.2 (Prompt 13), decisions of Nov 29, 2026

- **Growing street (moved from V2):** new buildings every shift even without upgrades. Fixed counts `{4, 5, 6, 6, 7}`, amps of newcomers rolled 5 A 75 % / 10 A 25 % (at most one new 10 A building per shift), seeded on the host. Demand +4 % per shift, compounding (a 10 A building asks for about 11.7 A in shift 5, so an orange cable overloads: pressure to upgrade). More buildings than outlets is intended. *Status: built (Prompt 15 part 2). Street_01 has seven slots (the first four unchanged, three vacant ones 9.5 to 10.5 m from the generator: dark windows, no marker, a taped cover on the socket); `Street_Greybox` keeps four. `ShiftNet` rolls `BuildingSchedule` once per run and switches slots with the replicated `BuildingNet.Active`; at the start of the summary it publishes the next shift as a `NetworkList<NextShiftRow>` (Next shift panel: name, amps now to next with one decimal, `+4 %` or `NEW`, total). In the shift each marker shows its amps with one decimal and a `+4 %` chip for 30 s, a banner names the new building (below the event banner, so both show when an event starts at once), the tutorial tip "a new building joined" is real. Bot runs: G1 and G2 in `docs/NETWORKING.md` (no cable melted; the lone solo bot powers nothing, it gets stuck at the generator).*
- **Angry cooldown (done):** Angry, then 25 s cooldown (no request, no payment, no angrier), then back at happiness 50 and a new demand window. Defaults to tune.
- **Pacing director (done):** quiet = nothing broken, no hazard, no waiting or Angry building; after 35 s (shift 1) / 22 s (later) it picks one minor problem (demand bump, small leak, early window, early breakdown if the breakdown director allows it). The demand bump uses the regular spike rules (x1.5 for 20 s), not +30 %, so the marker badge stays right.
- **Flashlight (built, Prompt 14):** left hand, 90 s drain, recharge 1.5 times slower, flicker under 20 %, 3 s lock after it dies, 10 % to switch on, off while the hands are busy. The light is a spot light from the left hand aimed at the crosshair (14 m), no shadows on remote players, 2 remote real lights (the rest a cone mesh), counted in the 8-light budget of the street; replicated as one bool in the player state; reuses the breaker click and the spark sounds (no new audio).
- **Tutorial (built, Prompt 14):** steps advance by replicated state, skip what is done, late joiners jump ahead; one-time contextual tips kept in a saved bit set. The UI card, the arrow and the one-time tips are built and `TipLogic` is gone. The replay button is on the last How to Play page (Prompt 15).
- **How to Play (built, Prompt 15 part 3):** a button in the main menu and the pause menu, seven pages (goal, controls with the flashlight and the two-hand rule, generator and fuel, cables and plugs, buildings and the growing street, breakdowns and fire, upgrades), each one picture and 2 to 3 lines; Esc / East go back one screen; mirrored in Arabic. The pictures are game renders with no text in them (`-shot howto1..7`); the labels are live localized callouts placed from `HowToPlayPages` at normalized positions, so a language change needs no new picture. Replay tutorial clears `TutorialSeen`.
- **Arabic in the player (fixed, Prompt 15):** Lalezar's ر disappeared under the next letter in built games only (رجوع read "جوع"). RTLTMPro hands TextMeshPro text already in visual order, so the font's kerning pairs were applied to the wrong letter pairs; the dynamic font assets read the pair table at runtime, which is why the Editor looked fine. Arabic text now has no font features; English keeps kerning.

*Status (Dec 9, 2026): everything in Beta 0.2 is built. What remains is hand-testing (`docs/BETA_TEST_PLAN.md` section 21, the rows marked "needs a human").*
- **Hands (done):** one hold style per item kind (`HoldStyleTuning`), read by the first-person arms, the avatar and the host's item follow; the look pitch is replicated in one byte.

### Prompt 14b report: held items blocked the player (Dec 6, 2026)
- **Cause:** a held item's collider sits at the hold point, right in front of the player's `CharacterController` capsule. Walking forward pushes the capsule straight into it (`[Move] blocked by Can(Clone), layer Ignore Raycast, normal ~(-0.3, 0, -0.95)`), so forward is blocked; sideways and diagonal moves slide along its surface. Logs: `Logs/held-unfixed.log` (16 of 17 `HeldItemMovementTests` fail, walked 84 to 100 % of the free distance) and `Logs/held-fixed.log` (17 of 17 pass).
- **Fix (`b0a2b5a`):** every held item moves to the held layer (`NetworkPhysicsItem.HeldLayer`, Unity's Ignore Raycast, index 2) for everyone, not only for the holder on the host, and every `PlayerController` has that layer in `CharacterController.excludeLayers`. The item still collides with the world, cables and other items; it returns to its own layer when released.
- **Side effect found:** the flashlight aim ray used `~0`, so it could hit the held item in front of the camera. It now masks out the held layer.
- **First bad commit:** not bisected, cause proven directly (the same test fails on the unfixed code and passes on the fix, with the blocking collider named in the log).
- **`main` data point:** the test does not compile on `main` (`HoldStyle`, `NetworkPhysicsItem.CurrentHoldStyle`, `PlayerController.DevPitch` and `BlockerPaths` do not exist there; hold styles and the look pitch arrived with Prompt 13 A2 / A3, the logging with 14b). Porting the test would need a rewritten test and a fresh 3 GB Library import, so there is no `main` result. Was Prompt 13's hold-style / pitch change the regression? **Unknown.**
- **Tests added after the fix:** `Plug_Host` / `Plug_Client` (a plug taken from a generator reel and carried on its rope), `FlashlightAimTests` (the beam aims past a held item). There is no carriable fuel drum in the game (`FuelDrum` is the fixed refill point; `HoldStyleTuning` has an unused "drum" entry), so no drum test exists. The four diagonals while pouring and a standing holder with another player walking into the item were already in the matrix (`PouringCan_*`, `APlayerWalksThroughAndAround_...`).

### Prompt 15: where a held cable plug sits (Dec 7, 2026)

- **Designed:** the plug is spring-held (a ConfigurableJoint to the holder's hold body, which follows the right-hand socket every physics tick). As long as the cable holds, the plug is in the hand, however taut the rope: the hold spring wins and the rope does not pull the plug out of the hand. Past `CableTuning.SnapStretch` (15 %, for `SnapSeconds`) the cable snaps and the plug is released; it then drops (about 1 m below the hand right after the snap).
- **Measured** (`NetHoldPoseTests`, host + 2 clients, the holder walking away from the generator in 0.25 m steps, 12 m rope): 0.3 to 0.6 cm from the right-hand socket on the host and 0.0 cm as the other client sees it, from 2 m to 9 m (stretch up to 12 %); at 10 m the stretch was 18 %, the cable snapped and the plug fell (102 cm on the host, 109 cm on the other client). Outlet 1 the same (0.6 cm host, 0.1 cm other client; snapped at 17 %). Tests: `ThePlug_OnTheHost_AndSeenByTheOtherClient_IsAtTheRightHandSocket`, `ThePlugOfOutlet1_...` (slack rope, 6 cm) and `ThePlug_OnATautRope_StaysInTheHand_UntilTheCableSnaps`, `ThePlugOfOutlet1_OnATautRope_...` (6 cm on both views while the cable holds, and it must snap before 16 m).
- **The 1.3 m gap in the Part 1 screenshot was a snap, not a hold-pose bug:** in `Street_01` the outlet-1 cable snapped 0.01 s after the plug was taken from its reel (`Logs/shots-p14.log`: `[Cable] outlet 1 snap cause: rope_stretched_in_reach (stretch 247 %, holder client 0)`), and the released plug fell at the player's feet.
- **Closed in Prompt 16 part 1a (see Open questions, "Outlet 1 snaps"):** every snap in the 50-minute solo bot run was on outlet 1 too (6 snaps: 5 `rope_stretched_in_reach`, 1 `hit_by_Can`; the 3 I checked came within a moment of a bot taking a plugged outlet-1 plug out of its socket, stretch 26 to 37 %; the largest was 153 %). Outlet 1 behaves in the empty test world, so the cause is something in `Street_01` around outlet 1 (a prop the rope catches on, or the reel / socket path). It needs its own investigation.
- **Closed in Prompt 16 part 1b, not reproduced (see Open questions, "hung on its corner"):** in `Street_01`, with the host standing in front of the generator (outlet 0 is on its left side, at x -0.66), the plug taken from outlet 0's reel stopped 122 cm from the hand, pinned on the generator's corner (`OverlapSphere`: `Generator(Clone)` main collider; cable Held, stretch 0 %, hold joint to `HoldBody0` intact, spring 600, 730 N at that gap). Standing on the outlet's side, the plug reached the hand in 0.52 s and settled 5 cm from the socket. The same stand-point in the test world (`ThePlug_HeldByTheHostPlayer_IsAtTheRightHandSocket`) did not pin it; not explained yet (the street's starting rope coil is the first suspect). In play it means a plug taken from the front can hang on the generator until the player steps aside. Not changed in Part 1.

### Prompt 16 report: cables and the host upload (Dec 10, 2026)

- **1a, snaps by themselves (fixed, `9ddeb50`).** The probe in `StreetCableTests` (every outlet to every socket in reach, 2 and 4 outlets) found four causes. (1) The spring-held plug was flung at the hand (20 to 50 m/s): the kinematic hold body jumped to the hand every tick. It now starts at the plug and moves at most `NetTuning.HoldBodyMaxSpeed` (8 m/s); the spring pulls toward a point at most `HoldSpringMaxLead` (1 m) ahead. (2) The upper outlets' fresh coils lay on top of the lower ones and pinned them: they now lie `CableTuning.UpperCoilBehind` (3.2 m) behind the generator. (3) The clipboard hooked outlet 1's rope: the shift manager's colliders are `CableNet.PassThrough`. (4) The rope was too soft (spring 1000): drag round props read as 15 to 25 % stretch; `SegmentSpring` is 4000. `SnapStretch` / `SnapSeconds` are unchanged.
- **1b, the generator corner (not reproduced, `4747d8a`).** See the open question above.
- **1c, cables on cables (`b61dc28`).** Reproduced on the code before 1a (snap `hit_by_CableSegments` 18 %: outlet 3's fresh coil lay on plugged cable 1); 1a's coil and stiffness fix removed it: 36 paths over three seeds, 0 snaps, peak stretch 11 %. A genuine over-stretch still snaps (`ThePlug_OnATautRope_StaysInTheHand_UntilTheCableSnaps` and its outlet-1 twin).
- **Part 3, the plug of an upper outlet.** PlayMode run 2 failed once: outlet 3's plug, taken from in front of the generator, reached the hand after 1.00 s (limit 1 s; 0.98 and 0.99 in the runs before, so on the edge, not random). Cause: 1a put the upper coils behind the generator, and the plug, the spiral's outer end, lay on the far side, 6.1 m from the hand (50 cm after 0.72 s at the 8 m/s hold body). A faster hold body (10 m/s) and a longer spring lead (1.5 m) changed nothing. The upper coils are now turned so the plug lies on the generator side: 4.3 m, 0.72 s, slowest of the 20 stand points 0.75 s. The crossing test's highest momentary stretch went from 11 to 13 % to 15 % on one path (outlet 3 to socket 5); a snap needs more than 15 % for 0.5 s.
- **Bot runs (Part 3).** Snaps still happen in bot play, by cause: cans and the extinguisher the bots throw into ropes (`hit_by_Can`, the probe shows rope bodies flung at up to 48 m/s), bots walking past the rope's length, a carried cable dragging a held one (above), and in P2 one `rope_stretched_in_reach` that the probe traced to the rope wrapped round the skip bin. A snap with the plug past the rope's length is now always `dragged_past_reach`, even right after a hit. See `docs/NETWORKING.md`, Prompt 16 part 3.
- **Host upload (Part 2).** Measured per category (`Net.UploadBreakdown`, development builds): 88.6 kbps on average over the final runs against 107.8 before, not at or under R2 + 10 % (84.7); the rest is a written per-category budget in `docs/NETWORKING.md`. Fixed: grabbable items sent the jitter of resting items (thresholds now 5 mm / 1 degree), snapshot streams at 15 Hz instead of 20.
- **Found at the end of Prompt 16, not reproduced in Prompt 17:** the full PlayMode run D failed once in `ACarriedCable_CrossingThreePluggedOnes_NeverSnaps(17)`, path 7 (outlet 3 to socket 6), on the walk back after the unplug: `hit_by_Can`, stretch 34 %, and the probe shows rope body 22 touching only the ground, 5.1 m from body 23. A can lying on the ground pinned the dragged rope and one joint opened. 1 failure in 5 runs since the upper coils were turned, 0 in about 6 before (but the peak was already 15 % once before). Not proven to come from the turn. Fix options: the rope passes through loose items (changes the rule that items collide with cables), or a mass-ratio fix for rope against item contacts (`Physics.ContactModifyEvent`). The same thing is probably behind many `hit_by_Can` snaps in the bot runs. Run C failed for another reason: the laptop went to sleep mid-test (Kernel-Power 42 / 107 at the test's minute), and the client player was destroyed.
- **Decisions:** A (cables catch on each other) and B (the unused "drum" hold style) are on their defaults.

### Prompt 17 report: a carried rope ignores loose items (Dec 10, 2026)

- **Decision C, built (`9274037`).** The rope segments of a cable in the Held state ignore every loose item (cans, wrench, extinguisher, belts, held or not, ghosts included): `CableNet.SyncLooseItems` sets `Physics.IgnoreCollision` pairs only when the state changes (no per-frame allocation), items spawned later are added through `NetworkPhysicsItem.Spawned`. The plug and plugged, loose and snapped ropes still collide with items. Switch: `CableTuning.HeldRopeIgnoresLooseItems` (on).
- **Reproduced before the fix:** only by a can in a friend's hand swept through the carried rope at 1080 degrees per second (`ACarriedCable_SweptByACanInAFriendsHand_DoesNotSnap`): 3 of 12 trips snapped, one `hit_by_Can` 49 % (rope body 17 touching the held can, body 16 at 38 m/s; `Logs/p17-can-unfixed.log`). With the rule: 3 runs, 0 snaps, peak 6 % or less; a plug-in over a lying can: Plugged, 0 % stretch, the can moved 5 cm. **Not reproduced** on the old code: 75 trips across loose cans (three seeds), a can lying through the rope, two holders, 48 thrown cans and extinguishers into the rope, and run D's crossing test 5 of 5 times. So run D's snap and the bot runs' `hit_by_Can` were not proven to be this contact; the rule removes the one contact that was.
- **The soak** (`StreetCableTests.Soak_CrossingPaths_TenSeedsEach`, 360 paths, now only with `-soak`): upper coils turned 2 snaps (peak 49 %), not turned 7 (peak 39 %); with Decision C and the turn, 1 snap (`hit_by_CableSegments`, peak 29 %). The turn stays.
- **Cables on cables (Decision A) is still where snaps come from:** final PlayMode run 1 snapped one carried cable on another cable's segments in the loose-items test (seed 21, outlet 3 to socket 6, 29 %). That test now counts such snaps and fails only on other causes (`2bb7f54`).
- **Bot runs after the rule** (`docs/NETWORKING.md`, Prompt 17 part 4): no `hit_by_Can` or `hit_by_Extinguisher` snap in five runs (P16: 3 to 4 per run); the snaps left are bots walking past the rope's length and a rope caught on a prop. Host CPU main thread 18.62 ms against 18.67 on the P16 build. Three runs with a leaver and a late joiner: the late joiner 24 of 24 OK.
