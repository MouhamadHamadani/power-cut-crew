using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Cables;
using PowerCutCrew.Editor;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Slice C: the models sit where the gameplay is. Colliders and logic points of the hero prefabs are what they were; the art's named empties match them.</summary>
    public class ArtTests
    {
        private const string Prefabs = "Assets/_Project/Prefabs/";

        private static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + path + ".prefab");

        private static void AssertNear(Vector3 expected, Vector3 actual, string what, float tolerance = 0.011f)
        {
            Assert.Less(Vector3.Distance(expected, actual), tolerance, $"{what}: expected {expected:F3}, was {actual:F3}");
        }

        private static void AssertBox(Component on, Vector3 size, Vector3 center, string what)
        {
            var box = on.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, what + ": no BoxCollider");
            AssertNear(size, box.size, what + " size", 0.001f);
            AssertNear(center, box.center, what + " center", 0.001f);
        }

        [Test]
        public void TheGeneratorModelsEmpties_AreOnThePrefabsLogicPoints()
        {
            Transform root = Prefab("CoreLoop/Generator").transform;
            Transform art = root.Find("Body/Art");
            Assert.IsNotNull(art, "the generator model is not in the prefab");
            for (int i = 0; i < 4; i++)
            {
                AssertNear(root.Find($"Breakdowns/SweetSpotPoint{i}").position, art.Find($"SweetSpot_{i}").position, $"SweetSpot_{i}");
                Transform outlet = root.Find($"Outlet{i}"), socket = art.Find($"OutletSocket_{i}");
                AssertNear(outlet.position, socket.position, $"OutletSocket_{i}");
                Assert.Less(Vector3.Angle(outlet.forward, socket.forward), 1f, $"OutletSocket_{i} faces the way the outlet does");
            }
            AssertNear(root.Find("Breakdowns/BeltSlot").position, art.Find("BeltSlot").position, "BeltSlot");
            AssertNear(root.Find("Breakdowns/BreakerBox/LeverPivot").position, art.Find("LeverPivot").position, "LeverPivot");
            Assert.Less(Vector3.Distance(root.Find("Tank").position, art.Find("PourPoint").position), 0.15f, "PourPoint is at the tank cap");
            Assert.IsNotNull(art.Find("ExhaustPoint"));
            Assert.IsNotNull(art.Find("Belt"), "the fan belt is its own object (it goes while the belt is broken)");
        }

        [Test]
        public void TheHeroPrefabsKeepTheirCollidersAndLogicPoints()
        {
            Transform gen = Prefab("CoreLoop/Generator").transform;
            AssertBox(gen, new Vector3(1.2f, 1f, 1.2f), new Vector3(0f, 0.5f, 0f), "generator");
            AssertBox(gen.Find("Cord"), new Vector3(0.3f, 0.3f, 0.15f), Vector3.zero, "cord");
            AssertBox(gen.Find("Tank"), new Vector3(0.4f, 0.16f, 0.4f), Vector3.zero, "tank");
            AssertNear(new Vector3(0f, 0.6f, 0.62f), gen.Find("Cord").localPosition, "cord position");
            AssertNear(new Vector3(-0.66f, 0.35f, 0f), gen.Find("Outlet0").localPosition, "outlet 0");
            AssertNear(new Vector3(0.66f, 0.78f, 0f), gen.Find("Outlet3").localPosition, "outlet 3");
            AssertBox(gen.Find("Breakdowns/BeltSlot"), new Vector3(0.36f, 0.36f, 0.16f), Vector3.zero, "belt slot");
            AssertBox(gen.Find("Breakdowns/SparesCrate"), new Vector3(0.75f, 0.5f, 0.55f), Vector3.zero, "crate");
            AssertBox(Prefab("Net/Can").transform, new Vector3(0.4f, 0.5f, 0.2f), Vector3.zero, "can");
            AssertBox(Prefab("Breakdowns/Wrench").transform, new Vector3(0.14f, 0.1f, 0.6f), new Vector3(0f, 0f, 0.05f), "wrench");
            AssertBox(Prefab("Breakdowns/SpareBelt").transform, new Vector3(0.32f, 0.08f, 0.32f), Vector3.zero, "belt");
            AssertBox(Prefab("CoreLoop/Cable").transform, new Vector3(0.2f, 0.2f, 0.3f), Vector3.zero, "plug");
            Transform socket = Prefab("CoreLoop/PowerSocket").transform;
            AssertBox(socket.Find("Plate"), new Vector3(0.45f, 0.55f, 0.12f), Vector3.zero, "socket plate");
            AssertNear(new Vector3(0f, 0f, 0.14f), socket.Find("Plate/PlugPoint").localPosition, "plug point");
            var drum = Prefab("CoreLoop/FuelDrum").GetComponent<CapsuleCollider>();
            Assert.AreEqual(0.4f, drum.radius, 0.001f);
            Assert.AreEqual(1f, drum.height, 0.001f);
            Transform clipboard = Prefab("Buildings/ShiftManager").transform.Find("Clipboard");
            Assert.IsNotNull(clipboard.GetComponent<ShiftClipboard>());
            AssertNear(new Vector3(0.55f, 0.75f, 0.05f), clipboard.localScale, "clipboard collider scale", 0.001f);
        }

        [Test]
        public void TheHeroPrefabsShowModels_AndTheItemsHideAllOfThemForTheHolder()
        {
            foreach ((string prefab, string art) in new[]
                     {
                         ("CoreLoop/Generator", "Body/Art"), ("CoreLoop/Generator", "Outlet0/Art"), ("CoreLoop/Generator", "Breakdowns/SparesCrate/Art"),
                         ("CoreLoop/FuelDrum", "Art"), ("Net/Can", "Visual/Art"), ("Breakdowns/Wrench", "Visual/Art"), ("Breakdowns/SpareBelt", "Visual/Art"),
                         ("CoreLoop/PowerSocket", "Plate/SocketTier0"), ("CoreLoop/PowerSocket", "Plate/SocketTier2"), ("CoreLoop/Cable", "Visual/PlugTier1"),
                         ("Buildings/ShiftManager", "Art"),
                     })
            {
                Transform t = Prefab(prefab).transform.Find(art);
                Assert.IsNotNull(t, $"{prefab}: no {art}");
                var renderer = t.GetComponentInChildren<MeshRenderer>(true);
                Assert.IsNotNull(renderer, $"{prefab}/{art}: no mesh");
                Assert.AreEqual("Palette", renderer.sharedMaterial.name, $"{prefab}/{art}");
            }
            foreach (string item in new[] { "Net/Can", "Breakdowns/Wrench", "Breakdowns/SpareBelt", "CoreLoop/Cable" })
            {
                GameObject prefab = Prefab(item);
                var net = prefab.GetComponent<NetworkPhysicsItem>();
                Assert.AreEqual(Vector3.one, net.VisualRoot.localScale, item + ": the visual holder is not stretched any more");
                var so = new SerializedObject(net);
                SerializedProperty renderers = so.FindProperty("_renderers");
                Assert.AreEqual(net.VisualRoot.GetComponentsInChildren<Renderer>(true).Length, renderers.arraySize, item + ": every renderer of the visual is hidden for the holder");
                for (int i = 0; i < renderers.arraySize; i++) { Assert.IsNotNull(renderers.GetArrayElementAtIndex(i).objectReferenceValue, item); }
            }
            Assert.IsNotNull(Prefab("Net/Can").transform.Find("Visual/Gauges/GaugeFront/FuelBar"), "the jerrycan's fuel strip");
        }

        [Test]
        public void TheItemModelsFitTheirColliders()
        {
            foreach ((string prefab, string art, float slack) in new[]
                     {
                         ("Net/Can", "Visual/Art", 0.02f), ("Breakdowns/Wrench", "Visual/Art", 0.05f), ("Breakdowns/SpareBelt", "Visual/Art", 0.02f),
                         ("CoreLoop/Cable", "Visual/PlugTier0", 0.03f), ("CoreLoop/Cable", "Visual/PlugTier1", 0.03f), ("CoreLoop/Cable", "Visual/PlugTier2", 0.04f),
                     })
            {
                Transform root = Prefab(prefab).transform;
                var box = root.GetComponent<BoxCollider>();
                var allowed = new Bounds(box.center, box.size + Vector3.one * slack * 2f);
                foreach (MeshFilter f in root.Find(art).GetComponentsInChildren<MeshFilter>(true))
                {
                    Bounds b = f.sharedMesh.bounds;
                    foreach (Vector3 corner in new[] { b.min, b.max })
                    {
                        Vector3 p = root.InverseTransformPoint(f.transform.TransformPoint(corner));
                        Assert.IsTrue(allowed.Contains(p), $"{prefab}/{art}: {p:F3} sticks out of the collider {box.size:F2} by more than {slack} m");
                    }
                }
            }
        }

        [Test]
        public void EveryModelUsesOnlyTheSharedMaterials_AndThePaletteIsCrisp()
        {
            var allowed = new HashSet<string> { "Palette", "ArtWindow", "ArtGlow", "ArtTint", "ArtSkin" };
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ArtSetup.Models });
            Assert.Greater(guids.Length, 20);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (Renderer r in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material m in r.sharedMaterials) { Assert.IsTrue(m != null && allowed.Contains(m.name), $"{path}: material {(m != null ? m.name : "none")}"); }
                }
            }
            var palette = (TextureImporter)AssetImporter.GetAtPath(ArtSetup.PalettePath);
            Assert.AreEqual(FilterMode.Point, palette.filterMode);
            Assert.IsFalse(palette.mipmapEnabled);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, palette.textureCompression);
        }
    }
}
