using UnityEngine;

namespace M0.Sim
{
    /// <summary>
    /// Movement tuning, authored in design units (u). Since M1 the world uses 1 Unity unit = 1 u
    /// (640x360 design canvas, ground line at design y = 318 which is world y = 0), so the numbers
    /// from the reference prototype are used verbatim: run 162 u/s, jump peak ~62 u, gravity
    /// 1000 u/s^2, max fall 680 u/s, coyote 0.1 s, dash 430 u/s for 0.17 s.
    /// </summary>
    public static class SimConst
    {
        public const float PixelsPerUnit = 1f;
        public const float TickRate = 60f;
        public const float Dt = 1f / TickRate;

        /// <summary>
        /// Build scope switch. Co-op (P2 join, downed/rescue, co-op HUD, results column and the
        /// enemy HP / damage scaling) is hidden for the current single player milestone; the code
        /// stays behind this one flag, so restoring P2 means flipping it back to true.
        /// </summary>
        public const bool CoopEnabled = false;

        // Run
        public const float MoveSpeed = 162f / PixelsPerUnit;
        public const float GroundAccel = 2600f / PixelsPerUnit;
        public const float GroundDecel = 3200f / PixelsPerUnit;
        public const float AirAccel = 1600f / PixelsPerUnit;

        // Jump
        public const float JumpSpeed = 352f / PixelsPerUnit;
        public const float DoubleJumpScale = 0.92f;
        public const float Gravity = 1000f / PixelsPerUnit;
        public const float FallGravityScale = 1.35f;
        public const float MaxFall = 680f / PixelsPerUnit;
        public const float CoyoteTime = 0.1f;
        public const float JumpBufferTime = 0.12f;

        /// <summary>
        /// Half a gravity step compensates semi-implicit Euler integration, so the measured jump
        /// peak really is the 62 u the analytic numbers promise.
        /// </summary>
        public const float JumpImpulseBoost = Gravity * Dt * 0.5f;

        // Dash
        public const float DashSpeed = 430f / PixelsPerUnit;
        public const float DashTime = 0.17f;
        public const float DashCooldown = 1.25f;

        // Roll
        public const float RollSpeed = 250f / PixelsPerUnit;
        public const float RollTime = 0.4f;
        public const float RollCooldown = 0.45f;

        // Gun
        public const float FireInterval = 0.13f;
        public const float BulletDamage = 12f;
        public const float BulletRange = 420f / PixelsPerUnit;

        // Collision skin, keeps the kinematic box clear of surfaces
        public const float Skin = 0.01f;

        // Co-op: downed state, revive and checkpoint respawn.
        public const float ReviveRange = 46f;
        public const float ReviveTime = 2.2f;
        public const float BleedOutTime = 26f;
        public const float RespawnDelay = 1.2f;
        public const float WipeRespawnTime = 2.5f;
        public const float HurtInvuln = 0.4f;
        public const float CorpseFade = 2.5f;
        public const float CheckpointHeal = 0.35f;

        // M3 drops: enemies and breakable cover hand out ammo / molotovs, capped by the slot
        // reserve maximum and the 4 bottle carry limit.
        public const float PickupRadius = 30f;
        public const float PickupLifetime = 45f;
        public const float PickupAmmoFraction = 0.15f;
        public const float EnemyAmmoChance = 0.22f;
        public const float EnemyMolotovChance = 0.08f;
        public const float WoodAmmoChance = 0.35f;
        public const float WoodMolotovChance = 0.12f;
        public const float MetalAmmoChance = 0.25f;
        public const float MetalMolotovChance = 0.08f;
        public const float MasonryAmmoChance = 0.20f;
        public const float MasonryMolotovChance = 0.06f;
        public const float PickupToastTime = 1.5f;
        public const float PickupPromptTime = 0.2f;
        public const float GateToastTime = 2.2f;

        /// <summary>
        /// How far past the gate the whole party has to be before it slams shut. 44 u clears the
        /// 56 u thick portcullis plus half a player body, so it never closes on top of someone.
        /// </summary>
        public const float GateCloseMargin = 44f;

