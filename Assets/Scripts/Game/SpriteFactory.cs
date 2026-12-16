using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// Creates every visible object from a single generated 1x1 unit sprite, so the project needs
    /// no imported art and no hand authored prefabs or scene YAML.
    /// </summary>
    public static class SpriteFactory
    {
        static Sprite unit;

        public static Sprite Unit
        {
            get
            {
                if (unit == null)
                {
                    Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    texture.name = "M0_UnitTexture";
                    texture.filterMode = FilterMode.Point;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    Color32[] pixels = new Color32[16];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        pixels[i] = new Color32(255, 255, 255, 255);
                    }

                    texture.SetPixels32(pixels);
                    texture.Apply();

                    unit = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
                    unit.name = "M0_UnitQuad";
                }

                return unit;
            }
        }

        /// <summary>Quad whose local scale directly equals its world size in units.</summary>
        public static SpriteRenderer CreateQuad(Transform parent, string name, Vector2 size, Color color, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Unit;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            return sr;
        }

        public static void SetSize(SpriteRenderer sr, Vector2 size)
        {
            if (sr != null)
            {
                sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            }
        }

        /// <summary>Positions a quad between two world points, used for tracers.</summary>
        public static void SetSegment(SpriteRenderer sr, Vector2 a, Vector2 b, float thickness)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            sr.transform.position = new Vector3(a.x + delta.x * 0.5f, a.y + delta.y * 0.5f, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            sr.transform.localScale = new Vector3(Mathf.Max(0.001f, length), thickness, 1f);
        }
    }
}
