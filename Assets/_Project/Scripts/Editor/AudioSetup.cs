using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PowerCutCrew.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace PowerCutCrew.Editor
{
    /// <summary>
    /// Prompt 10, slice B: builds the audio content from the clips on disk: the mixer (Master / Music / SFX / Ambience / Voice with exposed volumes), the tuning asset, one
    /// <see cref="SoundCue"/> per <see cref="SoundId"/> and the <see cref="SoundLibrary"/>. Re-runnable: run it again after dropping recordings into Audio/SFX/Recorded or
    /// voice lines into Audio/Voice/&lt;mood&gt; and the cues pick them up. Batch: -executeMethod PowerCutCrew.Editor.AudioSetup.Run
    /// </summary>
    public static class AudioSetup
    {
        private const string Root = "Assets/_Project";
        private const string AudioDir = Root + "/Audio";
        private const string KenneyDir = AudioDir + "/SFX/Kenney";
        private const string KenneySource = @"C:\Dev\asset-downloads\kenney\impact-sounds";
        public const string MixerPath = AudioDir + "/Mixer/Main.mixer";
        public const string LibraryPath = Root + "/Config/Resources/SoundLibrary.asset";
        public const string KenneyName = "Kenney Impact Sounds (CC0)";
        public const string SynthName = "tools/audio-synth/synth.py (ours)";

        private class Spec
        {
            public SoundId Id;
            public string[] Clips;              // exact names, or prefixes ending in '*'
            public string[] Recorded = new string[0];   // a recording in SFX/Recorded whose name starts with one of these replaces the clips
            public AudioBus Bus = AudioBus.Sfx;
            public bool Spatial = true, Loop, Duck, Kenney;
            public float Volume = 1f, MinInterval = -1f, PitchJitter = 0.05f;
        }

        private static string[] K(string name, int from, int to)
        {
            var list = new List<string>();
            for (int i = from; i <= to; i++) { list.Add($"{name}_{i:000}"); }
            return list.ToArray();
        }

        private static Spec S(SoundId id, params string[] clips) => new Spec { Id = id, Clips = clips };
        private static Spec Kn(SoundId id, string name, int from, int to, float volume = 1f) => new Spec { Id = id, Clips = K(name, from, to), Kenney = true, Volume = volume, PitchJitter = 0.08f };
        private static Spec Flat(SoundId id, float minInterval, params string[] clips) => new Spec { Id = id, Clips = clips, Spatial = false, MinInterval = minInterval, PitchJitter = 0f };
        private static Spec Stinger(SoundId id, string clip) => new Spec { Id = id, Clips = new[] { clip }, Spatial = false, Duck = true, PitchJitter = 0f, MinInterval = 1f };
        private static Spec Looping(SoundId id, string clip, float volume = 1f, bool spatial = true, AudioBus bus = AudioBus.Sfx) =>
            new Spec { Id = id, Clips = new[] { clip }, Loop = true, Volume = volume, Spatial = spatial, Bus = bus, PitchJitter = 0f };
        private static Spec Voice(SoundId id, string mood) => new Spec { Id = id, Clips = new[] { mood + "_mumble_*" }, Bus = AudioBus.Voice, Duck = true, MinInterval = 2.5f, PitchJitter = 0.06f };

        private static Spec With(this Spec s, float minInterval = -1f, float volume = -1f, params string[] recorded)
        {
            if (minInterval >= 0f) { s.MinInterval = minInterval; }
            if (volume >= 0f) { s.Volume = volume; }
            if (recorded.Length > 0) { s.Recorded = recorded; }
            return s;
        }

        /// <summary>Every cue of the game: which clips, which bus, 2D or 3D. One row per <see cref="SoundId"/> (a test checks none is missing).</summary>
        private static List<Spec> Specs() => new List<Spec>
        {
            S(SoundId.GenPull, "gen_pull_*").With(0.25f),
            S(SoundId.GenStart, "gen_start").With(0.5f, -1f, "gen_start"),
            S(SoundId.GenStop, "gen_stop").With(0.5f, -1f, "gen_stop"),
            Looping(SoundId.GenLoop, "gen_loop", 0.9f).With(-1f, -1f, "gen_idle_loop", "gen_loop"),
            Looping(SoundId.GenRattleLoop, "gen_rattle_loop", 0.5f),
            S(SoundId.GenSputter, "gen_sputter_*").With(0.3f, -1f, "gen_sputter"),
            S(SoundId.GenOverheatWarning, "gen_overheat").With(1.6f, 0.7f),
            S(SoundId.GenOutOfFuel, "gen_stop").With(0.5f, -1f, "gen_stop"),
            Looping(SoundId.FuelPourLoop, "fuel_pour_loop", 0.8f),
            Kn(SoundId.TankCap, "impactTin_medium", 0, 1, 0.7f).With(0.5f),
            Kn(SoundId.ItemPickup, "impactGeneric_light", 0, 2, 0.6f),
            Kn(SoundId.CanDrop, "impactTin_medium", 2, 4, 0.9f),
            Kn(SoundId.WrenchDrop, "impactMetal_light", 0, 2, 0.9f),
            Kn(SoundId.BeltDrop, "impactSoft_medium", 0, 2, 0.8f),
            Kn(SoundId.PlugDrop, "impactGeneric_light", 3, 4, 0.7f),
            S(SoundId.PlugIn, "plug_in"),
            S(SoundId.PlugOut, "plug_out"),
            S(SoundId.PlugPopOut, "pop_out"),
            S(SoundId.CableSnap, "cable_snap_*"),
            S(SoundId.CableSizzle, "cable_sizzle_*").With(1f),
            S(SoundId.CableCreak, "cable_creak_*").With(0.5f, 0.8f),
            S(SoundId.CableMeltPop, "cable_pop"),
            S(SoundId.BreakdownCough, "gen_sputter_*").With(0.3f, -1f, "gen_sputter"),
            Kn(SoundId.WrenchClang, "impactMetal_heavy", 0, 4),
            Kn(SoundId.WrenchHit, "impactMetal_medium", 0, 4),
            S(SoundId.BreakdownFixed, "fixed_ding").With(0.3f, 0.8f),
            S(SoundId.BeltSqueal, "belt_squeal_0*").With(0.5f, 0.7f, "belt_squeal"),
            Kn(SoundId.BeltFit, "impactSoft_heavy", 0, 2),
            S(SoundId.BreakerBang, "breaker_bang").With(0.3f),
            S(SoundId.BreakerSpark, "spark_*"),
            S(SoundId.LeverUp, "breaker_click_01").With(-1f, -1f, "breaker_click"),
            S(SoundId.LeverDown, "breaker_click_02").With(-1f, -1f, "breaker_click"),
            Looping(SoundId.BreakerBuzzLoop, "breaker_buzz_loop", 0.5f),
            Looping(SoundId.BeltSquealLoop, "belt_squeal_loop", 0.35f).With(-1f, -1f, "belt_squeal_loop"),
            S(SoundId.BuildingPowered, "power_on").With(1.5f, 0.8f),
            S(SoundId.BuildingLostPower, "power_lost").With(1.5f, 0.8f),
            Flat(SoundId.Payment, 5f, "payment_*").With(-1f, 0.6f),
            Flat(SoundId.UpgradeBought, 0.2f, "upgrade_bought"),
            Flat(SoundId.CountdownBeep, 0.2f, "countdown_beep"),
            Flat(SoundId.CountdownGo, 0.5f, "countdown_go"),
            Stinger(SoundId.ShiftStartStinger, "shift_start_stinger"),
            Stinger(SoundId.ShiftEndStinger, "shift_end_stinger"),
            Stinger(SoundId.SummaryGood, "summary_good"),
            Stinger(SoundId.SummaryBad, "summary_bad"),
            Stinger(SoundId.EventStinger, "event_stinger"),
            Flat(SoundId.UiHover, 0.04f, "ui_hover").With(-1f, 0.5f),
            Flat(SoundId.UiClick, 0.04f, "ui_click").With(-1f, 0.7f),
            Flat(SoundId.UiBack, 0.04f, "ui_back").With(-1f, 0.7f),
            Flat(SoundId.MomentBlip, 0.2f, "moment_blip"),
            Kn(SoundId.FootstepConcrete, "footstep_concrete", 0, 4, 0.5f),
            Kn(SoundId.FootstepAsphalt, "footstep_concrete", 0, 4, 0.45f),
            Kn(SoundId.FootstepMetal, "impactPlate_light", 0, 2, 0.35f),
            Kn(SoundId.FootstepWood, "footstep_wood", 0, 4, 0.5f),
            Kn(SoundId.FootstepDirt, "footstep_grass", 0, 4, 0.5f),
            Kn(SoundId.Land, "impactSoft_heavy", 3, 4, 0.7f).With(0.2f),
            Kn(SoundId.Bump, "impactPunch_medium", 0, 2, 0.7f).With(0.4f),
            Looping(SoundId.AmbStreet, "amb_street", 1f, false, AudioBus.Ambience).With(-1f, -1f, "street_night_bed", "amb_street"),
            Looping(SoundId.AmbBlackout, "amb_blackout", 1f, false, AudioBus.Ambience).With(-1f, -1f, "amb_blackout"),
            Looping(SoundId.MusicCalm, "music_calm", 1f, false, AudioBus.Music),
            Looping(SoundId.MusicTense, "music_tense", 1f, false, AudioBus.Music),
            Voice(SoundId.VoiceGrumble, "grumble"),
            Voice(SoundId.VoiceShout, "shout"),
            Voice(SoundId.VoiceThanks, "thanks").With(6f),
            Voice(SoundId.VoicePayUp, "payup").With(4f),
            S(SoundId.FireIgnite, "fire_ignite").With(0.3f),
            Looping(SoundId.FireLoop, "fire_loop", 0.8f),
            Looping(SoundId.ExtinguisherLoop, "extinguisher_loop", 0.6f),
            S(SoundId.FuelSplash, "splash").With(0.3f),
            Flat(SoundId.FlashlightClick, 0.05f, "breaker_click_01").With(-1f, 0.6f, "breaker_click"),   // reuses the breaker click: no new audio file
            Flat(SoundId.FlashlightDying, 0.5f, "spark_*").With(-1f, 0.7f),                              // reuses the spark sounds
        };

        /// <summary>The folder of recorded voice lines of a cue (Audio/Voice/&lt;mood&gt;), or null for the other cues.</summary>
        public static string VoiceFolder(SoundId id)
        {
            switch (id)
            {
                case SoundId.VoiceGrumble: return AudioDir + "/Voice/grumble";
                case SoundId.VoiceShout: return AudioDir + "/Voice/shout";
                case SoundId.VoiceThanks: return AudioDir + "/Voice/thanks";
                case SoundId.VoicePayUp: return AudioDir + "/Voice/payup";
                default: return null;
            }
        }

        [MenuItem("Power Cut Crew/Setup/Build Audio")]
        public static void Run()
        {
            foreach (string dir in new[] { "SFX/Synth", "SFX/Kenney", "SFX/Recorded", "Music", "Ambience", "Mixer", "Cues", "Voice/Placeholder", "Voice/grumble", "Voice/shout", "Voice/thanks", "Voice/payup" })
            {
                Directory.CreateDirectory($"{AudioDir}/{dir}");
            }
            Directory.CreateDirectory($"{Root}/Config/Resources");
            List<Spec> specs = Specs();
            CopyKenney(specs);
            AssetDatabase.Refresh();
            ApplyImportSettings();

            AudioMixer mixer = BuildMixer(out AudioMixerGroup[] groups);
            string tuningPath = $"{Root}/Config/Resources/AudioTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<AudioTuning>(tuningPath) == null) { AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AudioTuning>(), tuningPath); }

            Dictionary<string, AudioClip> clips = AllClips();
            var entries = new List<SoundLibrary.Entry>();
            foreach (Spec spec in specs)
            {
                string path = $"{AudioDir}/Cues/{spec.Id}.asset";
                var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
                if (cue == null)
                {
                    cue = ScriptableObject.CreateInstance<SoundCue>();
                    AssetDatabase.CreateAsset(cue, path);
                }
                Fill(cue, spec, clips);
                EditorUtility.SetDirty(cue);
                entries.Add(new SoundLibrary.Entry { Id = spec.Id, Cue = cue });
                if (!cue.HasClips) { Debug.LogWarning($"[AudioSetup] cue {spec.Id} has no clips"); }
            }

            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Entries = entries.ToArray();
            library.Mixer = mixer;
            library.Groups = groups;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AudioSetup] {entries.Count} cues, mixer {(mixer != null ? "ok" : "MISSING")}, {clips.Count} clips on disk");
        }

        // ---------- clips ----------

        private static void CopyKenney(List<Spec> specs)
        {
            string source = Path.Combine(KenneySource, "Audio");
            if (!Directory.Exists(source)) { Debug.Log("[AudioSetup] the Kenney impact sounds are not in " + KenneySource + ": keeping what is in the project"); return; }
            foreach (Spec spec in specs.Where(s => s.Kenney))
            {
                foreach (string name in spec.Clips)
                {
                    string from = Path.Combine(source, name + ".ogg"), to = $"{KenneyDir}/{name}.ogg";
                    if (File.Exists(from) && !File.Exists(to)) { File.Copy(from, to); }
                }
            }
            string license = Path.Combine(KenneySource, "License.txt"), licenseTo = $"{KenneyDir}/License-Kenney-ImpactSounds.txt";
            if (File.Exists(license) && !File.Exists(licenseTo)) { File.Copy(license, licenseTo); }
        }

        private static Dictionary<string, AudioClip> AllClips()
        {
            var clips = new Dictionary<string, AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                clips[path] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            return clips;
        }

        private static List<AudioClip> Find(Dictionary<string, AudioClip> clips, string folder, string pattern)
        {
            bool prefix = pattern.EndsWith("*");
            string name = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            return clips.Where(kv => kv.Key.StartsWith(folder + "/") && (prefix ? Path.GetFileNameWithoutExtension(kv.Key).StartsWith(name) : Path.GetFileNameWithoutExtension(kv.Key) == name))
                .OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Value).ToList();
        }

        private static void Fill(SoundCue cue, Spec spec, Dictionary<string, AudioClip> clips)
        {
            var found = new List<AudioClip>();
            string source = spec.Kenney ? KenneyName : SynthName;
            bool placeholder = !spec.Kenney;

            // real recordings win over the placeholders: voice lines by mood folder, the rest by file-name prefix
            string voiceFolder = VoiceFolder(spec.Id);
            if (voiceFolder != null) { found = Find(clips, voiceFolder, "*"); }
            foreach (string recorded in spec.Recorded)
            {
                if (found.Count > 0) { break; }
                found = Find(clips, AudioDir + "/SFX/Recorded", recorded + "*");
            }
            if (found.Count > 0) { source = "recorded"; placeholder = false; }
            else
            {
                foreach (string pattern in spec.Clips) { found.AddRange(Find(clips, AudioDir, pattern)); }
            }

            cue.Clips = found.Distinct().ToArray();
            cue.Bus = spec.Bus;
            cue.Spatial = spec.Spatial;
            cue.Loop = spec.Loop;
            cue.DucksMusic = spec.Duck;
            cue.Volume = spec.Volume;
            cue.MinInterval = spec.MinInterval;
            cue.PitchJitter = spec.PitchJitter;
            cue.VolumeJitter = spec.Loop || !spec.Spatial ? 0f : 0.08f;
            cue.Source = source;
            cue.Placeholder = placeholder;
        }

        /// <summary>Short clips decompress on load; the long beds stay compressed in memory.</summary>
        private static void ApplyImportSettings()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) { continue; }
                bool bed = path.Contains("/Music/") || path.Contains("/Ambience/");
                bool loop = Path.GetFileNameWithoutExtension(path).EndsWith("_loop");
                var wanted = new AudioImporterSampleSettings
                {
                    loadType = bed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                    compressionFormat = bed ? AudioCompressionFormat.Vorbis : (loop ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM),
                    quality = 0.55f,
                    sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                    preloadAudioData = true,
                };
                AudioImporterSampleSettings now = importer.defaultSampleSettings;
                if (importer.forceToMono && now.loadType == wanted.loadType && now.compressionFormat == wanted.compressionFormat && Mathf.Approximately(now.quality, wanted.quality)) { continue; }
                importer.forceToMono = true;
                importer.defaultSampleSettings = wanted;
                importer.SaveAndReimport();
            }
        }

        // ---------- the mixer ----------

        private static readonly string[] BusNames = { "Master", "Music", "SFX", "Ambience", "Voice" };
        private static readonly string[] BusParams = { "MasterVol", AudioManager.MusicParam, AudioManager.SfxParam, AudioManager.AmbienceParam, AudioManager.VoiceParam };

        /// <summary>
        /// Unity has no public API to create a mixer asset, so this drives the editor's own AudioMixerController through reflection: Master with four child groups, each volume
        /// exposed under a fixed name. If Unity changes those internals this logs an error and the game still plays (the bus volumes are then applied on the sources).
        /// </summary>
        private static AudioMixer BuildMixer(out AudioMixerGroup[] groups)
        {
            groups = new AudioMixerGroup[BusNames.Length];
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            try
            {
                Assembly editor = typeof(AssetDatabase).Assembly;
                Type controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController", true);
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                if (mixer == null)
                {
                    object controller = controllerType.GetMethod("CreateMixerControllerAtPath", any).Invoke(null, new object[] { MixerPath });
                    object master = controllerType.GetProperty("masterGroup", any).GetValue(controller);
                    Type groupType = master.GetType();
                    Type pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
                    var made = new List<object> { master };
                    for (int i = 1; i < BusNames.Length; i++)
                    {
                        object group = controllerType.GetMethod("CreateNewGroup", any).Invoke(controller, new object[] { BusNames[i], false });
                        controllerType.GetMethod("AddChildToParent", any).Invoke(controller, new[] { group, master });
                        try { controllerType.GetMethod("AddGroupToCurrentView", any).Invoke(controller, new[] { group }); }
                        catch (TargetInvocationException) { }   // batch mode has no mixer view; the view only matters to the editor's mixer window
                        made.Add(group);
                    }
                    foreach (object group in made)
                    {
                        object guid = groupType.GetMethod("GetGUIDForVolume", any).Invoke(group, null);
                        object path = Activator.CreateInstance(pathType, any, null, new[] { group, guid }, null);
                        controllerType.GetMethod("AddExposedParameter", any).Invoke(controller, new[] { path });
                    }
                    // the exposed parameters come out as "MyExposedParam", "MyExposedParam 1", ...: give them our names, in the order they were added
                    PropertyInfo exposed = controllerType.GetProperty("exposedParameters", any);
                    var list = (Array)exposed.GetValue(controller);
                    FieldInfo nameField = list.GetType().GetElementType().GetField("name", any);
                    FieldInfo guidField = list.GetType().GetElementType().GetField("guid", any);
                    for (int i = 0; i < made.Count; i++)
                    {
                        object guid = groupType.GetMethod("GetGUIDForVolume", any).Invoke(made[i], null);
                        for (int k = 0; k < list.Length; k++)
                        {
                            object p = list.GetValue(k);
                            if (!guidField.GetValue(p).Equals(guid)) { continue; }
                            nameField.SetValue(p, BusParams[i]);
                            list.SetValue(p, k);
                        }
                    }
                    exposed.SetValue(controller, list);
                    EditorUtility.SetDirty((UnityEngine.Object)controller);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.ImportAsset(MixerPath);
                    mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
                }
                for (int i = 0; i < BusNames.Length; i++)
                {
                    AudioMixerGroup[] match = mixer.FindMatchingGroups(BusNames[i]);
                    groups[i] = match.FirstOrDefault(g => g.name == BusNames[i]);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[AudioSetup] could not build the audio mixer: " + (e.InnerException ?? e));
            }
            return mixer;
        }
    }
}
