# PowerCutCrew.UI

Menus, the in-world interaction prompt and Bootstrap. `DevScreenshots` takes the menu doc screenshots (`-shot playpanel|prompt`).

The shift screen (strip, legend, controls card, tips) lives in `PowerCutCrew.Shift` (`ShiftHud`, `HelpHud`) and the building markers in `PowerCutCrew.Buildings` (`MarkerOverlay`), because nothing may reference UI.

## Prompt 09: settings, pause, solo

- `SettingsPanel` (prefab `Prefabs/UI/SettingsPanel`): nine rows (master / music / SFX volume, mouse sensitivity, invert Y, language, fullscreen, resolution, vsync) with a value and minus / plus buttons, a disabled push-to-talk line and the controls card. Numbers are whole steps shown as plain digits (they read the same in Arabic). Everything is saved at once in `Core.GameSettings` (PlayerPrefs); `Bootstrap` applies the saved values and language at start. No rebinding.
- `PauseMenu` (prefab `Prefabs/UI/Resources/PauseMenu`, created when the street scene loads): Esc opens Resume / Settings / Leave session. The game keeps running; `HumanInput.PauseOpen` frees the cursor and stops this player's own input only. The host sees a warning that leaving ends the session for everyone (the clients return to the menu with "The host left the game.").
- `NetPlayPanel.PlaySolo` / the **Play solo** button start a local host (no Steam) with `SoloMode.Requested`; `MainMenuController.OpenSettings` shows the settings page on the main menu.
- `DevScreenshots` also takes `-shot menu|menusettings`; the pause / settings / F8 toast shots are `Shift/PlaytestShots` (`-shot playtest`).
- Built by `Editor/PlaytestSetup.Run` (re-runnable): strings, `SoloTuning` asset, the prefabs and the main-menu buttons.
