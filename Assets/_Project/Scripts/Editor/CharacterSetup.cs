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
                    AssembleBody(body);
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

        /// <summary>Joint hierarchy of the body models (child, parent). The FBX parts come in flat, each at its joint (tools/blender, Model(flat=True)).</summary>
        public static readonly (string child, string parent)[] Joints =
        {
            ("Torso", "Hips"), ("Head", "Torso"), ("ArmL", "Torso"), ("ArmR", "Torso"), ("ForearmL", "ArmL"), ("ForearmR", "ArmR"),
            ("LegL", "Hips"), ("LegR", "Hips"), ("ShinL", "LegL"), ("ShinR", "LegR"), ("HandR", "ForearmR"),
        };

        /// <summary>
        /// Builds Hips > Torso > Head / ArmX > ForearmX, Hips > LegX > ShinX on a flat body model (Prompt 11, bug 4: Blender's parented export turned and moved the parts).
        /// Unpacks the model instance, re-parents in place (world positions kept) and leaves every part with no rest rotation.
        /// </summary>
        public static void AssembleBody(GameObject model)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(model)) { PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(model), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); }
            foreach ((string child, string parent) in Joints)
            {
                Transform c = CrewAvatar.Find(model.transform, child), p = CrewAvatar.Find(model.transform, parent);
                if (c == null || p == null) { continue; }
                c.SetParent(p, true);
                c.localRotation = Quaternion.identity;
            }
        }

        /// <summary>A whole neighbor standing with its feet at <paramref name="feet"/> (a checked spot: see NeighborSpots), facing the street. Every second one wears a headscarf.</summary>
        public static NeighborFigure Neighbor(Transform parent, int building, Vector3 feet, Quaternion rotation, int nth = 0)
        {
            string model = (building + nth) % 2 == 0 ? "neighbor" : "neighbor_scarf";
            GameObject go = ArtSetup.AddArt(parent, "Characters", model, Vector3.zero, Quaternion.identity, "Neighbor" + parent.childCount);
            AssembleBody(go);
            go.transform.SetPositionAndRotation(feet, rotation);
            var figure = go.AddComponent<NeighborFigure>();
            figure.Building = building;
            figure.Bind(CrewAvatar.Find(go.transform, "Torso"), CrewAvatar.Find(go.transform, "ArmL"), CrewAvatar.Find(go.transform, "ArmR"));
            EditorUtility.SetDirty(figure);
            return figure;
        }
    }
}
