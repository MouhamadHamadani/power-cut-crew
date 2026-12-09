using NUnit.Framework;
using PowerCutCrew.Characters;
using PowerCutCrew.Core;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    public class HoldStyleTests
    {
        // every kind of grabbable item in the prefabs
        private static readonly string[] Kinds = { "can", "plug", "wrench", "belt", "extinguisher" };

        [Test]
        public void EveryGrabbableKindHasAStyle()
        {
            HoldStyleTuning t = HoldStyleTuning.Instance;
            foreach (string kind in Kinds) { Assert.IsTrue(t.HasStyle(kind), kind + " has no hold style"); }
        }

        [Test]
        public void ToolsAreOneHandedAndTheDrumIsTwoHanded()
        {
            HoldStyleTuning t = HoldStyleTuning.Instance;
            foreach (string kind in new[] { "wrench", "plug", "belt", "extinguisher", "can" }) { Assert.AreEqual(HoldStyle.OneHandRight, t.StyleFor(kind), kind); }
            Assert.AreEqual(HoldStyle.TwoHand, t.StyleFor("drum"));
        }

        [Test]
        public void HandsFollowThePitchInPartAndAreClamped()
        {
            HoldStyleTuning t = HoldStyleTuning.Instance;
            Assert.AreEqual(0f, HandPitch.World(0f, t), 1e-4f);
            Assert.AreEqual(60f * t.HandPitchFollow > t.HandPitchMax ? t.HandPitchMax : 60f * t.HandPitchFollow, HandPitch.World(60f, t), 1e-3f);
            Assert.AreEqual(t.HandPitchMax, HandPitch.World(85f * 10f, t), 1e-3f);
            Assert.AreEqual(t.HandPitchMin, HandPitch.World(-900f, t), 1e-3f);
        }

        [Test]
        public void PitchSurvivesOneByte()
        {
            foreach (float p in new[] { -80f, -35f, 0f, 12.5f, 60f, 85f })
            {
                Assert.AreEqual(p, HandPitch.Dequantize(HandPitch.Quantize(p)), 0.4f);
            }
        }

        [Test]
        public void ReachPutsTheHandOnThePoint()
        {
            // forward kinematics of the same two bones: angles from hanging down, negative swings forward
            foreach (var target in new[] { (up: -0.1f, fwd: 0.45f), (up: -0.35f, fwd: 0.3f), (up: 0.1f, fwd: 0.3f) })
            {
                CrewPose.Reach(target.up, target.fwd, 0.3f, 0.28f, out float arm, out float fore);
                float a = -arm * Mathf.Deg2Rad, f = (-arm - fore) * Mathf.Deg2Rad;
                float fwd = 0.3f * Mathf.Sin(a) + 0.28f * Mathf.Sin(f);
                float up = -0.3f * Mathf.Cos(a) - 0.28f * Mathf.Cos(f);
                Assert.AreEqual(target.fwd, fwd, 0.02f, "forward for " + target);
                Assert.AreEqual(target.up, up, 0.02f, "up for " + target);
            }
        }

        [Test]
        public void ReachOutOfRangeIsAStraightArm()
        {
            CrewPose.Reach(-0.2f, 2f, 0.3f, 0.28f, out float arm, out float fore);
            Assert.AreEqual(0f, fore, 1e-4f);
            Assert.Less(arm, -60f);
        }
    }
}
