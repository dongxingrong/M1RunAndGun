using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;
using static M0.Game.LevelBuild;

namespace M0.Game
{
    /// <summary>
    /// Stage 1: one continuous 5100 u room with four zones.
    ///   alley  0-1300    the M1 sample, kept as the tutorial stretch
    ///   street 1300-2700 shop fronts, barricades, awnings
    ///   bar    2700-3900 interior, counter and mezzanine
    ///   plaza  3900-5100 butcher arena, sealed by a portcullis at 4320
    /// All geometry is generated from code, every visual is a placeholder painted at runtime.
    /// </summary>
    public static class LevelOne
    {
        public const int Index = 1;
        public const string Label = "STAGE 1";
        public const string BossName = "THE BUTCHER";
        public const float BossSpawnX = 4760f;
        public const float Width = 5100f;
        public const float GroundY = 0f;

        public static readonly Rect Bounds = new Rect(0f, -4f, Width, 364f);
        public static readonly Vector2 SpawnA = new Vector2(70f, 0.01f);
        public static readonly Vector2 SpawnB = new Vector2(104f, 0.01f);

        /// <summary>Gate x and the checkpoint just inside it, so a death never respawns outside.</summary>
        public const float GateX = 4320f;
        public static readonly float[] Checkpoints = { 70f, 1330f, 2740f, 3940f, 4210f, 4364f };

        public const float StreetX = 1300f;
        public const float BarX = 2700f;
        public const float PlazaX = 3900f;

        public static string ZoneAt(float x)
        {
            if (x < StreetX)
            {
                return "ALLEY";
            }

            if (x < BarX)
            {
                return "STREET";
            }

            return x < PlazaX ? "BAR" : "PLAZA";
        }

        /// <summary>Level wide simulation settings shared by both stages.</summary>
        public static void ApplyWorld(SimWorld world)
        {
            world.LevelIndex = Index;
            world.LevelLabel = Label;
            world.BossName = BossName;
            world.BossKind = EnemyKind.Boss;
            world.BossSpawnX = BossSpawnX;
            world.SetCheckpoints(Checkpoints);
            world.SetFallbackSpawn(SpawnA);
        }

