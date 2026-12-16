using UnityEngine;

namespace M0.Sim
{
    public enum WeaponId
    {
        Pistol = 0,
        Thompson = 1,
        Shotgun = 2
    }

    /// <summary>
    /// Data for one of the three gun slots. Every weapon keeps its own magazine and reserve, so
    /// switching never shares ammo. Values are tuned against the 100 HP player / 90-1400 HP enemies.
    /// </summary>
    public sealed class WeaponDef
    {
        public readonly WeaponId Id;
        public readonly string Name;
        public readonly string ArtId;
        public readonly float Damage;
        public readonly int Pellets;
        public readonly float SpreadDeg;
        public readonly float Interval;
        public readonly float ReloadTime;
        public readonly int MagSize;
        public readonly int ReserveMax;
        public readonly float Range;
        public readonly bool Auto;

        public WeaponDef(WeaponId id, string name, string artId, float damage, int pellets, float spreadDeg,
            float interval, float reloadTime, int magSize, int reserveMax, float range, bool auto)
        {
            Id = id;
            Name = name;
            ArtId = artId;
            Damage = damage;
            Pellets = pellets;
            SpreadDeg = spreadDeg;
            Interval = interval;
            ReloadTime = reloadTime;
            MagSize = magSize;
            ReserveMax = reserveMax;
            Range = range;
            Auto = auto;
        }
    }

    /// <summary>
    /// Weapon table plus the molotov numbers. The molotov is a thrown area denial tool, not a fourth
    /// gun slot: it has its own count and cooldown and never consumes gun ammo.
    /// </summary>
    public static class WeaponTable
    {
        public static readonly WeaponDef Pistol = new WeaponDef(
            WeaponId.Pistol, "MAUSER", "mauser", 18f, 1, 0f, 0.26f, 1.0f, 12, 150, 430f, false);

        public static readonly WeaponDef Thompson = new WeaponDef(
            WeaponId.Thompson, "THOMPSON", "mp18", 10f, 1, 2.4f, 0.085f, 1.5f, 30, 300, 400f, true);

        public static readonly WeaponDef Shotgun = new WeaponDef(
            WeaponId.Shotgun, "ARISAKA", "arisa", 11f, 7, 8.5f, 0.7f, 1.9f, 6, 60, 240f, false);

        public static readonly WeaponDef[] All = { Pistol, Thompson, Shotgun };

        public const int MolotovMax = 4;
        public const float MolotovCooldown = 0.9f;
        public const float MolotovGravity = 900f;
        public const float MolotovSpeedX = 250f;
        public const float MolotovSpeedY = 300f;
        public const float MolotovLife = 2.2f;
        public const float FireRadius = 58f;
        public const float FireLife = 4f;
        public const float FireDps = 24f;

        public static WeaponDef BySlot(int slot)
        {
            if (slot < 0 || slot >= All.Length)
            {
                return Pistol;
            }

            return All[slot];
        }
    }
}
