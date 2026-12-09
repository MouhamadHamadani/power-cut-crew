using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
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
    /// Bug (after Prompt 12): back in the main menu after a session (Pause > Leave, the host left, leaving from the shift summary) the cursor stayed locked and hidden,
    /// so nothing could be clicked. Each way back must leave a free, visible cursor and a menu whose Play and Settings buttons take a real EventSystem click.
    /// </summary>
    public class ReturnToMenuCursorTests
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

        /// <summary>A click where the pointer would land: a raycast at the control's centre must hit it first, then down, up and click go to it (like the input module).</summary>
        private static void Click(Selectable control, string what)
        {
            var rt = (RectTransform)control.transform;
            Canvas canvas = control.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            Assert.IsNotNull(EventSystem.current, "no EventSystem in the scene");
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

        private static IEnumerator PlaySolo()
        {
            TestScenes.Remember();
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 10f, "the main menu");
            NetSession.EnsureExists().StartHost(ConnectionMode.Local, true);
            yield return Until(() => ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned && Object.FindFirstObjectByType<ShiftHud>() != null && PauseMenu.Instance != null, 30f, "the street");
            yield return null;
            Assert.IsTrue(HumanInput.ShouldLockCursor, "playing: the game wants the cursor locked (the test would prove nothing otherwise; Unity itself ignores a lock without window focus in batch runs)");
        }

        private static IEnumerator LeaveThroughThePauseMenu()
        {
            PauseMenu.Instance.Open();
            yield return null;
            Click(Named("LeaveButton"), "Leave session");
        }

        /// <summary>Back in the menu: the cursor is free and visible, nothing holds the input, and Play and Settings take a click.</summary>
        private static IEnumerator TheMenuTakesClicks()
        {
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu" && Object.FindFirstObjectByType<MainMenuController>() != null, 15f, "the main menu after leaving");
            yield return null;
            yield return null;
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "the cursor is free in the menu");
            Assert.IsTrue(Cursor.visible, "the cursor is visible in the menu");
            Assert.IsFalse(HumanInput.UiCapture, "no captured UI left over");
            Assert.IsFalse(HumanInput.PauseOpen, "no pause left over");

            var menu = Object.FindFirstObjectByType<MainMenuController>();
            var play = Object.FindFirstObjectByType<NetPlayPanel>(FindObjectsInactive.Include);
            Assert.IsNotNull(play, "the play panel");
            if (play.IsOpen)
            {
                // after "the host left" the menu opens the play panel to say so; back to the title first
                menu.Back();
                yield return Until(() => !play.IsOpen, 5f, "the title after the message");
                yield return null;
            }
            Click(Named("PlayButton"), "Play");
            yield return Until(() => play.IsOpen, 5f, "the play panel after a click on Play");
            menu.Back();
            yield return Until(() => !play.IsOpen, 5f, "the title again");
            yield return null;
            Click(Named("SettingsButton"), "Settings");
            yield return Until(() => menu.Settings != null && menu.Settings.gameObject.activeSelf, 5f, "the settings after a click on Settings");
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "still free after the clicks");
        }

        [UnityTest]
        public IEnumerator PauseThenLeave_TheMenuHasAFreeCursor_AndPlayAndSettingsClick()
        {
            yield return PlaySolo();
            yield return LeaveThroughThePauseMenu();
            yield return TheMenuTakesClicks();
        }

        [UnityTest]
        public IEnumerator TheHostLeft_TheMenuHasAFreeCursor_AndPlayAndSettingsClick()
        {
            yield return PlaySolo();
            // the client's way back when the host goes away (one process cannot be a lone client of a host that quits): NetSession.ReturnToMenu with the host-left message
            MethodInfo back = typeof(NetSession).GetMethod("ReturnToMenu", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(back, "NetSession.ReturnToMenu");
            back.Invoke(NetSession.Instance, new object[] { DisconnectRules.ReasonHostLeft });
            yield return TheMenuTakesClicks();
        }

        [UnityTest]
        public IEnumerator LeavingFromTheShiftSummary_TheMenuHasAFreeCursor_AndPlayAndSettingsClick()
        {
            yield return PlaySolo();
            ShiftNet shift = ShiftNet.Instance;
            var hud = Object.FindFirstObjectByType<ShiftHud>();
            Assert.IsTrue(shift.HostStart(), "the shift starts");
            yield return Until(() => shift.State == ShiftState.Running, 15f, "the shift to run");
            shift.HostDevEndNow();
            yield return Until(() => shift.State == ShiftState.Summary && hud.SummaryVisible, 10f, "the summary");
            Assert.IsTrue(HumanInput.UiCapture, "the summary holds the mouse");
            yield return LeaveThroughThePauseMenu();
            yield return TheMenuTakesClicks();
        }

        [UnityTearDown]
        public IEnumerator LeaveAnEmptyScene()
        {
            yield return TestScenes.Restore();
        }
    }
}
