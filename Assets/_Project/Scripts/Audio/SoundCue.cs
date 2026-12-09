using System;
using UnityEngine;
using UnityEngine.Audio;

namespace PowerCutCrew.Audio
{
    /// <summary>Every sound the game can ask for. New ones go at the end (the library stores the number).</summary>
    public enum SoundId
    {
        None = 0,
        // generator
        GenPull, GenStart, GenStop, GenLoop, GenRattleLoop, GenSputter, GenOverheatWarning, GenOutOfFuel,
        // fuel
        FuelPourLoop, TankCap,
        // items
        ItemPickup, CanDrop, WrenchDrop, BeltDrop, PlugDrop,
        // cables
        PlugIn, PlugOut, PlugPopOut, CableSnap, CableSizzle, CableCreak, CableMeltPop,
        // breakdowns
        BreakdownCough, WrenchClang, WrenchHit, BreakdownFixed, BeltSqueal, BeltFit, BreakerBang, BreakerSpark, LeverUp, LeverDown, BreakerBuzzLoop, BeltSquealLoop,
        // buildings and money
        BuildingPowered, BuildingLostPower, Payment, UpgradeBought,
        // shift
        CountdownBeep, CountdownGo, ShiftStartStinger, ShiftEndStinger, SummaryGood, SummaryBad, EventStinger,
        // UI
        UiHover, UiClick, UiBack, MomentBlip,
        // players
        FootstepConcrete, FootstepAsphalt, FootstepMetal, FootstepWood, FootstepDirt, Land, Bump,
        // beds
        AmbStreet, AmbBlackout, MusicCalm, MusicTense,
        // neighbors
        VoiceGrumble, VoiceShout, VoiceThanks, VoicePayUp,
        // hazards
        FireIgnite, FireLoop, ExtinguisherLoop, FuelSplash,
        // flashlight
        FlashlightClick, FlashlightDying,
    }

    public enum AudioBus { Master = 0, Music = 1, Sfx = 2, Ambience = 3, Voice = 4 }

    /// <summary>One sound: its variations and how it is played. Built by <c>Editor/AudioSetup</c>.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Audio/Sound Cue", fileName = "SoundCue")]
    public class SoundCue : ScriptableObject
    {
        public AudioClip[] Clips = new AudioClip[0];
        public AudioBus Bus = AudioBus.Sfx;
        [Tooltip("3D at a place in the street; off for UI, stingers and beds.")]
        public bool Spatial = true;
        public bool Loop;
        [Tooltip("Stingers and voice lines push the music down while they play.")]
        public bool DucksMusic;
        [Range(0f, 1f)] public float Volume = 1f;
        [Range(0f, 0.5f)] public float VolumeJitter = 0.08f;
        [Range(0f, 0.5f)] public float PitchJitter = 0.05f;
        [Tooltip("Seconds between two plays of this cue; negative = the default in AudioTuning.")]
        public float MinInterval = -1f;
        [Tooltip("Where the clips come from (shown by the F9 sound test and in the ledger).")]
        public string Source = "";
        public bool Placeholder;

        public bool HasClips
        {
            get
            {
                if (Clips == null) { return false; }
                foreach (AudioClip c in Clips) { if (c != null) { return true; } }
                return false;
            }
        }
    }
}
