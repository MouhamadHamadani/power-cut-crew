using NUnit.Framework;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Editor;
using UnityEditor;
using UnityEngine.Localization.Tables;

namespace PowerCutCrew.Tests.EditMode
{
    public class GameSettingsTests
    {
        [SetUp]
        public void Clean() => GameSettings.ResetAll();

        [TearDown]
        public void CleanAfter() => GameSettings.ResetAll();

        [Test]
        public void DefaultsAreSane()
        {
            Assert.AreEqual(10, GameSettings.MasterVolume);
            Assert.AreEqual(5, GameSettings.Sensitivity);
            Assert.AreEqual(1f, GameSettings.SensitivityScale);
            Assert.IsFalse(GameSettings.InvertY);
            Assert.IsTrue(GameSettings.Fullscreen);
            Assert.AreEqual("", GameSettings.Language);
        }

        [Test]
        public void EverySettingIsStoredAndComesBack()
        {
            GameSettings.MasterVolume = 3;
            GameSettings.MusicVolume = 0;
            GameSettings.SfxVolume = 7;
            GameSettings.Sensitivity = 9;
            GameSettings.InvertY = true;
            GameSettings.Fullscreen = false;
            GameSettings.VSync = true;
            GameSettings.ResolutionWidth = 1280;
            GameSettings.ResolutionHeight = 720;
            GameSettings.Language = "ar";
            // PlayerPrefs is the only storage: nothing is cached in the class
            Assert.AreEqual(3, GameSettings.MasterVolume);
            Assert.AreEqual(0, GameSettings.MusicVolume);
            Assert.AreEqual(7, GameSettings.SfxVolume);
            Assert.AreEqual(9, GameSettings.Sensitivity);
            Assert.AreEqual(1.8f, GameSettings.SensitivityScale, 1e-4f);
            Assert.IsTrue(GameSettings.InvertY);
            Assert.IsFalse(GameSettings.Fullscreen);
            Assert.IsTrue(GameSettings.VSync);
            Assert.AreEqual(1280, GameSettings.ResolutionWidth);
            Assert.AreEqual(720, GameSettings.ResolutionHeight);
            Assert.AreEqual("ar", GameSettings.Language);
        }

        [Test]
        public void ValuesAreClamped_AndResetAllGoesBackToDefaults()
        {
            GameSettings.MasterVolume = 99;
            GameSettings.Sensitivity = -4;
            Assert.AreEqual(GameSettings.MaxVolume, GameSettings.MasterVolume);
            Assert.AreEqual(1, GameSettings.Sensitivity);
            GameSettings.ResetAll();
            Assert.AreEqual(10, GameSettings.MasterVolume);
            Assert.AreEqual(5, GameSettings.Sensitivity);
        }

        [Test]
        public void EverySettingsStringExistsInBothLanguages()
        {
            foreach (string locale in new[] { "en", "ar" })
            {
                string[] guids = AssetDatabase.FindAssets($"UI_{locale} t:StringTable");
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(AssetDatabase.GUIDToAssetPath(guids[0]));
                foreach (string key in PlaytestSetup.StringKeys)
                {
                    StringTableEntry entry = table.GetEntry(key);
                    Assert.IsTrue(entry != null && !string.IsNullOrWhiteSpace(entry.Value), $"{locale}: {key}");
                }
            }
        }
    }

    public class SoloPresetTests
    {
        [TearDown]
        public void Clean()
        {
            SoloMode.Reset();
            SoloMode.PlayerCount = null;
        }

        [Test]
        public void SoloIsOnOnlyWhileRequestedAndAlone()
        {
            int players = 1;
            SoloMode.PlayerCount = () => players;
            Assert.IsFalse(SoloMode.Active, "not requested");
            SoloMode.Requested = true;
            Assert.IsTrue(SoloMode.Active);
            players = 2;
            Assert.IsFalse(SoloMode.Active, "a friend joined: the normal street");
            players = 1;
            Assert.IsTrue(SoloMode.Active, "and back to solo when the friend leaves");
        }

        [Test]
        public void ThePresetLowersDemandAndBreakdownsAndSlowsMelting_OnlyWhileSolo()
        {
            Assert.IsNotNull(SoloTuning.Instance, "Resources/SoloTuning.asset");
            SoloMode.PlayerCount = () => 1;
            Assert.AreEqual(3, SoloTuning.RequestingFor(3), "multiplayer street unchanged");
            Assert.AreEqual(1f, SoloTuning.BreakdownScale);
            Assert.AreEqual(1f, SoloTuning.MeltTimeScale);
            SoloMode.Requested = true;
            Assert.Less(SoloTuning.RequestingFor(3), 3);
            Assert.Less(SoloTuning.BreakdownScale, 1f);
            Assert.Greater(SoloTuning.MeltTimeScale, 1f);
            Assert.AreEqual(1, SoloTuning.RequestingFor(1), "never raises");
        }

        [Test]
        public void ABreakdownChanceScaleOfZeroMeansNoBreakdowns_OneMeansTheNormalOnes()
        {
            BreakdownSettings s = BreakdownSettings.Defaults;
            s.SputterChancePerSecond = s.BeltChancePerSecond = s.BreakerChancePerSecond = 1f;
            var inputs = new DirectorInputs { ShiftRunning = true, GeneratorRunning = true, FuelFraction = 0.6f, Heat = 30f, LoadAmps = 6f, RatedAmps = 10f };
            int Count(float scale)
            {
                var d = new BreakdownDirector(s, 1) { ChanceScale = scale };
                int n = 0;
                for (float t = 0f; t < 120f; t += 0.1f) { if (d.Tick(0.1f, inputs).HasValue) { n++; inputs.ActiveMask = 0; } }
                return n;
            }
            Assert.AreEqual(0, Count(0f));
            Assert.Greater(Count(1f), 0);
        }

        [Test]
        public void AnOverloadedCableMeltsLaterWhenTheMeltTimeIsScaled_AndCoolingIsNotSlowed()
        {
            float SecondsToMelt(float scale)
            {
                var heat = new CableHeatModel(CableHeatSettings.Defaults);
                float t = 0f;
                while (!heat.Tick(0.1f, 20f, 10f, scale) && t < 1000f) { t += 0.1f; }
                return t;
            }
            float normal = SecondsToMelt(1f), solo = SecondsToMelt(1.5f);
            Assert.AreEqual(normal * 1.5f, solo, normal * 0.05f);

            var cooling = new CableHeatModel(CableHeatSettings.Defaults);
            cooling.Set(50f);
            cooling.Tick(1f, 0f, 10f, 1.5f);
            var cooling2 = new CableHeatModel(CableHeatSettings.Defaults);
            cooling2.Set(50f);
            cooling2.Tick(1f, 0f, 10f, 1f);
            Assert.AreEqual(cooling2.Heat, cooling.Heat, 1e-4f);
        }
    }
}
