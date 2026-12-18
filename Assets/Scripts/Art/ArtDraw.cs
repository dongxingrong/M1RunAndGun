using UnityEngine;

namespace M0.Art
{
    /// <summary>
    /// Runtime painter for everything the art direction draws procedurally: the five parallax
    /// layers, the wooden L3 platforms, blood decals and the flat icon discs. Textures are authored
    /// in world units (1 texture pixel = 1 u, PPU 1), which keeps the spec's 640x360 framing exact.
    /// </summary>
    public static class ArtDraw
    {
        public const float LayerH = 360f;

        static Sprite discSprite;
        static Sprite splatSprite;
        static Sprite poolSprite;
        static Sprite lightPoolSprite;
        static Sprite starSprite;

        // ------------------------------------------------------------ primitives

        /// <summary>1u hard edged white disc, used for blood drops, flashes and light pools.</summary>
        public static Sprite Disc()
        {
            if (discSprite == null)
            {
                Painter p = new Painter(64, 64);
                p.Disc(32f, 32f, 31.5f, Color.white);
                discSprite = p.ToSprite(new Vector2(0.5f, 0.5f), 64f, FilterMode.Point);
            }

            return discSprite;
        }

        /// <summary>Irregular splat decal baked in the two blood reds (spec 5.1 phase 2).</summary>
        public static Sprite Splat()
        {
            if (splatSprite != null)
            {
                return splatSprite;
            }

            Painter p = new Painter(64, 64);
            System.Random rng = new System.Random(4711);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = (float)rng.NextDouble() * 16f;
                float r = 5f + (float)rng.NextDouble() * 10f;
                p.Disc(32f + Mathf.Cos(a) * d, 32f + Mathf.Sin(a) * d, r, ArtSpec.Splat);
            }

            for (int i = 0; i < 14; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = 20f + (float)rng.NextDouble() * 8f;
                p.Disc(32f + Mathf.Cos(a) * d, 32f + Mathf.Sin(a) * d, 1.5f + (float)rng.NextDouble() * 2.5f, ArtSpec.Splat);
            }

            for (int i = 0; i < 4; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = (float)rng.NextDouble() * 12f;
                p.Disc(32f + Mathf.Cos(a) * d, 32f + Mathf.Sin(a) * d, 3f + (float)rng.NextDouble() * 4f, ArtSpec.BloodDk);
            }

            splatSprite = p.ToSprite(new Vector2(0.5f, 0.5f), 8f, FilterMode.Point);
            return splatSprite;
        }

        /// <summary>Blood pool: ellipse, one highlight sweep, dark rim (spec 5.1 phase 3).</summary>
        public static Sprite Pool()
        {
            if (poolSprite != null)
            {
                return poolSprite;
            }

            Painter p = new Painter(96, 48);
            p.Disc(48f, 24f, 23f, ArtSpec.BloodDk);
            p.Disc(48f, 24f, 21f, ArtSpec.Blood);
            p.Disc(38f, 27f, 7f, ArtSpec.BloodLt);
            p.Disc(60f, 20f, 4f, ArtSpec.BloodLt);
            poolSprite = p.ToSprite(new Vector2(0.5f, 0.5f), 8f, FilterMode.Point);
            return poolSprite;
        }

        /// <summary>Soft warm light pool painted onto the ground.</summary>
        public static Sprite LightPool()
        {
            if (lightPoolSprite != null)
            {
                return lightPoolSprite;
            }

            Painter p = new Painter(128, 48);
            for (int i = 10; i >= 1; i--)
            {
                Color c = ArtSpec.Lamp;
                c.a = 0.018f * i;
                p.Disc(64f, 24f, 40f * i / 10f + 4f, c);
            }

            lightPoolSprite = p.ToSprite(new Vector2(0.5f, 0.5f), 4f, FilterMode.Bilinear);
            return lightPoolSprite;
        }

        // ------------------------------------------------------------ gameplay layer

        /// <summary>Ground slab: brick body, wooden kerb, ink outline. Height is authored in u.</summary>
        public static Sprite Ground(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.BrickDk);

            // brick courses, alternating offsets
            int course = 12;
            for (float y = 6f; y < height - 8f; y += course)
            {
                p.Rect(0f, y, width, y + 0.9f, ArtSpec.Ink2);
                int offset = ((int)(y / course)) % 2 == 0 ? 0 : 14;
                for (float x = offset; x < width; x += 28f)
                {
                    p.Rect(x, y, x + 0.9f, y + course, ArtSpec.Ink2);
                }
            }

            // kerb: +20 % bright top edge, wood fascia under it
            p.Rect(0f, height - 5f, width, height, ArtSpec.WoodLt);
            p.Rect(0f, height - 9f, width, height - 5f, ArtSpec.Wood);
            p.Rect(0f, height - 9.9f, width, height - 9f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height - 1.5f, ArtSpec.Ink);

            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        /// <summary>One-way wooden platform with a bright walking surface.</summary>
        public static Sprite Platform(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.Wood);
            p.Rect(0f, height - 3f, width, height, ArtSpec.WoodLt);

            for (float x = 22f; x < width - 4f; x += 30f)
            {
                p.Rect(x, 2f, x + 1.4f, height - 3f, ArtSpec.Ink2);
            }

