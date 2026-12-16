using UnityEngine;

namespace M0.Sim
{
    /// <summary>Placeholder sound ids. The view synthesises every clip at runtime (Tools-free).</summary>
    public enum SfxId
    {
        Pistol = 0,
        Thompson = 1,
        Shotgun = 2,
        DryFire = 3,
        Impact = 4,
        ImpactMetal = 5,
        ImpactStone = 6,
        Explosion = 7,
        Hurt = 8,
        PickupAmmo = 9,
        PickupMolotov = 10,
        Reload = 11,
        MolotovThrow = 12,
        MolotovBreak = 13,
        GateSlam = 14,
        GateOpen = 15,
        BossRoar = 16,
        BossDown = 17,
        EnemyDeath = 18
    }

    /// <summary>Particle burst ids consumed by ParticleFx.</summary>
    public enum ParticleKind
    {
        Muzzle = 0,
        ImpactWood = 1,
        ImpactMetal = 2,
        ImpactStone = 3,
        ImpactFlesh = 4,
        Explosion = 5,
        Dust = 6,
        Splash = 7
    }

    public struct SfxEvent
    {
        public SfxId Id;
        public Vector2 Pos;
        public float Volume;
    }

    public struct ParticleEvent
    {
        public ParticleKind Kind;
        public Vector2 Pos;
        public Vector2 Dir;
        public int Count;
        public float Scale;
    }
}
