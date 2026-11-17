# Missing assets (things only Mouhamad can get)

Updated 2026-11-15 (Prompt 10). Everything the game uses today is listed in `docs/ASSET_STATUS.md`; this file is the shopping
and recording list. Nothing here blocks the Beta 0.1 build: every missing asset has a placeholder made by our own scripts.

Downloads go to `C:\Dev\asset-downloads\<source>\` (outside the repo). Only the files actually used are copied into `Assets/`.

## 1. Kenney packs (CC0) to download by hand

Kenney's site refuses scripted downloads (HTTP 403), and that was not worked around. Open each page in a browser, press
**Download**, and put the zip in `C:\Dev\asset-downloads\kenney\`. Found there on 2026-11-15: only `kenney_impact-sounds.zip`.

| Pack | Page | Wanted by | What it replaces |
|---|---|---|---|
| Impact Sounds | https://kenney.nl/assets/impact-sounds | slice B (audio) | **present, used** (wrench, clunks, footsteps, glass) |
| Interface Sounds | https://kenney.nl/assets/interface-sounds | slice B | synthesised UI hover / click / back blips |
| UI Audio | https://kenney.nl/assets/ui-audio | slice B | same (pick the nicer of the two) |
| Sci-Fi Sounds | https://kenney.nl/assets/sci-fi-sounds | slice B | synthesised breaker buzz, sparks, cable sizzle |
| Music Jingles | https://kenney.nl/assets/music-jingles | slice B | synthesised shift start / end stingers, summary good / bad jingle, ka-ching |
| RPG Audio | https://kenney.nl/assets/rpg-audio | slice B | synthesised coin / payment, cloth and item handling |
| City Kit (Commercial) | https://kenney.nl/assets/city-kit-commercial | slice D (street) | optional: background buildings behind our own kit |
| City Kit (Roads) | https://kenney.nl/assets/city-kit-roads | slice D | optional: road pieces (ours are Blender-scripted) |
| Car Kit | https://kenney.nl/assets/car-kit | slice D | optional: nicer parked cars than our two boxy ones |
| Particle Pack | https://kenney.nl/assets/particle-pack | slice E (VFX) | script-generated smoke / spark / drip / glow sprites |
| Mini Characters | https://kenney.nl/assets/mini-characters-1 | slice F | optional: rigged crew bodies instead of our box-limb crew |

After downloading: tell Claude Code "the Kenney zips are in the folder" and the intake swaps the placeholders
(`docs/ASSET_STATUS.md` says which cue or sprite each one replaces).

## 2. Other sources that need a person

| Asset | Why it was skipped | Page | Wanted by |
|---|---|---|---|
| Quaternius characters + Universal Animation Library (CC0) | the download button is script-driven and leads to external storage; no plain direct link, so it was not fetched | https://quaternius.com/packs/universalanimationlibrary.html and https://quaternius.com/packs/ultimatemodularmen.html | slice F: replaces the Blender box-limb crew and its procedural animation |
| Mixamo animations | needs an Adobe login | https://www.mixamo.com | slice F: not needed if Quaternius is used |
| Freesound clips | needs a login for downloads | https://freesound.org | slice B: real generator recordings are better anyway (section 3) |

AI-generated models (Meshy, Hunyuan, Tripo) are not used in Beta 0.1: the policy is still open.

## 3. Recordings only Mouhamad can make

### 3.1 The generator (Beirut, a real neighborhood "motor")

Phone recording is fine (voice-memo app, WAV or M4A, held 1 to 2 m from the generator, out of the wind). Record 20 to 30 s of
each, say the name out loud at the start of each take:

| File name | What to record | Replaces |
|---|---|---|
| `gen_start_01.wav` (2 or 3 takes) | pull cord / starter, engine catching | synth `gen_start`, `gen_pull` |
| `gen_idle_loop.wav` | steady idle, at least 20 s with no talking | synth `gen_loop` |
| `gen_load_change.wav` | idle, then a big load switches on (the note drops), then off | the pitch-follows-load trick on the loop |
| `gen_sputter_01.wav` | engine coughing / nearly stalling (choke half closed) | synth `gen_sputter` |
| `gen_stop.wav` | engine switched off, spin-down | synth `gen_out_of_fuel` |
| `belt_squeal_01.wav` | a slipping fan belt (any car or generator) | synth `belt_squeal` |
| `breaker_click_01.wav` | a real breaker / changeover switch thrown, close mic | synth `breaker_click` |
| `street_night_bed.wav` | 60 s of the street at night during a cut: many generators far away, crickets, a far car | synth `amb_street`, `amb_blackout` |

Put them in `Assets/_Project/Audio/SFX/Recorded/` (any of `.wav`, `.ogg`), then run
`Power Cut Crew > Setup > Build Audio` (or the batch command in `Assets/_Project/Scripts/Audio/README.md`). A recorded file
whose name starts with a cue's clip prefix replaces the synthesised clips of that cue.

### 3.2 Neighbor voice lines (Lebanese dialect)

The voice system is built and plays generic mumble placeholders. Real lines drop in without code:

- Folder: `Assets/_Project/Audio/Voice/<mood>/` with `<mood>` one of `grumble`, `shout`, `thanks`, `payup`.
- File name: `<mood>_<nn>_<speaker>.wav`, for example `grumble_01_abukhalil.wav`, `shout_03_ummhassan.wav`.
- Format: mono, 44.1 or 48 kHz, 1 to 3 s each, no music, leave 0.1 s of silence at both ends. Loudness: speak at a normal
  "shouting from a balcony" level, do not clip.
- Then run `Power Cut Crew > Setup > Build Audio`: every file in a mood folder becomes one variation of that mood's cue and the
  placeholder mumbles of that mood are no longer used.
- 3 to 5 different voices is plenty (one per building is ideal: Abu Khalil, Umm Hassan, Hajj Salim, Madame Nada).

Twenty suggested lines (English is the meaning, record the Arabic; change the words freely, they should sound like your street):

| # | Mood | English | Arabic (Lebanese) |
|---|---|---|---|
| 1 | grumble | Where's the power, guys? | وين الكهربا يا شباب؟ |
| 2 | grumble | The fridge is melting again. | البراد رجع يدوّب. |
| 3 | grumble | Every day the same story. | كل يوم نفس القصة. |
| 4 | grumble | My series starts in five minutes! | المسلسل بيبلّش بعد خمس دقايق! |
| 5 | grumble | I can't see my own hand in here. | ما عم شوف إيدي من العتمة. |
| 6 | shout | Hey! Generator guy! Wake up! | يا صاحب الموتور! فيق! |
| 7 | shout | We paid for five amps, not five candles! | دفعنا حق خمسة أمبير، مش خمس شمعات! |
| 8 | shout | I'm calling the other generator! | رح إتصل بالموتور التاني! |
| 9 | shout | The elevator stopped with my mother inside! | الأسانسور وقف وإمي جوّاتو! |
| 10 | shout | Enough! Plug it back in! | بيكفّي! رجّعوا الشريط! |
| 11 | thanks | Bless your hands! | يسلمو إيديكن! |
| 12 | thanks | Finally! Light! | أخيراً! إجت الكهربا! |
| 13 | thanks | You're the best crew on the street. | إنتو أحلى شباب بالحي. |
| 14 | thanks | Coffee is on me, boys. | القهوة عليّي يا شباب. |
| 15 | thanks | The AC is alive! Thank you! | المكيّف اشتغل! مشكورين! |
| 16 | payup | Here's this month's money. | تفضّلوا مصاري هالشهر. |
| 17 | payup | Take it, you earned it. | خدوا، بتستاهلوا. |
| 18 | payup | Count it, it's all there. | عدّوهن، كاملين. |
| 19 | payup | Same price next month, right? | نفس السعر الشهر الجاي، مش هيك؟ |
| 20 | payup | I'll pay, but fix that noise! | بدفع، بس ظبّطوا هالصوت! |

## 4. Nice to have later (not blocking)

- A real music track or two (CC0 or commissioned). The beta ships two short synthesised loops marked `placeholder`.
- Photos of real Beirut shop signs and balconies as reference for the next art pass (reference only, never copied).
