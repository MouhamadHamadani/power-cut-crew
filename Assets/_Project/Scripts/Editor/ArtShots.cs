using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Development tool: renders prefabs as the engine draws them (URP, the real materials) into docs/screenshots/art/unity_*.png, so the models can be checked
    /// after the import without opening the Editor. Needs a graphics device: run it in batch mode WITHOUT -nographics.
    /// -executeMethod PowerCutCrew.Editor.ArtShots.Run
    /// </summary>
    public static class ArtShots
    {
        private const string Prefabs = "Assets/_Project/Prefabs/";

        public static void Run()
        {
            Shoot("unity_generator", new Vector3(2.6f, 1.9f, 3.1f), new Vector3(0f, 0.75f, 0f), "CoreLoop/Generator");
            Shoot("unity_generator_back", new Vector3(-2.6f, 1.9f, -3.1f), new Vector3(0f, 0.75f, 0f), "CoreLoop/Generator");
            Shoot("unity_items", new Vector3(0.9f, 0.9f, 1.6f), new Vector3(0f, 0.2f, 0f), "Net/Can@-0.6,0.25,0", "Breakdowns/Wrench@0,0.1,0", "Breakdowns/SpareBelt@0.5,0.1,0", "CoreLoop/Cable@0.2,0.15,0.5");
            Shoot("unity_drum_socket_clipboard", new Vector3(0.5f, 1.6f, 4f), new Vector3(0f, 0.9f, 0f), "CoreLoop/FuelDrum@-1.3,0,0", "CoreLoop/PowerSocket@0,0,0", "Buildings/ShiftManager@1.3,0,0@180");
        }

        /// <summary>The dressed street as the Editor sees it (no play mode: the lights are all on and nothing is powered): a first look at the layout.</summary>
        public static void Street()
        {
            EditorSceneManager.OpenScene(StreetSetup.Street, OpenSceneMode.Single);
            foreach (PowerCutCrew.Street.OverheadCables c in Object.FindObjectsByType<PowerCutCrew.Street.OverheadCables>(FindObjectsSortMode.None)) { c.Build(); }
            Capture("street_edit_from_spawn", new Vector3(0f, 1.7f, 15f), new Vector3(0f, 2.5f, 0f), 70f, 1280, 720);
            Capture("street_edit_overview", new Vector3(-17f, 16f, 19f), new Vector3(2f, 1f, -2f), 60f, 1280, 720);
            Capture("street_edit_building3", new Vector3(-2f, 1.7f, -2f), new Vector3(-9.3f, 4f, -9.3f), 70f, 1280, 720);
            Capture("street_edit_generator", new Vector3(3.5f, 1.7f, 4.5f), new Vector3(8.6f, 3f, 8.6f), 70f, 1280, 720);
        }

        /// <summary>
        /// Each plug with its socket (the socket prefab showing that tier): unity_plug_&lt;tier&gt;_beside.png with the plug a hand's width in front of the socket,
        /// unity_plug_&lt;tier&gt;_in.png with it at the socket's SeatedPose, where the game puts a plugged-in cable. Checks that two prongs meet two holes.
        /// </summary>
        public static void Plugs()
        {
            string[] tiers = { "5a", "10a", "20a" };
            for (int i = 0; i < tiers.Length; i++)
            {
                foreach (bool plugged in new[] { false, true })
                {
                    Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    var socket = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "CoreLoop/PowerSocket.prefab"), scene);
                    Transform plate = socket.transform.Find("Plate");
                    for (int t = 0; t < tiers.Length; t++) { plate.Find("SocketTier" + t).gameObject.SetActive(t == i); }
                    foreach (Canvas c in socket.GetComponentsInChildren<Canvas>(true)) { c.gameObject.SetActive(false); }
                    var power = socket.GetComponent<PowerCutCrew.Cables.PowerSocket>();
                    Pose seat = power.SeatedPose;
                    var plug = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/Props/plug_{tiers[i]}.fbx"), scene);
                    Vector3 eye = power.PlugPoint.position + power.PlugPoint.forward * (plugged ? 0.55f : 1.0f) + power.PlugPoint.right * (plugged ? 0.38f : 0.15f) + Vector3.up * 0.12f;
                    if (plugged) { plug.transform.SetPositionAndRotation(seat.position, seat.rotation); }
                    else
                    {
                        // beside the socket, its prongs turned to the camera: pins and holes side by side
                        Vector3 at = power.PlugPoint.position + power.PlugPoint.right * 0.3f + power.PlugPoint.forward * 0.1f;
                        plug.transform.SetPositionAndRotation(at, Quaternion.LookRotation(eye - at, Vector3.up));
                    }
                    var sun = new GameObject("Sun").AddComponent<Light>();
                    sun.type = LightType.Directional;
                    sun.intensity = 1.3f;
                    sun.transform.rotation = Quaternion.LookRotation(-power.PlugPoint.forward + Vector3.down * 0.6f + power.PlugPoint.right * 0.4f);
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.55f);
                    Vector3 look = power.PlugPoint.position + power.PlugPoint.forward * 0.1f + (plugged ? Vector3.zero : power.PlugPoint.right * 0.15f);
                    Capture($"unity_plug_{tiers[i]}_{(plugged ? "in" : "beside")}", eye, look, 40f, 640, 480);
                }
            }
        }

        /// <summary>Each entry is "path", "path@x,y,z" or "path@x,y,z@yaw".</summary>
        public static void Shoot(string file, Vector3 eye, Vector3 lookAt, params string[] prefabs)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string entry in prefabs)
            {
                string[] parts = entry.Split('@');
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + parts[0] + ".prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                if (parts.Length > 1)
                {
                    string[] p = parts[1].Split(',');
                    go.transform.position = new Vector3(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture));
                }
                if (parts.Length > 2) { go.transform.rotation = Quaternion.Euler(0f, float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), 0f); }
                foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true)) { c.gameObject.SetActive(false); }
            }
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, 205f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.55f);
            Capture(file, eye, lookAt, 40f);
        }

        public static void Capture(string file, Vector3 eye, Vector3 lookAt, float fov, int width = 960, int height = 540)
        {
            var cam = new GameObject("ShotCamera").AddComponent<Camera>();
            cam.transform.position = eye;
            cam.transform.LookAt(lookAt);
            cam.fieldOfView = fov;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.24f, 0.33f);
            cam.farClipPlane = 250f;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("docs/screenshots/art");
            File.WriteAllBytes($"docs/screenshots/art/{file}.png", tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
