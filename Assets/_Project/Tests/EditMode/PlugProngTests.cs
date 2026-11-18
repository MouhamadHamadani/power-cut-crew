using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PowerCutCrew.Net;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>
    /// Every plug has exactly two prongs and every socket two holes of the same shape at the same spacing, a little bigger (tools/blender/props.py, PRONGS).
    /// Also checks the prefabs still carry them: the plug's pins hide with the rest of the networked plug while it is held.
    /// </summary>
    public class PlugProngTests
    {
        private static readonly string[] Tiers = { "5a", "10a", "20a" };
        private const string Models = "Assets/_Project/Art/Models/Props/";

        private static List<Transform> Named(GameObject root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).ToList();

        private static Bounds MeshBounds(GameObject instance, string name)
        {
            Renderer r = instance.GetComponentsInChildren<Renderer>(true).First(x => x.name == name);
            return r.bounds;
        }

        [TestCase("5a")]
        [TestCase("10a")]
        [TestCase("20a")]
        public void EachPlugHasTwoPins_AndItsSocketTwoHolesThatFitThem(string tier)
        {
            var plug = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "plug_" + tier + ".fbx");
            var socket = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "socket_" + tier + ".fbx");
            Assert.AreEqual(2, Named(plug, "Pin_").Count, "plug_" + tier + " pins");
            Assert.AreEqual(2, Named(socket, "Hole_").Count, "socket_" + tier + " holes");

            GameObject p = Object.Instantiate(plug), s = Object.Instantiate(socket);
            try
            {
                Bounds pl = MeshBounds(p, "Pin_L"), pr = MeshBounds(p, "Pin_R"), hl = MeshBounds(s, "Hole_L"), hr = MeshBounds(s, "Hole_R");
                Assert.AreEqual(Mathf.Abs(pl.center.x - pr.center.x), Mathf.Abs(hl.center.x - hr.center.x), 0.001f, "the holes are as far apart as the pins");
                Assert.AreEqual(pl.center.y, hl.center.y, 0.001f, "pins and holes at the same height");
                // across the face (x and y) each hole is the pin plus 2 mm on every side
                Assert.AreEqual(pl.size.x + 0.004f, hl.size.x, 0.001f, "hole width");
                Assert.AreEqual(pl.size.y + 0.004f, hl.size.y, 0.001f, "hole height");
            }
            finally
            {
                Object.DestroyImmediate(p);
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void ThePrefabsCarryTwoPinsPerPlug_AndTwoHolesPerSocket_AndThePinsHideWithTheHeldPlug()
        {
            GameObject cable = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/CoreLoop/Cable.prefab");
            GameObject socket = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/CoreLoop/PowerSocket.prefab");
            try
            {
                Transform visual = cable.transform.Find("Visual");
                var hidden = new HashSet<Renderer>((Renderer[])new SerializedObject(cable.GetComponent<NetworkPhysicsItem>()).FindProperty("_renderers").GetArrayRenderers());
                for (int i = 0; i < Tiers.Length; i++)
                {
                    GameObject plugArt = visual.Find("PlugTier" + i).gameObject;
                    List<Transform> pins = Named(plugArt, "Pin_");
                    Assert.AreEqual(2, pins.Count, "PlugTier" + i);
                    foreach (Transform pin in pins) { Assert.IsTrue(hidden.Contains(pin.GetComponent<Renderer>()), $"PlugTier{i}/{pin.name} hides with the networked plug"); }
                    Assert.AreEqual(2, Named(socket.transform.Find("Plate/SocketTier" + i).gameObject, "Hole_").Count, "SocketTier" + i);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(cable);
                PrefabUtility.UnloadPrefabContents(socket);
            }
        }
    }

    internal static class SerializedArray
    {
        public static Renderer[] GetArrayRenderers(this SerializedProperty array)
        {
            var list = new Renderer[array.arraySize];
            for (int i = 0; i < list.Length; i++) { list[i] = array.GetArrayElementAtIndex(i).objectReferenceValue as Renderer; }
            return list;
        }
    }
}
