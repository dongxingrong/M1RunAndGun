using UnityEngine;

namespace M0.Sim
{
    /// <summary>
    /// Minimal encounter director: a linear table of trigger x + spawn list, one table per stage.
    /// A wave spawns once the co-op party reaches its trigger and the previous wave is dead, which
    /// keeps the pressure even for a first time player while a skilled run can push through faster.
    ///
    /// Stage 1 triggers are authored against the alley 0-1300 / street 1300-2700 / bar 2700-3900 /
    /// plaza 3900-5100 split. Stage 2 uses docks 0-1700 / warehouse 1700-3600 / loading 3600-5000
    /// and adds elite gunners to the mix.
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

        static readonly Wave[] WavesOne =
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

        static readonly Wave[] WavesTwo =
        {
            // ---- docks: container yard, pressure from the stacks and the crane deck
            new Wave { TriggerX = 240f, Tag = "DOCK PATROL", Spawns = new[] { S(EnemyKind.Thrall, 380f), S(EnemyKind.Thrall, 415f), S(EnemyKind.Thrall, 450f) } },
            new Wave { TriggerX = 430f, Tag = "CRANE CROSSFIRE", Spawns = new[] { S(EnemyKind.Gunner, 430f, 96.02f), S(EnemyKind.Gunner, 560f, 132.02f), S(EnemyKind.Thrall, 640f) } },
            new Wave { TriggerX = 620f, Tag = "YARD DOGS", Spawns = new[] { S(EnemyKind.Hound, 720f), S(EnemyKind.Hound, 760f), S(EnemyKind.Thrall, 830f) } },
            new Wave { TriggerX = 800f, Tag = "CONTAINER PUSH", Spawns = new[] { S(EnemyKind.Thrall, 900f), S(EnemyKind.Thrall, 935f), S(EnemyKind.Knifer, 975f), S(EnemyKind.Gunner, 950f, 120.02f) } },
            new Wave { TriggerX = 1020f, Tag = "DOCK ELITE", Spawns = new[] { S(EnemyKind.EliteGunner, 1180f, 60.02f), S(EnemyKind.Thrall, 1150f), S(EnemyKind.Thrall, 1250f), S(EnemyKind.Knifer, 1280f) } },
            new Wave { TriggerX = 1300f, Tag = "MOORING AMBUSH", Spawns = new[] { S(EnemyKind.Knifer, 1400f), S(EnemyKind.Knifer, 1430f), S(EnemyKind.Hound, 1470f), S(EnemyKind.Gunner, 1320f, 140.02f) } },

            // ---- warehouse: catwalk gunners, shelving lanes and a second elite
            new Wave { TriggerX = 1780f, Tag = "WAREHOUSE ENTRY", Spawns = new[] { S(EnemyKind.Thrall, 1900f), S(EnemyKind.Thrall, 1935f), S(EnemyKind.Gunner, 1900f, 112.02f) } },
            new Wave { TriggerX = 1980f, Tag = "RACK CROSSFIRE", Spawns = new[] { S(EnemyKind.Gunner, 2080f, 148.02f), S(EnemyKind.Gunner, 2190f, 148.02f), S(EnemyKind.Knifer, 2150f) } },
            new Wave { TriggerX = 2200f, Tag = "CATWALK SNIPERS", Spawns = new[] { S(EnemyKind.Gunner, 2420f, 96.02f), S(EnemyKind.Gunner, 2470f, 96.02f), S(EnemyKind.Thrall, 2450f), S(EnemyKind.Thrall, 2480f) } },
            new Wave { TriggerX = 2480f, Tag = "FORKLIFT CHARGE", Spawns = new[] { S(EnemyKind.Hound, 2620f), S(EnemyKind.Hound, 2655f), S(EnemyKind.Thrall, 2700f), S(EnemyKind.Knifer, 2725f) } },
            new Wave { TriggerX = 2720f, Tag = "SHELF AMBUSH", Spawns = new[] { S(EnemyKind.Knifer, 2870f), S(EnemyKind.Knifer, 2900f), S(EnemyKind.Gunner, 2720f, 142.02f), S(EnemyKind.Gunner, 2780f, 142.02f) } },
            new Wave { TriggerX = 2960f, Tag = "ELITE PATROL", Spawns = new[] { S(EnemyKind.EliteGunner, 3120f), S(EnemyKind.Gunner, 3160f), S(EnemyKind.Thrall, 3185f), S(EnemyKind.Hound, 3205f) } },
            new Wave { TriggerX = 3200f, Tag = "MEZZANINE", Spawns = new[] { S(EnemyKind.Gunner, 3220f, 150.02f), S(EnemyKind.Gunner, 3270f, 150.02f), S(EnemyKind.Knifer, 3330f), S(EnemyKind.Knifer, 3360f) } },
            new Wave { TriggerX = 3400f, Tag = "WAREHOUSE LAST CALL", Spawns = new[] { S(EnemyKind.Thrall, 3500f), S(EnemyKind.Thrall, 3530f), S(EnemyKind.EliteGunner, 3560f), S(EnemyKind.Gunner, 3480f, 100.02f) } },

            // ---- loading dock: heaviest mix, then the dockmaster
            new Wave { TriggerX = 3700f, Tag = "DOCK RAMP", Spawns = new[] { S(EnemyKind.Thrall, 3800f), S(EnemyKind.Thrall, 3830f), S(EnemyKind.Gunner, 3900f, 140.02f), S(EnemyKind.Knifer, 3870f) } },
            new Wave { TriggerX = 3920f, Tag = "TRAILER FIGHT", Spawns = new[] { S(EnemyKind.Hound, 4060f), S(EnemyKind.Hound, 4095f), S(EnemyKind.EliteGunner, 4150f), S(EnemyKind.Thrall, 4110f) } },
            new Wave { TriggerX = 4140f, Tag = "LOADING BAY", Spawns = new[] { S(EnemyKind.Gunner, 4250f, 132.02f), S(EnemyKind.Gunner, 4300f, 132.02f), S(EnemyKind.Thrall, 4310f), S(EnemyKind.Knifer, 4340f) } },
            new Wave { TriggerX = 4280f, Tag = "FINAL GUARD", Spawns = new[] { S(EnemyKind.Thrall, 4360f), S(EnemyKind.Thrall, 4390f), S(EnemyKind.EliteGunner, 4395f), S(EnemyKind.Hound, 4350f) } }
        };

