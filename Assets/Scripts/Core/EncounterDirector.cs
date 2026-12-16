using UnityEngine;

namespace M0.Sim
{
    /// <summary>
    /// Minimal encounter director: a linear table of trigger x + spawn list. A wave spawns once the
    /// co-op party reaches its trigger and the previous wave is dead, which keeps the pressure even
    /// for a first time player (8-10 min) while a skilled run can push through in about 6.
    ///
    /// Trigger values are authored against LevelM3 zone boundaries (alley 0-1300, street 1300-2700,
    /// bar 2700-3900, plaza 3900-5100).
    /// </summary>
    public sealed class EncounterDirector
    {
        public struct Spawn
        {
            public EnemyKind Kind;
            public float X;
            public float Y;
        }

        sealed class Wave
        {
            public float TriggerX;
            public string Tag;
            public Spawn[] Spawns;
        }

        static Spawn S(EnemyKind kind, float x)
        {
            return S(kind, x, 0.02f);
        }

        static Spawn S(EnemyKind kind, float x, float y)
        {
            Spawn s = new Spawn();
            s.Kind = kind;
            s.X = x;
            s.Y = y;
            return s;
        }

        static readonly Wave[] Waves =
        {
            // ---- alley: teach melee, then a gunner, then the hound charge
            new Wave { TriggerX = 300f, Tag = "ALLEY CONTACT", Spawns = new[] { S(EnemyKind.Thrall, 445f), S(EnemyKind.Thrall, 490f) } },
            new Wave { TriggerX = 500f, Tag = "ALLEY ROOFTOP", Spawns = new[] { S(EnemyKind.Gunner, 300f, 48.02f), S(EnemyKind.Gunner, 470f, 92.02f), S(EnemyKind.Thrall, 520f) } },
            new Wave { TriggerX = 620f, Tag = "ALLEY PUSH", Spawns = new[] { S(EnemyKind.Thrall, 700f), S(EnemyKind.Thrall, 745f), S(EnemyKind.Gunner, 880f) } },
            new Wave { TriggerX = 900f, Tag = "ALLEY HOUNDS", Spawns = new[] { S(EnemyKind.Hound, 985f), S(EnemyKind.Hound, 1035f), S(EnemyKind.Gunner, 1100f) } },
            new Wave { TriggerX = 1140f, Tag = "ALLEY AMBUSH", Spawns = new[] { S(EnemyKind.Thrall, 1210f), S(EnemyKind.Thrall, 1245f), S(EnemyKind.Knifer, 1275f) } },

            // ---- street: ranged pressure from the shop fronts
            new Wave { TriggerX = 1450f, Tag = "STREET PATROL", Spawns = new[] { S(EnemyKind.Thrall, 1620f), S(EnemyKind.Thrall, 1655f), S(EnemyKind.Thrall, 1690f) } },
            new Wave { TriggerX = 1700f, Tag = "STREET CROSSFIRE", Spawns = new[] { S(EnemyKind.Gunner, 1740f), S(EnemyKind.Gunner, 1780f) } },
            new Wave { TriggerX = 1980f, Tag = "STREET DOGS", Spawns = new[] { S(EnemyKind.Hound, 2060f), S(EnemyKind.Hound, 2110f), S(EnemyKind.Thrall, 2160f), S(EnemyKind.Thrall, 2190f) } },
            new Wave { TriggerX = 2100f, Tag = "STREET SNIPERS", Spawns = new[] { S(EnemyKind.Gunner, 1990f, 88.02f), S(EnemyKind.Gunner, 2100f, 88.02f), S(EnemyKind.Thrall, 2140f), S(EnemyKind.Thrall, 2170f) } },
            new Wave { TriggerX = 2260f, Tag = "STREET KNIVES", Spawns = new[] { S(EnemyKind.Knifer, 2340f), S(EnemyKind.Knifer, 2370f), S(EnemyKind.Gunner, 2410f) } },
            new Wave { TriggerX = 2520f, Tag = "STREET BLOCKADE", Spawns = new[] { S(EnemyKind.Thrall, 2620f), S(EnemyKind.Thrall, 2650f), S(EnemyKind.Gunner, 2600f), S(EnemyKind.Knifer, 2675f) } },

            // ---- bar: tight interior, mixed melee and ranged
            new Wave { TriggerX = 2820f, Tag = "BAR KNIVES", Spawns = new[] { S(EnemyKind.Knifer, 2950f, 54.02f), S(EnemyKind.Knifer, 3010f, 54.02f) } },
            new Wave { TriggerX = 3050f, Tag = "BAR PATRONS", Spawns = new[] { S(EnemyKind.Thrall, 3230f), S(EnemyKind.Thrall, 3262f), S(EnemyKind.Gunner, 3300f), S(EnemyKind.Gunner, 3332f) } },
            new Wave { TriggerX = 3300f, Tag = "BAR DOGS", Spawns = new[] { S(EnemyKind.Hound, 3380f), S(EnemyKind.Hound, 3420f), S(EnemyKind.Knifer, 3460f), S(EnemyKind.Knifer, 3485f) } },
            new Wave { TriggerX = 3440f, Tag = "BAR MEZZANINE", Spawns = new[] { S(EnemyKind.Gunner, 3590f, 112.02f), S(EnemyKind.Gunner, 3630f, 112.02f), S(EnemyKind.Knifer, 3500f), S(EnemyKind.Knifer, 3520f) } },
            new Wave { TriggerX = 3560f, Tag = "BAR LAST CALL", Spawns = new[] { S(EnemyKind.Gunner, 3640f), S(EnemyKind.Gunner, 3680f), S(EnemyKind.Gunner, 3715f), S(EnemyKind.Thrall, 3740f), S(EnemyKind.Thrall, 3770f) } },
            new Wave { TriggerX = 3780f, Tag = "BAR BACK DOOR", Spawns = new[] { S(EnemyKind.Thrall, 3835f), S(EnemyKind.Thrall, 3860f), S(EnemyKind.Thrall, 3885f), S(EnemyKind.Knifer, 3905f), S(EnemyKind.Knifer, 3925f) } },

            // ---- plaza: last stand before the butcher
            new Wave { TriggerX = 4020f, Tag = "PLAZA GUARD", Spawns = new[] { S(EnemyKind.Hound, 4110f), S(EnemyKind.Hound, 4140f), S(EnemyKind.Gunner, 4180f) } },
            new Wave { TriggerX = 4180f, Tag = "PLAZA LAST STAND", Spawns = new[] { S(EnemyKind.Thrall, 4310f), S(EnemyKind.Thrall, 4340f), S(EnemyKind.Gunner, 4370f), S(EnemyKind.Knifer, 4390f) } }
        };

