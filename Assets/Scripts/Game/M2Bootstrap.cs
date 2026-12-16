using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Fallback entry point so the slice also runs from any scene, including an empty one.
    /// The generated M2_Boot scene already contains a GameRoot, in that case this does nothing.
    /// </summary>
    public static class M2Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureBoot()
        {
            if (UnityEngine.Object.FindObjectOfType<GameRoot>() != null)
            {
                return;
            }

            GameObject go = new GameObject("M2_Game");
            go.AddComponent<GameRoot>();
        }
    }
}
