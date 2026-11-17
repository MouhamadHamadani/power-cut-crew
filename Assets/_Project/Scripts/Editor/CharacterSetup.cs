using PowerCutCrew.Characters;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 10, slice F: puts the crew bodies and the first-person arms into the Player prefab (the capsule, the controller and every network component stay as they are)
    /// and makes the character tuning asset. The neighbors on the balconies are placed by <see cref="StreetSetup"/>. Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.CharacterSetup.Run
    /// </summary>
    public static class CharacterSetup
    {
        private const string Root = "Assets/_Project";
        public const string PlayerPrefab = Root + "/Prefabs/Net/Player.prefab";
        public const int Variants = 4;

        [MenuItem("Power Cut Crew/Setup/Build Characters (crew, hands)")]
        public static void Run()
        {
            ArtSetup.ImportAll();
            string tuning = $"{Root}/Config/Resources/CharacterTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<CharacterTuning>(tuning) == null) { AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<CharacterTuning>(), tuning); }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                foreach (string old in new[] { "Avatar" })
                {
                    Transform t = root.transform.Find(old);
                    if (t != null) { Object.DestroyImmediate(t.gameObject); }
                }
                var avatarGo = new GameObject("Avatar");
                avatarGo.transform.SetParent(root.transform, false);
                var avatar = avatarGo.AddComponent<CrewAvatar>();
                var so = new SerializedObject(avatar);
                SerializedProperty variants = so.FindProperty("_variants");
                variants.arraySize = Variants;
                for (int i = 0; i < Variants; i++)
                {
                    GameObject body = ArtSetup.AddArt(avatarGo.transform, "Characters", $"crew_{i}", Vector3.zero, Quaternion.identity, $"Crew{i}");
                    body.SetActive(false);
                    variants.GetArrayElementAtIndex(i).objectReferenceValue = body;
                }
                so.FindProperty("_capsule").objectReferenceValue = root.transform.Find("Body").GetComponent<Renderer>();
                so.ApplyModifiedPropertiesWithoutUndo();

                Transform eyes = root.transform.Find("CameraTarget");
                Transform oldHands = eyes.Find("Hands");
                if (oldHands != null) { Object.DestroyImmediate(oldHands.gameObject); }
                var handsGo = new GameObject("Hands");
                handsGo.transform.SetParent(eyes, false);
                var rig = handsGo.AddComponent<HandsRig>();
                GameObject arms = ArtSetup.AddArt(handsGo.transform, "Characters", "hands", Vector3.zero, Quaternion.identity);
                var rso = new SerializedObject(rig);
                rso.FindProperty("_armL").objectReferenceValue = arms.transform.Find("ArmL");
                rso.FindProperty("_armR").objectReferenceValue = arms.transform.Find("ArmR");
                rso.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[CharacterSetup] crew and hands are in the Player prefab");
        }

        /// <summary>A neighbor for a gameplay building, waist-up at a balcony rail, a window sill or the roof parapet.</summary>
        public static NeighborFigure Neighbor(Transform parent, int building, Vector3 position, Quaternion rotation)
        {
            GameObject go = ArtSetup.AddArt(parent, "Characters", "neighbor", Vector3.zero, Quaternion.identity, "Neighbor" + parent.childCount);
            go.transform.SetPositionAndRotation(position, rotation);
            var figure = go.AddComponent<NeighborFigure>();
            figure.Building = building;
            Transform body = go.transform.Find("Body");
            if (body == null) { body = go.transform; }   // a model with one top-level object comes in as that object
            figure.Bind(body, body.Find("ArmL"), body.Find("ArmR"));
            EditorUtility.SetDirty(figure);
            return figure;
        }
    }
}
