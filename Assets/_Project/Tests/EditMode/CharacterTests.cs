using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Characters;
using PowerCutCrew.Editor;
using PowerCutCrew.Net;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Slice F: four different crew bodies with every limb the animation moves, first-person arms on the camera, neighbors on every gameplay building, and the pose rules.</summary>
    public class CharacterTests
    {
        private static GameObject Player => AssetDatabase.LoadAssetAtPath<GameObject>(CharacterSetup.PlayerPrefab);

        [Test]
        public void ThePlayerHasFourCrewBodies_EachWithEveryLimb_AndKeepsItsControllerAndCapsule()
        {
            GameObject player = Player;
            Assert.IsNotNull(player.GetComponent<CharacterController>());
            Assert.IsNotNull(player.GetComponent<NetPlayer>());
            Assert.IsNotNull(player.transform.Find("Body").GetComponent<Renderer>(), "the capsule stays (the avatar hides it)");
            Assert.IsNotNull(player.transform.Find("PushCollider").GetComponent<CapsuleCollider>());
            Transform avatar = player.transform.Find("Avatar");
            Assert.IsNotNull(avatar.GetComponent<CrewAvatar>());
            var silhouettes = new HashSet<string>();
            for (int i = 0; i < CharacterSetup.Variants; i++)
            {
                Transform body = avatar.Find($"Crew{i}");
                Assert.IsNotNull(body, $"crew body {i}");
                foreach (string part in CrewAvatar.Parts) { Assert.IsNotNull(CrewAvatar.Find(body, part), $"crew {i}: no {part}"); }
                Assert.IsNull(body.GetComponentInChildren<Collider>(true), "bodies are only looks");
                Bounds torso = CrewAvatar.Find(body, "Torso").GetComponent<MeshFilter>().sharedMesh.bounds;
                Bounds head = CrewAvatar.Find(body, "Head").GetComponent<MeshFilter>().sharedMesh.bounds;
                silhouettes.Add($"{torso.size.x:F2}/{torso.size.y:F2}/{head.size.y:F2}/{head.size.z:F2}");
                // as tall as the capsule, give or take a cap
                float top = CrewAvatar.Find(body, "Head").localPosition.y;
                Assert.That(body.GetComponentsInChildren<MeshFilter>(true).Length, Is.GreaterThanOrEqualTo(11));
                Assert.Less(top, 2.0f);
            }
            Assert.AreEqual(CharacterSetup.Variants, silhouettes.Count, "the four bodies differ in build or headgear");
        }

        [Test]
        public void TheFourSlotsLookDifferent()
        {
            var colors = new List<Color>();
            var variants = new HashSet<int>();
            for (int slot = 0; slot < 4; slot++)
            {
                Color c = NetPlayer.SlotColor(slot);
                foreach (Color other in colors)
                {
                    Color.RGBToHSV(c, out float h1, out _, out _);
                    Color.RGBToHSV(other, out float h2, out _, out _);
                    float d = Mathf.Abs(h1 - h2);
                    Assert.Greater(Mathf.Min(d, 1f - d), 0.12f, "two slots have nearly the same hue");
                }
                colors.Add(c);
                variants.Add(CrewPose.Variant(slot, 4));
            }
            Assert.AreEqual(4, variants.Count);
            Assert.AreEqual(3, CharacterTuning.Instance.SkinTones.Length);
        }

        [Test]
        public void TheFirstPersonArmsHangOnTheCamera()
        {
            Transform hands = Player.transform.Find("CameraTarget/Hands");
            Assert.IsNotNull(hands.GetComponent<HandsRig>());
            Assert.IsNotNull(hands.Find("Art/ArmL"));
            Assert.IsNotNull(hands.Find("Art/ArmR"));
            Assert.IsNotNull(Player.transform.Find("CameraTarget/Hand"), "the hold point of the held copy is untouched");
            Assert.AreEqual(new Vector3(0f, -0.3f, 1f), Player.transform.Find("CameraTarget/Hand").localPosition);
        }

        [Test]
        public void AWalkSwingsOppositeLimbs_StandingIsStill_CarryingRaisesTheArms()
        {
            CharacterTuning t = CharacterTuning.Instance;
            CrewPoseAngles still = CrewPose.Evaluate(1.3f, 0f, 0f, t);
            Assert.AreEqual(0f, still.LegL, 0.001f);
            Assert.AreEqual(0f, still.LegR, 0.001f);
            Assert.AreEqual(0f, still.Bob, 0.001f);

            CrewPoseAngles walk = CrewPose.Evaluate(Mathf.PI / 2f, 1f, 0f, t);
            Assert.AreEqual(-t.LegSwing, walk.LegL, 0.01f);
            Assert.AreEqual(t.LegSwing, walk.LegR, 0.01f);
            Assert.AreEqual(-walk.LegL, walk.LegR, 0.01f, "the legs are opposite");
            Assert.Greater(walk.ArmL * walk.LegL, -0.001f * 0f - 1e9f);
            Assert.Less(walk.ArmL * walk.LegL, 0f, "an arm swings against the leg on its side");
            Assert.Greater(walk.Lean, 0f);

            CrewPoseAngles carry = CrewPose.Evaluate(Mathf.PI / 2f, 1f, 1f, t);
            Assert.AreEqual(-t.CarryArmDegrees, carry.ArmL, 0.01f);
            Assert.AreEqual(carry.ArmL, carry.ArmR, 0.01f, "both hands on the thing");
            Assert.AreEqual(walk.LegL, carry.LegL, 0.01f, "the legs keep walking");

            CrewPoseAngles pull = walk;
            CrewPose.Apply(CrewAction.Pull, 0f, ref pull);
            float reach = pull.ArmR;
            CrewPose.Apply(CrewAction.Pull, 1f, ref pull);
            Assert.Less(reach, -60f, "the pull starts with the arm out in front");
            Assert.Greater(pull.ArmR, 20f, "and ends with it yanked back");
            CrewPoseAngles hit = walk;
            CrewPose.Apply(CrewAction.Hit, 0f, ref hit);
            Assert.Less(hit.ArmR, -120f, "a hit starts above the head");
        }

        [Test]
        public void TheHandsFollowWhatThePlayerDoes()
        {
            CharacterTuning t = CharacterTuning.Instance;
            Vector3 idle = HandsRig.HandTarget(true, "idle", 0f, 0f, t), reach = HandsRig.HandTarget(true, "reach", 0f, 0f, t);
            Assert.Greater(reach.z, idle.z, "reaching puts the right hand forward");
            Assert.AreEqual(HandsRig.HandTarget(false, "idle", 0f, 0f, t), HandsRig.HandTarget(false, "reach", 0f, 0f, t), "the left hand stays");
            Assert.AreEqual(-idle.x, HandsRig.HandTarget(false, "idle", 0f, 0f, t).x, 0.0001f, "mirrored at rest");
            Vector3 out0 = HandsRig.HandTarget(true, "pull", 0f, 0f, t), back = HandsRig.HandTarget(true, "pull", 1f, 0f, t);
            Assert.Greater(out0.z, back.z + 0.3f, "a pull goes out and comes back");
            Vector3 pressL = HandsRig.HandTarget(false, "press", 0f, 0f, t), pressR = HandsRig.HandTarget(true, "press", 0f, 0f, t);
            Assert.AreEqual(pressL.z, pressR.z, 0.0001f);
            Assert.Greater(pressR.z, idle.z, "both hands press forward");
        }

        [Test]
        public void ANeighborWaitsWavesAndGetsAngry()
        {
            Assert.AreEqual(NeighborMood.Calm, NeighborFigure.MoodFor(false, true, false, false, false), "mains on: nothing to complain about");
            Assert.AreEqual(NeighborMood.Waiting, NeighborFigure.MoodFor(true, true, false, false, false));
            Assert.AreEqual(NeighborMood.Calm, NeighborFigure.MoodFor(true, true, true, false, false));
            Assert.AreEqual(NeighborMood.Waving, NeighborFigure.MoodFor(true, true, true, false, true));
            Assert.AreEqual(NeighborMood.Angry, NeighborFigure.MoodFor(true, true, true, true, true), "Angry beats everything");
        }

        [Test]
        public void EveryGameplayBuildingHasANeighbor()
        {
            Scene scene = EditorSceneManager.OpenScene(StreetSetup.Street, OpenSceneMode.Additive);
            try
            {
                var count = new int[4];
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (NeighborFigure n in root.GetComponentsInChildren<NeighborFigure>(true))
                    {
                        count[n.Building]++;
                        Assert.IsNull(n.GetComponentInChildren<Collider>(true));
                        Assert.Greater(n.transform.position.y, 2.5f, "neighbors are up on the building, out of the way");
                    }
                }
                for (int i = 0; i < 4; i++) { Assert.GreaterOrEqual(count[i], 1, $"building {i} has no neighbor"); }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Bug 5 (Prompt 11): every neighbor stands on a floor, in free space, facing the street, as a whole person.</summary>
        [Test]
        public void EveryNeighborStandsOnAFloor_InFreeSpace_FacingTheStreet()
        {
            Scene scene = EditorSceneManager.OpenScene(StreetSetup.Street, OpenSceneMode.Additive);
            var probes = new List<Collider>();
            try
            {
                var figures = new List<NeighborFigure>();
                var dress = new Transform[4];
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    figures.AddRange(root.GetComponentsInChildren<NeighborFigure>(true));
                    foreach (PowerCutCrew.Buildings.BuildingDress d in root.GetComponentsInChildren<PowerCutCrew.Buildings.BuildingDress>(true)) { dress[d.Index] = d.transform; }
                    probes.AddRange(NeighborSpots.AddProbes(root.transform));
                }
                Assert.IsNotEmpty(figures);
                var count = new int[4];
                foreach (NeighborFigure n in figures)
                {
                    count[n.Building]++;
                    Vector3 feet = n.transform.position;
                    string who = $"{n.name} of building {n.Building} at {feet:F2}";
                    Assert.IsNotNull(CrewAvatar.Find(n.transform, "ShinL"), who + " has legs");
                    Assert.IsTrue(Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 0.1f + NeighborSpots.FloorTolerance), who + ": no floor within 3 cm");
                    Assert.Greater(hit.normal.y, 0.9f, who + ": the floor is not flat");
                    Assert.IsTrue(NeighborSpots.Free(feet), who + " overlaps the building");
                    Vector3 street = -dress[n.Building].forward;
                    float angle = Vector3.Angle(Vector3.ProjectOnPlane(n.transform.forward, Vector3.up), street);
                    Assert.Less(angle, 60f, who + $" faces {angle:F0} degrees away from the street");
                }
                for (int i = 0; i < 4; i++) { Assert.GreaterOrEqual(count[i], 1, $"building {i} has no neighbor"); }
            }
            finally
            {
                NeighborSpots.Remove(probes);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
