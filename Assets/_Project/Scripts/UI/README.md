# PowerCutCrew.UI

Menus, How to Play, the in-world interaction prompt, Bootstrap and the UI kit. May reference only `Core`, `Localization` and `Net`; `Shift`, `Menu`, `Audio`, `Editor` and the tests reference it, nothing else may. `DevScreenshots` takes the menu doc screenshots (`-shot playpanel|prompt`).

The shift screen (strip, legend, controls card, tips) lives in `PowerCutCrew.Shift` (`ShiftHud`, `HelpHud`) and the building markers in `PowerCutCrew.Buildings` (`MarkerOverlay`), because nothing may reference UI.

## Prompt 09: settings, pause, solo

- `SettingsPanel` (prefab `Prefabs/UI/SettingsPanel`): nine rows (master / music / SFX volume, mouse sensitivity, invert Y, language, fullscreen, resolution, vsync) with a value and minus / plus buttons, a disabled push-to-talk line and the controls card. Numbers are whole steps shown as plain digits (they read the same in Arabic). Everything is saved at once in `Core.GameSettings` (PlayerPrefs); `Bootstrap` applies the saved values and language at start. No rebinding.
- `PauseMenu` (prefab `Prefabs/UI/Resources/PauseMenu`, created when the street scene loads): Esc opens Resume / Settings / Leave session. The game keeps running; `HumanInput.PauseOpen` frees the cursor and stops this player's own input only. The host sees a warning that leaving ends the session for everyone (the clients return to the menu with "The host left the game.").
- `NetPlayPanel.PlaySolo` / the **Play solo** button start a local host (no Steam) with `SoloMode.Requested`; `MainMenuController.OpenSettings` shows the settings page on the main menu.
- `DevScreenshots` also takes `-shot menu|menusettings|howtomenu` (howtomenu: every How to Play page in en and ar); the pause / settings / F8 toast shots are `Shift/PlaytestShots` (`-shot playtest`).
- Built by `Editor/PlaytestSetup.Run` (re-runnable): strings, `SoloTuning` asset, the prefabs and the main-menu buttons.

## Prompt 12: the UI kit

- `UiTheme` (Resources): colours, fonts, sprites, sizes, sound cue names. `ButtonKind` Cream / Primary / Quiet / Danger.
- `ThemedButton`, `ThemedPanel`, `ThemedSlider`, `ThemedToggle`, `ThemedHeader` (underlay shadow, per-letter wobble in English only), `AnimatedLogo` (swag, bulb, settle, flicker), `RtlLayout` (mirrors listed rects in Arabic). Sounds leave through `ThemedUi.Sound` (Audio listens).
- `MainMenuController`: Title / Play / Settings / Credits (`MenuScreens.Current`), Back on Esc or gamepad East, loads `MenuBackdrop` additively (not in batch mode).
- Built by `Editor/MenuSetup.Run` (theme, sprites, settings / credits / pause prefabs, the main menu, the backdrop scene, branding).

## Prompt 15: How to Play

- `HowToPlayPanel` (prefab `Prefabs/UI/HowToPlayPanel`, its own canvas), opened from the main menu (`MainMenuController.OpenHowToPlay`, `MenuScreens.HowToPlay`) and the pause menu (`PauseMenu.OpenHowToPlay`). Previous / Next, a page counter, Back; Esc / gamepad East go back one screen; `RtlLayout` mirrors it in Arabic.
- `HowToPlayPages` (`Art/HowToPlay/HowToPlayPages.asset`): seven pages, each a picture (1280x720, no text in it), a title, a body and callouts (a localized label and a dot at normalized positions in the picture). The last page has Replay tutorial, which calls `HowToPlayPanel.ReplayHandler` (set by `Shift.TutorialController`, because UI cannot reference Shift).
- Built by `Editor/MenuSetup.HowToPlay.cs` (strings, callout positions, prefab). The pictures come from `-shot howto1..7` (`Shift.HowToShots`).