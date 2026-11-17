# Prompt 11: Beta 0.1 bug fixes (flame effect, Arabic digits, shop clicks, crew limbs, neighbors)

Branch: `fix/beta-0.1-bugs` from `main`. Read `CLAUDE.md` and `docs/DESIGN.md`. Same working rules as Prompt 10: free tools only,
host-authoritative, plain-C# rules, tunables in ScriptableObjects, `en` + `ar` strings, no push, merge into `main` with `--no-ff`
when green. One commit per bug. **Write the failing test first when a test can catch it, then fix, then show it green.**
Mouhamad plays in the Unity Editor: ask him to close it before you run batchmode (a Unity process locks the project).

Context: Mouhamad played Beta 0.1 on Nov 17 in the Editor (solo, `Street_01`) and found five bugs. Evidence is below; it is
a diagnosis from reading code and logs, **not** a proof. Reproduce each bug yourself before you change anything, and say in the
report what the real cause was. Do not claim a visual bug is fixed without looking at a screenshot of it (Read the PNG).

## Bug 1: a tall thin orange ribbon stands in the street

Symptom (screenshot): in the middle of the street, away from the generator and the cans, a straight vertical jagged orange strip,
about 2 m tall and 0.15 m wide, with no puddle under it and no fire warning on the HUD. Mouhamad thought it was the fuel pour.

What I found: two effects can look orange. `VfxId.FireLoop` (flame sprite, additive, 44 particles, cone angle 12 deg, gravity -0.25,
rises about 1.5 m) and `VfxId.PourStreamLoop` (drip sprite, stretched, 46 per second, gravity 1). Both are started by
`Scripts/Vfx/VfxDirector.cs` through `_vfx.Loop(id, key, on, position, rotation)`; the pour loop is placed at
`can.transform.position + up * 0.25` pointing down. A ribbon far from any can and any puddle smells like an **orphaned or stuck loop**
(a loop never stopped when its can was despawned, respawned or held, or a fire whose puddle is gone), or the fire effect being a single
thin column of narrow flame sprites. Settle which it is.

Do:
1. Reproduce with `-spill` and by pouring for real, in the Editor and in a built player. Log every live `VfxId` with its key and
   world position once a second (dev builds only) and find the ribbon's owner.
2. Fix the cause: every loop must stop when its owner is despawned, destroyed, dropped into another state or leaves the scene; add an
   EditMode / PlayMode test that spawns a can, pours, despawns it mid-pour, and asserts no loop of that key stays alive.
3. Make both effects look right (look at screenshots, 3 angles each, night and lit):
   - **Fire**: a wide, low, flickering flame sized by the puddle radius (a puddle burns as a patch, not a column): a base glow (soft
     circle, additive), 3 to 5 layered flame sprites with random rotation +/- 15 deg and size over life, a few embers, smoke above, and a
     flickering warm point light (one light per fire, cap 2 lights). Height at most about 1 m for a normal puddle.
   - **Pour**: a thin fuel-coloured stream from the can's spout to where it lands, with a small splash and drips there. It exists only while
     the can really pours and is tilted over something; a bad aim makes the puddle (Prompt 10 rules) and the stream ends on the ground.
   - Particle budgets stay as in Prompt 10 (60 per system, 600 total).

## Bug 2: Arabic UI shows Persian digits above the buildings and on the generator

Symptom: in Arabic, numbers are Persian (U+06F0 to U+06F9) instead of Arabic-Indic (U+0660 to U+0669). The 4, 5, 6 and 7 look different.

What I found: RTLTMPro's `RTLTextMeshPro` has `farsi = true` by default (`Runtime/RTLTextMeshPro.cs`, `[SerializeField] protected bool farsi = true`),
and `GlyphFixer.FixNumbers(text, farsi)` turns English digits into Persian ones when it is true. Our prefabs and scenes are serialised
with `farsi: 1` (BuildingMarkerUI, ShiftHud, ShopCard, Generator, Player, CreditsPanel, MomentToast, PauseMenu, SettingsPanel, MainMenu,
Street_01, Street_Greybox), and `ContentSetup.MakeText` never sets it. `ArabicDigits.Convert` (Localization/RtlBinding.cs) skips any string that
contains an Arabic letter ("RTLTMPro handles this string"), so those strings get Persian digits. `farsi = true` also turns Arabic Yeh (U+064A) into Farsi
Yeh (U+06CC), which draws wrong word endings in Arabic.

