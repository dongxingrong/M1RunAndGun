using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    public enum GameState
    {
        Menu = 0,
        Playing = 1,
        Results = 2
    }

    /// <summary>
    /// Entry point for the M4 build. It owns the boot menu, the two stages, the stage clear report
    /// and the level hand-off:
    ///   menu -> stage 1 (butcher) -> results -> stage 2 (dockmaster) -> results -> menu
    /// Simulation still runs at a fixed 60 Hz with an interpolated render, pausing freezes the fixed
    /// step but keeps drawing, and the clear report freezes both until the player confirms.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        readonly List<SimPlayer> players = new List<SimPlayer>(2);
        readonly List<PlayerView> playerViews = new List<PlayerView>(2);
        readonly List<InputRouter> routers = new List<InputRouter>(2);
        readonly List<InputSnapshot> snapshots = new List<InputSnapshot>(2);
        readonly List<PropView> propViews = new List<PropView>();
        readonly Dictionary<SimEnemy, EnemyView> enemyViews = new Dictionary<SimEnemy, EnemyView>();
        readonly List<int> usedPads = new List<int>();

        SimWorld world;
        Transform levelRoot;
        CameraRig cameraRig;
        FxView fx;
        BloodView bloodView;
        HurtRaysView hurtRays;
        ParallaxCity parallax;
        Hud hud;
        PauseMenu pauseMenu;
        SfxPlayer sfx;
        ParticleFx particles;
        PickupView pickupView;
        ArenaGateView gateView;
        float accumulator;
        float alpha;
        int tickCount;
        int levelIndex = 1;
        GameState state = GameState.Menu;
        float resultsDelay;
        bool stageTwoClear;

        public List<SimPlayer> Players { get { return players; } }
        public SimWorld World { get { return world; } }
        public int TickCount { get { return tickCount; } }
        public float RenderAlpha { get { return alpha; } }
        public GameState State { get { return state; } }
        public int LevelIndex { get { return levelIndex; } }
        public float ResultsDelay { get { return resultsDelay; } }
        public bool StageTwoClear { get { return stageTwoClear; } }
        public bool HasSecondPlayer { get { return players.Count > 1; } }

        void Awake()
        {
            Instance = this;
            SetupServices();
            EnterMenu();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Scene independent services: camera, HUD, pools and audio. Built once per run.</summary>
        void SetupServices()
        {
            Physics2D.gravity = Vector2.zero;
            Physics2D.queriesHitTriggers = false;

            Camera[] strayCameras = FindObjectsOfType<Camera>();
            for (int i = 0; i < strayCameras.Length; i++)
            {
                strayCameras[i].gameObject.SetActive(false);
            }

            float camMinX = Mathf.Min(ArtSpec.CanvasW * 0.5f, LevelOne.Width * 0.5f);
            float camMaxX = Mathf.Max(camMinX, LevelOne.Width - ArtSpec.CanvasW * 0.5f);

            cameraRig = gameObject.AddComponent<CameraRig>();
            cameraRig.Setup(LevelOne.Bounds, ArtSpec.Sky0, camMinX, camMaxX);

            parallax = gameObject.AddComponent<ParallaxCity>();
            parallax.Build(transform, camMinX, camMaxX);

            fx = gameObject.AddComponent<FxView>();
            bloodView = gameObject.AddComponent<BloodView>();
            hurtRays = gameObject.AddComponent<HurtRaysView>();
            particles = gameObject.AddComponent<ParticleFx>();
            pickupView = gameObject.AddComponent<PickupView>();
            sfx = gameObject.AddComponent<SfxPlayer>();

            hud = gameObject.AddComponent<Hud>();
            hud.Root = this;
            pauseMenu = gameObject.AddComponent<PauseMenu>();

            Debug.Log("[M4] Build ready. Art quality: " + ArtLibrary.Quality
                      + "  frames loaded: " + ArtLibrary.LoadedFrames
                      + "  missing: " + ArtLibrary.MissingFrames);
        }

        // ---- flow -----------------------------------------------------------

        public void EnterMenu()
        {
            TeardownLevel();
            TeardownPlayers();
            world = null;
            levelIndex = 1;
            stageTwoClear = false;
            resultsDelay = 0f;
            accumulator = 0f;
            alpha = 0f;
            state = GameState.Menu;
            if (pauseMenu != null)
            {
                pauseMenu.SetPaused(false);
            }
        }

        /// <summary>Builds stage 1 or stage 2 from scratch, keeping the local co-op roster.</summary>
        public void StartLevel(int index)
        {
            if (state == GameState.Playing && index == levelIndex)
            {
                return;
            }

            int roster = players.Count;
            InputDeviceKind partnerKind = roster >= 2 ? routers[1].Kind : InputDeviceKind.KeyboardArrows;
            int partnerPad = roster >= 2 ? routers[1].GamepadIndex : -1;

            TeardownLevel();
            TeardownPlayers();

            bool stageTwo = index == 2;
            levelIndex = stageTwo ? 2 : 1;

            Rect bounds = stageTwo ? LevelTwo.Bounds : LevelOne.Bounds;
            Vector2 spawnA = stageTwo ? LevelTwo.SpawnA : LevelOne.SpawnA;
            Vector2 spawnB = stageTwo ? LevelTwo.SpawnB : LevelOne.SpawnB;
            float width = stageTwo ? LevelTwo.Width : LevelOne.Width;
            string label = stageTwo ? LevelTwo.Label : LevelOne.Label;

            world = new SimWorld(bounds, levelIndex);
            if (stageTwo)
            {
                LevelTwo.ApplyWorld(world);
            }
            else
            {
                LevelOne.ApplyWorld(world);
            }

            world.Blood.GroundY = 0f;
            world.StageToast = label + "   " + (stageTwo ? "DOCKS" : "ALLEY");
            world.StageToastT = 3.2f;

            levelRoot = new GameObject("Level").transform;
            levelRoot.SetParent(transform, false);
            ArenaGateView gate;
            if (stageTwo)
            {
                propViews.AddRange(LevelTwo.Build(levelRoot, world, out gate));
            }
            else
            {
                propViews.AddRange(LevelOne.Build(levelRoot, world, out gate));
            }

            gateView = gate;
            Physics2D.SyncTransforms();

            float halfWidth = ArtSpec.CanvasW * 0.5f;
            float camMinX = Mathf.Min(halfWidth, width * 0.5f);
            float camMaxX = Mathf.Max(camMinX, width - halfWidth);
            cameraRig.Configure(camMinX, camMaxX);

            AddPlayer(spawnA, InputDeviceKind.KeyboardMouse, -1);
            if (roster >= 2)
            {
                AddPlayer(spawnB, partnerKind, partnerPad);
            }

            state = GameState.Playing;
            resultsDelay = 0f;
            stageTwoClear = false;
            accumulator = 0f;
            alpha = 0f;
            tickCount = 0;

            if (stageTwo)
            {
                // Autosave: reaching the second stage is the only unlock condition.
                ProgressStore.UnlockStageTwo();
            }

            Debug.Log("[M4] " + label + " started (" + (stageTwo ? "docks" : "alley") + ")  players: "
                      + players.Count);
        }

        /// <summary>Leaves the report. Stage 1 hands off to stage 2, stage 2 returns to the menu.</summary>
        public void ConfirmResults()
        {
            if (state != GameState.Results || resultsDelay > 0f)
            {
                return;
            }

            if (levelIndex == 1)
            {
                StartLevel(2);
            }
            else
            {
                EnterMenu();
            }
        }

        void CheckStageClear()
        {
            if (state != GameState.Playing || world == null || !world.BossDefeated)
            {
                return;
            }

            state = GameState.Results;
            resultsDelay = 1.4f;
            stageTwoClear = levelIndex == 2;
            if (stageTwoClear)
            {
                ProgressStore.RecordStageTwoClear(world.RunTime);
            }

            Debug.Log("[M4] Stage " + levelIndex + " clear. time " + world.RunTime.ToString("0.0")
                      + "  kills " + world.Kills + "  accuracy " + Mathf.RoundToInt(world.Accuracy * 100f) + "%");
        }

        // ---- level lifetime -------------------------------------------------

        void TeardownLevel()
        {
            foreach (KeyValuePair<SimEnemy, EnemyView> pair in enemyViews)
            {
                if (pair.Value != null)
                {
                    Destroy(pair.Value.gameObject);
                }
            }

            enemyViews.Clear();
            propViews.Clear();
            gateView = null;

            if (levelRoot != null)
            {
                Destroy(levelRoot.gameObject);
                levelRoot = null;
            }

            if (fx != null)
            {
                fx.Clear();
            }

            if (bloodView != null)
            {
                bloodView.Clear();
            }

            if (particles != null)
            {
                particles.Clear();
            }

            if (pickupView != null)
            {
                pickupView.Clear();
            }
        }

        void TeardownPlayers()
        {
            for (int i = 0; i < playerViews.Count; i++)
            {
                if (playerViews[i] != null)
                {
                    Destroy(playerViews[i].gameObject);
                }
            }

            playerViews.Clear();
            players.Clear();
            routers.Clear();
            snapshots.Clear();
            usedPads.Clear();
        }

        void AddPlayer(Vector2 spawn, InputDeviceKind kind, int gamepad)
        {
            int index = players.Count;
            SimPlayer sim = new SimPlayer(index, spawn);
            players.Add(sim);
            snapshots.Add(InputSnapshot.Neutral);

            InputRouter router = new InputRouter();
            router.Kind = kind;
            router.GamepadIndex = gamepad;
            router.Cam = cameraRig.Cam;
            routers.Add(router);

            GameObject go = new GameObject("Player" + (index + 1));
            go.transform.SetParent(transform, false);
            PlayerView view = go.AddComponent<PlayerView>();
            view.Bind(sim, index);
            playerViews.Add(view);

            world.Players.Add(sim);

            if (gamepad >= 0)
            {
                usedPads.Add(gamepad);
            }
        }

        void TryJoin()
        {
            if (players.Count >= 2)
            {
                return;
            }

            int freePad = -1;
            for (int i = 0; i < InputRouter.GamepadCount; i++)
            {
                if (!usedPads.Contains(i))
                {
                    freePad = i;
                    break;
                }
            }

            bool joinWithPad = freePad >= 0 && InputRouter.GamepadJoinPressed(freePad);
            bool joinWithKey = InputRouter.JoinKeyPressed();
            if (!joinWithPad && !joinWithKey)
            {
                return;
            }

            AddPlayer(new Vector2(world.Checkpoint.x + 34f, 0.01f),
                joinWithPad ? InputDeviceKind.Gamepad : InputDeviceKind.KeyboardArrows,
                joinWithPad ? freePad : -1);
            Debug.Log(joinWithPad
                ? "[M4] Player 2 joined with gamepad index " + freePad
                : "[M4] Player 2 joined with arrow keys");
        }

        // ---- frame ----------------------------------------------------------

        void Update()
        {
            if (state == GameState.Menu)
            {
                MenuInput();
                return;
            }

            resultsDelay = Mathf.Max(0f, resultsDelay - Time.unscaledDeltaTime);

            if (state == GameState.Results)
            {
                if (resultsDelay <= 0f && InputRouter.ConfirmKeyPressed())
                {
                    ConfirmResults();
                    return;
                }

                RenderWorld(true);
                return;
            }

            if (InputRouter.PauseKeyPressed() && pauseMenu != null)
            {
                pauseMenu.Toggle();
            }

            bool paused = pauseMenu != null && pauseMenu.Paused;
            if (!paused)
            {
                StepSimulation();
                ConsumeEvents();
            }

            alpha = Mathf.Clamp01(accumulator / SimConst.Dt);
            world.ZoneName = levelIndex == 2
                ? LevelTwo.ZoneAt(world.MaxPlayerX())
                : LevelOne.ZoneAt(world.MaxPlayerX());

            RenderWorld(paused);

            CheckStageClear();
        }

        void MenuInput()
        {
            int pick = InputRouter.LevelSelectKeyPressed();
            if (pick == 1 || (pick == 2 && ProgressStore.StageTwoUnlocked))
            {
                StartLevel(pick);
                return;
            }

            if (InputRouter.ConfirmKeyPressed())
            {
                StartLevel(1);
            }
        }

        void StepSimulation()
        {
            if (InputRouter.HelpKeyPressed() && hud != null)
            {
                hud.ShowHelp = !hud.ShowHelp;
            }

            if (InputRouter.ArtQualityKeyPressed())
            {
                ArtQuality next = ArtLibrary.Cycle();
                Debug.Log("[M4] Art quality -> " + next
                          + "  loaded: " + ArtLibrary.LoadedFrames
                          + "  missing: " + ArtLibrary.MissingFrames);
            }

            if (InputRouter.HurtTestKeyPressed())
            {
                for (int i = 0; i < players.Count; i++)
                {
                    world.HurtPlayer(players[i], 8f);
                }
            }

            TryJoin();

            for (int i = 0; i < routers.Count; i++)
            {
                snapshots[i] = routers[i].Sample(players[i].Pos);
            }

            world.TickRealTime(Time.deltaTime);

            if (world.HitStop > 0f)
            {
                // Kill hit stop: the fixed step is skipped, presentation keeps drawing.
                accumulator = 0f;
            }
            else
            {
                accumulator += Mathf.Min(Time.deltaTime, 0.1f);
                int guard = 0;
                while (accumulator >= SimConst.Dt && guard < 6)
                {
                    world.Tick(SimConst.Dt, snapshots);
                    accumulator -= SimConst.Dt;
                    guard++;
                    tickCount++;
                }
            }
        }

        void RenderWorld(bool frozen)
        {
            for (int i = 0; i < playerViews.Count; i++)
            {
                playerViews[i].Render(alpha, frozen ? 0f : Time.deltaTime);
            }

            SyncEnemyViews();

            foreach (KeyValuePair<SimEnemy, EnemyView> pair in enemyViews)
            {
                if (pair.Value != null)
                {
                    pair.Value.Render(frozen ? 0f : Time.deltaTime);
                }
            }

            for (int i = 0; i < propViews.Count; i++)
            {
                propViews[i].Render();
            }

            if (gateView != null)
            {
                gateView.Render(world.GateClosed);
            }

            pickupView.Render(world);
            if (!frozen)
            {
                particles.Tick(Time.deltaTime);
            }

            fx.Render(world);
            bloodView.Render(world);
        }

        void ConsumeEvents()
        {
            for (int i = 0; i < world.SfxEvents.Count; i++)
            {
                SfxEvent e = world.SfxEvents[i];
                sfx.Play(e.Id, e.Volume);
            }

            particles.Consume(world.ParticleEvents);
            world.ClearEvents();
        }

        void SyncEnemyViews()
        {
            for (int i = 0; i < world.Enemies.Count; i++)
            {
                SimEnemy enemy = world.Enemies[i];
                if (!enemyViews.ContainsKey(enemy))
                {
                    GameObject go = new GameObject("Enemy_" + enemy.Kind);
                    go.transform.SetParent(transform, false);
                    EnemyView view = go.AddComponent<EnemyView>();
                    view.Bind(enemy);
                    enemyViews.Add(enemy, view);
                }
            }

            if (enemyViews.Count <= world.Enemies.Count)
            {
                return;
            }

            List<SimEnemy> stale = null;
            foreach (KeyValuePair<SimEnemy, EnemyView> pair in enemyViews)
            {
                if (!world.Enemies.Contains(pair.Key))
                {
                    if (stale == null)
                    {
                        stale = new List<SimEnemy>();
                    }

                    stale.Add(pair.Key);
                }
            }

            if (stale == null)
            {
                return;
            }

            for (int i = 0; i < stale.Count; i++)
            {
                EnemyView view = enemyViews[stale[i]];
                enemyViews.Remove(stale[i]);
                if (view != null)
                {
                    Destroy(view.gameObject);
                }
            }
        }

        void LateUpdate()
        {
            if (cameraRig == null)
            {
                return;
            }

            bool frozen = state != GameState.Playing || (pauseMenu != null && pauseMenu.Paused);
            cameraRig.Shake = world != null && !frozen ? world.ShakeT : 0f;
            bool bossFight = world != null && state == GameState.Playing
                                              && world.BossActive && !world.BossDefeated;
            cameraRig.UpdateFollow(players, Time.deltaTime, alpha, bossFight);

            if (parallax != null && cameraRig.Cam != null)
            {
                Vector3 camPos = cameraRig.Cam.transform.position;
                parallax.UpdateLayers(camPos.x, camPos.y, Time.deltaTime);
            }

            if (hurtRays != null)
            {
                hurtRays.Render(world != null ? world.HurtFlash : 0f, cameraRig.Center);
            }
        }
    }
}
