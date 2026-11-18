using TMPro;
using UnityEngine;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// The look of every menu (Prompt 12), from the logo: colours, fonts, the procedural sprite set, sizes, state changes and UI sounds. One place: UI scripts read
    /// their colours here and nowhere else. Loaded from Resources/UiTheme; built by Editor/MenuSetup.
    /// </summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/UI Theme", fileName = "UiTheme")]
    public class UiTheme : ScriptableObject
    {
        private static UiTheme _instance;

        public static UiTheme Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<UiTheme>("UiTheme"); }
                if (_instance == null) { _instance = CreateInstance<UiTheme>(); }
                return _instance;
            }
        }

        [Header("Colours (the logo)")]
        public Color Night = new Color32(0x0F, 0x16, 0x30, 0xFF);
        public Color Lamp = new Color32(0xFF, 0xC9, 0x3C, 0xFF);
        public Color LampWarm = new Color32(0xFF, 0xB0, 0x20, 0xFF);
        public Color LampPale = new Color32(0xF5, 0xE6, 0x63, 0xFF);
        public Color Extrude = new Color32(0xC2, 0x66, 0x1A, 0xFF);
        public Color Cream = new Color32(0xFF, 0xF4, 0xDC, 0xFF);
        public Color Cable = new Color32(0x05, 0x07, 0x0F, 0xFF);
        public Color Spark = new Color32(0xFF, 0x4D, 0x3D, 0xFF);
        public Color GreyDark = new Color32(0x1C, 0x25, 0x47, 0xFF);
        public Color GreyMid = new Color32(0x3A, 0x43, 0x66, 0xFF);
        public Color GreyLight = new Color32(0xC9, 0xCE, 0xDD, 0xFF);
        public Color BulbShade = new Color32(0xB3, 0x70, 0x0E, 0xFF);
        [Tooltip("The dark see-through layer behind a panel that sits over the live street.")]
        public Color Scrim = new Color(0.06f, 0.09f, 0.19f, 0.86f);

        [Header("Fonts")]
        public TMP_FontAsset HeaderEnglish;   // Bowlby One
        public TMP_FontAsset HeaderArabic;    // Lalezar
        public TMP_FontAsset BodyEnglish;     // Noto Sans
        public TMP_FontAsset BodyArabic;      // Noto Sans Arabic

        [Header("Sprites (procedural, Art/UI)")]
        public Sprite Round;          // white rounded rectangle, 9-sliced: button faces, shadows, panels (tinted)
        public Sprite RoundBorder;    // white rounded outline, 9-sliced: panel borders, focus ring
        public Sprite Shade;          // white to clear, top to bottom: the soft inner shade of a panel
        public Sprite Track;          // a cable: the slider track
        public Sprite Plug;           // the slider handle and the Play icon
        public Sprite Bulb;           // the focus marker
        public Sprite Divider;        // a sagging cable: dividers between sections
        public Sprite Knob;           // a round knob: the toggle's thumb
        public Sprite SparkEnd;       // a snapped, sparking cable end: the Quit / danger accent
        public Sprite LogoMain, LogoSwag, LogoBulb, LogoText, LogoSpark, LogoIcon;

        [Header("Sizes")]
        [Tooltip("The hard drop shadow under letters and buttons, straight down (UI units at 1920 x 1080).")]
        public float ExtrudeOffset = 7f;
        public float CornerRadius = 18f;
        [Tooltip("Hover lifts a button this much; a press pushes it down this much (onto its shadow).")]
        public float HoverLift = 2f;
        public float PressDepth = 4f;
        [Range(0f, 1f)] public float DisabledAlpha = 0.45f;
        [Tooltip("Blend time for hover / press / focus changes (s).")]
        public float StateSeconds = 0.08f;

        [Header("Sounds (cue names in the SoundLibrary)")]
        public string HoverSound = "UiHover";
        public string ClickSound = "UiClick";
        public string BackSound = "UiBack";
        public string ErrorSound = "SummaryBad";
        public string SizzleSound = "CableSizzle";

        /// <summary>The colour of a button face kind.</summary>
        public Color Face(ButtonKind kind)
        {
            switch (kind)
            {
                case ButtonKind.Primary: return Lamp;
                case ButtonKind.Danger: return Spark;
                case ButtonKind.Quiet: return GreyDark;
                default: return Cream;
            }
        }

        /// <summary>The text colour on a button face kind (each pair is at least 4.5:1).</summary>
        public Color Label(ButtonKind kind) => kind == ButtonKind.Quiet ? Cream : Night;

        /// <summary>The hard shadow under a face kind.</summary>
        public Color Under(ButtonKind kind) => kind == ButtonKind.Primary ? Extrude : Cable;
    }

    /// <summary>Button faces: cream (default), lamp yellow (the main action), night blue (quiet), spark red (Quit, leave).</summary>
    public enum ButtonKind { Cream = 0, Primary = 1, Quiet = 2, Danger = 3 }

    /// <summary>UI sounds by cue name: the audio assembly listens (UI does not know about audio).</summary>
    public static class ThemedUi
    {
        public static event System.Action<string> Sound;

        public static void Play(string cue)
        {
            if (!string.IsNullOrEmpty(cue)) { Sound?.Invoke(cue); }
        }

        /// <summary>WCAG contrast ratio of two colours (1..21), for the theme test.</summary>
        public static float Contrast(Color a, Color b)
        {
            static float L(Color c)
            {
                static float Ch(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
                return 0.2126f * Ch(c.r) + 0.7152f * Ch(c.g) + 0.0722f * Ch(c.b);
            }
            float la = L(a), lb = L(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }
    }
}
