using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Tiny run progress store. Only two facts are persistent: stage 2 is unlocked once the player
    /// actually stands on its spawn, and the best stage 2 clear is kept for the boot menu.
    /// PlayerPrefs is deliberate, the project has no save system and adding one for two integers
    /// would be more code than the feature is worth.
    /// </summary>
    public static class ProgressStore
    {
        const string UnlockKey = "M4.progress.level2";
        const string BestTimeKey = "M4.progress.bestTime2";

        public static bool StageTwoUnlocked
        {
            get { return PlayerPrefs.GetInt(UnlockKey, 0) == 1; }
        }

        public static float BestStageTwoTime
        {
            get { return PlayerPrefs.GetFloat(BestTimeKey, 0f); }
        }

        /// <summary>Called the moment stage 2 starts, so a quit mid-stage still keeps the unlock.</summary>
        public static void UnlockStageTwo()
        {
            if (StageTwoUnlocked)
            {
                return;
            }

            PlayerPrefs.SetInt(UnlockKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Records a stage 2 clear; only a faster run overwrites the stored time.</summary>
        public static void RecordStageTwoClear(float seconds)
        {
            float best = BestStageTwoTime;
            if (best > 0f && best <= seconds)
            {
                return;
            }

            PlayerPrefs.SetFloat(BestTimeKey, seconds);
            PlayerPrefs.Save();
        }

        /// <summary>Debug/menu helper so a fresh install can be reset without deleting files by hand.</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(UnlockKey);
            PlayerPrefs.DeleteKey(BestTimeKey);
            PlayerPrefs.Save();
        }
    }
}
