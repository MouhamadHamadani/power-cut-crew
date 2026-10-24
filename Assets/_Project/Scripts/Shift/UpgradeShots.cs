using System.Collections;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Economy;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Development tool for the docs (-shot upgrades -shotdir &lt;dir&gt;, on a host with graphics and no bot, with -money, -upgradelevels and a short -shiftseconds), each shot in English and
    /// Arabic: the legend with the heat icon, the generator panel with its new rating and outlets, the three cable tiers side by side, a cable warm, glowing and smoking (with its
    /// heat marker), the moment it melts, the summary with the melted-cables line, the shop (some cards affordable, some not) and the controls card. The host starts the shift, pulls the
    /// cord and plugs the cables itself, so the shots do not depend on bots or dice.
    /// </summary>
    public class UpgradeShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (LaunchArgs.Get("-shot") != "upgrades") { return; }
            var go = new GameObject("UpgradeShots");
            DontDestroyOnLoad(go);
            go.AddComponent<UpgradeShots>();
        }

        private Camera _cam;
        private string _dir;

        private IEnumerator Start()
        {
            _dir = LaunchArgs.Get("-shotdir");
            Directory.CreateDirectory(_dir);
            yield return LocalizationSettings.InitializationOperation;
            _cam = new GameObject("PhotoCam").AddComponent<Camera>();
            _cam.transform.SetParent(transform);
            _cam.depth = 50;
            _cam.fieldOfView = 60f;
            _cam.enabled = false;
            MarkerOverlay.CameraOverride = _cam;
            foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { other.tag = "Untagged"; }   // the generator's panel faces the photo camera
            _cam.tag = "MainCamera";

            while (ShiftNet.Instance == null || ShiftNet.Instance.State != ShiftState.Lobby || HelpHud.Instance == null || GeneratorNet.Instance == null || NetPlayer.Local == null)
            {
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            yield return Both("lobby_legend");

            ShiftNet shift = ShiftNet.Instance;
            GeneratorNet gen = GeneratorNet.Instance;
            shift.HostStart();
            while (shift.State != ShiftState.Running) { yield return null; }
            for (int i = 0; i < 12 && !gen.IsRunning; i++) { gen.HostPull(NetPlayer.Local.PlayerId); yield return new WaitForSeconds(0.3f); }
            yield return new WaitForSeconds(1.5f);

            // plug a cable into each of the first three sockets
            int plugged = 0;
            for (int outlet = 0; outlet < Mathf.Min(3, gen.OutletCount); outlet++)
            {
                CableNet cable = CableNet.ForOutlet(outlet);
                PowerSocket socket = PowerSocket.ById(outlet);
                if (cable == null || socket == null) { continue; }
                cable.Item.HostGrab(NetPlayer.Local.PlayerId);
                yield return new WaitForSeconds(0.2f);
                if (cable.HostPlugIn(socket)) { plugged++; }
                yield return new WaitForSeconds(0.4f);
            }
            Debug.Log($"[Shots] plugged {plugged} cables");
            yield return new WaitForSeconds(4f);   // the ropes settle

            // the generator panel: the new rating and the open outlets
            Transform g = gen.transform;
            Vector3 eye = g.position + new Vector3(1.8f, 2.2f, 4.6f);
            Place(eye, g.position + Vector3.up * 1.6f, 55f);
            _cam.enabled = true;
            yield return Both("upgrade_generator_panel");

            // the three tiers, side by side along the street
            Place(g.position + new Vector3(0f, 5.5f, 5.8f), g.position + new Vector3(0f, 0f, 1.2f), 70f);
            yield return Both("upgrade_cable_tiers");

            // one cable warming up, glowing, smoking
            CableNet hot = CableNet.ForOutlet(1) ?? CableNet.ForOutlet(0);
            if (hot != null)
            {
                Vector3 mid = hot.Bodies[hot.Bodies.Length / 2].position;
                foreach ((float heat, string name) in new[] { (50f, "upgrade_cable_warm"), (80f, "upgrade_cable_glowing"), (95f, "upgrade_cable_smoking") })
                {
                    hot.HostDevPinHeat(heat);
                    mid = hot.Bodies[hot.Bodies.Length / 2].position;
                    Place(mid + new Vector3(1.6f, 1.3f, 2.2f), mid, 48f);
                    yield return new WaitForSeconds(0.8f);
                    yield return Both(name);
                }
                // the heat marker on the screen-space marker system (it shows from heat 70)
                hot.HostDevPinHeat(85f);
                Aerial();
                yield return new WaitForSeconds(0.5f);
                yield return Both("upgrade_heat_marker");
                // the moment it melts: at the plug in its socket
                Vector3 plug = hot.transform.position;
                Place(plug + new Vector3(1.2f, 1.1f, 2.4f), plug, 50f);
                hot.HostDevPinHeat(-1f);
                yield return new WaitForSeconds(0.2f);
                yield return Both("upgrade_cable_melt", () => hot.HostDevMelt(), 0.15f);
            }
            _cam.enabled = false;

            // the summary and the shop
            shift.HostDevEndNow();
            while (shift.State != ShiftState.Summary) { yield return null; }
            yield return new WaitForSeconds(1.5f);
            Aerial();
            _cam.enabled = true;
            yield return Both("upgrade_summary");
            _cam.enabled = false;
            shift.Upgrades.HostSetShop(true);
            yield return new WaitForSeconds(0.8f);
            yield return Both("upgrade_shop");
            shift.Upgrades.HostSetShop(false);

            HelpHud.Instance.SetCardOpen(true);
            yield return new WaitForSeconds(0.5f);
            yield return Both("controls_card");
            HelpHud.Instance.SetCardOpen(false);
            Debug.Log("[Shots] upgrade screenshots done");
            Application.Quit();
        }

        private void Place(Vector3 position, Vector3 lookAt, float fov)
        {
            _cam.transform.position = position;
            _cam.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            _cam.fieldOfView = fov;
        }

        /// <summary>The whole street from above and behind the generator.</summary>
        private void Aerial()
        {
            var center = Vector3.zero;
            int n = 0;
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned) { center += b.transform.position; n++; } }
            if (n > 0) { center /= n; }
            center.y = 0f;
            Vector3 back = center.sqrMagnitude > 0.01f ? -center.normalized : Vector3.back;
            Place(back * 10f + Vector3.up * 12f, center + Vector3.up * 0.5f, 60f);
        }

        private IEnumerator Both(string name, System.Action trigger = null, float afterTrigger = 0.12f)
        {
            foreach (string code in new[] { "en", "ar" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return new WaitForSeconds(0.6f);
                if (trigger != null && code == "en") { trigger(); yield return new WaitForSeconds(afterTrigger); }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{name}_{code}.png"));
                yield return new WaitForSeconds(0.3f);
            }
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
        }
    }
}
