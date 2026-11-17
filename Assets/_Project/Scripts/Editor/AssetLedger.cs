using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace PowerCutCrew.Editor
{
    /// <summary>Reads docs/ASSET_STATUS.md (plain C#): the ledger of every asset in the build. The tests and the credits screen are built from it.</summary>
    public static class AssetLedger
    {
        public const string Path = "docs/ASSET_STATUS.md";
        public const string ThirdPartyPath = "docs/THIRD_PARTY.md";

        public class Row
        {
            public string Name, Source, License, Status;
            public bool ThirdParty;
            public List<string> Files = new List<string>();
        }

        public static List<Row> Load() => Parse(File.ReadAllText(Path));

        public static List<Row> Parse(string markdown)
        {
            var rows = new List<Row>();
            int section = 0;   // 1 third-party, 2 ours
            foreach (string raw in markdown.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("## ")) { section = line.Contains("Third-party") ? 1 : (line.Contains("Our own") ? 2 : 0); continue; }
                if (section == 0 || !line.StartsWith("|") || line.StartsWith("|---") || line.StartsWith("| Name")) { continue; }
                string[] cells = line.Trim('|').Split('|');
                if (section == 1 && cells.Length >= 7)
                {
                    rows.Add(new Row { ThirdParty = true, Name = cells[0].Trim(), Source = cells[1].Trim(), License = cells[2].Trim(), Files = Patterns(cells[4]), Status = cells[5].Trim() });
                }
                else if (section == 2 && cells.Length >= 5)
                {
                    rows.Add(new Row { Name = cells[0].Trim(), Source = cells[1].Trim(), License = "ours", Files = Patterns(cells[2]), Status = cells[3].Trim() });
                }
            }
            return rows;
        }

        private static List<string> Patterns(string cell)
        {
            var list = new List<string>();
            foreach (Match m in Regex.Matches(cell, "`([^`]+)`")) { list.Add(m.Groups[1].Value); }
            return list;
        }

        /// <summary>Does a Files pattern (relative to Assets/_Project, * matches anything) cover this path?</summary>
        public static bool Covers(string pattern, string relativePath)
        {
            return Regex.IsMatch(relativePath.Replace('\\', '/'), "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$");
        }
    }
}
