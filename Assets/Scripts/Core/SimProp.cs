using UnityEngine;

namespace M0.Sim
{
    /// <summary>
    /// Destructible material tier. M3 splits cover into four grades so the same hit reads
    /// differently: wood splinters, metal throws sparks, masonry coughs dust and explosives
    /// chain with a short fuse.
    /// </summary>
    public enum PropTier
    {
        Wood = 0,
        Metal = 1,
        Masonry = 2,
        Explosive = 3
    }

    /// <summary>Silhouette used by the view; the tier decides health and hit presentation.</summary>
    public enum PropShape
    {
        Crate = 0,
        Barrel = 1,
        Locker = 2,
        Block = 3
    }

    /// <summary>
    /// Destructible cover. Every tier lives in the simulation and is only mirrored by a view, so
    /// damage, chain reactions, drops and the 24 decal budget all stay deterministic.
    /// </summary>
    public sealed class SimProp
    {
        public readonly PropTier Tier;
        public readonly PropShape Shape;
        public readonly Vector2 Size;

        public Vector2 Pos;
        public float Hp;
        public float MaxHp;
        public bool Broken;
        public bool Exploded;
        public bool FuseLit;
        public float FuseT;
        public float ShakeT;
        public float FlashT;
        public bool DropRolled;

        public SimProp(PropTier tier, PropShape shape, Vector2 pos, Vector2 size)
        {
            Tier = tier;
            Shape = shape;
            Pos = pos;
            Size = size;
            MaxHp = TierHp(tier);
            Hp = MaxHp;
        }

        public static float TierHp(PropTier tier)
        {
            switch (tier)
            {
                case PropTier.Metal:
                    return FxConst.MetalHp;
                case PropTier.Masonry:
                    return FxConst.MasonryHp;
                case PropTier.Explosive:
                    return FxConst.ExplosiveHp;
                default:
                    return FxConst.CrateHp;
            }
        }

        public Rect Rect
        {
            get { return new Rect(Pos.x - Size.x * 0.5f, Pos.y, Size.x, Size.y); }
        }

        public bool IsExplosive { get { return Tier == PropTier.Explosive; } }

        public void Tick(float dt)
        {
            ShakeT = Mathf.Max(0f, ShakeT - dt);
            FlashT = Mathf.Max(0f, FlashT - dt);
            if (FuseLit && !Exploded)
            {
                FuseT -= dt;
            }
        }

        /// <summary>Returns true when this hit destroyed the prop.</summary>
        public bool ApplyDamage(float amount)
        {
            if (Broken || FuseLit)
            {
                return false;
            }

            Hp = Mathf.Max(0f, Hp - amount);
            ShakeT = 0.12f;
            FlashT = 0.1f;
            if (Hp > 0f)
            {
                return false;
            }

            if (IsExplosive)
            {
                // The drum keeps its collider until the fuse burns down, so it can still block a
                // dodge and the team can see the warning stripe blink.
                FuseLit = true;
                FuseT = FxConst.BarrelFuse;
                return true;
            }

            Broken = true;
            return true;
        }

        public void Ignite(float delay)
        {
            if (Broken || FuseLit)
            {
                return;
            }

            FuseLit = true;
            FuseT = delay;
        }
    }
}
