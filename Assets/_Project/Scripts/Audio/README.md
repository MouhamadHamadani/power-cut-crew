# PowerCutCrew.Audio

Sound on every machine, never networked: each machine plays its own sounds from the state it already has. Only `Menu` (the backdrop's sounds), `Editor` and the tests reference this assembly; it starts itself (`AudioManager.Create`, before the first scene).

- `AudioManager`: a pool of `AudioTuning.MaxVoices` (24) one-shot sources behind a `VoiceLimiter` (a cue cannot repeat inside its minimum interval; when all voices are busy the one that ends soonest is taken over), one fading source per loop, the mixer volumes and the ducking (stingers and voice lines push the music down 6 dB).
- `SoundCue` (clips, no-immediate-repeat pick through `ClipPicker`, volume / pitch jitter, bus, 2D / 3D, loop, ducks) and one `SoundLibrary` (`Config/Resources/SoundLibrary.asset`: `SoundId` to cue, the mixer and its five groups). `AudioTuning` (`Config/Resources`) has every number.
- `AudioDirector`: turns game state into sounds. Events raised by the thin network behaviours on every machine (`BreakdownNet.Sound`, `CableNet.Sound`, `GeneratorNet.StateChanged / Pulled`, `PowerSocket.PoweredChanged`, `BuildingNet.BecameAngry / BubbleShown / RequestPaid`, `ShiftNet.StateChanged / CountdownTick / MoneyEarned`, `UpgradeNet.Upgraded`, `NetworkPhysicsItem.HeldChanged`, `MomentRecorder.MarkedMoment`) plus what it reads each frame: the generator loop (pitch and volume follow load / rating, a rattle above heat 60, dips while the engine sputters, a warning beep above heat 85), fuel flowing (`FuelCan.Pouring / Filling`), the breaker buzz and belt squeal loops, the street and blackout beds, calm / tense music (tense when half of the buildings that want power are dark), and footsteps of every player from their replicated position (surface from `Core.SurfaceTag`, concrete without one).
- `CueMap`: which cue each `BreakdownSound`, `CableSound`, surface, voice mood and dropped item plays. `AudioTests` fails when an enum value has no cue with clips.
- Neighbor voices: four moods (grumble, shout, thanks, pay-up) wired to the building events, mumble placeholders until real lines are dropped in (see `docs/MISSING_ASSETS.md`).
- `UiButtonSounds` is added to every UI button (a scan once a second): hover, click, back.
- **F9** (development builds): `SoundTestOverlay`, plays any cue and shows the last sounds with cue, clip, voice and source. Nobody has listened to the placeholders: audition them here.

## Content

`Editor/AudioSetup.Run` (menu **Power Cut Crew > Setup > Build Audio**, re-runnable) builds the mixer, the cues and the library from the clips on disk:

```powershell
python tools/audio-synth/synth.py     # regenerate the placeholders (Audio/SFX/Synth, Music, Ambience, Voice/Placeholder)
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-quit','-projectPath',$p,'-executeMethod','PowerCutCrew.Editor.AudioSetup.Run','-logFile','Logs\audio.log'
```

- `Audio/SFX/Kenney`: the 52 Kenney impact sounds in use (copied from `C:\Dev\asset-downloads\kenney\impact-sounds` when it is there).
- `Audio/SFX/Recorded`: a recording whose file name starts with a cue's prefix (`gen_idle_loop`, `gen_start`, `gen_sputter`, `gen_stop`, `belt_squeal`, `breaker_click`, `street_night_bed`) replaces the synthesised clips of that cue.
- `Audio/Voice/<mood>`: real voice lines; any file there replaces that mood's mumbles.
- The mixer asset is made through Unity's internal `AudioMixerController` (there is no public API to create one); without a mixer the bus volumes are applied on the sources.
