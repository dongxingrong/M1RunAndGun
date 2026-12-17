using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using M0;
using M0.Art;
using M0.Game;
using M0.Sim;

namespace M0.Tests
{
    /// <summary>
    /// All EditMode. Nothing here boots a scene, loads art, renders, or uses InputTestFixture:
    /// the tests build a SimWorld + SimPlayer, feed an InputSnapshot and tick the simulation, which
    /// is exactly the path a broken build was losing input on. That keeps them runnable in
    /// -batchmode -nographics and independent of the PlayMode test runner and device simulation.
    /// </summary>
    public class M12EditModeTests
    {
        // ---------- data tables ----------

        [Test]
        public void Mauser_IsSinglePellet_NoSpread()
        {
            Assert.AreEqual("MAUSER", WeaponTable.Pistol.Name);
            Assert.AreEqual(1, WeaponTable.Pistol.Pellets, "Mauser must fire exactly one round per shot");
            Assert.AreEqual(0f, WeaponTable.Pistol.SpreadDeg, 0.0001f, "Mauser must not spread");
        }

        [Test]
        public void Thompson_IsSinglePellet()
        {
            Assert.AreEqual("THOMPSON", WeaponTable.Thompson.Name);
            Assert.AreEqual(1, WeaponTable.Thompson.Pellets, "Thompson must fire one round per shot");
        }

        [Test]
        public void Arisaka_IsSevenPelletShotgun()
        {
            Assert.AreEqual("ARISAKA", WeaponTable.Shotgun.Name);
            Assert.AreEqual(7, WeaponTable.Shotgun.Pellets, "the shotgun is the only multi pellet weapon");
            Assert.Greater(WeaponTable.Shotgun.SpreadDeg, 0f, "the shotgun keeps its spread");
        }

        [Test]
        public void OnlyShotgunSpreads()
        {
            Assert.AreEqual(0f, WeaponTable.Pistol.SpreadDeg, 0.0001f);
            Assert.Less(WeaponTable.Thompson.SpreadDeg, 5f);
            Assert.Greater(WeaponTable.Shotgun.SpreadDeg, WeaponTable.Thompson.SpreadDeg);
        }

        [Test]
        public void CoopIsDisabled()
        {
            Assert.IsFalse(SimConst.CoopEnabled, "the single player milestone keeps co-op behind the switch");
        }

        [Test]
        public void KeyboardDefaultsAreAD()
        {
            InputBindings.Ensure();
            InputBindings.KeySet keys = InputBindings.Keys;
            Assert.AreEqual(Key.A, keys.Left, "default move left is A");
            Assert.AreEqual(Key.D, keys.Right, "default move right is D");
            Assert.AreEqual(Key.Space, keys.Jump, "default jump is Space");
            Assert.AreEqual(Key.J, keys.Fire, "default keyboard fire is J (mouse also fires)");
        }

        [Test]
        public void ArtSpecKeyColours()
        {
            Assert.AreEqual(Hex("14100E"), ArtSpec.Ink);
            Assert.AreEqual(Hex("F3E5CB"), ArtSpec.Paper);
            Assert.AreEqual(Hex("B01B1B"), ArtSpec.Blood);
        }

        [Test]
        public void VfxCellIsThirtyTwoUnits()
        {
            Assert.AreEqual(32f, ArtLibrary.VfxCellU, 0.01f, "128 px VFX at PPU 4 is 32 u");
        }

        [Test]
        public void MouseAimDefaultsToContinuous()
        {
            Assert.IsFalse(InputSnapshot.Neutral.SnapAim, "mouse aim must default to continuous");
        }

        // ---------- simulation (no scene, no devices, no rendering) ----------

        static SimWorld NewWorld(out SimPlayer player)
        {
            SimWorld world = new SimWorld(LevelOne.Bounds, 1);
            LevelOne.ApplyWorld(world);
            player = new SimPlayer(0, new Vector2(240f, 0.01f));
            world.Players.Add(player);
            return world;
        }

        static void Tick(SimWorld world, InputSnapshot snap, int times = 1)
        {
            List<InputSnapshot> inputs = new List<InputSnapshot> { snap };
            for (int i = 0; i < times; i++)
            {
                world.Tick(SimConst.Dt, inputs);
            }
        }

        [Test]
        public void MoveXRightMovesThePlayer()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);
            float startX = player.Pos.x;

            InputSnapshot snap = InputSnapshot.Neutral;
            snap.MoveX = 1f;
            Tick(world, snap, 6);