Do:
1. Set `Farsi = false` on **every** RTLTextMeshPro and RTLTextMeshPro3D: in `ContentSetup.MakeText` and every other place a label is created in
   code, in `LocalizedRtlText.Awake` (so even a forgotten instance is covered), and re-save all prefabs and scenes with `farsi: 0`.
2. Keep one rule for digits in Arabic: **Arabic-Indic U+0660 to U+0669**, Arabic decimal separator and percent sign as `ArabicNumbers` does now. Make sure no
   path can produce U+06F0 to U+06F9 or U+06CC.
3. Check the number ordering still draws correctly with `farsi = false` for mixed strings ("5 / 10 A", "9:26", "15 $", "2 / 4", prices, percent).
4. Tests: an EditMode test that scans every prefab and scene under `Assets/_Project` and fails on `farsi: 1` for any RTL text; one that runs a list of real
   Arabic UI strings with numbers through `RTLSupport.FixRTL` and asserts no U+06F0 to U+06F9 and no U+06CC. Confirm the Arabic font assets contain
   U+0660 to U+0669 (no fallback boxes).
5. Screenshots in Arabic of: the building marker above a building, the generator panel, the HUD, the shop, the summary, the controls card. Read them.

## Bug 3: nothing can be bought in the shop between shifts

Symptom: after shift 1 the wallet had money but upgrades could not be bought.

What I found: `Logs/session-20261117-180937.json` and the Editor log show shift 1 over with **money 644, wallet 644**, and **no `[Upgrades] bought` and
no `[Upgrades] refused` line afterwards** (every refusal in `UpgradeNet.HostTryBuy` is logged). So the rules (host only, Summary state only, price 145 for
the cheapest upgrade) were never asked: **no click reached `UpgradeNet.RequestBuy`.** This is a UI path problem, not the economy. The shop is reached from the
summary through the Shop button (`ShiftHud`, `ShopPanel`, `ShopCard`).

Suspects, check all: (a) `HumanInput.UiCapture` is one shared bool written by `ShiftHud.SetCapture`, `HelpHud.SetCapture` and `SoundTestOverlay.Toggle`, so one writer can
free or lock the cursor under another (use a counter of owners or a set of reasons); (b) a Graphic with `raycastTarget` in front of the buttons (Prompt 10 added an event
banner, chip, fire warning, run panel, run label, version label, toast; check sorting orders and raycast targets); (c) EventSystem / `InputSystemUIInputModule`: `ShiftHud` creates one at
runtime only when none exists, `Street_01` and `Street_Greybox` have none and `MainMenu` has one; look for none, two, or an input module without actions; (d) differences between
`Street_01` and `Street_Greybox` in the HUD canvas (render mode, camera, GraphicRaycaster, scaler); (e) the new `_runButton` / `_againButton` swap in `ShiftHud.UpdateBeta` hiding or
overlapping the Shop button; (f) Editor Game view focus and the cursor lock.

Do:
1. Reproduce through the **real UI path**, not by calling `RequestBuy`: a PlayMode test that ends a shift, asks `EventSystem.RaycastAll` at the Shop button's centre and asserts the
   button is the top hit, clicks it with `ExecuteEvents`, asserts the shop panel shows, clicks a card, asserts the wallet dropped and a level went up. Also run it in a built player.
2. Fix the cause. Add log lines `[UI] shop opened`, `[UI] buy clicked <id>` so the next report is not a guess.
3. Make a disabled card say why, in `en` + `ar`: "Only the host can buy", "Shop is closed", "Need N more", "Locked: buy X first", "Maxed".
4. The shop must also work with keyboard / gamepad only (focus, Enter / submit), and the summary must make the Shop button obvious (first and highlighted when the wallet can
   afford something).
5. Re-take the summary and shop screenshots in `Street_01`, en + ar (the ones in `docs/screenshots` are from Oct 24) and Read them.

## Bug 4: crew characters are assembled wrong (head in front, hands near the head, feet behind)

Symptom: other players' bodies show the head in front of the body, the arms floating next to the head, the feet behind the body.

