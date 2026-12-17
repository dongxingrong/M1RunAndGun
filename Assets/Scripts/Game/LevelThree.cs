using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;
using static M0.Game.LevelBuild;

namespace M0.Game
{
    /// <summary>
    /// Stage 3: the Paramount and No. 76, roughly 5200 u, pushed in three beats.
    ///   paramount 0-1800     marquee entrance, lobby and the ballroom floor
    ///   backstage 1800-3400  corridors, dressing rooms, prop store and the back stairs
    ///   hq        3400-5200  No. 76 reception, offices and the top floor arena
    /// Same 64 u scale and palette as stages 1 and 2; every visual is painted procedurally.
    /// </summary>
    public static class LevelThree
    {
        public const int Index = 3;
        public const string Label = "STAGE 3";
        public const string BossName = "THE OVERSEER";
        public const float BossSpawnX = 5060f;
        public const float Width = 5200f;
        public const float GroundY = 0f;

        public static readonly Rect Bounds = new Rect(0f, -4f, Width, 364f);
        public static readonly Vector2 SpawnA = new Vector2(60f, 0.01f);
        public static readonly Vector2 SpawnB = new Vector2(94f, 0.01f);

        /// <summary>Final gate on the top floor; the checkpoint sits just inside it.</summary>
        public const float GateX = 4580f;
        public static readonly float[] Checkpoints = { 60f, 720f, 1420f, 1900f, 2400f, 2900f, 3450f, 4000f, 4620f };

        public const float BackstageX = 1800f;
        public const float HqX = 3400f;

        public static string ZoneAt(float x)
        {
            if (x < BackstageX)
            {
                return "PARAMOUNT";
            }

            return x < HqX ? "BACKSTAGE" : "HQ";
        }

        public static void ApplyWorld(SimWorld world)
        {
            world.LevelIndex = Index;
            world.LevelLabel = Label;
            world.BossName = BossName;
            world.BossKind = EnemyKind.Boss3;
            world.BossSpawnX = BossSpawnX;
            world.SetCheckpoints(Checkpoints);
            world.SetFallbackSpawn(SpawnA);
        }

