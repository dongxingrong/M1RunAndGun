using UnityEngine;

namespace M0.Sim
{
    public enum PropKind
    {
        Crate = 0,
        Barrel = 1
    }

    /// <summary>
    /// Destructible cover. Crates are pure blockers, barrels chain explode. Both live in the
    /// simulation and are only mirrored by a view, so damage, chain reactions and the 24 decal
    /// budget all stay deterministic.
    /// </summary>
    public sealed class SimProp
    {
        public readonly PropKind Kind;
        public readonly Vector2 Size;

        public Vector2 Pos;
        public float Hp;
        public float MaxHp;
        public bool Broken;
        public bool Exploded;
        public bool FuseLit;
        public float FuseT;
        public float ShakeT;

        public SimProp(PropKind kind, Vector2 pos, Vector2 size)
        {
            Kind = kind;
            Pos = pos;
            Size = size;
            MaxHp = kind == PropKind.Barrel ? FxConst.BarrelHp : FxConst.CrateHp;
            Hp = MaxHp;
        }

        public Rect Rect
        {
            get { return new Rect(Pos.x - Size.x * 0.5f, Pos.y, Size.x, Size.y); }
        }

        public bool IsBarrel { get { return Kind == PropKind.Barrel; } }

        public void Tick(float dt)
        {
            ShakeT = Mathf.Max(0f, ShakeT - dt);
            if (FuseLit && !Exploded)
            {
                FuseT -= dt;
            }
        }

        /// <summary>Returns true when this hit destroyed the prop.</summary>
        public bool ApplyDamage(float amount)
        {
            if (Broken)
            {
                return false;
            }

            Hp = Mathf.Max(0f, Hp - amount);
            ShakeT = 0.12f;
            if (Hp > 0f)
            {
                return false;
            }

            Broken = true;
            if (IsBarrel)
            {
                FuseLit = true;
                FuseT = FxConst.BarrelFuse;
            }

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
