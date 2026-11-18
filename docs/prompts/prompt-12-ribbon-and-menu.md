# Prompt 12: the orange ribbon (still there) + the game's look: logo-based UI and a live main menu

Branch: `feature/ribbon-and-menu` from `main`. Read `CLAUDE.md`, `docs/DESIGN.md` (section "Name and brand") and `docs/BETA_TEST_PLAN.md`.
Same working rules as Prompts 10 and 11: free tools only, CC0 / OFL assets only (add every new asset to `docs/THIRD_PARTY.md`), host-authoritative,
plain-C# rules, tunables in ScriptableObjects, `en` + `ar` strings (RTLTMPro with `farsi = false`, Arabic-Indic digits), no push, merge into `main` with
`--no-ff` when green, one commit per slice, failing test first where a test can catch the bug. Ask Mouhamad to close the Editor before batchmode runs.
Look at every screenshot you make (Read the PNG) before you say a visual thing works.

Context: Mouhamad tested after Prompt 11. The motor update works great and the neighbors are good (do not touch them). He could not test the crew bodies (he plays
solo). The orange ribbon is **still there**, and he now also sees it next to a fuel can. He wants the whole game to follow the logo, a main menu whose background
is a live view from inside the game, and a settings page whose background is the motor.

## Slice A: the orange ribbon (bug 1 again, fix it for real)

Evidence: `docs/screenshots/fixes/ribbon_street_nov18.png` and `ribbon_can_nov18.png` (Read both). Facts from them:
- a vertical, nearly opaque orange strip with **serrated edges**, always facing the camera, top to bottom of the screen in the first shot;
- in the second shot it hangs right next to a red jerrycan, from the can's top down to the ground, as tall as the can;
- no puddle, no fire warning, no glow on the street; the angry neighbor icon in the first shot only says power is out.

What I found in `Scripts/Vfx/VfxDirector.cs` (a diagnosis from reading code, not a proof): since Prompt 11 the fuel pour is a `LineRenderer` ("PourStream", 6 points, width
0.03 to 0.016 m) built in `Stream()`, and it **borrows the particle material of `PourStreamLoop`** (additive sprite material) and adds `Mathf.Sin(Time.time * 37f + i) * 0.004f` jitter to
every point. Together that gives a stretched sprite with a saw-tooth outline, which matches the screenshots. Two things can be wrong, check both:
1. **How it is drawn**: wrong material (particle sprite stretched along the line), wrong width on screen (perspective makes a 3 cm line look 15 cm wide when the camera is close),
   jitter, the line not ending at the spout, `alignment`, texture mode.
2. **When it is drawn**: `can.Pouring` may be true when nobody is pouring on purpose (while a can is carried, held at head height, resting tilted, thrown, or right after a pour), so a
   stream falls from wherever the can is. A stream from a can held at chest height down to the floor would be the tall ribbon in the first shot.
   Also check `FillDripLoop` and any `FireLoop` / `PourStreamLoop` particle loop that outlives its can.

Do:
1. Reproduce first. Add a dev-only effects census (F10 toggles an on-screen list and a log line each second): every live `VfxId` loop, every `LineRenderer`/`TrailRenderer`/`ParticleSystem`
   in the scene that is playing, with owner, world position, age. Reproduce by pouring for real (can over the tank, can away from the tank, can in the air, can carried, can dropped mid-pour),
   in the Editor and in a built player, and screenshot the ribbon with the census on so the owner is named. Report what it really was.
2. Fix the cause(s). A can shows a stream **only** while it is genuinely pouring: tilted past the pour angle, has fuel, and is held by a player or over the tank. Put that rule in one plain-C#
   function with tests (EditMode) for each case above. A stream never exists without its can; despawn, drop, pick-up and scene change all end it (test with a pooled can).
3. Make the stream look like fuel, not a ribbon: an unlit, alpha-blended material of its own (not the particle material), smooth path (no jitter above 1 mm), 2 to 3 cm wide in
   **world** space at any distance (clamp so it is never wider than 5 cm or thinner than 1.5 cm on screen at 1 to 10 m), amber fuel colour with a slightly darker core and a moving highlight,
   a short arc from the spout, a thin neck near the spout, a small splash and a few drips where it lands, a short glug sound already exists (reuse it).
4. Test: a PlayMode test that pours over the tank and away from it, samples the line's world width and length every frame, and asserts width <= 5 cm, length <= distance from spout to landing + 10 cm,
   and that no stream is enabled when no can is pouring. Take close (0.5 m), mid (2 m) and far (6 m) screenshots of the pour, night and lit, and look at them.
5. Fire is separate: keep Prompt 11's patch fire, but check once with a real fire that it still looks right, and that the pour and the fire never share a material.

