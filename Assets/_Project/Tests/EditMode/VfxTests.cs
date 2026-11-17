using System;
using NUnit.Framework;
using PowerCutCrew.Editor;
using PowerCutCrew.Vfx;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Slice E: every effect has a pooled prefab of at most 60 particles, and the budget keeps the street at or below 600.</summary>
    public class VfxTests
    {
        private static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(VfxSetup.LibraryPath);

        [Test]
        public void EveryEffectHasAPrefab_AtMostSixtyParticles_AndLoopsLoop()
        {
            VfxLibrary lib = Library;
            Assert.AreEqual(60, lib.MaxPerSystem);
            Assert.AreEqual(600, lib.MaxLive);
            foreach (VfxId id in Enum.GetValues(typeof(VfxId)))
            {
                if (id == VfxId.None) { continue; }
                ParticleSystem ps = lib.Get(id);
                Assert.IsNotNull(ps, $"no prefab for {id}");
                Assert.LessOrEqual(ps.main.maxParticles, lib.MaxPerSystem, id.ToString());
                Assert.LessOrEqual(PowerCutCrew.Vfx.VfxManager.Particles(ps), lib.MaxPerSystem, id + " with its layers");
                Assert.AreEqual(id.ToString().EndsWith("Loop"), ps.main.loop, $"{id}: loop flag");
                Assert.IsFalse(ps.main.playOnAwake, id.ToString());
                Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace, $"{id}: effects stay where they were made");
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(renderer.sharedMaterial, id.ToString());
                Assert.IsNotNull(renderer.sharedMaterial.GetTexture("_BaseMap"), $"{id}: no sprite");
                // what it can emit in its lifetime never needs more than its cap by much: a burst fits
                ParticleSystem.Burst[] bursts = new ParticleSystem.Burst[ps.emission.burstCount];
                ps.emission.GetBursts(bursts);
                foreach (ParticleSystem.Burst b in bursts) { Assert.LessOrEqual(b.count.constant, ps.main.maxParticles, $"{id}: burst"); }
            }
        }

        [Test]
        public void TheBudgetNeverGoesOverTheLimit()
        {
            var budget = new VfxBudget(600);
            int started = 0;
            for (int i = 0; i < 40; i++) { if (budget.Reserve(60)) { started++; } }
            Assert.AreEqual(10, started, "ten effects of 60 fill the street");
            Assert.AreEqual(600, budget.Reserved);
            Assert.IsFalse(budget.Fits(1));
            budget.Release(60);
            Assert.IsTrue(budget.Reserve(44));
            Assert.IsFalse(budget.Reserve(44));
            budget.Release(10000);
            Assert.AreEqual(0, budget.Reserved, "never negative");
        }
    }
}
