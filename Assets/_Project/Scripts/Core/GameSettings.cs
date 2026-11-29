using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>
    /// The player's settings, kept in PlayerPrefs. Volumes and sensitivity are whole steps (0..10 and 1..10) so every screen can show them as one plain number. Reading always goes to
    /// PlayerPrefs, so there is nothing to keep in sync; <see cref="Apply"/> pushes the values into Unity (audio, vsync, screen).
    /// </summary>
    public static class GameSettings
    {
        public const int MaxVolume = 10;
        public const int MaxSensitivity = 10;
        private const string Prefix = "pcc.";

        public static int MasterVolume { get => Get("master", 10, 0, MaxVolume); set => Set("master", value, 0, MaxVolume); }
        public static int MusicVolume { get => Get("music", 8, 0, MaxVolume); set => Set("music", value, 0, MaxVolume); }
        public static int SfxVolume { get => Get("sfx", 10, 0, MaxVolume); set => Set("sfx", value, 0, MaxVolume); }

        /// <summary>1..10, 5 is the tuned look speed.</summary>
        public static int Sensitivity { get => Get("sens", 5, 1, MaxSensitivity); set => Set("sens", value, 1, MaxSensitivity); }
        public static float SensitivityScale => Sensitivity / 5f;

        public static bool InvertY { get => Get("invy", 0, 0, 1) == 1; set => Set("invy", value ? 1 : 0, 0, 1); }
        public static bool Fullscreen { get => Get("full", 1, 0, 1) == 1; set => Set("full", value ? 1 : 0, 0, 1); }
        public static bool VSync { get => Get("vsync", 0, 0, 1) == 1; set => Set("vsync", value ? 1 : 0, 0, 1); }

        /// <summary>Menus hold still: no logo animation, no camera moves, cuts instead of camera blends (Prompt 12).</summary>
        public static bool ReduceMotion { get => Get("still", 0, 0, 1) == 1; set => Set("still", value ? 1 : 0, 0, 1); }

        /// <summary>The first-shift tutorial was played (or skipped). "Replay tutorial" in How to Play sets it back.</summary>
        public static bool TutorialSeen { get => Get("tutseen", 0, 0, 1) == 1; set => Set("tutseen", value ? 1 : 0, 0, 1); }

        /// <summary>The contextual tips that were shown, one bit each (see Shift.TutorialTip).</summary>
        public static int TutorialTipsSeen { get => Get("tuttips", 0, 0, 255); set => Set("tuttips", value, 0, 255); }

        /// <summary>Saved screen size; 0 when the player never chose one (the window keeps what Unity picked).</summary>
        public static int ResolutionWidth { get => Get("resw", 0, 0, 16384); set => Set("resw", value, 0, 16384); }
        public static int ResolutionHeight { get => Get("resh", 0, 0, 16384); set => Set("resh", value, 0, 16384); }

        /// <summary>"en" or "ar"; empty when the player never chose one.</summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(Prefix + "lang", "");
            set { PlayerPrefs.SetString(Prefix + "lang", value ?? ""); PlayerPrefs.Save(); }
        }

        /// <summary>Raised after every <see cref="Apply"/>: the audio mixer reads the music and effects volumes here.</summary>
        public static event System.Action Applied;

        /// <summary>Push the saved values into Unity. Does nothing to the screen in batch mode (bot runs).</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterVolume / (float)MaxVolume;
            Applied?.Invoke();
            if (Application.isBatchMode) { return; }
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (ResolutionWidth > 0 && ResolutionHeight > 0) { Screen.SetResolution(ResolutionWidth, ResolutionHeight, mode); }
            else { Screen.fullScreenMode = mode; }
        }

        public static void ResetAll()
        {
            foreach (string key in new[] { "master", "music", "sfx", "sens", "invy", "full", "vsync", "resw", "resh", "lang", "still", "tutseen", "tuttips" }) { PlayerPrefs.DeleteKey(Prefix + key); }
            PlayerPrefs.Save();
        }

        private static int Get(string key, int fallback, int min, int max) => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + key, fallback), min, max);

        private static void Set(string key, int value, int min, int max)
        {
            PlayerPrefs.SetInt(Prefix + key, Mathf.Clamp(value, min, max));
            PlayerPrefs.Save();
        }
    }
}
