using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Characters;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Bug 4 (Prompt 11): the crew bodies as Unity imports them must stand upright, facing +z, with every part where a body has it and no part turned at rest.</summary>
    public class CharacterLayoutTests
    {
        private const string Dir = "Assets/_Project/Art/Models/Characters/";

        private static GameObject Spawn(string model)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + model + ".fbx");
            Assert.IsNotNull(asset, model);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return go;
        }

        private static Bounds B(Transform part)
        {
            var r = part.GetComponent<Renderer>();
            Assert.IsNotNull(r, part.name + " has no mesh");
            return r.bounds;
        }

        private static Transform P(GameObject root, string name)
        {
            Transform t = CrewAvatar.Find(root.transform, name);
            Assert.IsNotNull(t, name);
            return t;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ACrewBodyStandsUpright_FacingForward_WithItsPartsInPlace(int index)
        {
            // the body the game shows: the Player prefab's Avatar/CrewN
            GameObject player = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Net/Player.prefab");
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform avatar = player.transform.Find("Avatar");
            Assert.IsNotNull(avatar);
            avatar.localPosition = Vector3.zero;
            GameObject go = avatar.Find("Crew" + index).gameObject;
            go.SetActive(true);
            try
            {
                Bounds head = B(P(go, "Head")), torso = B(P(go, "Torso")), hips = B(P(go, "Hips"));
                Bounds shinL = B(P(go, "ShinL")), shinR = B(P(go, "ShinR")), handL = B(P(go, "ForearmL")), handR = B(P(go, "ForearmR"));
                string where = $"crew_{index}: head {head.center:F2}, torso {torso.center:F2}, hips {hips.center:F2}, shin {shinL.center:F2}, forearm {handL.center:F2}";
                Assert.Greater(head.center.y, torso.center.y, "head above torso. " + where);
                Assert.Greater(torso.center.y, hips.center.y, "torso above hips. " + where);
                Assert.Greater(hips.center.y, shinL.center.y, "hips above shins. " + where);
                foreach (Bounds b in new[] { head, torso, hips })
                {
                    Assert.Less(new Vector2(b.center.x, b.center.z).magnitude, 0.15f, "on the centre line. " + where);
                }
                Assert.Less(Mathf.Abs(shinL.center.z), 0.25f, "feet under the body. " + where);
                Assert.Less(Mathf.Abs(shinR.center.z), 0.25f, "feet under the body. " + where);
                Assert.Less(Mathf.Abs(handL.center.y - hips.center.y), 0.35f, "hands hang by the hips. " + where);
                Assert.Less(Mathf.Abs(handR.center.y - hips.center.y), 0.35f, "hands hang by the hips. " + where);
                Assert.Less(shinL.min.y, 0.03f, "feet on the ground. " + where);

                var all = new Bounds(head.center, Vector3.zero);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) { all.Encapsulate(r.bounds); }
                Assert.That(all.size.y, Is.InRange(1.65f, 2.0f), "height. " + where);
                Assert.Greater(shinL.max.z, -shinL.min.z, "the shoes point to +z. " + where);

                foreach (string part in CrewAvatar.PartNames)
                {
                    Transform t = CrewAvatar.Find(go.transform, part);
                    if (t == null) { continue; }
                    Assert.Less(Quaternion.Angle(t.localRotation, Quaternion.identity), 1f, $"crew_{index} {part} is turned at rest: {t.localEulerAngles:F1}");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }

        /// <summary>Walk at full speed, carry, pull, hit and hold: the body stays a body (feet under the hips, hands not above the head unless hitting, nothing far out).</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EveryPoseKeepsThePartsInASensibleBox(int index)
        {
            GameObject player = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Net/Player.prefab");
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform avatar = player.transform.Find("Avatar");
            avatar.localPosition = Vector3.zero;
            GameObject go = avatar.Find("Crew" + index).gameObject;
            go.SetActive(true);
            try
            {
                int n = CrewAvatar.PartNames.Length;
                var parts = new Transform[n];
                var rest = new Quaternion[n];
                for (int i = 0; i < n; i++) { parts[i] = CrewAvatar.Find(go.transform, CrewAvatar.PartNames[i]); rest[i] = parts[i].localRotation; }
                Vector3 hipsRest = parts[0].localPosition;
                CharacterTuning t = CharacterTuning.Instance;
                var poses = new List<(string name, CrewPoseAngles pose, bool hit)>();
                for (int k = 0; k < 8; k++)
                {
                    float phase = k * Mathf.PI / 4f;
                    poses.Add(($"walk {k}", CrewPose.Evaluate(phase, 1f, 0f, t), false));
                    poses.Add(($"carry {k}", CrewPose.Evaluate(phase, 1f, 1f, t), false));
                }
                foreach (CrewAction action in new[] { CrewAction.Pull, CrewAction.Hit, CrewAction.Hold })
                {
                    for (int k = 0; k <= 4; k++)
                    {
                        CrewPoseAngles p = CrewPose.Evaluate(0f, 0f, 0f, t);
                        CrewPose.Apply(action, k / 4f, ref p);
                        poses.Add(($"{action} {k / 4f:F2}", p, action == CrewAction.Hit));
                    }
                }
                foreach ((string name, CrewPoseAngles pose, bool hit) in poses)
                {
                    CrewAvatar.ApplyPose(parts, rest, hipsRest, pose);
                    Vector3 torso = B(parts[1]).center, hips = B(parts[0]).center, head = B(parts[2]).center;
                    string at = $"crew_{index} {name}";
                    Assert.Greater(head.y, torso.y, at + ": head above the torso");
                    Assert.Less(B(parts[9]).min.y, hips.y - 0.3f, at + ": left foot under the hips");
                    Assert.Less(B(parts[10]).min.y, hips.y - 0.3f, at + ": right foot under the hips");
                    if (!hit)
                    {
                        Assert.Less(B(parts[5]).center.y, head.y, at + ": left hand below the head");
                        Assert.Less(B(parts[6]).center.y, head.y, at + ": right hand below the head");
                    }
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 c = B(parts[i]).center;
                        float flat = new Vector2(c.x - torso.x, c.z - torso.z).magnitude;
                        Assert.Less(flat, 0.6f, $"{at}: {CrewAvatar.PartNames[i]} is {flat:F2} m out from the torso");
                    }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }

        [Test]
        public void TheFirstPersonArmsPointForward_WithNoTurnAtRest()
        {
            GameObject go = Spawn("hands");
            try
            {
                foreach (string name in new[] { "ArmL", "ArmR" })
                {
                    Transform arm = P(go, name);
                    Assert.Less(Quaternion.Angle(arm.localRotation, Quaternion.identity), 1f, $"{name}: {arm.localEulerAngles:F1}");
                    Bounds b = B(arm);
                    Assert.Greater(b.size.z, b.size.y, $"{name} lies along z: {b.size:F2}");
                    Assert.Greater(b.center.z, 0.1f, $"{name} reaches forward: {b.center:F2}");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
