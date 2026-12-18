using System.Collections.Generic;
using UnityEngine;

namespace M0.Sim
{
    public struct Tracer
    {
        public Vector2 A;
        public Vector2 B;
        public float Life;
    }

    public struct Spark
    {
        public Vector2 Pos;
        public float Life;
        public float Size;
    }

    /// <summary>
    /// Fixed-step owner of all simulated state. Rendering only reads from it.
    /// M2: waves, enemy AI, boss, destructibles, fire and co-op revive all tick here.
    /// </summary>
    public sealed class SimWorld
    {
        public readonly CollisionWorld Collision = new CollisionWorld();
        public readonly List<SimPlayer> Players = new List<SimPlayer>(2);
        public readonly List<SimEnemy> Enemies = new List<SimEnemy>();
        public readonly List<SimBullet> Bullets = new List<SimBullet>();
        public readonly List<SimProp> Props = new List<SimProp>();
        public readonly List<FireZone> Fires = new List<FireZone>();
        public readonly List<SimBottle> Bottles = new List<SimBottle>();
        public readonly List<ExplosionFx> Explosions = new List<ExplosionFx>();
        public readonly List<Tracer> Tracers = new List<Tracer>();
        public readonly List<Spark> Sparks = new List<Spark>();
        public readonly List<SimPickup> Pickups = new List<SimPickup>();
        public readonly List<SfxEvent> SfxEvents = new List<SfxEvent>();
        public readonly List<ParticleEvent> ParticleEvents = new List<ParticleEvent>();
        public readonly BloodSystem Blood = new BloodSystem();
        public readonly EncounterDirector Director;

        public Rect Bounds;
        public int Ticks;
        public int TotalShots;
        public int TotalHits;
        public int Kills;

        /// <summary>Stage identity, copied from the level definition that built this world.</summary>
        public int LevelIndex = 1;
        public string LevelLabel = "STAGE 1";
        public string BossName = "THE BUTCHER";
        public EnemyKind BossKind = EnemyKind.Boss;
        public float BossSpawnX = 4760f;

        public float Accuracy
        {
            get { return TotalShots <= 0 ? 0f : Mathf.Clamp01(TotalHits / (float)TotalShots); }
        }

        /// <summary>Kill feedback timers. Decremented in real time, the sim itself is frozen.</summary>
        public float HitStop;
        public float FlashT;
        public float HurtFlash;
        public float ShakeT;

        /// <summary>
        /// M14 last-hit bearing: a unit vector from the damage source towards the player plus a
        /// 0.25 s timer, so the HUD can point at whoever hit us instead of washing the screen.
        /// </summary>
        public Vector2 HurtDir;
        public float HurtDirT;

        public float RunTime;
        public string ZoneName = "ALLEY";
        public int WaveNumber;
        public int WaveTotal;

        public Vector2 Checkpoint;

        /// <summary>Stage spawn, used when a checkpoint pad has no safe ground under it.</summary>
        public Vector2 FallbackSpawn;
        public float CheckpointToastT;
        public int CheckpointIndex;

        public SimEnemy Boss;
        public bool BossActive;
        public bool BossDefeated;
        public float WipeT;

        // M3 boss arena gate and pickup feedback.
        public float GateX;
        public bool GateTriggered;
        public bool GateClosed;
        public bool GateOpened;
        public string GateToast = "";
        public float GateToastT;
        public string StageToast = "";
        public float StageToastT;
        public string PickupPrompt = "";
        public float PickupPromptT;
        public string PickupToast = "";
        public float PickupToastT;
        public int PickupsDropped;
        public int PickupsTaken;

        float[] checkpoints = new float[0];
        readonly System.Random rng = new System.Random(31337);

        public SimWorld(Rect bounds)
            : this(bounds, 1)
        {
        }

        public SimWorld(Rect bounds, int levelIndex)
        {
            Bounds = bounds;
            LevelIndex = levelIndex;
            Director = new EncounterDirector(levelIndex);
            Checkpoint = new Vector2(bounds.xMin + 70f, 0.01f);
            FallbackSpawn = Checkpoint;
            WaveTotal = Director.TotalWaves;
            Blood.Collision = Collision;
        }

        /// <summary>Enables the butcher arena gate at the given x. Zero disables it.</summary>
        public void SetArenaGate(float x)
        {
            GateX = x;
        }

        public void SetCheckpoints(float[] xs)
        {
            if (xs == null || xs.Length == 0)
            {
                return;
            }

            checkpoints = xs;
            CheckpointIndex = 0;
            Checkpoint = new Vector2(xs[0], 0.01f);
        }

        public void SetFallbackSpawn(Vector2 at)
        {
            FallbackSpawn = at;
        }

        public void Tick(float dt, IList<InputSnapshot> inputs)
        {
            Ticks++;
            RunTime += dt;
            CheckpointToastT = Mathf.Max(0f, CheckpointToastT - dt);
            GateToastT = Mathf.Max(0f, GateToastT - dt);
            StageToastT = Mathf.Max(0f, StageToastT - dt);
            WaveNumber = Director.WaveNumber;
            WaveTotal = Director.TotalWaves;

            Director.Tick(this, dt);
            TickPlayers(dt, inputs);
            TickEnemies(dt);
            TickBullets(dt);
            TickBottles(dt);
            TickFires(dt);
            TickProps(dt);
            TickPickups(dt);
            TickGate();
            TickCoop(dt);
            TickCheckpoints();

            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                SimEnemy enemy = Enemies[i];
                if (enemy.Dead && enemy.DeadT >= SimConst.CorpseFade)
                {
                    Enemies.RemoveAt(i);
                }
            }

            for (int i = Tracers.Count - 1; i >= 0; i--)
            {
                Tracer t = Tracers[i];
                t.Life -= dt;
                if (t.Life <= 0f)
                {
                    Tracers.RemoveAt(i);
                }
                else
                {
                    Tracers[i] = t;
                }
            }

