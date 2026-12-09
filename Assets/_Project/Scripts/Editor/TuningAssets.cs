using System;
using System.IO;
using PowerCutCrew.Core;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Every <see cref="TuningConfig"/> type has its asset in Config/Resources (so every tunable number can be edited in the Editor): missing ones are created with the code
    /// defaults, existing ones are saved again so that new fields show up in them. Re-runnable. Batch: -executeMethod PowerCutCrew.Editor.TuningAssets.Run
    /// </summary>
    public static class TuningAssets
    {
        public const string Folder = "Assets/_Project/Config/Resources";

        public static Type[] AllTypes()
        {
            var list = new System.Collections.Generic.List<Type>();
            foreach (Type t in TypeCache.GetTypesDerivedFrom<TuningConfig>())
            {
                if (!t.IsAbstract && t.Namespace != null && t.Namespace.StartsWith("PowerCutCrew") && !t.Namespace.Contains("Tests")) { list.Add(t); }
            }
            return list.ToArray();
        }

        public static bool HasAsset(Type t) => AssetDatabase.FindAssets("t:" + t.Name, new[] { Folder }).Length > 0;

        [MenuItem("Power Cut Crew/Setup/Tuning assets")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            int made = 0;
            foreach (Type t in AllTypes())
            {
                if (HasAsset(t)) { continue; }
                var asset = (ScriptableObject)ScriptableObject.CreateInstance(t);
                AssetDatabase.CreateAsset(asset, $"{Folder}/{t.Name}.asset");
                made++;
                Debug.Log($"[Setup] tuning asset created: {t.Name}");
            }
            foreach (string guid in AssetDatabase.FindAssets("t:TuningConfig", new[] { Folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<TuningConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) { EditorUtility.SetDirty(asset); }   // saved again: fields added since it was made are written
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Setup] tuning assets: {made} created, all saved");
        }
    }
}
