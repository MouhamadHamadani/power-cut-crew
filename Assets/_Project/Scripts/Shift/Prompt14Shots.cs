using System.Collections;
using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Core;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// Development tool for Prompt 14 (-shot p14 -shotdir &lt;dir&gt;, a host with graphics; start one bot client with -pitchcycle after it): the clipboard at 1, 2 and 3 m, an Angry marker
    /// behind the generator panel with and without the fade, what another player holds (wrench, plug, extinguisher, can) and how the look pitch moves the hands, first person and from outside.
    /// </summary>
    public class Prompt14Shots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (LaunchArgs.Get("-shot") != "p14" && LaunchArgs.Get("-shot") != "p14light") { return; }
            var go = new GameObject("Prompt14Shots");
            DontDestroyOnLoad(go);
            go.AddComponent<Prompt14Shots>();
        }

        private Camera _cam;
        private readonly List<(Camera cam, string tag)> _tags = new List<(Camera, string)>();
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
            foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (other != _cam) { _tags.Add((other, other.tag)); other.tag = "Untagged"; } }
            _cam.tag = "MainCamera";
            yield return new WaitForSeconds(2f);
            HideLegend();   // the legend covers the lower half of every picture
            if (LaunchArgs.Get("-shot") == "p14light") { yield return LightShots(); Debug.Log("[Shots] flashlight screenshots done"); Application.Quit(); yield break; }

            yield return Clipboard();
            yield return MarkerOverlap();

            NetPlayer remote = null;
            float until = Time.time + 90f;
            while (Time.time < until && remote == null)
            {
                foreach (NetPlayer p in NetPlayer.ByClient.Values) { if (p != null && p != NetPlayer.Local) { remote = p; } }
                yield return null;
            }
            yield return Holds(remote);
            yield return Pitch(remote);
            Debug.Log("[Shots] prompt 14 screenshots done");
            Application.Quit();
        }

        // ---------- the flashlight (-shot p14light; bots start the shift and play) ----------

        private IEnumerator LightShots()
        {
            ShiftNet shift = ShiftNet.Instance;
            NetPlayer me = NetPlayer.Local;
            Vector3 g = GeneratorNet.Instance.transform.position;
            FirstPerson(true);
            me.Controller.Teleport(g + new Vector3(0f, 0f, -9f), 0f);
            float until = Time.time + 120f;
            while (shift.State != ShiftState.Running && Time.time < until) { if (shift.State == ShiftState.Lobby && Time.time > until - 100f) { shift.HostStart(); } yield return null; }
            yield return new WaitForSeconds(4f);
            me.Controller.DevPitch = 8f;
            var light = me.GetComponentInChildren<PowerCutCrew.Characters.PlayerFlashlight>();
            yield return Both("p14light_off");
            if (light != null && light.Model != null) { light.Model.Toggle(); }
            yield return new WaitForSeconds(1f);
            yield return Both("p14light_on");
            // look along the street, then at the generator
            me.Controller.Teleport(g + new Vector3(0f, 0f, -2f), 0f);
            yield return new WaitForSeconds(1f);
            yield return Both("p14light_street");
            // wait for a building the bots powered
            float wait = Time.time + 150f;
            while (Time.time < wait && !AnyPowered()) { yield return null; }
            yield return new WaitForSeconds(2f);
            if (light != null && light.Model != null && light.Model.Wanted) { light.Model.Toggle(); }
            yield return new WaitForSeconds(1f);
            yield return Both("p14light_powered_off");
            if (light != null && light.Model != null) { light.Model.Toggle(); }
            yield return new WaitForSeconds(1f);
            yield return Both("p14light_powered_on");
            // hands full: pick up a can and pour: the light goes off with a hint
            FuelCan can = null;
            foreach (FuelCan c in FuelCan.All) { if (c != null && !c.Item.IsHeld) { can = c; break; } }
            if (can != null && can.Item.HostGrab(me.PlayerId))
            {
                can.HostSet(20f);
                float end = Time.time + 1.5f;
                while (Time.time < end) { can.HostPouring(PowerCutCrew.Fuel.PourTarget.Ground); yield return null; }
                yield return One("p14light_hands_busy");
            }
            // a flat battery
            if (light != null && light.Model != null) { yield return Both("p14light_battery_state"); }
            // what the other crew members see of it
            me.Controller.Teleport(g + new Vector3(0f, 0f, -6f), 0f);
            yield return new WaitForSeconds(8f);
            yield return One("p14light_remote_beams");
        }

        private static bool AnyPowered()
        {
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Powered && b.Requesting) { return true; } }
            return false;
        }

        // ---------- the clipboard ----------

        private IEnumerator Clipboard()
        {
            Transform board = ShiftNet.Instance.transform;
            foreach (float d in new[] { 1f, 2f, 3f })
            {
                // the paper faces the manager's -z
                Vector3 eye = board.TransformPoint(new Vector3(0.15f, 1.55f, -d));
                Place(eye, board.TransformPoint(new Vector3(0f, 1.05f, 0f)), 60f);
                yield return Both($"p14_clipboard_{d:0}m");
            }
            Place(board.TransformPoint(new Vector3(2.5f, 1.2f, 0f)), board.TransformPoint(new Vector3(0f, 1.05f, 0f)), 40f);
            yield return One("p14_clipboard_side");
        }

        // ---------- an Angry marker behind the generator panel ----------

        private IEnumerator MarkerOverlap()
        {
            var panel = FindFirstObjectByType<GeneratorPanel>();
            BuildingNet building = null;
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Index == 1) { building = b; } }
            if (panel == null || building == null) { Debug.Log("[Shots] no panel or building for the overlap shot"); yield break; }
            building.HostDevAngry(true);
            // the marker's anchor goes onto the panel for the picture, so the overlap is exact whatever the camera sees
            Transform anchor = building.GetComponentInChildren<BuildingMarker>().transform;
            Vector3 anchorHome = anchor.position;
            Vector3 p = panel.transform.position;
            anchor.position = p + Vector3.down * 0.25f;
            Place(p + (panel.transform.forward * -1f + Vector3.right * 0.8f).normalized * 3.2f, p, 60f);
            yield return new WaitForSeconds(1f);
            ScreenAvoid.Enabled = false;
            yield return Both("p14_marker_before");
            ScreenAvoid.Enabled = true;
            yield return Both("p14_marker_after");
            anchor.position = anchorHome;
            building.HostDevAngry(false);
        }

        // ---------- what a player holds ----------

        private static NetworkPhysicsItem Find(string kind)
        {
            foreach (NetworkPhysicsItem i in NetworkPhysicsItem.All) { if (i != null && i.IsSpawned && i.IsServer && i.Kind == kind) { return i; } }
            return null;
        }

        private IEnumerator Holds(NetPlayer remote)
        {
            foreach (string kind in new[] { "wrench", "plug", "extinguisher", "can" })
            {
                NetworkPhysicsItem item = Find(kind);
                if (item == null) { Debug.Log("[Shots] no item " + kind); continue; }
                if (kind == "can") { item.GetComponent<FuelCan>().HostSet(20f); }
                // first person: the host's own player holds it
                NetPlayer me = NetPlayer.Local;
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                me.Controller.DevPitch = 0f;
                if (item.HostGrab(me.PlayerId))
                {
                    yield return new WaitForSeconds(1.2f);
                    FirstPerson(true);
                    yield return One($"p14_hold_{kind}_first_person");
                    FirstPerson(false);
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                }
                if (remote == null) { continue; }
                // what the other crew member sees
                NetworkPhysicsItem.HostReleaseAllHeldBy(remote.PlayerId);
                if (item.HostGrab(remote.PlayerId))
                {
                    yield return new WaitForSeconds(1.2f);
                    Debug.Log($"[Shots] {kind}: the item is {Vector3.Distance(item.transform.position, remote.HandPoint(item.CurrentHoldStyle).position) * 100f:F1} cm from the hand point");
                    foreach ((string view, Vector3 offset) in new[] { ("front", new Vector3(0.6f, 0.1f, 1.8f)), ("side", new Vector3(1.8f, 0.1f, 0.2f)), ("back", new Vector3(0.4f, 0.4f, -1.8f)) })
                    {
                        FollowRemote(remote, offset, item.transform);
                        yield return One($"p14_hold_{kind}_other_{view}", () => FollowRemote(remote, offset, item.transform));
                    }
                    NetworkPhysicsItem.HostReleaseAllHeldBy(remote.PlayerId);
                }
            }
        }

        // ---------- the look pitch ----------

        private IEnumerator Pitch(NetPlayer remote)
        {
            NetPlayer me = NetPlayer.Local;
            foreach (string kind in new[] { "none", "wrench", "can" })
            {
                NetworkPhysicsItem item = kind == "none" ? null : Find(kind);
                if (kind == "can") { item.GetComponent<FuelCan>().HostSet(30f); }
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                if (remote != null) { NetworkPhysicsItem.HostReleaseAllHeldBy(remote.PlayerId); }
                if (item != null) { item.HostGrab(me.PlayerId); }
                foreach (float pitch in new[] { -60f, 0f, 60f, 80f })
                {
                    me.Controller.DevPitch = pitch;
                    yield return new WaitForSeconds(1.2f);
                    FirstPerson(true);
                    yield return One($"p14_pitch_{kind}_{pitch:+0;-0;0}_first_person");
                    FirstPerson(false);
                }
                me.Controller.DevPitch = null;
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                if (remote == null) { continue; }
                if (item != null) { item.HostGrab(remote.PlayerId); }
                foreach (float pitch in new[] { -60f, 0f, 60f, 80f })
                {
                    float end = Time.time + 25f;
                    while (Time.time < end && Mathf.Abs(remote.LookPitch - pitch) > 5f) { yield return null; }
                    Vector3 offset = new Vector3(2.4f, 0.4f, 0.3f);
                    FollowRemote(remote, offset);
                    yield return One($"p14_pitch_{kind}_{pitch:+0;-0;0}_other", () => FollowRemote(remote, offset));
                }
                NetworkPhysicsItem.HostReleaseAllHeldBy(remote.PlayerId);
            }
        }

        /// <summary>The photo camera next to a crew member (the offset is in their own right / up / forward axes), looking at their chest.</summary>
        private void FollowRemote(NetPlayer p, Vector3 offset, Transform item = null)
        {
            Transform t = p.transform;
            Vector3 pos = t.position + t.right * offset.x + Vector3.up * (1.2f + offset.y) + t.forward * offset.z;
            Vector3 look = t.position + Vector3.up * 1.2f;
            if (item != null) { look = (look + item.position) * 0.5f; }
            Place(pos, look, item != null ? 45f : 50f);
        }

        // ---------- helpers ----------

        /// <summary>The player's own camera takes the picture (first person), or the photo camera does.</summary>
        private void FirstPerson(bool on)
        {
            _cam.enabled = !on;
            _cam.tag = on ? "Untagged" : "MainCamera";
            foreach ((Camera cam, string tag) in _tags) { if (cam != null) { cam.tag = on ? tag : "Untagged"; } }
            MarkerOverlay.CameraOverride = on ? null : _cam;
        }

        private static void HideLegend()
        {
            if (HelpHud.Instance == null) { return; }
            var field = typeof(HelpHud).GetField("_legend", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null && field.GetValue(HelpHud.Instance) is GameObject legend) { legend.SetActive(false); }
            HelpHud.Instance.SetCardOpen(false);
        }

        private void Place(Vector3 position, Vector3 lookAt, float fov)
        {
            _cam.transform.position = position;
            _cam.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            _cam.fieldOfView = fov;
        }

        private IEnumerator One(string name, System.Action everyFrame = null)
        {
            for (int i = 0; i < 20; i++) { everyFrame?.Invoke(); yield return null; }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            for (int i = 0; i < 6; i++) { everyFrame?.Invoke(); yield return null; }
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
