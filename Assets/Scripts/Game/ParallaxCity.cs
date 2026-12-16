using UnityEngine;
using M0.Art;

namespace M0.Game
{
    /// <summary>
    /// Five parallax layers plus the FX pass, exactly the six factors from spec section 4:
    /// 0 / 0.18 / 0.42 / 1.0 (the gameplay layer) / 1.25 / FX 0.5.
    ///
    /// M2 runs a 5100 u room, so every long layer is a repeating tile instead of one huge texture.
    /// All copies of a layer share one sprite, which keeps the whole backdrop well inside a sane
    /// texture budget while the factor formula stays identical:
    /// x_screen = x_world - camX * factor.
    /// </summary>
    public sealed class ParallaxCity : MonoBehaviour
    {
        struct Layer
        {
            public Transform Transform;
            public float Factor;
            public float Origin;
        }

        Layer[] layers;
        Transform rainRoot;
        Transform fog;
        float rainScroll;
        Layer rainLayer;

        public void Build(Transform parent, float camMinX, float camMaxX)
        {
            layers = new[]
            {
                BuildTiled(parent, "L0_Sky", ArtSpec.ParallaxSky, -1000, 680f, camMinX, camMaxX, ArtDraw.Sky),
                BuildTiled(parent, "L1_Far", ArtSpec.ParallaxFar, -950, 1024f, camMinX, camMaxX, ArtDraw.City),
                BuildTiled(parent, "L2_Mid", ArtSpec.ParallaxMid, -900, 1024f, camMinX, camMaxX, ArtDraw.Facade),
                BuildTiled(parent, "L4_Fore", ArtSpec.ParallaxFore, 4000, 640f, camMinX, camMaxX, ArtDraw.Foreground)
            };

            fog = SpriteFactory.CreateQuad(parent, "FX_Fog", new Vector2(ArtSpec.CanvasW + 40f, ArtSpec.CanvasH + 40f),
                new Color(ArtSpec.Lamp.r, ArtSpec.Lamp.g, ArtSpec.Lamp.b, 0.06f), -860).transform;

            BuildRain(parent, camMinX, camMaxX);
        }

        Layer BuildTiled(Transform parent, string name, float factor, int order, float tileWidth,
            float camMinX, float camMaxX, System.Func<float, float, Sprite> paint)
        {
            // screenX = p - camX * factor + CanvasW / 2, so the content has to cover both camera
            // extremes: p in [camMin * f - 340, camMax * f + 340].
            float origin = camMinX * factor - 340f;
            float end = camMaxX * factor + 340f;
            float span = Mathf.Max(ArtSpec.CanvasW, end - origin);
            int copies = Mathf.CeilToInt(span / tileWidth) + 1;

            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);

            Sprite tile = paint(tileWidth, 0f);
            for (int i = 0; i < copies; i++)
            {
                GameObject view = new GameObject("Tile" + i);
                view.transform.SetParent(root.transform, false);
                view.transform.localPosition = new Vector3(i * tileWidth, 0f, 0f);
                SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
                sr.sprite = tile;
                sr.sortingOrder = order;
            }

            Layer layer = new Layer();
            layer.Transform = root.transform;
            layer.Factor = factor;
            layer.Origin = origin;
            return layer;
        }

        void BuildRain(Transform parent, float camMinX, float camMaxX)
        {
            float factor = ArtSpec.ParallaxFx;
            float origin = camMinX * factor - 340f;
            float end = camMaxX * factor + 340f;
            float span = Mathf.Max(ArtSpec.CanvasW, end - origin);
            const float tileWidth = 640f;
            int copies = Mathf.CeilToInt(span / tileWidth) + 1;

            GameObject root = new GameObject("FX_Rain");
            root.transform.SetParent(parent, false);
            rainRoot = root.transform;

            Sprite sprite = ArtDraw.Rain(tileWidth);
            for (int i = 0; i < copies; i++)
            {
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    GameObject view = new GameObject("Rain" + i + "_" + sheet);
                    view.transform.SetParent(root.transform, false);
                    view.transform.localPosition = new Vector3(i * tileWidth, sheet * ArtDraw.LayerH, 0f);
                    SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.sortingOrder = 3000;
                }
            }

            Layer layer = new Layer();
            layer.Transform = root.transform;
            layer.Factor = factor;
            layer.Origin = origin;
            rainLayer = layer;
        }

        public void UpdateLayers(float camX, float camY, float dt)
        {
            if (layers != null)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    Vector3 p = layers[i].Transform.localPosition;
                    p.x = camX * (1f - layers[i].Factor) + layers[i].Origin;
                    layers[i].Transform.localPosition = p;
                }
            }

            if (fog != null)
            {
                fog.localPosition = new Vector3(camX, camY, 0f);
            }

            if (rainRoot != null)
            {
                rainScroll = Mathf.Repeat(rainScroll + 150f * dt, ArtDraw.LayerH);
                rainRoot.localPosition = new Vector3(
                    camX * (1f - rainLayer.Factor) + rainLayer.Origin,
                    -rainScroll,
                    0f);
            }
        }
    }
}
