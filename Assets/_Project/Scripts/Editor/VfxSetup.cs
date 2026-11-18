using System.Collections.Generic;
using System.IO;
using PowerCutCrew.Vfx;
using UnityEditor;
using UnityEngine;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 10, slice E: builds the pooled particle prefabs (Prefabs/VFX), their materials from the script-made sprites (tools/vfx/sprites.py) and the VfxLibrary.
    /// Every effect holds at most 60 particles. Re-runnable. Batch: -executeMethod PowerCutCrew.Editor.VfxSetup.Run
    /// </summary>
    public static class VfxSetup
    {
        private const string Root = "Assets/_Project";
        private const string SpriteDir = Root + "/Art/Textures/Vfx";
        public const string PrefabDir = Root + "/Prefabs/VFX";
        public const string LibraryPath = Root + "/Config/Resources/VfxLibrary.asset";

        private class Fx
        {
            public VfxId Id;
            public string Sprite = "soft_circle";
            public bool Additive, Loop, Stretch;
            public Color From = Color.white, To = Color.white;
            public float Life = 1f, Speed = 1f, Size = 0.2f, Grow = 1f, Gravity, Angle = 20f, Radius = 0.05f, Rate, Duration = 0.3f, Drag;
            public int Burst, Max = 40;
            /// <summary>Layers that play with this one (children of the prefab); the particles of all of them count together against the 60 of one effect.</summary>
            public Fx[] Sub;
            /// <summary>The transform's scale sizes only the emitting area (a puddle's fire), not the particles.</summary>
            public bool ShapeScale;
            /// <summary>Random start tilt (degrees either way) for flame sprites.</summary>
            public float Tilt;
            /// <summary>A layer's offset along the effect's axis (up for the fire).</summary>
            public float Offset;
            /// <summary>Lies flat on the ground (a glow under a fire) instead of facing the camera.</summary>
            public bool Flat;
        }

        private static readonly Color Lamp = new Color32(0xFF, 0xC9, 0x3C, 0xFF);
        private static readonly Color SparkRed = new Color32(0xFF, 0x4D, 0x3D, 0xFF);

        private static List<Fx> Specs() => new List<Fx>
        {
            // generator
            new Fx { Id = VfxId.ExhaustLoop, Sprite = "smoke", Loop = true, From = new Color(0.25f, 0.25f, 0.27f, 0.55f), To = new Color(0.45f, 0.45f, 0.48f, 0f), Life = 1.6f, Speed = 1.1f, Size = 0.22f, Grow = 3f, Gravity = -0.06f, Angle = 9f, Rate = 14f, Max = 36 },
            new Fx { Id = VfxId.StartPuff, Sprite = "smoke", From = new Color(0.2f, 0.2f, 0.22f, 0.8f), To = new Color(0.4f, 0.4f, 0.42f, 0f), Life = 1.5f, Speed = 2.4f, Size = 0.35f, Grow = 3.2f, Gravity = -0.08f, Angle = 22f, Burst = 22, Max = 30, Drag = 1.2f },
            new Fx { Id = VfxId.CoughPuff, Sprite = "smoke", From = new Color(0.05f, 0.05f, 0.06f, 0.9f), To = new Color(0.2f, 0.2f, 0.22f, 0f), Life = 1.3f, Speed = 2.8f, Size = 0.4f, Grow = 2.8f, Gravity = -0.05f, Angle = 28f, Burst = 16, Max = 24, Drag = 1.5f },
            new Fx { Id = VfxId.CoughSpark, Sprite = "spark", Additive = true, From = Lamp, To = new Color(1f, 0.3f, 0.1f, 0f), Life = 0.45f, Speed = 4.5f, Size = 0.09f, Grow = 0.4f, Gravity = 1.2f, Angle = 40f, Burst = 14, Max = 20 },
            new Fx { Id = VfxId.BeltSmoke, Sprite = "smoke", From = new Color(0.7f, 0.7f, 0.72f, 0.7f), To = new Color(0.85f, 0.85f, 0.88f, 0f), Life = 1.1f, Speed = 1.6f, Size = 0.22f, Grow = 3f, Gravity = -0.12f, Angle = 35f, Burst = 18, Max = 26, Drag = 1f },
            new Fx { Id = VfxId.BreakerSparks, Sprite = "spark", Additive = true, From = new Color(1f, 0.95f, 0.7f, 1f), To = new Color(1f, 0.45f, 0.1f, 0f), Life = 0.6f, Speed = 5.5f, Size = 0.08f, Grow = 0.3f, Gravity = 1.6f, Angle = 55f, Burst = 34, Max = 40, Stretch = true },
            new Fx { Id = VfxId.BreakerArc, Sprite = "arc", Additive = true, From = new Color(0.55f, 0.75f, 1f, 1f), To = new Color(0.4f, 0.55f, 1f, 0f), Life = 0.18f, Speed = 0.05f, Size = 0.55f, Grow = 1.3f, Angle = 80f, Burst = 4, Rate = 14f, Duration = 0.45f, Max = 12 },
            // cables
            new Fx { Id = VfxId.CableShimmerLoop, Sprite = "soft_circle", Additive = true, Loop = true, From = new Color(1f, 0.55f, 0.2f, 0.16f), To = new Color(1f, 0.5f, 0.2f, 0f), Life = 0.9f, Speed = 0.5f, Size = 0.3f, Grow = 1.8f, Gravity = -0.05f, Angle = 30f, Radius = 0.5f, Rate = 10f, Max = 14 },
            new Fx { Id = VfxId.CableSmoke, Sprite = "smoke", From = new Color(0.3f, 0.3f, 0.32f, 0.75f), To = new Color(0.5f, 0.5f, 0.52f, 0f), Life = 1.4f, Speed = 1.2f, Size = 0.2f, Grow = 3f, Gravity = -0.1f, Angle = 20f, Burst = 14, Max = 20 },
            new Fx { Id = VfxId.MeltDrip, Sprite = "drip", Additive = true, From = new Color(1f, 0.5f, 0.12f, 1f), To = new Color(0.9f, 0.2f, 0.05f, 0f), Life = 0.9f, Speed = 0.6f, Size = 0.09f, Grow = 0.7f, Gravity = 1.5f, Angle = 25f, Radius = 0.15f, Burst = 12, Max = 16 },
            new Fx { Id = VfxId.SnapSparks, Sprite = "spark", Additive = true, From = new Color(1f, 0.9f, 0.6f, 1f), To = new Color(1f, 0.35f, 0.1f, 0f), Life = 0.7f, Speed = 6.5f, Size = 0.09f, Grow = 0.3f, Gravity = 1.4f, Angle = 75f, Burst = 44, Max = 50, Stretch = true },
            new Fx { Id = VfxId.PopOutSpark, Sprite = "spark", Additive = true, From = Lamp, To = new Color(1f, 0.5f, 0.1f, 0f), Life = 0.4f, Speed = 4f, Size = 0.1f, Grow = 0.4f, Gravity = 1f, Angle = 60f, Burst = 18, Max = 22 },
            new Fx { Id = VfxId.PlugSpark, Sprite = "spark", Additive = true, From = new Color(0.8f, 0.9f, 1f, 1f), To = new Color(0.5f, 0.7f, 1f, 0f), Life = 0.25f, Speed = 2.5f, Size = 0.07f, Grow = 0.4f, Gravity = 0.5f, Angle = 70f, Burst = 8, Max = 10 },
            // fuel
            // the splash where a pour lands (the stream itself is a line drawn by VfxDirector from the spout to here)
            new Fx { Id = VfxId.PourStreamLoop, Sprite = "drip", Loop = true, From = new Color(0.95f, 0.62f, 0.15f, 0.9f), To = new Color(0.85f, 0.5f, 0.1f, 0f), Life = 0.35f, Speed = 1.3f, Size = 0.05f, Grow = 0.8f, Gravity = 1.4f, Angle = 50f, Radius = 0.03f, Rate = 22f, Max = 14, Stretch = true },
            new Fx { Id = VfxId.FillDripLoop, Sprite = "drip", Loop = true, From = new Color(0.95f, 0.62f, 0.15f, 0.9f), To = new Color(0.9f, 0.5f, 0.1f, 0f), Life = 0.5f, Speed = 0.8f, Size = 0.06f, Grow = 1f, Gravity = 1f, Angle = 30f, Radius = 0.12f, Rate = 12f, Max = 10 },
            // money
            new Fx { Id = VfxId.CoinPop, Sprite = "coin", From = Lamp, To = new Color(1f, 0.79f, 0.24f, 0f), Life = 1f, Speed = 3.6f, Size = 0.22f, Grow = 0.9f, Gravity = 1f, Angle = 24f, Burst = 7, Max = 10 },
            new Fx { Id = VfxId.UpgradeBurst, Sprite = "spark", Additive = true, From = Lamp, To = new Color(1f, 0.95f, 0.8f, 0f), Life = 0.9f, Speed = 3.2f, Size = 0.16f, Grow = 0.5f, Gravity = -0.1f, Angle = 180f, Radius = 0.4f, Burst = 36, Max = 40, Drag = 2f },
            // hazards
            new Fx { Id = VfxId.FuelSplash, Sprite = "drip", From = new Color(0.9f, 0.58f, 0.14f, 0.95f), To = new Color(0.85f, 0.5f, 0.1f, 0f), Life = 0.6f, Speed = 3f, Size = 0.09f, Grow = 0.8f, Gravity = 1.3f, Angle = 65f, Burst = 22, Max = 26 },
            // a burning puddle is a low patch, not a column: a base glow with flames, embers and smoke as layers; VfxDirector scales the patch to the puddle
            new Fx
            {
                Id = VfxId.FireLoop, Sprite = "soft_circle", Additive = true, Loop = true, ShapeScale = true, From = new Color(1f, 0.5f, 0.14f, 0.7f), To = new Color(1f, 0.3f, 0.05f, 0f),
                Life = 0.6f, Speed = 0.02f, Size = 1.6f, Grow = 1f, Angle = 0f, Radius = 0.3f, Rate = 9f, Max = 6, Flat = true,
                Sub = new[]
                {
                    new Fx { Sprite = "flame", Additive = true, Loop = true, ShapeScale = true, Tilt = 15f, From = new Color(1f, 0.8f, 0.28f, 0.95f), To = new Color(1f, 0.25f, 0.05f, 0f), Life = 0.6f, Speed = 0.7f, Size = 0.75f, Grow = 0.7f, Gravity = -0.12f, Angle = 6f, Radius = 0.4f, Rate = 50f, Max = 32 },
                    new Fx { Sprite = "spark", Additive = true, Loop = true, ShapeScale = true, From = Lamp, To = new Color(1f, 0.35f, 0.08f, 0f), Life = 1.1f, Speed = 1.3f, Size = 0.04f, Grow = 0.6f, Gravity = -0.06f, Angle = 22f, Radius = 0.4f, Rate = 7f, Max = 10 },
                    new Fx { Sprite = "smoke", Loop = true, ShapeScale = true, Offset = 0.6f, From = new Color(0.12f, 0.11f, 0.1f, 0.42f), To = new Color(0.3f, 0.3f, 0.32f, 0f), Life = 2f, Speed = 0.7f, Size = 0.35f, Grow = 2.6f, Gravity = -0.05f, Angle = 14f, Radius = 0.3f, Rate = 5f, Max = 12 },   // 6 + 32 + 10 + 12 = 60
                },
            },
            new Fx { Id = VfxId.FireIgnite, Sprite = "flame", Additive = true, From = new Color(1f, 0.85f, 0.4f, 1f), To = new Color(1f, 0.3f, 0.05f, 0f), Life = 0.6f, Speed = 3.2f, Size = 0.7f, Grow = 1.5f, Gravity = -0.3f, Angle = 50f, Radius = 0.3f, Burst = 20, Max = 24 },
            new Fx { Id = VfxId.ExtinguisherSprayLoop, Sprite = "smoke", Loop = true, From = new Color(0.95f, 0.97f, 1f, 0.75f), To = new Color(1f, 1f, 1f, 0f), Life = 0.7f, Speed = 7f, Size = 0.18f, Grow = 4f, Gravity = 0.1f, Angle = 9f, Rate = 60f, Max = 50, Drag = 1.5f },
        };

        [MenuItem("Power Cut Crew/Setup/Build VFX")]
        public static void Run()
        {
            Directory.CreateDirectory(PrefabDir);
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteDir }))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (importer == null || (importer.alphaIsTransparency && importer.wrapMode == TextureWrapMode.Clamp && importer.maxTextureSize == 64)) { continue; }
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 64;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var entries = new List<VfxLibrary.Entry>();
            foreach (Fx fx in Specs())
            {
                GameObject go = Build(fx);
                if (fx.Sub != null)
                {
                    foreach (Fx sub in fx.Sub)
                    {
                        sub.Id = fx.Id;
                        GameObject layer = Build(sub);
                        layer.name = $"{fx.Id}_{sub.Sprite}";
                        layer.transform.SetParent(go.transform, false);
                        layer.transform.localPosition = new Vector3(0f, 0f, sub.Offset);   // along the effect's axis (z)
                    }
                }
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{fx.Id}.prefab");
                Object.DestroyImmediate(go);
                entries.Add(new VfxLibrary.Entry { Id = fx.Id, Prefab = prefab.GetComponent<ParticleSystem>() });
            }
            var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<VfxLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Entries = entries.ToArray();
            library.FuelStream = FuelStreamMaterial();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VfxSetup] {entries.Count} effects");
        }

        /// <summary>
        /// Prompt 12: the fuel stream's own material. A 64 x 16 texture: across the width (v) amber with a darker core, a bright thin highlight and soft 1-2 px edges; along the
        /// length (u) the highlight comes and goes so that, scrolled by VfxDirector, it runs down the stream. URP Unlit, alpha-blended, no particle sprite.
        /// </summary>
        public static Material FuelStreamMaterial()
        {
            const int w = 64, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var edge = new Color(1f, 0.72f, 0.24f);
            var core = new Color(0.78f, 0.4f, 0.05f);
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;                       // 0..1 across the stream
                float centre = 1f - Mathf.Abs(v - 0.5f) * 2f;   // 1 in the middle, 0 at the edges
                float alpha = Mathf.Clamp01(centre * 5f) * 0.92f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    Color c = Color.Lerp(edge, core, Mathf.SmoothStep(0f, 1f, centre));
                    float shine = Mathf.Exp(-Mathf.Pow((v - 0.66f) / 0.07f, 2f)) * (0.55f + 0.45f * Mathf.Sin(u * Mathf.PI * 2f));
                    c = Color.Lerp(c, new Color(1f, 0.93f, 0.7f), Mathf.Clamp01(shine));
                    c.a = alpha;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            string png = $"{SpriteDir}/fuel_stream.png";
            File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png);
            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            importer.alphaIsTransparency = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();

            string path = $"{Root}/Art/Materials/FuelStream.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "FuelStream" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            m.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material SpriteMaterial(string sprite, bool additive)
        {
            string name = $"Vfx_{sprite}_{(additive ? "Add" : "Alpha")}";
            string path = $"{Root}/Art/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SpriteDir}/{sprite}.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject Build(Fx fx)
        {
            var go = new GameObject(fx.Id.ToString());
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = fx.Loop;
            main.duration = fx.Loop ? 1f : Mathf.Max(0.1f, fx.Duration);
            main.startLifetime = new ParticleSystem.MinMaxCurve(fx.Life * 0.7f, fx.Life * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(fx.Speed * 0.6f, fx.Speed * 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(fx.Size * 0.7f, fx.Size * 1.3f);
            main.startRotation = fx.Tilt > 0f ? new ParticleSystem.MinMaxCurve(-fx.Tilt * Mathf.Deg2Rad, fx.Tilt * Mathf.Deg2Rad)
                : (fx.Stretch || fx.Sprite == "drip" || fx.Sprite == "flame" ? new ParticleSystem.MinMaxCurve(0f) : new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f));
            main.startColor = fx.From;
            main.gravityModifier = fx.Gravity;
            main.maxParticles = fx.Max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = fx.ShapeScale ? ParticleSystemScalingMode.Shape : ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = fx.Rate;
            if (fx.Burst > 0) { emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)fx.Burst) }); }

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = fx.Angle >= 179f ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            shape.angle = Mathf.Min(fx.Angle, 89f);
            shape.radius = fx.Radius;

            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            Color mid = Color.Lerp(fx.From, fx.To, 0.5f);
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(mid.r / Mathf.Max(0.01f, fx.From.r), mid.g / Mathf.Max(0.01f, fx.From.g), mid.b / Mathf.Max(0.01f, fx.From.b)), 0.5f),
                        new GradientColorKey(new Color(fx.To.r / Mathf.Max(0.01f, fx.From.r), fx.To.g / Mathf.Max(0.01f, fx.From.g), fx.To.b / Mathf.Max(0.01f, fx.From.b)), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(fx.To.a / Mathf.Max(0.01f, fx.From.a) * 0.5f + 0.5f, 0.6f), new GradientAlphaKey(fx.To.a / Mathf.Max(0.01f, fx.From.a), 1f) });
            color.color = gradient;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, fx.Grow < 1f ? 1f : 1f / fx.Grow, 1f, fx.Grow < 1f ? fx.Grow : 1f));
            if (fx.Grow > 1f) { main.startSize = new ParticleSystem.MinMaxCurve(fx.Size * 0.7f * fx.Grow, fx.Size * 1.3f * fx.Grow); }

            if (fx.Drag > 0f)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = fx.Drag;
                limit.limit = 100f;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SpriteMaterial(fx.Sprite, fx.Additive);
            renderer.renderMode = fx.Stretch ? ParticleSystemRenderMode.Stretch : (fx.Flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard);
            if (fx.Stretch) { renderer.velocityScale = 0.06f; renderer.lengthScale = 1.6f; }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }
    }
}