        /// <summary>Inside the closed arena; the gate is at 4320, seals at 4364 and the checkpoint is 4364.</summary>
        public const float BossTriggerX = 4400f;

        public int Index;
        public float Cooldown;
        public bool BossSpawned;

        public int TotalWaves { get { return Waves.Length; } }
        public int WaveNumber { get { return Mathf.Min(Index + (BossSpawned ? 0 : 1), Waves.Length); } }

        public string NextTag
        {
            get { return Index < Waves.Length ? Waves[Index].Tag : "BUTCHER"; }
        }

        public void Reset()
        {
            Index = 0;
            Cooldown = 0f;
            BossSpawned = false;
        }

        public void Tick(SimWorld world, float dt)
        {
            if (Cooldown > 0f)
            {
                Cooldown -= dt;
            }

            if (Index < Waves.Length)
            {
                Wave wave = Waves[Index];
                if (world.MaxPlayerX() >= wave.TriggerX && world.AliveEnemyCount() == 0 && Cooldown <= 0f)
                {
                    for (int i = 0; i < wave.Spawns.Length; i++)
                    {
                        Spawn spawn = wave.Spawns[i];
                        world.SpawnEnemy(spawn.Kind, new Vector2(spawn.X, spawn.Y));
                    }

                    Index++;
                    Cooldown = 0.9f;
                }

                return;
            }

            if (!BossSpawned && world.MaxPlayerX() >= BossTriggerX && world.AliveEnemyCount() == 0)
            {
                BossSpawned = true;
                world.SpawnBoss();
            }
        }
    }
}
