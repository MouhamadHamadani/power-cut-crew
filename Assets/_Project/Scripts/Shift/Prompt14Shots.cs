using System.Collections;
using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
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

            string only = LaunchArgs.Get("-shotitems");   // e.g. "plug": retake only those holds (no clipboard, markers or pitch)
            if (only == null) { yield return Clipboard(); }
            if (only == null) { yield return MarkerOverlap(); }

            NetPlayer remote = null;
            float until = Time.time + 90f;
            while (Time.time < until && remote == null)
            {
                foreach (NetPlayer p in NetPlayer.ByClient.Values) { if (p != null && p != NetPlayer.Local) { remote = p; } }
                yield return null;
            }
            yield return Holds(remote, only);
            if (only == null) { yield return Pitch(remote); }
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
            yield return Both("p15light_off");
            if (light != null && light.Model != null) { light.Model.Toggle(); }
            yield return new WaitForSeconds(1f);
            yield return Both("p15light_on");
            // look along the street, then at the generator
            me.Controller.Teleport(g + new Vector3(0f, 0f, -2f), 0f);
            yield return new WaitForSeconds(1f);
            yield return Both("p15light_street");
            // wait for a building the bots powered
            float wait = Time.time + 150f;
            while (Time.time < wait && !AnyPowered()) { yield return null; }
            yield return new WaitForSeconds(2f);
            BuildingNet powered = null;
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Powered && b.Requesting) { powered = b; break; } }
            Vector3 viewFrom = powered != null ? powered.transform.position - powered.transform.forward * 9f : g + new Vector3(0f, 0f, -9f);
            Vector3 viewAt = powered != null ? powered.transform.position : g;
            Look(me, viewFrom, viewAt);
            yield return new WaitForSeconds(0.5f);
            if (light != null && light.Model != null && light.Model.Wanted) { light.Model.Toggle(); }
            yield return new WaitForSeconds(1f);
            yield return Both("p15light_powered_off");
            if (light != null && light.Model != null) { light.Model.Toggle(); }
            yield return new WaitForSeconds(1f);
            yield return Both("p15light_powered_on");
            // hands full: pick up a can and pour: the light goes off with a hint
            FuelCan can = null;
            foreach (FuelCan c in FuelCan.All) { if (c != null && !c.Item.IsHeld) { can = c; break; } }
            if (can != null && can.Item.HostGrab(me.PlayerId))
            {
                Look(me, g + new Vector3(0f, 0f, -4f), g + new Vector3(0f, 0.6f, 0f));
                can.HostSet(20f);
                float end = Time.time + 1.5f;
                while (Time.time < end) { can.HostPouring(PowerCutCrew.Fuel.PourTarget.Ground); yield return null; }
                yield return One("p15light_hands_busy");
            }
            // a can in the hands (not pouring) with the light on: the beam must reach past it, to the street, not stop on the can in front of the camera
            if (can != null && can.Item.IsHeld)
            {
                Look(me, viewFrom, viewAt);
                me.Controller.DevPitch = 3f;
                can.HostPouring(PowerCutCrew.Fuel.PourTarget.None);   // not pouring: one hand, the light may shine
                if (light != null && light.Model != null && !light.Model.Wanted) { light.Model.Toggle(); }
                yield return new WaitForSeconds(1.5f);
                Vector3 aimHeld = PowerCutCrew.Characters.PlayerFlashlight.AimPoint(me.Controller.CameraTarget.position, me.Controller.CameraTarget.forward, 40f);
                Debug.Log($"[Shots] aim with the can held: {aimHeld} (eye {me.Controller.CameraTarget.position}), light shining {light != null && light.Shining}, can held {can.Item.IsHeld}");
                yield return Both("p15light_can_held_aim");
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                yield return new WaitForSeconds(1f);
                Vector3 aimFree = PowerCutCrew.Characters.PlayerFlashlight.AimPoint(me.Controller.CameraTarget.position, me.Controller.CameraTarget.forward, 40f);
                Debug.Log($"[Shots] aim with empty hands: {aimFree}, difference {Vector3.Distance(aimHeld, aimFree):F2} m");
                yield return Both("p15light_no_can_aim");
            }
            // a flat battery
            if (light != null && light.Model != null) { yield return Both("p15light_battery_state"); }
            // what the other crew members see of it
            me.Controller.Teleport(g + new Vector3(0f, 0f, -6f), 0f);
            yield return new WaitForSeconds(8f);
            yield return One("p15light_remote_beams");
        }

        /// <summary>The player stands here, looking at that point (level).</summary>
        private static void Look(NetPlayer me, Vector3 from, Vector3 at)
        {
            Vector3 d = at - from; d.y = 0f;
            me.Controller.Teleport(from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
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
                yield return Both($"p15_clipboard_{d:0}m");
            }
            Place(board.TransformPoint(new Vector3(2.5f, 1.2f, 0f)), board.TransformPoint(new Vector3(0f, 1.05f, 0f)), 40f);
            yield return One("p15_clipboard_side");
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
            yield return Both("p15_marker_before");
            ScreenAvoid.Enabled = true;
            yield return Both("p15_marker_after");
            anchor.position = anchorHome;
            building.HostDevAngry(false);
        }

        // ---------- what a player holds ----------

        private static NetworkPhysicsItem Find(string kind)
        {
            foreach (NetworkPhysicsItem i in NetworkPhysicsItem.All) { if (i != null && i.IsSpawned && i.IsServer && i.Kind == kind) { return i; } }
            return null;
        }

        private IEnumerator Holds(NetPlayer remote, string only = null)
        {
            foreach (string label in new[] { "wrench", "plug", "extinguisher", "can", "can_pouring" })
            {
                if (only != null && System.Array.IndexOf(only.Split(','), label) < 0) { continue; }
                string kind = label == "can_pouring" ? "can" : label;
                bool pouring = label == "can_pouring";
                NetworkPhysicsItem item = Find(kind);
                if (item == null) { Debug.Log("[Shots] no item " + kind); continue; }
                if (kind == "can") { item.GetComponent<FuelCan>().HostSet(20f); }
                // a pouring can: the host's pour state is set every frame, as the pour button would (the pouring pose is two-handed)
                System.Action every = pouring ? (System.Action)(() => { var c = item.GetComponent<FuelCan>(); c.HostSet(20f); c.HostPouring(PourTarget.Ground); }) : null;
                // first person: the host's own player holds it
                NetPlayer me = NetPlayer.Local;
                NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                me.Controller.DevPitch = 0f;
                bool gotIt;
                if (label == "plug")
                {
                    // the real way: from the generator's reel (a raw HostGrab leaves the rope solver without its start state)
                    // outlet 0's reel: in Street_01 the outlet-1 rope snapped the moment its plug was taken (docs/DESIGN.md, open item)
                    CableReel reel = System.Array.Find(FindObjectsByType<CableReel>(FindObjectsSortMode.None), r => r.Outlet == 0);
                    // stand on the outlet's own side of the generator, facing it (from the far side the generator body is between the reel and the hand)
                    Vector3 o0 = GeneratorNet.Instance.Outlets[0].position, gc = GeneratorNet.Instance.transform.position;
                    Vector3 outward = o0 - gc; outward.y = 0f; outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.back;
                    Vector3 standAt = new Vector3(o0.x, gc.y, o0.z) + outward * 1.5f;
                    Debug.Log($"[Shots] generator at {gc:F2}, yaw {GeneratorNet.Instance.transform.eulerAngles.y:F0}; outlet 0 at {o0:F2}; standing at {standAt:F2} (the old spot, outlet z - 1.5, was {new Vector3(o0.x, gc.y, o0.z - 1.5f):F2})");
                    me.Controller.Teleport(standAt, Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg);
                    yield return new WaitForSeconds(0.5f);
                    if (reel != null) { me.RequestInteract(reel); }
                    float until = Time.time + 3f;
                    while (Time.time < until && NetworkPhysicsItem.HeldBy(me.PlayerId) == null) { yield return null; }
                    item = NetworkPhysicsItem.HeldBy(me.PlayerId) ?? item;   // the reel gives its own outlet's plug
                    gotIt = item.IsHeld;
                    Debug.Log($"[Shots] plug from the reel: held {gotIt} (reel found {reel != null})");
                    if (gotIt)
                    {
                        // the spring brings the plug from the reel to the hand: how long it takes, and how close it gets
                        Transform rh = me.HandPoint(HoldStyle.OneHandRight);
                        float t0 = Time.time, reached = -1f;
                        var trace = new System.Text.StringBuilder();
                        while (Time.time - t0 < 4f)
                        {
                            float gap = Vector3.Distance(item.Body.position, rh.position);
                            if (trace.Length < 600 && Time.frameCount % 15 == 0) { trace.Append($"{Time.time - t0:F2}s {gap * 100f:F0}cm; "); }
                            if (gap < 0.1f) { reached = Time.time - t0; break; }
                            yield return null;
                        }
                        CableNet heldCable = CableNet.ForOutlet(0);
                        {
                            // what holds the plug back: its hold joint, and what it touches
                            var joints = item.GetComponents<ConfigurableJoint>();
                            var touch = new System.Text.StringBuilder();
                            foreach (Collider c in Physics.OverlapSphere(item.Body.position, 0.25f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                if (c.attachedRigidbody == item.Body) { continue; }
                                touch.Append($"{c.transform.root.name}/{c.name} (layer {LayerMask.LayerToName(c.gameObject.layer)}, body {(c.attachedRigidbody != null ? c.attachedRigidbody.name + (c.attachedRigidbody.isKinematic ? " kinematic" : "") : "none")}); ");
                            }
                            foreach (ConfigurableJoint j in joints) { touch.Append($"joint to {(j.connectedBody != null ? j.connectedBody.name : "world")} at {(j.connectedBody != null ? j.connectedBody.position.ToString("F2") : "-")} spring {j.xDrive.positionSpring} max {j.xDrive.maximumForce}; "); }
                            Debug.Log($"[Shots] plug body at {item.Body.position:F2} (kinematic {item.Body.isKinematic}, mass {item.Body.mass}, layer {LayerMask.LayerToName(item.Body.gameObject.layer)}), hand {rh.position:F2}, HoldBody {(me.HoldBody != null ? me.HoldBody.position.ToString("F2") : "none")}; joints {joints.Length}; near: {touch}");
                        }
                        Debug.Log($"[Shots] plug to the hand: {(reached < 0f ? "not within 10 cm after 4 s" : $"within 10 cm after {reached:F2} s")}; now {Vector3.Distance(item.Body.position, rh.position) * 100f:F0} cm, cable {(heldCable != null ? heldCable.State.ToString() : "?")}, stretch {(heldCable != null ? heldCable.Stretch : 0f):P0}; {trace}");
                    }
                }
                else { gotIt = item.HostGrab(me.PlayerId); }
                if (gotIt)
                {
                    yield return Wait(1.2f, every);
                    FirstPerson(true);
                    {
                        Transform cam = me.Controller.CameraTarget;
                        Transform hp = me.HandPoint(item.CurrentHoldStyle);
                        Debug.Log($"[Shots] {label} first person: item in camera space {cam.InverseTransformPoint(item.transform.position):F2}, hand point in camera space {cam.InverseTransformPoint(hp.position):F2}, style {item.CurrentHoldStyle}, copy {(item.HeldCopy != null)}, body in camera space {cam.InverseTransformPoint(item.Body.position):F2}, visual root {(item.VisualRoot != null ? cam.InverseTransformPoint(item.VisualRoot.position).ToString("F2") : "none")}");
                    }
                    yield return One($"p15_hold_{label}_first_person", every);
                    me.Controller.DevPitch = 35f;   // looking down a little: what the hands and the item look like from above
                    yield return Wait(0.8f, every);
                    yield return One($"p15_hold_{label}_first_person_down", every);
                    me.Controller.DevPitch = 0f;
                    FirstPerson(false);
                    NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId);
                }
                if (remote == null) { continue; }
                if (label == "plug")
                {
                    // the other player takes outlet 0's plug the way its reel gives it (CableReel calls the same HostGrab); beyond the rope's slack length it would snap (designed), so only from close by
                    CableNet c0 = CableNet.ForOutlet(0);
                    float far = c0 != null ? Vector3.Distance(remote.transform.position, GeneratorNet.Instance.Outlets[0].position) : 99f;
                    Debug.Log($"[Shots] plug: the other player is {far:F1} m from outlet 0");
                    if (c0 == null || far > 8f) { Debug.Log("[Shots] plug: no second-player shot (the other player stands beyond the rope's slack length)"); continue; }
                    item = c0.Item;
                }
                // what the other crew member sees
                NetworkPhysicsItem.HostReleaseAllHeldBy(remote.PlayerId);
                if (!item.HostGrab(remote.PlayerId)) { Debug.Log($"[Shots] {label}: the other player could not take it (holds anything: {NetworkPhysicsItem.PlayerHoldsAnything(remote.PlayerId)}, held by {item.HolderClientId})"); }
                else
                {
                    // how long the item needs to reach the other player's hand (it is kinematic, following the hand point of a body that is itself replicated)
                    float grabbed = Time.time, close = -1f;
                    while (Time.time - grabbed < 8f && close < 0f)
                    {
                        every?.Invoke();
                        if (Vector3.Distance(item.transform.position, remote.HandPoint(item.CurrentHoldStyle).position) < 0.15f) { close = Time.time - grabbed; }
                        yield return null;
                    }
                    {
                        // is the gap the other player's walking speed (the item follows a body that is itself replicated), or does the item not follow?
                        Vector3 p0 = remote.transform.position; float t0 = Time.time, worst = 0f; float sum = 0f; int n = 0;
                        while (Time.time - t0 < 1.0f) { every?.Invoke(); float dd = Vector3.Distance(item.transform.position, remote.HandPoint(item.CurrentHoldStyle).position); worst = Mathf.Max(worst, dd); sum += dd; n++; yield return null; }
                        Debug.Log($"[Shots] {label}: over 1 s the other player moved {Vector3.Distance(remote.transform.position, p0):F2} m; item-to-hand gap mean {sum / Mathf.Max(1, n) * 100f:F0} cm, worst {worst * 100f:F0} cm");
                    }
                    yield return Wait(0.5f, every);
                    Debug.Log($"[Shots] {label}: reached the hand after {(close < 0f ? "never (8 s)" : close.ToString("F2") + " s")}; now {Vector3.Distance(item.transform.position, remote.HandPoint(item.CurrentHoldStyle).position) * 100f:F1} cm from the hand point");
                    foreach ((string view, Vector3 offset) in new[] { ("front", new Vector3(0.6f, 0.1f, 1.8f)), ("side", new Vector3(1.8f, 0.1f, 0.2f)), ("back", new Vector3(0.4f, 0.4f, -1.8f)) })
                    {
                        FollowRemote(remote, offset, item.transform);
                        yield return One($"p15_hold_{label}_other_{view}", () => { FollowRemote(remote, offset, item.transform); every?.Invoke(); });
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
                    yield return One($"p15_pitch_{kind}_{pitch:+0;-0;0}_first_person");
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
                    yield return One($"p15_pitch_{kind}_{pitch:+0;-0;0}_other", () => FollowRemote(remote, offset));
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

        private static IEnumerator Wait(float seconds, System.Action everyFrame)
        {
            float end = Time.time + seconds;
            while (Time.time < end) { everyFrame?.Invoke(); yield return null; }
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
