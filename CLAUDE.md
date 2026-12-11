# Power Cut Crew (شباب الموتور)

1–4 player online co-op physics game about running a neighborhood electricity generator during blackouts. Players
fuel the generator, run physics-rope cables to buildings, keep it from overheating and fix funny breakdowns while
neighbors complain. Free tools only (Unity Personal, OSS packages, OFL fonts); see `docs/THIRD_PARTY.md`.
Design knowledge base: `docs/DESIGN.md`. Networking details and the two-PC Steam test: `docs/NETWORKING.md`.

## Unity

- Version: **6000.3.26f1** (Unity 6.3 LTS), URP 3D, Windows x64, Mono, .NET Standard 2.1.
- Editor: `C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe`
- A Unity process locks the project. Batchmode needs the Editor closed; with an Editor open, drive it via
  `unity command ...` (com.unity.pipeline) instead.
- Run Unity from PowerShell with `Start-Process -Wait -PassThru` (a bare `&` returns before Unity finishes).
- NGO's own tests are enabled (`testables`) for its integration helpers, so always pass `-testFilter PowerCutCrew` (without it PlayMode runs thousands of NGO tests and looks hung).
- Net integration tests: `NetIntegrationTests` (host + 2 clients; the shift tests loosen `CableTuning` pop-out / snap stretch, because client body copies stretch the host rope in one process) and `CableSettleTests` (host only). In one process all network managers share one physics world, so client copies of bodies
  disturb host physics: tests of physics settling must be host-only. Test players only supply poses (disable `PlayerController` and push colliders).
- The cable soak (`StreetCableTests.Soak_CrossingPaths_TenSeedsEach`, 360 crossing paths, about 55 min) is skipped unless the command line has `-soak`:
  `-testFilter StreetCableTests.Soak -soak`. A pose-only test player must move a held item at walking pace (`MoveHand`): a grab from afar moves it in one step and flings what it passes.

- Long runs (full PlayMode is about 62 min, bot runs 18 min): keep the laptop plugged in, the lid open, and run `tools/stay-awake.ps1 -ProcessId <Unity pid>` next to them (it holds
  `SetThreadExecutionState` with the system and display flags, so the screen stays on; it changes no power plan). This laptop has Modern Standby: with the system flag
  alone the idle display-off still put it in standby and later hibernated it (Prompt 17, 01:18 to 09:49). A sleep mid-run fails client tests with a destroyed `NetPlayer`
  (Prompt 16 run C was a sleep, not a bug): check `Get-WinEvent` Kernel-Power events (42, 107, 506) before chasing such a failure; a run that spans a sleep does not count.
- An interrupted test run leaves `Assets/InitTestScene<guid>.unity` (+ `.meta`): git ignores them; `tools/clean-test-leftovers.ps1` deletes them.

```powershell
$u = 'C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe'; $p = 'C:\Dev\power-cut-crew'
# compile check (grep log for "error CS" and "warning CS" from PowerCutCrew.*)
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-quit','-projectPath',$p,'-logFile','Logs\compile.log'
# EditMode tests / PlayMode tests (PlayMode runs fine with -nographics too)
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-projectPath',$p,'-runTests','-testPlatform','EditMode','-testFilter','PowerCutCrew','-testResults','Logs\editmode.xml','-logFile','Logs\editmode.log'
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-projectPath',$p,'-runTests','-testPlatform','PlayMode','-testFilter','PowerCutCrew','-testResults','Logs\playmode.xml','-logFile','Logs\playmode.log'
# with an Editor open on the project: unity recompile / unity command run_tests (async) / eval EditorApplication.delayCall for long setups
# Windows development build -> Builds/Windows/PowerCutCrew.exe (builds Addressables content, copies steam_appid.txt)
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-quit','-projectPath',$p,'-executeMethod','PowerCutCrew.Editor.BuildTools.WindowsDevelopment','-logFile','Logs\build.log'
# local multiplayer: host + 3 bot clients on one PC, bad network, 120 s (metrics in Builds\Windows\Logs\net-metrics-*.json)
$e = "$p\Builds\Windows\PowerCutCrew.exe"; $c = '-batchmode','-nographics','-bot','-netsim','bad','-duration','120'
Start-Process $e -ArgumentList ($c + '-host','-role','host','-seed','1')
1..3 | % { Start-Sleep 2; Start-Process $e -ArgumentList ($c + '-client','127.0.0.1','-role',"client$_",'-seed',"$_") }
# humans: run the exe without args, Play > Host (Local) on one PC, Play > Join (IP) on the other
```