            for (int i = Sparks.Count - 1; i >= 0; i--)
            {
                Spark s = Sparks[i];
                s.Life -= dt;
                if (s.Life <= 0f)
                {
                    Sparks.RemoveAt(i);
                }
                else
                {
                    Sparks[i] = s;
                }
            }

            for (int i = Explosions.Count - 1; i >= 0; i--)
            {
                ExplosionFx fx = Explosions[i];
                fx.Age += dt;
                if (fx.Age >= fx.Life)
                {
                    Explosions.RemoveAt(i);
                }
                else
                {
                    Explosions[i] = fx;
                }
            }

            Blood.Tick(dt);
            HurtFlash = Mathf.Max(0f, HurtFlash - dt);
            HurtDirT = Mathf.Max(0f, HurtDirT - dt);
        }

        /// <summary>
        /// Advances feedback timers that must keep running while the fixed step is paused by the
        /// 60 ms kill hit stop.
        /// </summary>
        public void TickRealTime(float dt)
        {
            HitStop = Mathf.Max(0f, HitStop - dt);
            FlashT = Mathf.Max(0f, FlashT - dt);
            ShakeT = Mathf.Max(0f, ShakeT - dt);
        }

        public void Shake(float time)
        {
            ShakeT = Mathf.Max(ShakeT, time);
        }

        public void EmitSfx(SfxId id, Vector2 pos, float volume)
        {
            if (SfxEvents.Count >= 64)
            {
                return;
            }

            SfxEvents.Add(new SfxEvent { Id = id, Pos = pos, Volume = volume });
        }

        public void EmitParticles(ParticleKind kind, Vector2 pos, Vector2 dir, int count, float scale)
        {
            if (ParticleEvents.Count >= 48)
            {
                return;
            }

            ParticleEvents.Add(new ParticleEvent
            {
                Kind = kind,
                Pos = pos,
                Dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up,
                Count = count,
                Scale = scale
            });
        }

        /// <summary>Called by GameRoot after the presentation consumed this frame's events.</summary>
        public void ClearEvents()
        {
            SfxEvents.Clear();
            ParticleEvents.Clear();
        }

