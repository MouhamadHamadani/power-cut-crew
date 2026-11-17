using System.Collections.Generic;
using System.IO;
using System.Text;
using PowerCutCrew.Core;
using PowerCutCrew.Hazards;
using PowerCutCrew.Localization;
using PowerCutCrew.Net;
using PowerCutCrew.Shift;
using PowerCutCrew.UI;
using RTLTMPro;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 10, slice G: spills, fire and the extinguisher (tuning, prefabs, the refill hook on the generator), the shift events, the five-shift run with its end screen,
    /// the fire row of the legend, the credits page and the version on the main menu. Patches the existing prefabs and scenes (it does not rebuild them). Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.BuildingsSetup.RunBeta
    /// </summary>
    public static partial class BuildingsSetup
    {
        private const string HazardDir = Root + "/Prefabs/Hazards";
        public const string HudPath = Root + "/Prefabs/Buildings/ShiftHud.prefab";
        public const string CreditsPath = Root + "/Prefabs/UI/CreditsPanel.prefab";
        private static readonly Color SparkRed = new Color32(0xFF, 0x4D, 0x3D, 0xFF);
        private static readonly Color Night = new Color32(0x0F, 0x16, 0x30, 0xFF);

        [MenuItem("Power Cut Crew/Setup/Build Beta (hazards, events, run, credits)")]
        public static void RunBeta()
        {
            ContentSetup.LoadFonts();
            CreateBetaStrings();
            PlayerSettings.bundleVersion = BuildInfo.Version;
            Directory.CreateDirectory(HazardDir);
            AssetDatabase.Refresh();
            string tuning = $"{Root}/Config/Resources/HazardTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<HazardTuning>(tuning) == null) { AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<HazardTuning>(), tuning); }
            EditorUtility.SetDirty(LoadOrCreate<ShiftTuning>($"{Root}/Config/Resources/ShiftTuning.asset"));   // the new fields show up in the asset

            GameObject manager = SaveHazardPrefab(BuildHazardManager(), "HazardManager");
            GameObject extinguisher = SaveHazardPrefab(BuildExtinguisher(), "Extinguisher");
            var catalog = LoadOrCreate<HazardCatalog>($"{Root}/Config/Resources/HazardCatalog.asset");
            catalog.Manager = manager.GetComponent<NetworkObject>();
            catalog.Extinguisher = extinguisher.GetComponent<NetworkObject>();
            EditorUtility.SetDirty(catalog);

            PatchGeneratorHook();
            Sprite fire = MakeIcon("status_fire", (x, y) =>
            {
                // a flame: a round base with a pointed tongue, and a small flame cut out of the middle
                bool outer = Dist(x, y, 64f, 50f) < 36f || InPolygon(x, y, new[] { 30f, 56f, 98f, 56f, 76f, 120f, 64f, 98f, 48f, 112f });
                bool inner = Dist(x, y, 64f, 42f) < 15f || InPolygon(x, y, new[] { 50f, 44f, 78f, 44f, 66f, 82f });
                return outer && !inner;
            });
            PatchHud(fire);
            GameObject credits = SavePrefabAt(BuildCredits(), CreditsPath);
            PatchMenu(credits);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] beta: hazards, events, run screen, credits and version are built");
        }

        private static GameObject SaveHazardPrefab(GameObject go, string name) => SavePrefabAt(go, $"{HazardDir}/{name}.prefab");

        private static GameObject SavePrefabAt(GameObject go, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------- hazards ----------

        private static GameObject BuildHazardManager()
        {
            var root = new GameObject("HazardManager");
            root.AddComponent<NetworkObject>();
            var net = root.AddComponent<HazardNet>();
            string path = $"{Root}/Art/Materials/FuelPuddle.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FuelPuddle" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.13f, 0.09f, 0.04f));
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0.35f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            Set(net, "_puddleMaterial", m);
            return root;
        }

        private static GameObject BuildExtinguisher()
        {
            var root = new GameObject("Extinguisher");
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 4f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(0.2f, 0.52f, 0.3f);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            GameObject art = ArtSetup.AddArt(visual.transform, "Props", "extinguisher", Vector3.zero, Quaternion.identity);
            root.AddComponent<NetworkObject>();
            AddServerTransform(root);
            var item = root.AddComponent<NetworkPhysicsItem>();
            Set(item, "_visualRoot", visual.transform);
            SetArray(item, "_renderers", art.GetComponentsInChildren<Renderer>(true));
            SetString(item, "_kind", Extinguisher.Kind);
            SetBool(item, "_ignoredByWanderBots", true);
            SetInter(root.AddComponent<ItemInteractable>(), "haz.take", 3f, false);
            root.AddComponent<Extinguisher>();
            return root;
        }

        /// <summary>The refill hook stands beside where the extinguisher hangs, by the spare-parts crate.</summary>
        private static void PatchGeneratorHook()
        {
            string path = $"{Root}/Prefabs/CoreLoop/Generator.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform breakdowns = root.transform.Find("Breakdowns");
                Transform old = breakdowns.Find("ExtinguisherHook");
                if (old != null) { Object.DestroyImmediate(old.gameObject); }
                Vector3 home = HazardTuning.Instance.HomeOffset;
                var hook = new GameObject("ExtinguisherHook");
                hook.transform.SetParent(breakdowns, false);
                hook.transform.localPosition = new Vector3(home.x + 0.34f, 0.65f, home.z);
                var col = hook.AddComponent<BoxCollider>();
                col.size = new Vector3(0.14f, 1.3f, 0.34f);
                Material post = Mat("HookPost", new Color(0.3f, 0.3f, 0.32f));
                Cube("Post", hook.transform, Vector3.zero, new Vector3(0.08f, 1.3f, 0.08f), post, false);
                Cube("Sign", hook.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.05f, 0.3f, 0.32f), Mat("ExtinguisherSign", SparkRed), false);
                Cube("Bracket", hook.transform, new Vector3(-0.1f, -0.05f, 0f), new Vector3(0.16f, 0.05f, 0.14f), post, false);
                SetInter(hook.AddComponent<ExtinguisherRefill>(), "haz.refill", 3f, false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---------- the HUD: fires line, event banner, fire warning, the run ----------

        private static RTLTextMeshPro Txt(string name, Transform parent, string key, float size, Color color, float x, float y, float w, float h)
        {
            RTLTextMeshPro t = ContentSetup.MakeText(name, parent, key, ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, size, color);
            Place((RectTransform)t.transform, x, y, w, h);
            return t;
        }

        private static void Remove(Transform parent, string name)
        {
            Transform t = parent != null ? parent.Find(name) : null;
            if (t != null) { Object.DestroyImmediate(t.gameObject); }
        }

        private static RectTransform TopPanel(string name, Transform canvas, Color color, float y, Vector2 size)
        {
            Remove(canvas, name);
            Image img = Panel(name, canvas, color);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = size;
            return rt;
        }

        private static void PatchHud(Sprite fireIcon)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPath);
            try
            {
                var hud = root.GetComponent<ShiftHud>();
                Transform canvas = root.transform.Find("Canvas");
                Transform summary = canvas.Find("Summary");
                Transform card = summary.Find("Card");

                // the summary card: a line for the fires put out (the verdict moves down a little)
                Remove(card, "Line9");
                RTLTextMeshPro fires = Txt("Line9", card, "shift.sum.fires", 48f, Cream, 0f, 335f - 9f * 58f, 900f, 56f);
                Place((RectTransform)card.Find("Verdict"), 0f, -287f, 900f, 110f);
                Transform hostButtons = card.Find("HostButtons");
                Remove(hostButtons, "RunResults");
                Button runButton = ContentSetup.MakeButton("RunResults", hostButtons, "shift.sum.run", new Vector2(290f, 90f));
                Place((RectTransform)runButton.transform, 0f, 0f, 290f, 90f);

                // the event banner and its small chip
                RectTransform banner = TopPanel("EventBanner", canvas, new Color(0.05f, 0.07f, 0.16f, 1f), -96f, new Vector2(1250f, 160f));
                Image stripe = Panel("Stripe", banner, Lamp);
                stripe.rectTransform.anchorMin = new Vector2(0f, 0f);
                stripe.rectTransform.anchorMax = new Vector2(1f, 0f);
                stripe.rectTransform.pivot = new Vector2(0.5f, 0f);
                stripe.rectTransform.sizeDelta = new Vector2(0f, 6f);
                RTLTextMeshPro title = Txt("Title", banner, "shift.event.heatwave.title", 56f, Lamp, 0f, 36f, 1180f, 70f);
                RTLTextMeshPro text = Txt("Text", banner, "shift.event.heatwave.text", 34f, Cream, 0f, -32f, 1180f, 70f);
                text.textWrappingMode = TextWrappingModes.Normal;
                text.enableAutoSizing = true;
                text.fontSizeMin = 24f;
                text.fontSizeMax = 34f;
                RectTransform chip = TopPanel("EventChip", canvas, new Color(0.05f, 0.07f, 0.16f, 0.85f), -84f, new Vector2(620f, 54f));
                RTLTextMeshPro chipText = Txt("Text", chip, "shift.event.heatwave.title", 32f, Lamp, 0f, 0f, 600f, 50f);

                // the fire warning: a red bar with a flame that blinks while something burns
                RectTransform warning = TopPanel("FireWarning", canvas, SparkRed, -272f, new Vector2(900f, 78f));
                Image flame = Panel("Icon", warning, Night);
                flame.sprite = fireIcon;
                flame.preserveAspect = true;
                Place(flame.rectTransform, -400f, 0f, 62f, 62f);
                RTLTextMeshPro warningText = Txt("Text", warning, "hud.fire", 36f, Color.white, 30f, 0f, 800f, 70f);
                warningText.enableAutoSizing = true;
                warningText.fontSizeMin = 24f;
                warningText.fontSizeMax = 36f;

                // which shift of the run this is: top left (it swaps sides in Arabic)
                Remove(canvas, "RunLabel");
                RTLTextMeshPro runLabel = ContentSetup.MakeText("RunLabel", canvas, "shift.hud.run", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 36f, Cream);
                runLabel.alignment = TextAlignmentOptions.Left;
                var rl = (RectTransform)runLabel.transform;
                rl.anchorMin = rl.anchorMax = rl.pivot = new Vector2(0f, 1f);
                rl.anchoredPosition = new Vector2(26f, -16f);
                rl.sizeDelta = new Vector2(380f, 52f);

                // the end-of-run screen: a card of its own on the summary page
                Remove(summary, "RunCard");
                Image runCard = Panel("RunCard", summary, new Color(0.08f, 0.1f, 0.22f, 0.97f));
                Place(runCard.rectTransform, 0f, 0f, 1000f, 980f);
                Txt("Title", runCard.rectTransform, "run.title", 76f, Lamp, 0f, 420f, 900f, 100f);
                Txt("Subtitle", runCard.rectTransform, "run.subtitle", 40f, Cream, 0f, 345f, 900f, 56f);
                string[] keys = { "run.money", "run.uptime", "run.fixed", "run.melted", "run.fires", "run.best_shift", "run.worst_shift" };
                var lines = new LocalizedRtlText[keys.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    RTLTextMeshPro line = Txt($"Line{i}", runCard.rectTransform, keys[i], 44f, i < 5 ? Cream : Lamp, 0f, 255f - i * 66f, 920f, 60f);
                    line.enableAutoSizing = true;
                    line.fontSizeMin = 28f;
                    line.fontSizeMax = 44f;
                    lines[i] = Loc(line);
                }
                var runButtons = new GameObject("RunHostButtons", typeof(RectTransform));
                runButtons.transform.SetParent(runCard.transform, false);
                Place((RectTransform)runButtons.transform, 0f, -410f, 900f, 100f);
                Button again = ContentSetup.MakeButton("PlayAgain", runButtons.transform, "run.again", new Vector2(380f, 90f));
                Place((RectTransform)again.transform, -205f, 0f, 380f, 90f);
                Button menu = ContentSetup.MakeButton("BackToMenu", runButtons.transform, "shift.sum.menu", new Vector2(380f, 90f));
                Place((RectTransform)menu.transform, 205f, 0f, 380f, 90f);
                RTLTextMeshPro waiting = Txt("Waiting", runCard.rectTransform, "shift.sum.waiting", 50f, Cream, 0f, -410f, 900f, 90f);

                var so = new SerializedObject(hud);
                so.FindProperty("_sumFires").objectReferenceValue = Loc(fires);
                so.FindProperty("_eventBanner").objectReferenceValue = banner.gameObject;
                so.FindProperty("_eventTitle").objectReferenceValue = Loc(title);
                so.FindProperty("_eventText").objectReferenceValue = Loc(text);
                so.FindProperty("_eventChip").objectReferenceValue = chip.gameObject;
                so.FindProperty("_eventChipText").objectReferenceValue = Loc(chipText);
                so.FindProperty("_fireWarning").objectReferenceValue = warning.gameObject;
                so.FindProperty("_runLabel").objectReferenceValue = Loc(runLabel);
                so.FindProperty("_runButton").objectReferenceValue = runButton;
                so.FindProperty("_runPanel").objectReferenceValue = runCard.gameObject;
                SerializedProperty arr = so.FindProperty("_runLines");
                arr.arraySize = lines.Length;
                for (int i = 0; i < lines.Length; i++) { arr.GetArrayElementAtIndex(i).objectReferenceValue = lines[i]; }
                so.FindProperty("_runHostButtons").objectReferenceValue = runButtons;
                so.FindProperty("_runWaiting").objectReferenceValue = waiting.gameObject;
                so.FindProperty("_runAgain").objectReferenceValue = again;
                so.FindProperty("_runMenu").objectReferenceValue = menu;
                so.ApplyModifiedPropertiesWithoutUndo();

                // the legend gets a row for fire (in the lobby and on the controls card); the help mirrors the new pieces in Arabic
                var mirror = new List<RectTransform> { rl };
                AddFireRow(canvas.Find("LobbyLegend/Rows"), 48f, fireIcon, mirror);
                var lobby = (RectTransform)canvas.Find("LobbyLegend");
                lobby.anchoredPosition = new Vector2(0f, -600f);
                lobby.sizeDelta = new Vector2(1180f, 9f * 48f + 20f);
                Transform cardLegend = canvas.Find("ControlsCard/Legend");
                AddFireRow(cardLegend, 44f, fireIcon, mirror);
                ((RectTransform)cardLegend).anchoredPosition = new Vector2(0f, -215f);
                var help = root.GetComponent<HelpHud>();
                var hso = new SerializedObject(help);
                SerializedProperty mirrored = hso.FindProperty("_mirror");
                var all = new List<Object>();
                for (int i = 0; i < mirrored.arraySize; i++)
                {
                    Object o = mirrored.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (o != null && !all.Contains(o)) { all.Add(o); }
                }
                foreach (RectTransform rt in mirror) { if (!all.Contains(rt)) { all.Add(rt); } }
                mirrored.arraySize = all.Count;
                for (int i = 0; i < all.Count; i++) { mirrored.GetArrayElementAtIndex(i).objectReferenceValue = all[i]; }
                hso.ApplyModifiedPropertiesWithoutUndo();

                // the banner, the chip and the fire warning draw above the building markers (a canvas of their own, sorted over the marker overlay)
                foreach (RectTransform top in new[] { banner, chip, warning })
                {
                    var c = top.gameObject.AddComponent<Canvas>();
                    c.overrideSorting = true;
                    c.sortingOrder = 40;
                }
                foreach (GameObject go in new[] { banner.gameObject, chip.gameObject, warning.gameObject, runCard.gameObject }) { go.SetActive(false); }
                PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>A ninth legend row, built like the others (BuildLegend), and the nine rows centred again.</summary>
        private static void AddFireRow(Transform legend, float rowHeight, Sprite icon, List<RectTransform> mirror)
        {
            Remove(legend, "IconBg8");
            Remove(legend, "Text8");
            const int rows = 9;
            float iconSize = rowHeight * 0.82f;
            Image bg = Panel("IconBg8", legend, SparkRed);
            Image glyph = Panel("Icon", bg.transform, Ink);
            glyph.sprite = icon;
            glyph.preserveAspect = true;
            Place(glyph.rectTransform, 0f, 0f, iconSize * 0.78f, iconSize * 0.78f);
            RTLTextMeshPro text = ContentSetup.MakeText("Text8", legend, "help.legend.fire", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, rowHeight * 0.6f, Cream);
            text.alignment = TextAlignmentOptions.Left;
            text.enableAutoSizing = true;
            text.fontSizeMin = rowHeight * 0.38f;
            text.fontSizeMax = rowHeight * 0.6f;
            for (int i = 0; i < rows; i++)
            {
                float y = ((rows - 1) * 0.5f - i) * rowHeight;
                var iconRt = (RectTransform)legend.Find($"IconBg{i}");
                var textRt = (RectTransform)legend.Find($"Text{i}");
                Place(iconRt, -480f, y, iconSize, iconSize);
                Place(textRt, 40f, y, 900f, rowHeight);
            }
            Place((RectTransform)legend, 0f, 0f, 1100f, rowHeight * rows);
            mirror.Add(bg.rectTransform);
            mirror.Add((RectTransform)text.transform);
        }

        // ---------- credits and the main menu ----------

        /// <summary>The short name of a ledger row on the credits page: the name up to its first remark in brackets (brackets inside quotes are part of the name).</summary>
        public static string CreditName(string ledgerName)
        {
            bool quoted = false;
            for (int i = 0; i < ledgerName.Length; i++)
            {
                char c = ledgerName[i];
                if (c == '"') { quoted = !quoted; }
                if (!quoted && (c == '(' || c == ':')) { return ledgerName.Substring(0, i).Trim(); }
            }
            return ledgerName.Trim();
        }

        /// <summary>The localized part of the credits: what they are, and thanks to the free sources.</summary>
        public static string CreditsText(bool arabic)
        {
            return arabic
                ? "صُنعت هذه اللعبة بأدوات مجانية وموارد مجانية. هذه قائمة كل ما صنعه غيرنا، بأسمائه الأصلية.\nشكراً لـ Kenney وQuaternius وPoly Haven وambientCG ومؤسسة Blender على كل ما يقدّمونه مجاناً.\nالنماذج والأصوات والموسيقى الأخرى من صنع سكربتاتنا."
                : "Made with free tools and free assets. This is everything other people made, by its own name.\nThank you Kenney, Quaternius, Poly Haven, ambientCG and the Blender Foundation for everything you give away.\nEvery other model, sound and tune was made by our own scripts.";
        }

        /// <summary>The list of the credits, from docs/ASSET_STATUS.md: the CC-BY assets that need attribution, every other third-party asset, the fonts. Proper names, so the same in both languages (and always left to right).</summary>
        public static string CreditsList()
        {
            List<AssetLedger.Row> rows = AssetLedger.Load();
            var sb = new StringBuilder();
            sb.AppendLine("Assets that need attribution (CC-BY):");
            int ccby = 0;
            foreach (AssetLedger.Row r in rows)
            {
                if (r.ThirdParty && r.License.StartsWith("CC-BY")) { sb.AppendLine("    " + CreditName(r.Name) + "  (" + r.License + ")"); ccby++; }
            }
            if (ccby == 0) { sb.AppendLine("    none"); }
            sb.AppendLine("Other people's assets (CC0, thank you!):");
            foreach (AssetLedger.Row r in rows)
            {
                if (r.ThirdParty && !r.License.StartsWith("CC-BY")) { sb.AppendLine("    " + CreditName(r.Name) + "  (" + r.License + ")"); }
            }
            sb.Append("Fonts (SIL Open Font License): Bowlby One, Lalezar, Noto Sans, Noto Sans Arabic");
            return sb.ToString();
        }

        private static GameObject BuildCredits()
        {
            var go = new GameObject("CreditsPanel", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            var panel = go.AddComponent<CreditsPanel>();
            Image dim = Panel("Backdrop", go.transform, new Color32(0x0F, 0x16, 0x30, 0xF2));
            dim.raycastTarget = true;
            ContentSetup.Stretch(dim.rectTransform);
            Image card = Panel("Card", dim.transform, new Color32(0x14, 0x1C, 0x3E, 0xFF));
            Place(card.rectTransform, 0f, 0f, 1500f, 960f);
            Txt("Title", card.rectTransform, "credits.title", 64f, Lamp, 0f, 410f, 1300f, 90f);
            RTLTextMeshPro body = Txt("Body", card.rectTransform, "credits.body", 30f, Cream, 0f, 260f, 1380f, 170f);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.enableAutoSizing = true;
            body.fontSizeMin = 18f;
            body.fontSizeMax = 30f;
            // the list: proper names, left to right in both languages (a plain text, not localized)
            var listGo = new GameObject("List", typeof(RectTransform));
            listGo.transform.SetParent(card.rectTransform, false);
            var list = listGo.AddComponent<TextMeshProUGUI>();
            list.font = ContentSetup.BodyFontEn;
            list.text = CreditsList();
            list.fontSize = 28f;
            list.enableAutoSizing = true;
            list.fontSizeMin = 16f;
            list.fontSizeMax = 28f;
            list.color = Cream;
            list.alignment = TextAlignmentOptions.TopLeft;
            list.textWrappingMode = TextWrappingModes.Normal;
            list.raycastTarget = false;
            Place(list.rectTransform, 0f, -120f, 1380f, 520f);
            Button back = ContentSetup.MakeButton("BackButton", card.rectTransform, "set.back", new Vector2(400f, 80f));
            Place((RectTransform)back.transform, 0f, -415f, 400f, 80f);
            Set(panel, "_back", back);
            go.SetActive(true);
            return go;
        }

        private static void PatchMenu(GameObject creditsPrefab)
        {
            var scene = EditorSceneManager.OpenScene($"{Root}/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<MainMenuController>();
            Canvas canvas = controller.GetComponent<Canvas>();
            Transform buttons = canvas.transform.Find("Buttons");
            if (buttons.Find("CreditsButton") == null)
            {
                Button credits = ContentSetup.MakeButton("CreditsButton", buttons, "menu.credits", new Vector2(600, 96));
                credits.transform.SetSiblingIndex(buttons.Find("QuitButton").GetSiblingIndex());
                UnityEventTools.AddPersistentListener(credits.onClick, controller.OpenCredits);
            }
            // five buttons in the same space: a little shorter and closer together
            var layout = buttons.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 20f;
            foreach (Transform b in buttons)
            {
                var le = b.GetComponent<LayoutElement>();
                if (le != null) { le.preferredHeight = 96f; }
            }
            Transform oldVersion = canvas.transform.Find("Version");
            if (oldVersion != null) { Object.DestroyImmediate(oldVersion.gameObject); }
            RTLTextMeshPro version = ContentSetup.MakeText("Version", canvas.transform, "menu.version", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 32f, new Color(Cream.r, Cream.g, Cream.b, 0.7f));
            version.alignment = TextAlignmentOptions.BottomLeft;
            var vrt = (RectTransform)version.transform;
            vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(0f, 0f);
            vrt.anchoredPosition = new Vector2(36f, 36f);
            vrt.sizeDelta = new Vector2(520f, 50f);
            var so = new SerializedObject(controller);
            so.FindProperty("_creditsPrefab").objectReferenceValue = creditsPrefab.GetComponent<CreditsPanel>();
            so.FindProperty("_version").objectReferenceValue = Loc(version);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------- strings ----------

        public static readonly string[] BetaKeys =
        {
            "haz.take", "haz.refill", "hud.fire", "help.legend.fire", "shift.sum.fires", "shift.sum.run", "shift.hud.run",
            "shift.event.heatwave.title", "shift.event.heatwave.text", "shift.event.football.title", "shift.event.football.text",
            "shift.event.sabotage.title", "shift.event.sabotage.text", "shift.event.bonus.title", "shift.event.bonus.text",
            "bld.line.sabotage.0", "bld.line.sabotage.1",
            "run.title", "run.subtitle", "run.money", "run.uptime", "run.fixed", "run.melted", "run.fires",
            "run.best_shift", "run.worst_shift", "run.best_moment", "run.worst_moment", "run.again",
            "menu.credits", "menu.version", "credits.title", "credits.body",
        };

        private static void CreateBetaStrings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "haz.take", "Take the extinguisher", "خذ طفّاية الحريق");
            Add(ui, "haz.refill", "Refill the extinguisher", "أعِد تعبئة الطفّاية");
            Add(ui, "hud.fire", "FIRE! Spray it: extinguisher by the crate, hold right click", "حريق! أطفئه: الطفّاية بجانب الصندوق، اضغط مطوّلاً على الزر الأيمن");
            Add(ui, "help.legend.fire", "Fire: spray it with the extinguisher", "حريق: أطفئه بالطفّاية");
            Add(ui, "shift.sum.fires", "Fires put out: {0}", "حرائق أُطفئت: {0}");
            Add(ui, "shift.sum.run", "Run results", "نتائج الجولة");
            Add(ui, "shift.hud.run", "Shift {0}/{1}", "الوردية {0}/{1}");
            Add(ui, "shift.event.heatwave.title", "HEATWAVE!", "موجة حر!");
            Add(ui, "shift.event.heatwave.text", "Every AC on the street is on: more amps, and the generator cools slower", "كل المكيّفات في الشارع تعمل: أمبيرات أكثر والمولّد يبرد ببطء");
            Add(ui, "shift.event.football.title", "FOOTBALL FINAL!", "نهائي كرة القدم!");
            Add(ui, "shift.event.football.text", "The whole street is watching: keep everybody lit for a bonus", "الشارع كله يتفرّج: أبقِ الكهرباء عند الجميع لتربح مكافأة");
            Add(ui, "shift.event.sabotage.title", "RIVAL CREW!", "طاقم منافس!");
            Add(ui, "shift.event.sabotage.text", "Somebody is messing with your cables: watch the generator", "أحدهم يعبث بكابلاتك: راقب المولّد");
            Add(ui, "shift.event.bonus.title", "Final bonus: {0} $", "مكافأة النهائي: {0} $");
            Add(ui, "shift.event.bonus.text", "The street saw every goal. Well done!", "الشارع شاف كل الأهداف. أحسنتم!");
            Add(ui, "bld.line.sabotage.0", "Hey! Who's that at your cables?!", "هيه! مين هيدا عند الكابلات تبعكن؟!");
            Add(ui, "bld.line.sabotage.1", "The other generator guys are here, watch out!", "شباب الموتور التاني هون، انتبهوا!");
            Add(ui, "run.title", "Run complete", "انتهت الجولة");
            Add(ui, "run.subtitle", "Five shifts, one street", "خمس ورديات، شارع واحد");
            Add(ui, "run.money", "Money earned: {0} $", "المال المكتسب: {0} $");
            Add(ui, "run.uptime", "Average uptime: {0}%", "متوسط تشغيل الكهرباء: {0}%");
            Add(ui, "run.fixed", "Breakdowns fixed: {0}", "أعطال أُصلحت: {0}");
            Add(ui, "run.melted", "Cables melted: {0}", "كابلات ذابت: {0}");
            Add(ui, "run.fires", "Fires put out: {0}", "حرائق أُطفئت: {0}");
            Add(ui, "run.best_shift", "Best shift: {0} ({1}%)", "أفضل وردية: {0}، بنسبة {1}%");
            Add(ui, "run.worst_shift", "Worst shift: {0} ({1}%)", "أسوأ وردية: {0}، بنسبة {1}%");
            Add(ui, "run.best_moment", "Best moment: shift {0} at {1} (F8)", "أفضل لحظة: الوردية {0} عند {1}");
            Add(ui, "run.worst_moment", "Worst moment: shift {0} at {1} (F8)", "أسوأ لحظة: الوردية {0} عند {1}");
            Add(ui, "run.again", "Play again", "العب مجدداً");
            Add(ui, "menu.credits", "Credits", "الشكر والمصادر");
            Add(ui, "menu.version", "Version {0}", "{0}");   // a version stays Latin (mixed with Arabic it reads backwards)
            Add(ui, "credits.title", "Credits", "الشكر والمصادر");
            Add(ui, "credits.body", CreditsText(false), CreditsText(true));
            AssetDatabase.SaveAssets();
        }
    }
}