        /// <summary>Stage 1 trigger sits inside the plaza arena (gate 4320, checkpoint 4364).</summary>
        public const float BossTriggerOne = 4400f;

        /// <summary>Stage 2 trigger sits inside the loading dock arena (gate 4410, checkpoint 4420).</summary>
        public const float BossTriggerTwo = 4470f;

        public int Index;
        public float Cooldown;
        public bool BossSpawned;

        readonly Wave[] waves;
        readonly float bossTriggerX;

        public EncounterDirector()
            : this(1)
        {
        }

        public EncounterDirector(int levelIndex)
        {
            waves = levelIndex >= 2 ? WavesTwo : WavesOne;
            bossTriggerX = levelIndex >= 2 ? BossTriggerTwo : BossTriggerOne;
        }

        public int TotalWaves { get { return waves.Length; } }
        public int WaveNumber { get { return Mathf.Min(Index + (BossSpawned ? 0 : 1), waves.Length); } }
        public float BossTriggerX { get { return bossTriggerX; } }

        public string NextTag
        {
            get { return Index < waves.Length ? waves[Index].Tag : "BOSS"; }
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

            if (Index < waves.Length)
            {
                Wave wave = waves[Index];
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

            if (!BossSpawned && world.MaxPlayerX() >= bossTriggerX && world.AliveEnemyCount() == 0)
            {
                BossSpawned = true;
                world.SpawnBoss();
            }
        }
    }
}
