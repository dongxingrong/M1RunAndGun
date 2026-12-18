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
        Results = 2,
        Credits = 3
    }

    /// <summary>
    /// Entry point for the M5 build. It owns the boot menu, the three stages, the stage clear report,
    /// the ending roll and the level hand-off:
    ///   menu -> stage 1 (butcher) -> results -> stage 2 (dockmaster) -> results
    ///        -> stage 3 (overseer) -> results -> credits -> menu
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
        readonly List<InputSnapshot> tickInputs = new List<InputSnapshot>(2);
        readonly List<PropView> propViews = new List<PropView>();
        readonly Dictionary<SimEnemy, EnemyView> enemyViews = new Dictionary<SimEnemy, EnemyView>();
        readonly Dictionary<string, Stack<EnemyView>> enemyPool = new Dictionary<string, Stack<EnemyView>>();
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
        AudioDirector audioDirector;
        SettingsPanel settings;
        ParticleFx particles;
        PickupView pickupView;
        ArenaGateView gateView;
        float accumulator;
        float alpha;
        int tickCount;
        int levelIndex = 1;
        GameState state = GameState.Menu;
        float resultsDelay;
        float creditsT;
        float introT;
        bool campaignClear;
        int menuPage;
        int menuIndex;

        public List<SimPlayer> Players { get { return players; } }
        public SimWorld World { get { return world; } }
        public int TickCount { get { return tickCount; } }
        public float RenderAlpha { get { return alpha; } }
        public GameState State { get { return state; } }
        public int LevelIndex { get { return levelIndex; } }
        public float ResultsDelay { get { return resultsDelay; } }
        public float CreditsTime { get { return creditsT; } }
        public bool CampaignClear { get { return campaignClear; } }
        public bool HasSecondPlayer { get { return players.Count > 1; } }

        float logT;
        bool loggedRosterMismatch;
        public int MenuPage { get { return menuPage; } }
        public int MenuIndex { get { return menuIndex; } }
        public float StageIntroT { get { return introT; } }
        public SettingsPanel Settings { get { return settings; } }
        public bool SettingsOpen { get { return settings != null && settings.Open; } }

        /// <summary>True while the pause overlay owns the screen (the HUD hides the reticle then).</summary>
        public bool Paused { get { return pauseMenu != null && pauseMenu.Paused; } }

        /// <summary>Highest stage the player may resume from; the boot menu labels CONTINUE with it.</summary>
        public int ContinueLevel
        {
            get
            {
                if (ProgressStore.StageThreeUnlocked)
                {
                    return 3;
                }

                return ProgressStore.StageTwoUnlocked ? 2 : 1;
            }
        }

        void Awake()
        {
            Instance = this;
            SetupServices();
            GameSettings.ApplyOnBoot();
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
            // Keep devices alive while the window is unfocused (the sim runs in the background)
            // and write the one-line backend report that a build's Player.log needs.
            InputRouter.ConfigureForStandalone();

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

            audioDirector = gameObject.AddComponent<AudioDirector>();
            sfx = audioDirector.Sfx;

            hud = gameObject.AddComponent<Hud>();
            hud.Root = this;
            settings = gameObject.AddComponent<SettingsPanel>();
            settings.Root = this;
            pauseMenu = gameObject.AddComponent<PauseMenu>();
            pauseMenu.Root = this;
            pauseMenu.Settings = settings;

            Debug.Log("[M5] Build ready. Art quality: " + ArtLibrary.Quality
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
            campaignClear = false;
            creditsT = 0f;
            resultsDelay = 0f;
            introT = 0f;
            accumulator = 0f;
            alpha = 0f;
            menuPage = 0;
            menuIndex = 0;
            state = GameState.Menu;
            if (pauseMenu != null)
            {
                pauseMenu.SetPaused(false);
            }

            if (audioDirector != null)
            {
                audioDirector.StopSfx();
                audioDirector.SetPaused(false);
                audioDirector.PlayMenu();
            }
        }

        /// <summary>Builds one of the three stages from scratch, keeping the local co-op roster.</summary>
        public void StartLevel(int index)
        {
            int target = Mathf.Clamp(index, 1, 3);
            if (!ProgressStore.IsUnlocked(target))
            {
                target = 1;
            }

            if (state == GameState.Playing && target == levelIndex)
            {
                return;
            }

            int roster = players.Count;
            InputDeviceKind partnerKind = roster >= 2 ? routers[1].Kind : InputDeviceKind.KeyboardArrows;
            int partnerPad = roster >= 2 ? routers[1].GamepadIndex : -1;

            TeardownLevel();
            TeardownPlayers();

            levelIndex = target;

            Rect bounds;
            Vector2 spawnA;
            Vector2 spawnB;
            float width;
            string label;
            string zone;
            switch (levelIndex)
            {
                case 3:
                    bounds = LevelThree.Bounds;
                    spawnA = LevelThree.SpawnA;
                    spawnB = LevelThree.SpawnB;
                    width = LevelThree.Width;
                    label = LevelThree.Label;
                    zone = "PARAMOUNT";
                    break;
                case 2:
                    bounds = LevelTwo.Bounds;
                    spawnA = LevelTwo.SpawnA;
                    spawnB = LevelTwo.SpawnB;
                    width = LevelTwo.Width;
                    label = LevelTwo.Label;
                    zone = "DOCKS";
                    break;
                default:
                    bounds = LevelOne.Bounds;
                    spawnA = LevelOne.SpawnA;
                    spawnB = LevelOne.SpawnB;
                    width = LevelOne.Width;
                    label = LevelOne.Label;
                    zone = "ALLEY";
                    break;
            }

            world = new SimWorld(bounds, levelIndex);
            switch (levelIndex)
            {
                case 3:
                    LevelThree.ApplyWorld(world);
                    break;
                case 2:
                    LevelTwo.ApplyWorld(world);
                    break;
                default:
                    LevelOne.ApplyWorld(world);
                    break;
            }

            world.Blood.GroundY = 0f;
            world.StageToast = label + "   " + zone;
            world.StageToastT = 3.2f;

            if (parallax != null)
            {
                parallax.SetZone(zone);
            }

            levelRoot = new GameObject("Level").transform;
            levelRoot.SetParent(transform, false);
            ArenaGateView gate;
            switch (levelIndex)
            {
                case 3:
                    propViews.AddRange(LevelThree.Build(levelRoot, world, out gate));
                    break;
                case 2:
                    propViews.AddRange(LevelTwo.Build(levelRoot, world, out gate));
                    break;
                default:
                    propViews.AddRange(LevelOne.Build(levelRoot, world, out gate));
                    break;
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
            campaignClear = false;
            creditsT = 0f;
            introT = 2.4f;
            menuPage = 0;
            accumulator = 0f;
            alpha = 0f;
            tickCount = 0;

            // Autosave: standing on a stage is the only unlock condition.
            ProgressStore.Unlock(levelIndex);

            if (audioDirector != null)
            {
                audioDirector.StopSfx();
                audioDirector.SetPaused(false);
                audioDirector.PlayLevel(levelIndex);
            }

            Debug.Log("[M5] " + label + " started (" + zone + ")  players: " + players.Count);
            // The boot line prints before the first sprite is requested, so Final always showed
            // "frames loaded: 0". Logging again here shows what the level really resolved.
            Debug.Log("[M12] art: " + ArtLibrary.Quality + "  frames loaded: " + ArtLibrary.LoadedFrames
                      + "  missing: " + ArtLibrary.MissingFrames);
        }

        /// <summary>
        /// Leaves the clear report. Stage 1 hands off to stage 2, stage 2 to stage 3 and stage 3
        /// rolls the ending before going back to the menu.
        /// </summary>
        public void ConfirmResults()
        {
            if (state != GameState.Results || resultsDelay > 0f)
            {
                return;
            }

            if (levelIndex == 1)
            {
                ProgressStore.Unlock(2);
                StartLevel(2);
            }
            else if (levelIndex == 2)
            {
                ProgressStore.Unlock(3);
                StartLevel(3);
            }
            else
            {
                state = GameState.Credits;
                creditsT = 0f;
                if (audioDirector != null)
                {
                    audioDirector.PlayMenu();
                }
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
            campaignClear = levelIndex == 3;
            if (audioDirector != null)
            {
                audioDirector.FadeOutMusic(0.6f);
            }

            ProgressStore.RecordClear(levelIndex, world.RunTime);
            if (campaignClear)
            {
                ProgressStore.CompleteCampaign();
            }

            Debug.Log("[M5] Stage " + levelIndex + " clear. time " + world.RunTime.ToString("0.0")
                      + "  kills " + world.Kills + "  accuracy " + Mathf.RoundToInt(world.Accuracy * 100f) + "%");
        }

        // ---- level lifetime -------------------------------------------------

        void TeardownLevel()
        {
            foreach (KeyValuePair<SimEnemy, EnemyView> pair in enemyViews)
            {
                ReleaseEnemyView(pair.Value);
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
            // Co-op is hidden (SimConst.CoopEnabled): no F2 / pad-start join until it is turned on.
            if (!SimConst.CoopEnabled || players.Count >= 2)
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
                ? "[M5] Player 2 joined with gamepad index " + freePad
                : "[M5] Player 2 joined with arrow keys");
        }

        // ---- frame ----------------------------------------------------------

        /// <summary>
        /// M14: the OS pointer is the aim reticle only while playing, so it is hidden and the HUD
        /// draws its own crosshair. The boot menu, the pause overlay, the clear report and the
        /// binding editor keep a real cursor because they are clicked.
        /// </summary>
        void SyncCursor()
        {
            bool wantCursor = state != GameState.Playing
                              || (pauseMenu != null && pauseMenu.Paused)
                              || SettingsOpen
                              || introT > 0f;
            if (Cursor.visible != wantCursor)
            {
                Cursor.visible = wantCursor;
            }
        }

        void Update()
        {
            // Debug / acceptance keys are global on purpose: F1 (help + perf), F3 (art tier) and F4
            // (hurt test) used to live inside the fixed step, so they did nothing in the menu, the
            // clear report, the credits or while paused. M12 moved them here.
            DebugKeys();
            SyncCursor();

            if (state == GameState.Menu)
            {
                if (settings != null && settings.Open)
                {
                    return;
                }

                MenuInput();
                return;
            }

            resultsDelay = Mathf.Max(0f, resultsDelay - Time.unscaledDeltaTime);

            if (state == GameState.Credits)
            {
                creditsT += Time.unscaledDeltaTime;
                if (creditsT > 0.8f && InputRouter.ConfirmKeyPressed())
                {
                    EnterMenu();
                    return;
                }

                RenderWorld(true);
                return;
            }

            if (state == GameState.Results)
            {
                if (resultsDelay <= 0f && InputRouter.ConfirmKeyPressed())
                {
                    ConfirmResults();
                    return;
                }

                if (resultsDelay <= 0f && InputRouter.BackKeyPressed())
                {
                    EnterMenu();
                    return;
                }

                RenderWorld(true);
                return;
            }

            if (introT > 0f)
            {
                // Mission card: the fixed step is frozen, the card is skippable on any confirm.
                introT = Mathf.Max(0f, introT - Time.unscaledDeltaTime);
                if (InputRouter.ConfirmKeyPressed() || InputRouter.BackKeyPressed())
                {
                    introT = 0f;
                }

                RenderWorld(true);
                return;
            }

            if (InputRouter.PauseKeyPressed() && pauseMenu != null
                && (settings == null || !settings.Open))
            {
                pauseMenu.Toggle();
            }

            bool paused = pauseMenu != null && pauseMenu.Paused;
            if (paused)
            {
                // Presses banked for the next fixed step must not fire when the sim resumes.
                StripEdges(snapshots);
            }

            if (audioDirector != null)
            {
                audioDirector.SetPaused(paused);
            }

            if (!paused)
            {
                StepSimulation();
                ConsumeEvents();
            }

            alpha = Mathf.Clamp01(accumulator / SimConst.Dt);
            float maxX = world.MaxPlayerX();
            world.ZoneName = levelIndex == 3
                ? LevelThree.ZoneAt(maxX)
                : (levelIndex == 2 ? LevelTwo.ZoneAt(maxX) : LevelOne.ZoneAt(maxX));

            if (parallax != null)
            {
                parallax.SetZone(world.ZoneName);
            }

            RenderWorld(paused);

            CheckStageClear();
        }

        void MenuInput()
        {
            int pick = InputRouter.LevelSelectKeyPressed();
            if (pick >= 1 && pick <= 3 && ProgressStore.IsUnlocked(pick))
            {
                StartLevel(pick);
                return;
            }

            int axis = InputRouter.MenuAxisPressed();
            if (axis != 0)
            {
                MenuMove(axis);
            }

            if (InputRouter.BackKeyPressed())
            {
                MenuBack();
                return;
            }

            if (InputRouter.ConfirmKeyPressed())
            {
                MenuConfirm();
            }
        }

        // ---- boot menu ------------------------------------------------------

        public void MenuMove(int delta)
        {
            int count = menuPage == 0 ? 5 : 3;
            menuIndex = (menuIndex + delta + count) % count;
        }

        public void MenuSelect(int index)
        {
            menuIndex = Mathf.Clamp(index, 0, menuPage == 0 ? 4 : 2);
            MenuConfirm();
        }

        public void MenuConfirm()
        {
            if (menuPage == 1)
            {
                int level = menuIndex + 1;
                if (ProgressStore.IsUnlocked(level))
                {
                    StartLevel(level);
                }

                return;
            }

            switch (menuIndex)
            {
                case 1:
                    StartLevel(ContinueLevel);
                    break;
                case 2:
                    menuPage = 1;
                    menuIndex = Mathf.Clamp(ContinueLevel - 1, 0, 2);
                    break;
                case 3:
                    if (settings != null)
                    {
                        settings.OpenPanel();
                    }

                    break;
                case 4:
                    MenuQuit();
                    break;
                default:
                    StartLevel(1);
                    break;
            }
        }

        public void MenuSelectStage(int level)
        {
            if (!ProgressStore.IsUnlocked(level))
            {
                return;
            }

            StartLevel(level);
        }

        public void MenuBack()
        {
            if (settings != null && settings.Open)
            {
                settings.Close();
                return;
            }

            if (menuPage == 1)
            {
                menuPage = 0;
                menuIndex = 2;
            }
        }

        public void MenuQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void RestartStage()
        {
            int level = levelIndex;
            if (pauseMenu != null)
            {
                pauseMenu.SetPaused(false);
            }

            state = GameState.Menu;
            StartLevel(level);
        }

        /// <summary>Global debug keys, valid in every state (M12).</summary>
        void DebugKeys()
        {
            if (InputRouter.HelpKeyPressed() && hud != null)
            {
                hud.ShowHelp = !hud.ShowHelp;
            }

            if (InputRouter.ArtQualityKeyPressed())
            {
                ArtQuality next = ArtLibrary.Cycle();
                Debug.Log("[M5] Art quality -> " + next
                          + "  loaded: " + ArtLibrary.LoadedFrames
                          + "  missing: " + ArtLibrary.MissingFrames);
            }

            bool playing = state == GameState.Playing && world != null
                           && (pauseMenu == null || !pauseMenu.Paused);
            if (playing && InputRouter.HurtTestKeyPressed())
            {
                for (int i = 0; i < players.Count; i++)
                {
                    world.HurtPlayer(players[i], 8f);
                }
            }
        }

        void StepSimulation()
        {
            TryJoin();

            int bound = Mathf.Min(Mathf.Min(routers.Count, players.Count), snapshots.Count);
            if (routers.Count != players.Count && !loggedRosterMismatch)
            {
                loggedRosterMismatch = true;
                Debug.LogWarning("[M12] roster mismatch: routers=" + routers.Count + " players=" + players.Count
                                 + "; only " + bound + " sampled.");
            }

            for (int i = 0; i < bound; i++)
            {
                InputSnapshot s = routers[i].Sample(players[i].Pos);
                InputSnapshot pending = snapshots[i];

                // A frame can end without running a single fixed step (display above 60 Hz, kill hit
                // stop, a hitch). The press edges sampled on such a frame must survive until the next
                // tick, otherwise a click or a key press that lands between two ticks is dropped and
                // never reaches the simulation. Held flags always come from the fresh sample.
                s.FirePressed |= pending.FirePressed;
                s.JumpPressed |= pending.JumpPressed;
                s.DashPressed |= pending.DashPressed;
                s.RollPressed |= pending.RollPressed;
                s.ReloadPressed |= pending.ReloadPressed;
                s.MolotovPressed |= pending.MolotovPressed;
                if (s.SwitchSlot < 0)
                {
                    s.SwitchSlot = pending.SwitchSlot;
                }

                if (s.CycleWeapon == 0)
                {
                    s.CycleWeapon = pending.CycleWeapon;
                }

                snapshots[i] = s;
            }

            LogPlayerState();

            world.TickRealTime(Time.deltaTime);

            if (world.HitStop > 0f)
            {
                // Kill hit stop: the fixed step is skipped, presentation keeps drawing.
                accumulator = 0f;
            }
            else
            {
                accumulator += Mathf.Min(Time.deltaTime, 0.1f);

                // One press must stay one action even when this frame needs two or more fixed
                // steps: the edges are stripped after the first tick, so a hitch can no longer
                // cycle two weapons (or throw twice) from a single key press.
                tickInputs.Clear();
                for (int i = 0; i < snapshots.Count; i++)
                {
                    tickInputs.Add(snapshots[i]);
                }

                int guard = 0;
                while (accumulator >= SimConst.Dt && guard < 6)
                {
                    world.Tick(SimConst.Dt, tickInputs);
                    StripEdges(tickInputs);
                    accumulator -= SimConst.Dt;
                    guard++;
                    tickCount++;
                }

                if (guard > 0)
                {
                    // The pending edges were delivered to at least one tick this frame; clearing them
                    // here keeps them from firing a second time on the next tick.
                    StripEdges(snapshots);
                }
            }
        }

        /// <summary>Clears the one-frame press edges, keeping every held flag intact.</summary>
        static void StripEdges(List<InputSnapshot> inputs)
        {
            for (int i = 0; i < inputs.Count; i++)
            {
                InputSnapshot s = inputs[i];
                s.FirePressed = false;
                s.JumpPressed = false;
                s.DashPressed = false;
                s.RollPressed = false;
                s.ReloadPressed = false;
                s.MolotovPressed = false;
                s.SwitchSlot = -1;
                s.CycleWeapon = 0;
                inputs[i] = s;
            }
        }

        /// <summary>One line per second with everything needed to tell where a move gets lost.</summary>
        void LogPlayerState()
        {
            logT -= Time.unscaledDeltaTime;
            if (logT > 0f || players.Count == 0)
            {
                return;
            }

            logT = 1f;
            SimPlayer p = players[0];
            string view = playerViews.Count > 0 && playerViews[0] != null
                ? (playerViews[0].Model == p ? "synced" : "STALE")
                : "none";
            Debug.Log("[M12] player: x=" + p.Pos.x.ToString("0.00") + " y=" + p.Pos.y.ToString("0.00")
                      + " vel=" + p.Vel.x.ToString("0.00") + "," + p.Vel.y.ToString("0.00")
                      + " moveIn=" + snapshots[0].MoveX.ToString("0.00")
                      + " ground=" + p.OnGround + " downed=" + p.Downed + " dead=" + p.Dead
                      + " hp=" + p.Hp.ToString("0") + " invuln=" + p.InvulnT.ToString("0.00")
                      + " hitStop=" + world.HitStop.ToString("0.00")
                      + " ticks=" + world.Ticks + " view=" + view);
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
                    EnemyView view = TakeEnemyView(EnemyView.RigKeyOf(enemy));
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
                ReleaseEnemyView(view);
            }
        }

        /// <summary>
        /// Enemy view pool (M12 GC audit). Waves spawn and kill enemies continuously, and building
        /// the rig means a GameObject plus a dozen sprite quads; recycling the whole view per rig key
        /// keeps spawn spikes out of the combat frame. The key is art id + kind variant, because the
        /// gunner/heavy and the three bosses share an art id with different rigs.
        /// </summary>
        EnemyView TakeEnemyView(string rigKey)
        {
            Stack<EnemyView> pool;
            if (enemyPool.TryGetValue(rigKey, out pool))
            {
                while (pool.Count > 0)
                {
                    EnemyView pooled = pool.Pop();
                    if (pooled != null)
                    {
                        return pooled;
                    }
                }
            }

            GameObject go = new GameObject("Enemy_" + rigKey);
            go.transform.SetParent(transform, false);
            return go.AddComponent<EnemyView>();
        }

        void ReleaseEnemyView(EnemyView view)
        {
            if (view == null)
            {
                return;
            }

            string rigKey = view.RigKey;
            view.Unbind();
            if (string.IsNullOrEmpty(rigKey))
            {
                Destroy(view.gameObject);
                return;
            }

            Stack<EnemyView> pool;
            if (!enemyPool.TryGetValue(rigKey, out pool))
            {
                pool = new Stack<EnemyView>();
                enemyPool[rigKey] = pool;
            }

            pool.Push(view);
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
                // M14: a sourced hit is announced by the edge chevron, so the radial rays drop to a
                // backing wash. Hits without a bearing still get the old rays, just weaker.
                float rayStrength = world != null && world.HurtDirT > 0f ? 0.35f : 0.6f;
                hurtRays.Render(world != null ? world.HurtFlash : 0f, cameraRig.Center, rayStrength);
            }
        }
    }
}
