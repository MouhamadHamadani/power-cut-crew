using System.Collections;
using System.Collections.Generic;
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
    /// Development tool for Prompt 15 part 2 (-shot growing -shotdir &lt;dir&gt;, a host with graphics, best with -shiftseconds 40 -notutorial -breakdowns off -hazards off):
    /// the street with 4 buildings and a vacant slot in the lobby, the Next shift panel, the new-building banner and the +4 % marker chip of shift 2, the street with all 7.
    /// </summary>
    public class GrowingStreetShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (LaunchArgs.Get("-shot") != "growing") { return; }
            var go = new GameObject("GrowingStreetShots");
            DontDestroyOnLoad(go);
            go.AddComponent<GrowingStreetShots>();
        }

        private Camera _cam;
        private string _dir;

        private IEnumerator Start()
        {
            _dir = LaunchArgs.Get("-shotdir");
            Directory.CreateDirectory(_dir);
            yield return LocalizationSettings.InitializationOperation;
            while (ShiftNet.Instance == null || ShiftNet.Instance.State != ShiftState.Lobby || GeneratorNet.Instance == null || NetPlayer.Local == null || BuildingNet.All.Count < 7) { yield return null; }
            yield return new WaitForSeconds(2f);
            ShiftNet shift = ShiftNet.Instance;
            Vector3 g = GeneratorNet.Instance.transform.position;
            Clear(g);
            Camera main = Camera.main;
            _cam = new GameObject("PhotoCam").AddComponent<Camera>();
            if (main != null) { _cam.CopyFrom(main); main.tag = "Untagged"; }
            _cam.depth = 50;
            _cam.tag = "MainCamera";
            _cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            MarkerOverlay.CameraOverride = _cam;
            if (HelpHud.Instance != null) { HelpHud.Instance.SetCardOpen(false); }

            // shift 1, the lobby: four buildings lit by the mains, three slots dark with their sockets covered
            Place(g + new Vector3(0f, 26f, -20f), g, 60f);
            yield return Both("p15_street_4");
            BuildingNet vacant = Building(4);
            Transform socket = vacant.Socket.transform;
            Vector3 toGen = g - socket.position; toGen.y = 0f; toGen.Normalize();
            Place(socket.position + toGen * 6.5f + Vector3.up * 2.4f, socket.position + Vector3.up * 3f, 60f);   // the covered socket and the dark windows above it
            yield return Both("p15_vacant_slot");

            // the summary of shift 1 and what shift 2 brings
            shift.HostStart();
            float until = Time.time + 300f;
            while (shift.State != ShiftState.Summary && Time.time < until) { yield return null; }
            yield return new WaitForSeconds(1.5f);
            yield return Both("p15_next_shift");

            // shift 2: the banner names the new building, the markers grow by 4 % with a chip for 30 s
            shift.HostAnotherShift();
            while (shift.State != ShiftState.Lobby) { yield return null; }
            yield return new WaitForSeconds(1f);
            Clear(g);   // the street reset brings the player back to the generator
            shift.HostStart();
            while (shift.State != ShiftState.Running) { yield return null; }
            Place(g + new Vector3(0f, 26f, -20f), g, 60f);   // every marker in view, each with its +4 % chip
            yield return Both("p15_newbuilding_banner", () => shift.Hud.Growth.ShowBanner());
            yield return new WaitForSeconds(2f);
            yield return Both("p15_marker_chip");

            // every slot open (the street of shift 5), back in the lobby where the mains light the windows
            while (shift.State != ShiftState.Summary && Time.time < until + 300f) { yield return null; }
            shift.HostAnotherShift();
            while (shift.State != ShiftState.Lobby) { yield return null; }
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer) { b.HostSetup(true, b.SubscriptionAmps, b.DemandFactor); } }
            yield return new WaitForSeconds(2f);
            Clear(g);
            Place(g + new Vector3(0f, 26f, -20f), g, 60f);
            yield return Both("p15_street_7");
            Debug.Log("[Shots] growing street screenshots done");
            Application.Quit();
        }

        /// <summary>The player out of every picture (no generator panel), the lobby legend off the street.</summary>
        private static void Clear(Vector3 generator)
        {
            NetPlayer.Local.Controller.Teleport(generator + new Vector3(0f, 0f, -30f), 0f);
            if (HelpHud.Instance != null) { HelpHud.Instance.HideLegend(); }
        }

        private static BuildingNet Building(int index)
        {
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Index == index) { return b; } }
            return null;
        }

        private void Place(Vector3 position, Vector3 lookAt, float fov)
        {
            _cam.transform.position = position;
            _cam.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            _cam.fieldOfView = fov;
        }

        /// <summary>The same picture in English and Arabic (after switching, <paramref name="again"/> redraws what is formatted once, like the banner).</summary>
        private IEnumerator Both(string name, System.Action again = null)
        {
            foreach (string code in new[] { "en", "ar" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return new WaitForSeconds(0.8f);
                again?.Invoke();
                yield return new WaitForSeconds(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{name}_{code}.png"));
                yield return new WaitForSeconds(0.3f);
            }
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
        }
    }
}
