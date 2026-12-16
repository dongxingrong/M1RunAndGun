using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Tiny run progress store. Three facts are persistent: how far the campaign is unlocked, the
    /// best clear time of each stage and whether the ending has been seen. PlayerPrefs is deliberate,
    /// the project has no save system and adding one for a handful of numbers would be more code
    /// than the feature is worth.
    /// </summary>
    public static class ProgressStore
    {
        const string StageTwoKey = "M5.progress.level2";
        const string StageThreeKey = "M5.progress.level3";
        const string EndingKey = "M5.progress.ending";
        const string BestTimePrefix = "M5.progress.bestTime";

        /// <summary>Pre-built best time keys; BuildTime runs inside IMGUI, so no per-call concat.</summary>
        static readonly string[] BestTimeKeys =
        {
            BestTimePrefix + "0",
            BestTimePrefix + "1",
            BestTimePrefix + "2",
            BestTimePrefix + "3"
        };

        static string BestTimeKey(int level)
        {
            return BestTimeKeys[Mathf.Clamp(level, 1, 3)];
        }

        public static bool StageTwoUnlocked
        {
            get { return PlayerPrefs.GetInt(StageTwoKey, 0) == 1; }
        }

        public static bool StageThreeUnlocked
        {
            get { return PlayerPrefs.GetInt(StageThreeKey, 0) == 1; }
        }

        public static bool CampaignComplete
        {
            get { return PlayerPrefs.GetInt(EndingKey, 0) == 1; }
        }

        public static bool IsUnlocked(int level)
        {
            if (level <= 1)
            {
                return true;
            }

            return level == 2 ? StageTwoUnlocked : StageThreeUnlocked;
        }

        /// <summary>Best clear in seconds, or zero when the stage has never been finished.</summary>
        public static float BestTime(int level)
        {
            return PlayerPrefs.GetFloat(BestTimeKey(level), 0f);
        }

        /// <summary>Called the moment a stage starts, so a quit mid-stage still keeps the unlock.</summary>
        public static void Unlock(int level)
        {
            if (level <= 1 || IsUnlocked(level))
            {
                return;
            }

            PlayerPrefs.SetInt(level == 2 ? StageTwoKey : StageThreeKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Records a clear; only a faster run overwrites the stored time.</summary>
        public static void RecordClear(int level, float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            string key = BestTimeKey(level);
            float best = PlayerPrefs.GetFloat(key, 0f);
            if (best > 0f && best <= seconds)
            {
                return;
            }

            PlayerPrefs.SetFloat(key, seconds);
            PlayerPrefs.Save();
        }

        /// <summary>Ending roll: every stage stays open and the campaign flag feeds the boot menu.</summary>
        public static void CompleteCampaign()
        {
            PlayerPrefs.SetInt(StageTwoKey, 1);
            PlayerPrefs.SetInt(StageThreeKey, 1);
            PlayerPrefs.SetInt(EndingKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Debug/menu helper so a fresh install can be reset without deleting files by hand.</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(StageTwoKey);
            PlayerPrefs.DeleteKey(StageThreeKey);
            PlayerPrefs.DeleteKey(EndingKey);
            for (int level = 1; level <= 3; level++)
            {
                PlayerPrefs.DeleteKey(BestTimeKey(level));
            }

            PlayerPrefs.Save();
        }
    }
}
