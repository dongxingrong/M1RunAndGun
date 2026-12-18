using UnityEngine;

namespace M0.Sim
{
    public enum EnemyKind
    {
        Thrall = 0,
        Gunner = 1,
        Hound = 2,
        Knifer = 3,
        Boss = 4,
        EliteGunner = 5,
        Boss2 = 6,
        HeavyGunner = 7,
        Boss3 = 8
    }

    public enum EnemyState
    {
        Idle,
        Walk,
        Windup,
        Strike,
        Recover,
        Aim,
        Stun,
        Dead
    }

    enum BossAction
    {
        None,
        ChargeWind,
        Charge,
        CleaveWind,
        SlamWind,
        BurstWind,
        BurstFire,
        Reload,
        Vent,
        SpreadWind,
        SlideWind,
        Slide,
        ShoveWind,
        Recover
    }

    /// <summary>
    /// M2 enemy. Four mook archetypes plus the butcher boss, all driven by the same fixed step as
    /// the player. Enemies use the kinematic collision queries only, never Rigidbody2D.
    ///
    /// Thrall       (puppet)  slow melee, closes distance and telegraphs a swing.
    /// Gunner       (ija)     keeps 110-230 u, fires slow projectiles the player can dodge.
    /// Hound        (dog)     fast charger, crosses the screen and telegraphs with a crouch.
    /// Knifer       (spy)     quick low damage melee that pressures the player.
    /// Boss         (boss)    two phases, rear weak spot (x2.5), wall crash stun (x2) output window.
    /// EliteGunner  (ijaspy)  stage 2 mook: three round bursts, more hp, keeps 120-260 u.
    /// Boss2        (boss)    stage 2 dockmaster: twin Thompson bursts, stomp shockwave, two phases.
    /// HeavyGunner  (ija)     stage 3 mook: armored from the front, five round LMG bursts, slow.
    /// Boss3        (boss)    stage 3 overseer: three phases, an exposed core vent window and
    ///                        summons instead of a charge, so it shares no move with either boss.
    /// </summary>
    public sealed class SimEnemy
    {
        public readonly EnemyKind Kind;
        public readonly Vector2 Size;

        public Vector2 Pos;
        public Vector2 PrevPos;
        public Vector2 Vel;

        public int Facing = -1;
        public float Hp;
        public float MaxHp;
        public float DamageScale = 1f;

        public EnemyState State = EnemyState.Idle;
        public float StateT;
        public float AttackCd;
        public float HitFlash;
        public float ShakeT;
        public float StaggerT;
        public float ContactCd;
        public bool OnGround;

        public bool Dead;
        public float DeadT;
        public bool PoolQueued;
        public Vector2 LastHitDir = Vector2.right;
        public int Hits;

        // burst fire shared by the elite gunner and the dockmaster
        public int BurstLeft;
        public float BurstT;
        public int GunSide = 1;

        // boss only
        public readonly bool IsBoss;
        public int Phase = 1;
        public float StunT;
        public float BackHitT;
        public float ChargeCd;
        public float SlamCd;
        public float ChargeSpeed;
        public float WalkSpeed;
        public bool ChargeHit;

        // stage 3 boss: the core is the only weak spot, so it is a simulated state, not a visual.
        public bool CoreOpen;
        public float CoreT;
        public float SlideCd;
        public float ShoveCd;
        public float SpreadCd;

        BossAction action;

        public static SimEnemy Create(EnemyKind kind, Vector2 pos)
        {
            return new SimEnemy(kind, pos);
        }

