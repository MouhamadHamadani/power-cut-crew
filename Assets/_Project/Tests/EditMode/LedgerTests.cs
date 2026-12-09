using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PowerCutCrew.Editor;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>docs/ASSET_STATUS.md is complete: every audio, model and texture file is in a row, no row is stale, and every third-party row is mirrored in docs/THIRD_PARTY.md.</summary>
    public class LedgerTests
    {
        private const string Root = "Assets/_Project/";
        private static readonly string[] Folders = { "Audio", "Art/Models", "Art/Textures", "Art/Brand", "Art/UI", "Art/HowToPlay" };   // Brand and UI: Prompt 12; HowToPlay: Prompt 15

        private static List<string> Files()
        {
            var files = new List<string>();
            foreach (string folder in Folders)
            {
                if (!Directory.Exists(Root + folder)) { continue; }
                foreach (string path in Directory.GetFiles(Root + folder, "*", SearchOption.AllDirectories))
                {
                    string p = path.Replace('\\', '/');
                    if (p.EndsWith(".meta") || p.EndsWith(".gitkeep")) { continue; }
                    files.Add(p.Substring(Root.Length));
                }
            }
            return files;
        }

        [Test]
        public void EveryAudioModelAndTextureFileIsInTheLedger()
        {
            List<AssetLedger.Row> rows = AssetLedger.Load();
            Assert.IsNotEmpty(rows);
            var missing = new List<string>();
            foreach (string file in Files())
            {
                bool covered = false;
                foreach (AssetLedger.Row row in rows)
                {
                    foreach (string pattern in row.Files) { if (AssetLedger.Covers(pattern, file)) { covered = true; } }
                }
                if (!covered) { missing.Add(file); }
            }
            Assert.IsEmpty(missing, "not in docs/ASSET_STATUS.md: " + string.Join(", ", missing));
        }

        [Test]
        public void EveryLedgerRowHasFilesInTheProject_AStatus_AndALicense()
        {
            List<string> files = Files();
            foreach (AssetLedger.Row row in AssetLedger.Load())
            {
                Assert.IsNotEmpty(row.Files, row.Name + ": no Files pattern");
                foreach (string pattern in row.Files)
                {
                    Assert.IsTrue(files.Exists(f => AssetLedger.Covers(pattern, f)), $"{row.Name}: nothing matches {pattern}");
                }
                Assert.That(row.Status, Is.EqualTo("final").Or.EqualTo("placeholder"), row.Name);
                if (row.ThirdParty)
                {
                    Assert.That(row.License, Does.StartWith("CC0").Or.StartWith("OFL").Or.StartWith("MIT"), row.Name + ": only free, attribution-free or permissive licenses");
                    Assert.That(row.Source, Does.StartWith("http"), row.Name);
                }
            }
        }

        [Test]
        public void EveryThirdPartyRowIsMirroredInThirdPartyMd()
        {
            string thirdParty = File.ReadAllText(AssetLedger.ThirdPartyPath);
            foreach (AssetLedger.Row row in AssetLedger.Load())
            {
                if (row.ThirdParty) { StringAssert.Contains(row.Source, thirdParty, row.Name + " is not in docs/THIRD_PARTY.md"); }
            }
        }

        [Test]
        public void APatternCoversWhatItSays()
        {
            Assert.IsTrue(AssetLedger.Covers("Audio/SFX/Kenney/*", "Audio/SFX/Kenney/impactTin_medium_000.ogg"));
            Assert.IsTrue(AssetLedger.Covers("Art/Models/*.fbx", "Art/Models/Props/generator.fbx"));
            Assert.IsFalse(AssetLedger.Covers("Audio/Music/*", "Audio/SFX/Synth/gen_loop.wav"));
        }
    }
}