        // Hit boxes stay gameplay sized, the 64 u sprite never scales the collider (spec 2.1).
        public static readonly Vector2 PlayerSize = new Vector2(24f, 56f);
        public static readonly Vector2 PuppetSize = new Vector2(22f, 50f);
        public static readonly Vector2 IjaSize = new Vector2(24f, 52f);
        public static readonly Vector2 HeavySize = new Vector2(30f, 58f);
        public static readonly Vector2 BossSize = new Vector2(36f, 88f);
        public static readonly Vector2 DogSize = new Vector2(44f, 22f);
        public static readonly Vector2 DummySize = new Vector2(22f, 50f);

        public static readonly Vector2[] Aim8 =
        {
            new Vector2(1f, 0f),
            new Vector2(0.7071f, 0.7071f),
            new Vector2(0f, 1f),
            new Vector2(-0.7071f, 0.7071f),
            new Vector2(-1f, 0f),
            new Vector2(-0.7071f, -0.7071f),
            new Vector2(0f, -1f),
            new Vector2(0.7071f, -0.7071f)
        };

        /// Snap an arbitrary direction to the 8-way aim wheel.
        public static Vector2 Snap8(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.0001f)
            {
                return Vector2.right;
            }

            float angle = Mathf.Atan2(dir.y, dir.x);
            float step = Mathf.PI * 0.25f;
            int index = Mathf.RoundToInt(angle / step);
            index %= 8;
            if (index < 0)
            {
                index += 8;
            }

            return Aim8[index];
        }
    }

    /// <summary>
    /// Cartoon combat FX numbers (spec section 5). Kept next to the movement tuning so the whole
    /// "feel" of the game can be audited from two files.
    /// </summary>
    public static class FxConst
    {
        // blood drops
        public const float DropGravity = 900f;
        public const float DropLife = 0.35f;
        public const float DropSpeedMin = 180f;
        public const float DropSpeedMax = 320f;
        public const float DropRadiusMin = 1.2f;
        public const float DropRadiusMax = 2.6f;
        public const float DropInk = 1.2f;
        public const int DropCountMin = 6;
        public const int DropCountMax = 9;
        public const float DropSpreadDeg = 55f;

        // white hit flash: 2 frames at 30 fps
        public const float HitFlashLife = 0.066f;
        public const float HitFlashRadius = 7f;

        // ground decals. M13: the old 24..40 u splats and 30..60 u pools were up to twice the
        // player body, so a few hits buried the door and the enemy standing in it.
        public const float DecalSizeMin = 16f;
        public const float DecalSizeMax = 26f;
        public const int DecalCap = 24;

        // blood pool
        public const float PoolDelay = 0.35f;
        public const float PoolSizeMin = 20f;
        public const float PoolSizeMax = 36f;
        public const float PoolGrowTime = 1.2f;

        // hurt radial rays. M13: 340 u reached past every screen corner and washed the whole
        // playfield red, so the outer radius is pulled back to a readable vignette.
        public const float HurtRayTime = 0.25f;
        public const int HurtRayCount = 16;
        public const float HurtRayInner = 95f;
        public const float HurtRayOuter = 260f;
        public const float HurtRayWidth = 2f;
        public const float HurtRayJitter = 6f;

        // kill feedback
        public const float KillHitStop = 0.06f;
        public const float KillFlashLife = 0.02f;
        public const float KillFlashAlpha = 0.12f;

        // destructibles and explosions
        public const float CrateHp = 45f;
        public const float MetalHp = 95f;
        public const float MasonryHp = 170f;
        public const float ExplosiveHp = 22f;
        public const float BarrelRadius = 92f;
        public const float BarrelDamage = 46f;
        public const float BarrelFuse = 0.1f;
        public const float ExplosionLife = 0.32f;
        public const float FireFlicker = 0.12f;

        // boss shockwave
        public const float ShockwaveLife = 2.2f;
        public const float ShockwaveSpeed = 420f;
        public const float ShockwaveDamage = 14f;
    }
}
