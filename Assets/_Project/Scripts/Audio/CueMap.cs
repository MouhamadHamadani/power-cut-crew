using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;

namespace PowerCutCrew.Audio
{
    /// <summary>What a neighbor's voice sounds like.</summary>
    public enum VoiceMood { Grumble = 0, Shout = 1, Thanks = 2, PayUp = 3 }

    /// <summary>Which cue each game enum plays (plain C#; a test fails when a value has no cue).</summary>
    public static class CueMap
    {
        public static SoundId For(BreakdownSound sound)
        {
            switch (sound)
            {
                case BreakdownSound.Cough: return SoundId.BreakdownCough;
                case BreakdownSound.Clang: return SoundId.WrenchClang;
                case BreakdownSound.Hit: return SoundId.WrenchHit;
                case BreakdownSound.Fixed: return SoundId.BreakdownFixed;
                case BreakdownSound.Squeal: return SoundId.BeltSqueal;
                case BreakdownSound.BeltFit: return SoundId.BeltFit;
                case BreakdownSound.Bang: return SoundId.BreakerBang;
                case BreakdownSound.Spark: return SoundId.BreakerSpark;
                case BreakdownSound.LeverUp: return SoundId.LeverUp;
                case BreakdownSound.LeverDown: return SoundId.LeverDown;
                default: return SoundId.None;
            }
        }

        public static SoundId For(CableSound sound)
        {
            switch (sound)
            {
                case CableSound.Creak: return SoundId.CableCreak;
                case CableSound.Pop: return SoundId.CableMeltPop;
                case CableSound.PlugIn: return SoundId.PlugIn;
                case CableSound.PlugOut: return SoundId.PlugOut;
                case CableSound.PopOut: return SoundId.PlugPopOut;
                case CableSound.Snap: return SoundId.CableSnap;
                case CableSound.Sizzle: return SoundId.CableSizzle;
                default: return SoundId.None;
            }
        }

        public static SoundId For(VoiceMood mood)
        {
            switch (mood)
            {
                case VoiceMood.Shout: return SoundId.VoiceShout;
                case VoiceMood.Thanks: return SoundId.VoiceThanks;
                case VoiceMood.PayUp: return SoundId.VoicePayUp;
                default: return SoundId.VoiceGrumble;
            }
        }

        public static SoundId For(SurfaceKind surface)
        {
            switch (surface)
            {
                case SurfaceKind.Asphalt: return SoundId.FootstepAsphalt;
                case SurfaceKind.Metal: return SoundId.FootstepMetal;
                case SurfaceKind.Wood: return SoundId.FootstepWood;
                case SurfaceKind.Dirt: return SoundId.FootstepDirt;
                default: return SoundId.FootstepConcrete;
            }
        }

        /// <summary>The clunk an item makes when it is let go, by its kind ("can", "plug", "wrench", "belt").</summary>
        public static SoundId ForDrop(string kind)
        {
            switch (kind)
            {
                case "plug": return SoundId.PlugDrop;
                case "wrench": return SoundId.WrenchDrop;
                case "belt": return SoundId.BeltDrop;
                default: return SoundId.CanDrop;
            }
        }

        /// <summary>A neighbor's line is a grumble while they wait and a shout once something is really wrong.</summary>
        public static VoiceMood MoodOf(BubbleTrigger trigger)
        {
            switch (trigger)
            {
                case BubbleTrigger.Request:
                case BubbleTrigger.Unpowered:
                case BubbleTrigger.Spike:
                    return VoiceMood.Grumble;
                default:
                    return VoiceMood.Shout;
            }
        }
    }
}