        SimEnemy(EnemyKind kind, Vector2 pos)
        {
            Kind = kind;
            Pos = pos;
            PrevPos = pos;
            IsBoss = kind == EnemyKind.Boss || kind == EnemyKind.Boss2 || kind == EnemyKind.Boss3;

            switch (kind)
            {
                case EnemyKind.Gunner:
                    Size = SimConst.IjaSize;
                    MaxHp = 100f;
                    WalkSpeed = 48f;
                    break;
                case EnemyKind.EliteGunner:
                    Size = SimConst.IjaSize;
                    MaxHp = 170f;
                    WalkSpeed = 62f;
                    break;
                case EnemyKind.HeavyGunner:
                    Size = SimConst.HeavySize;
                    MaxHp = 300f;
                    WalkSpeed = 44f;
                    break;
                case EnemyKind.Hound:
                    Size = SimConst.DogSize;
                    MaxHp = 80f;
                    WalkSpeed = 96f;
                    ChargeSpeed = 340f;
                    break;
                case EnemyKind.Knifer:
                    Size = SimConst.IjaSize;
                    MaxHp = 75f;
                    WalkSpeed = 118f;
                    break;
                case EnemyKind.Boss:
                    Size = SimConst.BossSize;
                    MaxHp = 2000f;
                    WalkSpeed = 72f;
                    ChargeSpeed = 470f;
                    break;
                case EnemyKind.Boss2:
                    Size = SimConst.BossSize;
                    MaxHp = 2400f;
                    WalkSpeed = 66f;
                    ChargeSpeed = 400f;
                    break;
                case EnemyKind.Boss3:
                    Size = SimConst.BossSize;
                    MaxHp = 3200f;
                    WalkSpeed = 58f;
                    ChargeSpeed = 560f;
                    break;
                default:
                    Size = SimConst.PuppetSize;
                    MaxHp = 120f;
                    WalkSpeed = 62f;
                    break;
            }

            Hp = MaxHp;
        }

        public string ArtId
        {
            get
            {
                switch (Kind)
                {
                    case EnemyKind.Gunner:
                        return "ija";
                    case EnemyKind.EliteGunner:
                        return "ijaspy";
                    case EnemyKind.HeavyGunner:
                        return "ija";
                    case EnemyKind.Hound:
                        return "dog";
                    case EnemyKind.Knifer:
                        return "spy";
                    case EnemyKind.Boss:
                    case EnemyKind.Boss2:
                    case EnemyKind.Boss3:
                        return "boss";
                    default:
                        return "puppet";
                }
            }
        }

        public bool IsElite { get { return Kind == EnemyKind.EliteGunner; } }

        public bool IsDockmaster { get { return Kind == EnemyKind.Boss2; } }

        public bool IsHeavy { get { return Kind == EnemyKind.HeavyGunner; } }

        public bool IsOverseer { get { return Kind == EnemyKind.Boss3; } }

        public Rect Rect
        {
            get { return new Rect(Pos.x - Size.x * 0.5f, Pos.y, Size.x, Size.y); }
        }

        public bool Alive { get { return !Dead && Hp > 0f; } }

        public void Tick(float dt, SimWorld world)
        {
            PrevPos = Pos;
            HitFlash = Mathf.Max(0f, HitFlash - dt);
            ShakeT = Mathf.Max(0f, ShakeT - dt);
            BackHitT = Mathf.Max(0f, BackHitT - dt);
            AttackCd = Mathf.Max(0f, AttackCd - dt);
            ContactCd = Mathf.Max(0f, ContactCd - dt);

            if (Dead)
            {
                DeadT += dt;
                State = EnemyState.Dead;
                CoreOpen = false;
                Settle(dt, world);
                return;
            }

            ChargeCd = Mathf.Max(0f, ChargeCd - dt);
            SlamCd = Mathf.Max(0f, SlamCd - dt);
            SlideCd = Mathf.Max(0f, SlideCd - dt);
            ShoveCd = Mathf.Max(0f, ShoveCd - dt);
            SpreadCd = Mathf.Max(0f, SpreadCd - dt);
            CoreT = Mathf.Max(0f, CoreT - dt);

            if (StunT > 0f)
            {
                StunT = Mathf.Max(0f, StunT - dt);
                State = EnemyState.Stun;
                Vel.x = 0f;
                action = BossAction.None;
                Settle(dt, world);
                return;
            }

            SimPlayer target;
            float dist;
            world.NearestPlayer(this, out target, out dist);
            if (target == null)
            {
                State = EnemyState.Idle;
                Vel.x = 0f;
                Settle(dt, world);
                return;
            }

            if (!IsBoss || (action != BossAction.Charge && action != BossAction.Slide))
            {
                Facing = target.Pos.x >= Pos.x ? 1 : -1;
            }

            switch (Kind)
            {
                case EnemyKind.Gunner:
                    TickGunner(dt, world, target, dist);
                    break;
                case EnemyKind.EliteGunner:
                    TickEliteGunner(dt, world, target, dist);
                    break;
                case EnemyKind.HeavyGunner:
                    TickHeavyGunner(dt, world, target, dist);
                    break;
                case EnemyKind.Hound:
                    TickHound(dt, world, target, dist);
                    break;
                case EnemyKind.Knifer:
                    TickMelee(dt, world, target, dist, 0.18f, 0.5f, 0.8f, 34f, 8f);
                    break;
                case EnemyKind.Boss:
                    TickBoss(dt, world, target, dist);
                    break;
                case EnemyKind.Boss2:
                    TickDockmaster(dt, world, target, dist);
                    break;
                case EnemyKind.Boss3:
                    TickOverseer(dt, world, target, dist);
                    break;
                default:
                    TickMelee(dt, world, target, dist, 0.32f, 0.55f, 1.05f, 40f, 10f);
                    break;
            }

            Move(dt, world);
        }

