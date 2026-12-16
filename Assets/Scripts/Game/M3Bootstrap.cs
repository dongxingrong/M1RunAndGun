using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Fallback entry point so the slice also runs from any scene, including an empty one.
    /// The generated M3_Boot scene already contains a GameRoot, in that case this does nothing.
    /// </summary>
    public static class M3Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureBoot()
        {
            if (UnityEngine.Object.FindObjectOfType<GameRoot>() != null)
            {
                return;
            }

            GameObject go = new GameObject("M3_Game");
            go.AddComponent<GameRoot>();
        }
    }
}
