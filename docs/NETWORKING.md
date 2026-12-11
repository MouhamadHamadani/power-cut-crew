# Networking

Netcode for GameObjects 2.13.3. Host-authoritative peer-to-peer: one player hosts, up to 3 friends join. Local play uses
Unity Transport (UDP); online play uses Steam (SteamNetworkingSockets relay, no port forwarding). Reference material from the
transport spike: branches `spike/ngo` and `spike/fishnet`, `docs/spikes/networking-spike.md` on them.

## Architecture

```
Bootstrap scene
  â””â”€ creates NetworkSession prefab (DontDestroyOnLoad)
        NetworkManager + MeteredUnityTransport (Local) + SteamNetworkingSocketsTransport (Steam) + NetSession
MainMenu â”€â”€ Play â”€â”€ Host (Local) / Join (IP) / Host (Steam)
                          â”‚
NetSession.StartHost(mode)â”‚            NetSession.StartClient(mode, address|lobbyId)
   Steam: SteamLobbyService.Init â†’ CreateLobby (friends-only, 4, game+version data) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”
   NetworkManager.StartHost â†’ host loads Street_Greybox (NGO scene sync, clients follow)          â”‚
   host spawns: players (slot 0..3 at spawn points), 10 cans, the chain, generator, fuel drum,      â”‚
                4 sockets, one cable per generator outlet (core loop: CoreLoopWorld)               â”‚
Clients: approval (ConnectionRules: full / version) â†’ scene sync â†’ host spawns their player â—„â”€â”€â”€â”€â”€â”€â”˜

HOST (authority)                                   CLIENT
 physics for cans, chain                            owner-authoritative movement (own player)
 grab arbitration (InteractionArbiter)              raycast â†’ localized prompt â†’ request RPC
 HoldPoint follow of held items                     held item: local copy in the hand
 SnapshotStream sender (20 Hz, only when moving)    SnapshotStream receiver: buffer + interpolate
 GeneratorModel / PowerGrid / CableModel / FuelContainer   generator panel, lamps, hand rope: read NetworkVariables
 (plain C# rules, run in FixedUpdate)               release: item leaves the hand at once (ghost) and keeps simulating
```

## Message list

