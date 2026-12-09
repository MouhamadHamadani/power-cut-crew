using NUnit.Framework;
using PowerCutCrew.Characters;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Prompt 14b follow-up: the beam aims past the item in the hands (it lives on the held layer, right in front of the camera).</summary>
    public class FlashlightAimTests
    {
        private GameObject _wall, _held, _other;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject g in new[] { _wall, _held, _other }) { if (g != null) { Object.DestroyImmediate(g); } }
        }

        private static GameObject Cube(Vector3 at, Vector3 scale, int layer)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.transform.position = at;
            c.transform.localScale = scale;
            c.layer = layer;
            return c;
        }

        [Test]
        public void TheBeamAimsPastAHeldItem_AtTheWallBehindIt()
        {
            _wall = Cube(new Vector3(0f, 0f, 10.25f), new Vector3(20f, 20f, 0.5f), 0);
            _held = Cube(new Vector3(0f, 0f, 0.6f), new Vector3(0.3f, 0.3f, 0.3f), NetworkPhysicsItem.HeldLayer);
            Physics.SyncTransforms();
            Vector3 aim = PlayerFlashlight.AimPoint(Vector3.zero, Vector3.forward, 40f);
            Assert.AreEqual(10f, aim.z, 0.05f, "aimed at the wall, not at the item in the hands");
        }

        [Test]
        public void TheBeamStillHitsAnOrdinaryObjectInFront()
        {
            _other = Cube(new Vector3(0f, 0f, 3.15f), new Vector3(1f, 1f, 0.3f), 0);
            Physics.SyncTransforms();
            Vector3 aim = PlayerFlashlight.AimPoint(Vector3.zero, Vector3.forward, 40f);
            Assert.AreEqual(3f, aim.z, 0.05f);
        }

        [Test]
        public void WithNothingInTheWay_TheBeamAimsAtMaxDistance()
        {
            Assert.AreEqual(40f, PlayerFlashlight.AimPoint(Vector3.zero, Vector3.forward, 40f).z, 0.001f);
        }
    }
}
