using PowerCutCrew.Characters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 11, bug 4: Unity renders of the four crew bodies exactly as the Player prefab has them, posed by <see cref="CrewAvatar.ApplyPose"/>. One picture per body:
    /// rows stand / walk / carry, columns front / side / back. Writes docs/screenshots/art/unity_crew_N.png. Reopens the scene that was open.
    /// Batch: -executeMethod PowerCutCrew.Editor.CharacterShots.Crew
    /// </summary>
    public static class CharacterShots
    {
        public static void Crew()
        {
            string previous = SceneManager.GetActiveScene().path;
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterSetup.PlayerPrefab);
            CharacterTuning t = CharacterTuning.Instance;
            var poses = new[] { CrewPose.Evaluate(0f, 0f, 0f, t), CrewPose.Evaluate(Mathf.PI / 2f, 1f, 0f, t), CrewPose.Evaluate(Mathf.PI / 2f, 0.6f, 1f, t) };
            for (int v = 0; v < CharacterSetup.Variants; v++)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject source = player.transform.Find("Avatar/Crew" + v).gameObject;
                for (int row = 0; row < 3; row++)
                {
                    for (int col = 0; col < 3; col++)
                    {
                        GameObject body = Object.Instantiate(source);
                        body.SetActive(true);
                        // front faces the camera (at -z looking +z, so the body turns 180), then side, then back
                        body.transform.SetPositionAndRotation(new Vector3((col - 1) * 1.3f, (2 - row) * 2.2f, 0f), Quaternion.Euler(0f, 180f - col * 90f, 0f));
                        int n = CrewAvatar.PartNames.Length;
                        var parts = new Transform[n];
                        var rest = new Quaternion[n];
                        for (int i = 0; i < n; i++) { parts[i] = CrewAvatar.Find(body.transform, CrewAvatar.PartNames[i]); rest[i] = parts[i] != null ? parts[i].localRotation : Quaternion.identity; }
                        CrewAvatar.ApplyPose(parts, rest, parts[0].localPosition, poses[row]);
                        var block = new MaterialPropertyBlock();
                        foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
                        {
                            Material[] shared = r.sharedMaterials;
                            for (int m = 0; m < shared.Length; m++)
                            {
                                if (shared[m] == null || !shared[m].name.StartsWith("ArtTint")) { continue; }   // the shirt and sleeves, like CrewAvatar
                                r.GetPropertyBlock(block, m);
                                block.SetColor("_BaseColor", PowerCutCrew.Net.NetPlayer.SlotColor(v));
                                r.SetPropertyBlock(block, m);
                            }
                        }
                    }
                }
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.3f;
                sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.58f);
                RenderSettings.skybox = null;
                ArtShots.Capture($"unity_crew_{v}", new Vector3(0f, 3.3f, -14f), new Vector3(0f, 3.3f, 0f), 30f, 900, 1100);
            }
            if (!string.IsNullOrEmpty(previous)) { EditorSceneManager.OpenScene(previous, OpenSceneMode.Single); }
            Debug.Log("[Setup] crew renders written to docs/screenshots/art/unity_crew_*.png");
        }

        /// <summary>Bug 5: every gameplay building in Street_01 (as the Editor sees it: lit) from the generator and from two closer angles. docs/screenshots/art/neighbors_bN_*.png.</summary>
        public static void Neighbors()
        {
            string previous = SceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene(StreetSetup.Street, OpenSceneMode.Single);
            Vector3 generator = Object.FindFirstObjectByType<PowerCutCrew.Cables.CoreLoopAnchors>().Generator.position;
            foreach (PowerCutCrew.Buildings.BuildingDress d in Object.FindObjectsByType<PowerCutCrew.Buildings.BuildingDress>(FindObjectsSortMode.None))
            {
                Vector3 b = d.transform.position, street = -d.transform.forward, side = d.transform.right;
                Vector3 look = b + Vector3.up * 4.5f + street * 1.5f;
                ArtShots.Capture($"neighbors_b{d.Index}_from_generator", generator + Vector3.up * 1.7f, look, 60f, 1280, 720);
                ArtShots.Capture($"neighbors_b{d.Index}_close_left", b + street * 7f + side * 3.5f + Vector3.up * 2.5f, look, 55f, 1280, 720);
                ArtShots.Capture($"neighbors_b{d.Index}_close_right", b + street * 6f - side * 4f + Vector3.up * 6f, look, 55f, 1280, 720);
            }
            if (!string.IsNullOrEmpty(previous)) { EditorSceneManager.OpenScene(previous, OpenSceneMode.Single); }
            Debug.Log("[Setup] neighbor renders written to docs/screenshots/art/neighbors_*.png");
        }
    }
}
