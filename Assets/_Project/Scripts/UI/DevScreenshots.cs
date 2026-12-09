using System.Collections;
using System.IO;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// Development tool for the docs: -shotdir &lt;dir&gt; -shot playpanel|prompt|menu|menusettings takes English and Arabic screenshots.
    /// playpanel: opens the Play panel on the main menu. prompt: waits for the interaction prompt (use with -host -bot -nograb).
    /// </summary>
    public class DevScreenshots : MonoBehaviour
    {
        private IEnumerator Start()
        {
            string dir = LaunchArgs.Get("-shotdir");
            string kind = LaunchArgs.Get("-shot", "playpanel");
            if (kind == "coreloop" || kind == "shift" || kind == "breakdowns" || kind == "upgrades" || kind == "playtest" || kind == "street" || kind == "p15tut") { yield break; }   // CoreLoopShots (Cables), ShiftShots and BreakdownShots (Shift) do those
            if (kind.StartsWith("howto") && kind != "howtomenu") { yield break; }   // the pictures of the pages: Shift/HowToShots
            Directory.CreateDirectory(dir);
            yield return LocalizationSettings.InitializationOperation;
            SetLocale("en");   // a language saved by an earlier run must not decide the English shot
            if (kind == "howtomenu") { yield return HowToPages(dir); yield break; }
            if (kind == "menu" || kind == "menusettings" || kind == "credits" || kind == "playpanel")
            {
                MainMenuController menu = null;
                while (menu == null) { menu = FindFirstObjectByType<MainMenuController>(); yield return null; }
                // the live street behind the menu (Prompt 12): wait for it, and for the logo to settle
                float until = Time.realtimeSinceStartup + 15f;
                while (!UnityEngine.SceneManagement.SceneManager.GetSceneByName(MainMenuController.BackdropScene).isLoaded && Time.realtimeSinceStartup < until) { yield return null; }
                yield return new WaitForSeconds(2.5f);
                if (kind == "menusettings") { menu.OpenSettings(); }
                if (kind == "credits") { menu.OpenCredits(); }
                if (kind == "playpanel") { menu.OpenPlay(); }
                yield return new WaitForSeconds(1.2f);   // the camera moves to the screen's shot
            }
            else
            {
                while (InteractionFocus.Current == null) { yield return null; }
            }
            yield return Shoot(dir, kind, "en");
            SetLocale("ar");
            if (kind == "prompt")
            {
                // wait until the prompt has been on screen continuously for a moment in Arabic, then shoot at once
                float visible = 0f;
                while (visible < 0.3f)
                {
                    visible = InteractionFocus.Current != null ? visible + Time.unscaledDeltaTime : 0f;
                    yield return null;
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{kind}_ar.png"));
                yield return new WaitForSeconds(0.5f);
            }
            else
            {
                yield return Shoot(dir, kind, "ar");
            }
            Application.Quit();
        }

        /// <summary>-shot howtomenu: How to Play from the main menu, every page in English, then in Arabic (howto_page{n}_{locale}.png).</summary>
        private IEnumerator HowToPages(string dir)
        {
            MainMenuController menu = null;
            while (menu == null) { menu = FindFirstObjectByType<MainMenuController>(); yield return null; }
            yield return new WaitForSeconds(3f);
            menu.OpenHowToPlay();
            foreach (string locale in new[] { "en", "ar" })
            {
                SetLocale(locale);
                yield return new WaitForSeconds(1f);
                for (int i = 0; i < menu.HowTo.PageCount; i++)
                {
                    menu.HowTo.Show(i);
                    yield return Shoot(dir, $"howto_page{i + 1}", locale);
                }
            }
            Application.Quit();
        }

        private IEnumerator Shoot(string dir, string kind, string locale)
        {
            yield return new WaitForSeconds(1.2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{kind}_{locale}.png"));
            yield return new WaitForSeconds(0.5f);
        }

        private static void SetLocale(string code)
        {
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
        }
    }
}
