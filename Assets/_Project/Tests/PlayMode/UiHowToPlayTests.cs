using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using PowerCutCrew.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// How to Play (Prompt 15 part 3): it opens from the main menu and from the pause menu with a real click, every page has its picture, text and callouts,
    /// Next and Previous walk all seven pages, the last page's Replay tutorial clears the saved flag (through Shift's TutorialController.Replay), and Back
    /// returns to the menu it came from. (Named to sort after the Net* fixtures: it starts the real game.)
    /// </summary>
    public class UiHowToPlayTests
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

        /// <summary>A click where the pointer would land: the top raycast hit at the control's centre must be the control.</summary>
        private static void Click(Selectable control, string what)
        {
            var rt = (RectTransform)control.transform;
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            var data = new PointerEventData(EventSystem.current) { position = centre, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, $"{what}: nothing is hit at {centre}");
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.AreEqual(control.gameObject, handler, $"{what}: the top hit at its centre is '{hits[0].gameObject.name}'");
            data.pointerPressRaycast = data.pointerCurrentRaycast = hits[0];
            data.pointerPress = handler;
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
        }

        private static Button Named(string name)
        {
            foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None)) { if (b.name == name && b.isActiveAndEnabled) { return b; } }
            Assert.Fail("no active button " + name);
            return null;
        }

        /// <summary>Every page from the first with Next, one step back with Previous, Replay tutorial on the last page only.</summary>
        private static IEnumerator WalkThePages(HowToPlayPanel panel)
        {
            Assert.AreEqual(7, panel.PageCount, "seven pages");
            Assert.AreEqual(0, panel.Page, "it opens on the first page");
            for (int i = 0; i < panel.PageCount; i++)
            {
                yield return null;
                Assert.AreEqual(i, panel.Page);
                var picture = panel.GetComponentInChildren<RawImage>();
                Assert.IsNotNull(picture.texture, $"page {i + 1} has its picture");
                Assert.Greater(panel.CalloutCount, 0, $"page {i + 1} has callouts");
                Assert.AreEqual(i == panel.PageCount - 1, panel.ReplayVisible, $"page {i + 1}: Replay tutorial only on the last page");
                if (i < panel.PageCount - 1) { Click(Named("NextButton"), $"Next on page {i + 1}"); }
            }
            Click(Named("PreviousButton"), "Previous on the last page");
            yield return null;
            Assert.AreEqual(panel.PageCount - 2, panel.Page, "Previous goes back one page");
            Click(Named("NextButton"), "Next back to the last page");
            yield return null;

            GameSettings.TutorialSeen = true;
            Click(Named("ReplayButton"), "Replay tutorial");
            yield return null;
            Assert.IsFalse(GameSettings.TutorialSeen, "Replay tutorial clears the saved flag: the tutorial runs at the next shift");
        }

        private bool _seen;
        private int _tips;

        [UnitySetUp]
        public IEnumerator RememberTheSavedFlag()
        {
            _seen = GameSettings.TutorialSeen;
            _tips = GameSettings.TutorialTipsSeen;
            TestScenes.Remember();
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu" && Object.FindFirstObjectByType<MainMenuController>() != null, 10f, "the main menu");
            yield return null;
        }

        [UnityTest]
        public IEnumerator FromTheMainMenu_EveryPageOpens_ReplayClearsTheTutorialFlag_BackReturnsToTheTitle()
        {
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            Click(Named("HowToPlayButton"), "How to Play");
            yield return Until(() => menu.HowTo != null && menu.HowTo.gameObject.activeSelf, 5f, "How to Play after a click");
            Assert.AreEqual(MenuScreen.HowToPlay, MenuScreens.Current);
            yield return WalkThePages(menu.HowTo);
            menu.Back();   // what Escape and gamepad East do
            yield return null;
            Assert.IsFalse(menu.HowTo.gameObject.activeSelf, "Back closes How to Play");
            Assert.AreEqual(MenuScreen.Title, MenuScreens.Current, "back on the title");
            Assert.IsTrue(Named("HowToPlayButton").isActiveAndEnabled);
        }

        [UnityTest]
        public IEnumerator FromThePauseMenu_EveryPageOpens_BackReturnsToThePauseMenu()
        {
            NetSession.EnsureExists().StartHost(ConnectionMode.Local, true);
            yield return Until(() => ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned && PauseMenu.Instance != null, 30f, "the street");
            yield return null;
            PauseMenu.Instance.Open();
            yield return null;
            Click(Named("HowToPlayButton"), "How to Play in the pause menu");
            yield return Until(() => PauseMenu.Instance.HowTo.gameObject.activeSelf, 5f, "How to Play from the pause menu");
            Assert.IsFalse(PauseMenu.Instance.IsOpen, "the pause buttons hide under the pages");
            yield return WalkThePages(PauseMenu.Instance.HowTo);
            Click(Named("BackButton"), "Back");
            yield return null;
            Assert.IsFalse(PauseMenu.Instance.HowTo.gameObject.activeSelf, "Back closes How to Play");
            Assert.IsTrue(PauseMenu.Instance.IsOpen, "back on the pause menu");
            PauseMenu.Instance.Close();
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            GameSettings.TutorialSeen = _seen;
            GameSettings.TutorialTipsSeen = _tips;
            yield return TestScenes.Restore();
        }
    }
}