            p.Rect(0f, 0f, width, 2.4f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        /// <summary>Wooden crate cover: planks, brass corners, thick outer contour.</summary>
        public static Sprite Crate(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.Wood);
            p.Rect(0f, height - 4f, width, height, ArtSpec.WoodLt);

            p.Rect(0f, height * 0.5f - 1.4f, width, height * 0.5f, ArtSpec.Ink2);
            p.Rect(6f, 0f, 7.4f, height - 4f, ArtSpec.Ink2);
            p.Rect(width - 7.4f, 0f, width - 6f, height - 4f, ArtSpec.Ink2);

            p.Rect(3f, 3f, 11f, 11f, ArtSpec.Brass);
            p.Rect(width - 11f, 3f, width - 3f, 11f, ArtSpec.Brass);

            p.Rect(0f, 0f, width, 2.4f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        /// <summary>Shipping container silhouette used as stage 2 hard cover.</summary>
        public static Sprite Container(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.Iron);
            p.Rect(0f, height - 6f, width, height, Blend(ArtSpec.Iron, ArtSpec.Paper, 0.28f));

            // corrugated steel ribs
            for (float x = 6f; x < width - 6f; x += 9f)
            {
                p.Rect(x, 5f, x + 1.2f, height - 10f, ArtSpec.Ink2);
                p.Rect(x + 2f, 5f, x + 2.8f, height - 10f, Blend(ArtSpec.Iron, ArtSpec.Paper, 0.12f));
            }

            // brass corner castings
            p.Rect(0f, 0f, 9f, 9f, ArtSpec.Brass);
            p.Rect(width - 9f, 0f, width, 9f, ArtSpec.Brass);
            p.Rect(0f, height - 9f, 9f, height, ArtSpec.Brass);
            p.Rect(width - 9f, height - 9f, width, height, ArtSpec.Brass);

            // double door seam and hazard band
            p.Rect(width * 0.5f - 3.4f, 5f, width * 0.5f - 1.8f, height - 10f, ArtSpec.Ink2);
            p.Rect(width * 0.5f + 1.8f, 5f, width * 0.5f + 3.4f, height - 10f, ArtSpec.Ink2);
            p.Rect(10f, 12f, width - 10f, 19f, Blend(ArtSpec.Lantern, ArtSpec.Iron, 0.2f));

            p.Rect(0f, 0f, width, 2.4f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        // ------------------------------------------------------------ L0 sky

        public static Sprite Sky(float width, float originX)
        {
            int w = Mathf.RoundToInt(width);
            Painter p = new Painter(w, Mathf.RoundToInt(LayerH));
            p.Clear(ArtSpec.Sky0);
            p.Rect(0f, 0f, w, 68f, ArtSpec.Sky2);
            p.Rect(0f, 68f, w, 168f, ArtSpec.Sky1);
            p.Bands(0f, 68f, w, 6f, ArtSpec.Sky1, ArtSpec.Sky2);
            p.Bands(0f, 168f, w, 8f, ArtSpec.Sky1, ArtSpec.Sky0);

            // moon with the mandated 2.2u ink ring
            float mx = 128f - originX;
            float my = ArtSpec.WorldY(46f);
            p.Disc(mx, my, 24.2f, ArtSpec.Ink);
            p.Disc(mx, my, 22f, ArtSpec.Moon);
            p.Disc(mx - 7f, my + 5f, 12f, ArtSpec.Moon);

            // flat cloud strips, no gradients
            Color cloud = Blend(ArtSpec.Sky1, ArtSpec.Sky2, 0.35f);
            p.Capsule(60f - originX, ArtSpec.WorldY(48f), 210f - originX, ArtSpec.WorldY(48f), 9f, cloud);
            p.Capsule(320f - originX, ArtSpec.WorldY(18f), 470f - originX, ArtSpec.WorldY(18f), 7f, cloud);
            p.Capsule(520f - originX, ArtSpec.WorldY(78f), 620f - originX, ArtSpec.WorldY(78f), 6f, cloud);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        // ------------------------------------------------------------ L1 far city

        public static Sprite City(float width, float originX)
        {
            int w = Mathf.RoundToInt(width);
            Painter p = new Painter(w, Mathf.RoundToInt(LayerH));
            p.Clear(new Color(0f, 0f, 0f, 0f));

            System.Random rng = new System.Random(90210);
            float x = originX - 20f;
            float limit = originX + width;

            while (x < limit)
            {
                float bw = 38f + (float)rng.NextDouble() * 74f;
                float bh = 150f + (float)rng.NextDouble() * 100f;
                float tx = x - originX;

                p.Rect(tx, 0f, tx + bw, bh, ArtSpec.Far);
                p.Rect(tx, bh - 1.6f, tx + bw, bh, ArtSpec.Ink);

                // roof clutter: water tank, chimney, antenna
                int kind = rng.Next(3);
                if (kind == 0)
                {
                    p.Rect(tx + bw * 0.2f, bh, tx + bw * 0.2f + 14f, bh + 16f, ArtSpec.Far);
                    p.Rect(tx + bw * 0.2f, bh + 14.4f, tx + bw * 0.2f + 14f, bh + 16f, ArtSpec.Ink);
                }
                else if (kind == 1)
                {
                    p.Rect(tx + bw * 0.6f, bh, tx + bw * 0.6f + 8f, bh + 26f, ArtSpec.Far);
                    p.Rect(tx + bw * 0.6f, bh + 24.4f, tx + bw * 0.6f + 8f, bh + 26f, ArtSpec.Ink);
                }
                else
                {
                    p.Capsule(tx + bw * 0.5f, bh, tx + bw * 0.5f, bh + 34f, 1.2f, ArtSpec.Ink);
                }

                // warm windows at 50 %: flat blend, never pure emission
                Color lit = Blend(ArtSpec.Far, ArtSpec.Lamp, 0.5f);
                for (float wy = 18f; wy < bh - 18f; wy += 22f)
                {
                    for (float wx = tx + 8f; wx < tx + bw - 10f; wx += 16f)
                    {
                        if (rng.NextDouble() < 0.28)
                        {
                            p.Rect(wx, wy, wx + 6f, wy + 7f, lit);
                        }
                    }
                }

                x += bw + 3f + (float)rng.NextDouble() * 8f;
            }

            // clock tower landmark
            float cx = 300f - originX;
            p.Rect(cx, 0f, cx + 56f, 244f, ArtSpec.Far);
            p.Rect(cx, 242.4f, cx + 56f, 244f, ArtSpec.Ink);
            p.Rect(cx + 10f, 244f, cx + 46f, 262f, ArtSpec.Far);
            p.Rect(cx + 10f, 260.4f, cx + 46f, 262f, ArtSpec.Ink);
            p.Disc(cx + 28f, 206f, 13f, ArtSpec.Ink);
            p.Disc(cx + 28f, 206f, 11f, Blend(ArtSpec.Far, ArtSpec.Lamp, 0.55f));
            p.Capsule(cx + 28f, 206f, cx + 28f, 212f, 1.2f, ArtSpec.Ink);
            p.Capsule(cx + 28f, 206f, cx + 34f, 204f, 1.2f, ArtSpec.Ink);

            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        // ------------------------------------------------------------ L2 mid facades

        public static Sprite Facade(float width, float originX)
        {
            int w = Mathf.RoundToInt(width);
            Painter p = new Painter(w, Mathf.RoundToInt(LayerH));
            p.Clear(new Color(0f, 0f, 0f, 0f));

            System.Random rng = new System.Random(20260517);
            float x = originX - 30f;
            float limit = originX + width;

            while (x < limit)
            {
                float bw = 146f + (float)rng.NextDouble() * 96f;
                float bh = 120f + (float)rng.NextDouble() * 80f;
                bool plaster = rng.NextDouble() < 0.35;
                Color body = plaster ? ArtSpec.Plaster : ArtSpec.Brick;
                Color light = plaster ? Blend(ArtSpec.Plaster, ArtSpec.Paper, 0.22f) : ArtSpec.BrickLt;
                Color dark = plaster ? Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.22f) : ArtSpec.BrickDk;

                float tx = x - originX;
                p.Rect(tx, 0f, tx + bw, bh, body);

                if (!plaster)
                {
                    for (float y = 14f; y < bh - 18f; y += 10f)
                    {
                        p.Rect(tx, y, tx + bw, y + 0.9f, dark);
                        int offset = ((int)(y / 10f)) % 2 == 0 ? 0 : 16;
                        for (float bx = tx + offset; bx < tx + bw; bx += 32f)
                        {
                            p.Rect(bx, y, bx + 0.9f, y + 10f, dark);
                        }
                    }
                }

                // cornice
                p.Rect(tx, bh - 9f, tx + bw, bh - 4f, light);
                p.Rect(tx, bh - 4f, tx + bw, bh, ArtSpec.Ink);
                p.Rect(tx, bh - 9.9f, tx + bw, bh - 9f, ArtSpec.Ink2);

                // windows: 40 % lit, 60 % dark
                for (float wy = 46f; wy < bh - 34f; wy += 44f)
                {
                    for (float wx = tx + 16f; wx < tx + bw - 30f; wx += 34f)
                    {
                        p.Rect(wx - 1.4f, wy - 1.4f, wx + 19.4f, wy + 27.4f, ArtSpec.Ink);
                        bool litWindow = rng.NextDouble() < 0.4;
                        p.Rect(wx, wy, wx + 18f, wy + 26f, litWindow ? ArtSpec.Window : ArtSpec.BrickDk);
                        p.Rect(wx + 8.3f, wy, wx + 9.7f, wy + 26f, ArtSpec.Ink2);
                        p.Rect(wx, wy + 12.3f, wx + 18f, wy + 13.7f, ArtSpec.Ink2);
                        if (litWindow)
                        {
                            p.Rect(wx, wy - 3f, wx + 18f, wy - 1.6f, ArtSpec.Lamp);
                        }
                    }
                }

                // shop front along the ground line
                float shopH = 34f;
                p.Rect(tx + 4f, 0f, tx + bw - 4f, shopH, ArtSpec.BrickDk);
                p.Rect(tx + 4f, shopH - 2.4f, tx + bw - 4f, shopH, ArtSpec.Ink);
                p.Rect(tx + 8f, 6f, tx + bw * 0.55f, shopH - 6f, Blend(ArtSpec.Window, ArtSpec.BrickDk, 0.45f));
                p.Rect(tx + bw * 0.62f, 4f, tx + bw - 10f, shopH - 4f, ArtSpec.Wood);
                p.Rect(tx + bw * 0.62f, 4f, tx + bw * 0.62f + 2.4f, shopH - 4f, ArtSpec.Ink);

                // awning
                Color awningA = rng.NextDouble() < 0.5 ? ArtSpec.Jade : ArtSpec.Lantern;
                float ay = shopH + 6f;
                p.Rect(tx + 2f, ay, tx + bw - 2f, ay + 12f, awningA);
                for (float sx = tx + 2f; sx < tx + bw - 2f; sx += 18f)
                {
                    p.Rect(sx, ay, sx + 9f, ay + 12f, Blend(awningA, ArtSpec.Ink, 0.22f));
                }

                p.Rect(tx + 2f, ay + 10.6f, tx + bw - 2f, ay + 12f, ArtSpec.Ink);
                p.Rect(tx + 2f, ay, tx + bw - 2f, ay + 1.4f, ArtSpec.Ink);

                // signboard and lantern
                if (rng.NextDouble() < 0.6)
                {
                    float sx0 = tx + bw * 0.5f - 22f;
                    float sy0 = ay + 30f;
                    p.Rect(sx0 - 2.4f, sy0 - 2.4f, sx0 + 46.4f, sy0 + 26.4f, ArtSpec.Ink);
                    p.Rect(sx0, sy0, sx0 + 44f, sy0 + 24f, ArtSpec.Brass);
                    p.Rect(sx0 + 4f, sy0 + 4f, sx0 + 40f, sy0 + 20f, ArtSpec.Jade);
                }

                if (rng.NextDouble() < 0.7)
                {
                    float lx = tx + 14f;
                    float ly = ay + 34f;
                    p.Capsule(lx, ay + 12f, lx, ly + 9f, 1.4f, ArtSpec.Ink);
                    p.Disc(lx, ly, 9.4f, ArtSpec.Ink);
                    p.Disc(lx, ly, 8f, ArtSpec.Lantern);
                    p.Rect(lx - 4f, ly + 7f, lx + 4f, ly + 9f, ArtSpec.Brass);
                    p.Rect(lx - 2f, ly - 11f, lx + 2f, ly - 8f, ArtSpec.Brass);
                }

                // vertical contour, closes the building silhouette
                p.Rect(tx, 0f, tx + 2.4f, bh, ArtSpec.Ink);
                p.Rect(tx + bw - 2.4f, 0f, tx + bw, bh, ArtSpec.Ink);

                x += bw;
            }

            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        // ------------------------------------------------------------ L4 foreground

        public static Sprite Foreground(float width, float originX)
        {
            int w = Mathf.RoundToInt(width);
            Painter p = new Painter(w, Mathf.RoundToInt(LayerH));
            p.Clear(new Color(0f, 0f, 0f, 0f));
            Color ink = ArtSpec.Ink;
            ink.a = 0.8f;

            // lamp posts: thin, never over the characters' heads in the mid screen
            for (float lp = originX + 60f; lp < originX + width; lp += 292f)
            {
                float tx = lp - originX;
                p.Capsule(tx, 0f, tx, 246f, 4f, ink);
                p.Capsule(tx, 244f, tx + 34f, 250f, 3f, ink);
                p.Disc(tx + 36f, 248f, 9f, ink);
                p.Rect(tx - 7f, 0f, tx + 7f, 8f, ink);
            }

            // overhead cables, gently sagging (the near-ground railings read as street furniture
            // indoors, so M2 keeps the foreground to posts and cables only)
            for (float cp = originX - 40f; cp < originX + width; cp += 210f)
            {
                float tx = cp - originX;
                const int steps = 10;
                float prevX = tx;
                float prevY = 300f;
                for (int i = 1; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float nx = tx + t * 210f;
                    float ny = 300f - Mathf.Sin(t * Mathf.PI) * 26f;
                    p.Capsule(prevX, prevY, nx, ny, 1.2f, ink);
                    prevX = nx;
                    prevY = ny;
                }
            }

            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        // ------------------------------------------------------------ FX rain

        public static Sprite Rain(float width)
        {
            int w = Mathf.RoundToInt(width);
            int h = Mathf.RoundToInt(LayerH);
            Painter p = new Painter(w, h);
            p.Clear(new Color(0f, 0f, 0f, 0f));

            System.Random rng = new System.Random(777);
            Color streak = ArtSpec.Paper;
            // M14: one notch lighter and thinner (0.19 / 1.1 u -> 0.13 / 0.85 u, 46 -> 38 streaks)
            // so the rain stops competing with the tracer and the enemy bullets for the same read.
            streak.a = 0.13f;

            for (int i = 0; i < 38; i++)
            {
                float x = (float)rng.NextDouble() * w;
                float y = (float)rng.NextDouble() * h;
                float len = 26f + (float)rng.NextDouble() * 30f;
                float slack = len * 0.36f;
                for (int pass = 0; pass < 2; pass++)
                {
                    float oy = pass == 0 ? 0f : -h;
                    p.Capsule(x, y + oy, x - slack, y + oy + len, 0.85f, streak);
                }
            }

            Color splash = ArtSpec.Lamp;
            splash.a = 0.08f;
            for (int i = 0; i < 64; i++)
            {
                float x = (float)rng.NextDouble() * w;
                float y = (float)rng.NextDouble() * h;
                p.Disc(x, y, 1f + (float)rng.NextDouble() * 1.6f, splash);
            }

            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        // ------------------------------------------------------------ destructibles

        /// <summary>Oil drum: iron body, two brass bands, warning stripe. 26 x 36 u placeholder.</summary>
        public static Sprite Barrel(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.Iron);
            p.Rect(2f, 0f, width - 2f, height, ArtSpec.Iron);

            // rounded caps
            p.Disc(width * 0.5f, height - 2f, width * 0.5f, ArtSpec.Iron);
            p.Disc(width * 0.5f, 2f, width * 0.5f, ArtSpec.Iron);

            p.Rect(0f, height * 0.28f, width, height * 0.28f + 3f, ArtSpec.Brass);
            p.Rect(0f, height * 0.68f, width, height * 0.68f + 3f, ArtSpec.Brass);
            p.Rect(0f, height * 0.44f, width, height * 0.56f, ArtSpec.Lantern);
            p.Rect(0f, height * 0.46f, width, height * 0.48f, ArtSpec.Ink2);

            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            p.Rect(0f, 0f, width, 2.4f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        /// <summary>T2 metal cover: riveted iron locker with a brass handle and hazard stripe.</summary>
        public static Sprite MetalPlate(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.Iron);
            p.Rect(0f, height - 3f, width, height, Blend(ArtSpec.Iron, ArtSpec.Paper, 0.35f));
            p.Rect(width * 0.5f - 1f, 0f, width * 0.5f + 1f, height - 3f, ArtSpec.Ink2);

            // rivets: four corners plus the middle seam
            float[] rx = { 5f, width - 5f, 5f, width - 5f, width * 0.5f };
            float[] ry = { 5f, 5f, height - 7f, height - 7f, height * 0.5f };
            for (int i = 0; i < rx.Length; i++)
            {
                p.Disc(rx[i] + 1f, ry[i] + 1f, 2.1f, ArtSpec.Ink);
                p.Disc(rx[i], ry[i], 1.8f, ArtSpec.Brass);
            }

            p.Rect(width - 11f, height * 0.42f, width - 8f, height * 0.58f, ArtSpec.Brass);
            p.Rect(2.4f, 2.4f, width - 2.4f, 8f, Blend(ArtSpec.Lantern, ArtSpec.Iron, 0.25f));
            p.Rect(2.4f, 2.4f, width - 2.4f, 3.4f, ArtSpec.Ink);

            p.Rect(0f, 0f, width, 2.4f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        /// <summary>T3 masonry block: brick courses, plaster cap and two hairline cracks.</summary>
        public static Sprite StoneBlock(float width, float height)
        {
            Painter p = new Painter(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            p.Rect(0f, 0f, width, height, ArtSpec.Brick);
            p.Rect(0f, height - 4f, width, height, ArtSpec.BrickLt);

            for (float y = 5f; y < height - 6f; y += 9f)
            {
                p.Rect(0f, y, width, y + 1.2f, ArtSpec.BrickDk);
                float offset = ((int)(y / 9f)) % 2 == 0 ? 0f : 12f;
                for (float x = offset; x < width; x += 24f)
                {
                    p.Rect(x, y, x + 1.2f, y + 9f, ArtSpec.BrickDk);
                }
            }

            // chipped corner and cracks keep the silhouette readable at 64 u
            p.Rect(0f, 0f, 7f, 7f, Blend(ArtSpec.Brick, ArtSpec.Ink, 0.35f));
            p.Rect(width * 0.62f, height * 0.36f, width * 0.62f + 1.4f, height * 0.62f, ArtSpec.Ink2);
            p.Rect(width * 0.30f, height * 0.52f, width * 0.30f + 9f, height * 0.52f + 1.2f, ArtSpec.Ink2);
            p.Rect(width * 0.62f, height * 0.80f, width * 0.62f + 8f, height * 0.80f + 1.2f, ArtSpec.Ink2);

            p.Rect(0f, 0f, width, 2.4f, ArtSpec.Ink);
            p.Rect(0f, height - 2.4f, width, height, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, height, ArtSpec.Ink);
            p.Rect(width - 2.4f, 0f, width, height, ArtSpec.Ink);
            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        /// <summary>Molotov bottle used by the thrown projectile view (16 x 24 u).</summary>
        public static Sprite Molotov()
        {
            Painter p = new Painter(16, 24);
            p.Clear(new Color(0f, 0f, 0f, 0f));
            p.Rect(3f, 0f, 13f, 15f, ArtSpec.Jade);
            p.Rect(6f, 15f, 10f, 21f, ArtSpec.Jade);
            p.Rect(5f, 21f, 11f, 24f, ArtSpec.Paper2);
            p.Disc(8f, 24f, 3f, ArtSpec.Lamp);
            p.Rect(0f, 0f, 3f, 16f, ArtSpec.Ink);
            p.Rect(13f, 0f, 16f, 16f, ArtSpec.Ink);
            p.Rect(3f, 0f, 13f, 2f, ArtSpec.Ink);
            return p.ToSprite(new Vector2(0.5f, 0f), 1f, FilterMode.Point);
        }

        /// <summary>Ammo drop: olive box, brass rounds, ink contour. 18 x 14 u.</summary>
        public static Sprite AmmoBox()
        {
            Painter p = new Painter(18, 14);
            p.Clear(new Color(0f, 0f, 0f, 0f));
            p.Rect(0f, 0f, 18f, 14f, ArtSpec.SpyBase);
            p.Rect(0f, 11f, 18f, 14f, ArtSpec.SpyLt);
            p.Rect(0f, 6f, 18f, 7.4f, ArtSpec.Ink2);

            // three rifle rounds poking out of the lid
            for (int i = 0; i < 3; i++)
            {
                float x = 4f + i * 4f;
                p.Rect(x, 9f, x + 2.2f, 13f, ArtSpec.Brass);
                p.Disc(x + 1.1f, 13f, 1.1f, ArtSpec.Lamp);
            }

            p.Rect(0f, 0f, 18f, 2.2f, ArtSpec.Ink);
            p.Rect(0f, 11.8f, 18f, 14f, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.2f, 14f, ArtSpec.Ink);
            p.Rect(15.8f, 0f, 18f, 14f, ArtSpec.Ink);
            return p.ToSprite(new Vector2(0.5f, 0f), 1f, FilterMode.Point);
        }

        /// <summary>Four point star used for muzzle flash particles.</summary>
        public static Sprite Star()
        {
            if (starSprite != null)
            {
                return starSprite;
            }

            Painter p = new Painter(64, 64);
            Color hot = ArtSpec.WhiteHot;
            p.Capsule(4f, 32f, 60f, 32f, 7f, hot);
            p.Capsule(32f, 4f, 32f, 60f, 5f, hot);
            p.Capsule(14f, 14f, 50f, 50f, 2.2f, hot);
            p.Capsule(50f, 14f, 14f, 50f, 2.2f, hot);
            p.Disc(32f, 32f, 6f, ArtSpec.Lamp);
            starSprite = p.ToSprite(new Vector2(0.5f, 0.5f), 8f, FilterMode.Point);
            return starSprite;
        }

        // ------------------------------------------------------------ zone backdrops

        public enum BackdropZone
        {
            Alley = 9,
            Street = 0,
            Bar = 1,
            Plaza = 2,
            Docks = 3,
            Warehouse = 4,
            Loading = 5,
            Paramount = 6,
            Backstage = 7,
            HqTop = 8
        }

        /// <summary>File key used by Assets/Resources/Art/Env/env_{key}_{layer}_a.png.</summary>
        public static string EnvKey(BackdropZone zone)
        {
            switch (zone)
            {
                case BackdropZone.Alley:
                    return "alley";
                case BackdropZone.Bar:
                    return "bar";
                case BackdropZone.Plaza:
                    return "plaza";
                case BackdropZone.Docks:
                    return "docks";
                case BackdropZone.Warehouse:
                    return "warehouse";
                case BackdropZone.Loading:
                    return "loading";
                case BackdropZone.Paramount:
                    return "paramount";
                case BackdropZone.Backstage:
                    return "backstage";
                case BackdropZone.HqTop:
                    return "hqtop";
                default:
                    return "street";
            }
        }

        /// <summary>
        /// Lower case zone key from Level*.ZoneAt, used by ParallaxCity.SetZone. The three campaign
        /// names are answered from constants so a per-frame caller never allocates a string; the
        /// ToLowerInvariant fallback only runs for a name outside the table.
        /// </summary>
        public static string EnvKeyOfName(string zoneName)
        {
            if (string.IsNullOrEmpty(zoneName))
            {
                return "alley";
            }

            switch (zoneName)
            {
                case "ALLEY":
                    return "alley";
                case "STREET":
                    return "street";
                case "BAR":
                    return "bar";
                case "PLAZA":
                    return "plaza";
                case "DOCKS":
                    return "docks";
                case "WAREHOUSE":
                    return "warehouse";
                case "LOADING":
                    return "loading";
                case "PARAMOUNT":
                    return "paramount";
                case "BACKSTAGE":
                    return "backstage";
                case "HQ":
                    // HUD/ZoneAt calls the last stage "HQ"; the art set is filed as hqtop.
                    return "hqtop";
            }

            return zoneName.ToLowerInvariant();
        }

        /// <summary>
        /// Placeholder back wall for one M2 zone, painted straight onto the gameplay layer so the
        /// zone identity never depends on the parallax factor. 1 px = 1 u, pivot bottom left.
        /// </summary>
        public static Sprite ZoneBack(BackdropZone zone, float width)
        {
            int w = Mathf.RoundToInt(width);
            Painter p = new Painter(w, 360);
            p.Clear(new Color(0f, 0f, 0f, 0f));

            switch (zone)
            {
                case BackdropZone.Alley:
                    PaintStreetBack(p, w);
                    break;
                case BackdropZone.Street:
                    PaintStreetBack(p, w);
                    break;
                case BackdropZone.Bar:
                    PaintBarBack(p, w);
                    break;
                case BackdropZone.Docks:
                    PaintDocksBack(p, w);
                    break;
                case BackdropZone.Warehouse:
                    PaintWarehouseBack(p, w);
                    break;
                case BackdropZone.Loading:
                    PaintLoadingBack(p, w);
                    break;
                case BackdropZone.Paramount:
                    PaintParamountBack(p, w);
                    break;
                case BackdropZone.Backstage:
                    PaintBackstageBack(p, w);
                    break;
                case BackdropZone.HqTop:
                    PaintHqTopBack(p, w);
                    break;
                default:
                    PaintPlazaBack(p, w);
                    break;
            }

            return p.ToSprite(Vector2.zero, 1f, FilterMode.Point);
        }

        static void PaintStreetBack(Painter p, int w)
        {
            System.Random rng = new System.Random(5150);
            float x = 0f;
            while (x < w)
            {
                float bw = 280f + (float)rng.NextDouble() * 90f;
                float bh = 180f + (float)rng.NextDouble() * 50f;
                bool plaster = rng.NextDouble() < 0.4;
                Color body = plaster ? ArtSpec.Plaster : ArtSpec.Brick;
                Color dark = plaster ? Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.28f) : ArtSpec.BrickDk;

                p.Rect(x, 0f, x + bw, bh, body);
                for (float y = 22f; y < bh - 26f; y += 10f)
                {
                    p.Rect(x, y, x + bw, y + 0.9f, dark);
                }

                p.Rect(x, bh - 8f, x + bw, bh - 3f, plaster ? Blend(ArtSpec.Plaster, ArtSpec.Paper, 0.25f) : ArtSpec.BrickLt);
                p.Rect(x, bh - 3f, x + bw, bh, ArtSpec.Ink);

                // lit shop window + door
                p.Rect(x + 16f, 12f, x + bw * 0.58f, 96f, ArtSpec.Ink);
                p.Rect(x + 19f, 15f, x + bw * 0.58f - 3f, 93f, Blend(ArtSpec.Window, ArtSpec.BrickDk, 0.25f));
                p.Rect(x + bw * 0.66f, 8f, x + bw - 18f, 92f, ArtSpec.Wood);
                p.Rect(x + bw * 0.66f, 8f, x + bw * 0.66f + 2.4f, 92f, ArtSpec.Ink);

                // awning stripes
                Color awning = rng.NextDouble() < 0.5 ? ArtSpec.Jade : ArtSpec.Lantern;
                p.Rect(x + 6f, 104f, x + bw - 6f, 124f, awning);
                for (float sx = x + 6f; sx < x + bw - 6f; sx += 20f)
                {
                    p.Rect(sx, 104f, sx + 10f, 124f, Blend(awning, ArtSpec.Ink, 0.25f));
                }

                p.Rect(x + 6f, 122.6f, x + bw - 6f, 124f, ArtSpec.Ink);
                p.Rect(x + 6f, 104f, x + bw - 6f, 105.4f, ArtSpec.Ink);

                // hanging sign
                if (rng.NextDouble() < 0.6)
                {
                    float sx = x + bw * 0.45f;
                    p.Capsule(sx, 124f, sx, 140f, 1.4f, ArtSpec.Ink);
                    p.Rect(sx - 26f, 128f, sx + 26f, 156f, ArtSpec.Ink);
                    p.Rect(sx - 23.6f, 130.4f, sx + 23.6f, 153.6f, ArtSpec.Brass);
                    p.Rect(sx - 19f, 134f, sx + 19f, 150f, ArtSpec.Jade);
                }

                p.Rect(x, 0f, x + 2.4f, bh, ArtSpec.Ink);
                p.Rect(x + bw - 2.4f, 0f, x + bw, bh, ArtSpec.Ink);

                x += bw + 46f;
            }
        }

        static void PaintBarBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 344f, ArtSpec.BrickDk);
            p.Rect(0f, 96f, w, 300f, Blend(ArtSpec.BrickDk, ArtSpec.Brick, 0.35f));

            // wainscot
            p.Rect(0f, 0f, w, 96f, ArtSpec.Wood);
            p.Rect(0f, 90f, w, 96f, ArtSpec.WoodLt);
            p.Rect(0f, 88f, w, 90f, ArtSpec.Ink);
            for (float x = 24f; x < w; x += 64f)
            {
                p.Rect(x, 12f, x + 32f, 84f, Blend(ArtSpec.Wood, ArtSpec.Ink, 0.18f));
                p.Rect(x, 12f, x + 1.4f, 84f, ArtSpec.Ink2);
            }

            // ceiling beams
            p.Rect(0f, 322f, w, 344f, ArtSpec.Ink2);
            for (float x = 40f; x < w; x += 120f)
            {
                p.Rect(x, 300f, x + 10f, 344f, ArtSpec.Wood);
            }

            // shelves with bottles, mirror behind every other bay
            for (float bay = 40f; bay < w - 120f; bay += 200f)
            {
                p.Rect(bay, 154f, bay + 150f, 158f, ArtSpec.Ink);
                p.Rect(bay, 206f, bay + 150f, 210f, ArtSpec.Ink);
                p.Rect(bay, 154f, bay + 150f, 210f, Blend(ArtSpec.BrickDk, ArtSpec.Ink, 0.2f));

                for (int i = 0; i < 9; i++)
                {
                    float bx = bay + 8f + i * 16f;
                    float bh = 10f + (i % 3) * 5f;
                    Color bottle = i % 3 == 0 ? ArtSpec.Jade : (i % 3 == 1 ? ArtSpec.Brass : ArtSpec.Lantern);
                    p.Rect(bx, 158f, bx + 5f, 158f + bh, bottle);
                    p.Rect(bx + 1.4f, 158f + bh, bx + 3.6f, 164f + bh, bottle);
                }

                p.Disc(bay + 75f, 252f, 26f, ArtSpec.Ink);
                p.Disc(bay + 75f, 252f, 23f, Blend(ArtSpec.Window, ArtSpec.Plaster, 0.35f));
                p.Disc(bay + 66f, 260f, 8f, Blend(ArtSpec.Window, ArtSpec.Paper, 0.4f));

                p.Capsule(bay + 75f, 300f, bay + 75f, 286f, 1.4f, ArtSpec.Ink);
                p.Disc(bay + 75f, 280f, 9f, ArtSpec.Ink);
                p.Disc(bay + 75f, 280f, 7f, ArtSpec.Lamp);
            }

            // door at each end of the bar
            p.Rect(20f, 0f, 100f, 132f, ArtSpec.Ink);
            p.Rect(23f, 0f, 97f, 129f, ArtSpec.Wood);
            p.Rect(65f, 58f, 92f, 72f, ArtSpec.Window);
            p.Rect(w - 110f, 0f, w - 30f, 132f, ArtSpec.Ink);
            p.Rect(w - 107f, 0f, w - 33f, 129f, ArtSpec.Wood);
            p.Rect(w - 88f, 58f, w - 48f, 72f, ArtSpec.Window);

            p.Rect(0f, 342f, w, 344f, ArtSpec.Ink);
            p.Rect(0f, 0f, w, 2.4f, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, 344f, ArtSpec.Ink);
            p.Rect(w - 2.4f, 0f, w, 344f, ArtSpec.Ink);
        }

        static void PaintPlazaBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 214f, ArtSpec.Plaster);
            for (float y = 20f; y < 200f; y += 26f)
            {
                p.Rect(0f, y, w, y + 1.4f, Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.25f));
            }

            for (float x = 24f; x < w; x += 160f)
            {
                p.Rect(x, 0f, x + 18f, 214f, ArtSpec.BrickDk);
                p.Rect(x, 0f, x + 2.4f, 214f, ArtSpec.Ink);
                p.Rect(x + 15.6f, 0f, x + 18f, 214f, ArtSpec.Ink);
            }

            // banners with a gold trim
            for (float x = 80f; x < w - 80f; x += 320f)
            {
                p.Rect(x, 138f, x + 54f, 206f, ArtSpec.Crimson);
                p.Rect(x + 4f, 142f, x + 50f, 146f, ArtSpec.Gold);
                p.Rect(x + 4f, 198f, x + 50f, 202f, ArtSpec.Gold);
                p.Rect(x + 24f, 154f, x + 30f, 190f, ArtSpec.Gold);
                p.Rect(x, 134f, x + 54f, 138f, ArtSpec.Ink);
                p.Rect(x, 206f, x + 54f, 210f, ArtSpec.Ink);
                p.Rect(x, 138f, x + 2.4f, 206f, ArtSpec.Ink);
                p.Rect(x + 51.6f, 138f, x + 54f, 206f, ArtSpec.Ink);
            }

            // stone gate at the far end of the plaza, behind the butcher spawn
            float gx = w - 150f;
            p.Rect(gx - 90f, 0f, gx + 90f, 232f, ArtSpec.Iron);
            p.Disc(gx, 232f, 90f, ArtSpec.Iron);
            p.Rect(gx - 56f, 0f, gx + 56f, 176f, ArtSpec.Ink);
            p.Disc(gx, 176f, 56f, ArtSpec.Ink);
            p.Rect(gx - 46f, 0f, gx + 46f, 168f, Blend(ArtSpec.Ink, ArtSpec.Sky1, 0.5f));

            p.Rect(0f, 210f, w, 214f, ArtSpec.Ink);
            p.Disc(gx, 232f, 92f, ArtSpec.Ink);
            p.Disc(gx, 232f, 90f, ArtSpec.Iron);
            p.Disc(gx, 232f, 60f, ArtSpec.Ink);
            p.Rect(gx - 60f, 0f, gx - 56f, 176f, ArtSpec.Ink);
            p.Rect(gx + 56f, 0f, gx + 60f, 176f, ArtSpec.Ink);
            p.Rect(gx - 56f, 176f, gx - 56f, 176f, ArtSpec.Ink);
            p.Disc(gx, 176f, 58f, ArtSpec.Ink);
            p.Disc(gx, 176f, 56f, Blend(ArtSpec.Ink, ArtSpec.Sky1, 0.5f));

            for (float x = 60f; x < w; x += 240f)
            {
                p.Capsule(x, 214f, x, 252f, 1.6f, ArtSpec.Ink);
                p.Disc(x, 258f, 9f, ArtSpec.Ink);
                p.Disc(x, 258f, 7f, ArtSpec.Lantern);
                p.Rect(x - 4f, 264f, x + 4f, 267f, ArtSpec.Brass);
            }
        }

        // ------------------------------------------------------------ stage 2 backdrops

        /// <summary>Container yard: night water, stacked boxes and a crane gantry.</summary>
        static void PaintDocksBack(Painter p, int w)
        {
            p.Rect(0f, 150f, w, 196f, ArtSpec.Sky1);
            for (float y = 154f; y < 194f; y += 7f)
            {
                for (float rx = 0f; rx < w; rx += 46f)
                {
                    p.Rect(rx, y, Mathf.Min(rx + 28f, w), y + 1.2f, ArtSpec.Sky2);
                }
            }

            p.Rect(0f, 140f, w, 150f, ArtSpec.Ink2);

            System.Random rng = new System.Random(4242);
            float x = 0f;
            while (x < w)
            {
                float bw = 130f + (float)rng.NextDouble() * 100f;
                float bh = 110f + (float)rng.NextDouble() * 90f;
                int pick = rng.Next(3);
                Color body = pick == 0 ? ArtSpec.Jade : (pick == 1 ? ArtSpec.BrickDk : ArtSpec.Iron);
                p.Rect(x, 0f, x + bw, bh, body);

                for (float cx = x + 6f; cx < x + bw - 6f; cx += 12f)
                {
                    p.Rect(cx, 4f, cx + 1.2f, bh - 6f, Blend(body, ArtSpec.Ink, 0.35f));
                }

                p.Rect(x, bh - 6f, x + bw, bh, Blend(body, ArtSpec.Paper, 0.22f));
                p.Rect(x, bh - 3f, x + bw, bh, ArtSpec.Ink);
                p.Rect(x, 0f, x + 2.4f, bh, ArtSpec.Ink);
                p.Rect(x + bw - 2.4f, 0f, x + bw, bh, ArtSpec.Ink);
                p.Rect(x + 4f, 10f, x + bw - 4f, 17f, ArtSpec.Brass);

                x += bw + 16f;
            }

            // crane gantry and hanging work lights
            p.Rect(0f, 262f, w, 270f, ArtSpec.Ink2);
            p.Rect(0f, 254f, w, 258f, ArtSpec.Ink);
            for (float leg = 160f; leg < w; leg += 520f)
            {
                p.Rect(leg, 210f, leg + 14f, 262f, ArtSpec.Ink2);
                p.Rect(leg + 13f, 210f, leg + 15.4f, 262f, ArtSpec.Ink);
                p.Capsule(leg + 60f, 254f, leg + 60f, 196f, 1.6f, ArtSpec.Ink);
                p.Rect(leg + 46f, 186f, leg + 74f, 196f, ArtSpec.Brass);

                if (leg + 420f < w)
                {
                    p.Disc(leg + 420f, 236f, 9f, ArtSpec.Ink);
                    p.Disc(leg + 420f, 236f, 7f, ArtSpec.Lantern);
                }
            }

            // mooring bollards along the quay edge
            for (float bx = 90f; bx < w; bx += 260f)
            {
                p.Rect(bx - 7f, 0f, bx + 7f, 20f, ArtSpec.Iron);
                p.Disc(bx, 20f, 8f, ArtSpec.Iron);
                p.Rect(bx - 2.4f, 20f, bx + 2.4f, 32f, ArtSpec.Ink2);
            }
        }

        /// <summary>Warehouse interior: corrugated walls, steel trusses, racks and roller doors.</summary>
        static void PaintWarehouseBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 330f, Blend(ArtSpec.Iron, ArtSpec.Ink, 0.35f));
            for (float x = 0f; x < w; x += 14f)
            {
                p.Rect(x, 0f, x + 1.2f, 330f, ArtSpec.Ink2);
                p.Rect(x + 2f, 0f, x + 2.6f, 330f, Blend(ArtSpec.Iron, ArtSpec.Paper, 0.10f));
            }

            p.Rect(0f, 0f, w, 54f, Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.42f));
            p.Rect(0f, 50f, w, 54f, ArtSpec.Ink);

            p.Rect(0f, 300f, w, 330f, ArtSpec.Ink2);
            for (float x = 20f; x < w; x += 90f)
            {
                p.Capsule(x, 300f, x + 45f, 328f, 3f, ArtSpec.Iron);
                p.Capsule(x + 45f, 328f, x + 90f, 300f, 3f, ArtSpec.Iron);
            }

            p.Rect(0f, 296f, w, 300f, ArtSpec.Ink);

            for (float x = 60f; x < w - 60f; x += 300f)
            {
                p.Rect(x, 312f, x + 150f, 324f, ArtSpec.Window);
                p.Rect(x, 312f, x + 150f, 313.4f, ArtSpec.Ink);
            }

            System.Random rng = new System.Random(8811);
            for (float bay = 30f; bay < w - 120f; bay += 240f)
            {
                bool door = rng.NextDouble() < 0.3;
                if (door)
                {
                    p.Rect(bay, 54f, bay + 150f, 190f, ArtSpec.Ink);
                    p.Rect(bay + 3f, 54f, bay + 147f, 187f, ArtSpec.Iron);
                    for (float y = 60f; y < 186f; y += 7f)
                    {
                        p.Rect(bay + 3f, y, bay + 147f, y + 1.4f, ArtSpec.Ink2);
                    }

                    p.Rect(bay + 3f, 180f, bay + 147f, 187f, ArtSpec.Brass);
                }
                else
                {
                    p.Rect(bay, 54f, bay + 4f, 210f, ArtSpec.Ink2);
                    p.Rect(bay + 146f, 54f, bay + 150f, 210f, ArtSpec.Ink2);
                    for (int level = 0; level < 3; level++)
                    {
                        float sy = 66f + level * 48f;
                        p.Rect(bay, sy, bay + 150f, sy + 4f, ArtSpec.Ink);
                        for (int b = 0; b < 4; b++)
                        {
                            float bx = bay + 10f + b * 34f;
                            float bh = 18f + (b % 2) * 8f;
                            Color box = b % 3 == 0
                                ? ArtSpec.Wood
                                : (b % 3 == 1 ? ArtSpec.Plaster : Blend(ArtSpec.Brick, ArtSpec.Wood, 0.4f));
                            p.Rect(bx, sy + 4f, bx + 26f, sy + 4f + bh, box);
                            p.Rect(bx, sy + 4f, bx + 26f, sy + 5.4f, ArtSpec.Ink2);
                        }
                    }
                }

                float lx = bay + 75f;
                p.Capsule(lx, 260f, lx, 232f, 1.4f, ArtSpec.Ink);
                p.Disc(lx, 226f, 8f, ArtSpec.Ink);
                p.Disc(lx, 226f, 6f, ArtSpec.Lamp);
            }

            for (float sx = 0f; sx < w; sx += 480f)
            {
                p.Rect(sx, 0f, sx + 12f, 300f, ArtSpec.Ink2);
                p.Rect(sx + 11f, 0f, sx + 13.4f, 300f, ArtSpec.Ink);
            }

            p.Rect(0f, 0f, w, 2.4f, ArtSpec.Ink);
        }

        /// <summary>Loading dock: shutters, a docked trailer and hazard markings.</summary>
        static void PaintLoadingBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 330f, Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.30f));
            for (float y = 8f; y < 320f; y += 24f)
            {
                p.Rect(0f, y, w, y + 1.2f, Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.18f));
            }

            p.Rect(0f, 300f, w, 330f, ArtSpec.Ink2);
            p.Rect(0f, 296f, w, 300f, ArtSpec.Ink);

            int bayIndex = 0;
            for (float bay = 40f; bay < w - 160f; bay += 320f)
            {
                int kind = bayIndex % 3;
                if (kind == 0)
                {
                    p.Rect(bay, 40f, bay + 210f, 250f, ArtSpec.Ink);
                    p.Rect(bay + 5f, 45f, bay + 205f, 245f, Blend(ArtSpec.Iron, ArtSpec.Paper, 0.06f));
                    for (float y = 52f; y < 244f; y += 8f)
                    {
                        p.Rect(bay + 5f, y, bay + 205f, y + 1.6f, ArtSpec.Ink2);
                    }

                    p.Rect(bay + 5f, 238f, bay + 205f, 245f, ArtSpec.Brass);
                    for (float hx = bay; hx < bay + 210f; hx += 22f)
                    {
                        p.Rect(hx, 32f, hx + 11f, 42f, ArtSpec.Lantern);
                    }
                }
                else if (kind == 1)
                {
                    p.Rect(bay + 20f, 30f, bay + 190f, 210f, ArtSpec.Ink);
                    p.Rect(bay + 26f, 36f, bay + 184f, 204f, Blend(ArtSpec.Iron, ArtSpec.Ink, 0.25f));
                    p.Rect(bay + 96f, 36f, bay + 100f, 204f, ArtSpec.Ink2);
                    p.Rect(bay + 30f, 46f, bay + 180f, 52f, ArtSpec.Brass);
                    p.Rect(bay + 30f, 36f, bay + 34f, 204f, ArtSpec.Brass);
                    p.Rect(bay + 176f, 36f, bay + 180f, 204f, ArtSpec.Brass);
                    p.Rect(bay + 8f, 26f, bay + 202f, 32f, ArtSpec.Ink);
                }
                else
                {
                    p.Rect(bay + 30f, 90f, bay + 170f, 200f, ArtSpec.Ink);
                    p.Rect(bay + 36f, 96f, bay + 164f, 194f, ArtSpec.Jade);
                    p.Rect(bay + 52f, 120f, bay + 148f, 128f, ArtSpec.Paper);
                    p.Rect(bay + 52f, 146f, bay + 148f, 152f, ArtSpec.Paper);
                    p.Rect(bay + 52f, 168f, bay + 120f, 174f, ArtSpec.Paper);
                }

                float lx = bay + 260f;
                if (lx < w)
                {
                    p.Capsule(lx, 296f, lx, 270f, 1.6f, ArtSpec.Ink);
                    p.Rect(lx - 16f, 262f, lx + 16f, 268f, ArtSpec.Ink);
                    p.Rect(lx - 12f, 260f, lx + 12f, 263f, ArtSpec.Window);
                }

                bayIndex++;
            }

            p.Rect(0f, 18f, w, 24f, Blend(ArtSpec.Gold, ArtSpec.Plaster, 0.25f));
            for (float bx = 70f; bx < w; bx += 160f)
            {
                p.Rect(bx, 0f, bx + 12f, 18f, ArtSpec.Ink);
                p.Rect(bx + 2f, 2f, bx + 10f, 16f, ArtSpec.Iron);
            }

            p.Rect(0f, 0f, w, 2.4f, ArtSpec.Ink);
        }

        // ------------------------------------------------------------ stage 3 backdrops

        /// <summary>
        /// Paramount: marquee entrance on the left, then the ballroom wall with arched night
        /// windows, chandeliers, box seats and the curtained stage at the far end.
        /// </summary>
        static void PaintParamountBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 344f, Blend(ArtSpec.BrickDk, ArtSpec.Brick, 0.32f));

            // marble wainscot
            p.Rect(0f, 0f, w, 96f, Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.28f));
            for (float x = 0f; x < w; x += 92f)
            {
                p.Rect(x, 6f, x + 2f, 90f, ArtSpec.Ink2);
                p.Rect(x + 4f, 10f, x + 88f, 86f, Blend(ArtSpec.Paper2, ArtSpec.Plaster, 0.30f));
                p.Rect(x + 8f, 80f, x + 84f, 84f, Blend(ArtSpec.Paper, ArtSpec.Paper2, 0.4f));
            }

            p.Rect(0f, 92f, w, 98f, ArtSpec.Ink);
            p.Rect(0f, 96f, w, 342f, Blend(ArtSpec.Plaster, ArtSpec.Ink, 0.18f));

            // ---- entrance bay: doors, canopy, vertical neon sign, carpet
            p.Rect(34f, 0f, 586f, 250f, ArtSpec.Ink);
            p.Rect(40f, 0f, 580f, 244f, Blend(ArtSpec.Wood, ArtSpec.Ink, 0.25f));
            p.Rect(150f, 0f, 470f, 210f, ArtSpec.Ink);
            p.Rect(156f, 0f, 464f, 204f, Blend(ArtSpec.Wood, ArtSpec.Brick, 0.25f));
            p.Rect(300f, 0f, 306f, 204f, ArtSpec.Ink);
            p.Rect(176f, 96f, 286f, 178f, ArtSpec.Window);
            p.Rect(320f, 96f, 430f, 178f, ArtSpec.Window);
            p.Rect(176f, 96f, 286f, 100f, ArtSpec.Ink);
            p.Rect(320f, 96f, 430f, 100f, ArtSpec.Ink);
            p.Disc(266f, 88f, 5f, ArtSpec.Brass);
            p.Disc(346f, 88f, 5f, ArtSpec.Brass);

            p.Rect(20f, 214f, 600f, 252f, ArtSpec.Ink);
            p.Rect(26f, 218f, 594f, 246f, ArtSpec.Brass);
            for (float bx = 40f; bx < 588f; bx += 22f)
            {
                p.Disc(bx, 232f, 5f, ArtSpec.Lamp);
            }

            p.Rect(62f, 258f, 112f, 340f, ArtSpec.Ink);
            p.Rect(68f, 264f, 106f, 334f, ArtSpec.Crimson);
            for (float sy = 272f; sy < 330f; sy += 12f)
            {
                p.Rect(76f, sy, 98f, sy + 6f, ArtSpec.Gold);
            }

            p.Rect(250f, 0f, 360f, 8f, ArtSpec.Crimson);
            for (float cx = 254f; cx < 358f; cx += 12f)
            {
                p.Rect(cx, 2f, cx + 6f, 6f, ArtSpec.BloodDk);
            }

            p.Rect(620f, 0f, 630f, 344f, ArtSpec.Ink2);

            // ---- ballroom: arched windows, pilasters, box seats, chandeliers
            for (float wx = 700f; wx < w - 260f; wx += 300f)
            {
                p.Rect(wx, 110f, wx + 150f, 268f, ArtSpec.Ink);
                p.Disc(wx + 75f, 268f, 75f, ArtSpec.Ink);
                p.Rect(wx + 5f, 115f, wx + 145f, 264f, ArtSpec.Sky0);
                p.Disc(wx + 75f, 264f, 70f, ArtSpec.Sky0);

                p.Rect(wx + 5f, 115f, wx + 145f, 152f, Blend(ArtSpec.Sky0, ArtSpec.Sky1, 0.55f));
                for (float bx = wx + 12f; bx < wx + 140f; bx += 24f)
                {
                    float bh = 18f + ((int)(bx / 24f) % 3) * 10f;
                    p.Rect(bx, 115f, bx + 16f, 115f + bh, ArtSpec.Iron);
                    if (((int)(bx / 24f)) % 4 == 0)
                    {
                        p.Rect(bx + 4f, 121f, bx + 8f, 126f, ArtSpec.Window);
                    }
                }

                p.Disc(wx + 108f, 226f, 13f, ArtSpec.Moon);
                p.Rect(wx + 72f, 115f, wx + 78f, 332f, ArtSpec.Ink);
                p.Rect(wx + 5f, 192f, wx + 145f, 197f, ArtSpec.Ink);

                p.Rect(wx + 150f, 0f, wx + 168f, 338f, ArtSpec.Ink2);
                p.Rect(wx + 154f, 0f, wx + 160f, 338f, ArtSpec.Brass);
            }

            for (float bx = 690f; bx < w - 200f; bx += 300f)
            {
                p.Rect(bx, 168f, bx + 150f, 206f, ArtSpec.Ink);
                p.Rect(bx + 4f, 172f, bx + 146f, 202f, Blend(ArtSpec.Crimson, ArtSpec.BloodDk, 0.35f));
                p.Rect(bx + 4f, 198f, bx + 146f, 202f, ArtSpec.Gold);
                p.Rect(bx + 20f, 178f, bx + 26f, 198f, ArtSpec.BloodDk);
                p.Rect(bx + 74f, 178f, bx + 80f, 198f, ArtSpec.BloodDk);
                p.Rect(bx + 124f, 178f, bx + 130f, 198f, ArtSpec.BloodDk);
            }

            for (float cx = 760f; cx < w - 260f; cx += 300f)
            {
                p.Capsule(cx, 340f, cx, 316f, 1.6f, ArtSpec.Ink);
                p.Disc(cx, 308f, 16f, ArtSpec.Brass);
                p.Disc(cx, 308f, 12f, ArtSpec.Ink);
                for (int i = 0; i < 6; i++)
                {
                    float ax = cx + Mathf.Cos(i * Mathf.PI / 3f) * 14f;
                    float ay = 308f + Mathf.Sin(i * Mathf.PI / 3f) * 14f;
                    p.Disc(ax, ay, 4f, ArtSpec.Lamp);
                }

                p.Disc(cx, 288f, 5f, ArtSpec.Lamp);
            }

            // ---- stage at the far end: curtain folds and a gold valance
            float stageX = w - 260f;
            p.Rect(stageX, 0f, w, 330f, ArtSpec.Ink);
            for (float cx = stageX + 6f; cx < w - 4f; cx += 26f)
            {
                p.Rect(cx, 0f, cx + 20f, 320f, Blend(ArtSpec.Crimson, ArtSpec.BloodDk, 0.25f));
                p.Rect(cx + 16f, 0f, cx + 20f, 320f, ArtSpec.BloodDk);
            }

            p.Rect(stageX, 300f, w, 316f, ArtSpec.Gold);
            p.Rect(stageX, 296f, w, 300f, ArtSpec.Ink);
            for (float cx = stageX + 10f; cx < w - 10f; cx += 34f)
            {
                p.Disc(cx, 308f, 4f, ArtSpec.Lamp);
            }

            p.Rect(0f, 330f, w, 344f, ArtSpec.Ink2);
            p.Rect(0f, 344f, w, 344f, ArtSpec.Ink);
            p.Rect(0f, 0f, w, 2.4f, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, 344f, ArtSpec.Ink);
            p.Rect(w - 2.4f, 0f, w, 344f, ArtSpec.Ink);
        }

        /// <summary>Backstage: brick corridor, dressing room doors, mirror bays and pipe runs.</summary>
        static void PaintBackstageBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 330f, Blend(ArtSpec.BrickDk, ArtSpec.Ink, 0.18f));
            for (float y = 40f; y < 320f; y += 14f)
            {
                p.Rect(0f, y, w, y + 1.4f, Blend(ArtSpec.BrickDk, ArtSpec.Ink, 0.45f));
            }

            for (float x = 0f; x < w; x += 26f)
            {
                p.Rect(x, 40f, x + 1.2f, 320f, Blend(ArtSpec.BrickDk, ArtSpec.Ink, 0.35f));
            }

            p.Rect(0f, 0f, w, 40f, ArtSpec.Wood);
            p.Rect(0f, 36f, w, 40f, ArtSpec.Ink);

            p.Rect(0f, 318f, w, 344f, ArtSpec.Ink2);
            p.Capsule(0f, 306f, w, 306f, 3f, ArtSpec.Iron);
            p.Capsule(0f, 292f, w, 292f, 2f, Blend(ArtSpec.Iron, ArtSpec.Ink, 0.35f));

            System.Random rng = new System.Random(76076);
            int bay = 0;
            for (float x = 60f; x < w - 180f; x += 290f)
            {
                if (bay % 2 == 0)
                {
                    // dressing room door with a star plate
                    p.Rect(x, 40f, x + 96f, 220f, ArtSpec.Ink);
                    p.Rect(x + 4f, 44f, x + 92f, 216f, Blend(ArtSpec.Wood, ArtSpec.Ink, 0.22f));
                    p.Rect(x + 12f, 120f, x + 84f, 200f, ArtSpec.Ink2);
                    p.Disc(x + 48f, 208f, 13f, ArtSpec.Gold);
                    p.Rect(x + 42f, 190f, x + 54f, 226f, ArtSpec.Gold);
                    p.Rect(x + 26f, 202f, x + 70f, 214f, ArtSpec.Gold);
                    p.Disc(x + 48f, 208f, 7f, Blend(ArtSpec.Wood, ArtSpec.Ink, 0.3f));
                    p.Rect(x + 76f, 96f, x + 84f, 112f, ArtSpec.Brass);
                }
                else
                {
                    // mirror bay ringed with bulbs
                    p.Rect(x, 60f, x + 120f, 230f, ArtSpec.Ink);
                    p.Rect(x + 5f, 65f, x + 115f, 225f, Blend(ArtSpec.Window, ArtSpec.Paper2, 0.55f));
                    p.Rect(x + 5f, 65f, x + 10f, 225f, ArtSpec.Paper);
                    p.Rect(x + 56f, 65f, x + 60f, 225f, ArtSpec.Paper2);
                    for (float by = 72f; by < 222f; by += 22f)
                    {
                        p.Disc(x + 2f, by, 4f, ArtSpec.Lamp);
                        p.Disc(x + 118f, by, 4f, ArtSpec.Lamp);
                    }

                    p.Rect(x + 22f, 230f, x + 98f, 238f, ArtSpec.Brass);
                }

                float lampX = x + 160f;
                if (lampX < w - 20f)
                {
                    p.Capsule(lampX, 318f, lampX, 290f, 1.4f, ArtSpec.Ink);
                    p.Disc(lampX, 282f, 10f, ArtSpec.Ink);
                    p.Disc(lampX, 282f, 7f, ArtSpec.Lamp);
                }

                if (rng.NextDouble() < 0.55 && x + 250f < w)
                {
                    // costume rack silhouette
                    float rx = x + 200f;
                    p.Capsule(rx, 150f, rx + 60f, 150f, 2.4f, ArtSpec.Ink);
                    p.Capsule(rx, 150f, rx, 112f, 1.6f, ArtSpec.Ink);
                    p.Capsule(rx + 60f, 150f, rx + 60f, 112f, 1.6f, ArtSpec.Ink);
                    for (int c = 0; c < 3; c++)
                    {
                        Color cloth = c == 0 ? ArtSpec.Jade : (c == 1 ? ArtSpec.Crimson : ArtSpec.Plaster);
                        p.Rect(rx + 8f + c * 18f, 96f, rx + 20f + c * 18f, 148f, cloth);
                    }
                }

                bay++;
            }

            for (float px = 120f; px < w; px += 420f)
            {
                p.Rect(px, 236f, px + 90f, 300f, ArtSpec.Ink);
                p.Rect(px + 4f, 240f, px + 86f, 296f, ArtSpec.Paper2);
                p.Rect(px + 10f, 270f, px + 80f, 290f, ArtSpec.Crimson);
                p.Rect(px + 10f, 250f, px + 60f, 254f, ArtSpec.Ink2);
                p.Rect(px + 10f, 260f, px + 72f, 263f, ArtSpec.Ink2);
            }

            p.Rect(0f, 0f, w, 2.4f, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, 344f, ArtSpec.Ink);
            p.Rect(w - 2.4f, 0f, w, 344f, ArtSpec.Ink);
        }

        /// <summary>No. 76 top floor: dark panelling, night windows, a map board and the 76 seal.</summary>
        static void PaintHqTopBack(Painter p, int w)
        {
            p.Rect(0f, 0f, w, 344f, Blend(ArtSpec.Wood, ArtSpec.Ink, 0.52f));
            for (float x = 0f; x < w; x += 18f)
            {
                p.Rect(x, 34f, x + 1.2f, 330f, ArtSpec.Ink2);
            }

            for (float x = 0f; x < w; x += 140f)
            {
                p.Rect(x, 44f, x + 132f, 320f, Blend(ArtSpec.Wood, ArtSpec.Ink, 0.62f));
                p.Rect(x, 44f, x + 3f, 320f, ArtSpec.Ink);
                p.Rect(x + 129f, 44f, x + 132f, 320f, ArtSpec.Ink);
                p.Rect(x, 316f, x + 132f, 320f, ArtSpec.Ink);
                p.Rect(x, 44f, x + 132f, 48f, ArtSpec.Ink);
                p.Rect(x + 14f, 290f, x + 118f, 294f, ArtSpec.Brass);
            }

            p.Rect(0f, 0f, w, 34f, ArtSpec.Iron);
            p.Rect(0f, 30f, w, 34f, ArtSpec.Ink);

            // night windows with a skyline
            for (float wx = 120f; wx < w - 240f; wx += 420f)
            {
                p.Rect(wx, 120f, wx + 200f, 300f, ArtSpec.Ink);
                p.Rect(wx + 6f, 126f, wx + 194f, 294f, ArtSpec.Sky0);
                p.Rect(wx + 6f, 126f, wx + 194f, 180f, Blend(ArtSpec.Sky0, ArtSpec.Sky1, 0.5f));
                for (float bx = wx + 12f; bx < wx + 188f; bx += 26f)
                {
                    float bh = 22f + ((int)(bx / 26f) % 4) * 16f;
                    p.Rect(bx, 126f, bx + 18f, 126f + bh, ArtSpec.Iron);
                    if (((int)(bx / 26f)) % 3 == 0)
                    {
                        p.Rect(bx + 5f, 136f, bx + 10f, 142f, ArtSpec.Window);
                    }
                }

                p.Disc(wx + 160f, 262f, 11f, ArtSpec.Moon);
                p.Rect(wx + 96f, 126f, wx + 102f, 300f, ArtSpec.Ink);
                p.Rect(wx + 6f, 210f, wx + 194f, 216f, ArtSpec.Ink);
                p.Rect(wx - 8f, 120f, wx + 4f, 300f, ArtSpec.Brass);
                p.Rect(wx + 196f, 120f, wx + 208f, 300f, ArtSpec.Brass);
            }

            // map board with red pins and paper strips
            float mapX = 260f;
            p.Rect(mapX, 150f, mapX + 300f, 300f, ArtSpec.Ink);
            p.Rect(mapX + 6f, 156f, mapX + 294f, 294f, ArtSpec.Paper2);
            for (float gy = 176f; gy < 288f; gy += 26f)
            {
                p.Rect(mapX + 6f, gy, mapX + 294f, gy + 1.2f, ArtSpec.Smoke);
            }

            for (float gx = mapX + 32f; gx < mapX + 280f; gx += 44f)
            {
                p.Rect(gx, 156f, gx + 1.2f, 294f, ArtSpec.Smoke);
            }

            p.Rect(mapX + 60f, 210f, mapX + 190f, 216f, ArtSpec.Crimson);
            p.Rect(mapX + 120f, 190f, mapX + 126f, 250f, ArtSpec.Crimson);
            p.Disc(mapX + 120f, 214f, 5f, ArtSpec.Gold);
            p.Disc(mapX + 196f, 254f, 4f, ArtSpec.Crimson);
            p.Disc(mapX + 226f, 196f, 4f, ArtSpec.Crimson);

            // No. 76 seal
            float sealX = mapX + 430f;
            p.Rect(sealX - 70f, 170f, sealX + 70f, 300f, ArtSpec.Ink);
            p.Rect(sealX - 64f, 176f, sealX + 64f, 294f, Blend(ArtSpec.Crimson, ArtSpec.BloodDk, 0.3f));
            p.Disc(sealX, 238f, 44f, ArtSpec.Gold);
            p.Disc(sealX, 238f, 36f, Blend(ArtSpec.Crimson, ArtSpec.BloodDk, 0.15f));
            p.Rect(sealX - 26f, 232f, sealX + 26f, 242f, ArtSpec.Gold);
            p.Rect(sealX - 6f, 206f, sealX + 6f, 268f, ArtSpec.Gold);

            // radio desk and cabinets
            for (float rx = 900f; rx < w - 300f; rx += 520f)
            {
                p.Rect(rx, 34f, rx + 240f, 140f, ArtSpec.Ink);
                p.Rect(rx + 4f, 40f, rx + 236f, 136f, Blend(ArtSpec.Iron, ArtSpec.Ink, 0.35f));
                p.Disc(rx + 48f, 96f, 16f, ArtSpec.Ink2);
                p.Disc(rx + 48f, 96f, 3f, ArtSpec.Lamp);
                p.Rect(rx + 90f, 78f, rx + 200f, 116f, ArtSpec.Ink2);
                p.Rect(rx + 96f, 84f, rx + 194f, 110f, Blend(ArtSpec.Window, ArtSpec.Brass, 0.4f));
                p.Capsule(rx + 200f, 140f, rx + 236f, 250f, 1.6f, ArtSpec.Brass);
                p.Disc(rx + 236f, 254f, 4f, ArtSpec.Lantern);
            }

            for (float cx = 620f; cx < w; cx += 380f)
            {
                p.Capsule(cx, 330f, cx, 306f, 1.6f, ArtSpec.Ink);
                p.Disc(cx, 300f, 12f, ArtSpec.Brass);
                p.Disc(cx, 300f, 8f, ArtSpec.Lamp);
            }

            p.Rect(0f, 330f, w, 344f, ArtSpec.Ink);
            p.Rect(0f, 0f, w, 2.4f, ArtSpec.Ink);
            p.Rect(0f, 0f, 2.4f, 344f, ArtSpec.Ink);
            p.Rect(w - 2.4f, 0f, w, 344f, ArtSpec.Ink);
        }

        // ------------------------------------------------------------ helpers

        static Color Blend(Color a, Color b, float t)
        {
            return new Color(
                a.r + (b.r - a.r) * t,
                a.g + (b.g - a.g) * t,
                a.b + (b.b - a.b) * t,
                a.a + (b.a - a.a) * t);
        }

        sealed class Painter
        {
            readonly int w;
            readonly int h;
            readonly Color32[] px;

            public Painter(int w, int h)
            {
                this.w = Mathf.Max(1, w);
                this.h = Mathf.Max(1, h);
                px = new Color32[this.w * this.h];
            }

            public void Clear(Color c)
            {
                Color32 c32 = c;
                for (int i = 0; i < px.Length; i++)
                {
                    px[i] = c32;
                }
            }

            public void Rect(float x0, float y0, float x1, float y1, Color c)
            {
                Color32 c32 = c;
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(x0, x1)), 0, w);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(x0, x1)), 0, w);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(y0, y1)), 0, h);
                int iy1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(y0, y1)), 0, h);
                for (int y = iy0; y < iy1; y++)
                {
                    int row = y * w;
                    for (int x = ix0; x < ix1; x++)
                    {
                        px[row + x] = c32;
                    }
                }
            }

            /// <summary>Two tone dithered band, softens a hard colour step without a gradient.</summary>
            public void Bands(float x0, float y0, float width, float height, Color a, Color b)
            {
                Color32 ca = a;
                Color32 cb = b;
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0), 0, w);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt(x0 + width), 0, w);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt(y0 - height * 0.5f), 0, h);
                int iy1 = Mathf.Clamp(Mathf.CeilToInt(y0 + height * 0.5f), 0, h);
                for (int y = iy0; y < iy1; y++)
                {
                    int row = y * w;
                    for (int x = ix0; x < ix1; x++)
                    {
                        px[row + x] = ((x + y) & 3) == 0 ? ca : cb;
                    }
                }
            }

            public void Disc(float cx, float cy, float r, Color c)
            {
                Color32 c32 = c;
                float r2 = r * r;
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(cx - r), 0, w);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt(cx + r), 0, w);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt(cy - r), 0, h);
                int iy1 = Mathf.Clamp(Mathf.CeilToInt(cy + r), 0, h);
                for (int y = iy0; y < iy1; y++)
                {
                    float dy = y + 0.5f - cy;
                    int row = y * w;
                    for (int x = ix0; x < ix1; x++)
                    {
                        float dx = x + 0.5f - cx;
                        if (dx * dx + dy * dy <= r2)
                        {
                            px[row + x] = c32;
                        }
                    }
                }
            }

            public void Capsule(float ax, float ay, float bx, float by, float thick, Color c)
            {
                float r = Mathf.Max(0.5f, thick * 0.5f);
                Color32 c32 = c;
                float r2 = r * r;
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(ax, bx) - r), 0, w);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ax, bx) + r), 0, w);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(ay, by) - r), 0, h);
                int iy1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ay, by) + r), 0, h);
                float vx = bx - ax;
                float vy = by - ay;
                float vv = vx * vx + vy * vy;
                if (vv < 0.0001f)
                {
                    Disc(ax, ay, r, c);
                    return;
                }

                for (int y = iy0; y < iy1; y++)
                {
                    float py = y + 0.5f;
                    int row = y * w;
                    for (int x = ix0; x < ix1; x++)
                    {
                        float pxx = x + 0.5f;
                        float t = ((pxx - ax) * vx + (py - ay) * vy) / vv;
                        if (t < 0f)
                        {
                            t = 0f;
                        }
                        else if (t > 1f)
                        {
                            t = 1f;
                        }

                        float dx = pxx - (ax + vx * t);
                        float dy = py - (ay + vy * t);
                        if (dx * dx + dy * dy <= r2)
                        {
                            px[row + x] = c32;
                        }
                    }
                }
            }

            public Sprite ToSprite(Vector2 pivot, float ppu, FilterMode filter)
            {
                Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                texture.name = "M1_Painted_" + w + "x" + h;
                texture.filterMode = filter;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.SetPixels32(px);
                texture.Apply();
                Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, w, h), pivot, ppu, 0u, SpriteMeshType.FullRect);
                sprite.name = texture.name;
                return sprite;
            }
        }
    }
}
