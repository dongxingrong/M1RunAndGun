using UnityEngine;
using M0.Art;

namespace M0.Game
{
    /// <summary>
    /// Five parallax layers plus the FX pass, exactly the six factors from spec section 4:
    /// 0 / 0.18 / 0.42 / 1.0 (the gameplay layer) / 1.25 / FX 0.5.
    ///
    /// M8 makes the stack zone aware: every layer first asks ArtLibrary.Env(zone, layer) for the
    /// 640 x 360 PNG painted by Tools/gen_env_cover_art.py and falls back to the M2 procedural
    /// painter when the file is missing (or the quality switch is on Procedural). The gameplay
    /// layer (L3) is still built once per zone segment by LevelBuild.Backdrop, so platform and
    /// cover positions never depend on the parallax factor.
    ///
    /// x_screen = x_world - camX * factor, so a layer root is placed at camX * (1 - factor) +
    /// origin and every tile is a world space quad sharing one sprite.
    /// </summary>
    public sealed class ParallaxCity : MonoBehaviour
    {
        const float LayerShift = -42f; // env art is authored in design space (ground y = 318)

        sealed class Layer
        {
            public string Name;
            public Transform Root;
            public Transform[] Tiles;
            public SpriteRenderer[] Renders;
            public float Factor;
            public float Origin;
            public float ProcWidth;
            public int Order;
            public System.Func<float, float, Sprite> Paint;
            public Sprite ProcSprite;
        }

        Layer[] layers;
        Layer fxLayer;
        Transform fxRoot;
        Transform rainRoot;
        Transform fog;
        float rainScroll;
        Layer rainLayer;
        string zoneKey = "";

        /// <summary>Last name handed to SetZone; the per-frame caller passes the same string.</summary>
        string lastName = "";

        public string CurrentZone { get { return zoneKey; } }

        public void Build(Transform parent, float camMinX, float camMaxX)
        {
            layers = new[]
            {
                CreateLayer(parent, "sky", ArtSpec.ParallaxSky, -1000, 680f, camMinX, camMaxX, ArtDraw.Sky),
                CreateLayer(parent, "far", ArtSpec.ParallaxFar, -950, 1024f, camMinX, camMaxX, ArtDraw.City),
                CreateLayer(parent, "mid", ArtSpec.ParallaxMid, -900, 1024f, camMinX, camMaxX, ArtDraw.Facade),
                CreateLayer(parent, "fore", ArtSpec.ParallaxFore, 4000, 640f, camMinX, camMaxX, ArtDraw.Foreground)
            };

            fxLayer = CreateLayer(parent, "fx", ArtSpec.ParallaxFx, 2600, 640f, camMinX, camMaxX,
                (w, origin) => ArtDraw.Rain(w));
            fxRoot = fxLayer.Root;

            fog = SpriteFactory.CreateQuad(parent, "FX_Fog", new Vector2(ArtSpec.CanvasW + 40f, ArtSpec.CanvasH + 40f),
                new Color(ArtSpec.Lamp.r, ArtSpec.Lamp.g, ArtSpec.Lamp.b, 0.06f), -860).transform;

            BuildRain(parent, camMinX, camMaxX);
            SetZone("alley");
        }

        Layer CreateLayer(Transform parent, string name, float factor, int order, float procWidth,
            float camMinX, float camMaxX, System.Func<float, float, Sprite> paint)
        {
            float origin = camMinX * factor - 340f;
            float end = camMaxX * factor + 340f;
            float span = Mathf.Max(ArtSpec.CanvasW, end - origin);
            int copies = Mathf.CeilToInt(span / 640f) + 2;

            GameObject root = new GameObject("L_" + name);
            root.transform.SetParent(parent, false);

            Layer layer = new Layer();
            layer.Name = name;
            layer.Root = root.transform;
            layer.Factor = factor;
            layer.Origin = origin;
            layer.ProcWidth = procWidth;
            layer.Order = order;
            layer.Paint = paint;
            layer.Tiles = new Transform[copies];
            layer.Renders = new SpriteRenderer[copies];

            for (int i = 0; i < copies; i++)
            {
                GameObject view = new GameObject("Tile" + i);
                view.transform.SetParent(root.transform, false);
                SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
                sr.sortingOrder = order;
                layer.Tiles[i] = view.transform;
                layer.Renders[i] = sr;
            }

            return layer;
        }

        /// <summary>
        /// Swaps every parallax layer to one zone set; procedural when a PNG is missing. GameRoot
        /// calls this every frame with the same name, so the equal-name early out keeps the zone
        /// lookup off the per-frame allocation path (M12 GC audit).
        /// </summary>
        public void SetZone(string zoneName)
        {
            if (zoneName == lastName)
            {
                return;
            }

            lastName = zoneName;
            string key = ArtDraw.EnvKeyOfName(zoneName);
            if (key == zoneKey)
            {
                return;
            }

            zoneKey = key;
            for (int i = 0; i < layers.Length; i++)
            {
                ApplyLayer(layers[i]);
            }

            bool fxEnv = ApplyLayer(fxLayer);
            if (fxRoot != null)
            {
                fxRoot.gameObject.SetActive(fxEnv);
            }

            if (rainRoot != null)
            {
                rainRoot.gameObject.SetActive(!fxEnv);
            }

            if (fog != null)
            {
                fog.gameObject.SetActive(!fxEnv);
            }
        }

        bool ApplyLayer(Layer layer)
        {
            Sprite env = ArtLibrary.Env(zoneKey, layer.Name);
            if (env != null)
            {
                Layout(layer, env, ArtSpec.CanvasW, LayerShift);
                return true;
            }

            if (layer.ProcSprite == null)
            {
                layer.ProcSprite = layer.Paint(layer.ProcWidth, 0f);
            }

            Layout(layer, layer.ProcSprite, layer.ProcWidth, 0f);
            return false;
        }

        void Layout(Layer layer, Sprite sprite, float tileWidth, float y)
        {
            for (int i = 0; i < layer.Tiles.Length; i++)
            {
                layer.Tiles[i].localPosition = new Vector3(i * tileWidth, y, 0f);
                layer.Renders[i].sprite = sprite;
            }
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

            rainLayer = new Layer();
            rainLayer.Factor = factor;
            rainLayer.Origin = origin;
        }

        public void UpdateLayers(float camX, float camY, float dt)
        {
            if (layers != null)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    Vector3 p = layers[i].Root.localPosition;
                    p.x = camX * (1f - layers[i].Factor) + layers[i].Origin;
                    p.y = 0f;
                    layers[i].Root.localPosition = p;
                }
            }

            if (fxLayer != null)
            {
                Vector3 p = fxLayer.Root.localPosition;
                p.x = camX * (1f - fxLayer.Factor) + fxLayer.Origin;
                p.y = 0f;
                fxLayer.Root.localPosition = p;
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
