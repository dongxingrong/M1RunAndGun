using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using M0;
using M0.Game;
using M0.Sim;

namespace M0.Tests
{
    /// <summary>
    /// PlayMode checks for the two symptoms the macOS builds kept showing: a player that receives
    /// input but never moves, and a single click that looked like several shots. Runs headless
    /// (-batchmode -nographics); nothing here depends on pixels, IMGUI layout or audio.
    ///
    /// Devices are simulated through InputTestFixture, which replaces the real Input System devices
    /// with test ones, so Keyboard.current / Mouse.current inside the game point at these devices.
    /// </summary>
    public class M12PlayModeTests : InputTestFixture
    {
        Keyboard keyboard;
        Mouse mouse;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            base.TearDown();
        }

        /// <summary>Boot the game (M5Bootstrap or GameRoot in the scene) and enter stage 1 solo.</summary>
        IEnumerator StartStage()
        {
            GameRoot root = Object.FindObjectOfType<GameRoot>();
            if (root == null)
            {
                GameObject host = new GameObject("M12_Test_Host");
                root = host.AddComponent<GameRoot>();
            }

            yield return null;
            yield return null;

            root.MenuSelectStage(1);
            yield return null;
            yield return null;

            // The mission card freezes the fixed step until a confirm key is seen.
            Press(keyboard.enterKey);
            yield return null;
            Release(keyboard.enterKey);
            yield return null;
            yield return null;

            Assert.AreEqual(GameState.Playing, root.State, "stage 1 did not start");
            Assert.IsNotNull(root.World, "the simulation world is missing");
            Assert.AreEqual(1, root.Players.Count, "solo run must spawn exactly one player");
        }

        static GameRoot Root()
        {
            GameRoot root = Object.FindObjectOfType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot not found");
            return root;
        }

        [UnityTest]
        public IEnumerator KeyboardDMovesThePlayer()
        {
            yield return StartStage();

            SimPlayer player = Root().Players[0];
            float startX = player.Pos.x;

            Press(keyboard.dKey);
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Release(keyboard.dKey);
            Assert.Greater(player.Pos.x, startX + 0.5f, "holding D must move the player right");
        }

        [UnityTest]
        public IEnumerator KeyboardAMovesThePlayerLeft()
        {
            yield return StartStage();

            SimPlayer player = Root().Players[0];
            Press(keyboard.dKey);
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            Release(keyboard.dKey);
            float startX = player.Pos.x;

            Press(keyboard.aKey);
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            Release(keyboard.aKey);
            Assert.Less(player.Pos.x, startX - 0.2f, "holding A must move the player left");
        }

        [UnityTest]
        public IEnumerator OneClickFiresOneMauserRound()
        {
            yield return StartStage();

            GameRoot root = Root();
            SimPlayer player = root.Players[0];
            int shots = player.ShotsFired;

            Press(mouse.leftButton);
            yield return null;
            yield return null;
            Release(mouse.leftButton);

            Assert.AreEqual(shots + 1, player.ShotsFired,
                "one click must fire exactly one round with the Mauser");
            Assert.AreEqual(1, root.World.Bullets.Count, "the Mauser spawns one bullet");
            Assert.AreEqual(1, root.World.Tracers.Count, "the Mauser spawns one tracer");
        }

        [UnityTest]
        public IEnumerator MouseAimIsContinuous()
        {
            yield return StartStage();

            SimPlayer player = Root().Players[0];
            Camera cam = Camera.main;
            if (cam == null)
            {
                Assert.Ignore("no camera in this session");
            }

            // Aim a little above the muzzle so the true angle sits between two wheel spokes.
            Vector3 world = new Vector3(player.Pos.x + 8f, player.Pos.y + 13f, 0f);
            Vector3 screen = cam.WorldToScreenPoint(world);
            Set(mouse.position, new Vector2(screen.x, screen.y));
            yield return null;
            yield return null;

            float angle = Mathf.Atan2(player.Aim.y, player.Aim.x) * Mathf.Rad2Deg;
            float snapped = Mathf.Round(angle / 45f) * 45f;
            float off = Mathf.Abs(Mathf.DeltaAngle(angle, snapped));
            Assert.Greater(off, 2f, "mouse aim looks snapped to the 45 degree wheel");
        }

        [UnityTest]
        public IEnumerator OverlappingSolidDoesNotLockThePlayer()
        {
            yield return StartStage();

            SimPlayer player = Root().Players[0];

            GameObject blocker = new GameObject("M12_Test_Overlap");
            blocker.transform.position = new Vector3(player.Pos.x, player.Pos.y + 10f, 0f);
            BoxCollider2D box = blocker.AddComponent<BoxCollider2D>();
            box.size = new Vector2(30f, 30f);
            blocker.AddComponent<Surface>().Kind = SurfaceKind.Solid;
            Physics2D.SyncTransforms();

            float startX = player.Pos.x;
            Press(keyboard.dKey);
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            Release(keyboard.dKey);
            Object.Destroy(blocker);

            Assert.Greater(player.Pos.x, startX + 0.2f,
                "a collider that already overlaps the player must not pin them in place");
        }

        [UnityTest]
        public IEnumerator CoopJoinIsDisabled()
        {
            yield return StartStage();

            GameRoot root = Root();
            Press(keyboard.f2Key);
            yield return null;
            Release(keyboard.f2Key);
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            Assert.AreEqual(1, root.Players.Count, "P2 must not join while co-op is hidden");
        }
    }
}
