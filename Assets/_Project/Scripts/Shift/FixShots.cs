using System.Collections;
using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Development tool for Prompt 11 (-shot fixes -shotdir &lt;dir&gt;, a host with graphics; start two bot clients after it for the crew shot). Photographs what the five bug
    /// fixes changed: the neighbors of every building (lit and in the blackout), the pour stream (into the tank and a bad aim) and a fire from three angles (lit and night),
    /// the Arabic HUD with building markers, the generator panel and the controls card, the summary and the shop in both languages, and two crew members side by side.
    /// </summary>
    public class FixShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            string shot = LaunchArgs.Get("-shot");
            if (shot != "fixes" && shot != "pour") { return; }
            var go = new GameObject("FixShots");
            DontDestroyOnLoad(go);
            go.AddComponent<FixShots>();
        }

        private Camera _cam;
        private string _dir;

        private IEnumerator Start()
        {
            _dir = LaunchArgs.Get("-shotdir");
            Directory.CreateDirectory(_dir);
            yield return LocalizationSettings.InitializationOperation;
            while (ShiftNet.Instance == null || ShiftNet.Instance.State != ShiftState.Lobby || GeneratorNet.Instance == null || NetPlayer.Local == null || BuildingNet.All.Count < 4 || FuelCan.All.Count == 0)
            {
                yield return null;
            }
            Camera main = Camera.main;
            _cam = new GameObject("PhotoCam").AddComponent<Camera>();
            _cam.transform.SetParent(transform);
            if (main != null) { _cam.CopyFrom(main); }
            _cam.depth = 50;
            _cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            MarkerOverlay.CameraOverride = _cam;
            foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (other != _cam) { other.tag = "Untagged"; } }
            _cam.tag = "MainCamera";
            yield return new WaitForSeconds(2f);

            ShiftNet shift = ShiftNet.Instance;
            GeneratorNet gen = GeneratorNet.Instance;
            Vector3 g = gen.transform.position;
            if (LaunchArgs.Get("-shot") == "pour") { yield return PourDistances(shift, gen); yield break; }

            // ---- lit (the mains are on) ----
            Hud(false);
            yield return Neighbors("lit", g);
            yield return Pour("lit", gen);
            yield return Fire("lit", g);
            Hud(true);

            // ---- the blackout ----
            shift.HostStart();
            while (shift.State != ShiftState.Running) { yield return null; }
            for (int i = 0; i < 12 && !gen.IsRunning; i++) { gen.HostPull(NetPlayer.Local.PlayerId); yield return new WaitForSeconds(0.3f); }
            yield return new WaitForSeconds(3f);
            Hud(false);
            yield return Neighbors("night", g);
            yield return Pour("night", gen);
            yield return Fire("night", g);
            Hud(true);

            // Arabic numbers: markers over the buildings, the generator panel, the HUD
            float until = Time.time + 30f;
            while (Time.time < until && !AnyRequesting()) { yield return null; }
            Place(g + new Vector3(0f, 1.7f, 9f), g + new Vector3(0f, 2.4f, -4f), 70f);
            yield return Both("fix_hud_markers");
            Place(g + new Vector3(1.6f, 1.45f, 1.9f), g + new Vector3(0f, 0.95f, 0f), 50f);
            yield return Both("fix_generator_panel");
            HelpHud help = HelpHud.Instance;
            if (help != null)
            {
                help.SetCardOpen(true);
                yield return Both("fix_controls_card");
                help.SetCardOpen(false);
            }

            // two crew members side by side (the bot clients)
            yield return Crew();

            // the summary and the shop, with money to spend
            shift.Upgrades.Wallet.Earn(700f);
            shift.HostDevEndNow();
            while (shift.State != ShiftState.Summary) { yield return null; }
            yield return new WaitForSeconds(1.5f);
            Place(g + new Vector3(-16f, 15f, 18f), g + new Vector3(2f, 1f, -2f), 60f);
            yield return Both("fix_summary");
            shift.Upgrades.HostSetShop(true);
            yield return new WaitForSeconds(1f);
            yield return Both("fix_shop");
            Debug.Log("[Shots] fix screenshots done");
            Application.Quit();
        }

        private IEnumerator Neighbors(string light, Vector3 g)
        {
            foreach (BuildingDress d in FindObjectsByType<BuildingDress>(FindObjectsSortMode.None))
            {
                Vector3 b = d.transform.position, street = -d.transform.forward, side = d.transform.right;
                Vector3 look = b + Vector3.up * 4.5f + street * 1.5f;
                Place(g + Vector3.up * 1.7f, look, 60f);
                yield return One($"fix_neighbors_b{d.Index}_{light}_from_generator");
                Place(b + street * 7f + side * 3.5f + Vector3.up * 2.5f, look, 55f);
                yield return One($"fix_neighbors_b{d.Index}_{light}_close_left");
                Place(b + street * 6f - side * 4f + Vector3.up * 6f, look, 55f);
                yield return One($"fix_neighbors_b{d.Index}_{light}_close_right");
            }
        }

        /// <summary>The host's player stands at the tank with a can and pours (the amount drops like a real pour); then a bad aim three metres away.</summary>
        private IEnumerator Pour(string light, GeneratorNet gen)
        {
            FuelCan can = null;
            foreach (FuelCan c in FuelCan.All) { if (c != null && !c.Item.IsHeld) { can = c; break; } }
            if (can == null || !can.Item.HostGrab(NetPlayer.Local.PlayerId)) { yield break; }
            can.HostSet(18f);
            Vector3 g = gen.transform.position;
            foreach ((string name, Vector3 stand) in new[] { ("tank", g + new Vector3(0f, 0f, 1.05f)), ("bad_aim", g + new Vector3(0f, 0f, 3.6f)) })
            {
                NetPlayer.Local.Controller.Teleport(stand, 180f);
                float end = Time.time + 1.2f;
                while (Time.time < end) { can.HostTake(0.03f); yield return null; }
                Vector3 at = can.transform.position;
                var angles = new[] { ("front", new Vector3(0.6f, 0.1f, 2.6f)), ("side", new Vector3(2.6f, 0.1f, 0.3f)), ("high", new Vector3(-1.6f, 1.5f, 2.0f)) };
                foreach ((string view, Vector3 offset) in angles)
                {
                    Place(at + offset, new Vector3(at.x, at.y * 0.55f, at.z), 50f);
                    float shot = Time.time + 0.5f;
                    while (Time.time < shot) { can.HostTake(0.03f); yield return null; }
                    yield return OneWhile($"fix_pour_{name}_{light}_{view}", () => can.HostTake(0.03f));
                }
            }
            NetworkPhysicsItem.HostReleaseAllHeldBy(NetPlayer.Local.PlayerId);
            NetPlayer.Local.Controller.Teleport(gen.transform.position + new Vector3(-3f, 0f, 5f), 180f);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Prompt 12: the pour from 0.5, 2 and 6 m (into the tank and onto the ground), lit and at night, the pouring player's own view, and one real fire.</summary>
        private IEnumerator PourDistances(ShiftNet shift, GeneratorNet gen)
        {
            Vector3 g = gen.transform.position;
            foreach (string light in new[] { "lit", "night" })
            {
                if (light == "night")
                {
                    shift.HostStart();
                    while (shift.State != ShiftState.Running) { yield return null; }
                    yield return new WaitForSeconds(2.5f);
                }
                Hud(false);
                FuelCan can = null;
                foreach (FuelCan c in FuelCan.All) { if (c != null && !c.Item.IsHeld) { can = c; break; } }
                if (can == null || !can.Item.HostGrab(NetPlayer.Local.PlayerId)) { yield break; }
                can.HostSet(30f);
                foreach ((string where, Vector3 stand, PourTarget target) in new[] { ("tank", g + new Vector3(0f, 0f, 1.05f), PourTarget.Tank), ("ground", g + new Vector3(0f, 0f, 3.6f), PourTarget.Ground) })
                {
                    NetPlayer.Local.Controller.Teleport(stand, 180f);
                    System.Action pour = () => { can.HostPouring(target); can.HostTake(0.02f); };
                    float tip = Time.time + 0.8f;
                    while (Time.time < tip) { pour(); yield return null; }
                    Vector3 at = can.Item.VisualRoot.position;
                    foreach ((string range, float d) in new[] { ("close", 0.5f), ("mid", 2f), ("far", 6f) })
                    {
                        Vector3 dir = new Vector3(0.8f, 0.15f, 0.6f).normalized;
                        Place(at + dir * d, at + Vector3.down * Mathf.Min(0.4f, d * 0.2f), d < 1f ? 70f : 50f);
                        yield return OneWhile($"pour_{where}_{range}_{light}", pour);
                    }
                    // what the pouring player sees: their own camera
                    _cam.enabled = false;
                    MarkerOverlay.CameraOverride = null;
                    yield return OneWhile($"pour_{where}_first_person_{light}", pour);
                    _cam.enabled = true;
                    MarkerOverlay.CameraOverride = _cam;
                    float stop = Time.time + 0.6f;
                    while (Time.time < stop) { yield return null; }
                }
                NetworkPhysicsItem.HostReleaseAllHeldBy(NetPlayer.Local.PlayerId);
                // after the pour: the can lies on the ground, no stream
                yield return new WaitForSeconds(1f);
                Place(can.transform.position + new Vector3(0.9f, 0.6f, 0.9f), can.transform.position, 55f);
                yield return One($"pour_after_dropped_{light}");
                Hud(true);
            }
            yield return Fire("night", g);
            Debug.Log("[Shots] pour screenshots done");
            Application.Quit();
        }

        private IEnumerator Fire(string light, Vector3 g)
        {
            Hazards.HazardNet hazards = Hazards.HazardNet.Instance;
            if (hazards == null) { yield break; }
            Vector3 at = g + new Vector3(3f, 0f, 9.5f);
            hazards.HostSpill(at, 9f);
            yield return new WaitForSeconds(0.3f);
            hazards.HostSpark(at);
            yield return new WaitForSeconds(1.2f);
            var angles = new[] { ("front", new Vector3(0f, 1.6f, 5f)), ("side", new Vector3(4.5f, 1.2f, 0.5f)), ("low", new Vector3(-2.2f, 0.5f, 2.8f)) };
            foreach ((string view, Vector3 offset) in angles)
            {
                Place(at + offset, at + Vector3.up * 0.45f, 55f);
                yield return One($"fix_fire_{light}_{view}");
            }
            hazards.HostReset();
            yield return new WaitForSeconds(0.5f);
        }

        private IEnumerator Crew()
        {
            float until = Time.time + 60f;
            NetPlayer a = null, b = null;
            while (Time.time < until)
            {
                var others = new List<NetPlayer>();
                foreach (NetPlayer p in NetPlayer.ByClient.Values) { if (p != null && p != NetPlayer.Local) { others.Add(p); } }
                if (others.Count >= 2 && Vector3.Distance(others[0].transform.position, others[1].transform.position) < 3.5f) { a = others[0]; b = others[1]; break; }
                yield return null;
            }
            if (a == null)
            {
                Debug.Log("[Shots] no two crew members came close enough together");
                yield break;
            }
            Vector3 mid = (a.transform.position + b.transform.position) * 0.5f;
            Vector3 across = Vector3.Cross(b.transform.position - a.transform.position, Vector3.up).normalized;
            Place(mid + across * 4f + Vector3.up * 1.7f, mid + Vector3.up * 1f, 55f);
            yield return One("fix_crew_side_by_side");
            Place(mid - across * 4f + Vector3.up * 2.2f, mid + Vector3.up * 1f, 55f);
            yield return One("fix_crew_side_by_side_back");
        }

        private readonly List<Canvas> _hidden = new List<Canvas>();

        /// <summary>The screen-space HUD off (effect and neighbor pictures) or back on.</summary>
        private void Hud(bool on)
        {
            if (!on)
            {
                foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.enabled) { c.enabled = false; _hidden.Add(c); }
                }
                return;
            }
            foreach (Canvas c in _hidden) { if (c != null) { c.enabled = true; } }
            _hidden.Clear();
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

        /// <summary>A shot while something keeps happening every frame (the pour must not stop while the picture is taken).</summary>
        private IEnumerator OneWhile(string name, System.Action everyFrame)
        {
            for (int i = 0; i < 3; i++) { everyFrame(); yield return null; }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            for (int i = 0; i < 10; i++) { everyFrame(); yield return null; }
        }

        private IEnumerator Both(string name)
        {
            foreach (string code in new[] { "en", "ar" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return new WaitForSeconds(0.8f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"{name}_{code}.png"));
                yield return new WaitForSeconds(0.3f);
            }
            LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale("en");
        }
    }
}
