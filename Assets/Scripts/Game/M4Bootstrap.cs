using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Fallback entry point so the build also runs from any scene, including an empty one.
    /// The generated M4_Boot scene already contains a GameRoot, in that case this does nothing.
    /// </summary>
    public static class M4Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureBoot()
        {
            if (UnityEngine.Object.FindObjectOfType<GameRoot>() != null)
            {
                return;
            }

            GameObject go = new GameObject("M4_Game");
            go.AddComponent<GameRoot>();
        }
    }
}
