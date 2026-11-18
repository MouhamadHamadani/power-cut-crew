using System.Collections;
using NUnit.Framework;
using PowerCutCrew.Menu;
using PowerCutCrew.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Prompt 12: the live main menu. (Named to run after the Net* fixtures: tests that start the real game leave a scene Netcode's test helpers cannot sync, see TestScenes.)
    /// The live main menu. It loads without errors, Settings moves the camera to the motor, Back returns to the title, Arabic mirrors the layout, Quit does not throw.</summary>
    public class StartMenuTests
    {
        private static IEnumerator Until(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) { Assert.Fail("timed out waiting for " + what); }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheMenuLivesOverTheStreet_SettingsShowsTheMotor_BackReturns_ArabicMirrors()
        {
            MainMenuController.LoadBackdropInBatchMode = true;
            MainMenuController.QuitStopsPlayMode = false;
            TestScenes.Remember();
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 10f, "the main menu");
            yield return Until(() => SceneManager.GetSceneByName(MainMenuController.BackdropScene).isLoaded, 15f, "the live street");
            yield return LocalizationSettings.InitializationOperation;
            yield return new WaitForSecondsRealtime(3f);   // no errors while it lives (an error log fails the test)

            var menu = Object.FindFirstObjectByType<MainMenuController>();
            var director = Object.FindFirstObjectByType<MenuCameraDirector>();
            Assert.IsNotNull(menu);
            Assert.IsNotNull(director, "the backdrop has its camera director");
            Assert.AreEqual(MenuScreen.Title, MenuScreens.Current);

            menu.OpenSettings();
            Assert.AreEqual(MenuScreen.Settings, MenuScreens.Current);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(MenuScreen.Settings, director.Shot);
            Transform shot = director.Anchor(MenuScreen.Settings);
            Assert.Less(Vector3.Distance(director.Camera.transform.position, shot.position), 1.5f, "the camera is at the Settings shot (it orbits a little)");

            menu.Back();
            Assert.AreEqual(MenuScreen.Title, MenuScreens.Current);
            Assert.IsFalse(menu.Settings.gameObject.activeSelf, "Back closed Settings");

            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("ar");
            yield return new WaitForSecondsRealtime(0.5f);
            var layout = menu.GetComponent<RtlLayout>();
            Assert.IsTrue(layout.Mirrored, "Arabic lays the menu out right to left");
            var logo = Object.FindFirstObjectByType<AnimatedLogo>().GetComponent<RectTransform>();
            Assert.AreEqual(1f, logo.anchorMin.x, 0.001f, "the logo moved to the upper right");
            int icons = 0;
            foreach (ThemedButton b in Object.FindObjectsByType<ThemedButton>(FindObjectsSortMode.None))
            {
                Transform icon = b.transform.Find("Face/Icon");
                if (icon == null || !b.isActiveAndEnabled) { continue; }
                RectTransform face = (RectTransform)icon.parent;
                Assert.Greater(((RectTransform)icon).position.x, face.position.x, $"{b.name}: in Arabic the icon sits on the right of the label");
                icons++;
            }
            Assert.Greater(icons, 0, "the title buttons with an icon");
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(layout.Mirrored);

            Assert.DoesNotThrow(() => menu.Quit());
        }

        [UnityTearDown]
        public IEnumerator LeaveAnEmptyScene()
        {
            MainMenuController.LoadBackdropInBatchMode = false;
            MainMenuController.QuitStopsPlayMode = true;
            yield return TestScenes.Restore();
        }
    }
}
