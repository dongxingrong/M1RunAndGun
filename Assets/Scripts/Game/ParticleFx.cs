using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Pooled placeholder particles fed by Simulation particle events. Everything is a rotated quad
    /// or a painted disc, so muzzle flashes, wood splinters, metal sparks, stone dust, blood mist
    /// and blast smoke need no external texture or ParticleSystem asset.
    /// </summary>
    public sealed class ParticleFx : MonoBehaviour
    {
        const int MaxParticles = 240;
        const int Order = 2760;

        struct Particle
        {
            public bool Active;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
            public float Life;
            public float Size;
            public float Rot;
            public float Spin;
            public float Gravity;
            public float Drag;
            public Color Color;
            public int Sprite;
        }

        Particle[] particles;
        SpriteRenderer[] views;
        Sprite disc;
        Sprite star;
        Sprite[] muzzleFrames;
        float muzzleU = 1f;
        float starU = 1f;
        readonly System.Random rng = new System.Random(9001);

        void EnsurePools()
        {
            if (particles != null)
            {
                return;
            }

            disc = ArtDraw.Disc();
            star = ArtDraw.Star();
            muzzleFrames = new[]
            {
                ArtLibrary.Vfx("vfx_muzzle_00"),
                ArtLibrary.Vfx("vfx_muzzle_01"),
                ArtLibrary.Vfx("vfx_muzzle_02")
            };
            muzzleU = ArtLibrary.VfxUnit(muzzleFrames[0]);
            starU = star != null && star.bounds.size.x > 0.01f ? star.bounds.size.x : 1f;
            particles = new Particle[MaxParticles];
            views = new SpriteRenderer[MaxParticles];
            for (int i = 0; i < MaxParticles; i++)
            {
                SpriteRenderer sr = SpriteFactory.CreateQuad(transform, "P", new Vector2(1f, 1f), Color.white, Order);
                sr.sprite = disc;
                sr.gameObject.SetActive(false);
                views[i] = sr;
            }
        }

        /// <summary>Drops every live particle, used when a new stage is built.</summary>
        public void Clear()
        {
            if (particles == null)
            {
                return;
            }

            for (int i = 0; i < particles.Length; i++)
            {
                particles[i].Active = false;
                if (views[i] != null)
                {
                    views[i].gameObject.SetActive(false);
                }
            }
        }

        void OnEnable()
        {
            ArtLibrary.QualityChanged += Rebuild;
        }

        void OnDisable()
        {
            ArtLibrary.QualityChanged -= Rebuild;
        }

        void Rebuild()
        {
            if (particles == null)
            {
                return;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            particles = null;
            views = null;
        }

        public void Consume(IList<ParticleEvent> events)
        {
            EnsurePools();
            if (events == null)
            {
                return;
            }

            for (int i = 0; i < events.Count; i++)
            {
                Spawn(events[i]);
            }
        }

        void Spawn(ParticleEvent e)
        {
            switch (e.Kind)
            {
                case ParticleKind.Muzzle:
                    SpawnMuzzle(e);
                    break;
                case ParticleKind.ImpactWood:
                    SpawnShards(e, ArtSpec.WoodLt, ArtSpec.Wood, 500f);
                    break;
                case ParticleKind.ImpactMetal:
                    SpawnSparks(e);
                    break;
                case ParticleKind.ImpactStone:
                    SpawnDust(e, ArtSpec.Paper2, 0.55f);
                    SpawnShards(e, ArtSpec.BrickLt, ArtSpec.BrickDk, 600f);
                    break;
                case ParticleKind.ImpactFlesh:
                    SpawnShards(e, ArtSpec.BloodLt, ArtSpec.BloodDk, 760f);
                    break;
                case ParticleKind.Explosion:
                    SpawnBlast(e);
                    break;
                case ParticleKind.Dust:
                    SpawnDust(e, ArtSpec.Smoke, 0.6f);
                    break;
                default:
                    SpawnShards(e, ArtSpec.Lamp, ArtSpec.Lantern, 620f);
                    break;
            }
        }

        void SpawnMuzzle(ParticleEvent e)
        {
            int count = Mathf.Max(1, e.Count / 3);
            for (int i = 0; i < count; i++)
            {
                Particle p = New();
                p.Pos = e.Pos;
                p.Vel = e.Dir * (18f + Rand(26f));
                p.Life = 0.06f + Rand(0.04f);
                p.Size = (14f + Rand(12f)) * e.Scale;
                p.Rot = Mathf.Atan2(e.Dir.y, e.Dir.x) * Mathf.Rad2Deg;
                p.Spin = 0f;
                p.Gravity = 0f;
                p.Drag = 0f;
                p.Color = i == 0 ? ArtSpec.WhiteHot : ArtSpec.Lamp;
                p.Sprite = 1;
                Store(p);
            }

            for (int i = 0; i < 3; i++)
            {
                Particle p = New();
                p.Pos = e.Pos;
                p.Vel = Rotate(e.Dir, Rand(70f) - 35f) * (70f + Rand(90f));
                p.Life = 0.1f + Rand(0.08f);
                p.Size = 1.6f + Rand(1.6f);
                p.Rot = 0f;
                p.Spin = 0f;
                p.Gravity = 240f;
                p.Drag = 0f;
                p.Color = ArtSpec.Lamp;
                p.Sprite = 0;
                Store(p);
            }
        }

        void SpawnShards(ParticleEvent e, Color light, Color dark, float gravity)
        {
            int count = Mathf.Max(2, e.Count);
            for (int i = 0; i < count; i++)
            {
                Particle p = New();
                p.Pos = e.Pos + new Vector2(Rand(6f) - 3f, Rand(6f) - 3f);
                p.Vel = Rotate(e.Dir, Rand(100f) - 50f) * (60f + Rand(150f)) + new Vector2(0f, 40f);
                p.Life = 0.3f + Rand(0.3f);
                p.Size = (1.6f + Rand(2.6f)) * e.Scale;
                p.Rot = Rand(360f);
                p.Spin = (Rand(500f) - 250f);
                p.Gravity = gravity;
                p.Drag = 0.6f;
                p.Color = i % 3 == 0 ? dark : light;
                p.Sprite = 0;
                Store(p);
            }
        }

        void SpawnSparks(ParticleEvent e)
        {
            int count = Mathf.Max(3, e.Count);
            for (int i = 0; i < count; i++)
            {
                Particle p = New();
                p.Pos = e.Pos;
                p.Vel = Rotate(e.Dir, Rand(120f) - 60f) * (110f + Rand(190f));
                p.Life = 0.14f + Rand(0.16f);
                p.Size = 1.1f + Rand(2.1f);
                p.Rot = 0f;
                p.Spin = 0f;
                p.Gravity = 380f;
                p.Drag = 0f;
                p.Color = i % 2 == 0 ? ArtSpec.WhiteHot : ArtSpec.Brass;
                p.Sprite = 0;
                Store(p);
            }
        }

        void SpawnDust(ParticleEvent e, Color color, float alpha)
        {
            int count = Mathf.Max(2, e.Count / 2);
            for (int i = 0; i < count; i++)
            {
                Particle p = New();
                p.Pos = e.Pos + new Vector2(Rand(14f) - 7f, Rand(10f));
                p.Vel = new Vector2(Rand(50f) - 25f, 14f + Rand(44f));
                p.Life = 0.42f + Rand(0.42f);
                p.Size = (4f + Rand(7f)) * e.Scale;
                p.Rot = 0f;
                p.Spin = 0f;
                p.Gravity = -20f;
                p.Drag = 1.4f;
                p.Color = new Color(color.r, color.g, color.b, alpha);
                p.Sprite = 2;
                Store(p);
            }
        }

        void SpawnBlast(ParticleEvent e)
        {
            for (int i = 0; i < 8; i++)
            {
                Particle p = New();
                p.Pos = e.Pos + new Vector2(Rand(28f) - 14f, Rand(24f) - 8f);
                p.Vel = new Vector2(Rand(120f) - 60f, 30f + Rand(110f));
                p.Life = 0.4f + Rand(0.4f);
                p.Size = (7f + Rand(9f)) * e.Scale;
                p.Rot = 0f;
                p.Spin = 0f;
                p.Gravity = -30f;
                p.Drag = 1.5f;
                p.Color = new Color(ArtSpec.Smoke.r, ArtSpec.Smoke.g, ArtSpec.Smoke.b, 0.5f);
                p.Sprite = 2;
                Store(p);
            }

            for (int i = 0; i < 10; i++)
            {
                Particle p = New();
                p.Pos = e.Pos;
                p.Vel = Rotate(Vector2.up, Rand(360f)) * (100f + Rand(260f));
                p.Life = 0.18f + Rand(0.3f);
                p.Size = 2f + Rand(3f);
                p.Rot = 0f;
                p.Spin = 0f;
                p.Gravity = 420f;
                p.Drag = 0f;
                p.Color = i % 3 == 0 ? ArtSpec.WhiteHot : ArtSpec.Lamp;
                p.Sprite = 0;
                Store(p);
            }
        }

        Particle New()
        {
            Particle p = new Particle();
            p.Active = true;
            p.Drag = 0f;
            return p;
        }

        void Store(Particle p)
        {
            for (int i = 0; i < particles.Length; i++)
            {
                if (!particles[i].Active)
                {
                    particles[i] = p;
                    return;
                }
            }
        }

        public void Tick(float dt)
        {
            EnsurePools();
            for (int i = 0; i < particles.Length; i++)
            {
                Particle p = particles[i];
                if (!p.Active)
                {
                    views[i].gameObject.SetActive(false);
                    continue;
                }

                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Active = false;
                    particles[i] = p;
                    views[i].gameObject.SetActive(false);
                    continue;
                }

                p.Vel.y -= p.Gravity * dt;
                if (p.Drag > 0f)
                {
                    p.Vel *= Mathf.Max(0f, 1f - p.Drag * dt);
                }

                p.Pos += p.Vel * dt;
                p.Rot += p.Spin * dt;
                particles[i] = p;

                float t = p.Age / p.Life;
                SpriteRenderer sr = views[i];
                sr.gameObject.SetActive(true);
                bool painted = false;
                if (p.Sprite == 1)
                {
                    Sprite cell = MuzzleFrame(t);
                    if (cell != null)
                    {
                        sr.sprite = cell;
                        painted = true;
                    }
                    else
                    {
                        sr.sprite = star;
                    }
                }
                else
                {
                    sr.sprite = disc;
                }

                sr.transform.position = new Vector3(p.Pos.x, p.Pos.y, 0f);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, p.Rot);
                float size = p.Size * (p.Sprite == 2 ? 1f + t * 0.8f : 1f);
                // Painted cells span muzzleU units, the procedural star spans starU (8 u). Dividing
                // by the sprite that is actually on screen keeps both paths the same world size;
                // the old code scaled the 8 u star by the raw design size and drew it 8x too big.
                float scale = size / (painted ? muzzleU : starU);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                Color c = p.Color;
                c.a *= 1f - t;
                sr.color = painted ? new Color(1f, 1f, 1f, c.a) : c;
            }
        }

        float Rand(float max)
        {
            return (float)rng.NextDouble() * max;
        }

        /// <summary>Muzzle cell for the current lifetime, null when only the procedural star exists.</summary>
        Sprite MuzzleFrame(float t)
        {
            if (muzzleFrames == null)
            {
                return null;
            }

            int index = Mathf.Clamp(Mathf.FloorToInt(t * muzzleFrames.Length), 0, muzzleFrames.Length - 1);
            return muzzleFrames[index];
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
