using System;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using PowerCutCrew.Editor;

namespace PowerCutCrew.Tests.EditMode
{
    public class PlaytestBuildTests
    {
        [Test]
        public void LogsAndBurstSymbolsNeverGoToATester()
        {
            Assert.IsTrue(BuildTools.IsExcluded("Logs/net-metrics-host-1.json"));
            Assert.IsTrue(BuildTools.IsExcluded("Power Cut Crew_BurstDebugInformation_DoNotShip/x.pdb"));
            Assert.IsFalse(BuildTools.IsExcluded("PowerCutCrew.exe"));
            Assert.IsTrue(BuildTools.IsExcluded("steam_appid.txt"), "never inside the zip");
            Assert.IsFalse(BuildTools.IsExcluded("PowerCutCrew_Data/globalgamemanagers"));
        }

        [Test]
        public void TheZipHoldsTheBuildUnderOneFolderWithAReadme_AndNoLogs()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pcc-zip-" + Guid.NewGuid().ToString("N"));
            string zip = dir + ".zip";
            try
            {
                Directory.CreateDirectory(Path.Combine(dir, "Logs"));
                Directory.CreateDirectory(Path.Combine(dir, "PowerCutCrew_Data"));
                File.WriteAllText(Path.Combine(dir, "PowerCutCrew.exe"), "exe");
                File.WriteAllText(Path.Combine(dir, "steam_appid.txt"), "480");
                File.WriteAllText(Path.Combine(dir, "PowerCutCrew_Data", "data.bin"), "x");
                File.WriteAllText(Path.Combine(dir, "Logs", "player.log"), "log");
                BuildTools.ZipBuild(dir, zip, "hello");
                using (ZipArchive a = ZipFile.OpenRead(zip))
                {
                    var names = new System.Collections.Generic.List<string>();
                    foreach (ZipArchiveEntry e in a.Entries) { names.Add(e.FullName); }
                    CollectionAssert.AreEquivalent(new[] { "PowerCutCrew/PowerCutCrew.exe", "PowerCutCrew/PowerCutCrew_Data/data.bin", "PowerCutCrew/README.txt" }, names);
                }
            }
            finally
            {
                if (Directory.Exists(dir)) { Directory.Delete(dir, true); }
                if (File.Exists(zip)) { File.Delete(zip); }
            }
        }

        [Test]
        public void TheReadmeNamesTheControlsHowToJoinAndHowToReport()
        {
            StringAssert.Contains("F8", BuildTools.PlaytestReadme);
            StringAssert.Contains("Play solo", BuildTools.PlaytestReadme);
            StringAssert.Contains("Host (Steam)", BuildTools.PlaytestReadme);
            StringAssert.Contains("Logs", BuildTools.PlaytestReadme);
            StringAssert.Contains("steam_appid.txt", BuildTools.PlaytestReadme);
        }
    }
}
