using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Fallback entry point so the build also runs from any scene, including an empty one.
    /// The generated M5_Boot scene already contains a GameRoot, in that case this does nothing.
    /// </summary>
    public static class M5Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureBoot()
        {
            if (UnityEngine.Object.FindObjectOfType<GameRoot>() != null)
            {
                return;
            }

            GameObject go = new GameObject("M5_Game");
            go.AddComponent<GameRoot>();
        }
    }
}
