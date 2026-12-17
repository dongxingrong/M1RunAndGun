using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;
using static M0.Game.LevelBuild;

namespace M0.Game
{
    /// <summary>
    /// Stage 2: the docks, roughly 5000 u, pushed in three beats.
    ///   docks     0-1700     container yard, crane gantries, open water behind
    ///   warehouse 1700-3600  interior shelving, catwalks, tight lanes
    ///   loading   3600-5000  loading dock and the dockmaster arena behind a portcullis
    /// Same 64 u scale and palette as stage 1; every visual is painted procedurally at runtime.
    /// </summary>
    public static class LevelTwo
    {
        public const int Index = 2;
        public const string Label = "STAGE 2";
        public const string BossName = "THE DOCKMASTER";
        public const float BossSpawnX = 4900f;
        public const float Width = 5000f;
        public const float GroundY = 0f;

        public static readonly Rect Bounds = new Rect(0f, -4f, Width, 364f);
        public static readonly Vector2 SpawnA = new Vector2(60f, 0.01f);
        public static readonly Vector2 SpawnB = new Vector2(94f, 0.01f);

        /// <summary>Portcullis at the loading dock; the checkpoint sits just inside it.</summary>
        public const float GateX = 4410f;
        public static readonly float[] Checkpoints = { 60f, 780f, 1720f, 2620f, 3560f, 4020f, 4460f };

        public const float WarehouseX = 1700f;
        public const float LoadingX = 3600f;

        public static string ZoneAt(float x)
        {
            if (x < WarehouseX)
            {
                return "DOCKS";
            }

            return x < LoadingX ? "WAREHOUSE" : "LOADING";
        }

        public static void ApplyWorld(SimWorld world)
        {
            world.LevelIndex = Index;
            world.LevelLabel = Label;
            world.BossName = BossName;
            world.BossKind = EnemyKind.Boss2;
            world.BossSpawnX = BossSpawnX;
            world.SetCheckpoints(Checkpoints);
            world.SetFallbackSpawn(SpawnA);
        }

        public static List<PropView> Build(Transform root, SimWorld world, out ArenaGateView gate)
        {
            List<PropView> propViews = new List<PropView>();

            Transform l3 = new GameObject("L4_Gameplay").transform;
            l3.SetParent(root, false);

            // ---- continuous quay floor and room walls
            Box(l3, "Ground", Width * 0.5f, -20f, Width, 40f, null);
            GameObject groundArt = new GameObject("GroundArt");
            groundArt.transform.SetParent(l3, false);
            groundArt.transform.position = new Vector3(0f, -60f, 0f);
            SpriteRenderer groundSr = groundArt.AddComponent<SpriteRenderer>();
            groundSr.sprite = ArtDraw.Ground(Width, 60f);
            groundSr.sortingOrder = 0;

            Box(l3, "WallL", -10f, 200f, 20f, 400f, null);
            Box(l3, "WallR", Width + 10f, 200f, 20f, 400f, null);

            Backdrop(l3, "DocksBack", 0f, WarehouseX, ArtDraw.BackdropZone.Docks);
            Backdrop(l3, "WarehouseBack", WarehouseX, LoadingX - WarehouseX, ArtDraw.BackdropZone.Warehouse);
            Backdrop(l3, "LoadingBack", LoadingX, Width - LoadingX, ArtDraw.BackdropZone.Loading);

            // ---- docks: container yard, cranes and mooring bollards
            Container(l3, "ContainerA", 320f, 25f, 96f, 50f);
            Container(l3, "ContainerB", 620f, 25f, 72f, 50f);
            Container(l3, "ContainerC", 1180f, 30f, 120f, 60f);
            Container(l3, "ContainerD", 1600f, 26f, 80f, 52f);

            OneWay(l3, "D_PlatA", 180f, 72f, 150f);
            OneWay(l3, "D_PlatB", 430f, 96f, 130f);
            OneWay(l3, "D_PlatC", 560f, 132f, 110f);
            OneWay(l3, "D_PlatD", 760f, 84f, 140f);
            OneWay(l3, "D_PlatE", 950f, 120f, 150f);
            OneWay(l3, "D_PlatF", 1110f, 96f, 110f);
            OneWay(l3, "D_PlatG", 1320f, 140f, 170f);
            OneWay(l3, "D_PlatH", 1500f, 92f, 140f);

            // ---- warehouse: shelving blocks and catwalks
            Crate(l3, "RackA", 1820f, 24f, 70f, 48f);
            Crate(l3, "RackB", 2080f, 28f, 90f, 56f);
            Crate(l3, "RackC", 2380f, 24f, 70f, 48f);
            Crate(l3, "RackD", 2700f, 26f, 80f, 52f);
            Crate(l3, "RackE", 3020f, 28f, 90f, 56f);
            Crate(l3, "RackF", 3340f, 24f, 70f, 48f);

            OneWay(l3, "W_PlatA", 1900f, 112f, 200f);
            OneWay(l3, "W_PlatB", 2160f, 148f, 170f);
            OneWay(l3, "W_PlatC", 2420f, 96f, 190f);
            OneWay(l3, "W_PlatD", 2700f, 142f, 180f);
            OneWay(l3, "W_PlatE", 2960f, 104f, 190f);
            OneWay(l3, "W_PlatF", 3220f, 150f, 170f);
            OneWay(l3, "W_PlatG", 3480f, 100f, 160f);

            // ---- loading dock: trailers, dock bumpers and the arena
            Crate(l3, "TrailerA", 3920f, 30f, 150f, 60f);
            Crate(l3, "TrailerB", 4620f, 30f, 140f, 60f);

            OneWay(l3, "L_PlatA", 3700f, 104f, 170f);
            OneWay(l3, "L_PlatB", 3900f, 140f, 160f);
            OneWay(l3, "L_PlatC", 4100f, 84f, 150f);
            OneWay(l3, "L_PlatD", 4520f, 132f, 160f);
            OneWay(l3, "L_PlatE", 4600f, 88f, 160f);
            OneWay(l3, "L_PlatF", 4850f, 120f, 170f);

            // ---- destructible cover, same four tiers as stage 1
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 210f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 700f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 1360f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 1950f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 2500f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 3190f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 3500f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 3800f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 4230f, 0f, 60f, 40f);

            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 880f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 1460f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 2210f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 2850f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 3425f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 3660f, 0f, 54f, 46f);

            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 1050f, 0f, 64f, 56f);
            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 2300f, 0f, 60f, 52f);
            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 3110f, 0f, 60f, 52f);
            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 4050f, 0f, 64f, 56f);
            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 4960f, 0f, 60f, 52f);

            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 480f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 512f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 544f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 780f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 812f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 1500f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 1532f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 2550f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 2582f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 3250f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 3282f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4300f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4332f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4770f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4802f, 0f, 26f, 36f);

            // ---- dockmaster arena portcullis, same gate view as stage 1
            world.SetArenaGate(GateX);
            gate = ArenaGateView.Create(l3, GateX);

            for (int i = 0; i < Checkpoints.Length; i++)
            {
                CheckpointPad(l3, Checkpoints[i], i == 0);
            }

            float[] lamps =
            {
                200f, 520f, 900f, 1300f, 1620f, 1900f, 2350f, 2800f, 3200f, 3500f,
                3750f, 4000f, 4250f, 4460f, 4700f, 4950f
            };
            for (int i = 0; i < lamps.Length; i++)
            {
                LightPool(l3, lamps[i]);
            }

            return propViews;
        }
    }
}
