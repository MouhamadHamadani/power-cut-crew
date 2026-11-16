using System.Collections;
using System.IO;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Development tool for the docs (Prompt 10): -shot street -shotdir &lt;dir&gt; on a solo host with graphics and no bot. The host plays the moments itself (starts the shift,
    /// pulls the cord, plugs cables, forces a sputter) and photographs the dressed street: lit by the mains, in the blackout, powered again, flickering, and from above.
    /// Shots with markers and the legend are taken in English and Arabic.
    /// </summary>
    public class BetaShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            string shot = LaunchArgs.Get("-shot");
            if (shot != "street") { return; }
            var go = new GameObject("BetaShots");
            DontDestroyOnLoad(go);
            go.AddComponent<BetaShots>();
        }

        private Camera _cam;
        private string _dir;

        private IEnumerator Start()
        {
            _dir = LaunchArgs.Get("-shotdir");
            Directory.CreateDirectory(_dir);
            yield return LocalizationSettings.InitializationOperation;
            while (ShiftNet.Instance == null || ShiftNet.Instance.State != ShiftState.Lobby || GeneratorNet.Instance == null || NetPlayer.Local == null || BuildingNet.All.Count < 4)
            {
                yield return null;
            }
            // the photo camera takes over from the player's: same post-processing, free to stand anywhere
            Camera main = Camera.main;
            _cam = new GameObject("PhotoCam").AddComponent<Camera>();
            _cam.transform.SetParent(transform);
            if (main != null) { _cam.CopyFrom(main); }
            _cam.depth = 50;
            var data = _cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            MarkerOverlay.CameraOverride = _cam;
            foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (other != _cam) { other.tag = "Untagged"; } }
            _cam.tag = "MainCamera";
            yield return new WaitForSeconds(1.5f);

            ShiftNet shift = ShiftNet.Instance;
            GeneratorNet gen = GeneratorNet.Instance;
            Vector3 g = gen.transform.position;

            // the mains are on: the street as it is before the cut
            Place(g + new Vector3(0f, 1.7f, 14.5f), g + new Vector3(0f, 2.6f, 0f), 68f);
            yield return Both("street_lit");
            Place(g + new Vector3(-16f, 15f, 18f), g + new Vector3(2f, 1f, -2f), 60f);
            yield return One("street_lit_overview");
            BuildingNet barber = Building(2);
            if (barber != null)
            {
                Place(barber.transform.position - barber.transform.forward * 7f + Vector3.up * 2.2f, barber.transform.position + Vector3.up * 2.9f, 50f);
                yield return One("street_sign_closeup");
            }

            // the cut: generator off, everything dark
            shift.HostStart();
            while (shift.State != ShiftState.Running) { yield return null; }
            yield return new WaitForSeconds(3f);
            Place(g + new Vector3(0f, 1.7f, 14.5f), g + new Vector3(0f, 2.6f, 0f), 68f);
            yield return One("street_blackout");
            Place(g + new Vector3(-16f, 15f, 18f), g + new Vector3(2f, 1f, -2f), 60f);
            yield return One("street_blackout_overview");

            // the crew gets two buildings going
            for (int i = 0; i < 12 && !gen.IsRunning; i++) { gen.HostPull(NetPlayer.Local.PlayerId); yield return new WaitForSeconds(0.3f); }
            int plugged = 0;
            for (int outlet = 0; outlet < Mathf.Min(2, gen.OutletCount); outlet++)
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
            // wait until somebody wants power, so the markers have something to say
            float until = Time.time + 40f;
            while (Time.time < until && !AnyRequesting()) { yield return null; }
            yield return new WaitForSeconds(4f);
            Place(g + new Vector3(0f, 1.7f, 14.5f), g + new Vector3(0f, 2.6f, 0f), 68f);
            yield return Both("street_powered");
            Place(g + new Vector3(-16f, 15f, 18f), g + new Vector3(2f, 1f, -2f), 60f);
            yield return One("street_powered_overview");
            Place(g + new Vector3(3.2f, 1.6f, 3.6f), g + new Vector3(0f, 0.8f, 0f), 60f);
            yield return One("street_generator");

            // the engine sputters: the lights of the powered buildings blink
            BreakdownNet breakdowns = BreakdownNet.Instance;
            if (breakdowns != null && breakdowns.HostForce(BreakdownType.Sputter))
            {
                Place(g + new Vector3(0f, 1.7f, 14.5f), g + new Vector3(0f, 2.6f, 0f), 68f);
                // a frame inside a dip: the buildings are dark while the engine coughs
                float limit = Time.time + 8f;
                while (Time.time < limit && (gen.Model == null || !gen.InDip)) { yield return null; }
                yield return new WaitForSeconds(0.15f);
                yield return One("street_flicker");
            }
            Debug.Log("[Shots] street screenshots done");
            Application.Quit();
        }

        private static BuildingNet Building(int index)
        {
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Index == index) { return b; } }
            return null;
        }

        private static bool AnyRequesting()
        {
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Requesting) { return true; } }
            return false;
        }

        private void Place(Vector3 position, Vector3 lookAt, float fov)
        {
            _cam.transform.position = position;
            _cam.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            _cam.fieldOfView = fov;
        }

        private IEnumerator One(string name)
        {
            yield return new WaitForSeconds(0.5f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return new WaitForSeconds(0.3f);
        }

        private IEnumerator Both(string name)
        {
            foreach (string code in new[] { "en", "ar" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return new WaitForSeconds(0.6f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{name}_{code}.png"));
                yield return new WaitForSeconds(0.3f);
            }
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
        }
    }
}
