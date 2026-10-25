using System.Collections.Generic;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Economy;
using PowerCutCrew.Generator;
using PowerCutCrew.Localization;
using PowerCutCrew.Shift;
using RTLTMPro;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace PowerCutCrew.Editor
{
    /// <summary>Prompt 08: the upgrade tuning, the shop page and its cards, the upgrade and heat icons, the extra outlets with their covers and rating tags, the cable tiers, strings. Re-runnable.</summary>
    public static partial class BuildingsSetup
    {
        private static Sprite[] _upgradeIcons;
        private static readonly List<RectTransform> _shopMirror = new List<RectTransform>();

        // ---------- icons ----------

        private static Sprite MakeHeatIcon()
        {
            // a thermometer with a hot bulb and three heat waves
            return MakeIcon("status_heat", (x, y) =>
            {
                if (Dist(x, y, 50f, 28f) < 22f) { return true; }                                           // the bulb
                if (Mathf.Abs(x - 50f) < 10f && y > 28f && y < 100f) { return true; }                       // the stem
                if (Dist(x, y, 50f, 100f) < 10f) { return true; }                                           // its round top
                for (int i = 0; i < 3; i++)                                                                 // the waves, to the right
                {
                    float wx = 82f + Mathf.Sin(y * 0.16f + i) * 5f;
                    if (Mathf.Abs(x - (wx + i * 12f)) < 3.5f && y > 30f + i * 6f && y < 110f - i * 6f) { return true; }
                }
                return false;
            });
        }

        /// <summary>The five shop icons, drawn here like the status icons: an outlet, a gauge, a jerrycan, a fan, a cable.</summary>
        private static void GenerateUpgradeIcons()
        {
            Sprite outlets = MakeIcon("up_outlets", (x, y) =>
            {
                bool plate = Mathf.Abs(x - 64f) < 46f && Mathf.Abs(y - 64f) < 46f && !(Mathf.Abs(x - 64f) < 38f && Mathf.Abs(y - 64f) < 38f);
                bool holes = Dist(x, y, 46f, 64f) < 8f || Dist(x, y, 82f, 64f) < 8f;
                bool ground = Mathf.Abs(x - 64f) < 6f && y > 30f && y < 44f;
                return plate || holes || ground;
            });
            Sprite rating = MakeIcon("up_rating", (x, y) =>
            {
                float d = Dist(x, y, 64f, 52f);
                bool arc = d > 40f && d < 52f && y > 52f;                                                   // the dial
                bool needle = SegmentDistance(x, y, 64f, 52f, 92f, 88f) < 5f;
                return arc || needle || Dist(x, y, 64f, 52f) < 9f || (Mathf.Abs(x - 64f) < 46f && y > 18f && y < 28f);
            });
            Sprite tank = MakeIcon("up_tank", (x, y) =>
            {
                bool body = Mathf.Abs(x - 60f) < 36f && y > 14f && y < 100f && !(Mathf.Abs(x - 60f) < 28f && y > 22f && y < 92f);
                bool handle = Mathf.Abs(x - 60f) < 18f && y >= 100f && y < 114f && !(Mathf.Abs(x - 60f) < 10f && y < 108f);
                bool spout = x > 90f && x < 112f && y > 80f && y < 94f;
                bool drop = Dist(x, y, 60f, 52f) < 16f;
                return body || handle || spout || drop;
            });
            Sprite fan = MakeIcon("up_fan", (x, y) =>
            {
                if (Dist(x, y, 64f, 64f) < 9f) { return true; }
                float d = Dist(x, y, 64f, 64f);
                if (d > 56f) { return false; }
                float angle = Mathf.Atan2(y - 64f, x - 64f) * Mathf.Rad2Deg + 360f;
                float swirl = (angle - d * 1.8f + 720f) % 120f;                                             // three curved blades
                return d > 12f && swirl < 48f;
            });
            Sprite cable = MakeIcon("up_cable", (x, y) =>
            {
                bool wire = SegmentDistance(x, y, 18f, 90f, 54f, 90f) < 7f || SegmentDistance(x, y, 54f, 90f, 74f, 38f) < 7f || SegmentDistance(x, y, 74f, 38f, 110f, 38f) < 7f;
                bool plug = x > 100f && x < 118f && Mathf.Abs(y - 38f) < 18f;
                return wire || plug;
            });
            _upgradeIcons = new[] { outlets, rating, tank, fan, cable };
        }

        private static Sprite UpgradeIcon(int id) => _upgradeIcons[UpgradeId.IsCable(id) ? 4 : id];

        // ---------- strings ----------

        public static readonly string[] UpgradeKeys =
        {
            "shift.sum.shop", "shift.sum.melted", "gen.outlets_format",
            "up.title", "up.wallet", "up.host_only", "up.back",
            "up.name.outlets", "up.name.rating", "up.name.tank", "up.name.fan", "up.name.cable",
            "up.effect.outlets", "up.effect.rating", "up.effect.tank", "up.effect.fan", "up.effect.cable",
            "up.now.outlets", "up.now.rating", "up.now.tank", "up.now.fan", "up.now.cable",
            "up.buy", "up.cant", "up.maxed", "up.locked",
            "cab.marker.hot", "cab.marker.hot.fix", "help.legend.heat", "tip.melt", "tip.shop",
            "bld.line.melt.0", "bld.line.melt.1",
        };

        private static void CreateUpgradeStrings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "shift.sum.shop", "Upgrade shop", "متجر التطويرات");
            Add(ui, "shift.sum.melted", "Cables melted: {0}", "كابلات ذابت: {0}");
            Add(ui, "gen.outlets_format", "Outlets {0} / {1}", "المخارج {0} / {1}");
            Add(ui, "up.title", "Upgrade shop: buy now, applies next shift", "متجر التطويرات: اشترِ الآن، تُطبَّق في الوردية القادمة");
            Add(ui, "up.wallet", "Wallet: {0} $", "المحفظة: {0} $");
            Add(ui, "up.host_only", "Host is shopping", "المضيف يتسوّق");
            Add(ui, "up.back", "Back", "رجوع");
            Add(ui, "up.name.outlets", "Outlets", "المخارج");
            Add(ui, "up.name.rating", "Rating", "السعة");
            Add(ui, "up.name.tank", "Fuel tank", "خزان الوقود");
            Add(ui, "up.name.fan", "Cooling fan", "مروحة التبريد");
            Add(ui, "up.name.cable", "Cable {0}", "الكابل {0}");
            Add(ui, "up.effect.outlets", "{0} → {1} outlets", "{1} ← {0} مخارج");
            Add(ui, "up.effect.rating", "{0} → {1} A", "{1} ← {0} أمبير");
            Add(ui, "up.effect.tank", "{0} → {1} fuel", "{1} ← {0} وقود");
            Add(ui, "up.effect.fan", "Cooling {0} → {1} %", "{1} ← {0} قدرة التبريد");
            Add(ui, "up.effect.cable", "{0} → {1} A", "{1} ← {0} أمبير");
            Add(ui, "up.now.outlets", "{0} outlets", "{0} مخارج");
            Add(ui, "up.now.rating", "{0} A", "{0} أمبير");
            Add(ui, "up.now.tank", "{0} fuel", "{0} وقود");
            Add(ui, "up.now.fan", "Cooling {0} %", "{0} قدرة التبريد");
            Add(ui, "up.now.cable", "{0} A", "{0} أمبير");
            Add(ui, "up.buy", "Buy {0} $", "اشترِ بـ {0} $");
            Add(ui, "up.cant", "Can't afford {0} $", "لا تكفي: {0} $");
            Add(ui, "up.maxed", "Maxed", "الحد الأقصى");
            Add(ui, "up.locked", "Needs outlet {0}", "يحتاج المخرج {0}");
            Add(ui, "cab.marker.hot", "Cable overheating", "الكابل يسخن");
            Add(ui, "cab.marker.hot.fix", "Swap for a thicker one", "استبدله بأسمك");
            Add(ui, "help.legend.heat", "Cable too hot: use a thicker cable or unplug one", "الكابل ساخن جداً: استبدله بأسمك أو افصل واحداً");
            Add(ui, "tip.melt", "a cable melts when it carries more amps than its rating: buy a thicker one between shifts", "الكابل يذوب إذا حمل أكثر من طاقته: اشترِ كابلاً أسمك بين الورديات");
            Add(ui, "tip.shop", "only the host buys upgrades, with the money the street paid", "المضيف وحده يشتري التطويرات بالمال الذي دفعه الشارع");
            Add(ui, "bld.line.melt.0", "My AC just died, Abu Ali's wire is a toaster!", "المكيّف مات، سلك أبو علي صار سخّانة!");
            Add(ui, "bld.line.melt.1", "Smells like burnt wire... and my fridge is crying.", "ريحة سلك محروق، والبراد عم يبكي!");
            AssetDatabase.SaveAssets();
        }

        // ---------- the shop ----------

        private static GameObject BuildShopCardPrefab()
        {
            var root = new GameObject("ShopCard", typeof(RectTransform));
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(700f, 128f);
            var bg = root.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.12f, 0.26f, 1f);
            bg.raycastTarget = false;

            Image icon = Panel("Icon", rt, Cream);
            Place(icon.rectTransform, -300f, 12f, 78f, 78f);
            icon.preserveAspect = true;
            RTLTextMeshPro name = ContentSetup.MakeText("Name", rt, "up.name.rating", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 36f, Cream);
            name.alignment = TextAlignmentOptions.Left;
            name.enableAutoSizing = true;
            name.fontSizeMin = 22f;
            name.fontSizeMax = 36f;
            Place((RectTransform)name.transform, -60f, 34f, 340f, 52f);
            RTLTextMeshPro effect = ContentSetup.MakeText("Effect", rt, "up.effect.rating", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 30f, Lamp);
            effect.alignment = TextAlignmentOptions.Left;
            effect.enableAutoSizing = true;
            effect.fontSizeMin = 18f;
            effect.fontSizeMax = 30f;
            Place((RectTransform)effect.transform, -60f, -16f, 340f, 52f);
            var pips = new Image[2];
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = Panel($"Pip{i}", rt, Lamp);
                pips[i].sprite = _dotSprite;
                Place(pips[i].rectTransform, -318f + i * 36f, -42f, 24f, 24f);
            }
            Button button = ContentSetup.MakeButton("Buy", rt, "up.buy", new Vector2(250f, 64f));
            Place((RectTransform)button.transform, 215f, -8f, 250f, 64f);
            var buttonText = button.GetComponentInChildren<LocalizedRtlText>(true);
            RTLTextMeshPro buttonLabel = buttonText.GetComponent<RTLTextMeshPro>();
            buttonLabel.enableAutoSizing = true;
            buttonLabel.fontSizeMin = 18f;
            buttonLabel.fontSizeMax = 34f;
            Place(button.GetComponent<RectTransform>(), 215f, -8f, 250f, 64f);

            var card = root.AddComponent<ShopCard>();
            Set(card, "_background", bg);
            Set(card, "_icon", icon);
            Set(card, "_name", Loc(name));
            Set(card, "_effect", Loc(effect));
            SetArray(card, "_pips", pips);
            Set(card, "_button", button);
            Set(card, "_buttonText", buttonText);
            string path = $"{Root}/Prefabs/Buildings/ShopCard.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>The shop page: a title, the wallet, eight cards in two columns, and for the host the buttons back and on to the next shift.</summary>
        private static ShopPanel BuildShopPanel(Transform summary)
        {
            GameObject cardPrefab = BuildShopCardPrefab();
            _shopMirror.Clear();
            Image panel = Panel("Shop", summary, new Color(0.08f, 0.1f, 0.22f, 0.97f));
            Place(panel.rectTransform, 0f, 95f, 1560f, 820f);
            RTLTextMeshPro title = ContentSetup.MakeText("Title", panel.rectTransform, "up.title", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 66f, Lamp);
            Place((RectTransform)title.transform, 0f, 362f, 900f, 76f);
            RTLTextMeshPro wallet = ContentSetup.MakeText("Wallet", panel.rectTransform, "up.wallet", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 48f, Cream);
            Place((RectTransform)wallet.transform, 0f, 300f, 800f, 56f);

            var cards = new ShopCard[UpgradeId.Count];
            for (int id = 0; id < UpgradeId.Count; id++)
            {
                // the order: outlets, rating, tank, fan, then the four cables
                int column = id % 2, row = id / 2;
                var card = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, panel.transform);
                var crt = (RectTransform)card.transform;
                Place(crt, column == 0 ? -385f : 385f, 190f - row * 136f, 700f, 128f);
                var shopCard = card.GetComponent<ShopCard>();
                var so = new SerializedObject(shopCard);
                so.FindProperty("_upgradeId").intValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
                card.transform.Find("Icon").GetComponent<Image>().sprite = UpgradeIcon(id);
                cards[id] = shopCard;
                _shopMirror.Add(crt);
                foreach (Transform child in card.transform) { _shopMirror.Add((RectTransform)child); }
            }

            // navigation between the cards: the default (automatic) one works for a grid; the host buttons sit below
            var hostRow = new GameObject("HostRow", typeof(RectTransform));
            hostRow.transform.SetParent(panel.transform, false);
            Place((RectTransform)hostRow.transform, 0f, -352f, 1500f, 80f);
            Button back = ContentSetup.MakeButton("Back", hostRow.transform, "up.back", new Vector2(380f, 72f));
            Place((RectTransform)back.transform, -380f, 0f, 380f, 72f);
            Button again = ContentSetup.MakeButton("AnotherShift", hostRow.transform, "shift.sum.again", new Vector2(380f, 72f));
            Place((RectTransform)again.transform, 380f, 0f, 380f, 72f);
            _shopMirror.Add((RectTransform)back.transform);
            _shopMirror.Add((RectTransform)again.transform);
            RTLTextMeshPro hint = ContentSetup.MakeText("Hint", panel.rectTransform, "up.host_only", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 46f, Cream);
            Place((RectTransform)hint.transform, 0f, -352f, 900f, 70f);

            var shopPanel = panel.gameObject.AddComponent<ShopPanel>();
            Set(shopPanel, "_wallet", Loc(wallet));
            Set(shopPanel, "_hint", Loc(hint));
            SetArray(shopPanel, "_cards", cards);
            Set(shopPanel, "_hostRow", hostRow);
            Set(shopPanel, "_backButton", back);
            Set(shopPanel, "_againButton", again);
            panel.gameObject.SetActive(false);
            return shopPanel;
        }

        // ---------- the shift manager ----------

        private static void AddUpgradeParts(GameObject manager, BuildingMarkerUI markerUi)
        {
            manager.AddComponent<UpgradeNet>();
            var anchors = new BuildingMarker[4];
            for (int i = 0; i < anchors.Length; i++)
            {
                var anchor = new GameObject($"CableHeatMarker{i}");
                anchor.transform.SetParent(manager.transform, false);
                anchors[i] = anchor.AddComponent<BuildingMarker>();
                Set(anchors[i], "_uiPrefab", markerUi);
                SetBool(anchors[i], "_startHidden", true);
            }
            var heat = manager.AddComponent<CableHeatMarkers>();
            SetArray(heat, "_markers", anchors);
        }

        // ---------- assets, cable tiers, generator outlets ----------

        private static void PatchUpgradeAssets()
        {
            EditorUtility.SetDirty(LoadOrCreate<UpgradeTuning>($"{Root}/Config/Resources/UpgradeTuning.asset"));
            EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<CableTuning>($"{Root}/Config/Resources/CableTuning.asset"));
            EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<GeneratorTuning>($"{Root}/Config/Resources/GeneratorTuning.asset"));
            PatchCablePrefab();
            PatchGeneratorOutlets();
            AssetDatabase.SaveAssets();
        }

        private static void PatchCablePrefab()
        {
            string path = $"{Root}/Prefabs/CoreLoop/Cable.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var cable = root.GetComponent<CableNet>();
                var tiers = new Object[]
                {
                    Mat("PlugWhite", new Color(0.9f, 0.9f, 0.86f)),
                    Mat("PlugOrange", new Color(0.94f, 0.48f, 0.12f)),
                    Mat("PlugBlack", new Color(0.12f, 0.13f, 0.16f)),
                };
                SetArray(cable, "_plugTierMaterials", tiers);
                Set(cable, "_fxMaterial", ParticleMat("CableHeatFx", Color.white));
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Four outlets in the housing: the two it came with, and two more higher up on the same sides, covered until the upgrade opens them. A rating tag by each.</summary>
        private static void PatchGeneratorOutlets()
        {
            string path = $"{Root}/Prefabs/CoreLoop/Generator.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var net = root.GetComponent<GeneratorNet>();
                Material dark = Mat("GeneratorParts", new Color(0.18f, 0.18f, 0.2f));
                var outlets = new Transform[4];
                var covers = new GameObject[4];
                for (int i = 0; i < 4; i++)
                {
                    Transform existing = root.transform.Find($"Outlet{i}");
                    if (existing == null)
                    {
                        float side = i == 2 ? -1f : 1f;
                        var o = new GameObject($"Outlet{i}");
                        o.transform.SetParent(root.transform, false);
                        o.transform.localPosition = new Vector3(side * 0.66f, 0.78f, 0f);
                        o.transform.localRotation = Quaternion.LookRotation(new Vector3(side, 0f, 0f));
                        o.AddComponent<BoxCollider>().size = new Vector3(0.3f, 0.3f, 0.2f);
                        Cube("Reel", o.transform, Vector3.zero, new Vector3(0.28f, 0.1f, 0.28f), dark, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        var reel = o.AddComponent<CableReel>();
                        SetInter(reel, "cable.take_plug", 3f, false);
                        var rso = new SerializedObject(reel);
                        rso.FindProperty("_outlet").intValue = i;
                        rso.ApplyModifiedPropertiesWithoutUndo();
                        existing = o.transform;
                    }
                    outlets[i] = existing;
                    // the rating tag by the outlet
                    Transform oldTag = existing.Find("RatingTag");
                    if (oldTag != null) { Object.DestroyImmediate(oldTag.gameObject); }
                    var tagGo = new GameObject("RatingTag");
                    tagGo.transform.SetParent(existing, false);
                    tagGo.transform.localPosition = new Vector3(0f, -0.26f, 0.2f);
                    var tag = tagGo.AddComponent<TextMeshPro>();
                    tag.font = ContentSetup.BodyFontEn;
                    tag.text = "5A";
                    tag.fontSize = 3.4f;
                    tag.fontStyle = FontStyles.Bold;
                    tag.alignment = TextAlignmentOptions.Center;
                    tag.textWrappingMode = TextWrappingModes.NoWrap;
                    var reelTag = tagGo.AddComponent<CableReelTag>();
                    Set(reelTag, "_text", tag);
                    var tso = new SerializedObject(reelTag);
                    tso.FindProperty("_outlet").intValue = i;
                    tso.ApplyModifiedPropertiesWithoutUndo();
                    // the cover that sits on an outlet that is not open yet
                    Transform oldCover = root.transform.Find($"OutletCover{i}");
                    if (oldCover != null) { Object.DestroyImmediate(oldCover.gameObject); }
                    GameObject cover = Cube($"OutletCover{i}", root.transform, existing.localPosition, new Vector3(0.1f, 0.3f, 0.3f), Mat("OutletCover", new Color(0.3f, 0.3f, 0.34f)), true);
                    cover.transform.localRotation = existing.localRotation;
                    cover.SetActive(false);
                    covers[i] = cover;
                }
                SetArray(net, "_outlets", outlets);
                SetArray(net, "_outletCovers", covers);

                // the panel: one more line, "Outlets 2 / 4"
                Transform panel = root.transform.Find("Panel");
                if (panel != null)
                {
                    var panelRt = (RectTransform)panel;
                    panelRt.sizeDelta = new Vector2(440f, 330f);
                    Transform old = panel.Find("Outlets");
                    if (old != null) { Object.DestroyImmediate(old.gameObject); }
                    RTLTextMeshPro line = ContentSetup.MakeText("Outlets", panelRt, "gen.outlets_format", ContentSetup.BodyFontEn, ContentSetup.BodyFontAr, 38f, Cream);
                    Place((RectTransform)line.transform, 0f, -142f, 420f, 50f);
                    Set(panel.GetComponent<GeneratorPanel>(), "_outletsLabel", Loc(line));
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
