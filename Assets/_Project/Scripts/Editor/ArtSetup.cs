using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Cables;
using PowerCutCrew.Net;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 10, slice C: puts the Blender-scripted models (tools/blender, Art/Models) into the gameplay prefabs as child visuals. Colliders, interactables, logic points
    /// and network components are not touched: only the grey-box renderers go. Re-runnable, and it has to run again after any of the older setups rebuilt a prefab.
    /// Batch: -executeMethod PowerCutCrew.Editor.ArtSetup.Run
    /// </summary>
    public static class ArtSetup
    {
        private const string Root = "Assets/_Project";
        public const string Models = Root + "/Art/Models";
        public const string PalettePath = Root + "/Art/Textures/palette.png";
        private const string ImportStamp = "pcc-art-1";

        [MenuItem("Power Cut Crew/Setup/Build Art (models into the prefabs)")]
        public static void Run()
        {
            ImportAll();
            PatchGenerator();
            PatchCan();
            PatchDrum();
            PatchItem($"{Root}/Prefabs/Breakdowns/Wrench.prefab", "wrench");
            PatchItem($"{Root}/Prefabs/Breakdowns/SpareBelt.prefab", "spare_belt");
            PatchSocket();
            PatchCable();
            PatchClipboard();
            AssetDatabase.SaveAssets();
            Debug.Log("[ArtSetup] models are in the prefabs");
        }

        // ---------- import ----------

        /// <summary>The palette texture, the shared materials, and every model's import settings (materials by name, no animation).</summary>
        public static void ImportAll()
        {
            AssetDatabase.Refresh();
            var texture = AssetImporter.GetAtPath(PalettePath) as TextureImporter;
            if (texture != null && (texture.filterMode != FilterMode.Point || texture.mipmapEnabled || texture.textureCompression != TextureImporterCompression.Uncompressed))
            {
                texture.filterMode = FilterMode.Point;
                texture.mipmapEnabled = false;
                texture.textureCompression = TextureImporterCompression.Uncompressed;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.sRGBTexture = true;
                texture.SaveAndReimport();
            }
            var remaps = new Dictionary<string, Material>
            {
                { "Palette", ArtMaterial("Palette", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath), Color.black) },
                { "Window", ArtMaterial("ArtWindow", new Color32(0x22, 0x30, 0x3F, 0xFF), null, Color.black, true) },
                { "Glow", ArtMaterial("ArtGlow", new Color32(0xFF, 0xE2, 0xA0, 0xFF), null, new Color(1f, 0.82f, 0.5f) * 1.6f, true) },
                { "Tint", ArtMaterial("ArtTint", Color.white, null, Color.black) },
                { "Skin", ArtMaterial("ArtSkin", new Color32(0xF1, 0xC9, 0xA5, 0xFF), null, Color.black) },
            };
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null || importer.userData == ImportStamp) { continue; }
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.isReadable = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (KeyValuePair<string, Material> remap in remaps)
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), remap.Key), remap.Value);
                }
                importer.userData = ImportStamp;
                importer.SaveAndReimport();
            }
        }

        public static Material ArtMaterial(string name, Color color, Texture2D map, Color emission, bool emissive = false)
        {
            string path = $"{Root}/Art/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            if (map != null) { m.SetTexture("_BaseMap", map); }
            m.SetFloat("_Smoothness", 0.12f);
            m.enableInstancing = true;
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        public static GameObject Model(string group, string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{group}/{name}.fbx");
            if (model == null) { throw new FileNotFoundException($"{Models}/{group}/{name}.fbx is missing: run tools/blender/build.py"); }
            return model;
        }

        // ---------- helpers ----------

        /// <summary>The grey box goes, whatever else is on the object (colliders, interactables) stays.</summary>
        private static void Strip(Transform t)
        {
            if (t == null) { return; }
            foreach (MeshRenderer r in t.GetComponents<MeshRenderer>()) { Object.DestroyImmediate(r); }
            foreach (MeshFilter f in t.GetComponents<MeshFilter>()) { Object.DestroyImmediate(f); }
        }

        private static void Remove(Transform parent, params string[] children)
        {
            foreach (string name in children)
            {
                Transform c = parent != null ? parent.Find(name) : null;
                if (c != null) { Object.DestroyImmediate(c.gameObject); }
            }
        }

        /// <summary>A model as a child (still linked to its FBX, so a re-export updates it).</summary>
        public static GameObject AddArt(Transform parent, string group, string model, Vector3 position, Quaternion rotation, string name = "Art")
        {
            Remove(parent, name);
            var art = (GameObject)PrefabUtility.InstantiatePrefab(Model(group, model), parent);
            art.name = name;
            art.transform.localPosition = position;
            art.transform.localRotation = rotation;
            return art;
        }

        /// <summary>A soft additive halo that always faces the camera (the lamp-light sprite); the owner switches it on with its lamp.</summary>
        public static GameObject Halo(Transform parent, Vector3 worldPosition, float size)
        {
            Remove(parent, "Halo");
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            halo.name = "Halo";
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            halo.transform.SetParent(parent, false);
            halo.transform.position = worldPosition;
            halo.transform.localScale = Vector3.one * size;
            var renderer = halo.GetComponent<Renderer>();
            renderer.sharedMaterial = VfxSetup.SpriteMaterial("glow", true);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(1f, 0.78f, 0.42f, 0.55f));
            renderer.SetPropertyBlock(block);
            halo.AddComponent<PowerCutCrew.Core.Billboard>();
            halo.SetActive(false);
            return halo;
        }

        private static void SetRenderers(NetworkPhysicsItem item, Transform visual)
        {
            var so = new SerializedObject(item);
            Renderer[] all = visual.GetComponentsInChildren<Renderer>(true);
            SerializedProperty arr = so.FindProperty("_renderers");
            arr.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) { arr.GetArrayElementAtIndex(i).objectReferenceValue = all[i]; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Patch(string path, System.Action<GameObject> edit)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---------- the prefabs ----------

        private static void PatchGenerator()
        {
            Patch($"{Root}/Prefabs/CoreLoop/Generator.prefab", root =>
            {
                // the housing: the Body object stays as the thing that shakes, at the same pivot, without its stretched cube
                Transform body = root.transform.Find("Body");
                Strip(body);
                body.localScale = Vector3.one;
                GameObject art = AddArt(body, "Props", "generator", -body.localPosition, Quaternion.identity);
                Remove(root.transform.Find("Cord"), "Handle");
                Remove(root.transform.Find("Tank"), "Cap");
                for (int i = 0; i < 4; i++)
                {
                    Transform outlet = root.transform.Find($"Outlet{i}");
                    if (outlet == null) { continue; }
                    Remove(outlet, "Reel");
                    AddArt(outlet, "Props", "cable_reel", Vector3.zero, Quaternion.identity);
                }
                Transform breakdowns = root.transform.Find("Breakdowns");
                if (breakdowns != null)
                {
                    Remove(breakdowns.Find("BreakerBox"), "Box");
                    Transform crate = breakdowns.Find("SparesCrate");
                    Remove(crate, "Wood", "Lid", "Coil0", "Coil1");
                    if (crate != null) { AddArt(crate, "Props", "spare_crate", Vector3.zero, Quaternion.identity); }
                }
                var visuals = root.GetComponent<BreakdownVisuals>();
                Transform belt = art.transform.Find("Belt");
                if (visuals != null && belt != null)
                {
                    var so = new SerializedObject(visuals);
                    so.FindProperty("_beltArt").objectReferenceValue = belt.gameObject;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            });
        }

        private static void PatchCan()
        {
            Patch($"{Root}/Prefabs/Net/Can.prefab", root =>
            {
                Transform visual = root.transform.Find("Visual");
                Strip(visual);
                visual.localScale = Vector3.one;
                Remove(visual, "FuelBar", "Gauges");
                AddArt(visual, "Props", "jerrycan", Vector3.zero, Quaternion.identity);
                // a sight strip on each broad face shows the fuel (FuelCan fills every "FuelBar" under "Gauges")
                var gauges = new GameObject("Gauges").transform;
                gauges.SetParent(visual, false);
                var back = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/BarBack.mat");
                var fill = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/FuelBar.mat");
                foreach (float side in new[] { -1f, 1f })
                {
                    var gauge = new GameObject(side < 0f ? "GaugeFront" : "GaugeBack").transform;
                    gauge.SetParent(gauges, false);
                    gauge.localPosition = new Vector3(-0.125f, -0.045f, side * 0.09f);
                    gauge.localScale = new Vector3(0.05f, 0.34f, 0.012f);
                    Cube("Back", gauge, new Vector3(0f, 0f, 0f), new Vector3(1f, 1f, 1f), back);
                    Cube("FuelBar", gauge, new Vector3(0f, -0.45f, side * 0.4f), new Vector3(0.7f, 0.001f, 1f), fill);
                }
                SetRenderers(root.GetComponent<NetworkPhysicsItem>(), visual);
            });
        }

        private static void Cube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name;
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = position;
            c.transform.localScale = scale;
            c.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void PatchDrum()
        {
            Patch($"{Root}/Prefabs/CoreLoop/FuelDrum.prefab", root =>
            {
                Remove(root.transform, "Barrel", "Cap");
                AddArt(root.transform, "Props", "fuel_drum", Vector3.zero, Quaternion.identity);
            });
        }

        /// <summary>The wrench and the spare belt: the Visual holder keeps its place, its primitive children make room for the model.</summary>
        private static void PatchItem(string path, string model)
        {
            Patch(path, root =>
            {
                Transform visual = root.transform.Find("Visual");
                for (int i = visual.childCount - 1; i >= 0; i--) { Object.DestroyImmediate(visual.GetChild(i).gameObject); }
                AddArt(visual, "Props", model, Vector3.zero, Quaternion.identity);
                SetRenderers(root.GetComponent<NetworkPhysicsItem>(), visual);
            });
        }

        private static readonly string[] Tiers = { "5a", "10a", "20a" };

        private static void PatchSocket()
        {
            Patch($"{Root}/Prefabs/CoreLoop/PowerSocket.prefab", root =>
            {
                Transform plate = root.transform.Find("Plate");
                Remove(plate, "Mesh");
                var so = new SerializedObject(root.GetComponent<PowerSocket>());
                SerializedProperty arr = so.FindProperty("_tierArt");
                arr.arraySize = Tiers.Length;
                for (int i = 0; i < Tiers.Length; i++)
                {
                    GameObject art = AddArt(plate, "Props", "socket_" + Tiers[i], Vector3.zero, Quaternion.identity, "SocketTier" + i);
                    art.SetActive(i == 0);
                    arr.GetArrayElementAtIndex(i).objectReferenceValue = art;
                }
                Transform lamp = root.transform.Find("Lamp");
                if (lamp != null) { so.FindProperty("_halo").objectReferenceValue = Halo(lamp, lamp.position, 1.1f); }
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void PatchCable()
        {
            Patch($"{Root}/Prefabs/CoreLoop/Cable.prefab", root =>
            {
                Transform visual = root.transform.Find("Visual");
                Strip(visual);
                visual.localScale = Vector3.one;
                for (int i = 0; i < Tiers.Length; i++)
                {
                    GameObject art = AddArt(visual, "Props", "plug_" + Tiers[i], Vector3.zero, Quaternion.identity, "PlugTier" + i);
                    art.SetActive(i == 0);
                }
                SetRenderers(root.GetComponent<NetworkPhysicsItem>(), visual);
            });
        }

        private static void PatchClipboard()
        {
            Patch($"{Root}/Prefabs/Buildings/ShiftManager.prefab", root =>
            {
                Remove(root.transform, "Stand");
                Transform board = root.transform.Find("Clipboard");   // keeps its collider and the interactable
                Strip(board);
                Remove(board, "Paper");
                AddArt(root.transform, "Props", "clipboard_stand", Vector3.zero, Quaternion.identity);
            });
        }
    }
}
