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
            ReportMissingScripts();

            if (UnityEngine.Object.FindObjectOfType<GameRoot>() != null)
            {
                return;
            }

            GameObject go = new GameObject("M5_Game");
            go.AddComponent<GameRoot>();
        }

        /// <summary>
        /// Unity prints "The referenced script on this Behaviour ... is missing!" with a null owning
        /// object name, which says nothing about which scene object is broken. Walk the scene once
        /// and log a line per object that still carries an empty component slot.
        /// </summary>
        static void ReportMissingScripts()
        {
            GameObject[] objects = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
            int broken = 0;
            for (int i = 0; i < objects.Length; i++)
            {
                GameObject go = objects[i];
                Component[] components = go.GetComponents<Component>();
                for (int k = 0; k < components.Length; k++)
                {
                    if (components[k] != null)
                    {
                        continue;
                    }

                    broken++;
                    Debug.LogWarning("[M12] missing script on scene object '" + go.name
                                     + "' (path " + Path(go.transform) + ")");
                    break;
                }
            }

            Debug.Log("[M12] scene scan: " + objects.Length + " objects, " + broken + " with a missing script");
        }

        static string Path(Transform t)
        {
            string path = t.name;
            Transform parent = t.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }
    }
}
