using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Editor;
using PowerCutCrew.Net;
using PowerCutCrew.Street;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>
    /// Slice D: the dressed street has the grey box's gameplay layout to the millimetre, its buildings fit the rules' buildings, the overhead cables hang high and
    /// there are 30 to 60 of them, and the plain helpers behind it (catenary, light rule, frame statistics) do what they say.
    /// </summary>
    public class StreetTests
    {
        private struct Layout
        {
            public List<Vector3> Sockets, Players, Cans, Colliders;
            public Vector3 Generator, Drum;
            public List<Quaternion> SocketRotations;
        }

        private static Layout Read(string path, out Scene scene)
        {
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var layout = new Layout { Sockets = new List<Vector3>(), Players = new List<Vector3>(), Cans = new List<Vector3>(), Colliders = new List<Vector3>(), SocketRotations = new List<Quaternion>() };
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var loop = root.GetComponentInChildren<CoreLoopAnchors>(true);
                if (loop != null)
                {
                    layout.Generator = loop.Generator.position;
                    layout.Drum = loop.Drum.position;
                    foreach (Transform s in loop.Sockets) { layout.Sockets.Add(s.position); layout.SocketRotations.Add(s.rotation); }
                }
                var world = root.GetComponentInChildren<WorldAnchors>(true);
                if (world != null)
                {
                    for (int i = 0; i < 4; i++) { layout.Players.Add(world.GetPlayerSpawn(i).position); }
                    foreach (Transform c in world.CanSpawns) { layout.Cans.Add(c.position); }
                }
                // the grey box's own solid things: the ground, the walls, the obstacles
                if (root.name == "Ground" || root.name.StartsWith("Wall") || root.name.StartsWith("Obstacle"))
                {
                    layout.Colliders.Add(root.transform.position);
                    layout.Colliders.Add(root.transform.lossyScale);
                    Assert.IsNotNull(root.GetComponent<Collider>(), $"{path}: {root.name} lost its collider");
                }
            }
            return layout;
        }

        [Test]
        public void TheDressedStreetHasTheGreyBoxLayout_SocketsGeneratorDrumSpawnsAndSolidThings()
        {
            Layout grey = Read(StreetSetup.Greybox, out Scene greyScene);
            Layout dressed = Read(StreetSetup.Street, out Scene dressedScene);
            try
            {
                // the grey box keeps its four; the dressed street has the same four, where they were, and the three slots of the growing street (Prompt 13 D)
                Assert.AreEqual(4, grey.Sockets.Count);
                Assert.AreEqual(4 + StreetSetup.GrowingSlots.Length, dressed.Sockets.Count);
                for (int i = 0; i < grey.Sockets.Count; i++)
                {
                    Assert.Less(Vector3.Distance(grey.Sockets[i], dressed.Sockets[i]), 0.0001f, $"socket {i} moved");
                    Assert.Less(Quaternion.Angle(grey.SocketRotations[i], dressed.SocketRotations[i]), 0.01f, $"socket {i} turned");
                }
                for (int i = 0; i < dressed.Sockets.Count; i++)
                {
                    float reach = Vector3.Distance(dressed.Generator, dressed.Sockets[i]);
                    Assert.That(reach, Is.InRange(4.5f, 11.5f), $"socket {i} is {reach:F1} m from the generator");
                    if (i < 4) { continue; }
                    // a new slot is 4 to 11.5 m from both outlets (0.66 m either side of the generator) and faces it
                    foreach (float side in new[] { -0.66f, 0.66f })
                    {
                        Vector3 outlet = dressed.Generator + new Vector3(side, 0f, 0f);
                        float d = Vector3.Distance(new Vector3(outlet.x, 0f, outlet.z), new Vector3(dressed.Sockets[i].x, 0f, dressed.Sockets[i].z));
                        Assert.That(d, Is.InRange(4f, 11.5f), $"socket {i} is {d:F2} m from an outlet");
                    }
                    Vector3 toGenerator = dressed.Generator - dressed.Sockets[i];
                    toGenerator.y = 0f;
                    Assert.Less(Vector3.Angle(dressed.SocketRotations[i] * Vector3.forward, toGenerator), 0.5f, $"socket {i} faces the generator");
                    for (int j = 0; j < i; j++) { Assert.Greater(Vector3.Distance(dressed.Sockets[i], dressed.Sockets[j]), 4f, $"sockets {j} and {i} are apart"); }
                }
                Assert.AreEqual(grey.Generator, dressed.Generator);
                Assert.AreEqual(grey.Drum, dressed.Drum);
                CollectionAssert.AreEqual(grey.Players, dressed.Players);
                CollectionAssert.AreEqual(grey.Cans, dressed.Cans);
                CollectionAssert.AreEqual(grey.Colliders, dressed.Colliders, "ground, walls and obstacles are where they were, as big as they were");
            }
            finally
            {
                EditorSceneManager.CloseScene(greyScene, true);
                EditorSceneManager.CloseScene(dressedScene, true);
            }
        }

        [Test]
        public void TheDressedBuildingsStandWhereTheRulesBuildingsSpawn_AndAreAsTall()
        {
            Scene scene = EditorSceneManager.OpenScene(StreetSetup.Street, OpenSceneMode.Additive);
            try
            {
                CoreLoopAnchors anchors = null;
                var dresses = new List<BuildingDress>();
                OverheadCables cables = null;
                StreetMood mood = null;
                int solidTooClose = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    anchors = anchors != null ? anchors : root.GetComponentInChildren<CoreLoopAnchors>(true);
                    dresses.AddRange(root.GetComponentsInChildren<BuildingDress>(true));
                    cables = cables != null ? cables : root.GetComponentInChildren<OverheadCables>(true);
                    mood = mood != null ? mood : root.GetComponentInChildren<StreetMood>(true);
                    if (root.name != "StreetArt") { continue; }
                    foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                    {
                        // a generous circle round the collider, measured from the transforms (physics is not running here)
                        Vector3 scale = c.transform.lossyScale;
                        Vector3 center = c.transform.position;
                        float radius = 0.5f;
                        if (c is BoxCollider box) { center = c.transform.TransformPoint(box.center); radius = 0.5f * new Vector2(box.size.x * scale.x, box.size.z * scale.z).magnitude; }
                        else if (c is CapsuleCollider capsule) { center = c.transform.TransformPoint(capsule.center); radius = capsule.radius * Mathf.Max(scale.x, scale.z); }
                        center.y = 0f;
                        float nearest = center.magnitude - radius;
                        if (nearest < 15.5f) { solidTooClose++; Debug.Log($"solid dressing {c.name} comes within {nearest:F1} m of the generator"); }
                    }
                }
                Assert.AreEqual(0, solidTooClose, "nothing solid is added where the cables reach");
                Assert.AreEqual(7, dresses.Count, "four gameplay buildings and three slots of the growing street");
                BuildingEntry[] entries = BuildingTuning.Instance.Buildings;
                foreach (BuildingDress d in dresses)
                {
                    Transform s = anchors.Sockets[d.Index];
                    Vector3 expected = s.position - s.forward * 2.15f;   // BuildingsWorld.OnCoreLoopBuilt
                    expected.y = 0f;
                    Assert.Less(Vector3.Distance(expected, d.transform.position), 0.001f, $"dress {d.Index} is not where building {d.Index} spawns");
                    Assert.Less(Quaternion.Angle(Quaternion.LookRotation(-s.forward), d.transform.rotation), 0.01f);
                    Assert.IsNotEmpty(d.Windows, $"dress {d.Index} has windows to light");
                    // the body of the model is the tuning's building: 4 x height x 4
                    Bounds b = d.transform.Find($"building_{d.Index}/building_{d.Index}").GetComponent<MeshFilter>().sharedMesh.bounds;
                    Assert.Greater(b.size.y, entries[d.Index].HeightMeters, $"building {d.Index}");
                    Assert.Less(b.size.y, entries[d.Index].HeightMeters + 2.6f, $"building {d.Index}: the roof clutter aside, it is as tall as the tuning says");
                }

                Assert.IsNotNull(cables);
                Assert.That(cables.Count, Is.InRange(30, 60), "overhead cables");
                foreach (OverheadCables.Wire w in cables.Wires)
                {
                    Assert.GreaterOrEqual(OverheadCables.LowestPoint(w), 3.89f, "an overhead cable hangs into the play space");
                }
                Assert.AreEqual(0, cables.GetComponents<Collider>().Length, "overhead cables never collide");

                Assert.IsNotNull(mood);
                Assert.IsNotNull(mood.Moon);
                Assert.IsNotNull(mood.Warm);
                Assert.IsNotNull(mood.Cold);
                Assert.Greater(mood.Lights.Length, StreetTuning.Instance.MaxRealtimeLights, "more lamps than the budget, so the budget matters");
                Assert.AreEqual(8, StreetTuning.Instance.MaxRealtimeLights);
                int generator = 0, building = 0;
                foreach (StreetMood.StreetLight l in mood.Lights)
                {
                    Assert.IsNotNull(l.Light);
                    Assert.AreEqual(LightShadows.None, l.Light.shadows);
                    if (l.Power == LightPower.Generator) { generator++; }
                    if (l.Power == LightPower.Building) { building++; Assert.That(l.Building, Is.InRange(0, 6)); }
                }
                Assert.AreEqual(1, generator, "the generator's work lamp");
                Assert.AreEqual(7, building, "one street lamp per gameplay building");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void TheStreetIsTheGameScene_TheGreyBoxIsStillInTheBuild()
        {
            Assert.AreEqual("Street_01", NetTuning.Instance.GameScene);
            var paths = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) { if (s.enabled) { paths.Add(s.path); } }
            CollectionAssert.Contains(paths, StreetSetup.Street);
            CollectionAssert.Contains(paths, StreetSetup.Greybox);
            Assert.Less(paths.IndexOf("Assets/_Project/Scenes/Bootstrap.unity"), 1, "Bootstrap is the first scene");
        }

        [TestCase("en")]
        [TestCase("ar")]
        public void EveryShopSignHasText(string locale)
        {
            string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
            var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
            foreach (string key in StreetSetup.StringKeys())
            {
                StringTableEntry e = table.GetEntry(key);
                Assert.IsTrue(e != null && !string.IsNullOrWhiteSpace(e.Value), $"{locale}: {key}");
            }
        }

        // ---------- the plain helpers ----------

        [Test]
        public void AWireHangsAsACatenary_EndsExact_LowestInTheMiddle_BySag()
        {
            var points = new List<Vector3>();
            Vector3 a = new Vector3(0f, 7f, 0f), b = new Vector3(20f, 7f, 0f);
            CableSag.Points(a, b, 1.2f, 16, points);
            Assert.AreEqual(17, points.Count);
            Assert.AreEqual(a, points[0]);
            Assert.AreEqual(b, points[16]);
            Assert.AreEqual(7f - 1.2f, points[8].y, 0.001f, "the middle hangs by the sag");
            for (int i = 0; i <= 8; i++)
            {
                Assert.AreEqual(points[i].y, points[16 - i].y, 0.0005f, "symmetric");
                if (i > 0) { Assert.Less(points[i].y, points[i - 1].y + 0.0001f, "falls towards the middle"); }
            }
            // a catenary is flatter in the middle than a parabola with the same sag: a quarter of the way along it hangs a little lower than 75 % of the sag
            float quarter = 7f - points[4].y;
            Assert.That(quarter, Is.InRange(1.2f * 0.75f, 1.2f * 0.77f));
            float k = CableSag.Parameter(20f, 1.2f);
            Assert.AreEqual(1.2f, k * ((float)System.Math.Cosh(10f / k) - 1f), 0.001f, "the catenary equation holds");
        }

        [Test]
        public void AWireBetweenUnequalEnds_KeepsItsEnds_AndATautWireIsStraight()
        {
            var points = new List<Vector3>();
            Vector3 a = new Vector3(0f, 8f, 0f), b = new Vector3(6f, 5f, 8f);
            CableSag.Points(a, b, 0.5f, 10, points);
            Assert.AreEqual(a, points[0]);
            Assert.AreEqual(b, points[10]);
            Assert.AreEqual(6.5f - 0.5f, points[5].y, 0.001f);
            CableSag.Points(a, b, 0f, 4, points);
            Assert.AreEqual(Vector3.Lerp(a, b, 0.5f), points[2]);
            Assert.AreEqual(4.5f, OverheadCables.LowestPoint(new OverheadCables.Wire { From = a, To = b, Sag = 2f }), 0.001f);
        }

        [Test]
        public void ABuildingIsLitByTheMains_OrByItsPowerInTheCut_AndAngryOnesFlicker()
        {
            Assert.AreEqual(1f, BuildingDress.LevelFor(false, false, false, 0f), "mains on: lit without the generator");
            Assert.AreEqual(0f, BuildingDress.LevelFor(true, false, false, 1f), "the cut: dark without power");
            Assert.AreEqual(1f, BuildingDress.LevelFor(true, true, false, 0f));
            Assert.Less(BuildingDress.LevelFor(true, true, true, 0.2f), 0.5f, "Angry: the lights dip");
            Assert.AreEqual(1f, BuildingDress.LevelFor(true, true, true, 0.9f));

            Assert.IsTrue(StreetMood.Powered(LightPower.Mains, false, false, false));
            Assert.IsFalse(StreetMood.Powered(LightPower.Mains, true, true, true), "street lamps on the mains die in the cut");
            Assert.IsTrue(StreetMood.Powered(LightPower.Building, true, true, false), "a building's lamp is lit while the grid powers the building");
            Assert.IsFalse(StreetMood.Powered(LightPower.Building, true, false, true));
            Assert.IsTrue(StreetMood.Powered(LightPower.Generator, true, false, true));
            Assert.IsFalse(StreetMood.Powered(LightPower.Generator, false, true, false), "the work lamp runs off the generator only");
        }

        [Test]
        public void FrameStatsGiveAverageOnePercentLowAndWorstFrame()
        {
            var stats = new FrameStats();
            for (int i = 0; i < 198; i++) { stats.Add(1f / 60f); }
            stats.Add(0.1f);
            stats.Add(0.05f);
            Assert.AreEqual(200, stats.Count);
            Assert.AreEqual(200f / (198f / 60f + 0.15f), stats.AverageFps, 0.01f);
            Assert.AreEqual(2f / 0.15f, stats.OnePercentLowFps, 0.01f, "the slowest 1 % of 200 frames are the two hitches");
            Assert.AreEqual(100f, stats.WorstFrameMs, 0.01f);
            stats.Clear();
            Assert.AreEqual(0f, stats.AverageFps);
            Assert.AreEqual(0f, stats.OnePercentLowFps);
        }
    }
}
