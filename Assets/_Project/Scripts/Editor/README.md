# PowerCutCrew.Editor

Editor-only tooling: project setup, content builders, scene builders, build scripts. It may reference every assembly; nothing references it. Every builder is re-runnable from the **Power Cut Crew > Setup** menu or with `-executeMethod PowerCutCrew.Editor.<Class>.Run`.

- `ProjectSetup`, `ContentSetup`, `NetFoundationSetup`, `CoreLoopSetup`: the project, the localization tables, the network prefabs, the core loop (generator, cables, fuel).
- `BuildingsSetup` (partial: `.Breakdowns`, `.Upgrades`, `.Readability`, `.Fixes`, `.Beta` = `RunBeta`, `.Beta02`, `.Growing` = `RunGrowingStreet`): buildings, markers, HUD prefabs and strings, one file per prompt.
- `AudioSetup`, `ArtSetup`, `StreetSetup` (Street_01 from a copy of Street_Greybox; `AddGrowingSlots`), `VfxSetup`, `CharacterSetup` (`AssembleBody`), `NeighborSpots`: content from the files `tools/` writes.
- `MenuSetup` (partial: `.HowToPlay`): theme, menus, settings / credits / pause / How to Play prefabs, the backdrop scene, branding. Revert the `MenuBackdrop` scene and profile churn after a run. `PlaytestSetup`: solo, settings and pause strings and prefabs.
- `TuningAssets`: creates a missing `TuningConfig` asset in `Config/Resources`.
- `AssetLedger`: every audio, model and texture file must be in `docs/ASSET_STATUS.md` (`LedgerTests`).
- `ArtShots`, `CharacterShots`: editor renders for the docs.
- `BuildTools`: `WindowsDevelopment` (Addressables content, `steam_appid.txt` for development builds only), `PlaytestWindows` and `ZipBuild` (the playtest build and its zip).
