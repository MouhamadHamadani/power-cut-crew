using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Fuel;
using PowerCutCrew.Generator;
using PowerCutCrew.Hazards;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// The pictures of How to Play (Prompt 15 part 3): <c>-shot howto1</c> .. <c>-shot howto7 -shotdir dir</c>, a windowed 1280x720 host with graphics,
    /// best with <c>-notutorial -breakdowns off -shiftseconds 300</c> (howto7 also <c>-upgradelevels outlets=2,cable0=3,cable1=3,cable2=3,cable3=3</c>).
    /// Each run stages its page on a running night shift, hides every canvas (no text in the picture: the callouts are live UI), saves howto_N.jpg
    /// (at most 200 KB) and logs where each callout target lands as "[HowTo] callout key x y" (normalized, origin bottom left) for MenuSetup.
    /// </summary>
    public class HowToShots : MonoBehaviour
    {
        private const int MaxBytes = 200 * 1024;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            string shot = LaunchArgs.Get("-shot");
            if (shot == null || !shot.StartsWith("howto") || !int.TryParse(shot.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out int page)) { return; }   // howtomenu: UI's DevScreenshots
            var go = new GameObject("HowToShots");
            DontDestroyOnLoad(go);
            go.AddComponent<HowToShots>().Page = page;
        }

        public int Page;
        private Camera _cam;
        private Vector3 _g;

        private IEnumerator Start()
        {
            string shotDir = LaunchArgs.Get("-shotdir");
            Directory.CreateDirectory(shotDir);
            while (ShiftNet.Instance == null || ShiftNet.Instance.State != ShiftState.Lobby || GeneratorNet.Instance == null || NetPlayer.Local == null || BuildingNet.All.Count < 4) { yield return null; }
            yield return new WaitForSeconds(2f);
            ShiftNet shift = ShiftNet.Instance;
            GeneratorNet gen = GeneratorNet.Instance;
            _g = gen.transform.position;
            shift.HostStart();
            while (shift.State != ShiftState.Running) { yield return null; }
            yield return new WaitForSeconds(1f);
            yield return StartGenerator(gen);

            var callouts = new List<(string key, Vector3 at)>();
            switch (Page)
            {
                case 1:
                {
                    yield return Plug(0, 0);
                    yield return Plug(1, 1);
                    Away();
                    yield return new WaitForSeconds(1.5f);
                    Photo(_g + new Vector3(0f, 15f, -11f), _g + new Vector3(0f, 0f, 2f));
                    BuildingNet lit = null, dark = null;
                    foreach (BuildingNet b in BuildingNet.All)
                    {
                        if (b == null || !b.IsServer || !b.Active) { continue; }
                        if (b.Powered && lit == null) { lit = b; }
                        if (!b.Powered && (dark == null || b.Index == 3)) { dark = b; }
                    }
                    callouts.Add(("howto.p1.c1", _g + Vector3.up));
                    if (lit != null) { callouts.Add(("howto.p1.c2", lit.transform.position + Vector3.up * 3f)); }
                    if (dark != null) { callouts.Add(("howto.p1.c3", dark.transform.position + Vector3.up * 3f)); }
                    Debug.Log($"[HowTo] lit building {(lit != null ? lit.Index : -1)}, dark building {(dark != null ? dark.Index : -1)}");
                    break;
                }
                case 2:
                {
                    // first person: a can in one hand, the flashlight on the generator (pouring would take both hands and put the light out)
                    NetPlayer me = NetPlayer.Local;
                    Vector3 from = _g + new Vector3(-1.4f, 0f, -4.6f);
                    Vector3 d = _g - from; d.y = 0f;
                    me.Controller.Teleport(from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                    yield return new WaitForSeconds(0.5f);
                    FuelCan can = null;
                    foreach (FuelCan c in FuelCan.All) { if (c != null && c.IsServer && !c.Item.IsHeld) { can = c; break; } }
                    if (can != null) { can.Item.HostGrab(me.PlayerId); can.HostSet(15f); }
                    var light = me.GetComponentInChildren<PowerCutCrew.Characters.PlayerFlashlight>();
                    if (light != null && light.Model != null && !light.Model.Wanted) { light.Model.Toggle(); }
                    me.Controller.DevPitch = 10f;
                    yield return new WaitForSeconds(2f);
                    _cam = Camera.main;
                    callouts.Add(("howto.p2.c1", _g + new Vector3(0f, 0.9f, -0.6f)));
                    if (can != null) { callouts.Add(("howto.p2.c2", can.transform.position)); }
                    Debug.Log($"[HowTo] can {(can != null ? "held" : "missing")}, light {(light != null && light.Shining ? "shining" : "off")}");
                    break;
                }
                case 3:
                {
                    Away();
                    Transform cap = Find(gen.transform, "Tank"), cord = Find(gen.transform, "Knob");
                    var drum = Object.FindFirstObjectByType<PowerCutCrew.Fuel.FuelDrum>();
                    Photo(_g + new Vector3(2.6f, 2.0f, -3.4f), _g + new Vector3(-0.3f, 0.6f, 0f));
                    callouts.Add(("howto.p3.c1", cap != null ? cap.position : _g + Vector3.up * 1.2f));
                    callouts.Add(("howto.p3.c2", cord != null ? cord.position : _g + new Vector3(0.6f, 0.8f, 0f)));
                    if (drum != null) { callouts.Add(("howto.p3.c3", drum.transform.position + Vector3.up * 0.6f)); }
                    break;
                }
                case 4:
                {
                    yield return Plug(0, 0);
                    Away();
                    BuildingNet b = Building(0);
                    Vector3 sock = b.Socket.transform.position;
                    Vector3 dir = sock - _g; dir.y = 0f; dir.Normalize();
                    Photo(_g - dir * 3.5f + Vector3.up * 3.2f + Vector3.Cross(Vector3.up, dir) * 1.5f, Vector3.Lerp(_g, sock, 0.5f));
                    callouts.Add(("howto.p4.c1", gen.GetComponentsInChildren<CableReel>(true)[1].transform.position));
                    callouts.Add(("howto.p4.c2", sock + Vector3.up * 0.3f));
                    callouts.Add(("howto.p4.c3", Vector3.Lerp(gen.Outlets[0].position, sock, 0.5f)));
                    break;
                }
                case 5:
                {
                    yield return Plug(0, 0);
                    Away();
                    // the powered building and the nearest empty slot, seen from across the street
                    BuildingNet lit = Building(0), vacant = null;
                    foreach (BuildingNet b in BuildingNet.All)
                    {
                        if (b == null || !b.IsServer || b.Active) { continue; }
                        if (vacant == null || (b.transform.position - lit.transform.position).sqrMagnitude < (vacant.transform.position - lit.transform.position).sqrMagnitude) { vacant = b; }
                    }
                    if (vacant == null) { vacant = Building(1); }
                    Vector3 mid = (lit.transform.position + vacant.transform.position) * 0.5f;
                    Vector3 face = lit.transform.forward + vacant.transform.forward; face.y = 0f; face.Normalize();
                    float span = Vector3.Distance(lit.transform.position, vacant.transform.position);
                    Vector3 eye = mid - face * Mathf.Max(10f, span * 1.1f) + Vector3.up * 4f;
                    if (Vector3.Dot(_g - mid, -face) < 0f) { eye = mid + face * Mathf.Max(10f, span * 1.1f) + Vector3.up * 4f; }   // stand on the street side
                    Photo(eye, mid + Vector3.up * 3.5f, 65f);
                    callouts.Add(("howto.p5.c1", lit.transform.position + Vector3.up * 5f));
                    callouts.Add(("howto.p5.c2", vacant.transform.position + Vector3.up * 5f));
                    break;
                }
                case 6:
                {
                    BreakdownNet.Instance.HostForce(BreakdownType.Sputter);
                    Vector3 spill = _g + new Vector3(-0.8f, 0f, -2.2f);
                    HazardNet.Instance.HostSpill(spill, 4f);
                    yield return new WaitForSeconds(0.5f);
                    HazardNet.Instance.HostSpark(spill);
                    Away();
                    yield return new WaitForSeconds(2.5f);
                    Photo(_g + new Vector3(-0.2f, 2.8f, -5.2f), _g + new Vector3(0f, 0.5f, -1f));
                    Transform crate = Find(gen.transform, "SparesCrate");
                    NetworkPhysicsItem ext = Item(Extinguisher.Kind);
                    callouts.Add(("howto.p6.c1", WrenchItem.Instance != null ? WrenchItem.Instance.transform.position : _g + Vector3.up));
                    if (crate != null) { callouts.Add(("howto.p6.c2", crate.position + Vector3.up * 0.3f)); }
                    if (ext != null) { callouts.Add(("howto.p6.c3", ext.transform.position + Vector3.up * 0.3f)); }
                    callouts.Add(("howto.p6.c4", spill + Vector3.up * 0.4f));
                    break;
                }
                case 7:
                {
                    // every outlet into the nearest free socket its rope reaches (12 m of rope: a socket further than ~12 m snaps it, as in the game)
                    var near = new List<BuildingNet>();
                    foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Active && b.Socket != null) { near.Add(b); } }
                    near.Sort((a, b) => Vector3.Distance(a.Socket.transform.position, _g).CompareTo(Vector3.Distance(b.Socket.transform.position, _g)));
                    for (int o = 0; o < Mathf.Min(gen.OutletCount, 4); o++)
                    {
                        // a rope can snag on the cables already plugged and snap on the way: then the next socket in reach
                        List<BuildingNet> reach = near.FindAll(b => !b.Socket.Occupied && Vector3.Distance(b.Socket.PlugPoint.position, gen.Outlets[o].position) < 12f);
                        foreach (BuildingNet pick in reach)
                        {
                            yield return Plug(o, pick.Index);
                            if (pick.Socket.Occupied) { near.Remove(pick); break; }
                        }
                    }
                    Away();
                    Photo(_g + new Vector3(0.4f, 2.1f, -3.4f), _g + new Vector3(0f, 0.7f, 0f));
                    callouts.Add(("howto.p7.c1", gen.Outlets[0].position));
                    callouts.Add(("howto.p7.c2", gen.Outlets[gen.OutletCount - 1].position + new Vector3(0f, -0.3f, -0.6f)));
                    break;
                }
            }
            yield return new WaitForSeconds(2f);
            yield return Save(_cam, Path.Combine(shotDir, $"howto_{Page}.jpg"));
            foreach ((string key, Vector3 at) in callouts)
            {
                Vector3 v = _cam.WorldToViewportPoint(at);
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "[HowTo] callout {0} {1:F3} {2:F3}{3}", key, v.x, v.y, v.z < 0f ? " (behind the camera)" : ""));
            }
            Debug.Log($"[Shots] howto {Page} done");
            Application.Quit();
        }

        private static IEnumerator StartGenerator(GeneratorNet gen)
        {
            gen.HostAddFuel(1000f);
            for (int i = 0; i < 40 && gen.State != GeneratorState.Running; i++) { gen.HostPull(0); yield return new WaitForSeconds(0.3f); }
        }

        private void Away() => NetPlayer.Local.Controller.Teleport(_g + new Vector3(0f, 0f, -40f), 0f);

        private void Photo(Vector3 position, Vector3 lookAt, float fov = 60f)
        {
            if (_cam == null)
            {
                Camera main = Camera.main;
                _cam = new GameObject("PhotoCam").AddComponent<Camera>();
                if (main != null) { _cam.CopyFrom(main); main.tag = "Untagged"; }
                _cam.depth = 50;
                _cam.tag = "MainCamera";
                _cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            }
            _cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position, Vector3.up));
            _cam.fieldOfView = fov;
        }

        /// <summary>The local player takes the plug of an outlet from its reel, walks it to a building's socket in small steps (the rope follows) and plugs it in.</summary>
        private IEnumerator Plug(int outlet, int building)
        {
            NetPlayer me = NetPlayer.Local;
            GeneratorNet gen = GeneratorNet.Instance;
            BuildingNet b = Building(building);
            if (b == null || b.Socket == null || outlet >= gen.OutletCount) { yield break; }
            PowerSocket socket = b.Socket;
            CableReel reel = null;
            foreach (CableReel r in gen.GetComponentsInChildren<CableReel>(true)) { if (r.Outlet == outlet) { reel = r; } }
            CableNet cable = CableNet.All.Find(c => c != null && c.Outlet == outlet);
            if (reel == null || cable == null) { yield break; }
            for (int attempt = 0; attempt < 3 && !socket.Occupied; attempt++)
            {
                if (attempt > 0) { NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId); yield return new WaitForSeconds(2f); }   // the plug falls; take it again from the reel
                yield return PlugOnce(me, gen, outlet, reel, cable, socket);
            }
            if (!socket.Occupied) { NetworkPhysicsItem.HostReleaseAllHeldBy(me.PlayerId); }   // never carry a failed plug into the next socket
            Debug.Log($"[HowTo] outlet {outlet} into building {building}: {(socket.Occupied ? "plugged" : "NOT plugged")}");
            yield return new WaitForSeconds(0.5f);
        }

        private static IEnumerator PlugOnce(NetPlayer me, GeneratorNet gen, int outlet, CableReel reel, CableNet cable, PowerSocket socket)
        {
            me.Controller.Teleport(gen.Outlets[outlet].position + new Vector3(0f, 0f, -1.4f), 0f);
            yield return new WaitForSeconds(0.4f);
            me.RequestInteract(reel);
            float until = Time.time + 3f;
            while (!cable.Item.IsHeld && Time.time < until) { yield return null; }
            if (!cable.Item.IsHeld) { cable.Item.HostGrab(me.PlayerId); yield return new WaitForSeconds(0.3f); }   // a dropped plug lies on the ground, not on its reel
            // face the socket first: turning swings the hand around the body, so the walk is measured from the turned hand
            float yaw = Mathf.Atan2(-socket.PlugPoint.forward.x, -socket.PlugPoint.forward.z) * Mathf.Rad2Deg;
            me.Controller.Teleport(me.transform.position, yaw);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Vector3 target = socket.PlugPoint.position + socket.PlugPoint.forward * 0.4f;
            Vector3 delta = target - me.Controller.Hand.position;
            delta.y = 0f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / (4f * Time.fixedDeltaTime)));
            for (int i = 0; i < steps; i++) { me.Controller.Teleport(me.transform.position + delta / steps, yaw); yield return new WaitForFixedUpdate(); }
            for (int i = 0; i < 4; i++)   // small corrections (the hand sways with the look pitch and the walk)
            {
                Vector3 miss = target - me.Controller.Hand.position;
                miss.y = 0f;
                if (miss.magnitude < 0.1f) { break; }
                me.Controller.Teleport(me.transform.position + miss, yaw);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(0.6f);
            float reach = Vector3.Distance(me.Controller.Hand.position, socket.PlugPoint.position);
            me.RequestInteract(socket.GetComponentInChildren<SocketInteractable>());
            until = Time.time + 3f;
            while (!socket.Occupied && Time.time < until) { yield return null; }
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[HowTo] outlet {0}: hand {1:F2} m from the plug point (reach {2:F2} m), cable {3}, {4}", outlet, reach,
                CableTuning.Instance.PlugReach, cable.State, socket.Occupied ? "plugged" : "refused"));
        }

        private static BuildingNet Building(int index)
        {
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsServer && b.Index == index) { return b; } }
            return null;
        }

        private static NetworkPhysicsItem Item(string kind)
        {
            foreach (NetworkPhysicsItem i in Object.FindObjectsByType<NetworkPhysicsItem>(FindObjectsSortMode.InstanceID)) { if (i.Kind == kind && i.IsServer) { return i; } }
            return null;
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) { if (t.name == name) { return t; } }
            return null;
        }

        /// <summary>The camera alone rendered into a 1280x720 texture (no HUD, markers or the development-build watermark), saved as a JPG of at most 200 KB.</summary>
        private static IEnumerator Save(Camera cam, string path)
        {
            yield return new WaitForEndOfFrame();
            // no words in the picture: world-space panels, amp labels and shop signs off for the one frame (the callouts and the page text are the words)
            var off = new List<Behaviour>();
            var offRenderers = new List<Renderer>();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) { if (c.enabled && c.isRootCanvas) { c.enabled = false; off.Add(c); } }
            foreach (TMPro.TextMeshPro t in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None))
            {
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())   // the text and its sub-meshes (fallback-font glyphs)
                {
                    if (r.enabled) { r.enabled = false; offRenderers.Add(r); }
                }
            }
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            RenderTexture before = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = before;
            RenderTexture.active = rt;
            var shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            rt.Release();
            foreach (Behaviour b in off) { if (b != null) { b.enabled = true; } }
            foreach (Renderer r in offRenderers) { if (r != null) { r.enabled = true; } }
            byte[] bytes = null;
            for (int q = 85; q >= 40; q -= 5)
            {
                bytes = shot.EncodeToJPG(q);
                if (bytes.Length <= MaxBytes) { Debug.Log($"[HowTo] {Path.GetFileName(path)}: {shot.width}x{shot.height}, quality {q}, {bytes.Length / 1024} KB"); break; }
            }
            File.WriteAllBytes(path, bytes);
            Object.Destroy(shot);
        }
    }
}
