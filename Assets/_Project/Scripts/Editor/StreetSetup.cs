using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Net;
using PowerCutCrew.Street;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 10, slice D: builds Street_01, the dressed Beirut street at night, from a fresh copy of Street_Greybox. The gameplay layout (anchors, colliders, the play area) is
    /// the copy's and is not moved; everything added hangs under one "StreetArt" object and is only looks, except the solid things on the far edge of the square (cars, poles,
    /// the kiosk), which are out of reach of the cables. The grey-box scene itself is never written. Re-runnable (it starts from a new copy every time).
    /// Batch: -executeMethod PowerCutCrew.Editor.StreetSetup.Run
    /// </summary>
    public static class StreetSetup
    {
        private const string Root = "Assets/_Project";
        public const string Greybox = Root + "/Scenes/Street_Greybox.unity";
        public const string Street = Root + "/Scenes/Street_01.unity";
        private const string TextureDir = Root + "/Art/Textures/Street";
        private const string Downloads = @"C:\Dev\asset-downloads\polyhaven";
        private const float Half = 20f;          // the play area is 40 x 40 m
        private const float SolidFrom = 15.5f;   // nothing solid is added closer to the generator than this: the cables reach 15 m at most

        /// <summary>Shop signs: key, English, Arabic. The first four are the gameplay buildings'.</summary>
        public static readonly string[][] Signs =
        {
            new[] { "street.sign.0", "Abu Khalil Market", "سوبرماركت أبو خليل" },
            new[] { "street.sign.1", "Umm Hassan Bakery", "فرن أم حسن" },
            new[] { "street.sign.2", "Salim the Barber", "حلاق سليم" },
            new[] { "street.sign.3", "Nada Pharmacy", "صيدلية ندى" },
            new[] { "street.sign.4", "Corner Kiosk", "دكانة الزاوية" },
            new[] { "street.sign.5", "Phones and Repair", "تصليح هواتف" },
            new[] { "street.sign.6", "Cafe", "قهوة الحي" },
            new[] { "street.sign.7", "Hardware", "عدّة وخردوات" },
            new[] { "street.sign.8", "Fresh Juice", "عصير طازج" },
            new[] { "street.sign.9", "Tailor", "خيّاط" },
        };

        private static readonly string[] Blocks = { "block_a", "block_b", "block_c", "block_d", "block_e", "block_f" };
        private static readonly float[] BlockWidth = { 9f, 11f, 8f, 12f, 9.5f, 10.5f };
        private static readonly float[] BlockDepth = { 8f, 8f, 8f, 9f, 8f, 9f };

        private static System.Random _rng;
        private static Transform _art;
        private static Material _asphalt, _sidewalk, _curb, _patch, _puddle, _paint, _fence, _wire;
        private static readonly List<Vector3> _poleWires = new List<Vector3>();
        private static readonly List<Vector3> _facadeWires = new List<Vector3>();
        private static readonly List<StreetMood.StreetLight> _lights = new List<StreetMood.StreetLight>();
        private static int _signCursor;

        [MenuItem("Power Cut Crew/Setup/Build Street_01 (the dressed street)")]
        public static void Run()
        {
            ArtSetup.ImportAll();
            CreateStrings();
            ImportTextures();
            CreateMaterials();
            string tuning = $"{Root}/Config/Resources/StreetTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<StreetTuning>(tuning) == null) { AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<StreetTuning>(), tuning); }
            foreach (string asset in new[] { "URP_High", "URP_Medium" })
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{Root}/Settings/Rendering/{asset}.asset");
                if (urp != null && urp.maxAdditionalLightsCount != 8) { urp.maxAdditionalLightsCount = 8; EditorUtility.SetDirty(urp); }
            }
            BuildScene();

            var net = AssetDatabase.LoadAssetAtPath<NetTuning>($"{Root}/Config/Resources/NetTuning.asset");
            net.GameScene = "Street_01";
            EditorUtility.SetDirty(net);
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene($"{Root}/Scenes/Bootstrap.unity", true),
                new EditorBuildSettingsScene($"{Root}/Scenes/MainMenu.unity", true),
            };
            string backdrop = $"{Root}/Scenes/MenuBackdrop.unity";   // MenuSetup's (Prompt 12): a re-run must not drop it
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(backdrop) != null) { scenes.Add(new EditorBuildSettingsScene(backdrop, true)); }
            scenes.Add(new EditorBuildSettingsScene(Street, true));
            scenes.Add(new EditorBuildSettingsScene(Greybox, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[StreetSetup] Street_01 built");
        }

        // ---------- strings, textures, materials ----------

        public static IEnumerable<string> StringKeys()
        {
            foreach (string[] s in Signs) { yield return s[0]; }
            foreach (string[] s in GrowingSigns) { yield return s[0]; }
        }

        private static void CreateStrings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            foreach (string[] s in System.Linq.Enumerable.Concat(Signs, GrowingSigns))
            {
                if (ui.SharedData.GetEntry(s[0]) == null) { ui.SharedData.AddKey(s[0]); }
                ((StringTable)ui.GetTable("en")).AddEntry(s[0], s[1]);
                ((StringTable)ui.GetTable("ar")).AddEntry(s[0], s[2]);
            }
            EditorUtility.SetDirty(ui.GetTable("en"));
            EditorUtility.SetDirty(ui.GetTable("ar"));
            EditorUtility.SetDirty(ui.SharedData);
        }

        private static readonly string[] TextureFiles =
        {
            "asphalt_02_diff_1k.jpg", "asphalt_02_nor_gl_1k.jpg", "concrete_floor_worn_001_diff_1k.jpg", "concrete_floor_worn_001_nor_gl_1k.jpg",
            "corrugated_iron_diff_1k.jpg", "corrugated_iron_nor_gl_1k.jpg", "kloppenheim_02_puresky_1k.hdr", "LICENSE-polyhaven.txt",
        };

        private static void ImportTextures()
        {
            Directory.CreateDirectory(TextureDir);
            foreach (string file in TextureFiles)
            {
                string from = Path.Combine(Downloads, file), to = $"{TextureDir}/{file}";
                if (!File.Exists(to) && File.Exists(from)) { File.Copy(from, to); }
            }
            AssetDatabase.Refresh();
            foreach (string file in TextureFiles)
            {
                var importer = AssetImporter.GetAtPath($"{TextureDir}/{file}") as TextureImporter;
                if (importer == null) { continue; }
                bool normal = file.Contains("_nor_"), sky = file.EndsWith(".hdr");
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                int size = sky ? 2048 : 1024;
                if (importer.textureType == type && importer.maxTextureSize == size && importer.wrapMode == (sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat)) { continue; }
                importer.textureType = type;
                importer.maxTextureSize = size;
                importer.wrapMode = sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (sky) { importer.mipmapEnabled = false; }
                importer.SaveAndReimport();
            }
        }

        private static Texture2D Tex(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureDir}/{file}");

        private static Material Lit(string name, Color color, string diffuse = null, string normal = null, float smoothness = 0.2f, Vector2? tiling = null)
        {
            string path = $"{Root}/Art/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            Vector2 scale = tiling ?? Vector2.one;
            if (diffuse != null && Tex(diffuse) != null) { m.SetTexture("_BaseMap", Tex(diffuse)); m.SetTextureScale("_BaseMap", scale); }
            if (normal != null && Tex(normal) != null)
            {
                m.SetTexture("_BumpMap", Tex(normal));
                m.SetTextureScale("_BumpMap", scale);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void CreateMaterials()
        {
            _asphalt = Lit("StreetAsphalt", new Color(0.62f, 0.62f, 0.66f), "asphalt_02_diff_1k.jpg", "asphalt_02_nor_gl_1k.jpg", 0.28f, new Vector2(3f, 3f));
            _sidewalk = Lit("StreetSidewalk", new Color(0.72f, 0.7f, 0.68f), "concrete_floor_worn_001_diff_1k.jpg", "concrete_floor_worn_001_nor_gl_1k.jpg", 0.15f, new Vector2(1.5f, 1.5f));
            _fence = Lit("StreetFence", new Color(0.6f, 0.62f, 0.66f), "corrugated_iron_diff_1k.jpg", "corrugated_iron_nor_gl_1k.jpg", 0.35f, new Vector2(2f, 1f));
            _curb = Lit("StreetCurb", new Color32(0xB8, 0xB4, 0xAA, 0xFF));
            _patch = Lit("StreetPatch", new Color(0.09f, 0.09f, 0.1f), null, null, 0.35f);
            _puddle = Lit("StreetPuddle", new Color(0.02f, 0.025f, 0.035f), null, null, 0.93f);
            _puddle.SetFloat("_EnvironmentReflections", 0f);   // lamps glint in a puddle; the whole night sky would make it a glowing oval
            _puddle.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            _paint = Lit("StreetPaint", new Color(0.78f, 0.77f, 0.72f), null, null, 0.1f);
            _wire = Lit("OverheadCable", new Color32(0x0A, 0x0B, 0x10, 0xFF), null, null, 0.1f);
            ArtSetup.ArtMaterial("ArtWindowMains", new Color32(0x22, 0x30, 0x3F, 0xFF), null, Color.black, true);
            ArtSetup.ArtMaterial("ArtWindowOwn", new Color(1f, 0.78f, 0.38f), null, new Color(1f, 0.78f, 0.38f) * 1.6f, true);

            string skyPath = $"{Root}/Art/Materials/StreetSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Panoramic")) { name = "StreetSky" };
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            Texture2D hdri = Tex("kloppenheim_02_puresky_1k.hdr");
            if (hdri != null) { sky.SetTexture("_MainTex", hdri); }
            sky.SetFloat("_Exposure", 0.55f);
            sky.SetColor("_Tint", new Color(0.42f, 0.46f, 0.6f));
            EditorUtility.SetDirty(sky);
        }

        private static VolumeProfile Profile(string name, System.Action<VolumeProfile> fill)
        {
            string path = $"{Root}/Settings/Rendering/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) { AssetDatabase.DeleteAsset(path); }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            fill(profile);
            foreach (VolumeComponent c in profile.components) { AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        // ---------- helpers ----------

        private static GameObject Place(string group, string model, Vector3 position, Quaternion rotation, Transform parent = null, float scale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ArtSetup.Model(group, model), parent != null ? parent : _art);
            go.transform.SetPositionAndRotation(position, rotation);
            if (!Mathf.Approximately(scale, 1f)) { go.transform.localScale = Vector3.one * scale; }
            return go;
        }

        private static GameObject Box(string name, Vector3 center, Vector3 size, Material material, bool solid, Quaternion? rotation = null, SurfaceKind? surface = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_art, false);
            go.transform.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) { Object.DestroyImmediate(go.GetComponent<Collider>()); }
            if (surface.HasValue) { go.AddComponent<SurfaceTag>().Kind = surface.Value; }
            return go;
        }

        /// <summary>A rotation whose back (-z, the front of every building and shop model) looks at the generator.</summary>
        private static Quaternion FaceCenter(Vector3 position)
        {
            Vector3 away = position;
            away.y = 0f;
            return Quaternion.LookRotation(away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward);
        }

        private static float Range(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        private static void Solid(GameObject go, Vector3 center, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        // ---------- the scene ----------

        private static void BuildScene()
        {
            // a fresh copy of the grey box that keeps Street_01's GUID (overwrite the file, do not delete the asset)
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Street) != null)
            {
                File.Copy(Greybox, Street, true);
                AssetDatabase.ImportAsset(Street, ImportAssetOptions.ForceUpdate);
            }
            else { AssetDatabase.CopyAsset(Greybox, Street); }
            Scene scene = EditorSceneManager.OpenScene(Street, OpenSceneMode.Single);
            _rng = new System.Random(2026);
            _poleWires.Clear();
            _facadeWires.Clear();
            _lights.Clear();
            _signCursor = 4;
            _art = new GameObject("StreetArt").transform;

            Light moon = Lighting();
            Ground();
            Obstacles();
            GameplayBuildings();
            Perimeter();
            Backdrop();
            Furniture();
            AddGrowingSlots();   // after everything that draws from the seeded random numbers, so the rest of the street stays as it was
            OverheadWires();

            var mood = _art.gameObject.AddComponent<StreetMood>();
            mood.Moon = moon;
            mood.Warm = MakeVolume("WarmGrade", Profile("Street01_Warm", p =>
            {
                var c = p.Add<ColorAdjustments>(true);
                c.colorFilter.Override(new Color(1f, 0.92f, 0.8f));
                c.saturation.Override(10f);
                var w = p.Add<WhiteBalance>(true);
                w.temperature.Override(18f);
            }));
            mood.Cold = MakeVolume("ColdGrade", Profile("Street01_Cold", p =>
            {
                var c = p.Add<ColorAdjustments>(true);
                c.colorFilter.Override(new Color(0.76f, 0.85f, 1f));
                c.saturation.Override(-22f);
                c.postExposure.Override(-0.3f);
                var w = p.Add<WhiteBalance>(true);
                w.temperature.Override(-22f);
            }));
            mood.MainsWindows = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/ArtWindowMains.mat");
            mood.OwnWindows = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/ArtWindowOwn.mat");
            mood.Lights = _lights.ToArray();

            foreach (MeshRenderer r in _art.GetComponentsInChildren<MeshRenderer>(true))
            {
                // text and the neighbors (they move) are not batched
                if (r.GetComponent<TMP_Text>() == null && r.GetComponentInParent<PowerCutCrew.Characters.NeighborFigure>() == null) { GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic); }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Volume MakeVolume(string name, VolumeProfile profile)
        {
            var v = new GameObject(name).AddComponent<Volume>();
            v.transform.SetParent(_art, false);
            v.isGlobal = true;
            v.priority = 1f;
            v.weight = 0f;
            v.sharedProfile = profile;
            return v;
        }

        private static Light Lighting()
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/StreetSky.mat");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = StreetTuning.Instance.MainsAmbient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = StreetTuning.Instance.MainsFog;
            RenderSettings.fogDensity = StreetTuning.Instance.MainsFogDensity;
            RenderSettings.reflectionIntensity = 0.3f;   // the night sky in the puddles and on wet paint, not a mirror
            Camera cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (cam != null) { cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = 220f; }
            GameObject warm = GameObject.Find("Warm Light");
            if (warm != null) { Object.DestroyImmediate(warm); }   // the generator has its own work lamp now
            Light moon = GameObject.Find("Moon") != null ? GameObject.Find("Moon").GetComponent<Light>() : null;
            if (moon != null)
            {
                moon.color = new Color(0.6f, 0.7f, 1f);
                moon.intensity = StreetTuning.Instance.MainsMoon;
                moon.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                RenderSettings.sun = moon;
            }
            GameObject global = GameObject.Find("Global Volume");
            if (global != null)
            {
                global.GetComponent<Volume>().sharedProfile = Profile("Street01_Base", p =>
                {
                    var bloom = p.Add<Bloom>(true);
                    bloom.threshold.Override(1f);
                    bloom.intensity.Override(0.55f);
                    bloom.scatter.Override(0.6f);
                    var vignette = p.Add<Vignette>(true);
                    vignette.intensity.Override(0.26f);
                    vignette.smoothness.Override(0.4f);
                    var tone = p.Add<Tonemapping>(true);
                    tone.mode.Override(TonemappingMode.Neutral);
                    var color = p.Add<ColorAdjustments>(true);
                    color.contrast.Override(8f);
                });
            }
            return moon;
        }

        private static void Ground()
        {
            GameObject ground = GameObject.Find("Ground");
            if (ground != null)
            {
                ground.GetComponent<Renderer>().enabled = false;   // the collider stays; the tiles below are what you see
                if (ground.GetComponent<SurfaceTag>() == null) { ground.AddComponent<SurfaceTag>().Kind = SurfaceKind.Asphalt; }
            }
            // asphalt in 8 m tiles (so each tile gets its own nearest lights), a little wider than the play area
            for (int x = -3; x <= 3; x++)
            {
                for (int z = -3; z <= 3; z++)
                {
                    GameObject tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    tile.name = $"Asphalt_{x + 3}_{z + 3}";
                    Object.DestroyImmediate(tile.GetComponent<Collider>());
                    tile.transform.SetParent(_art, false);
                    tile.transform.SetPositionAndRotation(new Vector3(x * 8f, 0.002f, z * 8f), Quaternion.Euler(90f, 0f, 0f));
                    tile.transform.localScale = new Vector3(8f, 8f, 1f);
                    tile.GetComponent<Renderer>().sharedMaterial = _asphalt;
                }
            }
            // worn patches, puddles, a crossing by the spawn points, manholes: all flat, nothing to trip a cable
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = new Vector3(Range(-15f, 15f), 0.006f, Range(-15f, 15f));
                Box($"Patch{i}", p, new Vector3(Range(1.2f, 3.5f), 0.004f, Range(1f, 2.6f)), _patch, false, Quaternion.Euler(0f, Range(0f, 180f), 0f));
            }
            Vector3[] puddles = { new Vector3(-5.5f, 0.009f, -3.5f), new Vector3(4.5f, 0.009f, 6.5f), new Vector3(11f, 0.009f, -9f), new Vector3(-12f, 0.009f, 9f) };
            for (int i = 0; i < puddles.Length; i++)
            {
                GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                puddle.name = $"Puddle{i}";
                Object.DestroyImmediate(puddle.GetComponent<Collider>());
                puddle.transform.SetParent(_art, false);
                puddle.transform.SetPositionAndRotation(puddles[i], Quaternion.Euler(0f, Range(0f, 180f), 0f));
                puddle.transform.localScale = new Vector3(Range(1.4f, 2.6f), 0.002f, Range(1f, 1.8f));
                puddle.GetComponent<Renderer>().sharedMaterial = _puddle;
            }
            for (int i = 0; i < 6; i++) { Box($"Crossing{i}", new Vector3(-3.75f + i * 1.5f, 0.007f, 11.4f), new Vector3(0.7f, 0.004f, 2.6f), _paint, false); }
            Place("Street", "manhole", new Vector3(3.2f, 0f, -2.6f), Quaternion.Euler(0f, 25f, 0f));
            Place("Street", "manhole", new Vector3(-9.5f, 0f, -4.5f), Quaternion.identity);
        }

        /// <summary>The four grey obstacles keep their colliders; a model of the same size stands in their place.</summary>
        private static void Obstacles()
        {
            string[] models = { "planter_box", "skip_bin", "barrier_wall", "power_cabinet" };
            for (int i = 0; i < models.Length; i++)
            {
                GameObject o = GameObject.Find($"Obstacle{i}");
                if (o == null) { continue; }
                o.GetComponent<Renderer>().enabled = false;
                Vector3 foot = o.transform.position - Vector3.up * (o.transform.localScale.y * 0.5f);
                Place("Street", models[i], foot, o.transform.rotation);
            }
        }

        private static void SignText(GameObject sign, string[] text)
        {
            Transform anchor = sign.transform.Find("Text");
            var lalezar = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{Root}/Art/Fonts/Lalezar SDF.asset");
            var bowlby = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{Root}/Art/Fonts/BowlbyOne SDF.asset");
            var night = new Color32(0x0F, 0x16, 0x30, 0xFF);

            var arGo = new GameObject("TextAr");
            arGo.transform.SetParent(sign.transform, false);
            arGo.transform.SetPositionAndRotation(anchor.position + anchor.up * 0.1f, anchor.rotation);
            var ar = arGo.AddComponent<RTLTextMeshPro3D>();
            ar.Farsi = PowerCutCrew.Localization.LocalizedRtlText.Farsi;
            Style(ar, lalezar, 4.4f, night, new Vector2(2.15f, 0.4f));
            ar.text = text[2];

            var enGo = new GameObject("TextEn");
            enGo.transform.SetParent(sign.transform, false);
            enGo.transform.SetPositionAndRotation(anchor.position - anchor.up * 0.19f, anchor.rotation);
            var en = enGo.AddComponent<TextMeshPro>();
            Style(en, bowlby, 2.1f, new Color32(0xC2, 0x66, 0x1A, 0xFF), new Vector2(2.15f, 0.22f));
            en.text = text[1];
        }

        private static void Style(TMP_Text t, TMP_FontAsset font, float size, Color color, Vector2 box)
        {
            t.font = font;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.6f;
            t.fontSizeMax = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = box;
        }

        private static Light StreetLamp(Transform lampEmpty, LightPower power, int building, Renderer glow, float intensity = 38f, float range = 14f)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(lampEmpty.parent, false);
            go.transform.SetPositionAndRotation(lampEmpty.position, Quaternion.LookRotation(Vector3.down));
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 125f;
            light.innerSpotAngle = 70f;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, 0.8f, 0.52f);
            light.shadows = LightShadows.None;
            _lights.Add(new StreetMood.StreetLight { Light = light, Power = power, Building = building, Glow = glow, Halo = ArtSetup.Halo(lampEmpty.parent, lampEmpty.position, 2.2f) });
            return light;
        }

        /// <summary>
        /// Prompt 11, bug 5: whole neighbors, standing only where a person can stand: on a balcony slab (between the wall and the railing, beside the chair) and on the
        /// roof behind the front parapet. Every spot is checked (<see cref="NeighborSpots"/>); a spot that fails is skipped and logged, never moved onto a wall.
        /// </summary>
        private static void PlaceNeighbors(int building, Transform holder, Transform model)
        {
            List<Collider> probes = NeighborSpots.AddProbes(holder);
            try
            {
                Vector3 street = -holder.forward;   // the holder looks at the building from the socket: the street is behind it
                Quaternion facing = Quaternion.LookRotation(street, Vector3.up);
                int placed = 0, tried = 0;
                foreach (Transform child in model)
                {
                    if (!child.name.StartsWith("Balcony_")) { continue; }
                    // the marker is 0.55 m out from the wall in the middle of the slab; the chair or the pot stands 0.5 m to its right
                    Vector3 facade = child.position - street * 0.55f;
                    Vector3 at = child.position - child.right * 0.32f - street * 0.05f;
                    tried++;
                    if (NeighborSpots.Valid(at, 0.4f, facade, street, out Vector3 feet, out string why))
                    {
                        CharacterSetup.Neighbor(holder, building, feet, facing, placed);
                        placed++;
                    }
                    else { Debug.Log($"[StreetSetup] building {building}: no neighbor on {child.name} ({why})"); }
                }
                // the roof: behind the front parapet (0.18 m thick), along the front
                float roofY = model.Find("Roof_0").position.y;
                foreach (float x in new[] { -1.0f, 1.0f, 0f, -0.5f, 0.5f })
                {
                    if (placed >= 2) { break; }
                    Vector3 at = holder.TransformPoint(new Vector3(x, 0f, 0f)) + street * 1.4f;
                    at.y = roofY;
                    tried++;
                    if (NeighborSpots.Valid(at, 0.15f, null, street, out Vector3 feet, out string why))
                    {
                        CharacterSetup.Neighbor(holder, building, feet, facing, placed);
                        placed++;
                    }
                    else { Debug.Log($"[StreetSetup] building {building}: no neighbor on the roof at x {x:F1} ({why})"); }
                }
                Debug.Log($"[StreetSetup] building {building}: {placed} neighbor(s) on {tried} spot(s) tried");
            }
            finally { NeighborSpots.Remove(probes); }
        }

        /// <summary>
        /// The growing street (Prompt 13 D): Street_01 has three more building slots than the grey box, each with its own socket anchor (building i owns socket i), placed
        /// round the generator by angle (degrees from +x towards +z) and distance (m). Vacant until the run's schedule opens them. The grey box keeps its four.
        /// </summary>
        public static readonly (float angle, float radius, bool lampLeft)[] GrowingSlots = { (135f, 10.5f, false), (300f, 9.5f, true), (170f, 9.8f, true) };   // slot 6 at 9.8 m: from the far outlet 10.5 m of the 12 m rope (at 10.5 m the near-taut rope took 2.25 s to settle)

        /// <summary>The shop signs of the growing slots (kept apart from <see cref="Signs"/> so the background signs stay as they were).</summary>
        public static readonly string[][] GrowingSigns =
        {
            new[] { "street.sign.10", "Abu Fadi Sweets", "حلويات أبو فادي" },
            new[] { "street.sign.11", "Rima's Laundry", "مصبغة ريما" },
            new[] { "street.sign.12", "Ziad's Butcher Shop", "ملحمة زياد" },
        };

        private static void AddGrowingSlots()
        {
            CoreLoopAnchors anchors = Object.FindFirstObjectByType<CoreLoopAnchors>();
            Transform first = anchors.Sockets[0];
            var so = new SerializedObject(anchors);
            SerializedProperty sockets = so.FindProperty("_sockets"), amps = so.FindProperty("_socketAmps");
            int start = sockets.arraySize;
            for (int k = 0; k < GrowingSlots.Length; k++)
            {
                int i = start + k;
                float rad = GrowingSlots[k].angle * Mathf.Deg2Rad;
                Vector3 at = anchors.Generator.position + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * GrowingSlots[k].radius;
                at.y = first.position.y;
                var anchor = new GameObject($"SocketAnchor{i}").transform;
                anchor.SetParent(first.parent, false);
                Vector3 toGenerator = anchors.Generator.position - at;
                toGenerator.y = 0f;
                anchor.SetPositionAndRotation(at, Quaternion.LookRotation(toGenerator.normalized));   // the socket faces the generator
                sockets.arraySize = i + 1;
                sockets.GetArrayElementAtIndex(i).objectReferenceValue = anchor;
                amps.arraySize = i + 1;
                amps.GetArrayElementAtIndex(i).floatValue = 5f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            for (int k = 0; k < GrowingSlots.Length; k++) { GameplayBuilding(anchors, start + k, GrowingSigns[k], GrowingSlots[k].lampLeft); }
            Debug.Log($"[StreetSetup] {GrowingSlots.Length} growing slots: sockets {start}..{start + GrowingSlots.Length - 1}");
        }

        private static void GameplayBuildings()
        {
            CoreLoopAnchors anchors = Object.FindFirstObjectByType<CoreLoopAnchors>();
            for (int i = 0; i < anchors.Sockets.Length && i < 4; i++) { GameplayBuilding(anchors, i, Signs[i], false); }
            // the generator's work lamp
            var work = new GameObject("WorkLight");
            work.transform.SetParent(_art, false);
            work.transform.position = anchors.Generator.position + new Vector3(0.36f, 1.55f, 0.36f);
            var wl = work.AddComponent<Light>();
            wl.type = LightType.Point;
            wl.range = 9f;
            wl.intensity = 14f;
            wl.color = new Color(1f, 0.74f, 0.42f);
            wl.shadows = LightShadows.None;
            _lights.Add(new StreetMood.StreetLight { Light = wl, Power = LightPower.Generator, Building = -1 });
        }

        private static void GameplayBuilding(CoreLoopAnchors anchors, int i, string[] signText, bool lampLeft)
        {
            {
                Transform s = anchors.Sockets[i];
                Vector3 p = s.position - s.forward * 2.15f;   // exactly where BuildingsWorld spawns the networked building
                var holder = new GameObject($"BuildingDress{i}");
                holder.transform.SetParent(_art, false);
                holder.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.z), Quaternion.LookRotation(-s.forward));
                GameObject model = Place("Buildings", $"building_{i}", holder.transform.position, holder.transform.rotation, holder.transform);
                var dress = holder.AddComponent<BuildingDress>();
                dress.Index = i;
                dress.Windows = model.transform.Find("Windows").GetComponents<Renderer>();

                Transform signAt = model.transform.Find("Sign");
                GameObject sign = Place("Street", "shop_sign", signAt.position, signAt.rotation, holder.transform);
                SignText(sign, signText);
                dress.Glows = sign.transform.Find("SignGlow").GetComponents<Renderer>();

                // a flat pavement island under it (no collider: the cables lie here)
                Box($"Island{i}", holder.transform.position + Vector3.up * 0.012f, new Vector3(6.4f, 0.004f, 6.4f), _sidewalk, false, holder.transform.rotation);

                Transform roof0 = model.transform.Find("Roof_0"), roof1 = model.transform.Find("Roof_1");
                if (i == 1 || i == 3 || i == 6) { Place("Street", "water_tank", roof0.position, holder.transform.rotation * Quaternion.Euler(0f, 35f * i, 0f), holder.transform); }
                if (i != 1 && i != 5) { Place("Street", "satellite_dish", roof1.position, holder.transform.rotation * Quaternion.Euler(0f, 150f + 40f * i, 0f), holder.transform); }
                Transform ac = model.transform.Find("Ac_0");
                if (i == 1 || i == 3 || i == 5) { Place("Street", "ac_unit", ac.position, ac.rotation, holder.transform); }
                foreach (Transform child in model.transform)
                {
                    if (child.name.StartsWith("Balcony_")) { Place("Street", i % 2 == 0 ? "balcony_chair" : "flower_pot", child.position + child.right * 0.5f, child.rotation, holder.transform); }
                }
                Place("Street", "flower_pot", holder.transform.TransformPoint(new Vector3(-2.3f, 0f, -2.45f)), holder.transform.rotation, holder.transform);
                if (i == 2) { Place("Street", "barber_pole", holder.transform.TransformPoint(new Vector3(-1.95f, 2.1f, -2.02f)), holder.transform.rotation * Quaternion.Euler(0f, 180f, 0f), holder.transform); }

                // its own street lamp, a little to the side of the shop (no collider this close to the cables)
                GameObject lamp = Place("Street", "streetlight", holder.transform.TransformPoint(new Vector3(lampLeft ? -2.9f : 2.9f, 0f, -1.3f)), holder.transform.rotation * Quaternion.Euler(0f, 180f, 0f), holder.transform);
                StreetLamp(lamp.transform.Find("Lamp"), LightPower.Building, i, lamp.transform.Find("LampGlow").GetComponent<Renderer>(), 26f, 12f);
                PlaceNeighbors(i, holder.transform, model.transform);
                for (int w = 0; w < 2; w++)
                {
                    Transform wire = model.transform.Find($"Wire_{w}");
                    if (wire != null) { _facadeWires.Add(wire.position); }
                }
            }
        }

        /// <summary>Raised pavements along the four edges (beyond the reach of any cable), kerbs, and corrugated fences in the corners.</summary>
        private static void Perimeter()
        {
            const float inner = 17f, width = 3.5f, top = 0.14f;
            for (int side = 0; side < 4; side++)
            {
                Quaternion rot = Quaternion.Euler(0f, side * 90f, 0f);
                for (int k = -6; k < 6; k++)
                {
                    Vector3 local = new Vector3((k + 0.5f) * width, top * 0.5f, inner + width * 0.5f);
                    Box($"Pavement{side}_{k + 6}", rot * local, new Vector3(width, top, width), _sidewalk, true, rot, SurfaceKind.Concrete);
                }
                Box($"Kerb{side}", rot * new Vector3(0f, top * 0.5f + 0.01f, inner - 0.1f), new Vector3(inner * 2f + 0.4f, top + 0.02f, 0.2f), _curb, false, rot);
                // corner fences close the gaps between the rows of buildings
                foreach (float sx in new[] { -1f, 1f })
                {
                    Box($"Fence{side}_{(sx < 0f ? 0 : 1)}", rot * new Vector3(sx * 23.2f, 1.3f, Half + 1.3f), new Vector3(5.2f, 2.6f, 0.06f), _fence, false, rot);
                }
            }
        }

        private static void Dress(GameObject block, Transform parent, bool near)
        {
            foreach (Transform child in block.transform)
            {
                string n = child.name;
                if (n.StartsWith("Roof_"))
                {
                    double roll = _rng.NextDouble();
                    if (roll < 0.5) { Place("Street", "water_tank", child.position, Quaternion.Euler(0f, Range(0f, 360f), 0f), parent); }
                    else if (roll < 0.8 && near) { Place("Street", "satellite_dish", child.position, Quaternion.Euler(0f, Range(0f, 360f), 0f), parent); }
                }
                else if (!near) { continue; }
                else if (n.StartsWith("Ac_")) { Place("Street", "ac_unit", child.position, child.rotation, parent); }
                else if (n.StartsWith("Balcony_"))
                {
                    string[] things = { "balcony_chair", "flower_pot", "plastic_stool" };
                    Place("Street", things[_rng.Next(things.Length)], child.position + child.right * Range(-0.4f, 0.4f), child.rotation * Quaternion.Euler(0f, Range(-40f, 40f), 0f), parent);
                }
                else if (n == "Sign" && _rng.NextDouble() < 0.7)
                {
                    GameObject sign = Place("Street", "shop_sign", child.position, child.rotation, parent);
                    SignText(sign, Signs[4 + (_signCursor++ - 4) % (Signs.Length - 4)]);
                    _mainsGlows.Add(sign.transform.Find("SignGlow").GetComponent<Renderer>());   // lit with the mains, like the windows
                }
                else if (n.StartsWith("Wire_")) { _facadeWires.Add(child.position); }
            }
        }

        private static readonly List<Renderer> _mainsGlows = new List<Renderer>();

        private static void MainsWindows(GameObject block)
        {
            var mains = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/ArtWindowMains.mat");
            var own = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/ArtWindowOwn.mat");
            foreach (string part in new[] { "WindowsA", "WindowsB", "ShopGlow", "MinaretGlow" })
            {
                Transform t = block.transform.Find(part);
                if (t != null && t.TryGetComponent(out Renderer r)) { r.sharedMaterial = part == "WindowsA" || part == "MinaretGlow" ? own : mains; }
            }
        }

        /// <summary>Rows of block buildings just outside the invisible walls, a second row and a minaret behind them for the skyline.</summary>
        private static void Backdrop()
        {
            _mainsGlows.Clear();
            var backdrop = new GameObject("Backdrop").transform;
            backdrop.SetParent(_art, false);
            int last = -1;
            for (int side = 0; side < 4; side++)
            {
                Quaternion rot = Quaternion.Euler(0f, side * 90f, 0f);
                float x = -21.5f;
                while (x < 21.5f)
                {
                    int pick;
                    do { pick = _rng.Next(Blocks.Length); } while (pick == last);
                    last = pick;
                    float w = BlockWidth[pick];
                    Vector3 local = new Vector3(x + w * 0.5f, 0f, Half + 1.6f + BlockDepth[pick] * 0.5f);
                    GameObject block = Place("Buildings", Blocks[pick], rot * local, rot, backdrop);
                    MainsWindows(block);
                    Dress(block, backdrop, true);
                    x += w + Range(0.15f, 0.6f);
                }
            }
            // the skyline: more and bigger blocks further out, the corners first
            for (int i = 0; i < 14; i++)
            {
                float angle = i < 4 ? 45f + i * 90f : Range(0f, 360f);
                float dist = i < 4 ? 40f : Range(42f, 58f);
                Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, dist);
                int pick = 3 + _rng.Next(3);
                GameObject block = Place("Buildings", Blocks[pick], p, FaceCenter(p), backdrop, Range(1.15f, 1.5f));
                MainsWindows(block);
                Dress(block, backdrop, false);
            }
            Vector3 minaretAt = new Vector3(-27f, 0f, 41f);
            MainsWindows(Place("Buildings", "minaret", minaretAt, Quaternion.Euler(0f, 20f, 0f), backdrop, 1.2f));
            foreach (Renderer glow in _mainsGlows) { glow.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/ArtWindowMains.mat"); }
        }

        /// <summary>Poles, street lamps, parked cars, the kiosk, bins and cones on the edge of the square: solid, and out of reach of the cables.</summary>
        private static void Furniture()
        {
            Vector3[] poles =
            {
                new Vector3(-9f, 0.14f, 17.7f), new Vector3(8.5f, 0.14f, 17.7f), new Vector3(17.7f, 0.14f, 7f), new Vector3(17.7f, 0.14f, -9.5f),
                new Vector3(4f, 0.14f, -17.7f), new Vector3(-11f, 0.14f, -17.7f), new Vector3(-17.7f, 0.14f, -5f), new Vector3(-17.7f, 0.14f, 10.5f),
            };
            foreach (Vector3 p in poles)
            {
                GameObject pole = Place("Street", "utility_pole", p, FaceCenter(p) * Quaternion.Euler(0f, 180f + Range(-12f, 12f), 0f));
                var capsule = pole.AddComponent<CapsuleCollider>();
                capsule.radius = 0.16f;
                capsule.height = 8f;
                capsule.center = new Vector3(0f, 4f, 0f);
                for (int w = 0; w < 11; w++)
                {
                    Transform wire = pole.transform.Find($"Wire_{w}");
                    if (wire != null) { _poleWires.Add(wire.position); }
                }
            }
            Vector3[] lamps =
            {
                new Vector3(0f, 0.14f, 17.6f), new Vector3(17.6f, 0.14f, -1f), new Vector3(-3.5f, 0.14f, -17.6f), new Vector3(-17.6f, 0.14f, 2.5f),
                new Vector3(15.5f, 0.14f, 17.6f), new Vector3(-15.5f, 0.14f, -17.6f),
            };
            foreach (Vector3 p in lamps)
            {
                GameObject lamp = Place("Street", "streetlight", p, FaceCenter(p) * Quaternion.Euler(0f, 180f, 0f));
                var capsule = lamp.AddComponent<CapsuleCollider>();
                capsule.radius = 0.12f;
                capsule.height = 6f;
                capsule.center = new Vector3(0f, 3f, 0f);
                StreetLamp(lamp.transform.Find("Lamp"), LightPower.Mains, -1, lamp.transform.Find("LampGlow").GetComponent<Renderer>());
            }
            (string model, Vector3 at, float yaw)[] cars =
            {
                ("car_a", new Vector3(11.5f, 0f, 15.9f), 90f), ("car_b", new Vector3(-13f, 0f, -15.9f), 268f),
                ("car_b", new Vector3(15.9f, 0f, -14f), 3f), ("car_a", new Vector3(-15.9f, 0f, 15.2f), 176f),
            };
            foreach ((string model, Vector3 at, float yaw) in cars)
            {
                GameObject car = Place("Street", model, at, Quaternion.Euler(0f, yaw, 0f));
                Solid(car, new Vector3(0f, 0.75f, 0f), new Vector3(1.8f, 1.5f, model == "car_a" ? 4.3f : 3.8f));
            }
            GameObject shop = Place("Buildings", "corner_shop", new Vector3(16.6f, 0.14f, 12.2f), Quaternion.Euler(0f, 90f, 0f));
            Solid(shop, new Vector3(0f, 1.3f, 0f), new Vector3(3f, 2.6f, 2.2f));
            MainsWindows(shop);
            Transform shopSign = shop.transform.Find("Sign");
            SignText(Place("Street", "shop_sign", shopSign.position, shopSign.rotation, shop.transform, 0.85f), Signs[4]);
            Place("Street", "plastic_stool", new Vector3(15.3f, 0f, 13.4f), Quaternion.Euler(0f, 30f, 0f));
            Place("Street", "plastic_stool", new Vector3(15.1f, 0f, 11.2f), Quaternion.Euler(0f, 110f, 0f));
            Place("Street", "balcony_chair", new Vector3(15.4f, 0f, 12.3f), Quaternion.Euler(0f, 270f, 0f));

            (Vector3 at, float yaw)[] bins = { (new Vector3(-6f, 0.14f, 17.8f), 180f), (new Vector3(17.8f, 0.14f, 3.5f), 270f), (new Vector3(8f, 0.14f, -17.8f), 0f) };
            foreach ((Vector3 at, float yaw) in bins)
            {
                GameObject bin = Place("Street", "trash_bin", at, Quaternion.Euler(0f, yaw + Range(-10f, 10f), 0f));
                Solid(bin, new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1f, 0.65f));
            }
            // cones around the dead transformer cabinet and by the skip (light things, no collider)
            GameObject cabinet = GameObject.Find("Obstacle3"), skip = GameObject.Find("Obstacle1");
            if (cabinet != null)
            {
                foreach (Vector3 offset in new[] { new Vector3(1.9f, 0f, 1.2f), new Vector3(1.8f, 0f, -1.5f), new Vector3(-0.4f, 0f, 2f) })
                {
                    Vector3 p = cabinet.transform.position + offset;
                    Place("Street", "traffic_cone", new Vector3(p.x, 0f, p.z), Quaternion.Euler(0f, Range(0f, 90f), 0f));
                }
            }
            if (skip != null) { Place("Street", "traffic_cone", new Vector3(skip.transform.position.x + 2.1f, 0f, skip.transform.position.z + 0.6f), Quaternion.identity); }
            Place("Props", "sand_bucket", new Vector3(-17.4f, 0.14f, -2f), Quaternion.identity);
        }

        /// <summary>The cable spaghetti: pole to pole around the square, poles to the facades, and from each gameplay roof to the nearest pole. Never lower than 3.9 m.</summary>
        private static void OverheadWires()
        {
            const float lowest = 3.9f;
            var wires = new List<OverheadCables.Wire>();
            void Add(Vector3 a, Vector3 b, float sagShare)
            {
                float span = Vector3.Distance(a, b);
                if (span < 1.5f || span > 30f) { return; }
                float sag = Mathf.Clamp(span * sagShare, 0.08f, Mathf.Max(0.08f, (a.y + b.y) * 0.5f - lowest));
                wires.Add(new OverheadCables.Wire { From = a, To = b, Sag = sag });
            }
            const int perPole = 11;
            int poles = _poleWires.Count / perPole;
            for (int p = 0; p < poles; p++)
            {
                int next = (p + 1) % poles;
                foreach (int w in new[] { 0, 3, 5, 6 })   // the crossarm tips of one pole to the same ones of the next
                {
                    Add(_poleWires[p * perPole + w], _poleWires[next * perPole + w], Range(0.03f, 0.06f));
                }
                // from the pole's upper crossarm to the two nearest facade hooks
                var byDistance = new List<Vector3>(_facadeWires);
                Vector3 box = _poleWires[p * perPole + 1];
                byDistance.Sort((x, y) => Vector3.Distance(x, box).CompareTo(Vector3.Distance(y, box)));
                for (int k = 0; k < 2 && k < byDistance.Count; k++) { Add(_poleWires[p * perPole + 1 + k], byDistance[k], Range(0.04f, 0.08f)); }
            }
            wires.RemoveAll(w => OverheadCables.LowestPoint(w) < lowest - 0.01f);

            var go = new GameObject("OverheadCables");
            go.transform.SetParent(_art, false);
            var cables = go.AddComponent<OverheadCables>();
            cables.Wires = wires.ToArray();
            go.GetComponent<MeshRenderer>().sharedMaterial = _wire;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Debug.Log($"[StreetSetup] {wires.Count} overhead cables");
        }
    }
}