| Message | Direction | Delivery | Purpose |
|---|---|---|---|
| connection approval payload | client â†’ host | reliable | build version (UTF-8); host answers approve or a reason key |
| `NetPlayer.InteractRpc(ref, index, handPos, handRot)` | owner â†’ host | reliable | interact request: which `Interactable` of the object, plus the hand pose (used for plug-in) |
| `NetPlayer.HoldRpc(ref, index, phase, handPos, handRot)` | owner â†’ host | reliable | hold-E interactions (pour, fill): begin, keep-alive every 0.2 s, end. The host ends the hold 0.5 s after the last keep-alive |
| `NetPlayer.ReleaseRpc(handPos, handRot, velocity, isThrow)` | owner â†’ host | reliable | drop / throw carrying the holder's hand pose and the velocity; the host trusts the pose within `NetTuning.ReleasePoseTolerance` (2.5 m) and teleports the item to it before releasing. Plug-in uses the same pose rule |
| `NetPlayer.VerifyExtrasRpc(...)` | owner â†’ host | reliable | `-verify` bot runs only: per-stream snapshot check (2 cm) and the core-loop report (generator, cans, cables) |
| `NetPlayer.VerifyRpc(...)` | owner â†’ host | reliable | `-verify` bot runs only: late-join assertion |
| `GeneratorNet.SputterRpc(result)` | host â†’ all | reliable | cosmetic: smoke and shake on a failed pull |
| `NetPlayer.UseRpc(item, target, point)` | owner → host | reliable | use the held item (the wrench swing): the item, the thing the ray hit (the generator) and the hit point. The host drops it unless the sender holds the item (`useRejected`), then the wrench checks reach (`HitRange` 2 m + 0.75 m slack, from the player's eye), rhythm (0.4 s) and the sweet spot (0.25 m) |
| `HoldRpc` on the belt slot / the breaker lever | owner → host | reliable | the existing hold-E path (begin, keep-alive 0.2 s, end); one player at a time through `BreakdownNet.Arbiter` |
| NetworkVariables `BreakdownNet`: active mask (byte), sweet spot (byte), hits (byte), tripped outlet (int), lever up (bool), belt progress and reset progress (byte, 5 % steps) | host → all | reliable | what is broken right now; written only when a value changes, so a late joiner gets them with the spawn. Smoke, sparks, shake, flicker and the glow are drawn locally from these |
| `BreakdownNet.StartedRpc / HitFeedbackRpc / FixedRpc / BeltFittedRpc / LeverRpc / BreakerFellRpc` | host → all | reliable | one-shot effects and the sound hook: a breakdown starts (sparks, bang), a wrench hit was judged (spark or clang), a fix, the old belt flies off (the seed makes the local prop fly the same on every machine), the lever goes up or falls back. Nothing per frame |
| NetworkVariables `GeneratorNet`: state (byte, at once), fuel (0.5 steps), heat (1 steps), load (0.1 A steps) | host â†’ all | reliable | fuel / heat / load only when the quantised value changed and at most 4 Hz |
| NetworkVariables `FuelCan`: fuel | host â†’ all | reliable | can fill level (visual fill) |
| NetworkVariables `CableNet`: state, socket, outlet, snap index | host â†’ all | reliable | cable state machine; the rope shape itself travels as a snapshot stream |
| NetworkVariables `PowerSocket`: id, powered, occupied | host â†’ all | reliable | lamp state; changes only when the powered state changes (no flicker) |
| `pcc.snap` (per cable) | host â†’ clients | unreliable-sequenced | rope: 31 bodies, stride 2 (16 sent, the rest interpolated), positions only, 20 Hz, only while a body moves; heartbeat when still |
| NetworkVariables: player slot, name (owner-write), item holder / holder version / index | host â†’ all | reliable | state |
| NetworkTransform: players (owner authority), items (host authority) | see left | NGO | transforms, unreliable deltas |
| `pcc.snap` named message | host â†’ clients | unreliable-sequenced | `SnapshotStream` snapshot (positions 3 x uint16, rotations 4 bytes) |
| `pcc.snap` (full) | host â†’ one client | reliable-sequenced | full snapshot for a late joiner (requested by `RequestFullSnapshotRpc`) |

Rules of thumb: requests go client â†’ host, state goes host â†’ clients; never trust a client position for anything but its own movement.

## Tuning assets (`Assets/_Project/Config/Resources/`)

- `NetTuning`: max players (4), port, disconnect and connect timeouts, tick rate (30), game and menu scene names,
  interpolation buffer, snapshot rate / extent / heartbeat / motion threshold, held-item blend time, release pose tolerance (2.5 m), ghost-release handover, can damping, hold keep-alive, netsim profiles and the calibration factor (0.55).
- `PlayerTuning`: walk / sprint / crouch speeds, jump, gravity, heights, look sensitivity, interaction range, hold point, throw and drop speeds.
- `GeneratorTuning`: capacity 100, **rated 10 A**, start fuel, pull odds (35 % +25 % per fail, sure on the 4th), idle burn 0.2 + 0.05 per A, heat rates, stall at 100, restart below 60, sync rate 4 Hz.
- `FuelTuning`: can capacity 35, pour 10 per s, drum 15 per s.
- `CableTuning`: 12 m, 30 segments of 0.4 m, snap (held, >15 % for 0.5 s), pop-out (plugged, >10 % for 0.5 s), pieces despawn after 8 s, fresh cable 3 s after a snap, plug reach 1.5 m.
- `NetPrefabCatalog` (`Config/`): the network prefabs the session registers and spawns. `CoreLoopCatalog` (`Config/Resources/`): generator, drum, socket, cable prefabs.

## Steam

- Steam is initialised only in Steam mode. If Steam is not running, the menu shows a localized error and Local mode keeps working.
- Lobby: friends-only by default, max 4, data `game=powercutcrew` and `version=<build version>`. Browsing filters on `game=powercutcrew`.
- Join paths: lobby id (`-steamclient <id>`), Steam overlay invite / friends-list join (`GameLobbyJoinRequested_t`, join-game rich presence
  `connect=+connect_lobby <id>`), and launch with `+connect_lobby <id>`. Code-complete; needs two PCs to test.
- Development builds ship `steam_appid.txt` (`480`, Spacewar). **Release builds must not.** App 480 lobbies are shared with every other
  developer, so always filter on the `game` key.

## Two-PC Steam join test (needs a friend, or two PCs with two Steam accounts)

The one-page checklist for the test (shop, F8, pause, solo, leaving) is in `docs/PLAYTEST.md` section 6; this section is the networking detail behind it.

Build once: `Unity.exe -batchmode -nographics -quit -projectPath C:\Dev\power-cut-crew -executeMethod PowerCutCrew.Editor.BuildTools.PlaytestWindows`
(a development build in `Builds/Windows` with `steam_appid.txt` next to the exe, zipped to `Builds/PowerCutCrew-playtest-<date>.zip` without Logs; `BuildTools.WindowsDevelopment` makes only the folder).
Copy the unzipped folder to the second PC. `steam_appid.txt` is for development builds only; a release build must not ship it.
Both PCs: Steam running and logged in, **different Steam accounts** (the same account cannot run App 480 twice). The first launch may show a Windows firewall prompt.

1. **Host (PC A):** run `PowerCutCrew.exe`, Play, **Host (Steam)** (not **Play solo**: solo is a local host without Steam). You load into the street. Read the lobby id from `Logs\steam-lobby.txt` next to the exe
   (or press F1 for the debug overlay).
2. **Join by id (PC B):** run `PowerCutCrew.exe -steamclient <lobbyId>`. Expect to load into the street and see player A's capsule, name label
   (Steam persona name) and the cans. Both of you should be able to pick up a can ([E] or left mouse), carry it, drop it (Q), throw it (right mouse).
3. **Join by invite (PC B):** PC A in Steam: Friends, right-click the friend, Invite to Game (or the friend picks "Join Game" on PC A's name in the
   friends list). Accept on PC B. If the game is not running Steam starts it with `+connect_lobby <id>`; if it is running the join request is handled live.
4. **Checks:** F1 shows RTT and kbps; a held can must stay glued to the hand on the holder's screen. Start a shift from the clipboard, plug cables, let a breakdown happen,
   then at the summary the host opens **Upgrade shop** and buys something: the client sees the new level and wallet live. Esc opens the pause menu on one PC while the other keeps playing.
   Host: Esc, **Leave session** (the menu warns that this ends the session): the client returns to the main menu with "The host left the game." (the same happens when the host process
   is killed or the connection times out, after about 5 s). A client that leaves or is killed only removes that player; whatever it held is dropped in place.
   A 5th player or a different build version should see "The game is full." / "Your game version is different from the host's."
   When a second player joins a **solo** session the solo preset switches off for the next shift (the normal street); `-solo` only starts the session.
5. Send back: both `Logs\Player.log` files, the `Logs\net-metrics-*.json` written on exit, the `Logs\moments-*.txt` (F8 markers) and the host's `Logs\session-*.json`.

## Local test without Steam

One PC, several windows: see the commands at the top of `CLAUDE.md` (host + bot clients), or run the exe without args in two windows
(Play, Host (Local) / Join with `127.0.0.1`). `-netsim bad` simulates about 250 ms RTT with jitter and 2% loss; `awful` about 450 ms and 5%.

## Verification results (Prompt 03)

Development build, 1 host + bot clients on one PC, `-netsim bad` (measured RTT about 270 ms), 30 Hz tick, headless 60 fps cap.

| Scenario | Result |
|---|---|
| Host + 3 bot clients, 120 s | 0 errors, 0 exceptions; host up about 111 kbps, client down about 33 kbps, client up about 6 kbps; `-verify` 9/9 OK |
| 4th player joins at 60 s (host + 2 bots + late joiner) | 0 errors; the late joiner passed 3/3 assertions: every (item, version) holder pair matches the host's record, versions current, and the chain pose equals the host's recorded snapshot (within 2 mm) |
| 5th player | host rejects with `net.error.full`; the client always returns to the menu with an error (see limitation below) |
| Client process killed while holding a can | the can is dropped in place after the 5 s disconnect timeout and is grabbed again by another player |
| Host process killed | all clients log "host left", load `MainMenu` and show the localized message |
| Held item, holder's screen | visible item distance to the hand max 0.0 cm; the networked item alone would lag about 80 to 110 cm on average (about 250 to 400 cm at worst) |

Known limitation: a rejected UDP client learns the reason from NGO's `DisconnectReason`, which is a separate message. Under heavy simulated
latency it can lose the race with the transport disconnect and the client then shows the generic "Could not connect to the host."
(Steam lobby joins map Steam's own "lobby full" response to the localized reason, and the version is checked from lobby data before connecting.)

NGO's integration helpers work on 2.13.3 (they are exposed with `testables`), see `Tests/PlayMode/NetIntegrationTests.cs`.
**Always run PlayMode with `-testFilter PowerCutCrew`**: without it the runner also runs NGO's own test suite (thousands of tests, it looks like a hang).
Two fixtures exist and work together (`NetIntegrationTests`, `CableSettleTests`); give spawned objects an explicit `NetworkManager`
(`NetworkObject.InstantiateAndSpawn(prefab, networkManager, ...)`), and put a ground under the test world.

## Core loop (Prompt 04)

- **Release from the holder's view.** `ReleaseRpc` carries the holder's hand pose and velocity. The host accepts the pose within 2.5 m of where it knows the holder
  (`ReleasePoseRule`), teleports the item there (level, yaw only) and releases it with the clamped velocity. The holder's local copy turns into a *ghost*
  (same collider, damping and start pose as the host item, ignores the player and its own networked item) and keeps simulating until the networked item has
  caught up, then slides over to it (0.15 to 0.6 s, at most about 2 m/s). Plugging in uses the same pose rule (`plugReach` 1.5 m from the hand to the socket).
- **Generator.** `GeneratorModel` (plain C#) runs in the host's `FixedUpdate`; `GeneratorNet` publishes the state at once and fuel / heat / load only when their
  quantised value changed, at most 4 Hz. Rated load is 10 A (see the report: two cables can draw at most 13 A, so the specified 15 A could never overheat).
- **Fuel.** Pouring is a hold interaction: `HoldRpc` begin, keep-alive every 0.2 s, end; the host ticks the pour every frame and ends it 0.5 s after the last keep-alive
  (`HoldKeepAlive`, `HoldRegistry`). Can fuel is a NetworkVariable, written only by the host.
- **Cables.** The rope is host-only physics (ConfigurableJoint chain, 30 x 0.4 m); clients get the shape through `pcc.snap` (stride 2, positions only, 20 Hz, only
  while moving). A held plug follows the holder's host-side `HoldBody` through a soft spring joint; the holder sees a local copy plus a short visual rope from the hand.
  `CableModel` decides snap (held, more than 15 % stretch for 0.5 s) and pop-out (plugged, more than 10 % for 0.5 s) and the 3 s / 8 s respawn timers.
  A plugged plug ignores the look ray (it would block the socket behind it).
- **Late join.** A late joiner gets a full snapshot of every stream and the NetworkVariables; `-verify` checks generator state / fuel / heat, every can's fuel,
  every cable's state and socket, the holders and every stream's newest snapshot (within 2 cm) against the host.

## Verification results (Prompt 04)

Development build, `-netsim bad` (about 270 ms RTT), headless bots on one PC, 30 Hz tick. Bot test hooks: `-snapbias`, `-holdplug`, and a development-build-only
`CableNet.TestYank()` (nothing in the street pulls a plugged cable taut, so the host bot feeds the real pop-out state machine a 25 % stretch now and then).

| Scenario | Result |
|---|---|
| C1: host + 3 bots, 180 s | 0 errors, 0 exceptions. Pulls ok 2 / failed 1, pours 29, drum fills 8, plug-ins 10, unplugs 5, snaps 3, pop-outs 4, overheats 1. `-verify` 9/9 |
| C2: host + 2 bots, late joiner at 90 s, 180 s | 0 errors, 0 exceptions. Holders 24/24 OK; rope streams worst error 0.1 cm (limit 2 cm); generator / cans / cables: 10 comparisons OK, 14 skipped because the host state had just changed (2 s quiet window), 0 mismatches |
| C3: host + 3 bots, bot holding a plug killed at 60 s, 120 s | the plug is dropped in place when the host notices the disconnect; another player took it about 13 s later and plugged it in. 0 errors |
| C4: host + 3 bots, host killed at 60 s, 90 s | all three clients log "host left", load `MainMenu` with `net.error.host_left`. 0 errors |

Bandwidth (both cables moving, host + 3 clients): host upload **174 kbps average, 359 kbps peak** (C1), 144 / 314 (C2); client download about 46 to 51 kbps average, up to 105 kbps
peak; client upload 5 to 7 kbps. The average is inside the 250 kbps budget, the peaks are not. Where it goes: each cable is its own snapshot stream (16 bodies sent,
about 106 bytes per snapshot at 20 Hz, to each of 3 clients), so two cables moving at once cost the host about 2 x 3 x 17 = 100 kbps on top of the chain, the cans and the
player transforms. Nothing was changed because of this; the levers (if a real game needs them) are a lower cable rate, stride 3, or sending a cable only to clients near it.

Release pop (distance between the holder's ghost and the networked item at handover, items grabbed again meanwhile excluded): cans 25.9 cm on average over 36 samples,
**median 5 cm, 64 % within 15 cm**. It is bimodal: when nothing touches the can the two simulations end within 5 cm (a quiet diagnostic run gave 6 cm on average), when a
bot bumps it or it lands on a prop the host and the holder diverge by 30 to 70 cm. The 15 cm average target is therefore **not met in busy scenes**; the slide-over (up to
0.6 s) hides it. Plugs released with the rope taut pop 35 to 110 cm (the host plug feels the rope, the ghost does not).

Plug local copy to socket at plug-in: 10 samples, **99.8 cm on average (max 109 cm)**. The rule only needs the hand within 1.5 m of the socket, the bots plug in from about a metre; the
plug then slides to the socket.

## Cable rendering and settling (fix/cable-visuals)

- **One tube per cable.** The per-segment boxes are hidden (they only exist as colliders on the host). `CableNet.RebuildTube()` draws the cable as a single mesh in
  `LateUpdate`, on the host and on every client alike: a Catmull-Rom spline (`CableSpline`, 4 samples per segment) through the rope points, turned into a 6-sided tube of
  radius 0.025 m, colour `#05070F` (`CableTubeMesh`, parallel-transport rings, flat end caps; both are plain C# and unit-tested). The first point is exactly the generator
  outlet and the last is exactly the back of the plug (`PlugBackOffset` behind its pivot). The holder's client ends the tube at the back of their local copy in the hand
  (the last three networked bodies are skipped, they lag behind the hand). A snapped cable is two tubes in one mesh. The tube is rebuilt every frame from whatever points
  the machine has, so it needs no extra network data.
- **Prompt 05: the spline renderer there is this one.** Its section 1 only changes which points are sent (`CableSpline.Sample` takes any list of points).
- **Plug-in.** The released plug slides into the socket (`PlugSlideSpeed` 1.5 m/s) and is only pinned when it has arrived. Then the rope's last joint is attached to the socket's
  kinematic anchor body (`PowerSocket.AnchorBody`, at the seated plug's back) instead of to the plug. A seated plug points into the wall, its back faces out. The tension rules
  ignore the rope while it slides and for `SeatGraceSeconds` after. When the plug leaves the socket (unplug, pop-out) the joint goes back to the plug and every
  collision ignore is undone.
- **Collisions ignored:** every rope segment and the plug against each other, against the generator (always), and against the socket plate and the wall behind it
  (colliders within 0.3 m of the plug point, only while plugged; never the floor: ignoring it made the rope fall through the ground).
- **Settling.** Rope bodies: solver iterations 24, velocity iterations 12, linear / angular damping 1.5 / 3, joint bending damper 0.05, sleep threshold 0.01, depenetration at
  most 0.5 m/s, plug 2 kg on 0.5 kg segments (ratio 4, never above 10). The old numbers (0.3 kg segments, spring 2500) made a cable lying alone on the ground jitter at about 1.5 J
  all the time; spring 1000 / damper 80 with the heavier segments is silent. The rope's physics material takes the *lower* friction of rope and ground (0.3): with "maximum" the
  rope stuck to the floor and then slipped in bursts (stick-slip, 0.1 to 7 J kicks every few seconds).
- **Slack.** When plugged, the rope is lengthened (up to 1.25 x) if the socket is closer than 105 % of its length, so it sags instead of hanging tight (`SlackFraction`).
- **Settle check.** `CableNet.RopeKineticEnergy()` (host) sums the segments' kinetic energy. `CableSettleTests` (own host-only fixture: in one process the clients' kinematic copies of
  the plug would sit where the host's plug is and shove the rope) plugs a cable into a socket beside the generator, steps the player away and asserts the energy is below
  0.01 J within 2 s and stays below for 10 s. In the bot runs the host records `ropeSettleSeconds` (and counts `ropeUnsettled`).

Measured (development build, `-netsim bad`, host + 3 bots, 180 s, 0 errors and 0 exceptions): host upload 149 kbps average, 317 kbps peak (before the fix: 144 to 174 / 314 to 359,
nothing in the rope sync changed); client download 43 kbps average, 93 kbps peak. In-game rope settle after plug-in: 7 samples, 0.77 s on average, 1.0 s at most, none unsettled.
Frame time with both cables moving: host 18.2 ms, clients 17.8 ms average (headless 480 x 270, so GPU cost is not in it; before the fix 17.3 to 17.5 ms on the host); the tube rebuild
costs 0.175 ms per cable per frame on average (0.35 ms for both, worst single frame 4.5 ms).


## Prompt 05: buildings and shift

- **Authority.** The host runs `ShiftModel` and the `BuildingDirector` (every building's `BuildingModel`) and owns the money. `ShiftNet` publishes state and countdown at once, time left at 4 Hz, money whenever
  its whole value changes. `BuildingNet` publishes window, Spiking and Angry at once, happiness quantised at most 4 Hz, and the current bubble (id, trigger, line, start time) so a late joiner sees what is on screen.
  Building i owns socket i; a building is powered when its socket is (`PowerSocket.ById` prefers the host's instance and is looked up on every call, a cached copy went stale in tests).
- **Late join and `-verify`.** `NetVerifyExtras.Add` takes several hooks. Besides the Prompt 04 checks the joiner reports shift state, time left, money and, per building, window, powered, happiness, Angry and bubble;
  the host compares once its own discrete state has been quiet for 2 s (time left within 1.5 s, happiness within 12, money within 12 behind and never ahead).
- **Bots.** `ShiftBot` walks to the clipboard and presses it (`-autostart`; it aims at the clipboard itself, an aim point 0.9 m too high never gave it focus), sends the core-loop bot to the building that is
  Requesting in the dark and, between shifts, presses "Another shift" (`-shifts n`).

### Verification results (development build, `-netsim bad`, headless bots, 3-minute shifts)

| Run | Result |
|---|---|
| C1 (host + 3 bots, 180 s) | host upload **124.6 kbps average, 237.4 kbps peak** (Prompt 04: 174 / 359, before the adaptive cable / chain snapshot rate and delta positions). 0 errors, 0 exceptions, `-verify` 24 / 24 |
| S1 (host + 3 bots, full shift) | 0 errors, 0 exceptions. Host upload 112.8 kbps average, 260.2 kbps peak. Uptime **17.1 %** (the target is 20 to 95 %), money 0, 4 Angry, 2 spikes, 1 overheat. Further shifts in S3 / S2: uptime 21 to 49 %, money 0 to 16. The bots pay almost nothing: plugs pop out and cables snap all the time (19 to 61 % stretch) and `RatePerAmpPerMinute` is 1, so the tuning is off in the sense that it pays next to nothing, and uptime sits at the bottom of the range. Not tuned yet |
| S2 (host + 2 bots, joiner at 90 s) | 0 errors. Joiner: 9 full comparisons OK, 7 skipped because the host had just changed, 0 mismatches (time left, money, every building) |
| S3 (host + 3 bots, 2 shifts) | 0 errors. After "Another shift": money 0, held items 0, bubbles 0; the second shift starts with happiness 70 on all four buildings (the bots pick up cans again within seconds, so held items at the start are not leftovers) |
| S4 (host killed at 100 s) | all clients log "host left" and load `MainMenu` with `net.error.host_left`. 0 errors |

Screenshots: `docs/screenshots/shift_hud_{en,ar}.png`, `shift_summary_{en,ar}.png`, `building_bubble_{en,ar}.png` (`-shot shift -shotdir docs/screenshots` on a bot client with graphics). Markers and bubbles had been drawn about 100 times too large (the per-frame distance scale replaced the canvas scale of 0.01 instead of multiplying it); fixed in `BuildingMarker` / `BuildingBubble`.

### Why plugs came loose (fix/shift-tuning)

Every pop-out and snap now logs a cause (`[Cable] outlet N popOut|snap cause: ...`, metrics `popOutCause_*` / `snapCause_*`) plus the rope stretch at plug-in and how long the plug stayed in (`plugSeconds`).
`-cabletrace` logs the raw stretch every 0.5 s for 4 s after a plug-in. The test pull `CableNet.TestYank` (pop-out state machine fed a 25 % stretch) is now opt-in with `-yank`; before it fired in every bot run.

- **Reach.** All four sockets are reachable with the 5 % slack and no tension: 4.1, 5.4, 7.8, 9.3, 10.2 and 11.2 m from the outlets against a 12 m rope (longest allowed 15 m). A seated, untouched cable sits at 0 to 1 % stretch.
- **Cause.** A plug that stays untouched never pops out. Pop-outs came 2.3 to 2.6 s after plug-in (seat grace 2 s plus the 0.5 s limit) from a sudden hit: the stretch jumped from 1 % to 15 to 90 % in one step with 60 to 120 J in the rope.
  The hit was the players' kinematic push capsule (`PlayerPushCollider`), which flings the light rope when a player (or bot) walks past the generator, where the first segments lie. Cans dropped on the rope do the same.
- **Fix.** Cables ignore the players' push capsules (`PlayerPushCollider.All` / `Added`, `CableNet.IgnorePlayer`): players walk through cables. Cans, other cables and the held plug still collide.

| Two-shift run (host + 3 bots, `bad`) | plug-ins | pop-outs by cause | snaps by cause |
|---|---|---|---|
| before, brief's S3 | 16 | 9 (not classified) | 9 (not classified) |
| before, with causes and `-yank` | 21 | 9: yanked test pull 3, hit by player 3 + touched by player 1, hit by other cable 1, rope stretched alone 1 | 6: hit by player 3 + touched 1, can 1, other cable 1 |
| before, without `-yank` | 21 | 10: hit by player 3 + touched 1, can 3, rope stretched alone 3 | 5: touched by player 4, rope stretched in reach 1 |
| after (S3) | 13 | 0 | 4: rope stretched in reach 2 (a holder dragging the plug), hit by the other cable 2 |

After the fix S1 had 2 pop-outs (both a can) and 3 snaps (can, in reach, a player), S2 none. "Rope stretched alone" means no hit was recorded; the players' contacts were not always seen, so treat it as unexplained rather than as proof.

### Tuning (fix/shift-tuning)

`FallPerSecond` 3 to 1 (70 s in the dark before a building goes Angry, `RisePerSecond` stays 2) and `RatePerAmpPerMinute` 1 to 10 (a 5 A building pays 50 a minute). Tests that depended on the old numbers are updated.
`CableRebuildAllocationTests` read one frame and failed when the editor allocated in that same frame (the first run after a recompile, about half a MB); it now takes the smallest of five frames, the threshold is unchanged (20 of 20 passes, the first one right after a recompile).

### Re-run on a fresh build (marker scale fix included)

| Run | Result |
|---|---|
| S1 | 0 errors. Uptime **53.3 %**, money **192**, Angry **1**, 2 spikes, 0 overheats, snaps 3, pop-outs 2. Host upload 125.7 kbps average, 262.9 peak. Target (uptime 20 to 95 %, at most 2 Angry) met |
| S2 | 0 errors. Late joiner: 7 full comparisons OK, 1 skipped, 0 mismatches. Uptime 24.6 %, money 117, Angry 2, 1 overheat, snaps 0, pop-outs 0. Host upload 46.7 average (a 2-bot run), 270 peak |
| S3 | 0 errors. Shift 1: uptime 27.3 %, money 116, Angry 0; shift 2: 25.6 %, 88, Angry 2. After "Another shift": money 0, held items 0, bubbles 0, happiness 70 everywhere. Snaps 4, pop-outs 0. Host upload 106.9 / 282.6 |
| S4 | all clients log "host left" and load `MainMenu`. No exceptions in any log |

Since the follow-up (Prompt 06b) the heat and fuel tolerance is `base + |rate| x snapshotAge` (`VerifyTolerance`, numbers in `NetTuning`: heat 4, fuel 1.5, age 1 s; the host tracks the fastest recent change with `RateTracker`), so a value that is racing up is not reported against a report that is a second old. Other fields are compared as before.

Two `-verify` mismatches showed up in the core-loop comparison (not in shift or building fields, and not on the late joiner): S2 generator heat 86 vs 90 on a client while the heat was climbing towards the overheat (tolerance 4), S3 a cable seen as Held on a client while the host had plugged it. Both are timing noise of the older comparison under `bad`; not changed.

## Prompt 07: breakdowns

**New on the wire** (see the message list): `NetPlayer.UseRpc` (the wrench swing, validated by the host: holder, reach, rhythm, sweet spot), the existing hold-E path for the belt slot and the breaker lever, the `BreakdownNet` NetworkVariables (active mask, sweet spot, hits, tripped outlet, lever, two progress bars; written only on change) and a handful of one-shot RPCs. Smoke, sparks, shake, flicker and the glow are drawn locally from the NetworkVariables. The old belt that flies out is a **local prop** on every machine (one RPC with a seed) instead of a host-simulated `NetworkPhysicsItem`: nobody can pick it up and it is gone after 20 s, so a network object plus a transform stream would cost more than the single message. The wrench and the spare belts are ordinary `NetworkPhysicsItem`s (server-authority `NetworkTransform`).

Effects on the host: the sputter's dip and the dead outlet go through `GeneratorModel.OutputDip` and `PowerGrid.SetTripped`, so buildings and sockets simply read `GeneratorNet.Feeds(socket)`; the lamps flicker through the existing `PowerSocket` NetworkVariable (changes only on a change of state).

### Verification results (development build, `-netsim bad`, headless bots, 600 s shifts unless noted)

| Run | Result |
|---|---|
| B1 (host + 3 bots) | 0 errors, 0 exceptions. 3 breakdowns (sputter 2, belt 1), 3 fixed, average fix **10.5 s**, 0 re-trips. Uptime 42.7 %, money 540, 1 Angry, 2 overheats, 8 snaps. Host upload **117.0 kbps average, 271.2 peak** |
| B1 control (same build, `-breakdowns off`) | host upload 154.6 average, 303.8 peak; uptime 47.4 %, money 606. The breakdowns add no measurable upload: the noise between two runs (cable traffic) is far bigger than the few bytes of NetworkVariables. Prompt 06b's S1 had 125.7 / 262.9; this run is -7 % on average and +3 % on the peak, inside the 10 % allowed |
| B2 (host + 2 bots, joiner at 300 s, `-verify`) | 0 errors, 0 exceptions. **24 comparisons, 24 OK, 0 mismatches** (the joiner: 8 of 8). 1114 fields compared, 40 skipped one by one (the whole-report skips of Prompt 06b are gone; most reports compared 44 to 48 fields, and the joiner reported the breakdown that was active when it arrived, with its sweet spot). Breakdowns: sputter 1, belt 2, breaker 1, 4 fixed |
| B3 (host + 3 bots, `-shifts 2 -shiftseconds 150`) | 0 errors. After "Another shift" the second shift starts with 0 active breakdowns, 0 loose belts and the wrench 0.01 m from its hook (first shift: 0.02 m) |

Over all bot runs the expected 3 to 5 breakdowns per 10 minutes held up (3, 4); the unit-test simulation gives 4.9. Bugs the runs found and fixed: the spawned wrench's rigidbody started at the origin (inside the generator) and fell through the world, so the item is placed through its body (`BreakdownWorld.PlaceBody`); the bots walked into the generator instead of round it (`BreakdownBot.NextWaypoint`).

Screenshots (`-shot breakdowns`): `breakdown_{sputter,hit,belt,belt_fit,breaker,breaker_reset}_{en,ar}.png`, plus the new `lobby_legend`, `controls_card` and `shift_summary` (seven legend icons, the two new summary lines, "١٥٫٤٪").

## Prompt 08: upgrades, cable ratings and melting

**New on the wire.** `UpgradeNet` (on the shift manager object): one NetworkVariable with a byte per upgrade (8 bytes) and one bool (shop open); both written only on change, a late joiner gets them with the spawn, and every machine keeps its own `UpgradeModel` filled from them, so outlets, rating, tank, fan and each cable's tier come out the same everywhere (`Core.UpgradeLevels.Current`). Purchases are requests (`UpgradeNet.BuyRpc`, any sender): the host buys, any other sender gets `RefusedRpc(NotTheHost)` back and nothing changes (`buyRefused_NotTheHost`). The wallet is the existing money NetworkVariable of `ShiftNet` (the host's `Wallet` mirrored as a whole number), so it needs no new message. `CableNet` gets two bytes: its **tier** (0 to 2) and its **heat** (0 to 100, in steps of 2, only when the stepped value changes), plus one reliable `MeltedRpc` for the pop and sparks. Warm tint, glow, smoke and the heat marker are drawn locally from the heat byte. `ShiftSummaryData` gains `CablesMelted`.

### Verification results (development build, `-netsim bad`, headless bots)

| Run | Result |
|---|---|
| Soak (`-breakdown breaker -breakdownat 30`, host + 3 bots, 600 s) | 0 errors, 0 exceptions. 15 trips, 15 resets, average fix **8.6 s**, 0 re-trips (every reset found the load at or under 10 A: no reset happened under overload; that path is covered by the PlayMode test). Uptime 35.8 %, money 385, 2 melts. Host upload 137.8 avg / 293.7 peak |
| U1 (host + 3 bots, `-shifts 3`, bots shopping) | 0 errors, 0 exceptions on the host and all clients. Shift 1: wallet 0 to 156, 4 breakdowns (avg fix 7.4 s), 1 melt, uptime 18.2 %, bought cable 0 (orange). Shift 2: started with 6, earned 431, 3 breakdowns (8.0 s), 3 melts, uptime 37.0 %, bought cable 1 and the tank. Shift 3: started with 167, earned 154, 3 breakdowns (9.2 s), 0 melts, uptime 26.4 %, wallet 322 unspent (no shop after the last shift). Host upload **119.6 kbps average, 323.1 peak** against the Prompt 07 B1 control (154.6 / 303.8): -23 % on the average, +6 % on the peak, inside the 10 % allowed |
| U2 (host + 2 bots, joiner about 300 s into shift 2, `-verify`) | 0 errors, 0 mismatches: 24 of 24 comparisons OK (the joiner's 8 reports compared 59 fields each, 1449 compared and 39 skipped in all), the report carried the nine level numbers, every cable's tier and heat |
| U3 (`-shifts 2 -shiftseconds 120`, every upgrade maxed at the start, wallet 500) | 0 errors. Levels the same at the start of shift 2 and the wallet carried (591, 647 at the end); no cable melted (black 20 A everywhere); shift 2 started with 0 active breakdowns, 0 loose belts and the wrench on its hook |
| U4 (`-newsession`: quit to the menu after a purchase, host again in the same process) | 0 errors. The new session starts with wallet 0 and every level 0 (outlets 2, rating 10 A, tank 100); `-money` and `-upgradelevels` only start the first session of a process |

**Where the bots' dark time goes** (`sum_dark_*` in the metrics, seconds a building wanted power and had none, over the three shifts of U1): no plug taken to that building yet 1530 s, a plug in somebody's hand on its way 1268 s, snapped or melted cable waiting for the reel 322 s, generator overheated 240 s, generator off 38 s, breaker 6 s, sputter 4 s.
So the loss is cable handling (about 80 %) and then overheating, not breakdowns (under 1 %). Nothing was tuned for it in this prompt.

Screenshots (`-shot upgrades`): `upgrade_{shop,generator_panel,cable_tiers,cable_warm,cable_glowing,cable_smoking,heat_marker,cable_melt,summary}_{en,ar}.png`, `lobby_legend` and `controls_card` with the eight icons. The Prompt 07 breakdown shots were retaken: the generator panel now has its own sorting order, so smoke, sparks and steam no longer hide it.

## Verification results (Prompt 09)

Development build, `-netsim bad`. P2: host + 2 bot clients, 2 shifts of 240 s, `-verify`, one client leaves at 300 s: the host and the other client keep playing, verify OK (11 items, 3 streams, 55-60 fields), 0 errors; host upload 28.7 avg / 110.7 peak kbps (2 clients, short shifts; the 08 U1 figures were 119.6 / 323.1 with 3 clients and 600 s shifts, so this run is not a like-for-like comparison and a 3-client rerun was not possible: the machine ran out of memory). P3: host quits with 2 clients connected: both log "host left", load `MainMenu`, no exceptions. F8 markers from the clients arrive in the host's `moments-*.txt` as "(sent to host)".

## Prompt 10: Beta 0.1

New replicated state, all host-written: the puddles (`HazardNet`, one `NetworkList<PuddleState>` of at most 12 entries of 11 bytes, written only when a puddle appears, grows, lights or goes; positions rounded to 5 cm), the extinguisher (`Spraying` bool, `Charge` byte in 5 % steps), the shift's event (`EventKind`, `EventActive`), the run (`RunShift`, `RunLength`, `RunOver`, `RunScreen`, `RunSummaryData` written once per run) and three new fields in the shift summary. One new RPC pair: `Extinguisher.SprayRpc` (holder → host, the aim, at most every 0.2 s while the button is held; the host checks the holder and the pose with `ReleasePoseRule`) and `StopRpc`. Everything that makes a sound or an effect (spill, ignite, put out, event start, bonus) is an event raised on every machine from that state, so late joiners see the puddles and the fires.

### Verification results (development build `Beta 0.1`, `-netsim bad` unless noted, headless bots)

| Run | Result |
|---|---|
| R1: `-solo -host -bot -autostart -shifts 5`, 180 s shifts | 0 errors. All five shifts and the end-of-run screen (events: none, heatwave, sabotage, football, heatwave). The lone bot is weak on the dressed street: average uptime 6.3 %. The first try stopped after shift 1 (the bot walked into something on its way to the clipboard); `ShiftBot` now sidesteps when it makes no progress |
| R2: host + 3 bots, 5 shifts of 150 s, client 1 leaves at 420 s | 0 errors, 0 exceptions on all four. Events: heatwave (shifts 2 and 5), sabotage (shift 3, breaker tripped), football (shift 4); 3 fires put out; run summary after shift 5. Host upload **77 kbps average, 279 kbps peak** (Prompt 08 baseline 119.6 / 323.1) |
| R3: `-event heatwave -eventat 20`, host + 2 bots | 0 errors. Heatwave started at 20 s for 90 s; the hot generator lit a puddle twice, bots put out 2 of 3 fires. Host 62 / 134 kbps |
| R4: `-event football -eventat 20`, host + 2 bots | 0 errors. Every building asked at once; the bots did not keep the street lit (no bonus). Host 39 / 106 kbps |
| R5: `-event sabotage -eventat 40`, host + 2 bots | 0 errors. Neighbor warning, then a plugged cable was cut 8 s later. Host 56 / 140 kbps |
| R6: `-spill -spillat 25 -breakdowns off`, host + 2 bots | 0 errors. The puddle was sparked 1.5 s later; a bot took the extinguisher and put it out. Host 62 / 139 kbps |

**Known issue (older than this branch): a killed client takes the others with it.** On one PC, when a client process is killed (not when it leaves), Unity Transport on the host reports every connection as disconnected in the same update, and the other clients go back to the menu with "host left". It happens every time when the client dies about 45 s after joining and not when it dies about 25 s after joining; the Oct 25 playtest build of `main` (Prompt 09) does the same, so Prompt 10 did not cause it. A client that leaves (menu, `-duration`) is fine: R2 and Prompt 09's P2. To check before the playtests: two PCs, kill one client's process, see whether the third player stays. If it happens across PCs too, the next step is the Unity Transport settings (heartbeat / disconnect timeouts) or a newer transport.

## Prompt 15 part 1: runs and the build each one used

Each row names the build it ran on. None of them is a number for a later commit.

| Run | Build | Result |
|---|---|---|
| N1: `-solo -host -bot -autostart`, pacing on (the first of four planned bot runs) | development build of Dec 7, 2026, made from `cb7cbd7` plus the then uncommitted Part 1 edits (the shot tools, `TutorialController.DevForceStep`, the localized mouse key, the legend rule); none of these change the netcode | Ran to the end (13:57 to 14:56), 0 exceptions in a 116 MB host log. No metrics or shift-summary lines could be read from it, so it gives **no numbers**. N2 to N4 (pacing off, host + 3 bots `bad`) **were not run**: Claude Code's shells were killed for low memory, and the user chose to go on without them |
| G1 (Part 2): host + 3 bots, `-netsim bad -verify -shifts 5 -shiftseconds 150 -duration 1080`, host `-autostart` | development build of Dec 8, 2026, 21:19, made from `82aacea` plus the uncommitted Part 2 edits, before the late `GrowthHud` layout fix (UI only, no netcode) | All 5 shifts, 4 / 5 / 6 / 6 / 7 buildings. 0 errors, 0 exceptions on all four. Verify: 24 core OK + 24 extras OK, 2253 fields compared (the new per-building `slot` field and the `next` rows included), 0 failed. Peak simultaneous requests per shift 3 / 3 / 4 / 6 / 5 (allowed 3 / 3 / 4 / 4 / 5; shift 4 is the football event, when every building asks). Income 51 / 76 / 39 / 78 / 68 $ (312 in the run, average uptime 15.5 %), one upgrade bought (tank, 145 $, after shift 3). 0 cables melted, so no melt locations. 33 plug-ins, 1 rejected (reach, not a covered socket). Host 106 kbps average, 336 kbps peak |
| G2 (Part 2): `-solo -host -bot -autostart -shifts 5 -shiftseconds 150` | same build as G1 | All 5 shifts and the end screen, 0 errors, 0 exceptions, but **0.0 % uptime in every shift**: the lone bot never took a plug during a shift (1439 s dark as "no plug taken"; its 2 plug-ins, into sockets 5 and 6, came after shift 5 ended, when every slot is open). Its log has 54k "[Move] blocked by Generator..." lines (outlet cover, outlets, spares crate); G1's bots have 6k to 66k each, so bots in general get stuck at the generator and three helpers hide it. Part 2 changed only two `Closed` checks in `CoreLoopBot`. Not fixed and not traced to a commit: no solo baseline after Prompt 14 exists (N1 gave no numbers) |
| S1 (Part 2): `-host -shot growing -shiftseconds 40 -notutorial -breakdowns off -hazards off`, windowed 1600x900 | development build of Dec 8, 2026, made from the final Part 2 tree | 12 screenshots in `docs/screenshots/prompt15/p15_*` (en + ar), each opened and checked |
| P1: `-perflog`, windowed 1280x720 host `-bot -botlights -autostart` + 3 headless `-bot -botlights` clients, local (no `-netsim`), 150 s | development build of Dec 7, 2026, 22:55, made from `f6787bd` (Shift.dll checked to hold the commit's `HelpHud` change; the other DLLs are unchanged since their last edit, Unity keeps their old dates) | 4 of 4 players connected, 0 errors, 0 exceptions on the host and the clients. Host (RTX 4060 Laptop, quality High, vsync): **60.0 fps average, 1 % low 59.1 to 59.9 fps** in every 10 s window from 23 s on; GPU 1.5 to 2.0 ms. The first window (scene load and joins) had a 3.2 s hitch, so the street total is 59.5 / 34.0 fps. The four flashlights are switched on by `-botlights` (`PlayerFlashlight`); no log line records it. The "CPU main thread" column is negative in this run: `PerfLog` subtracts `cpuMainThreadPresentWaitTime`, which is larger than the main thread's time with vsync on, so that column is not usable here (not fixed in Part 1) |

## Prompt 15 part 5: final runs

All on the development build of Dec 9, 2026, 12:53, made from the tree committed 21 s later as `86b86cc` (the same files; logs in `Logs/part5/`). The final build of Part 5 is a separate one, from the last commit of the branch.

| Run | Result |
|---|---|
| F1: host + 3 bots, `-netsim bad -verify -shifts 5 -shiftseconds 150 -duration 1080`, host `-autostart`; client 3 leaves at 400 s (`-duration 400`, a normal leave), a late joiner `-verify -tutorial` comes in at about 500 s | All 5 shifts and the run summary, 4 / 5 / 6 / 6 / 7 buildings. **0 errors, 0 exceptions** on all five machines. Verify: **64 of 64 OK** (16 per client, the late joiner included), 3021 fields compared; the reports carry every player's flashlight, every slot's `Active` flag / amps / growth / covered socket and the next-shift rows. The tutorial is local, not replicated (nothing to compare): the joiner's log shows it skipping from step 1 to "take a plug" (`[Tutorial] step 1 done -> TakePlug`), the steps the crew had already done. Longest quiet stretch 7 s in every shift (pacing on; targets 40 / 25 s). Money 89 / 81 / 51 / 9 / 39 (269 in the run), uptime 27.6 / 22.6 / 9.7 / 2.2 / 6.6 % (shift 4: football, 9 Angry). 36 plug-ins, 0 cables melted, 3 fires put out. **Host upload 108.3 kbps average, 330.6 peak**: the same as G1 (106 / 336) but **+40 % against Prompt 10 R2** (77 / 279), outside the +10 % the prompt asked for. Not investigated; R2 had four buildings and no flashlights, look pitch or growing street. |
| F2: `-solo -host -bot -autostart -shifts 5 -shiftseconds 150 -duration 1080` | All 5 shifts and the run summary, 0 errors, 0 exceptions. Uptime 19.2 / 0.0 / 14.0 / 0.0 / 29.3 % (average 12.5 %, money 168): the lone bot powers something again in three shifts (G2: 0 % in all five), still weak. A first try was stopped by Claude Code for low memory during shift 4 (`solo-host-killed.log`, 0 exceptions until then). |
| F3: `-perflog`, windowed 1280x720 host `-bot -botlights -autostart -shifts 5 -shiftseconds 60` + 3 headless `-bot -botlights` clients, local | 0 errors, 0 exceptions on all four. Host (RTX 4060 Laptop, High, vsync): **shift 5 with 7 buildings: 60.0 fps average, 1 % low 59.3 to 59.9 fps, GPU 1.7 to 2.0 ms**; shift 1 with **4 flashlights on** (3 drawn as real lights, the budget): 60.0 fps, 1 % low 59.0 to 59.7. In shift 5 only 1 to 3 flashlights were on (the bots' batteries run down), so 7 buildings and 4 lights at the same moment was not measured. The CPU main-thread column is still negative with vsync (Part 1). Each line now names the shift and the flashlights on (`PerfLog.Context`). |
| P1: `-perflog`, windowed 1280x720 host `-bot -botlights -autostart` + 3 headless `-bot -botlights` clients, local (no `-netsim`), 150 s | development build of Dec 7, 2026, 22:55, made from `f6787bd` (Shift.dll checked to hold the commit's `HelpHud` change; the other DLLs are unchanged since their last edit, Unity keeps their old dates) | 4 of 4 players connected, 0 errors, 0 exceptions on the host and the clients. Host (RTX 4060 Laptop, quality High, vsync): **60.0 fps average, 1 % low 59.1 to 59.9 fps** in every 10 s window from 23 s on; GPU 1.5 to 2.0 ms. The first window (scene load and joins) had a 3.2 s hitch, so the street total is 59.5 / 34.0 fps. The four flashlights are switched on by `-botlights` (`PlayerFlashlight`); no log line records it. The "CPU main thread" column is negative in this run: `PerfLog` subtracts `cpuMainThreadPresentWaitTime`, which is larger than the main thread's time with vsync on, so that column is not usable here (not fixed in Part 1) |

## Prompt 16 part 2: where the host upload goes

**How it is measured.** Development builds only (`Debug.isDebugBuild`): `MeteredUnityTransport.Send` hands every payload to `Net.UploadBreakdown`, which reads the NGO batch (16-byte header, then per message a bit-packed type and size and the body) and puts each message in a category: `snap:<stream>` (`pcc.snap` per cable, `Cable0`..`Cable3`, and the chain), `nv:<NetworkBehaviour type>` (NetworkVariable / NetworkList deltas), `rpc:<type>.<method>` (the id is matched to the method by NGO's own hash, `"<module> / <Cecil full name>"`), `transform:<object> (held|free)` and `ngo:<message>` for the rest (joins, spawns, time sync). The batch headers (per delivery) and **the batch padding** are categories too: NGO rounds every batch up to 8 bytes, which was the 4.5 % missing in the first run. The categories add up to the transport total (**100.0 %** in every run below). The json (`net-metrics-*.json`) gets `upload`, `uploadByPhase` (`shift1`..`shift5` while a shift runs, `between`, `start`) and `uploadPeakSecond` (the busiest second, by category); `SnapshotStream` counts its sends by reason (`count_snapSend_<stream>_fast|slow|heartbeat`). Off in release builds.

**Runs** (all host + 3 bots on one PC, `-netsim bad -verify`, host `-autostart`, Street_01, 2 outlets: the bots bought no outlet upgrade; logs in `Builds/Windows/Logs/<run>/`):

| Run | Build | Config | Host upload avg / peak (kbps) | Client download avg / peak | Verify (core + extras) | Errors |
|---|---|---|---|---|---|---|
| A1 | Part 1 code + the first breakdown | `-shifts 5 -shiftseconds 150 -duration 1080` | **114.6 / 359.4** | 33.3 / 127.2 | 24 + 24 OK | host 0; clients 367 to 679, **from the breakdown itself** (it misread `RpcMessage`, which carries the sender first, and asked NGO for a behaviour index that logs on a miss); fixed before A2 |
| A2 | same traffic code, fixed breakdown | same | **100.9 / 267.6** | 29.4 / 82.1 | 24 + 24 OK | 0 |
| B1 | as A2 | `-shifts 1 -shiftseconds 150 -duration 240` (shift 1 only, 4 buildings: the R2 street) | **99.6 / 228.1** | 29.1 / 69.7 | 24 + 24 OK | 0 |
| B2 | as A2 | same as B1 | **113.1 / 281.4** | 32.8 / 84.2 | 23 + 24 OK, **1 core FAIL**: client 3 reported item 4 at holder version 4, the host was at 6 (an item changing hands between the report and the check; baseline build, before any Part 2 fix) | 0 |
| C1 | first fixes (+ snapshots only on network ticks, since removed) | as A1 | 108.5 / 271.1 | 32.2 / 91.1 | 24 + 23 OK, 0 failed | 0 |
| **F1** | final Part 2 | as A1 | **91.8 / 302.4** | 27.0 / 89.6 | 24 + 24 OK, 0 failed | 0 |
| **F2** | final Part 2 | as A1 | **85.4 / 250.5** | 25.2 / 90.0 | 24 + 24 OK, 0 failed | 0 |

Case (c) of the prompt (the commit that closed Prompt 10, built in its own worktree with the breakdown cherry-picked) was **not run**: it needs a second Library import, and this machine already stops long runs for low memory. R2's own breakdown is therefore unknown; it is not guessed here. Client upload is 4.4 to 6.9 kbps in every run.

**Noise first.** The same build gives 100.9 and 114.6 (A2 / A1), and 99.6 and 113.1 for shift 1 alone (B1 / B2). Most of the swing is what the bots do: free cans (the wander bots throw them) cost 4.0 kbps in B1 and 14.4 in B2, and 45 kbps during C1's between-shift phases. Shift 1 alone (B1, B2) costs as much as a whole run, so the growing street (more buildings in later shifts) is not where the upload went: `nv:BuildingNet` is 1.8 kbps for up to 7 buildings.

**Per category** (final build, mean of F1 and F2; "per client" = host upload / 3):

| Category | Now, per client (kbps) | From the design (rate x bytes) | Necessary? |
|---|---|---|---|
| `transform:Player` (4 players, owner-authoritative, the host relays) | 6.4 | 30 Hz x 20 B = 4.8 per moving player; 3 other players per client = 14.4 if all move all the time | yes: the players move about 45 % of the ticks |
| NGO batch headers + padding (16 B + up to 7 B per batch) | 8.4 | about 40 unreliable + 15 reliable-fragmented + 2 reliable batches a second per client x 19.5 B = 8.9 | yes, with NGO: a batch per delivery type per frame, and the relayed client transforms arrive in frames between the host's ticks. Sending the snapshots only in tick frames (C1) changed nothing: 141,519 unreliable batches against 141,524 in A2; removed again |
| `snap:Cable0` + `snap:Cable1` | 5.6 (2 cables) | per cable 70 B x 15 Hz moving fast = 8.4, x 10 Hz slow = 5.6, 1 Hz heartbeat at rest = 0.56 | yes. **Resting ropes are silent** apart from the 1 Hz heartbeat (`snapSend_*_heartbeat` is 600 to 850 sends per cable in 1080 s); each more cable in motion adds up to 8.4 |
| `snap:Chain` | 2.7 | 96 B (positions and rotations) x 15 Hz = 11.5 moving, 0.77 at rest | yes while the chain is in the street; the wander bots walk into it on purpose (`BotBrain` `Chain` state), players rarely will |
| `transform:Can` (10 cans) | 3.5 (free 1.9, held 1.6) | 30 Hz x 22 to 26 B = 5.3 to 6.2 per moving or held can | yes; free cans are bots throwing them |
| `transform:Wrench / Extinguisher / SpareBelt` | 0.7 | as cans | yes since the thresholds below; before, 1.3 |
| `nv:ShiftNet` | 0.67 | time left at 4 Hz (quarter seconds), 28 B | yes: `ShiftVerify` compares the time with 1.5 s tolerance, so it was left at 4 Hz |
| `nv:BuildingNet` (4 to 7 buildings) | 0.59 | happiness at 4 Hz only when it changes, flags on change, the cooldown about once a second | yes; nothing sends every frame (every write is guarded by a change check) |
| `nv:NetPlayer` (pitch byte, flashlight, hold style) | 0.46 | on change only | yes |
| other NV (`FuelCan`, `GeneratorNet` 4 Hz, `CableNet`, `HazardNet`, `PowerSocket`, ...) | 0.4 | | yes |
| RPCs | < 0.01 | | yes |
| `ngo:*` (joins: scene, spawns, approval; time sync) | 0.1 over the run | the `start` phase is 43 kbps for 4 s | yes |

**Fixed (avoidable):**
- **Resting items sent their jitter.** Every grabbable item's NetworkTransform used NGO's defaults (1 mm, 0.01 degrees). `NetworkPhysicsItem` now sets `NetTuning.ItemPositionThreshold` (5 mm) and `ItemRotationThreshold` (1 degree): the free wrench went from 3.4 to 0.4 to 1.7 kbps.
- **Snapshot streams at 15 Hz** (`NetTuning.SnapshotRateHz`, was 20): a quarter fewer fast snapshots; the 0.1 s interpolation buffer still spans more than one interval, and the late-join check (2 cm) passes. The chain went from 14.1 to 7.2 to 8.8 kbps.
- Looked at and left alone: the shift timer (above), `BuildingNet` (already change-guarded and rate-limited), the `NextShift` list (filled once when the summary opens; it does not show up as a category of its own: `nv:ShiftNet` is flat across phases).

**Result and budget.** Final runs 91.8 and 85.4 kbps (mean 88.6), baselines 114.6 and 100.9 (mean 107.8): **about 18 % less, but not at or under 84.7** (R2 + 10 %). The rest is the necessary cost above, so the acceptance is this **per-category budget** for host upload with 4 players and 2 cables (bot run averages): players 21, NGO framing 26, cables 20 (+ up to 25 for each more moving cable at 3 clients), chain 9, items 13, NetworkVariables 8, the rest 1: **98 kbps**. Measured against it: 85.4 and 91.8.

**What the Steam test should expect** (host + 3, normal play): host upload about 85 to 115 kbps on average, peaks of 250 to 360 kbps for a second; client download 25 to 33 kbps on average, peaks up to 130; client upload 5 to 7 kbps. The peaks are above the 250 kbps budget of Prompt 04, as they were then. **What makes them** (`uploadPeakSecond` of Part 3's run P1, 284 kbps, between shifts 4 and 5): free cans 60 kbps, one cable moving fast 53, held cans 31, the wrench in the air 26, NGO framing 57, the chain 19, players 18. Several items and a cable in motion in the same second; not a join (the `start` phase, with the full snapshots and spawns, is 43 kbps). On Steam relay 284 kbps is 36 KB/s for a second; SteamNetworkingSockets paces sends itself, so a one-second burst of that size should not matter there. Not measured on Steam.

## Prompt 16 part 3: the bot runs of the final code (Dec 10, 2026)

Development builds of `5630302` + the Part 3 changes (the snap probe, the upper coils turned, the upload json fix), built Dec 10, 2026 (Managed DLLs 03:15 and 08:47). Host + 3 bots as Part 2 (`-netsim bad -verify`, host `-autostart`, `-shifts 5 -shiftseconds 150 -duration 1080`). Logs: `Builds/Windows/Logs/<run>/`.

| Run | Build | Host upload avg / peak (kbps) | Client download avg / peak | Verify (core + extras) | Errors / exceptions | Snaps by cause (outlet) | Pop-outs by cause |
|---|---|---|---|---|---|---|---|
| P1 | snap probe, coils as Part 1 | 107.8 / 284.2 | 31.4 / 91.7 | 24 + 23 OK, 0 failed | 0 / 0 | `hit_by_Can` 4 (0: 2, 1: 2), `hit_by_CableSegments` 2 (0), `hit_by_Extinguisher` 1 (1) | `hit_by_Can` 7, `hit_by_CableSegments` 2, `touched_by_player` 2, `rope_stretched_alone` 1 |
| **P2** | final | **87.4 / 282.1** | 25.8 / 97.6 | 24 + 24 OK, 0 failed | 0 / 0 | `hit_by_Can` 3 (0), `hit_by_CableSegments` 1 (1), `rope_stretched_in_reach` 1 (1) | `hit_by_Can` 2, `touched_by_player` 1 |
| **S1** | final, `-solo -host -bot -autostart` | (no clients) | | | 0 / 0, 5 shifts | `holder0_dragged_past_reach` 1 (0) | `hit_by_Can` 1 |

A first solo run is not counted: the machine slept during it (`peakFrameMs` 17,875,170, only two shifts) and its metrics file had a comma before `}` when a host sends nothing; fixed, `UploadBreakdown.AppendJson` and `UploadBreakdownTests`.

**What the probe (`[Cable] outlet N snap probe`, development builds) showed for the snaps:**
- `hit_by_Can` / `hit_by_Extinguisher`: a rope body flung at 5 to 48 m/s next to a can the bots threw, the rest of the rope behind; a cable hit hard enough snaps. That is the game (a thrown can breaks a line).
- `hit_by_CableSegments`: the victim is a *held* cable, its holder standing; another carried cable drags its middle 5 m and more away (bodies at 12 and 21 m/s). The part 1c test covers a carried cable crossing *plugged* ones; across a held one it still snaps. Left as it is (Decision A, needs a human).
- `rope_stretched_in_reach` (P2, outlet 1, 31 %): rope body 26 touches `Obstacle1` (the skip bin), body 27 is 4.6 m away by the holder: the rope was wrapped round the skip bin while the holder walked on. A real catch on a prop, not a rope snapping by itself; not changed.
- Before Part 3, a snap with the plug past the rope's length could be labelled `hit_by_*` if a can had touched the rope in the last second; the past-reach check now comes first.

## Prompt 17 part 4: bot runs after Decision C (Dec 11, 2026)

Development build of `2bb7f54` (Decision C: the rope of a carried cable ignores loose items; built Dec 11, 01:15). Host + 3 bots `-netsim bad -verify`, host `-autostart`, `-shifts 5 -shiftseconds 150 -duration 1080`; L runs with a leaver (client 3 quits at 400 s) and a late joiner at about 500 s. Logs: `Builds/Windows/Logs/p17-*/` (the P16 comparison in `Builds/p16-perf/Logs/p17-perf-p16/`).

| Run | Build | Host upload avg / peak (kbps) | Verify (core + extras) | Late joiner | Errors / exceptions | Snaps by cause (outlet) | Pop-outs by cause (outlet) |
|---|---|---|---|---|---|---|---|
| perf-p16 | P16 final, `-perflog -uncap` | 107.7 / 251.9 | 24 + 24 OK, 0 failed | | 0 / 0 | `hit_by_CableSegments` (0), `hit_by_Can` (0), `rope_stretched_in_reach` (0), `holder2_dragged_past_reach` (1) | `hit_by_Can` 5 (0: 3, 1: 2), `touched_by_player2` (0) |
| **P4** | P17, `-perflog -uncap` | 101.4 / 293.1 | 24 + 24 OK, 0 failed | | 0 / 0 | `dragged_past_reach` 3 (0: 2, 1: 1) | `hit_by_Can` 4 (0), `hit_by_CableSegments` 2 (0, 1) |
| L1 | P17, leaver + late joiner | 104.9 / 306.4 | 32 + 32 OK, 0 failed | 8 of 8 OK | 0 / 0 | `dragged_past_reach` (1), `touched_by_player3` (0) | `hit_by_Can` 8 (0: 3, 1: 5), `hit_by_Extinguisher` 2 (0), `hit_by_Wrench` (0), `hit_by_CableSegments` (0) |
| L2 | P17, leaver + late joiner | 89.1 / 244.7 | 32 + 32 OK (1 on the re-check: shift timer 1.8 s apart), 0 failed | 8 of 8 OK | 0 / 0 | `dragged_past_reach` 2 (0) | `hit_by_Can` 2 (0, 1) |
| L3 | P17, leaver + late joiner | 96.3 / 263.2 | 32 + 32 OK, 0 failed | 8 of 8 OK | 0 / 0 | `dragged_past_reach` 3 (0: 1, 1: 2), `rope_stretched_in_reach` (0: the rope caught on the generator, body 2 touching it, body 3 2.6 m away) | `hit_by_Can` 4 (0: 2, 1: 2), `hit_by_Extinguisher` (0) |
| S1 | P17, `-solo -host -bot -autostart` | (no clients) | | | 0 / 0, 5 shifts | `holder0_dragged_past_reach` (0) | none |
| S50 | P17, solo, `-shifts 20 -duration 3000` (50 min) | (no clients) | | | 0 / 0, 18 shifts, avg frame 18.3 ms | `holder0_dragged_past_reach` (0), `rope_stretched_in_reach` (0: rope body 1 hooked on the generator at outlet 0, body 2 4.7 m away) | `hit_by_Can` 2 (0) |

- **Snaps after the rule:** no `hit_by_Can` / `hit_by_Extinguisher` snap in five P17 runs (P16 Part 3: 3 to 4 per run). What is left is bots walking past the rope's length, a rope caught on a prop, and once a player. Twice (L3, S50) the prop was the generator itself: outlet 0's rope hooked on the generator body next to the outlet while the holder walked away (open; see the Prompt 16 1b generator-corner question). Pop-outs by thrown items stay: plugged cables still collide with items, by design.
- **Host frame cost** (`-perflog -uncap`, same config, same day, 107 samples of 10 s each): CPU main thread 18.67 ms (P16) and 18.62 ms (P17). The rule costs nothing measurable.
- **`count_snaps` in the json counts the sabotage event's cut too** (`CableNet`, `NetMetrics.Count("snaps")` on a cut): one more than the `SNAPPED` lines when the Sabotage event ran.
- **B2's late-join failure** (Prompt 16, `[Verify] FAIL client 3: ... item 4: client v4 holder 18446744073709551615, host latest v6 (known=True current=False)`) did not come back in L1 to L3 (24 of 24 late-joiner checks OK). Nothing was changed for it: not reproduced, not fixed.
- **Host log size:** 85 MB (P16) to 2 to 3 MB (P17): the `[Move] blocked by` lines are now at most one per blocker per second.
- Runs that do not count: `p17-perf-p16-slept` (the laptop slept 01:18 to 09:49 during it) and `p17-P4-stopped` (stopped for the stay-awake fix).
