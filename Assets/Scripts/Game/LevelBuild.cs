using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Geometry helpers shared by both stages: solid boxes, one way platforms, static crates,
    /// destructible props, checkpoints and the zone backdrop quads. Keeping them in one place means
    /// stage 2 is authored with exactly the same 64 u scale and collision rules as stage 1.
    /// </summary>
    public static class LevelBuild
    {
        public static void Backdrop(Transform root, string name, float x0, float width, ArtDraw.BackdropZone zone)
        {
            // L3 zone wall: prefer the 640 x 360 env layer, tile it across the segment, fall back
            // to the procedurally painted full width wall (M2 look) when the PNG is absent.
            int order = -840 + ZoneOrder(zone);
            Sprite tile = ArtLibrary.Env(ArtDraw.EnvKey(zone), "play");
            if (tile != null)
            {
                int count = Mathf.Max(1, Mathf.CeilToInt(width / 640f));
                for (int i = 0; i < count; i++)
                {
                    GameObject part = new GameObject(name + "_" + i);
                    part.transform.SetParent(root, false);
                    part.transform.position = new Vector3(x0 + i * 640f, -42f, 0f);
                    SpriteRenderer sr = part.AddComponent<SpriteRenderer>();
                    sr.sprite = tile;
                    sr.sortingOrder = order;
                }

                return;
            }

            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x0, 0f, 0f);
            SpriteRenderer legacy = go.AddComponent<SpriteRenderer>();
            legacy.sprite = ArtDraw.ZoneBack(zone, width);
            legacy.sortingOrder = order;
        }

        /// <summary>Draw order of the zone walls: later segments sit above the overflow of earlier ones.</summary>
        static int ZoneOrder(ArtDraw.BackdropZone zone)
        {
            switch (zone)
            {
                case ArtDraw.BackdropZone.Alley:
                    return 0;
                case ArtDraw.BackdropZone.Street:
                    return 1;
                case ArtDraw.BackdropZone.Bar:
                    return 2;
                case ArtDraw.BackdropZone.Plaza:
                    return 3;
                case ArtDraw.BackdropZone.Docks:
                    return 4;
                case ArtDraw.BackdropZone.Warehouse:
                    return 5;
                case ArtDraw.BackdropZone.Loading:
                    return 6;
                case ArtDraw.BackdropZone.Paramount:
                    return 7;
                case ArtDraw.BackdropZone.Backstage:
                    return 8;
                default:
                    return 9;
            }
        }

        public static void Box(Transform root, string name, float cx, float cy, float w, float h, Sprite visual)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(cx, cy, 0f);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, h);

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.Solid;

            if (visual != null)
            {
                GameObject view = new GameObject("Art");
                view.transform.SetParent(go.transform, false);
                view.transform.localPosition = new Vector3(-w * 0.5f, -h * 0.5f, 0f);
                SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
                sr.sprite = visual;
                sr.sortingOrder = 1;
            }
        }

        public static void OneWay(Transform root, string name, float cx, float topY, float w)
        {
            const float thickness = 12f;
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(cx, topY - thickness * 0.5f, 0f);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, thickness);

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.OneWay;

            GameObject view = new GameObject("Art");
            view.transform.SetParent(go.transform, false);
            view.transform.localPosition = new Vector3(-w * 0.5f, -thickness * 0.5f, 0f);
            SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
            sr.sprite = ArtDraw.Platform(w, thickness);
            sr.sortingOrder = 4;
        }

        public static void Crate(Transform root, string name, float cx, float cy, float w, float h)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(cx, cy, 0f);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, h);

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.Solid;

            GameObject view = new GameObject("Art");
            view.transform.SetParent(go.transform, false);
            view.transform.localPosition = new Vector3(-w * 0.5f, -h * 0.5f, 0f);
            SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
            sr.sprite = ArtDraw.Crate(w, h);
            sr.sortingOrder = 6;
        }

        /// <summary>Stone column silhouette, used for the ballroom pillars and the lobby posts.</summary>
        public static void Stone(Transform root, string name, float cx, float cy, float w, float h)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(cx, cy, 0f);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, h);

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.Solid;

            GameObject view = new GameObject("Art");
            view.transform.SetParent(go.transform, false);
            view.transform.localPosition = new Vector3(-w * 0.5f, -h * 0.5f, 0f);
            SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
            sr.sprite = ArtDraw.StoneBlock(w, h);
            sr.sortingOrder = 6;
        }

        /// <summary>Container silhouette: metal body, corrugation and a stencil band.</summary>
        public static void Container(Transform root, string name, float cx, float cy, float w, float h)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(cx, cy, 0f);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(w, h);

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.Solid;

            GameObject view = new GameObject("Art");
            view.transform.SetParent(go.transform, false);
            view.transform.localPosition = new Vector3(-w * 0.5f, -h * 0.5f, 0f);
            SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
            sr.sprite = ArtDraw.Container(w, h);
            sr.sortingOrder = 6;
        }

        public static void AddProp(Transform root, SimWorld world, List<PropView> views, PropTier tier,
            PropShape shape, float x, float y, float w, float h)
        {
            SimProp prop = new SimProp(tier, shape, new Vector2(x, y), new Vector2(w, h));
            world.Props.Add(prop);
            views.Add(PropView.Create(root, prop));
        }

        public static void CheckpointPad(Transform root, float x, bool spawn)
        {
            GameObject mark = new GameObject("Checkpoint");
            mark.transform.SetParent(root, false);
            mark.transform.position = new Vector3(x, 1f, 0f);

            SpriteRenderer pad = mark.AddComponent<SpriteRenderer>();
            pad.sprite = ArtDraw.Disc();
            pad.color = spawn ? ArtSpec.Crimson : ArtSpec.Gold;
            pad.sortingOrder = 2;
            mark.transform.localScale = new Vector3(38f, 5f, 1f);

            GameObject pole = new GameObject("Pole");
            pole.transform.SetParent(root, false);
            pole.transform.position = new Vector3(x + 20f, 26f, 0f);
            SpriteRenderer poleSr = pole.AddComponent<SpriteRenderer>();
            poleSr.sprite = ArtDraw.Disc();
            poleSr.color = ArtSpec.Ink;
            poleSr.sortingOrder = 3;
            pole.transform.localScale = new Vector3(3f, 52f, 1f);

            GameObject flag = new GameObject("Flag");
            flag.transform.SetParent(root, false);
            flag.transform.position = new Vector3(x + 34f, 44f, 0f);
            SpriteRenderer flagSr = flag.AddComponent<SpriteRenderer>();
            flagSr.sprite = ArtDraw.Disc();
            flagSr.color = spawn ? ArtSpec.Crimson : ArtSpec.Gold;
            flagSr.sortingOrder = 4;
            flag.transform.localScale = new Vector3(26f, 14f, 1f);
        }

        public static void LightPool(Transform root, float x)
        {
            GameObject go = new GameObject("LightPool");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x, 13f, 0f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtDraw.LightPool();
            sr.sortingOrder = 3;
        }
    }
}
