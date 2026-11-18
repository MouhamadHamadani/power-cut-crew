using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;

namespace PowerCutCrew.Editor
{
    /// <summary>Batchmode build entry points. Usage: -executeMethod PowerCutCrew.Editor.BuildTools.WindowsDevelopment (or PlaytestWindows)</summary>
    public static class BuildTools
    {
        private const string OutputDir = "Builds/Windows";

        public static void WindowsDevelopment()
        {
            if (!BuildWindows()) { Fail(); }
        }

        /// <summary>A failed build ends a batch run with exit code 1; in an open Editor it only logs (it must never close somebody's Editor).</summary>
        private static void Fail()
        {
            UnityEngine.Debug.LogError("[Build] FAILED");
            if (UnityEngine.Application.isBatchMode) { EditorApplication.Exit(1); }
        }

        /// <summary>A development build (as WindowsDevelopment) zipped for friends: Builds/PowerCutCrew-playtest-&lt;date&gt;.zip, without Logs and the Burst debug folder, with a README.txt.</summary>
        public static void PlaytestWindows()
        {
            if (!BuildWindows()) { Fail(); return; }
            string zip = $"Builds/PowerCutCrew-playtest-{DateTime.Now:yyyy-MM-dd}.zip";
            ZipBuild(OutputDir, zip, PlaytestReadme);
            Console.WriteLine($"[Build] playtest zip: {zip} ({new FileInfo(zip).Length / (1024 * 1024)} MB)");
        }

        private static bool BuildWindows()
        {
            // steam_appid.txt (test App ID 480) is copied next to the exe for DEVELOPMENT builds only.
            // RELEASE BUILDS MUST NOT SHIP IT: with a real App ID Steam must start the game itself, and a stray file would pin the game to Spacewar.
            AddressableAssetSettings.BuildPlayerContent();
            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    "Assets/_Project/Scenes/Bootstrap.unity",
                    "Assets/_Project/Scenes/MainMenu.unity",
                    "Assets/_Project/Scenes/MenuBackdrop.unity",   // the live street behind the main menu (Prompt 12)
                    "Assets/_Project/Scenes/Street_01.unity",
                    "Assets/_Project/Scenes/Street_Greybox.unity",
                },
                locationPathName = OutputDir + "/PowerCutCrew.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if ((options.options & BuildOptions.Development) != 0 && File.Exists("steam_appid.txt"))
            {
                File.Copy("steam_appid.txt", OutputDir + "/steam_appid.txt", true);
            }
            Console.WriteLine($"[Build] {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings");
            UnityEngine.Debug.Log($"[Build] {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings, {report.summary.totalSize / (1024 * 1024)} MB");
            foreach (var step in report.steps)
            {
                foreach (var m in step.messages)
                {
                    if (m.type == UnityEngine.LogType.Warning || m.type == UnityEngine.LogType.Error) { UnityEngine.Debug.Log($"[Build] {m.type} in {step.name}: {m.content}"); }
                }
            }
            return report.summary.result == BuildResult.Succeeded;
        }

        /// <summary>True for what never goes to a tester: logs from our own runs, the Burst debug symbols and steam_appid.txt (it stays out of every zip; the README says how to add it).</summary>
        public static bool IsExcluded(string relativePath)
        {
            string p = relativePath.Replace('\\', '/');
            return p == "steam_appid.txt" || p.StartsWith("Logs/", StringComparison.OrdinalIgnoreCase) || p.IndexOf("_BurstDebugInformation_DoNotShip", StringComparison.OrdinalIgnoreCase) >= 0
                   || p.StartsWith("Library/", StringComparison.OrdinalIgnoreCase);
        }

        public static void ZipBuild(string sourceDir, string zipPath, string readme)
        {
            if (File.Exists(zipPath)) { File.Delete(zipPath); }
            string root = Path.GetFullPath(sourceDir);
            using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    string relative = file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                    if (IsExcluded(relative)) { continue; }
                    zip.CreateEntryFromFile(file, "PowerCutCrew/" + relative, System.IO.Compression.CompressionLevel.Optimal);
                }
                ZipArchiveEntry entry = zip.CreateEntry("PowerCutCrew/README.txt");
                using (var writer = new StreamWriter(entry.Open())) { writer.Write(readme); }
            }
        }

        public const string PlaytestReadme =
@"POWER CUT CREW - Beta 0.1 (playtest build)
==========================================

A co-op game about running the neighborhood generator during a blackout. 1 to 4 players. Failure is supposed to be funny.
A run is five shifts that get harder. Fires, heatwaves, a football final and a rival crew are in this build.

BEFORE YOU START
  - Steam must be running and you must be logged in. For Steam play, create a text file named steam_appid.txt next to PowerCutCrew.exe that contains only: 480
    (Steam's test app; Steam may then show you as playing 'Spacewar', which is normal). Without it only 'Play solo' and local play work.
  - Windows may ask about the firewall the first time. Allow it.
  - Unzip the whole folder first. Do not run the game from inside the zip.

PLAY
  1. Run PowerCutCrew.exe. The main menu shows the version (Beta 0.1) in the bottom left corner.
  2. Alone: press 'Play solo'.
  3. With friends over Steam: one person presses Play, then 'Host (Steam)'.
     The others join from Steam: right-click the host in the Steam friends list, 'Join Game'
     (or the host uses 'Invite to Game' and you accept).
     On the same network without Steam: one person presses Play, 'Host (Local)'; the others type the host's IP address and press 'Join'.
  4. In the street, walk to the clipboard by the generator and start the shift. Keep the lights on for as long as you can.

CONTROLS
  WASD move        Shift sprint     Ctrl crouch     Space jump
  E or left click  use / grab / plug in             Q  drop
  Right click      throw; swing the wrench; hold it to spray the extinguisher
  H                help card        Esc  pause and settings (volume, music, effects, mouse, language)
  F8               'THAT WAS FUNNY' marker
  F9               sound test (development builds only: plays every sound by name)
  F1               network numbers (development builds only)

THE F8 BUTTON
  Press F8 whenever something funny happens. It writes a note (time, shift time, your name, what just happened) into the Logs folder.

HOW TO REPORT
  When you are done, send the whole 'Logs' folder (next to PowerCutCrew.exe) and answer the five questions you were sent.
  Where was the game confusing? What was the funniest moment? What was the most annoying moment?
  Was there a moment you wanted to quit? Would you play another round?
  For a bug: what happened, where, the shift time on the clock, a screenshot if you can (Win+Shift+S), and press F8 right after it happens.

Thank you for playing!
";
    }
}
