using UnityEngine;

namespace M0.Sim
{
    public enum BulletKind
    {
        Shot = 0,
        Shockwave = 1
    }

    /// <summary>Enemy projectile. Player fire is hitscan, enemy fire is dodgeable.</summary>
    public struct SimBullet
    {
        public Vector2 Pos;
        public Vector2 PrevPos;
        public Vector2 Vel;
        public float Damage;
        public float Life;
        public float Radius;
        public BulletKind Kind;
    }

    /// <summary>Burning ground left by a molotov. Damages enemies only, never co-op partners.</summary>
    public sealed class FireZone
    {
        public Vector2 Pos;
        public float Radius;
        public float Life;
        public float Age;
        public float Dps;

        public FireZone(Vector2 pos, float radius, float life, float dps)
        {
            Pos = pos;
            Radius = radius;
            Life = life;
            Dps = dps;
        }
    }

    /// <summary>Visual ring produced by a barrel blast; the sim only stores the numbers.</summary>
    public struct ExplosionFx
    {
        public Vector2 Pos;
        public float Radius;
        public float Life;
        public float Age;
    }

    /// <summary>Thrown molotov before it shatters into a fire zone.</summary>
    public struct SimBottle
    {
        public Vector2 Pos;
        public Vector2 PrevPos;
        public Vector2 Vel;
        public float Life;
    }
}
