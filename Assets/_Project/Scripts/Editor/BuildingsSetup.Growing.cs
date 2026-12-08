using PowerCutCrew.Cables;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 15 part 2, the growing street (Prompt 13 D): the strings (names of the three new buildings, the Next shift panel, the badges, the banner), the cover on the
    /// socket prefab (shown on a vacant building's socket), then Street_01 rebuilt with its three new slots. Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.BuildingsSetup.RunGrowingStreet
    /// </summary>
    public static partial class BuildingsSetup
    {
        public static readonly string[] GrowingKeys =
        {
            "bld.name.4", "bld.name.5", "bld.name.6", "bld.growth_chip",
            "shift.next.title", "shift.next.row", "shift.next.row_new", "shift.next.badge_new", "shift.next.total", "shift.newbuilding",
        };

        [MenuItem("Power Cut Crew/Setup/Prompt 15 growing street")]
        public static void RunGrowingStreet()
        {
            CreateGrowingStrings();
            PatchSocketCover();
            AssetDatabase.SaveAssets();
            StreetSetup.Run();
            Debug.Log("[BuildingsSetup] the growing street is set up");
        }

        public static void CreateGrowingStrings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "bld.name.4", "Abu Fadi's building", "بناية أبو فادي");
            Add(ui, "bld.name.5", "Rima's building", "بناية ريما");
            Add(ui, "bld.name.6", "Ziad's building", "بناية زياد");
            Add(ui, "bld.growth_chip", "+{0} %", "+{0}٪");
            // {0} the next shift of the run, {1} the run's length
            Add(ui, "shift.next.title", "Next shift ({0}/{1})", "الوردية التالية {0}/{1}");   // no brackets in Arabic: RTL breaks them round the digits (like shift.hud.run)
            // {0} the building's name, {1} amps now, {2} amps in the next shift (one decimal)
            Add(ui, "shift.next.row", "{0}: {1} to {2} A", "{0}: من {1} إلى {2} أمبير");
            Add(ui, "shift.next.row_new", "{0}: {2} A", "{0}: {2} أمبير");
            Add(ui, "shift.next.badge_new", "NEW", "جديد");
            Add(ui, "shift.next.total", "Total: {0} A", "المجموع: {0} أمبير");
            // {0} the building's name, {1} its amps
            Add(ui, "shift.newbuilding", "New building: {0} ({1} A)", "مبنى جديد: {0} ({1} أمبير)");
            EditorUtility.SetDirty(ui.SharedData);
            AssetDatabase.SaveAssets();   // also run alone: -executeMethod PowerCutCrew.Editor.BuildingsSetup.CreateGrowingStrings
        }

        /// <summary>A grey cover with a strip of tape over the socket plate, off by default (the socket shows it while its building is vacant).</summary>
        private static void PatchSocketCover()
        {
            const string path = Root + "/Prefabs/CoreLoop/PowerSocket.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform plate = root.transform.Find("Plate");
                Transform old = plate.Find("Cover");
                if (old != null) { Object.DestroyImmediate(old.gameObject); }
                var cover = new GameObject("Cover");
                cover.transform.SetParent(plate, false);
                cover.transform.localPosition = new Vector3(0f, 0f, 0.1f);
                Material grey = ArtSetup.ArtMaterial("SocketCover", new Color(0.42f, 0.44f, 0.48f), null, Color.black);
                Material tape = ArtSetup.ArtMaterial("SocketCoverTape", new Color(0.86f, 0.25f, 0.2f), null, Color.black);
                CoverPiece("Board", cover.transform, Vector3.zero, new Vector3(0.6f, 0.7f, 0.03f), Quaternion.identity, grey);
                CoverPiece("Tape", cover.transform, new Vector3(0f, 0f, 0.02f), new Vector3(0.82f, 0.09f, 0.01f), Quaternion.Euler(0f, 0f, 40f), tape);
                cover.SetActive(false);
                var so = new SerializedObject(root.GetComponent<PowerSocket>());
                so.FindProperty("_cover").objectReferenceValue = cover;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void CoverPiece(string name, Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());   // only looks: the plate's own collider stays the socket's
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