        void TickPlayers(float dt, IList<InputSnapshot> inputs)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                InputSnapshot input = inputs != null && i < inputs.Count ? inputs[i] : InputSnapshot.Neutral;
                Players[i].Tick(dt, input, this);
            }
        }

        void TickEnemies(float dt)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                Enemies[i].Tick(dt, this);
            }
        }

        void TickBullets(float dt)
        {
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                SimBullet bullet = Bullets[i];
                bullet.PrevPos = bullet.Pos;
                bullet.Pos += bullet.Vel * dt;
                bullet.Life -= dt;

                float travel = bullet.Vel.magnitude * dt;
                Vector2 dir = bullet.Vel.sqrMagnitude > 0.0001f ? bullet.Vel.normalized : Vector2.right;
                float wall = Collision.RaycastSolid(bullet.PrevPos, dir, travel + bullet.Radius);
                if (wall < travel + bullet.Radius)
                {
                    Sparks.Add(new Spark { Pos = bullet.PrevPos + dir * wall, Life = 0.14f, Size = 4f });
                    Bullets.RemoveAt(i);
                    continue;
                }

                Rect box = new Rect(bullet.Pos.x - bullet.Radius, bullet.Pos.y - bullet.Radius,
                    bullet.Radius * 2f, bullet.Radius * 2f);

                bool consumed = false;
                for (int p = 0; p < Players.Count; p++)
                {
                    SimPlayer player = Players[p];
                    if (!player.Active)
                    {
                        continue;
                    }

                    if (SimGeom.Overlap(box, player.Rect))
                    {
                        HurtPlayer(player, bullet.Damage, bullet.PrevPos);
                        consumed = true;
                        break;
                    }
                }

                if (consumed || bullet.Life <= 0f)
                {
                    Bullets.RemoveAt(i);
                }
                else
                {
                    Bullets[i] = bullet;
                }
            }
        }

        void TickBottles(float dt)
        {
            for (int i = Bottles.Count - 1; i >= 0; i--)
            {
                SimBottle bottle = Bottles[i];
                bottle.PrevPos = bottle.Pos;
                bottle.Vel.y -= WeaponTable.MolotovGravity * dt;
                bottle.Pos += bottle.Vel * dt;
                bottle.Life -= dt;

                float travel = bottle.Vel.magnitude * dt;
                Vector2 dir = bottle.Vel.sqrMagnitude > 0.0001f ? bottle.Vel.normalized : Vector2.down;
                float wall = Collision.RaycastSolid(bottle.PrevPos, dir, travel);

                if (bottle.Pos.y <= Blood.GroundY || wall < travel || bottle.Life <= 0f)
                {
                    AddFire(bottle.Pos);
                    Bottles.RemoveAt(i);
                }
                else
                {
                    Bottles[i] = bottle;
                }
            }
        }

        void AddFire(Vector2 at)
        {
            float ground = Blood.GroundHeight(at.x, at.y + 2f);
            Fires.Add(new FireZone(new Vector2(at.x, ground),
                WeaponTable.FireRadius, WeaponTable.FireLife, WeaponTable.FireDps));
            Shake(0.12f);
            EmitSfx(SfxId.MolotovBreak, at, 0.6f);
            EmitParticles(ParticleKind.Splash, new Vector2(at.x, ground + 6f), Vector2.up, 10, 1f);
            for (int i = 0; i < 5; i++)
            {
                Sparks.Add(new Spark
                {
                    Pos = new Vector2(at.x + ((float)rng.NextDouble() - 0.5f) * 40f, ground + 6f),
                    Life = 0.25f + (float)rng.NextDouble() * 0.2f,
                    Size = 7f
                });
            }
        }

        void TickFires(float dt)
        {
            for (int i = Fires.Count - 1; i >= 0; i--)
            {
                FireZone fire = Fires[i];
                fire.Age += dt;
                fire.Life -= dt;

                for (int e = 0; e < Enemies.Count; e++)
                {
                    SimEnemy enemy = Enemies[e];
                    if (!enemy.Alive)
                    {
                        continue;
                    }

                    float dx = Mathf.Abs(enemy.Pos.x - fire.Pos.x);
                    if (dx <= fire.Radius + enemy.Size.x * 0.5f && Mathf.Abs(enemy.Pos.y - fire.Pos.y) < 72f)
                    {
                        Vector2 point = new Vector2(enemy.Pos.x, enemy.Pos.y + enemy.Size.y * 0.4f);
                        DamageEnemy(enemy, fire.Dps * dt, new Vector2(0f, 1f), point, false);
                    }
                }

                for (int p = 0; p < Props.Count; p++)
                {
                    SimProp prop = Props[p];
                    if (prop.IsExplosive && !prop.Broken && !prop.FuseLit
                        && Mathf.Abs(prop.Pos.x - fire.Pos.x) <= fire.Radius + prop.Size.x * 0.5f)
                    {
                        prop.Ignite(0.25f);
                    }
                }

                if (fire.Life <= 0f)
                {
                    Fires.RemoveAt(i);
                }
                else
                {
                    Fires[i] = fire;
                }
            }
        }

        void TickProps(float dt)
        {
            for (int i = 0; i < Props.Count; i++)
            {
                SimProp prop = Props[i];
                prop.Tick(dt);
                if (prop.FuseLit && prop.FuseT <= 0f && !prop.Exploded)
                {
                    prop.Broken = true;
                    prop.Exploded = true;
                    Explode(new Vector2(prop.Pos.x, prop.Pos.y + prop.Size.y * 0.5f),
                        FxConst.BarrelRadius, FxConst.BarrelDamage, prop);
                }
            }
        }

        void TickPickups(float dt)
        {
            PickupPromptT = Mathf.Max(0f, PickupPromptT - dt);
            PickupToastT = Mathf.Max(0f, PickupToastT - dt);

            for (int i = Pickups.Count - 1; i >= 0; i--)
            {
                SimPickup pickup = Pickups[i];
                pickup.Age += dt;
                pickup.Life -= dt;

                if (!pickup.Landed)
                {
                    pickup.Vel.y -= FxConst.DropGravity * dt;
                    pickup.Pos += pickup.Vel * dt;
                    float ground = Blood.GroundHeight(pickup.Pos.x, pickup.Pos.y);
                    if (pickup.Pos.y <= ground)
                    {
                        pickup.Pos = new Vector2(pickup.Pos.x, ground);
                        pickup.Vel = Vector2.zero;
                        pickup.Landed = true;
                    }
                }

                bool remove = pickup.Life <= 0f;

                if (!remove)
                {
                    for (int p = 0; p < Players.Count; p++)
                    {
                        SimPlayer player = Players[p];
                        if (!player.Active)
                        {
                            continue;
                        }

                        float dx = Mathf.Abs(player.Pos.x - pickup.Pos.x);
                        float dy = Mathf.Abs(player.Pos.y - pickup.Pos.y);
                        if (dx > SimConst.PickupRadius || dy > 56f)
                        {
                            continue;
                        }

                        bool canTake = pickup.Kind == PickupKind.Ammo ? player.CanTakeAmmo : player.CanTakeMolotov;
                        PickupPrompt = (pickup.Kind == PickupKind.Ammo ? "AMMO" : "MOLOTOV")
                                       + (canTake ? "  -  AUTO PICKUP" : "  FULL");
                        PickupPromptT = SimConst.PickupPromptTime;
                        if (!canTake)
                        {
                            continue;
                        }

                        if (pickup.Kind == PickupKind.Ammo)
                        {
                            int gained = player.GiveAmmo(SimConst.PickupAmmoFraction);
                            PickupToast = "+" + gained + " AMMO";
                            EmitSfx(SfxId.PickupAmmo, pickup.Pos, 0.45f);
                        }
                        else
                        {
                            player.GiveMolotov();
                            PickupToast = "+1 MOLOTOV";
                            EmitSfx(SfxId.PickupMolotov, pickup.Pos, 0.45f);
                        }

                        PickupToastT = SimConst.PickupToastTime;
                        PickupsTaken++;
                        remove = true;
                        break;
                    }
                }

                if (remove)
                {
                    Pickups.RemoveAt(i);
                }
            }

            if (PickupPromptT <= 0f)
            {
                PickupPrompt = "";
            }
        }

        /// <summary>
        /// Arena lockdown: once the whole living party is past the gate it slams shut. The butcher
        /// death is the only key, so the fight can never be skipped by walking back out.
        /// </summary>
        void TickGate()
        {
            if (GateX <= 0f)
            {
                return;
            }

            if (!GateTriggered)
            {
                bool any = false;
                bool allPast = true;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].Active)
                    {
                        continue;
                    }

                    any = true;
                    if (Players[i].Pos.x < GateX + SimConst.GateCloseMargin)
                    {
                        allPast = false;
                    }
                }

                if (any && allPast && AliveMookCount() == 0)
                {
                    GateTriggered = true;
                    GateClosed = true;
                    GateToast = "ARENA SEALED  -  DEFEAT " + BossName;
                    GateToastT = SimConst.GateToastTime;
                    EmitSfx(SfxId.GateSlam, new Vector2(GateX, 60f), 0.9f);
                    EmitParticles(ParticleKind.Dust, new Vector2(GateX, 4f), Vector2.up, 12, 1.2f);
                    Shake(0.35f);
                }

                return;
            }

            if (GateClosed && BossDefeated)
            {
                GateClosed = false;
                GateOpened = true;
                GateToast = "GATE OPEN";
                GateToastT = SimConst.GateToastTime;
                EmitSfx(SfxId.GateOpen, new Vector2(GateX, 60f), 0.8f);
                EmitParticles(ParticleKind.Dust, new Vector2(GateX, 4f), Vector2.up, 16, 1.4f);
            }
        }

        public void SpawnPickup(PickupKind kind, Vector2 at)
        {
            if (Pickups.Count >= 40)
            {
                return;
            }

            Vector2 vel = new Vector2(((float)rng.NextDouble() - 0.5f) * 130f, 150f + (float)rng.NextDouble() * 90f);
            Pickups.Add(new SimPickup(kind, at, vel));
        }

        /// <summary>Enemy drop table: 22 % ammo, 8 % molotov, the butcher always leaves a cache.</summary>
        public void DropFromEnemy(SimEnemy enemy)
        {
            Vector2 at = new Vector2(enemy.Pos.x, enemy.Pos.y + enemy.Size.y * 0.55f);
            if (enemy.IsBoss)
            {
                SpawnPickup(PickupKind.Ammo, at);
                SpawnPickup(PickupKind.Ammo, at + new Vector2(26f, 0f));
                SpawnPickup(PickupKind.Molotov, at + new Vector2(-26f, 0f));
                SpawnPickup(PickupKind.Molotov, at + new Vector2(52f, 0f));
                return;
            }

            double roll = rng.NextDouble();
            if (roll < SimConst.EnemyAmmoChance)
            {
                SpawnPickup(PickupKind.Ammo, at);
            }
            else if (roll < SimConst.EnemyAmmoChance + SimConst.EnemyMolotovChance)
            {
                SpawnPickup(PickupKind.Molotov, at);
            }
        }

        /// <summary>Cover drop table, scaled by tier. Explosive drums never drop loot.</summary>
        public void DropFromProp(SimProp prop)
        {
            if (prop.DropRolled || prop.IsExplosive)
            {
                return;
            }

            prop.DropRolled = true;
            Vector2 at = new Vector2(prop.Pos.x, prop.Pos.y + prop.Size.y * 0.6f);

            float ammoChance;
            float molotovChance;
            switch (prop.Tier)
            {
                case PropTier.Metal:
                    ammoChance = SimConst.MetalAmmoChance;
                    molotovChance = SimConst.MetalMolotovChance;
                    break;
                case PropTier.Masonry:
                    ammoChance = SimConst.MasonryAmmoChance;
                    molotovChance = SimConst.MasonryMolotovChance;
                    break;
                default:
                    ammoChance = SimConst.WoodAmmoChance;
                    molotovChance = SimConst.WoodMolotovChance;
                    break;
            }

            double roll = rng.NextDouble();
            if (roll < ammoChance)
            {
                SpawnPickup(PickupKind.Ammo, at);
            }
            else if (roll < ammoChance + molotovChance)
            {
                SpawnPickup(PickupKind.Molotov, at);
            }
        }

        /// <summary>Single damage entry for every prop so materials always read the same way.</summary>
        public bool DamageProp(SimProp prop, float amount, Vector2 dir, Vector2 hitPoint)
        {
            bool destroyed = prop.ApplyDamage(amount);
            EmitMaterialHit(prop.Tier, hitPoint, dir);
            if (destroyed)
            {
                if (prop.IsExplosive)
                {
                    EmitSfx(SfxId.ImpactMetal, hitPoint, 0.6f);
                    EmitParticles(ParticleKind.ImpactMetal, hitPoint, dir, 8, 1.2f);
                }
                else
                {
                    EmitParticles(BreakParticles(prop.Tier), hitPoint, dir, 14, 1.4f);
                    EmitSfx(SfxId.Impact, hitPoint, 0.55f);
                    DropFromProp(prop);
                }
            }

            return destroyed;
        }

        static ParticleKind BreakParticles(PropTier tier)
        {
            if (tier == PropTier.Metal)
            {
                return ParticleKind.ImpactMetal;
            }

            return tier == PropTier.Masonry ? ParticleKind.ImpactStone : ParticleKind.ImpactWood;
        }

        void EmitMaterialHit(PropTier tier, Vector2 at, Vector2 dir)
        {
            switch (tier)
            {
                case PropTier.Metal:
                    EmitParticles(ParticleKind.ImpactMetal, at, dir, 7, 0.9f);
                    EmitSfx(SfxId.ImpactMetal, at, 0.4f);
                    break;
                case PropTier.Masonry:
                    EmitParticles(ParticleKind.ImpactStone, at, dir, 6, 1f);
                    EmitSfx(SfxId.ImpactStone, at, 0.4f);
                    break;
                case PropTier.Explosive:
                    EmitParticles(ParticleKind.ImpactMetal, at, dir, 5, 0.8f);
                    EmitSfx(SfxId.ImpactMetal, at, 0.35f);
                    break;
                default:
                    EmitParticles(ParticleKind.ImpactWood, at, dir, 6, 0.9f);
                    EmitSfx(SfxId.Impact, at, 0.35f);
                    break;
            }
        }

        void TickCoop(float dt)
        {
            int activeCount = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Active)
                {
                    activeCount++;
                }
            }

            for (int i = 0; i < Players.Count; i++)
            {
                SimPlayer player = Players[i];

                if (!player.Active && !player.Downed && !player.Dead)
                {
                    // Solo build: never enter the downed / 26 s bleed-out flow, go straight to
                    // death so the checkpoint respawn timer starts.
                    if (SimConst.CoopEnabled && activeCount > 0)
                    {
                        player.EnterDowned();
                    }
                    else
                    {
                        player.EnterDeath();
                        Debug.Log("[M12] death: cause=damage hp=0 at=" + player.Pos.x.ToString("0.0") + ","
                                  + player.Pos.y.ToString("0.0") + " checkpoint="
                                  + Checkpoint.x.ToString("0.0") + "," + Checkpoint.y.ToString("0.0")
                                  + " deaths=" + player.Deaths);
                    }
                }

                if (player.Downed)
                {
                    bool helped = false;
                    for (int k = 0; k < Players.Count; k++)
                    {
                        if (k == i || !Players[k].Active)
                        {
                            continue;
                        }

                        SimPlayer helper = Players[k];
                        if (Mathf.Abs(helper.Pos.x - player.Pos.x) <= SimConst.ReviveRange
                            && Mathf.Abs(helper.Pos.y - player.Pos.y) <= 60f)
                        {
                            helped = true;
                            break;
                        }
                    }

                    if (helped)
                    {
                        player.ReviveProgress += dt;
                        if (player.ReviveProgress >= SimConst.ReviveTime)
                        {
                            player.ReviveFromDowned(55f);
                        }
                    }
                    else
                    {
                        player.ReviveProgress = Mathf.Max(0f, player.ReviveProgress - dt * 0.5f);
                    }

                    if (player.Downed && player.DownT >= SimConst.BleedOutTime)
                    {
                        player.EnterDeath();
                        Debug.Log("[M12] death: cause=bleedout at=" + player.Pos.x.ToString("0.0") + ","
                                  + player.Pos.y.ToString("0.0") + " deaths=" + player.Deaths);
                    }
                }

                if (player.Dead)
                {
                    player.DeadT += dt;
                    if (player.DeadT >= SimConst.RespawnDelay)
                    {
                        Vector2 point = RespawnPoint(player);
                        player.FinishRespawn(point, false);
                        Debug.Log("[M12] respawn: point=" + point.x.ToString("0.0") + "," + point.y.ToString("0.0")
                                  + " floor=" + point.y.ToString("0.0")
                                  + " cause=" + (player.DiedFromFall ? "fall" : "damage")
                                  + " deaths=" + player.Deaths);
                    }
                }
            }

            bool anyActive = false;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Active)
                {
                    anyActive = true;
                    break;
                }
            }

            if (!anyActive && Players.Count > 0)
            {
                WipeT += dt;
                if (WipeT >= SimConst.WipeRespawnTime)
                {
                    WipeT = 0f;
                    for (int i = 0; i < Players.Count; i++)
                    {
                        Players[i].FinishRespawn(RespawnPoint(Players[i]), true);
                    }
                }
            }
            else
            {
                WipeT = 0f;
            }
        }

        void TickCheckpoints()
        {
            if (checkpoints == null || checkpoints.Length == 0)
            {
                return;
            }

            float maxX = MaxPlayerX();
            for (int i = checkpoints.Length - 1; i > CheckpointIndex; i--)
            {
                if (maxX < checkpoints[i])
                {
                    continue;
                }

                CheckpointIndex = i;
                Checkpoint = ResolveCheckpointSpawn(checkpoints[i]);
                CheckpointToastT = 2.4f;
                for (int p = 0; p < Players.Count; p++)
                {
                    if (Players[p].Active)
                    {
                        Players[p].Resupply();
                    }
                }

                break;
            }
        }

        /// <summary>
        /// Safe respawn for a checkpoint pad. The old code always used the pad x with a fixed y of
        /// 0.01, which could drop the body inside a crate (stage 3 pad 1 sat inside the bar counter)
        /// or over a one-way platform. Preference: the feet of the player who reached the pad while
        /// standing, then the nearest solid floor under the pad, then the stage spawn.
        /// </summary>
        Vector2 ResolveCheckpointSpawn(float x)
        {
            float padX = x + 26f;
            Vector2 best = Vector2.zero;
            float bestDistance = float.MaxValue;
            bool found = false;

            for (int i = 0; i < Players.Count; i++)
            {
                SimPlayer player = Players[i];
                if (!player.Active)
                {
                    continue;
                }

                // The recorded feet are by construction standing on a solid surface; only accept a
                // body that actually walked this pad, otherwise fall through to the raycast.
                Vector2 feet = player.LastGrounded;
                if (Mathf.Abs(feet.x - padX) > 400f)
                {
                    continue;
                }

                float distance = Mathf.Abs(feet.x - padX);
                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                best = feet;
                found = true;
            }

            if (found)
            {
                Debug.Log("[M12] respawn: point=" + best.x.ToString("0.0") + "," + best.y.ToString("0.0")
                          + " floor=" + best.y.ToString("0.0") + " cause=grounded");
                return best;
            }

            float top;
            if (Collision.SolidTopBelow(new Vector2(padX, 260f), 420f, out top))
            {
                Debug.Log("[M12] respawn: point=" + padX.ToString("0.0") + "," + (top + 2f).ToString("0.0")
                          + " floor=" + top.ToString("0.0") + " cause=raycast");
                return new Vector2(padX, top + 2f);
            }

            Debug.LogWarning("[M12] respawn: point=" + FallbackSpawn.x.ToString("0.0") + ","
                             + FallbackSpawn.y.ToString("0.0") + " floor=none cause=fallback");
            return FallbackSpawn;
        }

        public Vector2 RespawnPoint(SimPlayer player)
        {
            return new Vector2(Checkpoint.x + player.Index * 34f, Checkpoint.y);
        }

        public void OnPlayerFell(SimPlayer player)
        {
            if (player == null || player.Dead)
            {
                return;
            }

            player.EnterDeath(true);
            Debug.Log("[M12] death: cause=fall at=" + player.Pos.x.ToString("0.0") + ","
                      + player.Pos.y.ToString("0.0") + " boundsYMin=" + Bounds.yMin.ToString("0.0")
                      + " deaths=" + player.Deaths);
        }

        /// <summary>Hitscan shot. Walls, props and enemies are resolved inside the simulation step.</summary>
        public void SpawnShot(SimPlayer player, WeaponDef def)
        {
            Vector2 muzzle = player.Pos
                             + new Vector2(0f, player.Size.y * 0.62f)
                             + player.Aim * (player.Size.x * 0.55f + 0.08f);

            SfxId shot = def.Id == WeaponId.Shotgun
                ? SfxId.Shotgun
                : def.Id == WeaponId.Thompson ? SfxId.Thompson : SfxId.Pistol;
            EmitSfx(shot, muzzle, def.Id == WeaponId.Shotgun ? 0.75f : 0.55f);
            EmitParticles(ParticleKind.Muzzle, muzzle, player.Aim, def.Id == WeaponId.Shotgun ? 9 : 5,
                def.Id == WeaponId.Shotgun ? 1.5f : 1f);

            bool anyHit = false;
            for (int pellet = 0; pellet < def.Pellets; pellet++)
            {
                Vector2 aim = def.SpreadDeg > 0f ? Rotate(player.Aim, ((float)rng.NextDouble() * 2f - 1f) * def.SpreadDeg) : player.Aim;

                float wall = Collision.RaycastSolid(muzzle, aim, def.Range);
                float distance = Mathf.Min(wall, def.Range);
                Vector2 end = muzzle + aim * distance;

                SimEnemy target = null;
                SimProp prop = null;
                float bestT = 1f;
                Vector2 hitPoint = end;

                for (int i = 0; i < Enemies.Count; i++)
                {
                    SimEnemy enemy = Enemies[i];
                    if (!enemy.Alive)
                    {
                        continue;
                    }

                    float t;
                    if (SimGeom.SegmentRect(muzzle, end, enemy.Rect, out t) && t < bestT)
                    {
                        bestT = t;
                        target = enemy;
                        prop = null;
                        hitPoint = Vector2.Lerp(muzzle, end, t);
                    }
                }

                for (int i = 0; i < Props.Count; i++)
                {
                    SimProp candidate = Props[i];
                    if (candidate.Broken)
                    {
                        continue;
                    }

                    float t;
                    if (SimGeom.SegmentRect(muzzle, end, candidate.Rect, out t) && t < bestT)
                    {
                        bestT = t;
                        target = null;
                        prop = candidate;
                        hitPoint = Vector2.Lerp(muzzle, end, t);
                    }
                }

                if (target != null)
                {
                    anyHit = true;
                    Blood.Spray(hitPoint, aim);
                    DamageEnemy(target, def.Damage, aim, hitPoint, false);
                    EmitParticles(ParticleKind.ImpactFlesh, hitPoint, aim, 5, 0.8f);
                    EmitSfx(SfxId.Impact, hitPoint, 0.3f);
                    Sparks.Add(new Spark { Pos = hitPoint, Life = 0.18f, Size = 5f });
                    end = hitPoint;
                }
                else if (prop != null)
                {
                    bool destroyed = DamageProp(prop, def.Damage, aim, hitPoint);
                    Sparks.Add(new Spark
                    {
                        Pos = hitPoint,
                        Life = 0.16f,
                        Size = destroyed ? 7f : 4f
                    });

                    end = hitPoint;
                }

                // M13: a one frame muzzle spark so the shot origin is readable even when the
                // tracer crosses empty sky.
                Sparks.Add(new Spark { Pos = muzzle, Life = 0.05f, Size = 4f });
                Tracers.Add(new Tracer { A = muzzle, B = end, Life = 0.07f });
            }

            TotalShots++;
            if (anyHit)
            {
                TotalHits++;
            }
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Damage entry point for bullets, fire and explosions.</summary>
        public void DamageEnemy(SimEnemy enemy, float amount, Vector2 dir, Vector2 hitPoint, bool spray)
        {
            if (enemy == null || !enemy.Alive)
            {
                return;
            }

            if (spray)
            {
                Blood.Spray(hitPoint, dir);
            }

            bool killed = enemy.ApplyDamage(amount, dir, hitPoint);
            if (killed)
            {
                Kills++;
                HitStop = enemy.IsBoss ? 0.2f : FxConst.KillHitStop;
                FlashT = FxConst.KillFlashLife;
                if (!enemy.PoolQueued)
                {
                    enemy.PoolQueued = true;
                    Blood.QueuePool(new Vector2(enemy.Pos.x, Blood.GroundY));
                }

                if (enemy.IsBoss)
                {
                    BossDefeated = true;
                    BossActive = false;
                    Shake(0.6f);
                    EmitSfx(SfxId.BossDown, enemy.Pos, 1f);
                    EmitParticles(ParticleKind.Dust, new Vector2(enemy.Pos.x, Blood.GroundY), Vector2.up, 18, 1.6f);
                }
                else
                {
                    EmitSfx(SfxId.EnemyDeath, enemy.Pos, 0.35f);
                }

                DropFromEnemy(enemy);
            }
            else if (enemy.IsBoss)
            {
                if (enemy.IsOverseer)
                {
                    if (enemy.Phase == 1 && enemy.Hp <= enemy.MaxHp * 0.62f)
                    {
                        EnterBossPhase2(enemy);
                    }
                    else if (enemy.Phase == 2 && enemy.Hp <= enemy.MaxHp * 0.3f)
                    {
                        EnterBossPhase3(enemy);
                    }
                }
                else if (enemy.Phase == 1 && enemy.Hp <= enemy.MaxHp * 0.55f)
                {
                    EnterBossPhase2(enemy);
                }
            }
        }

        void EnterBossPhase2(SimEnemy boss)
        {
            boss.Phase = 2;
            if (boss.IsOverseer)
            {
                // No stun for the overseer: the phase change opens the core instead, which is the
                // damage window the whole stage teaches the player to wait for. Reinforcements drop
                // in from above the arena cover so they can never be spawned inside a locker.
                boss.CoreT = 1.8f;
                Shake(0.5f);
                EmitSfx(SfxId.BossRoar, boss.Pos, 1f);
                EmitParticles(ParticleKind.Dust, new Vector2(boss.Pos.x, Blood.GroundY), Vector2.up, 14, 1.4f);
                SpawnDrop(EnemyKind.HeavyGunner, boss.Pos.x - 180f);
                SpawnDrop(EnemyKind.HeavyGunner, boss.Pos.x + 120f);
                SpawnDrop(EnemyKind.Hound, boss.Pos.x - 60f);
                return;
            }

            boss.StunT = 1.1f;
            Shake(0.5f);
            EmitSfx(SfxId.BossRoar, boss.Pos, 1f);
            EmitParticles(ParticleKind.Dust, new Vector2(boss.Pos.x, Blood.GroundY), Vector2.up, 14, 1.4f);
            if (boss.IsDockmaster)
            {
                SpawnEnemy(EnemyKind.EliteGunner, new Vector2(boss.Pos.x - 150f, 0.02f));
                SpawnEnemy(EnemyKind.Hound, new Vector2(boss.Pos.x + 120f, 0.02f));
                return;
            }

            SpawnEnemy(EnemyKind.Hound, new Vector2(boss.Pos.x - 8f, 0.02f));
            SpawnEnemy(EnemyKind.Hound, new Vector2(boss.Pos.x + 30f, 0.02f));
        }

        void EnterBossPhase3(SimEnemy boss)
        {
            boss.Phase = 3;
            boss.CoreT = 1.6f;
            boss.SlideCd = 1.2f;
            Shake(0.6f);
            EmitSfx(SfxId.BossRoar, boss.Pos, 1f);
            EmitParticles(ParticleKind.Dust, new Vector2(boss.Pos.x, Blood.GroundY), Vector2.up, 18, 1.6f);
            SpawnDrop(EnemyKind.HeavyGunner, boss.Pos.x - 150f);
            SpawnDrop(EnemyKind.Hound, boss.Pos.x - 40f);
            SpawnDrop(EnemyKind.Hound, boss.Pos.x + 50f);
        }

        /// <summary>
        /// Reinforcement entrance for the top floor: spawn above the arena cover and let gravity
        /// place the enemy, so a summon can never start embedded in a locker or a crate.
        /// </summary>
        void SpawnDrop(EnemyKind kind, float x)
        {
            float clamped = Mathf.Clamp(x, Bounds.xMin + 40f, Bounds.xMax - 60f);
            SpawnEnemy(kind, new Vector2(clamped, 64f));
        }

        public void HurtPlayer(SimPlayer player, float amount)
        {
            HurtPlayer(player, amount, Vector2.zero, false);
        }

        /// <summary>
        /// M14: source aware damage. The bearing is stored on the world (not on the player) so the
        /// HUD can draw one directional cue without touching the player state machine.
        /// </summary>
        public void HurtPlayer(SimPlayer player, float amount, Vector2 source)
        {
            HurtPlayer(player, amount, source, true);
        }

        void HurtPlayer(SimPlayer player, float amount, Vector2 source, bool hasSource)
        {
            if (player == null || !player.Active)
            {
                return;
            }

            float before = player.Hp;
            player.ApplyDamage(amount);
            if (player.Hp < before)
            {
                HurtFlash = FxConst.HurtRayTime;
                if (hasSource)
                {
                    Vector2 bearing = player.Pos - source;
                    if (bearing.sqrMagnitude > 0.01f)
                    {
                        HurtDir = bearing.normalized;
                        HurtDirT = FxConst.HurtRayTime;
                    }
                }

                Shake(0.08f);
                EmitSfx(SfxId.Hurt, player.Pos, 0.6f);
                EmitParticles(ParticleKind.ImpactFlesh,
                    new Vector2(player.Pos.x, player.Pos.y + player.Size.y * 0.55f), Vector2.up, 4, 0.8f);
            }
        }

        public SimEnemy SpawnEnemy(EnemyKind kind, Vector2 pos)
        {
            SimEnemy enemy = SimEnemy.Create(kind, pos);
            // Co-op used to scale enemy HP x1.35 and damage x1.2 while hidden; solo keeps both 1.0.
            float health = SimConst.CoopEnabled ? 1f + 0.35f * Mathf.Max(0, Players.Count - 1) : 1f;
            enemy.MaxHp *= health;
            enemy.Hp = enemy.MaxHp;
            enemy.DamageScale = SimConst.CoopEnabled
                ? 1f + 0.2f * Mathf.Max(0, Players.Count - 1)
                : 1f;
            Enemies.Add(enemy);
            return enemy;
        }

        public SimEnemy SpawnBoss()
        {
            if (BossActive || BossDefeated)
            {
                return Boss;
            }

            float spawnX = Mathf.Clamp(BossSpawnX, Bounds.xMin + 120f, Bounds.xMax - 60f);
            Boss = SpawnEnemy(BossKind, new Vector2(spawnX, 0.02f));
            BossActive = true;
            float guardMin = Bounds.xMin + 40f;
            float guardMax = Bounds.xMax - 40f;
            if (BossKind == EnemyKind.Boss3)
            {
                // The final gate is held by heavies, not by two thralls. These offsets keep both of
                // them in the clear lanes of the No.76 top floor arena.
                SpawnEnemy(EnemyKind.HeavyGunner, new Vector2(Mathf.Clamp(spawnX - 255f, guardMin, guardMax), 0.02f));
                SpawnEnemy(EnemyKind.HeavyGunner, new Vector2(Mathf.Clamp(spawnX - 25f, guardMin, guardMax), 0.02f));
            }
            else
            {
                SpawnEnemy(EnemyKind.Thrall, new Vector2(Mathf.Clamp(spawnX - 200f, guardMin, guardMax), 0.02f));
                SpawnEnemy(EnemyKind.Thrall, new Vector2(Mathf.Clamp(spawnX + 190f, guardMin, guardMax), 0.02f));
            }
            Shake(0.4f);
            EmitSfx(SfxId.BossRoar, Boss.Pos, 1f);
            return Boss;
        }

        public void BossWallCrash(SimEnemy boss)
        {
            Shake(0.35f);
            EmitSfx(SfxId.ImpactStone, boss.Pos, 0.8f);
            EmitParticles(ParticleKind.ImpactStone, new Vector2(boss.Pos.x, boss.Pos.y + 30f), Vector2.up, 12, 1.3f);
            for (int i = 0; i < 8; i++)
            {
                Sparks.Add(new Spark
                {
                    Pos = new Vector2(boss.Pos.x + Mathf.Sign(boss.Vel.x) * -10f, boss.Pos.y + 20f + i * 6f),
                    Life = 0.25f,
                    Size = 6f
                });
            }
        }

        public void SpawnEnemyBullet(Vector2 pos, Vector2 dir, float speed, float damage, BulletKind kind)
        {
            float radius = kind == BulletKind.Shockwave ? 16f : 3.5f;
            Bullets.Add(new SimBullet
            {
                Pos = pos,
                PrevPos = pos,
                Vel = dir * speed,
                Damage = damage,
                Life = kind == BulletKind.Shockwave ? FxConst.ShockwaveLife : 2.2f,
                Radius = radius,
                Kind = kind
            });
        }

        public void ThrowMolotov(SimPlayer player)
        {
            Vector2 origin = player.Pos + new Vector2(player.Facing * 8f, player.Size.y * 0.7f);
            EmitSfx(SfxId.MolotovThrow, origin, 0.4f);
            Bottles.Add(new SimBottle
            {
                Pos = origin,
                PrevPos = origin,
                Vel = new Vector2(player.Facing * WeaponTable.MolotovSpeedX, WeaponTable.MolotovSpeedY),
                Life = WeaponTable.MolotovLife
            });
        }

        public void Explode(Vector2 center, float radius, float damage, SimProp source)
        {
            Explosions.Add(new ExplosionFx
            {
                Pos = center,
                Radius = radius,
                Life = FxConst.ExplosionLife,
                Age = 0f
            });
            Shake(0.24f);
            EmitSfx(SfxId.Explosion, center, 0.95f);
            EmitParticles(ParticleKind.Explosion, center, Vector2.up, 18, 1.6f);

            for (int i = 0; i < Enemies.Count; i++)
            {
                SimEnemy enemy = Enemies[i];
                if (!enemy.Alive)
                {
                    continue;
                }

                Vector2 target = new Vector2(enemy.Pos.x, enemy.Pos.y + enemy.Size.y * 0.5f);
                float d = (target - center).magnitude;
                if (d <= radius)
                {
                    float falloff = 1f - 0.55f * (d / radius);
                    Vector2 dir = (target - center).sqrMagnitude > 0.001f ? (target - center).normalized : Vector2.up;
                    DamageEnemy(enemy, damage * falloff, dir, target, true);
                }
            }

            for (int i = 0; i < Players.Count; i++)
            {
                SimPlayer player = Players[i];
                if (!player.Active)
                {
                    continue;
                }

                Vector2 target = new Vector2(player.Pos.x, player.Pos.y + player.Size.y * 0.5f);
                if ((target - center).magnitude <= radius)
                {
                    HurtPlayer(player, damage * 0.45f, center);
                }
            }

            for (int i = 0; i < Props.Count; i++)
            {
                SimProp prop = Props[i];
                if (prop == source || prop.Broken)
                {
                    continue;
                }

                Vector2 target = new Vector2(prop.Pos.x, prop.Pos.y + prop.Size.y * 0.5f);
                float d = (target - center).magnitude;
                if (d > radius)
                {
                    continue;
                }

                float falloff = 1f - 0.55f * (d / radius);
                if (prop.IsExplosive)
                {
                    prop.Ignite(FxConst.BarrelFuse + d * 0.0012f);
                }
                else
                {
                    DamageProp(prop, damage * falloff, (target - center).normalized, target);
                }
            }
        }

        public SimPlayer NearestPlayer(SimEnemy enemy, out SimPlayer player, out float dist)
        {
            player = null;
            dist = float.MaxValue;
            for (int i = 0; i < Players.Count; i++)
            {
                SimPlayer candidate = Players[i];
                if (!candidate.Active)
                {
                    continue;
                }

                float d = (candidate.Pos - enemy.Pos).magnitude;
                if (d < dist)
                {
                    dist = d;
                    player = candidate;
                }
            }

            return player;
        }

        public float MaxPlayerX()
        {
            float max = Bounds.xMin;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Active)
                {
                    max = Mathf.Max(max, Players[i].Pos.x);
                }
            }

            return max;
        }

        public int AliveEnemyCount()
        {
            int count = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Alive)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Living mooks only; the butcher never blocks the arena gate from sealing.</summary>
        public int AliveMookCount()
        {
            int count = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Alive && !Enemies[i].IsBoss)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public static class SimGeom
    {
        /// <summary>Segment vs axis aligned rect test, returns the normalised entry time.</summary>
        public static bool SegmentRect(Vector2 a, Vector2 b, Rect rect, out float t)
        {
            Vector2 delta = b - a;
            float tMin = 0f;
            float tMax = 1f;

            if (Mathf.Abs(delta.x) < 1e-6f)
            {
                if (a.x < rect.xMin || a.x > rect.xMax)
                {
                    t = 0f;
                    return false;
                }
            }
            else
            {
                float t1 = (rect.xMin - a.x) / delta.x;
                float t2 = (rect.xMax - a.x) / delta.x;
                if (t1 > t2)
                {
                    float swap = t1;
                    t1 = t2;
                    t2 = swap;
                }

                tMin = Mathf.Max(tMin, t1);
                tMax = Mathf.Min(tMax, t2);
                if (tMin > tMax)
                {
                    t = 0f;
                    return false;
                }
            }

            if (Mathf.Abs(delta.y) < 1e-6f)
            {
                if (a.y < rect.yMin || a.y > rect.yMax)
                {
                    t = 0f;
                    return false;
                }
            }
            else
            {
                float t1 = (rect.yMin - a.y) / delta.y;
                float t2 = (rect.yMax - a.y) / delta.y;
                if (t1 > t2)
                {
                    float swap = t1;
                    t1 = t2;
                    t2 = swap;
                }

                tMin = Mathf.Max(tMin, t1);
                tMax = Mathf.Min(tMax, t2);
                if (tMin > tMax)
                {
                    t = 0f;
                    return false;
                }
            }

            t = tMin;
            return true;
        }

        public static bool Overlap(Rect a, Rect b)
        {
            return a.xMin < b.xMax && a.xMax > b.xMin && a.yMin < b.yMax && a.yMax > b.yMin;
        }
    }
}
