using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Player facing options, M10. Everything lives in PlayerPrefs so the settings page can write
    /// and the next boot reads the same values. Audio is stored as three linear 0..1 gains (master,
    /// music, sfx) and combined by AudioDirector; display stores fullscreen plus one of the five
    /// fixed resolutions, and Screen.SetResolution is the only side effect.
    /// </summary>
    public static class GameSettings
    {
        const string MasterKey = "M10.audio.master";
        const string MusicKey = "M10.audio.music";
        const string SfxKey = "M10.audio.sfx";
        const string FullscreenKey = "M10.display.fullscreen";
        const string WidthKey = "M10.display.width";
        const string HeightKey = "M10.display.height";

        public const float DefaultMaster = 0.80f;
        public const float DefaultMusic = 0.70f;
        public const float DefaultSfx = 0.90f;

        static readonly int[] Widths = { 1280, 1366, 1600, 1920, 2560 };
        static readonly int[] Heights = { 720, 768, 900, 1080, 1440 };
        static readonly string[] Labels =
        {
            "1280 x 720",
            "1366 x 768",
            "1600 x 900",
            "1920 x 1080",
            "2560 x 1440"
        };

        public static int ResolutionCount
        {
            get { return Widths.Length; }
        }

        public static float Master
        {
            get { return Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, DefaultMaster)); }
            set { SetFloat(MasterKey, value); }
        }

        public static float Music
        {
            get { return Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusic)); }
            set { SetFloat(MusicKey, value); }
        }

        public static float Sfx
        {
            get { return Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultSfx)); }
            set { SetFloat(SfxKey, value); }
        }

        public static bool Fullscreen
        {
            get { return PlayerPrefs.GetInt(FullscreenKey, 0) == 1; }
            set
            {
                PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Index into the fixed resolution table; unknown stored sizes fall back to 1280 x 720.</summary>
        public static int ResolutionIndex
        {
            get
            {
                int width = PlayerPrefs.GetInt(WidthKey, Widths[0]);
                int height = PlayerPrefs.GetInt(HeightKey, Heights[0]);
                for (int i = 0; i < Widths.Length; i++)
                {
                    if (Widths[i] == width && Heights[i] == height)
                    {
                        return i;
                    }
                }

                return 0;
            }
            set
            {
                int index = Mathf.Clamp(value, 0, Widths.Length - 1);
                PlayerPrefs.SetInt(WidthKey, Widths[index]);
                PlayerPrefs.SetInt(HeightKey, Heights[index]);
                PlayerPrefs.Save();
            }
        }

        public static string ResolutionLabel
        {
            get { return Labels[ResolutionIndex]; }
        }

        public static int MasterPercent
        {
            get { return Mathf.RoundToInt(Master * 100f); }
        }

        public static int MusicPercent
        {
            get { return Mathf.RoundToInt(Music * 100f); }
        }

        public static int SfxPercent
        {
            get { return Mathf.RoundToInt(Sfx * 100f); }
        }

        static void SetFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            PlayerPrefs.Save();
        }

        /// <summary>Applies the stored fullscreen / resolution pair through Screen.SetResolution.</summary>
        public static void ApplyDisplay()
        {
            int index = ResolutionIndex;
            Screen.SetResolution(
                Widths[index],
                Heights[index],
                Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        /// <summary>
        /// Boot hook: only overrides the Player Settings window when a previous run saved a choice,
        /// so a fresh checkout still opens at the project default of 1280 x 720 windowed.
        /// </summary>
        public static void ApplyOnBoot()
        {
            if (PlayerPrefs.HasKey(WidthKey) || PlayerPrefs.HasKey(FullscreenKey))
            {
                ApplyDisplay();
            }
        }

        public static void SetAudio(float master, float music, float sfx)
        {
            Master = master;
            Music = music;
            Sfx = sfx;
        }

        public static void ResetAudio()
        {
            Master = DefaultMaster;
            Music = DefaultMusic;
            Sfx = DefaultSfx;
        }

        public static void ResetDisplay()
        {
            Fullscreen = false;
            ResolutionIndex = 0;
            ApplyDisplay();
        }
    }
}
