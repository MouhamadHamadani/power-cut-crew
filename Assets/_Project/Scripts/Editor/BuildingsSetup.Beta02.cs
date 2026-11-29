using UnityEditor;
using UnityEditor.Localization;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 13 (Beta 0.2): the strings of the new features, added to the UI table without rebuilding any prefab or scene. Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.BuildingsSetup.RunBeta02Strings
    /// </summary>
    public static partial class BuildingsSetup
    {
        public static readonly string[] Beta02Keys =
        {
            "bld.line.recovered.0", "bld.line.recovered.1",
        };

        [MenuItem("Power Cut Crew/Setup/Prompt 13 strings")]
        public static void RunBeta02Strings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            // C1: an Angry building comes back (Lebanese dialect is allowed in neighbor lines)
            Add(ui, "bld.line.recovered.0", "OK, fine, give me power already!", "طيب خلص، عطوني كهربا!");
            Add(ui, "bld.line.recovered.1", "I calmed down. Don't make me regret it.", "هديت. لا تخلوني ندمان.");
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[Setup] Prompt 13 strings are in the UI table");
        }
    }
}
