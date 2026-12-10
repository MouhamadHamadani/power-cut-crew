# Beta 0.1 test plan

Everything in the game, with what should happen. Tick a box when it behaves as written; anything else is a bug (template and
severity guide at the end). The first page is the script for a tester's first ten minutes; the matrix after it is for whoever
tests the whole build. Build: the playtest zip from `BuildTools.PlaytestWindows` (`Builds/PowerCutCrew-playtest-<date>.zip`).
The version (bottom left of the main menu) must read **Version Beta 0.1** on every PC of a session.

## 0. The first 10 minutes (give this page to every tester)

1. Unzip the whole folder, run `PowerCutCrew.exe`. You are on the main menu. Press **Settings**, set the volumes you like, **Back**.
2. Alone: **Play solo**. With friends: see the README in the zip (Host (Steam), then join from the Steam friends list).
3. You stand in a street at night. Walk to the **clipboard** next to the yellow-lit generator and press **E**: the shift starts (3, 2, 1) and the lights of the street go out.
4. The generator is off. Look at its red pull handle and press **E** until it starts (it can take a few pulls).
5. A building's marker turns **red with a lightning bolt**: it wants power. Take a plug from a cable reel on the side of the generator (**E**), walk to that building's socket (the lamp on its wall) and press **E** to plug it in. Its windows light up.
6. Fuel runs low (the bar on the generator's panel): grab a red jerrycan, fill it at the blue drum (hold **E**), pour it in at the cap on top of the generator (hold **E**, stand close or you spill it).
7. Something breaks: read the marker over the generator (wrench, belt or lever) and press **H** if you are lost.
8. If something catches fire: the red bar at the top says so. The extinguisher hangs by the wooden crate; take it and **hold right click** at the fire.
9. Press **F8** every time something is funny. When the shift ends, read the summary; the host can open the **Upgrade shop**.
10. After five shifts you get the **run results**. Send your `Logs` folder and answer the five questions (`docs/PLAYTEST.md`).

## 1. Movement and interaction

- [ ] WASD walks (4 m/s), Shift sprints, Ctrl crouches, Space jumps; mouse looks; nothing makes you fall through the street.
- [ ] Looking at anything usable shows a prompt at the bottom of the screen (in the chosen language); out of reach (about 3 m) it disappears.
- [ ] Grab (E / left click) a can: it sits in your hands at once, both hands on it; others see it in your hands too.
- [ ] Q drops it at your feet; right click throws it; the drop lands where your hands were.
- [ ] You cannot take an item out of somebody else's hands.
- [ ] Your own arms: idle sway, reach forward when you look at something usable, hold the item, yank back on a pull of the cord.
- [ ] Other players: a crew body in their slot colour (four different builds / caps), walking with their speed, carrying with both arms up, pulling and hitting when they do.
- [ ] Name tags over other players keep a readable size near and far.

## 2. Generator

- [ ] Pull cord (E): the start chance grows with every failed pull; the 4th pull always starts it. A failed pull coughs smoke and shakes.
- [ ] Running: exhaust smoke, a low hum that rises with the load, the housing trembles a little.
- [ ] Panel: state, fuel bar, heat bar, load "x / 10 A", "Outlets 2 / 4".
- [ ] Fuel burns faster under load; at 0 it stops ("Out of fuel"), pour and pull again.
- [ ] Over the rated amps it heats; at 100 "Overheated", locked until it cools below 60; a warning beep above 85.
- [ ] The work lamp next to the generator is lit only while it runs.
- [ ] Upgrades (after buying): rating 15 / 25 A, tank 150 / 220, fan cools faster, more outlets open with a fresh cable on the reel.

## 3. Cables

- [ ] Take a plug from a reel; the cable follows you (12 m); dragging it past its reach snaps it (a crack, sparks); a fresh cable is on the reel 2 s later.
- [ ] Plug in at a socket within reach: click, a small spark, the building's lamp and windows light up.
- [ ] Unplug (E on the socket) into your hands.
- [ ] A pulled taut plugged cable pops out (a boing, sparks).
- [ ] Every tier: white 5 A thin, orange 10 A, black 20 A thick (plug and socket models match); the 10 A building on a white cable heats it.
- [ ] Heat stages: warm orange tint with a shimmer, glowing red at 70 (heat icon on the marker), smoke, sparks and sizzle at 90, melt at 100 (a pop, drips, the generator end drops, fresh cable 2 s later).
- [ ] Playable cables glow faintly and are never confused with the dead cables over the street.
- [ ] Cables never trip or block players (you walk through them).

## 4. Buildings

- [ ] Four buildings with their own colour, sign (English and Arabic text) and size; amps 5 / 5 / 5 / 10.
- [ ] Demand windows: a building asks (red bolt), goes quiet (grey moon) after a while; at most 3 ask at once (more in later shifts of a run).
- [ ] Spikes: "x1.5" badge for 20 s (the ACs come on).
- [ ] Happiness falls in the dark; at 0 the building is Angry (purple face), stops paying for the rest of the shift, its lights flicker.
- [ ] Payment: money rises while a requesting building has power; a coin pop and a ka-ching when it pays.
- [ ] Neighbors on balconies: lean out while waiting in the dark, wave when the power comes, shake a fist when Angry.
- [ ] Speech bubbles (Lebanese dialect in Arabic) on request, in the dark, on spikes, on Angry and on breakdowns.

## 5. Breakdowns

- [ ] Sputtering engine: black puffs, lights dip; hit the glowing spot with the wrench 3 times (a hit elsewhere clangs and bounces).
- [ ] Broken fan belt: squeal, grey smoke, the belt is gone from the housing, heat rises; take a belt from the crate, hold E at the slot for 2 s.
- [ ] Tripped breaker: bang, sparks and a blue arc, lever down, one outlet's lamp red; hold E on the lever 1.5 s; overloaded it falls back.
- [ ] A lost wrench is back on its hook after 30 s.
- [ ] Markers over the generator for each breakdown, with an edge arrow when off screen.

## 6. Spills, fire and the extinguisher (Proposed, Prompt 10)

- [ ] Pour standing more than about 2 m from the cap: part of the fuel lands on the ground (a dark puddle, a splash).
- [ ] Drop or throw a nearly full can hard: some fuel spills where it lands.
- [ ] A puddle dries up after 60 s.
- [ ] A spark next to a puddle (breaker bang, plug popping out, a melting cable) lights it: whoosh, flames, a flickering orange light, the red FIRE bar at the top of the HUD.
- [ ] A puddle within 1.2 m of a generator hotter than 90 catches fire by itself.
- [ ] Fire walks to touching puddles; a fire burns out after 20 s.
- [ ] Fire next to the generator heats it; buildings near a fire lose patience twice as fast.
- [ ] Walking into a fire slows you down (you stumble); nobody is ever hurt.
- [ ] The extinguisher hangs by the crate; hold right click to spray (white cloud and hiss); about 1.5 s of spray puts a fire out; 6 s of charge; Interact at the red hook refills it.
- [ ] A lost extinguisher returns to its hook after 30 s.

## 7. Shift events (Proposed, Prompt 10)

- [ ] Shift 1 of a run never has an event; later shifts have one at most, never the same as the shift before.
- [ ] Heatwave: banner and stinger; for 90 s every building draws 35 % more and the generator cools worse.
- [ ] Football final: for 60 s every building asks at once and loses patience twice as fast; if 90 % of that time had power, a bonus banner pays half again what the final earned.
- [ ] Rival crew: a neighbor shouts a warning, a few seconds later a plugged cable is cut (or the breaker trips).
- [ ] After the banner, a small chip shows the event while it lasts.

## 8. Shop and every upgrade

- [ ] Summary page: Upgrade shop (host), Another shift, Back to menu; clients see "Waiting for host".
- [ ] Shop: outlets 3 / 4, rating 15 / 25 A, tank, fan, each cable to black; prices, "can't afford", prerequisites (a cable after its outlet), maxed cards.
- [ ] A purchase shows for everybody at once (wallet and levels); a burst of sparks and a jingle; applies next shift.
- [ ] A client cannot buy.

## 9. Five-shift run and end screen (Proposed, Prompt 10)

- [ ] "Shift n/5" in the top left; shifts get harder (more demand, more buildings asking at once every second shift).
- [ ] After shift 5 the host has a "Run results" button; the end screen shows total money, average uptime, breakdowns fixed, cables melted, fires put out, best and worst shift (or the F8 moment in them).
- [ ] "Play again" starts a new run (wallet and upgrades stay for the session); "Back to menu" ends the session.

## 10. Solo

- [ ] Play solo: a local host, 2 buildings ask at once, half the breakdowns, cables melt slower. Is shift 1 winnable (50 % uptime, no Angry)? Write it down.
- [ ] A friend joining a solo session gets the normal street from the next shift.

## 11. Multiplayer: 2, 3, 4 players over Steam and LAN

- [ ] 2 players Steam  - [ ] 3 players Steam  - [ ] 4 players Steam
- [ ] 2 players LAN (Host (Local) / Join IP)  - [ ] 4 players LAN
- [ ] A 5th player gets "The game is full"; a different version gets "Your game version is different".
- [ ] Late join during a shift: the joiner sees the right time, money, buildings, cables, puddles and fires, breakdowns.
- [ ] Host leaves (Esc, Leave session, or the game is killed): everybody returns to the menu with "The host left the game".
- [ ] A client drops (Leave, killed, cable pulled): what they held drops in place after about 5 s, the others keep playing, they can rejoin.
- [ ] F1 shows RTT and kbps.

## 12. Pause and settings (every setting)

- [ ] Esc opens the pause menu; the game keeps running for everybody; Resume closes it.
- [ ] Master volume, Music, Sound effects (0 to 10), mouse sensitivity, invert Y, language, fullscreen, resolution, vsync: each changes at once and is remembered after a restart.
- [ ] The host sees the warning that leaving ends the session.

## 13. English and Arabic (every screen right to left)

- [ ] Main menu (title, buttons, version), Play panel, Settings, Credits.
- [ ] HUD strip, lobby hint, legend (nine rows), controls card, tips, prompts, markers, bubbles.
- [ ] Event banner and chip, fire warning, summary, shop, run results, pause menu, F8 toast.
- [ ] Shop signs in the street (Arabic on top), numbers in Arabic-Indic digits in Arabic.

## 14. Audio (audition every cue with F9 in a development build)

Every cue plays, is not too loud, and sounds like what it is. Placeholders are marked `placeholder` in the F9 list.

- [ ] Generator: GenPull, GenStart, GenStop, GenLoop (pitch follows the load), GenRattleLoop (hot), GenSputter, GenOverheatWarning, GenOutOfFuel
- [ ] Fuel: FuelPourLoop, TankCap, FuelSplash
- [ ] Items: ItemPickup, CanDrop, WrenchDrop, BeltDrop, PlugDrop
- [ ] Cables: PlugIn, PlugOut, PlugPopOut, CableSnap, CableSizzle, CableCreak, CableMeltPop
- [ ] Breakdowns: BreakdownCough, WrenchClang, WrenchHit, BreakdownFixed, BeltSqueal, BeltFit, BreakerBang, BreakerSpark, LeverUp, LeverDown, BreakerBuzzLoop, BeltSquealLoop
- [ ] Buildings and money: BuildingPowered, BuildingLostPower, Payment, UpgradeBought
- [ ] Shift: CountdownBeep, CountdownGo, ShiftStartStinger, ShiftEndStinger, SummaryGood, SummaryBad, EventStinger
- [ ] UI: UiHover, UiClick, UiBack, MomentBlip
- [ ] Players: FootstepConcrete, FootstepAsphalt, FootstepMetal, FootstepWood, FootstepDirt, Land, Bump (others' footsteps heard in 3D)
- [ ] Beds: AmbStreet, AmbBlackout, MusicCalm (menu and lobby), MusicTense (when half the street is dark); stingers and voices duck the music
- [ ] Neighbors: VoiceGrumble, VoiceShout, VoiceThanks, VoicePayUp (mumbles until real lines are recorded)
- [ ] Hazards: FireIgnite, FireLoop, ExtinguisherLoop

## 15. Visuals

- [ ] Lobby: the mains are on, every window and street lamp lit, warm picture.
- [ ] Blackout: the street goes dark and cool in about 1.5 s; background windows go dark except a few with their own generator.
- [ ] A powered building: windows, sign and its street lamp lit, the picture warms up as more buildings get power.
- [ ] Sputter: the powered buildings blink with the coughs; Angry buildings flicker.
- [ ] The overhead cable spaghetti, the minaret on the skyline, parked cars, poles, laundry on balconies.
- [ ] Nothing pops in or flickers by itself; the markers, bubbles and legend are readable against the street.

## 16. Performance

Run with `-perflog` (fps lines every 10 s in `Logs/perf-*.txt`). Note the GPU and the resolution.

| PC | Start of shift (avg / 1 % low) | Mid shift | End of shift |
|---|---|---|---|
| PC A | | | |
| PC B | | | |

- [ ] 60 fps or more on an RTX 4060 class PC at 1080p; note it if an integrated GPU stays below 30.

## 17. 30-minute soak

- [ ] Host + 3 players (or bots), a full run of 5 shifts of 10 minutes each without restarting: no growing lag, no growing memory (Task Manager at the start and the end), 0 errors in `Player.log`.

## 18. Regression checklist: the five Beta 0.1 bugs (Prompt 11)

Play in the Editor and in the playtest build, solo on Street_01, once in English and once in Arabic.

| # | Bug | Do | Must see |
|---|---|---|---|
| 1 | Orange ribbon in the street | Pour a can at the tank, then pour standing 3 m away; drop a pouring can; leave to the menu while pouring and start a new game; spill and light a fire (`-spill`) | The stream runs from the can's spout into the tank cap or down to the ground, with a small splash where it lands, and stops the moment the pouring stops. Nothing stays standing where a can was. A fire is a low, wide patch on its puddle with a flickering orange light, never a thin column. With `-vfxlog`, no `[Vfx] stopped an orphaned` line in normal play (one such line means an owner vanished; say what you did) |
| 2 | Persian digits in Arabic | Switch to Arabic; look at the building markers, the generator panel, the HUD strip, the summary, the shop and the controls card | Every number uses Arabic-Indic digits (٠١٢٣٤٥٦٧٨٩: 4 is ٤, 5 is ٥, 6 is ٦), never ۴ ۵ ۶; words end with the Arabic ي, not the Persian ی |
| 3 | Nothing could be bought | Earn money in a shift; on the summary press Shop (or just Enter: it has the focus and glows when you can afford something); click a card | The wallet drops and the level goes up at once; the log shows `[UI] shop opened`, `[UI] buy clicked <id>` and `[Upgrades] bought`. A card you cannot buy says why: "Need N $ more", "Locked: buy outlet N first", "Maxed"; a client's cards say "Only the host can buy" |
| 4 | Crew bodies assembled wrong | Play with a friend (or `-client 127.0.0.1 -bot`); look at them standing, walking, carrying, pulling the cord, hitting with the wrench | Head on top, arms hanging at the sides (forward when carrying), feet under the body, legs swinging from the hips |
| 5 | Half neighbors stuck to buildings | Look at each of the four buildings from the generator and from close, lit and in the blackout | Whole people (legs and shoes) standing on a roof behind the parapet or on a balcony slab; none in a wall, none floating, none without legs; they lean, wave when the power comes and shake a fist when Angry |

## 19. Regression checklist: the orange ribbon, for real (Prompt 12)

Play solo on Street_01, at night and with the street lit. F10 (development build) shows the effects census: every live loop and line with its owner, width and material.

| # | Do | Must see |
|---|---|---|
| 1 | Carry a full can around without pouring; bump it into the generator, drop it from chest height | No stream at all. The census shows no `PourStream` line |
| 2 | Hold E at the tank cap from 0.5 m, 2 m and 6 m | The can tips over (about 100 degrees) and a thin (2-3 cm) amber stream runs from the spout into the cap (close) or arcs to the ground (far, part of it spills) with a small splash. No saw teeth, no flicker, no orange band across the street |
| 3 | Let go of E | The can tips back and the stream is gone within a fifth of a second |
| 4 | Drop a can while pouring; leave to the menu while pouring | The stream stops at once; nothing stays standing where the can was |
| 5 | `-spill`: let the spark light the puddle | The fire is a low patch on the puddle, never a ribbon |

## 20. Menu checklist (Prompt 12)

Each screen in English and in Arabic, with the mouse, the keyboard (arrows, Enter, Esc) and a gamepad (stick / d-pad, South, East).

| Screen | Must see |
|---|---|
| Title | The street lives behind the menu (the motor trembles and smokes, neighbors move, the mains come and go); the logo sways, its bulb pulses and flickers now and then; the button column is on the right in English and on the left in Arabic, the logo opposite; the focused button shows the bulb beside it and its icon sits at the start of the reading direction |
| Play | Play solo / Host / Join / Steam work as before (no networking change); the camera moves to the crew |
| Settings | The camera orbits the motor; sliders move with the arrows and show Arabic digits in Arabic (and fill right to left); toggles flip with Enter; language and resolution cycle; Reduce motion stops the logo, the camera moves and the header wobble |
| Credits | Scrolls by itself, the wheel takes over; Back returns |
| Any | Esc or gamepad East goes back one screen; no text smaller than the controls card; every Arabic word is in one weight (no thin letters mid-word) |
| Pause (in a game) | Same look; Resume / Settings / Leave session |
| Start a game | The menu street unloads before the session starts; no error in the log |
| Back to the menu (regression: no cursor after leaving) | Play solo; leave three ways: Pause > Leave session, from the shift summary (Pause > Leave while the summary shows), and as a client when the host quits. Each time the menu shows a free, visible cursor and Play, Settings and Credits take a mouse click at once (`ReturnToMenuCursorTests`) |

## 21. Beta 0.2 checklist (Prompt 13 / 14: what is built and was looked at)

The version reads **Beta 0.2**. Each row is for `en` and `ar` unless it says otherwise.

- [ ] **Hold styles:** a wrench, an extinguisher and a carried jerrycan are in the holder's right hand for everybody (another player's right arm reaches for it); a can that pours is held with both hands.
- [ ] **Look pitch:** looking up and down moves your hands (and the item) in part, with a small lag; the arms never go into the floor looking straight down; other players see your head tilt.
- [ ] **Clipboard:** stands straight or leans slightly back; its paper faces you from 1, 2 and 3 m.
- [ ] **Markers over the generator panel:** an Angry building's marker fades where it would cover the generator's "0 / 10 A" text.
- [ ] **Angry cooldown:** an Angry building shows a number of seconds in its marker, does not ask or pay for about 25 s, then says a line ("OK, fine, give me power...") and asks again.
- [ ] **Pacing:** with nothing wrong for 35 s (shift 1) or 22 s (later) one small problem appears (a demand bump, a small leak, an early request or an early breakdown). `-pacing off` stops it.
- [ ] **Flashlight:** F (gamepad Y) switches it on and off; a battery icon (four segments) bottom left; it flickers when low; after it dies it cannot be switched on for 3 s; it is off while both hands are busy (a hint says so) and comes back when they are free; other players see your left arm raised and a beam.
- [ ] **Tutorial (first shift ever, humans only):** one instruction at a time at the bottom (start the shift, flashlight, walk to the generator, pour, pull the cord, take a plug, plug in, watch); it moves on by itself, T (gamepad Select) skips it; one-time tips for a sputter, a belt, the breaker, spilled fuel and fire, an Angry building, a hot cable and the shop. The first shift is gentler (buildings lose patience 1.6 times slower).
- [ ] `-tutorial` forces the tutorial on, `-notutorial` off; bot and batch runs have it off.

What Prompt 15 proved for the rows above (screenshots in `docs/screenshots/prompt15/`, opened and looked at): hold styles in first person and from a second player (`p15_hold_*`), look pitch up 60 / level / down 60 / down 80 with nothing, the wrench and a can (`p15_pitch_*`), the clipboard at 1, 2 and 3 m (`p15_clipboard_*`), the marker fade (`p15_marker_before/after_*`), the flashlight states (`p15light_*`), every tutorial step and the sputter and Angry tips (`tut_*`), `en` and `ar`. They stay unticked: the lag, the flicker, the keys, the timing and a friend's view **need a human**.

### Growing street (Prompt 15 part 2)

- [x] Street_01 has 7 slots, Street_Greybox 4; a vacant slot is dark, has no marker and a closed socket cover (screenshots `p15_street_4_*`, `p15_street_7_*`, `p15_vacant_slot_*`).
- [x] The shift sizes are 4, 5, 6, 6, 7 buildings; newcomers are 5 A or 10 A, at most one new 10 A a shift; demand +4 % a shift, compounding (`GrowingStreetTests.TheShippedNumbers_AreTheBriefs`, `TheNextShiftRoll_...`).
- [x] Vacant slots and the next-shift list reach every client and a late joiner (`NetIntegrationTests.GrowingStreet_VacantSlotsAndTheNextShift_ReachEveryPeer_AndALateJoiner`).
- [x] One cable plugs into every socket, unplugs and moves on; a covered socket refuses it (`NetIntegrationTests.OneCable_PlugsIntoEverySocket_...`); a new slot's cable settles (`CableSettleTests.AGrowingSlotsCable_SettlesAndStaysPlugged`).
- [x] The Next shift panel, the new-building banner and the `+4 %` marker chip, `en` and `ar` (screenshots `p15_next_shift_*`, `p15_newbuilding_banner_*`, `p15_marker_chip_*`).
- [ ] A five-shift run with friends: the street grows each shift and the new building is easy to find. **Needs a human.**

### How to Play (Prompt 15 part 3)

- [x] How to Play opens from the main menu and the pause menu; Previous / Next go through all seven pages; Back returns one screen; Replay tutorial clears the tutorial flag (`UiHowToPlayTests`).
- [x] Every page has its title, body and callouts in `en` and `ar`; seven 1280x720 pictures with no text in them; callouts inside the picture (`HowToPlayStringsTests`).
- [x] Every page in `en` and `ar`, the Arabic layout mirrored (screenshots `howto_page1..7_en/ar`).
- [ ] Gamepad: the pages with the D-pad and A, East goes back one screen. **Needs a human.**
- [ ] Replay tutorial from the pause menu during a shift: the tutorial starts again on the next shift. **Needs a human.**

Fixed in Prompt 15: Arabic **ر** was missing in the built game (رجوع showed as "جوع"); Arabic text no longer uses the font's kerning (`RtlKerningTests`, screenshots `menu_ar`, `menusettings_ar`).

### Cables (Prompt 16)

- [x] Every outlet (2 and 4 open) to every socket in reach in `Street_01`: plug in, unplug, walk back, no snap (`StreetCableTests.EveryOutlet_ToEverySocketInReach_PlugsUnplugsAndComesBack_WithoutASnap`).
- [ ] The same by hand: take each outlet's plug, walk it to the far sockets (5, 6) and back, at walking and sprinting speed. Does any cable snap without a reason you can see? **Needs a human.**
- [x] The plug of every outlet, taken from in front of, behind and beside the generator and in front of its own outlet, reaches the hand within 1 s and stays within 10 cm (`StreetCableTests.ThePlugOfEveryOutlet_TakenFromAnySide_...`; picture `docs/screenshots/prompt16/plug_front_of_outlet0.png`).
- [ ] By hand, standing right in front of the generator: does the plug ever hang on the generator's corner? **Needs a human.**
- [x] A fourth cable carried across three plugged ones does not snap, 36 paths at 2.5 to 6.5 m/s (`StreetCableTests.ACarriedCable_CrossingThreePluggedOnes_NeverSnaps`).
- [ ] Carry cables across each other, also across a cable a friend is holding: is the catching funny or annoying, and can you always free a caught cable by walking back? (Decision A: the tangling stays.) **Needs a human.**

## Known issues (Prompt 12)

- A **killed** client process makes Unity Transport drop every connection on the host on one PC (Prompt 10, older than Beta 0.1); a client that leaves normally is fine. Check across two PCs.
- Unity Personal keeps "Made with Unity" on the splash; our logo is shown with it on the night-blue background.
- The settings panel sits on a translucent scrim, not a real blur.
- The HUD keeps its Prompt 06 look (the restyle was a stretch goal).
- The bots play weakly on the dressed street (low uptime); they still exercise every system.

## Bug report template

```
What happened:
What I expected:
Where (which building / generator / menu):
Shift number and shift clock (top of the screen):
Session id (file name of Logs/session-*.json or moments-*.txt):
F8 pressed right after it? (yes / no)
Players and connection (solo / LAN / Steam, how many):
Screenshot or clip:
How often (once / sometimes / always), steps to get it again:
```

## Severity guide

| Severity | Meaning | Examples |
|---|---|---|
| S1 blocker | the session cannot go on | crash, cannot join, everybody stuck in a menu, a shift that never ends |
| S2 major | a feature does not work, or the game is unfair | a plug that cannot be taken, a fire that cannot be put out, money lost, a client seeing a different street |
| S3 minor | works, but wrong or confusing | a wrong sound, a marker in the wrong place, untranslated text, a bad RTL line |
| S4 polish | looks or feels off | a model clipping, a too-loud cue, a typo |
