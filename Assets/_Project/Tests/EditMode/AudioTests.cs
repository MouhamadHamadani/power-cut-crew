using System;
using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Audio;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using PowerCutCrew.Core;
using PowerCutCrew.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace PowerCutCrew.Tests.EditMode
{
    /// <summary>Slice B: every game sound has a cue with clips, variations never repeat back to back, the voice limit holds, and the music / effects sliders persist.</summary>
    public class AudioTests
    {
        private static SoundLibrary Library => AssetDatabase.LoadAssetAtPath<SoundLibrary>(AudioSetup.LibraryPath);

        private static void AssertCue(SoundId id, string what)
        {
            Assert.AreNotEqual(SoundId.None, id, $"{what} has no cue in CueMap");
            SoundCue cue = Library.Get(id);
            Assert.IsNotNull(cue, $"{what}: no cue asset for {id}");
            Assert.IsTrue(cue.HasClips, $"{what}: the cue {id} has no clips");
        }

        [Test]
        public void EveryBreakdownSoundHasACueWithClips()
        {
            foreach (BreakdownSound s in Enum.GetValues(typeof(BreakdownSound))) { AssertCue(CueMap.For(s), "BreakdownSound." + s); }
        }

        [Test]
        public void EveryCableSoundHasACueWithClips()
        {
            foreach (CableSound s in Enum.GetValues(typeof(CableSound))) { AssertCue(CueMap.For(s), "CableSound." + s); }
        }

        [Test]
        public void EverySoundIdHasACueWithClips_AndLoopsAreMarked()
        {
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (id == SoundId.None) { continue; }
                AssertCue(id, "SoundId." + id);
                Assert.AreEqual(id.ToString().EndsWith("Loop") || id.ToString().StartsWith("Amb") || id.ToString().StartsWith("Music"), Library.Get(id).Loop, $"{id}: loop flag");
            }
        }

        [Test]
        public void EverySurfaceVoiceMoodAndBubbleTriggerMapsToACue()
        {
            foreach (SurfaceKind s in Enum.GetValues(typeof(SurfaceKind))) { AssertCue(CueMap.For(s), "SurfaceKind." + s); }
            foreach (VoiceMood m in Enum.GetValues(typeof(VoiceMood))) { AssertCue(CueMap.For(m), "VoiceMood." + m); }
            foreach (BubbleTrigger t in Enum.GetValues(typeof(BubbleTrigger))) { AssertCue(CueMap.For(CueMap.MoodOf(t)), "BubbleTrigger." + t); }
            foreach (string kind in new[] { "can", "plug", "wrench", "belt", "something new" }) { AssertCue(CueMap.ForDrop(kind), "drop of " + kind); }
            Assert.AreEqual(VoiceMood.Shout, CueMap.MoodOf(BubbleTrigger.Angry));
            Assert.AreEqual(VoiceMood.Grumble, CueMap.MoodOf(BubbleTrigger.Request));
        }

        [Test]
        public void VoiceCuesGoThroughTheVoiceBus_AndStingersAndVoicesDuckTheMusic()
        {
            foreach (SoundId id in new[] { SoundId.VoiceGrumble, SoundId.VoiceShout, SoundId.VoiceThanks, SoundId.VoicePayUp })
            {
                Assert.AreEqual(AudioBus.Voice, Library.Get(id).Bus, id.ToString());
                Assert.IsTrue(Library.Get(id).DucksMusic, id.ToString());
            }
            foreach (SoundId id in new[] { SoundId.ShiftStartStinger, SoundId.ShiftEndStinger, SoundId.SummaryGood, SoundId.SummaryBad, SoundId.EventStinger })
            {
                Assert.IsTrue(Library.Get(id).DucksMusic, id.ToString());
                Assert.IsFalse(Library.Get(id).Spatial, id.ToString());
            }
            Assert.AreEqual(AudioBus.Music, Library.Get(SoundId.MusicCalm).Bus);
            Assert.AreEqual(AudioBus.Ambience, Library.Get(SoundId.AmbStreet).Bus);
            Assert.AreEqual(-6f, AudioTuning.Instance.DuckDb, 0.001f);
        }

        [Test]
        public void TheMixerHasTheFiveBuses_AndTheirVolumesAreExposed()
        {
            SoundLibrary lib = Library;
            Assert.IsNotNull(lib.Mixer, "no mixer");
            string[] names = { "Master", "Music", "SFX", "Ambience", "Voice" };
            for (int i = 0; i < names.Length; i++)
            {
                AudioMixerGroup g = lib.Group((AudioBus)i);
                Assert.IsNotNull(g, names[i]);
                Assert.AreEqual(names[i], g.name);
            }
            foreach (string p in new[] { AudioManager.MusicParam, AudioManager.SfxParam, AudioManager.AmbienceParam, AudioManager.VoiceParam })
            {
                Assert.IsTrue(lib.Mixer.GetFloat(p, out float _), $"the mixer does not expose {p}");
            }
        }

        [Test]
        public void AVariationIsNeverPlayedTwiceInARow()
        {
            foreach (int count in new[] { 2, 3, 5 })
            {
                var picker = new ClipPicker(count * 31);
                int last = -1;
                var seen = new HashSet<int>();
                for (int i = 0; i < 500; i++)
                {
                    int pick = picker.Next(count);
                    Assert.That(pick, Is.InRange(0, count - 1));
                    Assert.AreNotEqual(last, pick, $"repeat with {count} variations at pick {i}");
                    last = pick;
                    seen.Add(pick);
                }
                Assert.AreEqual(count, seen.Count, "every variation gets its turn");
            }
            Assert.AreEqual(0, new ClipPicker(1).Next(1));
            Assert.AreEqual(-1, new ClipPicker(1).Next(0));
        }

        [Test]
        public void TheVoiceLimitHoldsUnderSpam_AndTheSoonestToEndIsTakenOver()
        {
            var limiter = new VoiceLimiter(24);
            float now = 10f;
            for (int i = 0; i < 400; i++)
            {
                int voice = limiter.TryAcquire(i, now, 1f + i % 5, 0f);   // 400 different cues in a tenth of a second
                Assert.That(voice, Is.InRange(0, 23));
                Assert.LessOrEqual(limiter.Active(now), 24);
                now += 0.00025f;
            }
            Assert.AreEqual(24, limiter.Active(now));
            Assert.AreEqual(400 - 24, limiter.Stolen);
            Assert.AreEqual(0, limiter.Active(now + 10f), "every voice has ended");
        }

        [Test]
        public void ACueCannotRepeatFasterThanItsInterval()
        {
            var limiter = new VoiceLimiter(4);
            Assert.GreaterOrEqual(limiter.TryAcquire(7, 1f, 0.5f, 0.2f), 0);
            Assert.AreEqual(-1, limiter.TryAcquire(7, 1.1f, 0.5f, 0.2f), "too soon");
            Assert.GreaterOrEqual(limiter.TryAcquire(8, 1.1f, 0.5f, 0.2f), 0, "another cue is not held back");
            Assert.GreaterOrEqual(limiter.TryAcquire(7, 1.21f, 0.5f, 0.2f), 0);
            Assert.AreEqual(1, limiter.Throttled);
        }

        [Test]
        public void MusicAndEffectsVolumesPersist_AndBecomeDecibels()
        {
            int music = GameSettings.MusicVolume, sfx = GameSettings.SfxVolume;
            try
            {
                GameSettings.MusicVolume = 3;
                GameSettings.SfxVolume = 7;
                Assert.AreEqual(3, PlayerPrefs.GetInt("pcc.music"));
                Assert.AreEqual(7, PlayerPrefs.GetInt("pcc.sfx"));
                Assert.AreEqual(3, GameSettings.MusicVolume);
                Assert.AreEqual(7, GameSettings.SfxVolume);
                GameSettings.MusicVolume = 99;
                Assert.AreEqual(GameSettings.MaxVolume, GameSettings.MusicVolume, "clamped");
                int applied = 0;
                Action onApplied = () => applied++;
                GameSettings.Applied += onApplied;
                GameSettings.Apply();
                GameSettings.Applied -= onApplied;
                Assert.AreEqual(1, applied, "the mixer is told when a setting is applied");
            }
            finally
            {
                GameSettings.MusicVolume = music;
                GameSettings.SfxVolume = sfx;
            }
            Assert.AreEqual(0f, AudioManager.StepToDb(10, 1f), 0.001f);
            Assert.AreEqual(-6.02f, AudioManager.StepToDb(5, 1f), 0.01f);
            Assert.AreEqual(-80f, AudioManager.StepToDb(0, 1f), 0.001f);
            Assert.Less(AudioManager.StepToDb(10, 0.5f), AudioManager.StepToDb(10, 1f));
        }

        [Test]
        public void BackButtonsAreToldFromTheOthersByName()
        {
            Assert.IsTrue(UiButtonSounds.IsBackName("BackButton"));
            Assert.IsTrue(UiButtonSounds.IsBackName("ResumeButton"));
            Assert.IsFalse(UiButtonSounds.IsBackName("PlayButton"));
        }
    }
}