        void TickMelee(float dt, SimWorld world, SimPlayer target, float dist,
            float windup, float recover, float cooldown, float range, float damage)
        {
            if (State == EnemyState.Windup)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Strike;
                    StateT = 0.08f;
                    if (dist <= range + target.Size.x * 0.5f && Mathf.Abs(target.Pos.y - Pos.y) < 40f)
                    {
                        world.HurtPlayer(target, damage * DamageScale, Pos);
                    }
                }

                return;
            }

            if (State == EnemyState.Strike)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Recover;
                    StateT = recover;
                    AttackCd = cooldown;
                }

                return;
            }

            if (State == EnemyState.Recover)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Walk;
                }

                return;
            }

            State = EnemyState.Walk;
            if (dist > range * 0.8f)
            {
                Vel.x = Facing * WalkSpeed;
            }
            else
            {
                Vel.x = 0f;
                if (AttackCd <= 0f)
                {
                    State = EnemyState.Windup;
                    StateT = windup;
                }
            }
        }

        void TickGunner(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (State == EnemyState.Aim)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    Vector2 muzzle = Pos + new Vector2(Facing * 9f, Size.y * 0.62f);
                    Vector2 aim = (target.Pos + new Vector2(0f, target.Size.y * 0.5f)) - muzzle;
                    world.SpawnEnemyBullet(muzzle, aim.normalized, 300f, 9f * DamageScale, BulletKind.Shot);
                    State = EnemyState.Recover;
                    StateT = 0.35f;
                    AttackCd = 1.9f;
                }

                return;
            }

            if (State == EnemyState.Recover)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Idle;
                }

                return;
            }

            State = EnemyState.Walk;
            if (dist < 110f)
            {
                Vel.x = -Facing * WalkSpeed;
            }
            else if (dist > 230f)
            {
                Vel.x = Facing * WalkSpeed;
            }
            else
            {
                Vel.x = 0f;
            }

            if (AttackCd <= 0f && dist < 360f && HasLineOfSight(world, target))
            {
                State = EnemyState.Aim;
                StateT = 0.45f;
                Vel.x = 0f;
            }
        }

        /// <summary>
        /// Stage 2 elite: a gunner that fires a telegraphed three round burst and keeps slightly
        /// more distance, so the second stage reads as a step up without inventing new rules.
        /// </summary>
        void TickEliteGunner(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (State == EnemyState.Aim)
            {
                Vel.x = 0f;
                BurstT -= dt;
                if (BurstT <= 0f)
                {
                    Vector2 muzzle = Pos + new Vector2(Facing * 9f, Size.y * 0.62f);
                    Vector2 aim = (target.Pos + new Vector2(0f, target.Size.y * 0.5f)) - muzzle;
                    Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
                    dir = (dir + new Vector2(0f, GunSide * 0.035f)).normalized;
                    world.SpawnEnemyBullet(muzzle, dir, 340f, 8f * DamageScale, BulletKind.Shot);
                    GunSide = -GunSide;
                    BurstLeft--;
                    BurstT = 0.12f;
                    if (BurstLeft <= 0)
                    {
                        State = EnemyState.Recover;
                        StateT = 0.3f;
                        AttackCd = 1.85f;
                    }
                }

                return;
            }

            if (State == EnemyState.Recover)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Idle;
                }

                return;
            }

            State = EnemyState.Walk;
            if (dist < 120f)
            {
                Vel.x = -Facing * WalkSpeed;
            }
            else if (dist > 260f)
            {
                Vel.x = Facing * WalkSpeed;
            }
            else
            {
                Vel.x = 0f;
            }

            if (AttackCd <= 0f && dist < 400f && HasLineOfSight(world, target))
            {
                State = EnemyState.Aim;
                BurstLeft = 3;
                BurstT = 0.45f;
                GunSide = Facing;
                Vel.x = 0f;
            }
        }

        /// <summary>
        /// Stage 3 heavy: a slow armored gunner. Five round LMG bursts from 150-320 u and a steel
        /// plate across the chest, so the front only takes 55 % damage. Flanking it is the answer.
        /// </summary>
        void TickHeavyGunner(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (State == EnemyState.Aim)
            {
                Vel.x = 0f;
                BurstT -= dt;
                if (BurstT <= 0f)
                {
                    Vector2 muzzle = Pos + new Vector2(Facing * 13f, Size.y * 0.60f);
                    Vector2 aim = (target.Pos + new Vector2(0f, target.Size.y * 0.5f)) - muzzle;
                    Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
                    dir = (dir + new Vector2(0f, GunSide * 0.028f)).normalized;
                    world.SpawnEnemyBullet(muzzle, dir, 320f, 8f * DamageScale, BulletKind.Shot);
                    world.EmitParticles(ParticleKind.Muzzle, muzzle, dir, 2, 0.9f);
                    GunSide = -GunSide;
                    BurstLeft--;
                    BurstT = 0.13f;
                    if (BurstLeft <= 0)
                    {
                        State = EnemyState.Recover;
                        StateT = 0.45f;
                        AttackCd = 2.4f;
                    }
                }

                return;
            }

            if (State == EnemyState.Recover)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Idle;
                }

                return;
            }

            State = EnemyState.Walk;
            if (dist < 150f)
            {
                Vel.x = -Facing * WalkSpeed;
            }
            else if (dist > 320f)
            {
                Vel.x = Facing * WalkSpeed;
            }
            else
            {
                Vel.x = 0f;
            }

            if (AttackCd <= 0f && dist < 420f && HasLineOfSight(world, target))
            {
                State = EnemyState.Aim;
                BurstLeft = 5;
                BurstT = 0.5f;
                GunSide = Facing;
                Vel.x = 0f;
            }
        }

        void TickHound(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (State == EnemyState.Windup)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Strike;
                    StateT = 0.55f;
                    ChargeHit = false;
                }

                return;
            }

            if (State == EnemyState.Strike)
            {
                Vel.x = Facing * ChargeSpeed;
                StateT -= dt;
                if (!ChargeHit && Overlaps(target.Rect))
                {
                    ChargeHit = true;
                    world.HurtPlayer(target, 12f * DamageScale, Pos);
                }

                if (StateT <= 0f)
                {
                    State = EnemyState.Recover;
                    StateT = 0.7f;
                    AttackCd = 1.6f;
                }

                return;
            }

            if (State == EnemyState.Recover)
            {
                Vel.x = 0f;
                StateT -= dt;
                if (StateT <= 0f)
                {
                    State = EnemyState.Idle;
                }

                return;
            }

            State = EnemyState.Walk;
            Vel.x = Facing * WalkSpeed;
            if (dist < 210f && AttackCd <= 0f && Mathf.Abs(target.Pos.y - Pos.y) < 50f)
            {
                State = EnemyState.Windup;
                StateT = 0.28f;
                Vel.x = 0f;
            }
        }

        void TickBoss(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (action == BossAction.None)
            {
                if (Phase == 2 && SlamCd <= 0f && dist < 210f && OnGround)
                {
                    action = BossAction.SlamWind;
                    StateT = 0.5f;
                    SlamCd = 6f;
                    Vel.x = 0f;
                    return;
                }

                if (dist > 130f && ChargeCd <= 0f)
                {
                    action = BossAction.ChargeWind;
                    StateT = 0.55f;
                    ChargeCd = 5.5f;
                    Vel.x = 0f;
                    return;
                }

                if (dist < 105f)
                {
                    action = BossAction.CleaveWind;
                    StateT = Phase == 2 ? 0.42f : 0.58f;
                    Vel.x = 0f;
                    return;
                }

                State = EnemyState.Walk;
                Vel.x = Facing * WalkSpeed;
                return;
            }

            StateT -= dt;
            switch (action)
            {
                case BossAction.ChargeWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.Charge;
                        StateT = Phase == 2 ? 1.35f : 1.2f;
                        ChargeHit = false;
                    }

                    break;
                case BossAction.Charge:
                    Vel.x = Facing * ChargeSpeed;
                    if (!ChargeHit && Overlaps(target.Rect))
                    {
                        ChargeHit = true;
                        world.HurtPlayer(target, 22f * DamageScale, Pos);
                    }

                    if (StateT <= 0f)
                    {
                        action = BossAction.Recover;
                        StateT = 0.5f;
                    }

                    break;
                case BossAction.CleaveWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        Rect box = Facing > 0
                            ? new Rect(Pos.x, Pos.y, 108f, 96f)
                            : new Rect(Pos.x - 108f, Pos.y, 108f, 96f);
                        if (SimGeom.Overlap(box, target.Rect))
                        {
                            world.HurtPlayer(target, 18f * DamageScale, Pos);
                        }

                        world.Shake(0.18f);
                        action = BossAction.Recover;
                        StateT = 0.4f;
                    }

                    break;
                case BossAction.SlamWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        world.SpawnEnemyBullet(Pos + new Vector2(0f, 12f), Vector2.right,
                            FxConst.ShockwaveSpeed, FxConst.ShockwaveDamage * DamageScale, BulletKind.Shockwave);
                        world.SpawnEnemyBullet(Pos + new Vector2(0f, 12f), Vector2.left,
                            FxConst.ShockwaveSpeed, FxConst.ShockwaveDamage * DamageScale, BulletKind.Shockwave);
                        world.Shake(0.28f);
                        action = BossAction.Recover;
                        StateT = 0.45f;
                    }

                    break;
                case BossAction.Recover:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.None;
                    }

                    break;
            }
        }

        /// <summary>
        /// Stage 2 boss. Twin Thompson bursts at range, a stomp shockwave up close and a shoulder
        /// rush when the player tries to disengage. Phase 2 shortens every windup instead of adding
        /// new moves, so the pattern stays learnable; both phases keep the rear weak spot x2.5.
        /// </summary>
        void TickDockmaster(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (action == BossAction.None)
            {
                if (SlamCd <= 0f && dist < 120f && OnGround)
                {
                    action = BossAction.SlamWind;
                    StateT = Phase == 2 ? 0.3f : 0.42f;
                    SlamCd = Phase == 2 ? 5.2f : 6.5f;
                    Vel.x = 0f;
                    return;
                }

                if (dist > 330f && ChargeCd <= 0f)
                {
                    action = BossAction.ChargeWind;
                    StateT = Phase == 2 ? 0.35f : 0.5f;
                    ChargeCd = Phase == 2 ? 4.5f : 6f;
                    Vel.x = 0f;
                    return;
                }

                if (AttackCd <= 0f && dist < 440f && HasLineOfSight(world, target))
                {
                    action = BossAction.BurstWind;
                    StateT = Phase == 2 ? 0.24f : 0.38f;
                    Vel.x = 0f;
                    return;
                }

                State = EnemyState.Walk;
                if (dist < 170f)
                {
                    Vel.x = -Facing * WalkSpeed;
                }
                else if (dist > 300f)
                {
                    Vel.x = Facing * WalkSpeed;
                }
                else
                {
                    Vel.x = 0f;
                }

                return;
            }

            StateT -= dt;
            switch (action)
            {
                case BossAction.BurstWind:
                    Vel.x = 0f;
                    State = EnemyState.Aim;
                    if (StateT <= 0f)
                    {
                        action = BossAction.BurstFire;
                        BurstLeft = Phase == 2 ? 8 : 6;
                        BurstT = 0.06f;
                        GunSide = 1;
                    }

                    break;
                case BossAction.BurstFire:
                    Vel.x = 0f;
                    State = EnemyState.Aim;
                    BurstT -= dt;
                    if (BurstT <= 0f)
                    {
                        Vector2 muzzle = Pos
                                         + new Vector2(Facing * (Size.x * 0.5f + 8f),
                                             Size.y * 0.58f + (GunSide > 0 ? 8f : -2f));
                        Vector2 aim = (target.Pos + new Vector2(0f, target.Size.y * 0.5f)) - muzzle;
                        Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
                        world.SpawnEnemyBullet(muzzle, dir, 390f, 7.5f * DamageScale, BulletKind.Shot);
                        world.EmitParticles(ParticleKind.Muzzle, muzzle, dir, 2, 0.7f);

                        GunSide = -GunSide;
                        BurstLeft--;
                        BurstT = Phase == 2 ? 0.075f : 0.105f;
                        if (BurstLeft <= 0)
                        {
                            action = BossAction.Reload;
                            StateT = Phase == 2 ? 0.95f : 1.3f;
                            AttackCd = Phase == 2 ? 0.95f : 1.35f;
                        }
                    }

                    break;
                case BossAction.Reload:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.None;
                    }

                    break;
                case BossAction.ChargeWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.Charge;
                        StateT = Phase == 2 ? 1.15f : 1f;
                        ChargeHit = false;
                    }

                    break;
                case BossAction.Charge:
                    Vel.x = Facing * ChargeSpeed;
                    if (!ChargeHit && Overlaps(target.Rect))
                    {
                        ChargeHit = true;
                        world.HurtPlayer(target, 18f * DamageScale, Pos);
                    }

                    if (StateT <= 0f)
                    {
                        action = BossAction.Recover;
                        StateT = 0.45f;
                    }

                    break;
                case BossAction.SlamWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        float damage = (Phase == 2 ? 18f : 12f) * DamageScale;
                        world.SpawnEnemyBullet(Pos + new Vector2(0f, 12f), Vector2.right,
                            FxConst.ShockwaveSpeed, damage, BulletKind.Shockwave);
                        world.SpawnEnemyBullet(Pos + new Vector2(0f, 12f), Vector2.left,
                            FxConst.ShockwaveSpeed, damage, BulletKind.Shockwave);
                        world.Shake(0.3f);
                        world.EmitParticles(ParticleKind.Dust, new Vector2(Pos.x, 2f), Vector2.up, 14, 1.4f);
                        action = BossAction.Recover;
                        StateT = 0.4f;
                    }

                    break;
                case BossAction.Recover:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.None;
                    }

                    break;
            }
        }

        /// <summary>
        /// Stage 3 final boss. It shares no move with the butcher or the dockmaster: no charge, no
        /// stomp. It slides to hold a 190-330 u firing lane, throws aimed burst volleys, exposes its
        /// core for every vent window (the only x2.5 spot) and calls reinforcements at 62 % and 30 %
        /// instead of gaining new attacks, so phase 3 is the same pattern at a much higher tempo.
        /// </summary>
        void TickOverseer(float dt, SimWorld world, SimPlayer target, float dist)
        {
            if (action != BossAction.Vent)
            {
                CoreOpen = CoreT > 0f;
            }

            if (action == BossAction.None)
            {
                CoreOpen = CoreT > 0f;

                if (ShoveCd <= 0f && dist < 96f)
                {
                    action = BossAction.ShoveWind;
                    StateT = 0.32f;
                    ShoveCd = 2.8f;
                    Vel.x = 0f;
                    return;
                }

                if (Phase >= 2 && SpreadCd <= 0f && dist < 460f && HasLineOfSight(world, target))
                {
                    action = BossAction.SpreadWind;
                    StateT = Phase >= 3 ? 0.24f : 0.34f;
                    Vel.x = 0f;
                    return;
                }

                if (SlideCd <= 0f && (dist > 380f || dist < 120f))
                {
                    action = BossAction.SlideWind;
                    StateT = 0.24f;
                    SlideCd = Phase >= 3 ? 2.4f : (Phase == 2 ? 3f : 3.8f);
                    Vel.x = 0f;
                    return;
                }

                if (AttackCd <= 0f && dist < 470f && HasLineOfSight(world, target))
                {
                    action = BossAction.BurstWind;
                    StateT = Phase >= 3 ? 0.2f : (Phase == 2 ? 0.26f : 0.32f);
                    Vel.x = 0f;
                    return;
                }

                State = EnemyState.Walk;
                if (dist < 190f)
                {
                    Vel.x = -Facing * WalkSpeed;
                }
                else if (dist > 330f)
                {
                    Vel.x = Facing * WalkSpeed;
                }
                else
                {
                    Vel.x = 0f;
                }

                return;
            }

            StateT -= dt;
            switch (action)
            {
                case BossAction.BurstWind:
                    Vel.x = 0f;
                    State = EnemyState.Aim;
                    if (StateT <= 0f)
                    {
                        action = BossAction.BurstFire;
                        BurstLeft = BurstCount;
                        BurstT = 0.05f;
                        GunSide = 1;
                    }

                    break;
                case BossAction.BurstFire:
                    Vel.x = 0f;
                    State = EnemyState.Aim;
                    BurstT -= dt;
                    if (BurstT <= 0f)
                    {
                        Vector2 muzzle = Pos + new Vector2(Facing * (Size.x * 0.5f + 9f), Size.y * 0.62f);
                        Vector2 aim = (target.Pos + new Vector2(0f, target.Size.y * 0.5f)) - muzzle;
                        Vector2 dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
                        dir = (dir + new Vector2(0f, GunSide * 0.03f)).normalized;
                        world.SpawnEnemyBullet(muzzle, dir, 420f, BurstDamage, BulletKind.Shot);
                        world.EmitParticles(ParticleKind.Muzzle, muzzle, dir, 2, 0.7f);

                        GunSide = -GunSide;
                        BurstLeft--;
                        BurstT = BurstGap;
                        if (BurstLeft <= 0)
                        {
                            action = BossAction.Vent;
                            StateT = VentTime;
                            CoreOpen = true;
                            State = EnemyState.Recover;
                        }
                    }

                    break;
                case BossAction.Vent:
                    Vel.x = 0f;
                    CoreOpen = true;
                    State = EnemyState.Recover;
                    if (StateT <= 0f)
                    {
                        CoreOpen = false;
                        action = BossAction.Recover;
                        StateT = 0.3f;
                        AttackCd = Phase >= 3 ? 0.7f : (Phase == 2 ? 0.9f : 1.2f);
                    }

                    break;
                case BossAction.SpreadWind:
                    Vel.x = 0f;
                    State = EnemyState.Aim;
                    if (StateT <= 0f)
                    {
                        int shots = Phase >= 3 ? 7 : 5;
                        float spread = Phase >= 3 ? 46f : 34f;
                        Vector2 muzzle = Pos + new Vector2(Facing * (Size.x * 0.5f + 8f), Size.y * 0.58f);
                        Vector2 aim = (target.Pos + new Vector2(0f, target.Size.y * 0.5f)) - muzzle;
                        float baseAngle = Mathf.Atan2(aim.y, aim.x);
                        for (int i = 0; i < shots; i++)
                        {
                            float t = shots <= 1 ? 0.5f : i / (float)(shots - 1);
                            float angle = baseAngle + Mathf.Lerp(-spread, spread, t) * Mathf.Deg2Rad;
                            world.SpawnEnemyBullet(muzzle, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                                360f, 7f * DamageScale, BulletKind.Shot);
                        }

                        world.EmitParticles(ParticleKind.Muzzle, muzzle,
                            aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right, 6, 1.2f);
                        world.Shake(0.12f);
                        SpreadCd = Phase >= 3 ? 3.4f : 4.6f;
                        action = BossAction.Vent;
                        StateT = VentTime;
                        CoreOpen = true;
                        State = EnemyState.Recover;
                    }

                    break;
                case BossAction.SlideWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.Slide;
                        StateT = 0.34f;
                    }

                    break;
                case BossAction.Slide:
                    Vel.x = Facing * ChargeSpeed;
                    if (StateT <= 0f)
                    {
                        action = BossAction.Recover;
                        StateT = 0.2f;
                    }

                    break;
                case BossAction.ShoveWind:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        Rect box = Facing > 0
                            ? new Rect(Pos.x, Pos.y, 92f, 92f)
                            : new Rect(Pos.x - 92f, Pos.y, 92f, 92f);
                        if (SimGeom.Overlap(box, target.Rect))
                        {
                            world.HurtPlayer(target, 14f * DamageScale, Pos);
                        }

                        world.Shake(0.15f);
                        action = BossAction.Recover;
                        StateT = 0.35f;
                    }

                    break;
                case BossAction.Recover:
                    Vel.x = 0f;
                    if (StateT <= 0f)
                    {
                        action = BossAction.None;
                    }

                    break;
            }
        }

        int BurstCount { get { return Phase >= 3 ? 9 : (Phase == 2 ? 7 : 5); } }

        float BurstGap { get { return Phase >= 3 ? 0.085f : (Phase == 2 ? 0.1f : 0.12f); } }

        float BurstDamage { get { return (Phase >= 3 ? 10f : (Phase == 2 ? 9f : 8f)) * DamageScale; } }

        float VentTime { get { return Phase >= 3 ? 0.9f : (Phase == 2 ? 1.15f : 1.4f); } }

        bool HasLineOfSight(SimWorld world, SimPlayer target)
        {
            Vector2 from = Pos + new Vector2(0f, Size.y * 0.62f);
            Vector2 to = target.Pos + new Vector2(0f, target.Size.y * 0.5f);
            Vector2 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.01f)
            {
                return true;
            }

            float wall = world.Collision.RaycastSolid(from, delta / distance, distance);
            return wall >= distance - 2f;
        }

        void Move(float dt, SimWorld world)
        {
            bool blocked = world.Collision.MoveX(ref Pos, Size, Vel.x * dt);
            if (blocked)
            {
                Vel.x = 0f;
                if (action == BossAction.Charge)
                {
                    // Wall crash is the boss damage window: 2.4 s stunned and double damage taken.
                    action = BossAction.None;
                    StunT = 2.4f;
                    State = EnemyState.Stun;
                    world.Shake(0.35f);
                    world.BossWallCrash(this);
                }
            }

            Settle(dt, world);
        }

        void Settle(float dt, SimWorld world)
        {
            Vel.y -= SimConst.Gravity * (Vel.y < 0f ? SimConst.FallGravityScale : 1f) * dt;
            if (Vel.y < -SimConst.MaxFall)
            {
                Vel.y = -SimConst.MaxFall;
            }

            bool downHit;
            if (world.Collision.MoveY(ref Pos, Size, Vel.y * dt, out downHit))
            {
                Vel.y = 0f;
            }

            OnGround = Vel.y <= 0.001f && (downHit || world.Collision.IsGrounded(Pos, Size));
            if (OnGround && Vel.y < 0f)
            {
                Vel.y = 0f;
            }
        }

        bool Overlaps(Rect other)
        {
            return SimGeom.Overlap(Rect, other);
        }

        /// <summary>Returns true when this hit killed the enemy.</summary>
        public bool ApplyDamage(float amount, Vector2 direction, Vector2 hitPoint)
        {
            if (Dead)
            {
                return false;
            }

            float damage = amount;
            if (IsOverseer)
            {
                // The core is the whole weak spot: shut it is armored, open it takes x2.5.
                if (CoreOpen)
                {
                    damage *= 2.5f;
                    BackHitT = 0.25f;
                }
                else
                {
                    damage *= 0.7f;
                }
            }
            else if (IsBoss)
            {
                bool fromBehind = (hitPoint.x < Pos.x && Facing > 0) || (hitPoint.x > Pos.x && Facing < 0);
                if (fromBehind)
                {
                    damage *= 2.5f;
                    BackHitT = 0.25f;
                }

                if (StunT > 0f)
                {
                    damage *= 2f;
                }
            }
            else if (IsHeavy)
            {
                // Chest plate: only flanking shots do full damage to a stage 3 heavy.
                bool fromBehind = (hitPoint.x < Pos.x && Facing > 0) || (hitPoint.x > Pos.x && Facing < 0);
                if (!fromBehind)
                {
                    damage *= 0.55f;
                }
            }

            LastHitDir = direction;
            Hp = Mathf.Max(0f, Hp - damage);
            HitFlash = 0.12f;
            ShakeT = 0.12f;
            Hits++;

            if (Hp <= 0f)
            {
                Dead = true;
                DeadT = 0f;
                State = EnemyState.Dead;
                return true;
            }

            return false;
        }
    }
}
