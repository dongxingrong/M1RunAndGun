using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Entry point for the M3 vertical slice. Builds the 5100 u level, the tiled parallax layers,
    /// the camera rig, HUD and both player slots at runtime, then drives the simulation at a fixed
    /// 60 Hz while rendering with interpolation. Pausing freezes the fixed step but keeps drawing.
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

        public List<SimPlayer> Players { get { return players; } }
        public SimWorld World { get { return world; } }
        public int TickCount { get { return tickCount; } }
        public float RenderAlpha { get { return alpha; } }

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        void Build()
        {
            // The prototype never relies on dynamic bodies, Physics2D is only used for queries.
            Physics2D.gravity = Vector2.zero;
            Physics2D.queriesHitTriggers = false;

            Camera[] strayCameras = FindObjectsOfType<Camera>();
            for (int i = 0; i < strayCameras.Length; i++)
            {
                strayCameras[i].gameObject.SetActive(false);
            }

            world = new SimWorld(LevelM3.Bounds);
            world.Blood.GroundY = LevelM3.GroundY;
            world.SetCheckpoints(LevelM3.Checkpoints);

            Transform levelRoot = new GameObject("Level").transform;
            levelRoot.SetParent(transform, false);
            propViews.AddRange(LevelM3.Build(levelRoot, world, out gateView));
            Physics2D.SyncTransforms();

            float halfWidth = ArtSpec.CanvasW * 0.5f;
            float camMinX = Mathf.Min(halfWidth, LevelM3.Width * 0.5f);
            float camMaxX = Mathf.Max(camMinX, LevelM3.Width - halfWidth);

            parallax = gameObject.AddComponent<ParallaxCity>();
            parallax.Build(transform, camMinX, camMaxX);

            cameraRig = gameObject.AddComponent<CameraRig>();
            cameraRig.Setup(LevelM3.Bounds, ArtSpec.Sky0, camMinX, camMaxX);

            fx = gameObject.AddComponent<FxView>();
            bloodView = gameObject.AddComponent<BloodView>();
            hurtRays = gameObject.AddComponent<HurtRaysView>();
            particles = gameObject.AddComponent<ParticleFx>();
            pickupView = gameObject.AddComponent<PickupView>();
            sfx = gameObject.AddComponent<SfxPlayer>();

            hud = gameObject.AddComponent<Hud>();
            hud.Root = this;
            pauseMenu = gameObject.AddComponent<PauseMenu>();

            AddPlayer(LevelM3.SpawnA, InputDeviceKind.KeyboardMouse, -1);

            Debug.Log("[M3] Slice ready. Art quality: " + ArtLibrary.Quality
                      + "  frames loaded: " + ArtLibrary.LoadedFrames
                      + "  missing: " + ArtLibrary.MissingFrames);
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
                ? "[M3] Player 2 joined with gamepad index " + freePad
                : "[M3] Player 2 joined with arrow keys");
        }

        void Update()
        {
            if (InputRouter.PauseKeyPressed() && pauseMenu != null)
            {
                pauseMenu.Toggle();
            }

            bool paused = pauseMenu != null && pauseMenu.Paused;

            if (!paused)
            {
                if (InputRouter.HelpKeyPressed() && hud != null)
                {
                    hud.ShowHelp = !hud.ShowHelp;
                }

                if (InputRouter.ArtQualityKeyPressed())
                {
                    ArtQuality next = ArtLibrary.Cycle();
                    Debug.Log("[M3] Art quality -> " + next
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

                ConsumeEvents();
            }

            alpha = Mathf.Clamp01(accumulator / SimConst.Dt);
            world.ZoneName = LevelM3.ZoneAt(world.MaxPlayerX());

            for (int i = 0; i < playerViews.Count; i++)
            {
                playerViews[i].Render(alpha, paused ? 0f : Time.deltaTime);
            }

            SyncEnemyViews();

            foreach (KeyValuePair<SimEnemy, EnemyView> pair in enemyViews)
            {
                if (pair.Value != null)
                {
                    pair.Value.Render(paused ? 0f : Time.deltaTime);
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
            if (!paused)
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

            bool paused = pauseMenu != null && pauseMenu.Paused;
            cameraRig.Shake = world != null && !paused ? world.ShakeT : 0f;
            bool bossFight = world != null && world.BossActive && !world.BossDefeated;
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
