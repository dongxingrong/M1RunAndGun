using UnityEngine;

namespace M0.Sim
{
    public enum PickupKind
    {
        Ammo = 0,
        Molotov = 1
    }

    /// <summary>
    /// Ground drop created by enemies and non-explosive props. The simulation owns the pop-out arc
    /// and the carry-cap check; the view only draws the crate / bottle and the bob.
    /// </summary>
    public sealed class SimPickup
    {
        public PickupKind Kind;
        public Vector2 Pos;
        public Vector2 Vel;
        public float Age;
        public float Life = SimConst.PickupLifetime;
        public bool Landed;

        public SimPickup(PickupKind kind, Vector2 pos, Vector2 vel)
        {
            Kind = kind;
            Pos = pos;
            Vel = vel;
        }

        public float BobOffset
        {
            get { return Landed ? Mathf.Sin(Age * 4.2f + Pos.x * 0.05f) * 2.2f : 0f; }
        }
    }
}