        public static List<PropView> Build(Transform root, SimWorld world, out ArenaGateView gate)
        {
            List<PropView> propViews = new List<PropView>();

            Transform l5 = new GameObject("L5_Gameplay").transform;
            l5.SetParent(root, false);

            // ---- continuous floor and the two end walls
            Box(l5, "Ground", Width * 0.5f, -20f, Width, 40f, null);
            GameObject groundArt = new GameObject("GroundArt");
            groundArt.transform.SetParent(l5, false);
            groundArt.transform.position = new Vector3(0f, -60f, 0f);
            SpriteRenderer groundSr = groundArt.AddComponent<SpriteRenderer>();
            groundSr.sprite = ArtDraw.Ground(Width, 60f);
            groundSr.sortingOrder = 0;

            Box(l5, "WallL", -10f, 200f, 20f, 400f, null);
            Box(l5, "WallR", Width + 10f, 200f, 20f, 400f, null);

            Backdrop(l5, "ParamountBack", 0f, BackstageX, ArtDraw.BackdropZone.Paramount);
            Backdrop(l5, "BackstageBack", BackstageX, HqX - BackstageX, ArtDraw.BackdropZone.Backstage);
            Backdrop(l5, "HqBack", HqX, Width - HqX, ArtDraw.BackdropZone.HqTop);

            // ---- paramount: marquee, lobby, ballroom
            Stone(l5, "P_PillarA", 300f, 20f, 44f, 40f);
            Crate(l5, "P_Ticket", 640f, 24f, 90f, 48f);
            Crate(l5, "P_Bar", 820f, 30f, 180f, 60f);

            OneWay(l5, "P_CanopyA", 200f, 84f, 160f);
            OneWay(l5, "P_CanopyB", 420f, 116f, 140f);

            Stone(l5, "B_ColumnA", 1010f, 40f, 40f, 80f);
            Stone(l5, "B_ColumnB", 1390f, 40f, 40f, 80f);
            Crate(l5, "B_Stage", 1600f, 26f, 260f, 52f);

            OneWay(l5, "B_BoxA", 1020f, 122f, 180f);
            OneWay(l5, "B_BoxB", 1320f, 150f, 160f);
            OneWay(l5, "B_LedgeA", 1560f, 176f, 130f);

            // ---- backstage: corridor, dressing rooms, prop store, back stairs
            Crate(l5, "S_DressA", 2150f, 24f, 80f, 48f);
            Crate(l5, "S_Store", 2350f, 28f, 100f, 56f);
            Crate(l5, "S_DressB", 2700f, 24f, 80f, 48f);
            Crate(l5, "S_DressC", 3150f, 24f, 70f, 48f);

            OneWay(l5, "S_CatA", 2050f, 112f, 220f);
            OneWay(l5, "S_CatB", 2500f, 136f, 200f);
            OneWay(l5, "S_CatC", 2950f, 112f, 220f);
            OneWay(l5, "S_StepA", 3150f, 62f, 100f);
            OneWay(l5, "S_StepB", 3290f, 98f, 100f);
            OneWay(l5, "S_StepC", 3420f, 134f, 100f);

            // ---- No. 76: reception, offices, top floor arena
            Crate(l5, "H_Desk", 3600f, 24f, 120f, 48f);
            Crate(l5, "H_Vault", 4150f, 30f, 100f, 60f);
            Crate(l5, "H_Cab", 4300f, 26f, 70f, 52f);
            Crate(l5, "H_Table", 4450f, 24f, 90f, 48f);

            OneWay(l5, "H_MezA", 3800f, 112f, 200f);
            OneWay(l5, "H_MezB", 4120f, 144f, 200f);
            OneWay(l5, "H_PlatA", 4700f, 96f, 160f);
            OneWay(l5, "H_PlatB", 4880f, 132f, 160f);
            OneWay(l5, "H_PlatC", 5060f, 96f, 160f);

            // ---- destructible cover, same four tiers as stages 1 and 2
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 470f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 1080f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 1250f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 1830f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 2050f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 2560f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 3050f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 3372f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 3720f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 4540f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 4760f, 0f, 60f, 40f);
            AddProp(l5, world, propViews, PropTier.Wood, PropShape.Crate, 4850f, 0f, 60f, 40f);

            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 380f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 1960f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 2480f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 3300f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 3850f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 3980f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 4920f, 0f, 54f, 46f);
            AddProp(l5, world, propViews, PropTier.Metal, PropShape.Locker, 5140f, 0f, 54f, 46f);

            AddProp(l5, world, propViews, PropTier.Masonry, PropShape.Block, 120f, 0f, 64f, 56f);
            AddProp(l5, world, propViews, PropTier.Masonry, PropShape.Block, 1900f, 0f, 64f, 56f);
            AddProp(l5, world, propViews, PropTier.Masonry, PropShape.Block, 2820f, 0f, 64f, 52f);
            AddProp(l5, world, propViews, PropTier.Masonry, PropShape.Block, 3440f, 0f, 64f, 56f);
            AddProp(l5, world, propViews, PropTier.Masonry, PropShape.Block, 4050f, 0f, 60f, 52f);

            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 1200f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 2960f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 3200f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 4372f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 4660f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 4692f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 4970f, 0f, 26f, 36f);
            AddProp(l5, world, propViews, PropTier.Explosive, PropShape.Barrel, 5002f, 0f, 26f, 36f);

            // ---- final gate and the boss arena behind it
            world.SetArenaGate(GateX);
            gate = ArenaGateView.Create(l5, GateX);

            for (int i = 0; i < Checkpoints.Length; i++)
            {
                CheckpointPad(l5, Checkpoints[i], i == 0);
            }

            float[] lamps =
            {
                140f, 420f, 700f, 980f, 1260f, 1540f, 1820f, 2100f, 2400f, 2700f,
                3000f, 3300f, 3580f, 3880f, 4180f, 4470f, 4700f, 4950f, 5140f
            };
            for (int i = 0; i < lamps.Length; i++)
            {
                LightPool(l5, lamps[i]);
            }

            return propViews;
        }
    }
}
