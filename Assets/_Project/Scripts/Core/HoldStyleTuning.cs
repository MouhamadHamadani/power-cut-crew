using System;
using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>How a held item sits in the hands: one hand (right) or both. First-person arms and other players' avatars read the same style.</summary>
    public enum HoldStyle { OneHandRight = 0, TwoHand = 1 }

    /// <summary>An item that is two-handed only part of the time (a jerrycan while it pours). Sits next to the item's network component.</summary>
    public interface IHoldStyleOverride
    {
        bool TwoHandedNow { get; }
    }

    /// <summary>Per item kind: its hold style. Data, not code branches.</summary>
    [Serializable]
    public struct HoldStyleEntry
    {
        public string Kind;
        public HoldStyle Style;
    }

    /// <summary>Hold styles, where the hands are, and how the hands follow the look pitch. Loaded from Resources/HoldStyleTuning (defaults below when missing).</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Hold style", fileName = "HoldStyleTuning")]
    public class HoldStyleTuning : TuningConfig
    {
        private static HoldStyleTuning _instance;

        public static HoldStyleTuning Instance
        {
            get
            {
                if (_instance == null) { _instance = Resources.Load<HoldStyleTuning>("HoldStyleTuning"); }
                if (_instance == null) { _instance = CreateInstance<HoldStyleTuning>(); }
                return _instance;
            }
        }

        [Header("Styles (kinds not listed are one-handed)")]
        public HoldStyleEntry[] Styles =
        {
            new HoldStyleEntry { Kind = "wrench", Style = HoldStyle.OneHandRight },
            new HoldStyleEntry { Kind = "plug", Style = HoldStyle.OneHandRight },
            new HoldStyleEntry { Kind = "belt", Style = HoldStyle.OneHandRight },
            new HoldStyleEntry { Kind = "extinguisher", Style = HoldStyle.OneHandRight },
            new HoldStyleEntry { Kind = "can", Style = HoldStyle.OneHandRight },
            new HoldStyleEntry { Kind = "drum", Style = HoldStyle.TwoHand },
        };

        [Header("Right-hand socket, relative to the eye (x right, y up, z forward), before the pitch. Two-handed items sit at the player's hold point.")]
        public Vector3 RightHandSocket = new Vector3(0.28f, -0.38f, 0.55f);

        [Header("Look pitch")]
        [Tooltip("Share of the look pitch the hands follow (0 = the hands stay level, 1 = glued to the view).")]
        [Range(0f, 1f)] public float HandPitchFollow = 0.55f;
        [Tooltip("Limits (degrees, positive looks down) of the hands' own pitch: the arms never clip into the body or the floor.")]
        public float HandPitchMin = -35f;
        public float HandPitchMax = 40f;
        [Tooltip("How fast the hands catch up with the view (per second): the small lag.")]
        public float HandPitchCatchUp = 12f;

        public HoldStyle StyleFor(string kind)
        {
            if (Styles != null)
            {
                foreach (HoldStyleEntry e in Styles) { if (e.Kind == kind) { return e.Style; } }
            }
            return HoldStyle.OneHandRight;
        }

        public bool HasStyle(string kind)
        {
            if (Styles != null) { foreach (HoldStyleEntry e in Styles) { if (e.Kind == kind) { return true; } } }
            return false;
        }
    }

    /// <summary>The pitch rules as plain numbers (unit tested).</summary>
    public static class HandPitch
    {
        /// <summary>The hands' pitch in the world (degrees, positive looks down) for a view pitch: a share of it, clamped.</summary>
        public static float World(float viewPitch, HoldStyleTuning t) =>
            Mathf.Clamp(viewPitch * t.HandPitchFollow, t.HandPitchMin, t.HandPitchMax);

        /// <summary>The look pitch as one byte (0..255 over -90..90 degrees), for the replicated player state.</summary>
        public static byte Quantize(float pitchDegrees) => (byte)Mathf.RoundToInt(Mathf.Clamp01((pitchDegrees + 90f) / 180f) * 255f);

        public static float Dequantize(byte b) => b / 255f * 180f - 90f;
    }
}