## Slice B: one look for the whole game (UI kit from the logo)

The logo is in `docs/brand/source/logo-main.dc.html` and `logo-icon.dc.html` (HTML + SVG paths and CSS text, Read them; the copy of the live design is in DESIGN.md).
Colours: night blue `#0F1630`, lamp yellow `#FFC93C` (alternates `#FFB020`, `#F5E663`), extrude orange `#C2661A`, cream `#FFF4DC`, cable black `#05070F`, spark red `#FF4D3D`,
plus the logo's greys `#1C2547`, `#3A4366`, `#C9CEDD`, bulb shade `#B3700E`. Fonts: Bowlby One (English headings), Lalezar (Arabic headings), Noto Sans / Noto Sans Arabic for body text (already in the project).
The look: chunky, slightly wobbly letters (each letter rotated -6 to +6 deg and nudged up or down), a **hard extruded shadow** under letters and buttons (an orange or black copy offset straight down, no blur),
the **tangled cable** as the signature motif (cables as borders and dividers, a plug as the "Play" icon, a bulb as the focus marker, a snapped sparking end as the "Quit"/danger accent).

Do:
1. Render the real logo to PNGs with a script (`tools/brand/make_logo.py`, Pillow with the project's Bowlby One and Lalezar TTFs, and `cairosvg` or hand-drawn Pillow paths for the cables, bulb and plug;
   pip is allowed, say if something is blocked): `Assets/_Project/Art/Brand/logo_main.png` (transparent, 2048 px wide, both the English lockup and the Arabic line under it, as in the source),
   `logo_icon.png` (512, rounded square), `logo_icon_small.png` (64 and 32 px versions, check the knot still reads), plus the cable swag and bulb as separate sprites so Unity can animate them.
   Read the PNGs; they must match the source design. Do not change the logo's design; if the HTML cannot be reproduced exactly, say what differs.
2. A `UiTheme` ScriptableObject (`Config/`): colours, fonts, sprite set, corner radius, extrude offset, hover / press / disabled / focus states, sounds (hover tick, click, back, error). One place; no hard-coded colours
   in UI scripts after this slice.
3. Procedural, free UI sprites (an Editor builder, like `ContentSetup`): 9-sliced rounded button faces (cream, lamp yellow, night blue, danger red), panels (night blue with a cable-black border, soft inner
   shade), a cable-style slider track with a plug handle, toggle, tab, divider cable, bulb focus marker, small icons only where the repo has none. No downloaded art.
4. Reusable components in `PowerCutCrew.UI`: `ThemedButton` (face, extruded shadow, hover lifts and glows, press pushes down 4 px, focus shows the bulb, disabled is dimmed, keyboard / gamepad focus works,
   sounds), `ThemedPanel`, `ThemedSlider` (replaces the `-` / `+` steppers on Settings, keeps keyboard left / right), `ThemedToggle`, `ThemedHeader` (wobbly letters with the extrude shadow, works in Arabic by
   not rotating individual Arabic letters: Arabic headings get the shadow and colour but no per-letter wobble, because it breaks the joining).
5. An `AnimatedLogo` UI component for the menu: the swag cable sags and sways a little, the bulb pulses, a rare "power cut flicker" (the whole lockup dims for 0.2 s, a red spark pops at the snapped cable, with a
   short sizzle sound), letters settle in with a small bounce on first show. A "Reduce motion" setting turns all of this (and the backdrop camera movement in Slice C) into still images.

## Slice C: a live main menu (the view from inside the game)

Goal: the menu background is the game's street at night, alive, with the logo over it.
1. Build `MenuBackdrop` as its own small scene (or prefab) loaded under the menu UI, **using the existing Street_01 prefabs** (a short cut of the street: the generator with its tank, a few cables, two or three buildings with
   windows, a parked car, a bin, a lamp post, a couple of neighbors on balconies, a few fuel cans). It must not need the network stack: no NetworkManager, no Steam, no host. Keep it light (draw calls and particles inside the
   Prompt 10 budgets, under 2 ms CPU in a built player).
2. Make it alive: the motor idles (vibrates a little, exhaust puffs, sometimes coughs and sparks), windows flicker on and off in groups (a power cut that comes and goes), a neighbor leans out and waves or
   shakes a fist, a cable swings in the wind, a lamp post buzzes, distant generators hum, a cat or a bag of trash can move if cheap. A light rain or dust in the lamp light is optional.
