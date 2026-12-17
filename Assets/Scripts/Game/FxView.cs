using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Pooled view for every short lived simulation effect: tracers, impact sparks, enemy bullets,
    /// molotov bottles, burning ground and barrel explosions. All renderers are created once and
    /// toggled, so combat never allocates at runtime.
    /// </summary>
    public sealed class FxView : MonoBehaviour
    {
        const int MaxTracers = 96;
        const int MaxSparks = 48;
        const int MaxBullets = 32;
        const int MaxBottles = 8;
        const int MaxFires = 8;
        const int MaxExplosions = 12;

        SpriteRenderer[] tracers;
        SpriteRenderer[] sparks;
        SpriteRenderer[] bullets;
        SpriteRenderer[] bottles;
        SpriteRenderer[] fireGlow;
        SpriteRenderer[] fireCore;
        SpriteRenderer[] blastInk;
        SpriteRenderer[] blastCore;

        Sprite disc;
        Sprite molotov;
        Sprite[] sparkFrames;
        Sprite[] blastFrames;
        float sparkU = 1f;
        float blastU = 1f;
        float discU = 1f;

        void EnsurePools()
        {
            if (tracers != null)
            {
                return;
            }

            disc = ArtDraw.Disc();

            // Final cells are optional: a null entry keeps the procedural disc for that effect.
            Sprite finalMolotov = ArtLibrary.Weapon("molotov");
            molotov = finalMolotov != null ? finalMolotov : ArtDraw.Molotov();

            sparkFrames = new[]
            {
                ArtLibrary.Vfx("vfx_spark_00"),
                ArtLibrary.Vfx("vfx_spark_01"),
                ArtLibrary.Vfx("vfx_spark_02")
            };
            blastFrames = new[]
            {
                ArtLibrary.Vfx("vfx_explosion_00"),
                ArtLibrary.Vfx("vfx_explosion_01"),
                ArtLibrary.Vfx("vfx_explosion_02"),
                ArtLibrary.Vfx("vfx_explosion_03"),
                ArtLibrary.Vfx("vfx_explosion_04"),
                ArtLibrary.Vfx("vfx_explosion_05")
            };
            sparkU = ArtLibrary.VfxUnit(sparkFrames[0]);
            blastU = ArtLibrary.VfxUnit(blastFrames[0]);
            discU = disc != null && disc.bounds.size.x > 0.01f ? disc.bounds.size.x : 1f;

            tracers = new SpriteRenderer[MaxTracers];
            for (int i = 0; i < tracers.Length; i++)
            {
                SpriteRenderer sr = SpriteFactory.CreateQuad(transform, "Tracer", new Vector2(1f, 1.2f), ArtSpec.Window, 2700);
                sr.gameObject.SetActive(false);
                tracers[i] = sr;
            }

            sparks = new SpriteRenderer[MaxSparks];
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i] = NewDisc("Spark", ArtSpec.WhiteHot, 2701);
            }

            bullets = new SpriteRenderer[MaxBullets];
            for (int i = 0; i < bullets.Length; i++)
            {
                bullets[i] = NewDisc("EnemyBullet", ArtSpec.Lantern, 2650);
            }

            bottles = new SpriteRenderer[MaxBottles];
            for (int i = 0; i < bottles.Length; i++)
            {
                bottles[i] = NewSprite("Molotov", molotov, Color.white, 2600);
            }

            fireGlow = new SpriteRenderer[MaxFires];
            fireCore = new SpriteRenderer[MaxFires];
            for (int i = 0; i < MaxFires; i++)
            {
                fireGlow[i] = NewDisc("FireGlow", ArtSpec.Lantern, 30);
                fireCore[i] = NewDisc("FireCore", ArtSpec.Lamp, 31);
            }

            blastInk = new SpriteRenderer[MaxExplosions];
            blastCore = new SpriteRenderer[MaxExplosions];
            for (int i = 0; i < MaxExplosions; i++)
            {
                blastInk[i] = NewDisc("BlastInk", ArtSpec.Ink, 2790);
                blastCore[i] = NewDisc("BlastCore", ArtSpec.Lamp, 2791);
            }
        }

        SpriteRenderer NewDisc(string name, Color color, int order)
        {
            SpriteRenderer sr = NewSprite(name, disc, color, order);
            return sr;
        }

        SpriteRenderer NewSprite(string name, Sprite sprite, Color color, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            go.SetActive(false);
            return sr;
        }

        void OnEnable()
        {
            ArtLibrary.QualityChanged += Rebuild;
        }

        void OnDisable()
        {
            ArtLibrary.QualityChanged -= Rebuild;
        }

        /// <summary>F3 tier switch: drop the cached cells so the next frame re-picks final or procedural.</summary>
        void Rebuild()
        {
            if (tracers == null)
            {
                return;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            tracers = null;
            sparks = null;
            bullets = null;
            bottles = null;
            fireGlow = null;
            fireCore = null;
            blastInk = null;
            blastCore = null;
        }

        /// <summary>Hides every pooled renderer, used when the level is torn down.</summary>
        public void Clear()
        {
            if (tracers == null)
            {
                return;
            }

            HideAll(tracers);
            HideAll(sparks);
            HideAll(bullets);
            HideAll(bottles);
            HideAll(fireGlow);
            HideAll(fireCore);
            HideAll(blastInk);
            HideAll(blastCore);
        }

        static void HideAll(SpriteRenderer[] views)
        {
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                {
                    views[i].gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Picks a painted cell by normalised lifetime, null when the batch has no cells.</summary>
        static Sprite Frame(Sprite[] frames, float t)
        {
            if (frames == null)
            {
                return null;
            }

            int index = Mathf.Clamp(Mathf.FloorToInt(t * frames.Length), 0, frames.Length - 1);
            return frames[index];
        }

        public void Render(SimWorld world)
        {
            EnsurePools();
            if (world == null)
            {
                return;
            }
            RenderTracers(world);
            RenderSparks(world);
            RenderBullets(world);
            RenderBottles(world);
            RenderFires(world);
            RenderExplosions(world);
        }

        void RenderTracers(SimWorld world)
        {
            for (int i = 0; i < tracers.Length; i++)
            {
                if (i >= world.Tracers.Count)
                {
                    tracers[i].gameObject.SetActive(false);
                    continue;
                }

                Tracer tracer = world.Tracers[i];
                SpriteRenderer sr = tracers[i];
                sr.gameObject.SetActive(true);
                // M13: a 1.2 u tracer is barely two pixels at 720p, so the shot read disappeared
                // against the brick. 2.2 u keeps the ink line style but is legible at 1x.
                SpriteFactory.SetSegment(sr, tracer.A, tracer.B, 2.2f);
                Color color = ArtSpec.Window;
                color.a = Mathf.Clamp01(tracer.Life / 0.07f);
                sr.color = color;
            }
        }

        void RenderSparks(SimWorld world)
        {
            for (int i = 0; i < sparks.Length; i++)
            {
                if (i >= world.Sparks.Count)
                {
                    sparks[i].gameObject.SetActive(false);
                    continue;
                }

                Spark spark = world.Sparks[i];
                SpriteRenderer sr = sparks[i];
                sr.gameObject.SetActive(true);
                float t = Mathf.Clamp01(spark.Life / 0.18f);
                Sprite painted = Frame(sparkFrames, 1f - t);
                bool usePainted = painted != null;
                sr.sprite = usePainted ? painted : disc;
                sr.transform.position = new Vector3(spark.Pos.x, spark.Pos.y, 0f);
                float size = Mathf.Max(3f, spark.Size) * (0.6f + (1f - t) * 0.8f);
                float unit = usePainted ? sparkU : discU;
                sr.transform.localScale = new Vector3(size / unit, size / unit, 1f);
                Color color = usePainted ? Color.white : ArtSpec.WhiteHot;
                color.a = t;
                sr.color = color;
            }
        }

        void RenderBullets(SimWorld world)
        {
            for (int i = 0; i < bullets.Length; i++)
            {
                if (i >= world.Bullets.Count)
                {
                    bullets[i].gameObject.SetActive(false);
                    continue;
                }

                SimBullet bullet = world.Bullets[i];
                SpriteRenderer sr = bullets[i];
                sr.gameObject.SetActive(true);
                sr.transform.position = new Vector3(bullet.Pos.x, bullet.Pos.y, 0f);
                float size = bullet.Kind == BulletKind.Shockwave ? 30f : 7f;
                sr.transform.localScale = new Vector3(size, size * 0.85f, 1f);
                sr.color = bullet.Kind == BulletKind.Shockwave ? ArtSpec.Brass : ArtSpec.Lantern;
            }
        }

        void RenderBottles(SimWorld world)
        {
            for (int i = 0; i < bottles.Length; i++)
            {
                if (i >= world.Bottles.Count)
                {
                    bottles[i].gameObject.SetActive(false);
                    continue;
                }

                SimBottle bottle = world.Bottles[i];
                SpriteRenderer sr = bottles[i];
                // M11: hold the bottle in the off hand for the 0.10 s wind-up, then let the
                // projectile sprite appear. The sim trajectory itself is unchanged.
                if (WeaponTable.MolotovLife - bottle.Life < 0.10f)
                {
                    sr.gameObject.SetActive(false);
                    continue;
                }

                sr.gameObject.SetActive(true);
                sr.transform.position = new Vector3(bottle.Pos.x, bottle.Pos.y, 0f);
                float angle = Mathf.Atan2(bottle.Vel.y, bottle.Vel.x) * Mathf.Rad2Deg;
                sr.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
                sr.transform.localScale = new Vector3(1f, 1f, 1f);
            }
        }

        void RenderFires(SimWorld world)
        {
            for (int i = 0; i < MaxFires; i++)
            {
                bool show = i < world.Fires.Count;
                fireGlow[i].gameObject.SetActive(show);
                fireCore[i].gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                FireZone fire = world.Fires[i];
                float fade = Mathf.Clamp01(fire.Life / 0.6f);
                float flicker = 0.92f + Mathf.Sin(fire.Age * 19f + i) * 0.08f;
                float r = fire.Radius * flicker;

                fireGlow[i].transform.position = new Vector3(fire.Pos.x, fire.Pos.y + 7f, 0f);
                fireGlow[i].transform.localScale = new Vector3(r * 2.2f, r * 0.9f, 1f);
                Color glow = ArtSpec.Lantern;
                glow.a = 0.38f * fade;
                fireGlow[i].color = glow;

                fireCore[i].transform.position = new Vector3(fire.Pos.x, fire.Pos.y + 5f, 0f);
                fireCore[i].transform.localScale = new Vector3(r * 1.1f, r * 0.55f, 1f);
                Color core = ArtSpec.Lamp;
                core.a = 0.8f * fade;
                fireCore[i].color = core;
            }
        }

        void RenderExplosions(SimWorld world)
        {
            for (int i = 0; i < MaxExplosions; i++)
            {
                bool show = i < world.Explosions.Count;
                blastInk[i].gameObject.SetActive(show);
                blastCore[i].gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                ExplosionFx blast = world.Explosions[i];
                float t = Mathf.Clamp01(blast.Age / blast.Life);
                float radius = blast.Radius * (0.35f + 0.8f * t);

                Sprite painted = Frame(blastFrames, t);
                bool usePainted = painted != null;
                blastInk[i].gameObject.SetActive(!usePainted);
                blastCore[i].sprite = usePainted ? painted : disc;

                if (!usePainted)
                {
                    blastInk[i].transform.position = new Vector3(blast.Pos.x, blast.Pos.y, 0f);
                    blastInk[i].transform.localScale = new Vector3(radius * 2f + 6f, radius * 2f + 6f, 1f);
                    Color ink = ArtSpec.Ink;
                    ink.a = 0.7f * (1f - t);
                    blastInk[i].color = ink;
                }

                blastCore[i].transform.position = new Vector3(blast.Pos.x, blast.Pos.y, 0f);
                float unit = usePainted ? blastU : discU;
                float d = radius * 2f / unit;
                blastCore[i].transform.localScale = new Vector3(d, d, 1f);
                Color core = usePainted
                    ? Color.white
                    : (t < 0.35f ? ArtSpec.WhiteHot : ArtSpec.Lamp);
                core.a = 0.9f * (1f - t);
                blastCore[i].color = core;
            }
        }
    }
}