        public static List<PropView> Build(Transform root, SimWorld world, out ArenaGateView gate)
        {
            List<PropView> propViews = new List<PropView>();

            Transform l3 = new GameObject("L3_Gameplay").transform;
            l3.SetParent(root, false);

            // ---- continuous floor and room walls
            Box(l3, "Ground", Width * 0.5f, -20f, Width, 40f, null);
            GameObject groundArt = new GameObject("GroundArt");
            groundArt.transform.SetParent(l3, false);
            groundArt.transform.position = new Vector3(0f, -60f, 0f);
            SpriteRenderer groundSr = groundArt.AddComponent<SpriteRenderer>();
            groundSr.sprite = ArtDraw.Ground(Width, 60f);
            groundSr.sortingOrder = 0;

            Box(l3, "WallL", -10f, 200f, 20f, 400f, null);
            Box(l3, "WallR", Width + 10f, 200f, 20f, 400f, null);

            Backdrop(l3, "AlleyBack", 0f, StreetX, ArtDraw.BackdropZone.Alley);
            Backdrop(l3, "StreetBack", StreetX, BarX - StreetX, ArtDraw.BackdropZone.Street);
            Backdrop(l3, "BarBack", BarX, PlazaX - BarX, ArtDraw.BackdropZone.Bar);
            Backdrop(l3, "PlazaBack", PlazaX, Width - PlazaX, ArtDraw.BackdropZone.Plaza);

            // ---- alley: the M1 layout, re-based so the tutorial still reads the same
            OneWay(l3, "PlatA", 270f, 48f, 160f);
            OneWay(l3, "PlatB", 450f, 92f, 140f);
            OneWay(l3, "PlatC", 630f, 60f, 140f);
            OneWay(l3, "PlatD", 760f, 116f, 130f);
            OneWay(l3, "PlatE", 295f, 146f, 90f);
            OneWay(l3, "PlatF", 910f, 84f, 100f);
            OneWay(l3, "PlatG", 1150f, 70f, 120f);

            Crate(l3, "CrateA", 360f, 18f, 60f, 36f);
            Crate(l3, "CrateB", 820f, 22f, 64f, 44f);
            Crate(l3, "CrateC", 655f, 13f, 60f, 26f);

            // ---- street: awnings, a barricade and a covered bus stop
            OneWay(l3, "S_PlatA", 1420f, 96f, 150f);
            OneWay(l3, "S_PlatB", 1600f, 70f, 120f);
            OneWay(l3, "S_PlatC", 1820f, 120f, 150f);
            OneWay(l3, "S_PlatD", 2050f, 88f, 160f);
            OneWay(l3, "S_PlatE", 2280f, 124f, 150f);
            OneWay(l3, "S_PlatF", 2480f, 76f, 130f);
            OneWay(l3, "S_PlatG", 2640f, 110f, 110f);

            Crate(l3, "BusStop", 1920f, 24f, 200f, 48f);
            Crate(l3, "S_CrateA", 2280f, 20f, 62f, 40f);

            // ---- bar: counter, tables and the mezzanine
            Crate(l3, "BarCounter", 3040f, 27f, 320f, 54f);
            OneWay(l3, "BarTableA", 2860f, 42f, 90f);
            OneWay(l3, "BarTableB", 3180f, 46f, 90f);
            OneWay(l3, "MezzA", 3350f, 150f, 220f);
            OneWay(l3, "MezzB", 3560f, 112f, 180f);
            OneWay(l3, "MezzC", 3700f, 64f, 140f);
            Crate(l3, "BarCrateA", 3580f, 20f, 60f, 40f);

            // ---- plaza: fountain pedestals, arena platforms, gate arch
            OneWay(l3, "P_PlatA", 4060f, 96f, 140f);
            OneWay(l3, "P_PlatB", 4440f, 150f, 160f);
            OneWay(l3, "P_PlatC", 4700f, 110f, 180f);
            OneWay(l3, "P_PlatD", 4960f, 96f, 140f);
            Crate(l3, "FountainA", 4460f, 30f, 110f, 60f);
            Crate(l3, "FountainB", 4870f, 30f, 110f, 60f);

            // ---- destructible cover, T1 wood / T2 metal / T3 masonry / T4 explosive
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 580f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 1165f, 0f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 2555f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 3300f, 150f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Wood, PropShape.Crate, 3540f, 112f, 60f, 40f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 4050f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 4700f, 0f, 64f, 56f);
            AddProp(l3, world, propViews, PropTier.Metal, PropShape.Locker, 2210f, 0f, 54f, 46f);
            AddProp(l3, world, propViews, PropTier.Masonry, PropShape.Block, 3780f, 0f, 60f, 52f);

            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 1460f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 1492f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 1524f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 2450f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 2482f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 2705f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 2737f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4610f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4642f, 0f, 26f, 36f);
            AddProp(l3, world, propViews, PropTier.Explosive, PropShape.Barrel, 4985f, 0f, 26f, 36f);

            // ---- boss arena portcullis, shut by the simulation when the party is inside
            world.SetArenaGate(GateX);
            gate = ArenaGateView.Create(l3, GateX);

            // ---- checkpoints
            for (int i = 0; i < Checkpoints.Length; i++)
            {
                CheckpointPad(l3, Checkpoints[i], i == 0);
            }

            // ---- warm pools under the practical lights
            float[] lamps = { 300f, 690f, 950f, 1450f, 2000f, 2500f, 2900f, 3300f, 3700f, 4050f, 4340f, 4500f, 4900f };
            for (int i = 0; i < lamps.Length; i++)
            {
                LightPool(l3, lamps[i]);
            }

            return propViews;
        }

    }
}
