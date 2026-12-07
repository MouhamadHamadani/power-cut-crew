using System.Collections;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Core;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Development tool for Prompt 15 (<c>-shot p15tut -shotdir dir -shotlang en|ar</c>, a host with graphics, <c>-bot -botlights -tutorial</c>, and for the sputter tip
    /// <c>-breakdown sputter -breakdownat 20</c>): the host bot plays the real first shift, and every tutorial step (0 to 7) and every one-time tip that comes up is
    /// photographed from the player's own screen the moment it shows. Step 0 is the lobby; this tool starts the shift itself after that picture.
    /// </summary>
    public class TutorialShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (LaunchArgs.Get("-shot") != "p15tut") { return; }
            var go = new GameObject("TutorialShots");
            DontDestroyOnLoad(go);
            go.AddComponent<TutorialShots>();
        }

        private string _dir, _lang;

        private IEnumerator Start()
        {
            _dir = LaunchArgs.Get("-shotdir");
            _lang = LaunchArgs.Get("-shotlang") ?? "en";
            Directory.CreateDirectory(_dir);
            yield return LocalizationSettings.InitializationOperation;
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(_lang);
            while (ShiftNet.Instance == null || ShiftNet.Instance.State != ShiftState.Lobby || GeneratorNet.Instance == null || NetPlayer.Local == null || BuildingNet.All.Count < 4 || TutorialController.Instance == null || TutorialController.Instance.Model == null)
            {
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);
            HideLegend();
            ShiftNet shift = ShiftNet.Instance;
            var taken = new System.Collections.Generic.HashSet<string>();
            yield return Capture("tut_step0", taken);
            shift.HostStart();
            // every step by hand (no bot race): force it, put the player where the step happens, take the picture
            {
                // step 1 is also taken in the countdown (where the legend used to overlap its card), 2 to 7 once the shift runs
                TutorialController.Instance.DevForceStep(TutorialStep.Flashlight);
                yield return new WaitForSeconds(1.0f);
                yield return Capture("tut_step1_countdown", taken);
                while (shift.State != ShiftState.Running) { yield return null; }
                TutorialController forced = TutorialController.Instance;
                GeneratorNet gen = GeneratorNet.Instance;
                Vector3 g = gen.transform.position;
                for (int s = 1; s <= 7; s++)
                {
                    forced.DevForceStep((TutorialStep)s);
                    if (NetPlayer.Local != null)
                    {
                        Vector3 at = s == 2 ? g + new Vector3(0f, 0f, -12f) : s == 6 || s == 7 ? g + new Vector3(0f, 0f, -6f) : g + new Vector3(0f, 0f, -1.6f);
                        NetPlayer.Local.Controller.Teleport(at, s == 2 ? 0f : 0f);
                    }
                    yield return new WaitForSeconds(1.2f);
                    taken.Remove("tut_step" + s);
                    yield return Capture("tut_step" + s, taken);
                }
                forced.DevFrozen = false;
                forced.DevForceStep(TutorialStep.StartShift);
                forced.DevFrozen = false;
            }
            TutorialStep last = TutorialStep.StartShift;
            float deadline = Time.time + 420f;
            bool angryDone = false;
            while (Time.time < deadline)
            {
                TutorialController c = TutorialController.Instance;
                TutorialStep now = c.Step;
                if (now != last && now != TutorialStep.Done)
                {
                    last = now;
                    yield return new WaitForSeconds(0.7f);
                    if (c.Step == now) { yield return Capture($"tut_step{(int)now}", taken); }
                }
                else if (now != last) { last = now; }
                if (c.Model.Finished && c.CurrentTip.HasValue)
                {
                    TutorialTip tip = c.CurrentTip.Value;
                    yield return new WaitForSeconds(0.5f);
                    yield return Capture("tut_tip_" + tip.ToString().ToLowerInvariant(), taken);
                }
                if (c.Model.Finished && !angryDone && shift.State == ShiftState.Running)
                {
                    angryDone = true;
                    foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Index == 0) { b.HostDevAngry(true); } }
                }
                if (taken.Contains("tut_step7") && taken.Contains("tut_tip_angry") && (taken.Contains("tut_tip_sputter") || !LaunchArgs.Has("-breakdown"))) { break; }
                yield return null;
            }
            Debug.Log("[Shots] tutorial screenshots taken: " + string.Join(", ", taken));
            Application.Quit();
        }

        private IEnumerator Capture(string name, System.Collections.Generic.HashSet<string> taken)
        {
            if (!taken.Add(name)) { yield break; }
            if (LocalizationSettings.SelectedLocale != LocalizationSettings.AvailableLocales.GetLocale(_lang))
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(_lang);   // something re-applies the saved language after the street loads
                yield return new WaitForSeconds(0.6f);
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{name}_{_lang}.png"));
            yield return new WaitForSeconds(0.4f);
        }

        private static void HideLegend()
        {
            if (HelpHud.Instance == null) { return; }
            var field = typeof(HelpHud).GetField("_legend", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null && field.GetValue(HelpHud.Instance) is GameObject legend) { legend.SetActive(false); }
            HelpHud.Instance.SetCardOpen(false);
        }
    }
}
