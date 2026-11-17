using UnityEditor;
using UnityEditor.Localization;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 11 (Beta 0.1 bug fixes): the strings the fixes need, added to the UI table without rebuilding any prefab or scene. Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.BuildingsSetup.RunFixes
    /// </summary>
    public static partial class BuildingsSetup
    {
        public static readonly string[] FixKeys = { "up.host_only", "up.closed", "up.need", "up.locked_first" };

        [MenuItem("Power Cut Crew/Setup/Prompt 11 fixes (strings)")]
        public static void RunFixes()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "up.host_only", "Only the host can buy", "الشراء للمضيف فقط");
            Add(ui, "up.closed", "Shop is closed", "المتجر مغلق");
            Add(ui, "up.need", "Need {0} $ more", "ينقصك {0} $");
            Add(ui, "up.locked_first", "Locked: buy outlet {0} first", "مقفل: اشترِ المخرج {0} أولاً");
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[Setup] Prompt 11 strings are in the UI table");
        }
    }
}