## Structure

All our content is in `Assets/_Project/`; third-party assets live outside it. One asmdef per folder, root namespace =
assembly name. Every system references `PowerCutCrew.Core`; nothing references `UI` or `Net` unless it must; no cycles.

| Folder (`Scripts/`) | Assembly | Responsibility |
|---|---|---|
| Core | PowerCutCrew.Core | shared types, `TuningConfig`, `Interactable` + arbiter, generated `PlayerControls` |
| Generator | PowerCutCrew.Generator | `GeneratorModel` (pull cord, fuel burn, heat, overheat; plain C#), `PowerGrid`, `GeneratorNet`, panel, tank cap, pull cord |
| Cables | PowerCutCrew.Cables | host-only physics rope generator→socket, `CableModel` (grab / plug / snap / pop-out / respawn timers), `PlugRules`, sockets, reels, core-loop world + bots + verify hooks |
| Buildings | PowerCutCrew.Buildings | `BuildingModel` / `BuildingDirector` (plain C#: demand windows, subscription amps, spikes, happiness, Angry, payment), `BuildingNet` (NetworkVariables, marker, bubble; building i owns socket i) |
| Fuel | PowerCutCrew.Fuel | `FuelContainer` (plain C#), jerrycans, fuel drum (spills and fire: Hazards) |
| Breakdowns | PowerCutCrew.Breakdowns | `BreakdownModel` / `BreakdownDirector` (plain C#): sputtering engine (wrench on the sweet spot), broken fan belt (spare belt from the crate), tripped breaker (hold the lever); `BreakdownNet`, wrench, crate, slot, lever, bot, verify. Shift, Hazards, Characters, Audio, Vfx, Editor and tests reference it |
| Shift | PowerCutCrew.Shift | `ShiftModel` (Lobby, Countdown, Running, Summary; plain C#), `ShiftNet` (host-owned money, HUD, summary, "Another shift" resets the street), clipboard, bots, `ShiftVerify`, `ShiftShots` |
| Hazards | PowerCutCrew.Hazards | `HazardModel` (puddles, sparks, spread, burn-out; plain C#), `HazardNet` (puddles as a NetworkList, fire light, stumbling), `Extinguisher` + refill hook, `HazardBot`, `HazardTuning`. Shift, Audio, Vfx, Editor and tests reference it |
| Audio | PowerCutCrew.Audio | `AudioManager` (pooled voices, loops, mixer, ducking), `SoundCue` / `SoundLibrary`, `AudioDirector` (sounds from replicated state), F9 sound test. Only Menu, Editor and tests reference it |
| Vfx | PowerCutCrew.Vfx | pooled particle prefabs (`VfxManager`, 60 per effect / 600 live), `VfxDirector` from replicated state (the pour stream from `FuelCan.ShowsStream`), `VfxCensus` (F10) |
| Characters | PowerCutCrew.Characters | `CrewAvatar` (four crew bodies, procedural walk / carry / actions), `HandsRig` (first-person arms), `NeighborFigure` |
| Street | PowerCutCrew.Street | `StreetMood` (mains / blackout / powered grading, window and lamp power, 8-light budget), `OverheadCables` (catenary wires), `StreetTuning` |
| Economy | PowerCutCrew.Economy | `Wallet`, `UpgradeModel` (levels, prices, prerequisites; plain C#), `BotShopPolicy`, `UpgradeNet` (levels as one NetworkVariable, host-only purchases), `UpgradeTuning`. Generator, Cables and Fuel read the levels through `Core.IUpgradeLevels` / `UpgradeLevels.Current` and never reference Economy |
| Net | PowerCutCrew.Net | sessions, Steam lobbies, players, grabbable items, `SnapshotStream`, bots, metrics |
| UI | PowerCutCrew.UI | menus, HUD, Bootstrap, the UI kit (`UiTheme`, `Themed*`, `AnimatedLogo`, `RtlLayout`) |
| Menu | PowerCutCrew.Menu | the live street behind the main menu (`MenuBackdrop` scene): `MenuCameraDirector`, `MenuStreetLife`, `MenuCrew`. No network; only Editor and tests reference it |
| Localization | PowerCutCrew.Localization | language switching, RTL helpers (`LocalizedRtlText`) |
| Editor | PowerCutCrew.Editor | editor-only: `ProjectSetup`, `ContentSetup`, `NetFoundationSetup`, `CoreLoopSetup`, `BuildingsSetup` (+ `RunBeta`), `AudioSetup`, `ArtSetup`, `StreetSetup`, `VfxSetup`, `CharacterSetup`, `MenuSetup` (theme, menus, backdrop, branding), `AssetLedger`, `BuildTools` |

Other folders: `Config/` (tuning assets; `Config/Resources/` holds `NetTuning`, `PlayerTuning`, `GeneratorTuning`, `FuelTuning`, `CableTuning`, `BreakdownTuning`, `UpgradeTuning`, `HazardTuning`, `AudioTuning`, `StreetTuning`, `CharacterTuning`, `CoreLoopCatalog`, `BreakdownCatalog`, `HazardCatalog`, `SoundLibrary`, `VfxLibrary`), `Scenes/` (Bootstrap →
MainMenu (+ MenuBackdrop, additive) → Street_01; `Street_Greybox` stays, `-scene Street_Greybox`), `Prefabs/Net/`, `Prefabs/CoreLoop/`, `Art/`, `Audio/`, `Settings/{Rendering,Input,Localization}`, `Tests/{EditMode,PlayMode}`.

**Rules:** game rules live in plain C# classes; MonoBehaviours and network behaviours stay thin; every tunable number
lives in a `TuningConfig` ScriptableObject, never hard-coded.

## Networking

Netcode for GameObjects **2.13.3** + Unity Transport 2.7.4 (`Local`, UDP) and the community SteamNetworkingSockets
transport (`Steam`), Steamworks.NET. Host-authoritative P2P over Steam lobbies. Build networking in from the start.
- **Authority:** the host owns the world: items, generator, cables, fuel, fires, buildings, money. Clients send input
  and interaction *requests* (RPCs); the host validates (range, availability, arbitration) and executes.
- **Players:** own movement is owner-authoritative (owner `NetworkTransform`, interpolated for others). No client prediction.
- **Interaction:** anything interactive is an `Interactable` (Core). The owner raycasts, the HUD shows the localized
  prompt, the request RPC carries a `NetworkObjectReference`, the host calls `HostTryInteract`. Exclusive things use `InteractionArbiter`.
- **Held items:** the host owns the real item (kinematic follow of the holder's hold point). The **holder sees a local
  copy** attached to the hand (never trails the camera) and the networked item is hidden for them; on release the copy
  blends back (`NetTuning.HeldBlendSeconds`). Everyone else sees the networked item.
- **Held layer:** a held item lives on `NetworkPhysicsItem.HeldLayer` (Ignore Raycast) and no `PlayerController` collides with it (`excludeLayers`); it still collides with the world and cables, with one exception: **the rope of a cable somebody carries ignores every loose item** (cans, wrench, extinguisher, belts, held or not; Decision C, Prompt 17, `CableNet.SyncLooseItems`, switch `CableTuning.HeldRopeIgnoresLooseItems`). Plugged, loose and snapped ropes, and every plug, collide with items. Cable ropes ignore every player's `CharacterController` and push capsule (`CableNet.IgnorePlayer`): players walk through cables, the holder included. Any new ray that should see the world through a carried item must mask this layer out.
- **Release:** drop / throw / plug-in requests carry the holder's hand pose (+ velocity); the host trusts the pose within `NetTuning.ReleasePoseTolerance`
  (2.5 m, `ReleasePoseRule`) and teleports the item to it. The holder's copy keeps simulating as a ghost until the networked item catches up.
- **Hold interactions** (pour, fill the can): `Interactable.IsHold`; the owner sends begin / keep-alive (0.2 s) / end, the host's `HoldRegistry` ticks them.
- **Core loop:** generator (`GeneratorModel`, rated 10 A), fuel (`FuelContainer`), cables (`CableModel`, custom host-only rope), sockets (`PowerGrid`). Plain classes
  hold the rules and are unit-tested; `GeneratorNet`, `CableNet`, `PowerSocket`, `FuelCan` are thin NetworkBehaviours. Details and bandwidth: `docs/NETWORKING.md`.
- **Cable drawing:** one tube mesh per cable (`CableSpline` + `CableTubeMesh`, Catmull-Rom through the rope points, rebuilt every frame on every machine); the box segments are only colliders on the host.
  The Prompt 05 spline uses the same renderer. Rope numbers (damping, solver, friction, slack, settle limits) are in `CableTuning`; `docs/NETWORKING.md` explains why.
- **Many-body physics** (cable, chains) syncs through `SnapshotStream`, **not** per-object NetworkTransforms.
- Connection approval is `ConnectionRules` (full, version mismatch). Steam is only initialised when Steam mode is used.
- Launch args: `-host`, `-client <ip>`, `-steamhost`, `-steamclient <lobbyId>`, `-bot`, `-duration <s>`, `-netsim none|bad|awful`,
  `-seed <n>`, `-role <name>`, `-verify` (late-join assertion: core loop, shift state / time / money, every building's window, powered, happiness, Angry, bubble), `-autostart` (a bot starts the shift at the clipboard), `-yank` (the host bot fakes a pull on a plugged cable), `-cabletrace` (stretch after each plug-in), `-shifts <n>`, `-shiftseconds <s>`, `-upgrades off` (no shop), `-money <n>` (starting wallet of the first session), `-upgradelevels outlets=2,rating=1,cable0=2,cables=1,...` (levels bought; ids outlets rating tank fan cable0..cable3), `-botbuy off` (bots do not shop), `-newsession` (host quits to the menu and hosts again once something was bought), `-breakdowns off` (no breakdowns), `-breakdown sputter|belt|breaker -breakdownat <s>` (force one, again `s` s after each fix; the dice are off), `-holdforever`, `-holdplug`, `-snapbias`, `-botlog`, `-solo` (a local host with the solo preset; with `-host -bot` it is the scripted one-bot solo run), `-f8at <shift seconds>` (the bot presses F8 once, writes `Logs/moments-*.txt`),
  `-shotdir <dir> -shot playpanel|prompt|menu|menusettings|credits|coreloop|shift|breakdowns|upgrades|playtest|street|fixes|pour|p14|p14light|p15tut|growing|howto1..howto7|howtomenu` (doc screenshots; `-shotlang en|ar` for `p15tut`, `-shotitems <kinds>` retakes only those holds in `p14`), `-scene <name>` (load another street, e.g. `Street_Greybox`),
  `-event heatwave|football|sabotage` (force the shift's event, also on shift 1) and `-eventat <s>`, `-spill` (a puddle by the generator `-spillat <s>` into each shift and a spark on it), `-hazards off`,
  `-pacing off` (the pacing director measures the quiet stretches but triggers nothing; Beta 0.2), `-perflog` (fps, CPU main thread and GPU ms every 10 s in `Logs/perf-*.txt`) with `-uncap` (no 60 fps cap). `-vfxlog` (the live effect loops once a second). `-vfxcensus` (F10: every live effect loop and line, once a second), `-lobbywait <s>` (the shift bot waits that long in the lobby, default 4), `-nograb` (wander bots grab nothing), `-wrenchlog` (the host logs the wrench's pose), `-ribbonprobe` (screenshots while a pour stream is drawn), `-shot pour` (the pour at 0.5 / 2 / 6 m). F1 = debug overlay, F9 = sound test, F10 = effects census (dev builds).
- **Beta 0.1 (Prompt 10):** a run is 5 shifts (`ShiftTuning.Run*`), one event per shift from shift 2 (`ShiftEventDirector`), spills / fire / extinguisher (`HazardTuning`), the version is `Core.BuildInfo.Version`.
  Content is built by editor scripts from `tools/` (`tools/audio-synth`, `tools/blender`, `tools/vfx`): `AudioSetup`, `ArtSetup`, `StreetSetup`, `VfxSetup`, `CharacterSetup`, `BuildingsSetup.RunBeta`.
  Every audio, model and texture file must be in `docs/ASSET_STATUS.md` (`LedgerTests`).
- **Prompt 11 rules:** every RTL text has `farsi` off (`LocalizedRtlText.Farsi`; Arabic-Indic digits); body models are exported flat and assembled by `CharacterSetup.AssembleBody`; neighbors stand only on spots `NeighborSpots` accepts; an effect loop without an owner stops by itself (`VfxManager`).
- **Prompt 12 rules:** the pour stream shows only from the host's pour state (`Fuel.PourRule`); UI colours, fonts and sprites come from `Resources/UiTheme` (no colour in UI scripts); every motion respects `GameSettings.ReduceMotion`; `NetSession` unloads extra scenes (the menu backdrop) before a session starts; PlayMode tests that start the real game end with `TestScenes.Restore()` and sort after the `Net*` fixtures.
- `steam_appid.txt` (480) is copied for development builds only; release builds must not ship it.

## Arabic / localization

- All player-facing text goes through Localization (`UI` string table collection, locales `en` default, `ar`).
- Arabic text uses RTLTMPro (`RTLTextMeshPro` + `LocalizedRtlText`). Test RTL on every UI screen.
- MSA for UI; Lebanese dialect is allowed in neighbor lines.
- Fonts: Bowlby One (EN display), Lalezar (AR display), Noto Sans (EN body), Noto Sans Arabic (AR body). Dynamic TMP atlases.

## Design rules

Failure is funny, not frustrating. Every mechanic should be clip-worthy. Readable in 3 seconds.
Brand colors: background `#0F1630`, title `#FFC93C`, button text `#FFF4DC`.

## Git

`main`, Git LFS for binaries (see `.gitattributes`). Never commit Library, Builds, recordings, raw footage or asset-pack
archives. Keep the repo lean to stay inside the free GitHub LFS quota (10 GiB storage + 10 GiB/month bandwidth).

Unity rewrites the four `Art/Fonts/* SDF.asset` (dynamic TMP atlases, "Clear Dynamic Data On Build") and `addressables_content_state.bin` every time it opens or builds. After cloning run
`powershell -File tools/git-hide-unity-churn.ps1` (skip-worktree, keeps them out of `git status`); use `-Undo` to commit a deliberate change to one of them.

## Verification checklist (every change)

1. Compile with zero errors.
2. EditMode and PlayMode tests green (`-testFilter PowerCutCrew`).
3. No new warnings from our assemblies (`PowerCutCrew.*`).
4. UI changes: check English and Arabic. Network changes: a bot run (host + 3 clients, `bad`) with zero errors.
5. Zero-cost rule: no paid packages, no Unity Gaming Services/Cloud/Plastic; record new deps in `docs/THIRD_PARTY.md`.

- **Beta 0.2 (Prompts 13 and 14), what is in:** hold styles (`Core.HoldStyleTuning`: per item kind one-hand-right or two-hand, a pouring can is two-handed; `HandsRig`, `CrewAvatar` and the host's item follow all read it via `NetPlayer.HandPoint(style)`), look pitch replicated as one byte (`HandPitch`),
  clipboard leans back 8 degrees (a constant in `tools/blender/props.py`), `Core.ScreenAvoid` (markers fade over the generator panel), Angry cooldown (`BuildingTuning`), `PacingDirector` / `PacingTuning`, demand +4 % per shift (compounding),
  the flashlight (`Core.FlashlightModel` + `FlashlightTuning`, `Characters.PlayerFlashlight` added to every body by `CrewAvatar`, `NetPlayer.FlashlightOn` replicated, `Shift.FlashlightHud`, `StreetState` light budget via `FlashlightState.LightsOn`),
  the tutorial (`Shift.TutorialModel` + `TutorialTuning`, `Shift.TutorialController` replaces the old `TipLogic`), version `Beta 0.2`. Every `TuningConfig` type has an asset in `Config/Resources` (`Power Cut Crew > Setup > Tuning assets`; a test checks it; a missing one logs a warning).
  Prompt 15 built the rest of Beta 0.2: the growing street (part 2) and How to Play (part 3), below. Every `Scripts/*` folder has a `README.md` (what it owns, the main classes, what may reference it): update it with the code.
  Arabic text has no font features (`LocalizedRtlText.ApplyDirection`): RTLTMPro hands TMP reversed text, so kerning pairs hit the wrong letters (ر vanished in the player).
- **Prompt 15 part 3, How to Play:** `UI.HowToPlayPanel` (own canvas) from the main menu and the pause menu (Esc / gamepad East back one screen), seven pages from `UI.HowToPlayPages` (`Art/HowToPlay/HowToPlayPages.asset`: picture, title, body, callouts at normalized positions), the last page's Replay tutorial calls `TutorialController.Replay` through `HowToPlayPanel.ReplayHandler` (UI cannot reference Shift). Built by `MenuSetup` (`MenuSetup.HowToPlay.cs`: strings, callout positions, prefab).
  The pictures have no text in them: retake with `-host -shot howtoN -shotdir <dir> -notutorial -breakdowns off -shiftseconds 300 -screen-width 1280 -screen-height 720 -screen-fullscreen 0` (N = 1..7; howto6 without `-breakdowns off`, with `-breakdown sputter -breakdownat 9999`; howto7 with `-upgradelevels outlets=2,cable0=3,cable1=3,cable2=3,cable3=3`), copy them to `Art/HowToPlay/`, set the callouts from the `[HowTo] callout` log lines, run `MenuSetup.Run` and revert the `MenuBackdrop` scene and profile churn. `-shot howtomenu` shoots every page in en and ar.
- **Prompt 15 part 2, the growing street:** Street_01 has 7 building slots (sockets 4..6 added by `StreetSetup.AddGrowingSlots` after everything seeded, so the first four never move; `Street_Greybox` keeps 4). `ShiftNet` rolls `Shift.BuildingSchedule` once per run and calls `BuildingNet.HostSetup(active, amps, demand)` (replicated `Active`, amps, demand factor, `+4 %` chip; a vacant slot covers its socket, `PowerSocket.Closed`, which refuses plugs and bots).
  Slots are switched, never spawned. The next shift is the `ShiftNet.NextShift` `NetworkList<NextShiftRow>` (amps in tenths), filled when the summary opens; `GrowthHud` shows the panel and the banner. Setup: `BuildingsSetup.RunGrowingStreet`. Screenshots: `-shot growing`.
  New launch args: `-tutorial` / `-notutorial`, `-pacing off`, `-botlights` (bots switch the flashlight on, perf runs), `-pitchcycle` (the look pitch sweeps, doc screenshots), `-shot p14` and `-shot p14light` (doc screenshots of Prompt 14; `-shot p14` with one `-bot -holdforever -pitchcycle` client).
  Unity batch runs need the Editor closed. Font SDF assets under `Art/Fonts` change every time Unity opens the project (dynamic atlases are rewritten): do not commit them.
