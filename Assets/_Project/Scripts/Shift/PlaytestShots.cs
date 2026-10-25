using System.Collections;
using System.IO;
using PowerCutCrew.Net;
using PowerCutCrew.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Development tool for the docs (-shot playtest -shotdir &lt;dir&gt;, on a solo host with graphics and no bot): the pause menu, the settings page opened from it and the F8 toast,
    /// each in English and Arabic.
    /// </summary>
    public class PlaytestShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (LaunchArgs.Get("-shot") != "playtest") { return; }
            var go = new GameObject("PlaytestShots");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaytestShots>();
        }

        private string _dir;

        private IEnumerator Start()
        {
            _dir = LaunchArgs.Get("-shotdir");
            Directory.CreateDirectory(_dir);
            yield return LocalizationSettings.InitializationOperation;
            while (ShiftNet.Instance == null || !ShiftNet.Instance.IsSpawned || PauseMenu.Instance == null || NetPlayer.Local == null) { yield return null; }
            yield return new WaitForSeconds(1.5f);

            PauseMenu.Instance.Open();
            yield return Both("pause");
            PauseMenu.Instance.OpenSettings();
            yield return Both("settings");
            PauseMenu.Instance.Close();
            yield return new WaitForSeconds(0.3f);

            foreach (string code in new[] { "en", "ar" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return new WaitForSeconds(0.5f);
                MomentRecorder.Instance.Mark();
                yield return new WaitForSeconds(0.4f);
                yield return Capture($"toast_{code}");
            }
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
            Application.Quit();
        }

        private IEnumerator Both(string name)
        {
            foreach (string code in new[] { "en", "ar" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return new WaitForSeconds(0.6f);
                yield return Capture($"{name}_{code}");
            }
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
        }

        private IEnumerator Capture(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, file + ".png"));
            yield return new WaitForSeconds(0.4f);
        }
    }
}
