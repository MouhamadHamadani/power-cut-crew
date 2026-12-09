using System;
using UnityEngine;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// The pages of How to Play (Prompt 15 part 3): a picture with no text in it, a title, two or three lines, and callouts drawn as live localized UI
    /// on top of the picture. Positions are normalized in the picture (0..1, origin bottom left), so they hold at any size and in Arabic. Written by
    /// MenuSetup (the targets come from the "[HowTo] callout" lines of the -shot howtoN runs).
    /// </summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/How to Play pages")]
    public class HowToPlayPages : ScriptableObject
    {
        [Serializable]
        public struct Callout
        {
            [Tooltip("UI string key of the label.")] public string Key;
            [Tooltip("What the line points at, normalized in the picture.")] public Vector2 Target;
            [Tooltip("Where the label sits, normalized in the picture.")] public Vector2 Label;
        }

        [Serializable]
        public struct Page
        {
            public Texture2D Picture;
            public string TitleKey;
            public string BodyKey;
            public Callout[] Callouts;
        }

        public Page[] Pages = Array.Empty<Page>();
    }
}
