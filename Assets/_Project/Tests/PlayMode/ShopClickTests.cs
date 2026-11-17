using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Economy;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>
    /// Bug 3 (Prompt 11): the shop between shifts, through the real UI path of a solo game on Street_01: the summary's Shop button must be the top raycast hit at its centre,
    /// a click opens the shop, and a click on an affordable card buys it.
    /// </summary>
    public class ShopClickTests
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

        /// <summary>What the pointer would hit at the centre of this control, and a click there (pointer down, up, click on what was hit, like the input module does).</summary>
        private static GameObject Click(Selectable control, string what)
        {
            var rt = (RectTransform)control.transform;
            Canvas canvas = control.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            Assert.IsNotNull(EventSystem.current, "no EventSystem in the scene");
            var data = new PointerEventData(EventSystem.current) { position = centre, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, $"{what}: nothing is hit at {centre} (screen {Screen.width}x{Screen.height})");
            GameObject top = hits[0].gameObject;
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            var names = new List<string>();
            foreach (RaycastResult h in hits) { names.Add(h.gameObject.name + " (canvas order " + h.sortingOrder + ")"); }
            Assert.AreEqual(control.gameObject, handler, $"{what}: the top hit at its centre is '{top.name}', not the button. Hits: {string.Join(", ", names)}");
            data.pointerPressRaycast = data.pointerCurrentRaycast = hits[0];
            data.pointerPress = handler;
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
            return handler;
        }

        [UnityTest]
        public IEnumerator AfterAShift_TheShopButtonAndACardCanBeClicked_AndTheUpgradeIsBought()
        {
            SceneManager.LoadScene("Bootstrap");
            yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu", 10f, "the main menu");
            NetSession.EnsureExists().StartHost(ConnectionMode.Local, true);
            yield return Until(() => ShiftNet.Instance != null && ShiftNet.Instance.IsSpawned && Object.FindFirstObjectByType<ShiftHud>() != null
                && ShiftNet.Instance.Upgrades != null && ShiftNet.Instance.Upgrades.Model != null, 30f, "the street, the shift and the HUD");
            ShiftNet shift = ShiftNet.Instance;
            var hud = Object.FindFirstObjectByType<ShiftHud>();
            Assert.IsTrue(shift.HostStart(), "the shift starts");
            yield return Until(() => shift.State == ShiftState.Running, 15f, "the shift to run");
            shift.Upgrades.Wallet.Earn(1000f);
            shift.HostDevEndNow();
            yield return Until(() => shift.State == ShiftState.Summary && hud.SummaryVisible, 10f, "the summary");
            yield return Until(() => shift.Money >= 1000, 5f, "the wallet");
            yield return new WaitForSeconds(0.5f);

            Click(hud.ShopButton, "Shop button");
            yield return Until(() => hud.ShopVisible, 5f, "the shop to open after the click");
            yield return new WaitForSeconds(0.3f);

            ShopCard card = null;
            foreach (ShopCard c in hud.Shop.Cards) { if (c.State == PurchaseResult.Ok && c.Button.interactable) { card = c; break; } }
            Assert.IsNotNull(card, "an affordable card");
            int before = shift.Money;
            int level = shift.Upgrades.Model.Level(card.Id);
            Click(card.Button, "card " + UpgradeId.Name(card.Id));
            yield return Until(() => shift.Upgrades.Model.Level(card.Id) == level + 1, 5f, "the level to go up");
            yield return Until(() => shift.Money < before, 5f, "the wallet to drop");
        }

        [UnityTearDown]
        public IEnumerator LeaveAnEmptyScene()
        {
            if (NetSession.Instance != null) { NetSession.Instance.Shutdown(); }
            yield return null;
            Scene empty = SceneManager.CreateScene("EmptyAfterShopTest");
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty) { yield return SceneManager.UnloadSceneAsync(scene); }
            }
            foreach (var nm in Object.FindObjectsByType<Unity.Netcode.NetworkManager>(FindObjectsSortMode.None)) { Object.Destroy(nm.gameObject); }
            if (NetSession.Instance != null) { Object.Destroy(NetSession.Instance.gameObject); }
            yield return null;
        }
    }
}
