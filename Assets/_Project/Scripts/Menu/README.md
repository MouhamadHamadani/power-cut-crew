# PowerCutCrew.Menu

The live street behind the main menu (Prompt 12). Lives in `Scenes/MenuBackdrop.unity`, loaded additively by `UI.MainMenuController`; no network, no NetworkObjects, nothing references this assembly but Editor and tests.

- `MenuCameraDirector`: one camera, a shot per menu screen (Title dolly with mouse parallax, Play at the crew, Settings orbiting the motor, Credits up the street), 0.75 s blends, cuts under Reduce motion.
- `MenuStreetLife`: the mains come and go (`Core.StreetState.PowerCut`), the motor trembles, smokes and coughs, neighbors change mood, cables sway, lamps buzz. Sets `StreetState.MenuBackdrop` while it lives (the street bed plays at 60 %).
- `MenuCrew`: the four crew bodies in idle poses, shirts tinted at runtime.
- The scene is built from Street_01 by `Editor/MenuSetup.BuildBackdrop` (network objects, colliders and small far renderers stripped). `Net.NetSession` unloads it before a session starts.
- Cost in the player (1080p, RTX 4060 laptop): CPU main thread 1.2 ms, GPU 0.8 ms (`-perflog`).
