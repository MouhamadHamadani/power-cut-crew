# How to test locally

## Starting the game in the Editor

You can press Play from **either** scene:

- `Assets/_Project/Scenes/MainMenu.unity` (since Prompt 06c): the main menu creates the network session itself (`NetSession.EnsureExists()` loads `Resources/NetworkSession.prefab`), and applies the saved settings and language. Nothing else has to be open.
- `Assets/_Project/Scenes/Bootstrap.unity`: the normal entry scene (the build starts here). It creates the same session, then loads `MainMenu`.

**Play solo** (main menu) starts a local host with one player: no Steam lobby, and the Steam client does not need to be running. It was checked with Steam closed. **Play > Host (Local)** and **Join (IP)** (`127.0.0.1`) are the same without Steam; only **Host (Steam)** needs the Steam client. In the street, walk to the clipboard to start the shift.

If the session prefab is ever missing the menu shows "Could not start the game session. Please restart the game." (English / Arabic) and logs `[Net] Resources/NetworkSession.prefab is missing`; an unassigned field of the Play panel is named in the Console at Play start (`[UI] NetPanel: NetPlayPanel._message is not assigned`).

## Commands (PowerShell; the Editor must be closed for batchmode)

```powershell
$u = 'C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe'; $p = 'C:\Dev\power-cut-crew'
# compile check
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-quit','-projectPath',$p,'-logFile',"$p\Logs\compile.log"
# EditMode and PlayMode (always the filter: without it PlayMode runs NGO's own thousands of tests)
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-projectPath',$p,'-runTests','-testPlatform','EditMode','-testFilter','PowerCutCrew','-testResults',"$p\Logs\editmode.xml",'-logFile',"$p\Logs\editmode.log"
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-projectPath',$p,'-runTests','-testPlatform','PlayMode','-testFilter','PowerCutCrew','-testResults',"$p\Logs\playmode.xml",'-logFile',"$p\Logs\playmode.log"
# development build -> Builds\Windows\PowerCutCrew.exe ; the playtest zip: BuildTools.PlaytestWindows
Start-Process $u -Wait -ArgumentList '-batchmode','-nographics','-quit','-projectPath',$p,'-executeMethod','PowerCutCrew.Editor.BuildTools.WindowsDevelopment','-logFile',"$p\Logs\build.log"
```

Bot run: host + 3 bots on the bad network, 120 s (metrics in `Builds\Windows\Logs\net-metrics-*.json`). Start it from PowerShell, not from bash (an argument array is mangled by bash):

```powershell
$e = "$p\Builds\Windows\PowerCutCrew.exe"; $c = '-batchmode','-nographics','-bot','-netsim','bad','-duration','120','-autostart','-verify'
Start-Process $e -ArgumentList ($c + '-host','-role','host','-seed','1','-logFile',"$p\Logs\host.log")
1..3 | % { Start-Sleep 2; Start-Process $e -ArgumentList ($c + '-client','127.0.0.1','-role',"client$_",'-seed',"$_",'-logFile',"$p\Logs\client$_.log") }
```

One solo bot: `-host -solo -bot -autostart -shifts 3`. Four processes need about 3 GB of free memory; the system may stop a long run when memory is short.

## With the Editor open

Batchmode refuses to start while the Editor has the project open. Drive the open Editor with the Unity CLI instead: `unity command recompile`, `unity command run_tests --mode editor --filter PowerCutCrew`, `unity command editor_play`, `unity command console`. Do not call `BuildTools.WindowsDevelopment` through `eval`: on a failed build it calls `EditorApplication.Exit(1)` and closes the Editor; use the batchmode command above.