3. A `MenuCameraDirector` with named shots and eased transitions (0.6 to 0.9 s, skipped when "Reduce motion" is on):
   - **Title** (main menu): a slow dolly with a small mouse-parallax, wide street view from behind the generator, shallow depth of field and a vignette (URP volume), the logo upper left (upper right in Arabic),
     the buttons in a column on the opposite side so the street stays visible;
   - **Play / lobby**: the crew spawn spot with the four crew bodies standing in a row in their colours (use the Prompt 11 crew prefabs), idle poses, the lobby panel on the side;
   - **Settings**: a close-up of the **motor**: three-quarter view, slow orbit, idle vibration, exhaust, the tank and the breaker in frame, the panel on one side with a dark translucent blur behind it;
   - **Credits**: a high wide shot of the street with the lights on, text scrolling up on the side;
   - Pause menu stays over the paused game (no backdrop change), but uses the new theme.
4. Back button and Escape go back one screen along the same shots. Language switch re-lays the screen out right-to-left in Arabic (menu column and logo swap sides) without reloading the scene.
5. Audio: a quiet night ambience bed (distant generators, crickets or a far dog, optional traffic), a soft looping menu music cue if the sound library has a fitting track (otherwise an ambience-only menu, say so),
   hover and click cues from the `UiTheme`. Everything through the existing `AudioManager` and mixer groups; all volumes respect the Settings sliders.

## Slice D: apply the kit to every menu screen

Main menu (Play, Settings, Credits, Quit, language toggle, version label), Play / net panel (host, join, solo, lobby list, ready, start; **do not change any networking logic**), Settings (volume sliders, mouse
sensitivity, invert Y, language, fullscreen, resolution, VSync, "Reduce motion", keys help text), Credits, Pause menu, and a sane first-run state when the Steam client is not running (the `nosession` screens).
Rules: every screen works with mouse, keyboard and gamepad; focus order is clear; no text is smaller than 18 px at 1280x720; contrast of text on panels at least 4.5:1; Arabic strings are right-to-left with
`farsi = false` and Arabic-Indic digits (the Prompt 11 scan test must still pass on the new prefabs and scenes). If a screen needs new strings add them in `en` and `ar`.
**Stretch (only if everything above is green):** restyle the in-game HUD, the shift summary and the shop with the same tokens (colours, fonts, button and panel sprites) **without moving or resizing
anything**; the five bug regression checks from `docs/BETA_TEST_PLAN.md` (shop clicks, digits, etc.) must still pass.

## Slice E: icon, window and build

Set the default app icon and the Windows window icon from `logo_icon.png`, the product name and the window title ("Power Cut Crew"), and the splash (the project's own logo screen if Unity's free splash rules allow it,
otherwise leave the splash as is and say so). Update the playtest zip builder so the new scenes are in the build list.

## Verification

1. Compile clean with no new `PowerCutCrew.*` warnings; no missing-reference or missing-script warnings in `MainMenu`, `MenuBackdrop` or any new prefab (add an EditMode test that scans them).
2. EditMode + PlayMode green with `-testFilter PowerCutCrew`. New tests: the pour rules and width / length tests from Slice A; a theme test (no hard-coded colours left in `PowerCutCrew.UI` scripts, every sprite
   in the `UiTheme` exists); a menu PlayMode test (load `MainMenu`, wait 3 s, no errors; open Settings and see the camera on the Settings shot; Back returns to Title; switch to Arabic and see the layout mirrored; Quit does not throw).
3. Bots unchanged: solo `-shifts 5` and host + 3 bots `bad`, zero errors or exceptions, host upload within +10 % of the Prompt 10 numbers (the menu backdrop must not load in the game scenes).
4. Screenshots to `docs/screenshots/menu/`, English and Arabic, Read each: Title, Play / lobby, Settings, Credits, Pause, the logo alone on black, the logo at 64 px, and the pour at 0.5 / 2 / 6 m. Compare the logo and
   the colours to `docs/brand/source` and say what is off.
5. Rebuild the playtest zip; a smoke run reaches the menu, plays solo for 60 s, quits.
6. Add to `docs/BETA_TEST_PLAN.md`: regression checks for the ribbon (pour over the tank, pour on the ground, carry a can, drop a can, see no ribbon) and a menu checklist (each screen, each language, mouse / keyboard / gamepad, reduce motion, Escape back). Update `docs/DESIGN.md` (UI style
   guide section, build log) and the READMEs of the folders you touched. Keep the logo files in `docs/brand/`.

## Report back

Slice A first: what the ribbon really was (confirm or correct my diagnosis), the fix, the tests that guard it, the screenshots you looked at, and anything you could not verify without a human. Then, per slice: what
was built, what you changed in the plan and why, what is a placeholder, any asset you added (with licence), the frame cost of the menu backdrop, and the list of things Mouhamad should look at by hand (especially: does the
pour look like fuel, does the title screen feel like the game, is the Arabic menu right-to-left and readable).
