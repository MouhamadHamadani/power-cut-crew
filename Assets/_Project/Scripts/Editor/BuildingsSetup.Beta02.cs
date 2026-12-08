using UnityEditor;
using UnityEditor.Localization;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 13 (Beta 0.2): the strings of the new features, added to the UI table without rebuilding any prefab or scene. Re-runnable.
    /// Batch: -executeMethod PowerCutCrew.Editor.BuildingsSetup.RunBeta02Strings
    /// </summary>
    public static partial class BuildingsSetup
    {
        public static readonly string[] Beta02Keys =
        {
            "bld.line.recovered.0", "bld.line.recovered.1",
            "fl.key", "fl.hint.busy", "fl.hint.dead", "fl.hint.low",
            "tut.skip", "tut.step.0", "tut.step.1", "tut.step.2", "tut.step.3", "tut.step.4", "tut.step.5", "tut.step.6", "tut.step.7",
            "tut.tip.sputter", "tut.tip.belt", "tut.tip.breaker", "tut.tip.fire", "tut.tip.angry", "tut.tip.cablehot", "tut.tip.newbuilding", "tut.tip.shop", "key.rightclick",
        };

        [MenuItem("Power Cut Crew/Setup/Prompt 13 strings")]
        public static void RunBeta02Strings()
        {
            StringTableCollection ui = LocalizationEditorSettings.GetStringTableCollection("UI");
            // C1: an Angry building comes back (Lebanese dialect is allowed in neighbor lines)
            Add(ui, "bld.line.recovered.0", "OK, fine, give me power already!", "طيب خلص، عطوني كهربا!");
            Add(ui, "bld.line.recovered.1", "I calmed down. Don't make me regret it.", "هديت. لا تخلوني ندمان.");
            // B: the flashlight
            Add(ui, "fl.key", "Flashlight: {0}", "المصباح: {0}");
            Add(ui, "fl.hint.busy", "Hands are full: the flashlight is off", "اليدان مشغولتان: المصباح مطفأ");
            Add(ui, "fl.hint.dead", "Battery empty: wait a moment", "البطارية فارغة: انتظر قليلاً");
            Add(ui, "fl.hint.low", "Battery too low", "البطارية ضعيفة جداً");
            // E1: the tutorial (steps and one-time tips). {0} is the key or button of the player's active device.
            Add(ui, "tut.skip", "Skip the tutorial: {0}", "تخطَّ الشرح: {0}");
            Add(ui, "tut.step.0", "Walk to the clipboard by the generator and press {0} to start the shift", "اذهب إلى اللوح بجانب المولّد واضغط {0} لبدء الوردية");
            Add(ui, "tut.step.1", "It's dark! Switch on your flashlight: {0}", "الجو مظلم! شغّل المصباح: {0}");
            Add(ui, "tut.step.2", "Walk to the generator", "اذهب إلى المولّد");
            Add(ui, "tut.step.3", "Pick up a jerrycan ({0}), then hold {0} at the tank to pour the fuel", "التقط غالون الوقود ({0}) ثم اضغط مطوّلاً على {0} عند الخزان لتصبّ الوقود");
            Add(ui, "tut.step.4", "Pull the cord to start the generator: press {0} on it", "اسحب الحبل لتشغيل المولّد: اضغط {0} عليه");
            Add(ui, "tut.step.5", "Take a plug from the cable reel: press {0}", "خذ قابساً من بكرة الكابل: اضغط {0}");
            Add(ui, "tut.step.6", "Plug it into the glowing socket of the building that wants power", "صِل القابس بالمقبس المضيء في المبنى الذي يريد الكهرباء");
            Add(ui, "tut.step.7", "The building has power and will pay you. Keep an eye on the load!", "المبنى يعمل وسيدفع لك. راقب الحِمل!");
            Add(ui, "tut.tip.sputter", "The engine is coughing: hit the glowing spot with the wrench ({0})", "المحرّك يسعل: اضرب البقعة المضيئة بالمفتاح ({0})");
            Add(ui, "tut.tip.belt", "The fan belt snapped: take a spare belt from the crate and hold {0} at the slot", "انقطع سير المروحة: خذ سيراً احتياطياً من الصندوق واضغط مطوّلاً على {0} عند الفتحة");
            Add(ui, "tut.tip.breaker", "The breaker tripped: hold {0} on the lever to put it back up", "فصل القاطع: اضغط مطوّلاً على {0} عند الذراع لإعادته");
            Add(ui, "tut.tip.fire", "Fuel on the ground can catch fire! Grab the extinguisher by the crate and spray it", "الوقود على الأرض قد يشتعل! خذ الطفّاية بجانب الصندوق ورشّ بها");
            Add(ui, "tut.tip.angry", "A building got angry and stopped paying. It calms down after a while: keep the others lit", "غضب أحد المباني وتوقّف عن الدفع. يهدأ بعد قليل: أبقِ الباقين مضاءين");
            Add(ui, "tut.tip.cablehot", "A cable is too hot: use a thicker cable or unplug one", "أحد الكابلات ساخن جداً: استخدم كابلاً أسمك أو افصل أحدها");
            Add(ui, "tut.tip.newbuilding", "A new building joined the street: its marker shows what it asks for. More buildings than outlets: move a plug to whoever is asking.",
                "انضمّ مبنى جديد إلى الشارع: تُظهر علامته ما يطلبه. المباني أكثر من المخارج: انقل القابس إلى من يطلب الكهرباء.");
            Add(ui, "tut.tip.shop", "Spend your money on upgrades (only the host can buy)", "اصرف مالك على التحسينات (للمضيف فقط)");
            Add(ui, "key.rightclick", "Right click", "النقر الأيمن");   // the name of the mouse button in a tip; a gamepad shows its own button
            TuningAssets.Run();
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("[Setup] Prompt 13 strings are in the UI table");
        }
    }
}