            Assert.Greater(player.Pos.x, startX + 1f, "MoveX = +1 must move the player right");
        }

        [Test]
        public void MoveXLeftMovesThePlayer()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);
            float startX = player.Pos.x;

            InputSnapshot snap = InputSnapshot.Neutral;
            snap.MoveX = -1f;
            Tick(world, snap, 6);

            Assert.Less(player.Pos.x, startX - 1f, "MoveX = -1 must move the player left");
        }

        [Test]
        public void ZeroMoveXKeepsThePlayerStill()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);
            float startX = player.Pos.x;

            Tick(world, InputSnapshot.Neutral, 6);

            Assert.AreEqual(startX, player.Pos.x, 0.01f, "neutral input must not drift horizontally");
        }

        [Test]
        public void OneClickFiresOneMauserRound()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);

            InputSnapshot snap = InputSnapshot.Neutral;
            snap.Aim = Vector2.right;
            snap.FirePressed = true;
            snap.FireHeld = true;
            Tick(world, snap);

            Assert.AreEqual("MAUSER", player.CurrentWeapon.Name);
            Assert.AreEqual(1, player.ShotsFired, "one press must fire exactly one round");
            Assert.AreEqual(1, world.Bullets.Count, "the Mauser spawns one bullet");
            Assert.AreEqual(1, world.Tracers.Count, "the Mauser spawns one tracer");
        }

        [Test]
        public void HeldFireStillObeysTheMauserCooldown()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);

            InputSnapshot snap = InputSnapshot.Neutral;
            snap.Aim = Vector2.right;
            snap.FireHeld = true;
            Tick(world, snap, 6);   // 0.1 s, shorter than the 0.26 s Mauser interval

            Assert.AreEqual(1, player.ShotsFired, "holding fire must not empty the magazine in one frame");
        }

        [Test]
        public void MouseAimStaysContinuous()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);

            InputSnapshot snap = InputSnapshot.Neutral;
            snap.Aim = new Vector2(0.94f, 0.34f);   // about 19.9 degrees
            snap.SnapAim = false;
            Tick(world, snap);

            float angle = Mathf.Atan2(player.Aim.y, player.Aim.x) * Mathf.Rad2Deg;
            float snapped = Mathf.Round(angle / 45f) * 45f;
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(angle, snapped)), 2f,
                "mouse aim must not be snapped to the 45 degree wheel");
            Assert.AreEqual(1f, player.Aim.magnitude, 0.01f, "aim must stay a unit vector");
        }

        [Test]
        public void DigitalAimStillSnaps()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);

            InputSnapshot snap = InputSnapshot.Neutral;
            snap.Aim = new Vector2(0.94f, 0.34f);
            snap.SnapAim = true;   // gamepad / arrow keys
            Tick(world, snap);

            float angle = Mathf.Atan2(player.Aim.y, player.Aim.x) * Mathf.Rad2Deg;
            float snapped = Mathf.Round(angle / 45f) * 45f;
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(angle, snapped)), 0.01f,
                "digital aim keeps the 45 degree wheel");
        }

        [Test]
        public void OverlappingSolidDoesNotPinThePlayer()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);

            GameObject blocker = new GameObject("M12_Test_Overlap");
            try
            {
                blocker.transform.position = new Vector3(player.Pos.x, player.Pos.y + 10f, 0f);
                BoxCollider2D box = blocker.AddComponent<BoxCollider2D>();
                box.size = new Vector2(30f, 30f);
                blocker.AddComponent<Surface>().Kind = SurfaceKind.Solid;
                Physics2D.SyncTransforms();

                float startX = player.Pos.x;
                InputSnapshot snap = InputSnapshot.Neutral;
                snap.MoveX = 1f;
                Tick(world, snap, 6);

                Assert.Greater(player.Pos.x, startX + 1f,
                    "a collider that already overlaps the player must not lock movement");
            }
            finally
            {
                Object.DestroyImmediate(blocker);
            }
        }

        [Test]
        public void SoloRunIsOnePlayer()
        {
            SimPlayer player;
            SimWorld world = NewWorld(out player);
            Tick(world, InputSnapshot.Neutral, 3);
            Assert.AreEqual(1, world.Players.Count, "solo run must simulate exactly one player");
        }

        static Color Hex(string value)
        {
            Color color;
            Assert.IsTrue(ColorUtility.TryParseHtmlString("#" + value, out color), "bad hex " + value);
            return color;
        }
    }
}
