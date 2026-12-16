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
        public readonly BloodSystem Blood = new BloodSystem();
        public readonly EncounterDirector Director = new EncounterDirector();

        public Rect Bounds;
        public int Ticks;
        public int TotalShots;

        /// <summary>Kill feedback timers. Decremented in real time, the sim itself is frozen.</summary>
        public float HitStop;
        public float FlashT;
        public float HurtFlash;
        public float ShakeT;

        public float RunTime;
        public string ZoneName = "ALLEY";
        public int WaveNumber;
        public int WaveTotal;

        public Vector2 Checkpoint;
        public float CheckpointToastT;
        public int CheckpointIndex;

        public SimEnemy Boss;
        public bool BossActive;
        public bool BossDefeated;
        public float WipeT;

        float[] checkpoints = new float[0];
        readonly System.Random rng = new System.Random(31337);

        public SimWorld(Rect bounds)
        {
            Bounds = bounds;
            Checkpoint = new Vector2(bounds.xMin + 70f, 0.01f);
            WaveTotal = Director.TotalWaves;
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

        public void Tick(float dt, IList<InputSnapshot> inputs)
        {
            Ticks++;
            RunTime += dt;
            CheckpointToastT = Mathf.Max(0f, CheckpointToastT - dt);
            WaveNumber = Director.WaveNumber;
            WaveTotal = Director.TotalWaves;

            Director.Tick(this, dt);
            TickPlayers(dt, inputs);
            TickEnemies(dt);
            TickBullets(dt);
            TickBottles(dt);
            TickFires(dt);
            TickProps(dt);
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
                        HurtPlayer(player, bullet.Damage);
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
            Fires.Add(new FireZone(new Vector2(at.x, Blood.GroundY),
                WeaponTable.FireRadius, WeaponTable.FireLife, WeaponTable.FireDps));
            Shake(0.12f);
            for (int i = 0; i < 5; i++)
            {
                Sparks.Add(new Spark
                {
                    Pos = new Vector2(at.x + ((float)rng.NextDouble() - 0.5f) * 40f, Blood.GroundY + 6f),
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
                    if (prop.IsBarrel && !prop.Broken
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
                    if (activeCount > 0)
                    {
                        player.EnterDowned();
                    }
                    else
                    {
                        player.EnterDeath();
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
                    }
                }

                if (player.Dead)
                {
                    player.DeadT += dt;
                    if (player.DeadT >= SimConst.RespawnDelay)
                    {
                        player.FinishRespawn(RespawnPoint(player), false);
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
                Checkpoint = new Vector2(checkpoints[i] + 26f, 0.01f);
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

            player.EnterDeath();
        }

        /// <summary>Hitscan shot. Walls, props and enemies are resolved inside the simulation step.</summary>
        public void SpawnShot(SimPlayer player, WeaponDef def)
        {
            Vector2 muzzle = player.Pos
                             + new Vector2(0f, player.Size.y * 0.62f)
                             + player.Aim * (player.Size.x * 0.55f + 0.08f);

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
                    Blood.Spray(hitPoint, aim);
                    DamageEnemy(target, def.Damage, aim, hitPoint, false);
                    Sparks.Add(new Spark { Pos = hitPoint, Life = 0.18f, Size = 5f });
                    end = hitPoint;
                }
                else if (prop != null)
                {
                    bool destroyed = prop.ApplyDamage(def.Damage);
                    Sparks.Add(new Spark
                    {
                        Pos = hitPoint,
                        Life = 0.16f,
                        Size = destroyed ? 7f : 4f
                    });

                    end = hitPoint;
                }

                Tracers.Add(new Tracer { A = muzzle, B = end, Life = 0.07f });
            }

            TotalShots++;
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
                }
            }
            else if (enemy.IsBoss && enemy.Phase == 1 && enemy.Hp <= enemy.MaxHp * 0.55f)
            {
                EnterBossPhase2(enemy);
            }
        }

        void EnterBossPhase2(SimEnemy boss)
        {
            boss.Phase = 2;
            boss.StunT = 1.1f;
            Shake(0.5f);
            SpawnEnemy(EnemyKind.Hound, new Vector2(boss.Pos.x - 8f, 0.02f));
            SpawnEnemy(EnemyKind.Hound, new Vector2(boss.Pos.x + 30f, 0.02f));
        }

        public void HurtPlayer(SimPlayer player, float amount)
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
                Shake(0.08f);
            }
        }

        public SimEnemy SpawnEnemy(EnemyKind kind, Vector2 pos)
        {
            SimEnemy enemy = SimEnemy.Create(kind, pos);
            float health = 1f + 0.35f * Mathf.Max(0, Players.Count - 1);
            enemy.MaxHp *= health;
            enemy.Hp = enemy.MaxHp;
            enemy.DamageScale = 1f + 0.2f * Mathf.Max(0, Players.Count - 1);
            Enemies.Add(enemy);
            return enemy;
        }

        public void SpawnBoss()
        {
            if (BossActive || BossDefeated)
            {
                return;
            }

            Boss = SpawnEnemy(EnemyKind.Boss, new Vector2(4760f, 0.02f));
            BossActive = true;
            SpawnEnemy(EnemyKind.Thrall, new Vector2(4560f, 0.02f));
            SpawnEnemy(EnemyKind.Thrall, new Vector2(4950f, 0.02f));
            Shake(0.4f);
        }

        public void BossWallCrash(SimEnemy boss)
        {
            Shake(0.35f);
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
                    HurtPlayer(player, damage * 0.45f);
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

                if (prop.IsBarrel)
                {
                    prop.Ignite(FxConst.BarrelFuse + d * 0.0012f);
                }
                else
                {
                    prop.ApplyDamage(damage);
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