What I found: the Blender previews (`docs/screenshots/art/crew_0.png` to `crew_3.png`) are upright and correct, so the model is fine in Blender; the fault is in what Unity
imports or how it is posed. It looks like the whole figure is pitched 90 deg forward (head forward, legs back, arms hanging forward). Suspects: `tools/blender/common.py`
`export_fbx` uses `bake_space_transform=True` together with parented parts (`child.parent = ...`, `matrix_parent_inverse = parent.matrix_world.inverted()`), which can give
the children in the Hips > Torso > Head / Arm > Forearm / Leg > Shin hierarchy extra +/- 90 deg local rotations or wrong local positions after Unity's import; then
`CrewAvatar.Show` stores those rotations as `_rest` and `Set(...)` / the torso lean turn the parts around the wrong axes. Props are single meshes and were not affected.

Do:
1. Write an EditMode test first: instantiate each of `crew_0..3.fbx`, and assert the **world-space** layout at rest: head above torso above hips above shins (y order), head, torso
   and hips within 0.15 m of the centre line, feet within 0.25 m of the centre line in z, hands near the hips (not the head), the model about 1.7 to 1.8 m tall and facing +z, each part's
   local rotation close to identity. It must fail now.
2. Fix the cause. Preferred and most robust: export the parts **flat** from Blender (no parenting, each part's origin at its joint, world-space placement) and build the Hips > Torso > ... hierarchy in
   Unity with an editor script (`CharacterSetup`) that also writes clean rest rotations; `CrewAvatar` keeps finding parts by name. Alternative: fix the export flags. Do the same
   check for `neighbor.fbx` and `hands.fbx` (the first-person hands) and fix them too if they share the cause.
3. Add a pose test: at full-speed walk, carry, pull, hit and hold, no part's world position leaves a sensible box around the body (feet below the hips, hands never above the head unless the hit
   pose says so, nothing more than 0.6 m from the torso).
4. Screenshots from Unity (not Blender): each of the 4 crew bodies from the side, front and back, standing, walking and carrying, plus two players next to each other in the street. Read them
   and compare with the Blender previews.

## Bug 5: neighbors are half persons stuck to the building

Symptom (screenshot): a person without legs hangs at a roof edge or sticks out of a wall; some stand fine on balconies, most are attached to the facade.

What I found: `neighbor.fbx` is a **bust** (Body and two arms, no legs; see `docs/screenshots/art/neighbor.png`). `Scripts/Editor/StreetSetup.cs` places them at balcony child
transforms (about line 517) and at `Roof_0.y + 0.5` behind the roof edge (about line 522) without checking that there is a floor under them or free space around them, and
`CharacterSetup.Neighbor` adds the bust at that point.

Do:
1. Replace the bust by a **full-body** neighbor (reuse the crew body construction from Bug 4 with a different look: older, apron, no cap, shirt colours by building, headscarf variant),
   with calm / waiting / waving / angry poses driven by `NeighborFigure` as now (lean over the rail, wave, shake a fist). Legs hidden behind a railing is fine **only** if they stand
   behind a real railing.
2. Place neighbors only on valid standing spots: balcony slab tops and rooftops. Chosen in `StreetSetup` with a raycast down that must hit a floor within 3 cm and a capsule check
   (0.35 m radius, 1.7 m high) that must be free of the building's colliders and meshes, at least 0.35 m in front of the facade plane, facing the street. If a spot fails, skip it and
   log it; never place on a wall.
3. Tests (EditMode on the built scene): every `NeighborFigure` has floor contact within 3 cm, no overlap with environment colliders, faces within 60 deg of the street direction; the four
   gameplay buildings each have at least one neighbor.
4. Screenshots: each gameplay building seen from the generator and from two closer angles, in blackout and lit. Read them.

## Verification

1. Compile clean, no new `PowerCutCrew.*` warnings.
2. EditMode + PlayMode green with `-testFilter PowerCutCrew`; the new tests above fail before the fix and pass after (say so in the report).
3. Bot runs unchanged: solo `-shifts 5`, host + 3 bots `bad`; zero errors and exceptions; host upload within +10 % of the Prompt 10 numbers.
4. Rebuild the playtest zip; smoke run reaches the menu.
5. Add a **regression checklist** for these five bugs to `docs/BETA_TEST_PLAN.md` (what to do, what must be seen), and a short "Known issues" section if anything is left.
6. Update `docs/DESIGN.md` build log and the folder READMEs you touched.

## Report back

Per bug: the real cause (confirm or correct my diagnosis), the fix, the test that guards it, the screenshots you looked at. Then: anything you could not verify without a human
(for example how the flame feels), and the list of things Mouhamad should re-test by hand.
