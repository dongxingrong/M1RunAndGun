using System.Collections.Generic;
using UnityEngine;

namespace M0.Sim
{
    public struct BloodDrop
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float R;
        public float Life;
    }

    public struct HitFlash
    {
        public Vector2 Pos;
        public float Life;
    }

    /// <summary>Ground decal or blood pool. Both share the 24 slot FIFO pool (spec 5.1).</summary>
    public struct BloodMark
    {
        public Vector2 Pos;
        public bool IsPool;
        public float Size;
        public float Rot;
        public float Age;
        public float Delay;
    }

    /// <summary>
    /// Deterministic cartoon blood: impact spray, permanent ground decals and the growing pool
    /// that appears 0.35 s after a kill. Ticked at the fixed 60 Hz step with the rest of the sim.
    /// </summary>
    public sealed class BloodSystem
    {
        public readonly List<BloodDrop> Drops = new List<BloodDrop>(64);
        public readonly List<HitFlash> Flashes = new List<HitFlash>(16);
        public readonly List<BloodMark> Marks = new List<BloodMark>(FxConst.DecalCap);

        public float GroundY;
        public CollisionWorld Collision;

        readonly System.Random rng = new System.Random(20260517);

        /// <summary>
        /// Walkable height directly under a point. Falls back to the authored ground line when no
        /// collider is below, so outdoor decals behave exactly like M2.
        /// </summary>
        public float GroundHeight(float x, float fromY)
        {
            if (Collision != null)
            {
                float top;
                float reach = Mathf.Max(0f, fromY - GroundY) + 40f;
                if (Collision.SurfaceTopBelow(new Vector2(x, fromY), reach, out top))
                {
                    return top;
                }
            }

            return GroundY;
        }

        public void Clear()
        {
            Drops.Clear();
            Flashes.Clear();
            Marks.Clear();
        }

        /// <summary>Hit burst: white flash plus 6-9 drops inside a 55 degree cone around the shot.</summary>
        public void Spray(Vector2 point, Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = Vector2.right;
            }

            Flashes.Add(new HitFlash { Pos = point, Life = FxConst.HitFlashLife });

            float baseAngle = Mathf.Atan2(direction.y, direction.x);
            int count = FxConst.DropCountMin + rng.Next(FxConst.DropCountMax - FxConst.DropCountMin + 1);
            for (int i = 0; i < count; i++)
            {
                float spread = ((float)rng.NextDouble() * 2f - 1f) * FxConst.DropSpreadDeg * Mathf.Deg2Rad;
                float angle = baseAngle + spread;
                float speed = FxConst.DropSpeedMin +
                              (float)rng.NextDouble() * (FxConst.DropSpeedMax - FxConst.DropSpeedMin);
                BloodDrop drop = new BloodDrop();
                drop.Pos = point;
                drop.Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
                drop.R = FxConst.DropRadiusMin +
                         (float)rng.NextDouble() * (FxConst.DropRadiusMax - FxConst.DropRadiusMin);
                drop.Life = FxConst.DropLife;
                Drops.Add(drop);
            }
        }

        /// <summary>Queues the death pool; it starts growing 0.35 s later.</summary>
        public void QueuePool(Vector2 feet)
        {
            float ground = GroundHeight(feet.x, feet.y + 2f);
            AddMark(new BloodMark
            {
                Pos = new Vector2(feet.x, ground),
                IsPool = true,
                Size = FxConst.PoolSizeMin + (float)rng.NextDouble() * (FxConst.PoolSizeMax - FxConst.PoolSizeMin),
                Rot = 0f,
                Age = 0f,
                Delay = FxConst.PoolDelay
            });
        }

        void AddMark(BloodMark mark)
        {
            if (Marks.Count >= FxConst.DecalCap)
            {
                // Shared 24 slot FIFO: decals recycle first so a freshly queued pool is never
                // pushed out by the splash of the very same kill.
                int victim = 0;
                for (int i = 0; i < Marks.Count; i++)
                {
                    if (!Marks[i].IsPool)
                    {
                        victim = i;
                        break;
                    }
                }

                Marks.RemoveAt(victim);
            }

            Marks.Add(mark);
        }

        void AddDecal(Vector2 at)
        {
            AddMark(new BloodMark
            {
                Pos = new Vector2(at.x, at.y),
                IsPool = false,
                Size = FxConst.DecalSizeMin +
                       (float)rng.NextDouble() * (FxConst.DecalSizeMax - FxConst.DecalSizeMin),
                Rot = (float)rng.NextDouble() * 360f,
                Age = 0f,
                Delay = 0f
            });
        }

        public void Tick(float dt)
        {
            for (int i = Drops.Count - 1; i >= 0; i--)
            {
                BloodDrop drop = Drops[i];
                drop.Life -= dt;
                drop.Vel.y -= FxConst.DropGravity * dt;
                drop.Pos += drop.Vel * dt;

                float ground = GroundHeight(drop.Pos.x, drop.Pos.y);
                if (drop.Pos.y - drop.R <= ground)
                {
                    AddDecal(new Vector2(drop.Pos.x, ground));
                    Drops.RemoveAt(i);
                }
                else if (drop.Life <= 0f)
                {
                    Drops.RemoveAt(i);
                }
                else
                {
                    Drops[i] = drop;
                }
            }

            for (int i = Flashes.Count - 1; i >= 0; i--)
            {
                HitFlash flash = Flashes[i];
                flash.Life -= dt;
                if (flash.Life <= 0f)
                {
                    Flashes.RemoveAt(i);
                }
                else
                {
                    Flashes[i] = flash;
                }
            }

            for (int i = 0; i < Marks.Count; i++)
            {
                BloodMark mark = Marks[i];
                if (mark.Delay > 0f)
                {
                    mark.Delay -= dt;
                }
                else if (mark.IsPool)
                {
                    mark.Age += dt;
                }

                Marks[i] = mark;
            }
        }

        /// <summary>Pool growth: 0.4 -> 1.0 over 1.2 s with an ease out.</summary>
        public static float PoolScale(BloodMark mark)
        {
            if (!mark.IsPool)
            {
                return 1f;
            }

            float t = Mathf.Clamp01(mark.Age / FxConst.PoolGrowTime);
            float eased = 1f - (1f - t) * (1f - t);
            return 0.4f + 0.6f * eased;
        }
    }
}
