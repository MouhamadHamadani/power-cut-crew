using System.Collections.Generic;
using PowerCutCrew.Localization;
using PowerCutCrew.UI;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// How to Play (Prompt 15 part 3): the strings, the pages asset (pictures from Art/HowToPlay, written by the -shot howto1..7 runs, and the callouts) and the
    /// panel prefab. Part of <see cref="Run"/>; the main menu and the pause menu get their How to Play button there.
    /// </summary>
    public static partial class MenuSetup
    {
        public const string HowToDir = Root + "/Art/HowToPlay";
        public const string HowToPagesPath = HowToDir + "/HowToPlayPages.asset";
        public const string HowToPrefab = Root + "/Prefabs/UI/HowToPlayPanel.prefab";
        public const int HowToPageCount = 7;

        /// <summary>
        /// Each callout: what it points at and where its label sits (normalized in the picture, origin bottom left). The targets are the "[HowTo] callout"
        /// lines of the shot runs, checked on the pictures; the labels are placed by hand on empty parts of each picture.
        /// </summary>
        public static readonly Dictionary<string, (Vector2 target, Vector2 label)> Callouts = new Dictionary<string, (Vector2, Vector2)>
        {
            { "howto.p1.c1", (new Vector2(0.50f, 0.46f), new Vector2(0.30f, 0.40f)) },
            { "howto.p1.c2", (new Vector2(0.71f, 0.52f), new Vector2(0.80f, 0.80f)) },
            { "howto.p1.c3", (new Vector2(0.33f, 0.72f), new Vector2(0.27f, 0.90f)) },
            { "howto.p2.c1", (new Vector2(0.53f, 0.49f), new Vector2(0.40f, 0.80f)) },
            { "howto.p2.c2", (new Vector2(0.78f, 0.28f), new Vector2(0.52f, 0.12f)) },
            { "howto.p3.c1", (new Vector2(0.53f, 0.58f), new Vector2(0.70f, 0.82f)) },
            { "howto.p3.c2", (new Vector2(0.47f, 0.65f), new Vector2(0.36f, 0.88f)) },
            { "howto.p3.c3", (new Vector2(0.20f, 0.64f), new Vector2(0.20f, 0.42f)) },
            { "howto.p4.c1", (new Vector2(0.40f, 0.26f), new Vector2(0.20f, 0.16f)) },
            { "howto.p4.c2", (new Vector2(0.53f, 0.68f), new Vector2(0.27f, 0.74f)) },
            { "howto.p4.c3", (new Vector2(0.545f, 0.58f), new Vector2(0.78f, 0.60f)) },
            { "howto.p5.c1", (new Vector2(0.36f, 0.32f), new Vector2(0.30f, 0.88f)) },
            { "howto.p5.c2", (new Vector2(0.65f, 0.38f), new Vector2(0.72f, 0.70f)) },
            { "howto.p6.c1", (new Vector2(0.37f, 0.59f), new Vector2(0.18f, 0.75f)) },
            { "howto.p6.c2", (new Vector2(0.645f, 0.47f), new Vector2(0.80f, 0.70f)) },
            { "howto.p6.c3", (new Vector2(0.668f, 0.40f), new Vector2(0.72f, 0.18f)) },
            { "howto.p6.c4", (new Vector2(0.40f, 0.25f), new Vector2(0.18f, 0.40f)) },
            { "howto.p7.c1", (new Vector2(0.594f, 0.514f), new Vector2(0.78f, 0.80f)) },
            { "howto.p7.c2", (new Vector2(0.234f, 0.167f), new Vector2(0.17f, 0.34f)) },
        };

        /// <summary>The callouts of a page, in order (their keys are howto.pN.cK).</summary>
        public static int CalloutCount(int page) => page == 6 ? 4 : page == 2 || page == 5 || page == 7 ? 2 : 3;

        public static IEnumerable<string> HowToKeys()
        {
            foreach (string k in new[] { "menu.howto", "howto.page", "howto.previous", "howto.next", "howto.replay", "howto.replay_done" }) { yield return k; }
            for (int p = 1; p <= HowToPageCount; p++)
            {
                yield return $"howto.p{p}.title";
                yield return $"howto.p{p}.body";
                for (int c = 1; c <= CalloutCount(p); c++) { yield return $"howto.p{p}.c{c}"; }
            }
        }

        public static void HowToStrings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            Add(ui, "menu.howto", "How to Play", "طريقة اللعب");
            Add(ui, "howto.page", "{0}/{1}", "{0}/{1}");
            Add(ui, "howto.previous", "Previous", "السابق");
            Add(ui, "howto.next", "Next", "التالي");
            Add(ui, "howto.replay", "Replay tutorial", "أعد الدرس التعليمي");
            Add(ui, "howto.replay_done", "The tutorial runs again at your next shift.", "سيعمل الدرس التعليمي من جديد في ورديتك القادمة.");

            Add(ui, "howto.p1.title", "Keep the street lit", "أبقِ الشارع مضاءً");
            Add(ui, "howto.p1.body",
                "The power is cut and your crew runs the neighborhood generator.\nRun cables to the buildings that want power: a lit building pays.\nA shift lasts a few minutes; five shifts make a run.",
                "انقطعت الكهرباء وفريقك يشغّل مولّد الحي.\nمدّ الكابلات إلى المباني التي تطلب الكهرباء: المبنى المضاء يدفع.\nالوردية تدوم دقائق قليلة، وخمس ورديات تصنع جولة كاملة.");
            Add(ui, "howto.p1.c1", "The generator", "المولّد");
            Add(ui, "howto.p1.c2", "Powered: it pays", "مضاء: يدفع");
            Add(ui, "howto.p1.c3", "Dark: it wants power", "مُطفأ: يريد الكهرباء");

            Add(ui, "howto.p2.title", "Controls", "التحكم");
            Add(ui, "howto.p2.body",
                "WASD to walk, the mouse to look, E to use, F for the flashlight.\nPouring a can takes both hands, so the flashlight goes off while you pour.\nH shows every control, for the keyboard and the gamepad.",
                "WASD للمشي، والفأرة للنظر، وE للاستخدام، وF للمصباح.\nصبّ الغالون يحتاج اليدين، فينطفئ المصباح أثناء الصبّ.\nاضغط H لترى كل أزرار التحكم، للوحة المفاتيح ويد التحكم.");
            Add(ui, "howto.p2.c1", "Flashlight: F", "المصباح: F");
            Add(ui, "howto.p2.c2", "Pouring takes both hands", "الصبّ يحتاج اليدين");

            Add(ui, "howto.p3.title", "Generator and fuel", "المولّد والوقود");
            Add(ui, "howto.p3.body",
                "Carry a can to the tank and hold E to pour.\nPull the cord to start the motor; it can take a few pulls.\nToo many amps heat it up: if it overheats, it stops.",
                "احمل غالوناً إلى الخزان واضغط مطوّلاً على E لتصبّ.\nاسحب الحبل لتشغيل المحرّك، وقد يحتاج إلى أكثر من سحبة.\nالأمبيرات الكثيرة تسخّنه: إذا ارتفعت حرارته كثيراً يتوقف.");
            Add(ui, "howto.p3.c1", "The tank", "الخزان");
            Add(ui, "howto.p3.c2", "Pull cord", "حبل التشغيل");
            Add(ui, "howto.p3.c3", "Drum: fill the cans", "البرميل: املأ الغالونات");

            Add(ui, "howto.p4.title", "Cables and plugs", "الكابلات والقوابس");
            Add(ui, "howto.p4.body",
                "Take a plug from a reel and carry it to a building's socket.\nThere are more buildings than outlets: move plugs to who needs power.\nA cable pulled tight pops out; too many amps melt it.",
                "خذ قابساً من البكرة واحمله إلى مقبس المبنى.\nالمباني أكثر من المخارج: انقل القوابس إلى من يحتاج الكهرباء.\nالكابل المشدود ينفلت، والأمبيرات الكثيرة تذيبه.");
            Add(ui, "howto.p4.c1", "Cable reel", "بكرة الكابل");
            Add(ui, "howto.p4.c2", "Socket", "المقبس");
            Add(ui, "howto.p4.c3", "Plugged cable", "كابل موصول");

            Add(ui, "howto.p5.title", "Buildings", "المباني");
            Add(ui, "howto.p5.body",
                "A building asks for power for a while, then goes quiet.\nLeft dark too long it gets Angry and stops paying for a while.\nEach shift a new building can join, and everyone asks for 4 % more.",
                "يطلب المبنى الكهرباء لفترة ثم يهدأ.\nإذا بقي مطفأً طويلاً يغضب ويتوقف عن الدفع لفترة.\nفي كل وردية قد ينضم مبنى جديد، ويطلب الجميع ٤٪ أكثر.");
            Add(ui, "howto.p5.c1", "Lit windows: powered", "نوافذ مضاءة: فيه كهرباء");
            Add(ui, "howto.p5.c2", "Empty: joins in a later shift", "فارغ: ينضم في وردية لاحقة");

            Add(ui, "howto.p6.title", "Breakdowns and fire", "الأعطال والحرائق");
            Add(ui, "howto.p6.body",
                "Coughing engine: hit the glowing spot with the wrench. Snapped belt: fit a spare from the crate.\nTripped breaker: hold the lever up.\nSpilled fuel can catch fire: spray it with the extinguisher.",
                "محرّك يسعل: اضرب البقعة المضيئة بالمفتاح. حزام مقطوع: ركّب حزاماً من الصندوق.\nقاطع مفصول: ارفع الذراع وأمسكه.\nالوقود المسكوب قد يشتعل: رشّه بالطفاية.");
            Add(ui, "howto.p6.c1", "Wrench", "المفتاح");
            Add(ui, "howto.p6.c2", "Spare belts", "أحزمة احتياطية");
            Add(ui, "howto.p6.c3", "Extinguisher", "الطفاية");
            Add(ui, "howto.p6.c4", "Fire!", "حريق!");

            Add(ui, "howto.p7.title", "Upgrades", "التطويرات");
            Add(ui, "howto.p7.body",
                "The money of a shift buys upgrades in the shop at the summary.\nMore outlets, a stronger generator, a bigger tank, a faster fan.\nThicker cables carry big buildings without melting.",
                "مال الوردية يشتري التطويرات من المتجر في ملخّص الوردية.\nمخارج أكثر، ومولّد أقوى، وخزان أكبر، ومروحة أسرع.\nالكابلات الأسمك تحمل المباني الكبيرة دون أن تذوب.");
            Add(ui, "howto.p7.c1", "More outlets", "مخارج أكثر");
            Add(ui, "howto.p7.c2", "Thicker cable", "كابل أسمك");
            EditorUtility.SetDirty(ui.SharedData);
        }

        /// <summary>The pictures (as the shot runs left them) and the callouts, into the pages asset.</summary>
        private static HowToPlayPages HowToPages()
        {
            var pages = AssetDatabase.LoadAssetAtPath<HowToPlayPages>(HowToPagesPath);
            if (pages == null)
            {
                pages = ScriptableObject.CreateInstance<HowToPlayPages>();
                AssetDatabase.CreateAsset(pages, HowToPagesPath);
            }
            pages.Pages = new HowToPlayPages.Page[HowToPageCount];
            for (int p = 1; p <= HowToPageCount; p++)
            {
                string picture = $"{HowToDir}/howto_{p}.jpg";
                if (AssetImporter.GetAtPath(picture) is TextureImporter importer && (importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None))
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.mipmapEnabled = false;   // a UI picture at one size
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.maxTextureSize = 2048;
                    importer.SaveAndReimport();
                }
                var callouts = new HowToPlayPages.Callout[CalloutCount(p)];
                for (int c = 0; c < callouts.Length; c++)
                {
                    string key = $"howto.p{p}.c{c + 1}";
                    (Vector2 target, Vector2 label) = Callouts[key];
                    callouts[c] = new HowToPlayPages.Callout { Key = key, Target = target, Label = label };
                }
                pages.Pages[p - 1] = new HowToPlayPages.Page
                {
                    Picture = AssetDatabase.LoadAssetAtPath<Texture2D>(picture),
                    TitleKey = $"howto.p{p}.title",
                    BodyKey = $"howto.p{p}.body",
                    Callouts = callouts,
                };
                if (pages.Pages[p - 1].Picture == null) { Debug.LogWarning($"[Setup] {picture} is missing: run the game with -shot howto{p}"); }
            }
            EditorUtility.SetDirty(pages);
            return pages;
        }

        private static GameObject BuildHowToPlay()
        {
            HowToPlayPages pages = HowToPages();
            Canvas canvas = MakeCanvas("HowToPlayPanel", 110);
            var panelComp = canvas.gameObject.AddComponent<HowToPlayPanel>();
            Image dim = Img("Dim", canvas.transform, null, new Color(_theme.Night.r, _theme.Night.g, _theme.Night.b, 0.6f), true);
            Fill(dim.rectTransform);
            RectTransform panel = Panel("Panel", canvas.transform, false);
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1780f, 980f));
            RTLTextMeshPro title = Header("Title", panel, "howto.p1.title", 60f);
            Place((RectTransform)title.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1600f, 90f));
            Divider(panel, -122f, 1600f);

            // the picture on the left in English (on the right in Arabic), the text beside it
            var picture = Rect("Picture", panel).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            Place(picture.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -150f), new Vector2(1088f, 612f));
            RTLTextMeshPro body = Txt("Body", panel, "howto.p1.body", false, 32f, _theme.Cream, TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal;
            Place((RectTransform)body.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -150f), new Vector2(560f, 430f));
            Button replay = Btn("ReplayButton", panel, "howto.replay", new Vector2(560f, 90f), ButtonKind.Primary);
            Place((RectTransform)replay.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -600f), new Vector2(560f, 90f));
            RTLTextMeshPro done = Txt("ReplayDone", panel, "howto.replay_done", false, 28f, _theme.LampPale, TextAlignmentOptions.Top);
            done.textWrappingMode = TextWrappingModes.Normal;
            Place((RectTransform)done.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -700f), new Vector2(560f, 70f));
            done.gameObject.SetActive(false);

            // the bottom row: Previous, the page number, Next; Back in the corner
            Button previous = Btn("PreviousButton", panel, "howto.previous", new Vector2(300f, 84f), ButtonKind.Cream);
            Place((RectTransform)previous.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-330f, 34f), new Vector2(300f, 84f));
            RTLTextMeshPro counter = Txt("Counter", panel, "howto.page", false, 36f, _theme.Lamp);
            Place((RectTransform)counter.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(200f, 60f));
            Button next = Btn("NextButton", panel, "howto.next", new Vector2(300f, 84f), ButtonKind.Primary);
            Place((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(330f, 34f), new Vector2(300f, 84f));
            Button back = Btn("BackButton", panel, "set.back", new Vector2(300f, 84f), ButtonKind.Cream, isBack: true);
            Place((RectTransform)back.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f, 34f), new Vector2(300f, 84f));

            // a callout to copy: the line under the dot and the label
            RectTransform callout = Rect("Callout", panel);
            Image line = Img("Line", callout, null, _theme.Lamp);
            line.rectTransform.sizeDelta = new Vector2(100f, 4f);
            Image dot = Img("Dot", callout, _knob, _theme.Lamp);
            dot.rectTransform.sizeDelta = new Vector2(26f, 26f);
            Image box = Img("Label", callout, _round, new Color(_theme.Night.r, _theme.Night.g, _theme.Night.b, 0.88f));
            box.rectTransform.sizeDelta = new Vector2(330f, 58f);
            RTLTextMeshPro label = Txt("Text", box.transform, "howto.p1.c1", false, 28f, _theme.Cream);
            Fill((RectTransform)label.transform, 8f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 28f;
            Image rim = Img("Rim", box.transform, _ring, _theme.Lamp);
            Fill(rim.rectTransform);
            callout.gameObject.SetActive(false);

            var so = new SerializedObject(panelComp);
            so.FindProperty("_pages").objectReferenceValue = pages;
            so.FindProperty("_title").objectReferenceValue = title.GetComponent<LocalizedRtlText>();
            so.FindProperty("_body").objectReferenceValue = body.GetComponent<LocalizedRtlText>();
            so.FindProperty("_counter").objectReferenceValue = counter.GetComponent<LocalizedRtlText>();
            so.FindProperty("_picture").objectReferenceValue = picture;
            so.FindProperty("_calloutTemplate").objectReferenceValue = callout;
            so.FindProperty("_previous").objectReferenceValue = previous;
            so.FindProperty("_next").objectReferenceValue = next;
            so.FindProperty("_back").objectReferenceValue = back;
            so.FindProperty("_replay").objectReferenceValue = replay;
            so.FindProperty("_replayDone").objectReferenceValue = done.GetComponent<LocalizedRtlText>();
            so.ApplyModifiedPropertiesWithoutUndo();
            SetArray(canvas.gameObject.AddComponent<RtlLayout>(), "_mirror", picture.rectTransform, (RectTransform)body.transform, (RectTransform)replay.transform,
                (RectTransform)done.transform, (RectTransform)previous.transform, (RectTransform)next.transform, (RectTransform)back.transform);
            canvas.gameObject.SetActive(false);
            return canvas.gameObject;
        }
    }
}
