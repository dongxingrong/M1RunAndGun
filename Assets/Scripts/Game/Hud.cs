using UnityEngine;
using UnityEngine.InputSystem;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Paper-and-ink IMGUI overlay, M9 skin. One design unit is Screen.height / 360 pixels, so the
    /// 12 u safe border, the 9 u minimum font size and the 190 x 120 u panic corner all hold at any
    /// window size. Chrome comes from Assets/Resources/Art/UI through UiSkin; when the PNG folder
    /// is missing or ArtQuality is Procedural every plate falls back to the M5 code drawing.
    ///
    /// Screens: in-game HUD (health, ammo and three weapon chips, boss plate, pickup toast,
    /// checkpoint stamp, mission card), boot menu with stage select, stage clear report, ending
    /// roll and pause hand-off.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameRoot Root;
        public bool ShowHelp = true;

        const float Safe = ArtSpec.SafeEdge;

        GUIStyle title;
        GUIStyle heading;
        GUIStyle body;
        GUIStyle small;
        GUIStyle button;
        GUIStyle buttonPrimary;
        GUIStyle flat;
        GUIStyle center;
        Texture2D white;
        float s = -1f;
        bool fontOn;

        // ---- frame caches (M12 GC audit) -------------------------------------
        // IMGUI redraws every frame, so any string built inside OnGUI is garbage at 60 Hz. Every
        // numeric readout below is rebuilt only when its integer inputs change, which takes the
        // gameplay HUD off the per-frame allocation path (verify with the F1 panel).

        readonly GUIContent probe = new GUIContent();
        readonly CachedPair[] hpText = { new CachedPair("/", " HP"), new CachedPair("/", " HP") };
        readonly CachedPair[] ammoText = { new CachedPair("/", ""), new CachedPair("/", "") };
        readonly CachedInt[] molotovText = { new CachedInt("x", ""), new CachedInt("x", "") };
        readonly CachedInt[] downText = { new CachedInt("P1 DOWN   ", "s"), new CachedInt("P2 DOWN   ", "s") };
        readonly CachedInt[] reviveText = { new CachedInt("REVIVING  ", "%"), new CachedInt("REVIVING  ", "%") };
        readonly CachedInt skipText = new CachedInt("ENTER / SPACE TO SKIP   ", "");
        readonly string[] infoLines = new string[3];
        readonly string[] menuLabels =
        {
            "START   STAGE 1",
            "CONTINUE   STAGE 1",
            "STAGE SELECT",
            "SETTINGS",
            "QUIT"
        };

        int infoIndex = -1;
        int infoContinue = -1;
        int infoProgress = -1;
        int menuContinue = -1;
        string stageLine = "";
        string stageRef = "";
        string zoneRef = "";
        int waveCache = -1;
        int waveTotalCache = -1;
        int waveSecondsCache = -1;
        string waveLine = "";
        int bossPhaseCache = -1;
        int bossHintCache = -1;
        string bossLine = "";
        int victorySeconds = -1;
        int victoryKills = -1;
        string victoryLine = "";
        string bossNameRef = "";
        string bossDownLine = "";
        int killsCache = -1;
        string killsText = "";
        int accuracyCache = -1;
        string accuracyText = "";
        int coopCache = -1;
        string coopText = "";
        int clockSeconds = -1;
        string clockText = "";
        readonly int[] bestSeconds = { -1, -1, -1, -1 };
        readonly string[] bestText = { "", "", "", "" };
        int stageSignature = -1;
        readonly string[] stageStatus = new string[3];
        readonly string[] stageTitle = new string[3];

        // ---- F1 performance overlay ------------------------------------------

        float frameMs = 16.6f;
        float frameMsWorst;
        float fpsSmooth = 60f;
        int gen0Last = -1;
        int gen1Last = -1;
        int gen2Last = -1;
        float gcWindow;
        int gcPerSecond;
        int gcGen1PerSecond;
        int gcGen2PerSecond;
        long heapLast;
        float allocKb;
        float heapMb;
        int perfKey = int.MinValue;
        string perfFrame = "FRAME 16.6 MS   60 FPS";
        string perfGc = "GC 0/S   HEAP 0.0 MB";
        string perfAlloc = "ALLOC 0.0 KB/F";
        string perfCount = "ENT 0  BUL 0";
        string perfAux = "PROP 0  TICK 0";

        /// <summary>Pre-split mission card lines; the M11 layout wraps at the "   -   " marker.</summary>
        static readonly string[][] StageCardLines =
        {
            new[] { "CLEAR THE ALLEY", "BREAK THE BUTCHER" },
            new[] { "PUSH THE DOCKS", "DROP THE DOCKMASTER" },
            new[] { "CLIMB TO No.76", "END THE OVERSEER" }
        };

        static readonly string[] MenuTitles = { "START", "CONTINUE", "STAGE SELECT", "SETTINGS", "QUIT" };

        static readonly string[] SlotNames = { "1", "2", "3" };

        static readonly string[] CreditLines =
        {
            "CAST",
            "P1 / P2   THE RUNNERS",
            "THE BUTCHER   STAGE 1",
            "THE DOCKMASTER   STAGE 2",
            "THE OVERSEER   STAGE 3",
            "",
            "STAGES",
            "ALLEY / STREET / BAR / PLAZA",
            "DOCKS / WAREHOUSE / LOADING",
            "PARAMOUNT / BACKSTAGE / No.76",
            "",
            "ART",
            "GGC-ART v1.0   PAPER AND INK",
            "M11 MONTH-CARD PLATES",
            "TYPE   GGC PRESS",
            "",
            "SOUND",
            "RUNTIME SYNTHESIS   NO SAMPLES",
            "FOUR LOOPS   M10",
            "",
            "M1 - M12   ONE BAD NIGHT IN SHANGHAI",
            "ALL STAGES UNLOCKED",
            "BEST TIMES SAVED"
        };

        static readonly bool[] CreditHeader =
        {
            true, false, false, false, false, false,
            true, false, false, false, false,
            true, false, false, false, false,
            true, false, false, false,
            false, false, false
        };

        static readonly string[] StageZones =
        {
            "ALLEY / STREET / BAR / PLAZA",
            "DOCKS / WAREHOUSE / LOADING",
            "PARAMOUNT / BACKSTAGE / No.76"
        };

        /// <summary>
        /// F1 acceptance overlay sampling. Frame time is an exponential average with a one second
        /// worst case, GC is the Gen0/Gen1/Gen2 collection delta per second plus the managed heap
        /// and the per-frame allocation rate, so a GC spike shows up as a visible number instead of
        /// a theory. Counts come straight from the simulation lists.
        /// </summary>
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float ms = dt * 1000f;
            frameMs += (ms - frameMs) * 0.1f;
            fpsSmooth += (1f / dt - fpsSmooth) * 0.1f;
            frameMsWorst = Mathf.Max(frameMsWorst, ms);

            long heap = System.GC.GetTotalMemory(false);
            if (heapLast > 0 && heap >= heapLast)
            {
                allocKb += ((heap - heapLast) / 1024f - allocKb) * 0.1f;
            }

            heapLast = heap;
            heapMb = heap / (1024f * 1024f);

            gcWindow += dt;
            if (gcWindow >= 1f)
            {
                int gen0 = System.GC.CollectionCount(0);
                int gen1 = System.GC.CollectionCount(1);
                int gen2 = System.GC.CollectionCount(2);
                if (gen0Last < 0)
                {
                    gen0Last = gen0;
                    gen1Last = gen1;
                    gen2Last = gen2;
                }

                gcPerSecond = gen0 - gen0Last;
                gcGen1PerSecond = gen1 - gen1Last;
                gcGen2PerSecond = gen2 - gen2Last;
                gen0Last = gen0;
                gen1Last = gen1;
                gen2Last = gen2;
                gcWindow = 0f;
                frameMsWorst = ms;
            }
        }

        void OnGUI()
        {
            if (Root == null)
            {
                return;
            }

            if (white == null)
            {
                white = Texture2D.whiteTexture;
            }

            float scale = Screen.height / ArtSpec.CanvasH;
            if (title == null || Mathf.Abs(scale - s) > 0.001f || fontOn != UiFont.Available)
            {
                s = scale;
                BuildStyles();
            }

            GUI.depth = 0;

            if (Root.State == GameState.Menu)
            {
                DrawMainMenu();
                GUI.color = Color.white;
                return;
            }

            if (Root.State == GameState.Credits)
            {
                DrawCredits();
                GUI.color = Color.white;
                return;
            }

            if (Root.State == GameState.Results)
            {
                DrawResults();
                GUI.color = Color.white;
                return;
            }

            if (Root.World != null && Root.World.FlashT > 0f)
            {
                Color flash = ArtSpec.WhiteHot;
                flash.a = FxConst.KillFlashAlpha;
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), flash);
            }

            DrawPlayerPanels();
            DrawStatus();
            DrawBossBar();
            DrawMissionCard();
            DrawCheckpoint();
            DrawPickupFeedback();
            DrawGateToast();
            DrawStageToast();
            bool downed = DrawDowned();
            if (!downed)
            {
                DrawPickupPrompt();
            }

            DrawJoinHint();
            DrawVictory();

            if (ShowHelp)
            {
                DrawHelp();
                DrawPerf();
            }
            else
            {
                DrawFoldedHint();
            }

            // M14 aim / damage cues sit on top of every plate.
            DrawHurtDirection();
            DrawCrosshair();

            GUI.color = Color.white;
        }

        void BuildStyles()
        {
            title = new GUIStyle(GUI.skin.label);
            title.fontSize = Mathf.RoundToInt(18f * s);
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = ArtSpec.Ink;

            heading = new GUIStyle(title);
            heading.fontSize = Mathf.RoundToInt(13f * s);

            body = new GUIStyle(title);
            body.fontSize = Mathf.RoundToInt(10f * s);
            body.fontStyle = FontStyle.Normal;

            small = new GUIStyle(body);
            small.fontSize = Mathf.RoundToInt(9f * s);
            small.normal.textColor = ArtSpec.Ink2;

            center = new GUIStyle(body);
            center.alignment = TextAnchor.MiddleCenter;

            button = new GUIStyle(body);
            button.fontSize = Mathf.RoundToInt(11f * s);
            button.fontStyle = FontStyle.Bold;
            button.alignment = TextAnchor.MiddleLeft;
            button.padding = new RectOffset(Mathf.RoundToInt(18f * s), 0, 0, 0);
            button.normal.textColor = ArtSpec.Ink;
            button.hover.textColor = ArtSpec.Ink;
            button.active.textColor = ArtSpec.WhiteHot;

            buttonPrimary = new GUIStyle(button);
            buttonPrimary.normal.textColor = ArtSpec.Paper;
            buttonPrimary.hover.textColor = ArtSpec.WhiteHot;
            buttonPrimary.active.textColor = ArtSpec.WhiteHot;

            flat = new GUIStyle(GUI.skin.button);
            flat.fontSize = 1;
            flat.border = new RectOffset(0, 0, 0, 0);
            flat.normal.background = null;
            flat.hover.background = null;
            flat.active.background = null;
            flat.focused.background = null;
            flat.normal.textColor = Color.clear;
            flat.hover.textColor = Color.clear;
            flat.active.textColor = Color.clear;

            // M11 typeface on every readable style; F3 Procedural keeps Unity's default font.
            fontOn = UiFont.Apply(title);
            UiFont.Apply(heading);
            UiFont.Apply(body);
            UiFont.Apply(small);
            UiFont.Apply(center);
            UiFont.Apply(button);
            UiFont.Apply(buttonPrimary);
        }

        // ---- helpers ---------------------------------------------------------

        static Rect U(float x, float y, float w, float h, float s)
        {
            return new Rect(x * s, y * s, w * s, h * s);
        }

        void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, white);
            GUI.color = previous;
        }

        void Paper(Rect rect)
        {
            UiSkin.Plate(rect, s);
        }

        void LabelRight(Rect rect, string text, GUIStyle style)
        {
            probe.text = text;
            float width = style.CalcSize(probe).x;
            GUI.Label(new Rect(rect.xMax - width, rect.y, width, rect.height), text, style);
        }

        void LabelCenter(Rect rect, string text, GUIStyle style)
        {
            TextAnchor previous = style.alignment;
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(rect, text, style);
            style.alignment = previous;
        }

        /// <summary>Formats m:ss without touching the per-frame allocation path; callers cache.</summary>
        static string FormatClock(int total)
        {
            int minutes = total / 60;
            int rest = total % 60;
            return minutes + ":" + (rest < 10 ? "0" : "") + rest;
        }

        string Clock(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            if (total != clockSeconds)
            {
                clockSeconds = total;
                clockText = FormatClock(total);
            }

            return clockText;
        }

        /// <summary>Best time per stage; the string is rebuilt only when the stored time changes.</summary>
        string Best(int level)
        {
            int slot = Mathf.Clamp(level, 1, 3);
            float time = ProgressStore.BestTime(slot);
            int seconds = time > 0f ? Mathf.FloorToInt(time) : -1;
            if (bestSeconds[slot] != seconds || bestText[slot].Length == 0)
            {
                bestSeconds[slot] = seconds;
                bestText[slot] = seconds >= 0 ? FormatClock(seconds) : "--:--";
            }

            return bestText[slot];
        }

        // ---- in-game HUD -----------------------------------------------------

        void DrawPlayerPanels()
        {
            int panelCount = SimConst.CoopEnabled ? Root.Players.Count : Mathf.Min(1, Root.Players.Count);
            for (int i = 0; i < panelCount; i++)
            {
                SimPlayer p = Root.Players[i];
                float top = Safe + i * 70f;
                Rect panel = U(Safe, top, 244f, 64f, s);
                Paper(panel);

                Color accent = i == 0 ? ArtSpec.Crimson : ArtSpec.Gold;
                Fill(U(Safe + 6f, top + 8f, 3f, 48f, s), accent);

                Rect icon = U(Safe + 10f, top + 8f, 15f, 15f, s);
                if (!UiSkin.Icon(icon, "ui_icon_hp", Color.white))
                {
                    Fill(icon, accent);
                }

                GUI.Label(U(Safe + 30f, top + 6f, 90f, 18f, s), i == 0 ? "P1" : "P2", heading);

                WeaponDef def = p.CurrentWeapon;
                GUI.Label(U(Safe + 52f, top + 7f, 96f, 16f, s), def.Name, body);
                LabelRight(U(Safe, top + 6f, 232f, 18f, s),
                    hpText[i].Get(Mathf.RoundToInt(p.Hp), Mathf.RoundToInt(p.MaxHp)), body);

                UiSkin.Bar(U(Safe + 8f, top + 26f, 228f, 11f, s), p.Hp / Mathf.Max(1f, p.MaxHp),
                    i == 0 ? "hp" : "gold", s);

                for (int k = 0; k < 3; k++)
                {
                    Rect chip = U(Safe + 8f + k * 43f, top + 42f, 40f, 16f, s);
                    UiSkin.Slot(chip, k == p.SlotIndex, s);
                    GUI.Label(chip, SlotNames[k], center);
                }

                // M13: the ammo readout, the bottle icon and the bottle count used to share the
                // same 84 u box, so "1/150" printed straight through the icon and "x2". The text
                // column is right aligned against the icon now and the count stops at the panel
                // padding, which keeps the three elements apart at every reserve width.
                if (p.Dead)
                {
                    LabelRight(U(Safe + 140f, top + 43f, 44f, 15f, s), "RESPAWN", small);
                }
                else if (p.ReloadT > 0f)
                {
                    LabelRight(U(Safe + 140f, top + 43f, 44f, 15f, s), "RELOAD", body);
                }
                else
                {
                    LabelRight(U(Safe + 140f, top + 43f, 44f, 15f, s),
                        ammoText[i].Get(p.Mag, p.Reserve), body);
                }

                Rect bottle = U(Safe + 196f, top + 43f, 12f, 12f, s);
                if (!UiSkin.Icon(bottle, "ui_icon_molotov", Color.white))
                {
                    Fill(bottle, ArtSpec.Jade);
                }

                GUI.Label(U(Safe + 210f, top + 42f, 26f, 16f, s), molotovText[i].Get(p.Molotovs), small);

                if (p.Downed)
                {
                    Fill(U(Safe + 8f, top + 26f, 228f, 11f, s), ArtSpec.Ink);
                    Fill(U(Safe + 9f, top + 27f,
                        226f * (1f - Mathf.Clamp01(p.DownT / SimConst.BleedOutTime)),
                        9f, s), ArtSpec.Crimson);
                }
            }
        }

        void DrawStatus()
        {
            Rect panel = U(ArtSpec.CanvasW - Safe - 244f, Safe, 244f, 46f, s);
            Paper(panel);

            SimWorld world = Root.World;
            string zone = world != null ? world.ZoneName : "ALLEY";
            string stage = world != null ? world.LevelLabel : "STAGE 1";
            int wave = world != null ? world.WaveNumber : 0;
            int total = world != null ? world.WaveTotal : 0;
            int seconds = world != null ? Mathf.FloorToInt(world.RunTime) : 0;

            if (!ReferenceEquals(stage, stageRef) || !ReferenceEquals(zone, zoneRef))
            {
                stageRef = stage;
                zoneRef = zone;
                stageLine = BuildStageLine(stage, zone);
            }

            if (wave != waveCache || total != waveTotalCache || seconds != waveSecondsCache)
            {
                waveCache = wave;
                waveTotalCache = total;
                waveSecondsCache = seconds;
                waveLine = BuildWaveLine(wave, total, seconds);
            }

            GUI.Label(U(392f, 16f, 228f, 18f, s), stageLine, heading);
            GUI.Label(U(392f, 34f, 228f, 16f, s), waveLine, small);
        }

        /// <summary>Wave / clock line, only called when one of the three ints changed.</summary>
        static string BuildWaveLine(int wave, int total, int seconds)
        {
            return "WAVE " + wave + "/" + total + "      TIME " + FormatClock(seconds);
        }

        /// <summary>Stage / zone header, only rebuilt when the stage or the zone changed.</summary>
        static string BuildStageLine(string stage, string zone)
        {
            return stage + "   " + zone;
        }

        void DrawBossBar()
        {
            SimWorld world = Root.World;
            if (world == null || !world.BossActive || world.BossDefeated)
            {
                return;
            }

            Rect panel = U(150f, 248f, 296f, 38f, s);
            if (UiSkin.Has("ui_boss_frame"))
            {
                UiSkin.Slice(panel, "ui_boss_frame", s, Color.white);
            }
            else
            {
                Paper(panel);
            }

            float ratio = world.BossDefeated || world.Boss == null
                ? 0f
                : Mathf.Clamp01(world.Boss.Hp / world.Boss.MaxHp);

            int phase = world.BossDefeated ? 0 : (world.Boss != null && world.Boss.Phase >= 2 ? world.Boss.Phase : 1);
            int hint = world.Boss == null
                ? 0
                : (world.Boss.IsOverseer ? (world.Boss.CoreOpen ? 1 : 2) : 3);

            if (phase != bossPhaseCache || hint != bossHintCache)
            {
                bossPhaseCache = phase;
                bossHintCache = hint;
                string head = phase == 0 ? "DOWN" : (phase >= 2 ? "PHASE " + phase : "PHASE 1");
                bossLine = head + PhaseHint(hint);
            }

            GUI.Label(U(162f, 251f, 200f, 16f, s), world.BossName, body);
            LabelRight(U(150f, 251f, 274f, 16f, s), bossLine, small);

            UiSkin.Bar(U(162f, 269f, 272f, 11f, s), ratio, "hp", s);
        }

        /// <summary>Stage 3 reads its own weak spot; stages 1 and 2 keep the back multiplier hint.</summary>
        static string PhaseHint(int hint)
        {
            switch (hint)
            {
                case 1:
                    return "   CORE OPEN";
                case 2:
                    return "   CORE SHUT";
                case 3:
                    return "   BACK x2.5";
                default:
                    return "";
            }
        }

        /// <summary>
        /// Stage briefing. M11 puts the 640 x 360 month-card plate full bleed behind a 280 u paper
        /// order panel on the left, so the painted subject on the right is never covered. Stage 3
        /// has no plate of its own and reuses the menu day scene; without any PNG the code panel
        /// still reads.
        /// </summary>
        void DrawMissionCard()
        {
            if (Root.State != GameState.Playing || Root.StageIntroT <= 0f || Root.World == null)
            {
                return;
            }

            int level = Mathf.Clamp(Root.LevelIndex, 1, 3);
            string plate = level == 1
                ? "story_stage1_card"
                : (level == 2 ? "story_stage2_card" : string.Empty);
            bool painted = plate.Length > 0 && UiSkin.Story(plate);
            if (!painted)
            {
                if (!UiSkin.DayCard())
                {
                    UiSkin.DayCardFallback();
                }
            }

            UiSkin.Veil(painted ? 0.10f : 0.18f);

            Rect panel = U(24f, 48f, 280f, 264f, s);
            Paper(panel);
            Fill(U(32f, 56f, 264f, 3f, s), ArtSpec.Crimson);

            GUI.Label(U(44f, 64f, 240f, 14f, s), "FIELD ORDER", small);
            GUI.Label(U(44f, 78f, 240f, 28f, s), Root.World.LevelLabel, title);
            GUI.Label(U(44f, 106f, 240f, 18f, s), ZoneName(level), heading);
            UiSkin.Rule(U(44f, 128f, 240f, 2f, s), s);

            GUI.Label(U(44f, 136f, 240f, 14f, s), "MISSION", small);

            string[] order = StageCardLines[level - 1];
            for (int i = 0; i < order.Length && i < 2; i++)
            {
                GUI.Label(U(44f, 154f + i * 20f, 240f, 18f, s), order[i], body);
            }

            UiSkin.Rule(U(44f, 200f, 240f, 2f, s), s);
            GUI.Label(U(44f, 208f, 240f, 14f, s), StageZones[level - 1], small);

            UiSkin.Rule(U(44f, 232f, 240f, 2f, s), s);
            GUI.Label(U(44f, 240f, 240f, 14f, s), "No.76 / SHANGHAI 1937", small);

            int left = Mathf.CeilToInt(Root.StageIntroT);
            GUI.Label(U(44f, 282f, 240f, 14f, s), skipText.Get(left), small);
        }

        void DrawCheckpoint()
        {
            SimWorld world = Root.World;
            if (world == null || world.CheckpointToastT <= 0f || AnyDowned())
            {
                return;
            }

            Rect panel = U(208f, 148f, 224f, 52f, s);
            Paper(panel);
            UiSkin.Slice(panel, "ui_stamp_frame", s, Color.white);
            LabelCenter(U(218f, 156f, 204f, 20f, s), "CHECKPOINT", heading);
            LabelCenter(U(218f, 178f, 204f, 14f, s), "AMMO RESUPPLIED", small);
        }

        void DrawPickupFeedback()
        {
            SimWorld world = Root.World;
            if (world == null || world.PickupToastT <= 0f || world.PickupToast.Length == 0)
            {
                return;
            }

            Rect panel = U(262f, 112f, 168f, 26f, s);
            Paper(panel);
            Rect icon = U(270f, 117f, 15f, 15f, s);
            bool bottle = world.PickupToast.IndexOf("MOLOTOV", System.StringComparison.Ordinal) >= 0;
            if (!UiSkin.Icon(icon, bottle ? "ui_icon_molotov" : "ui_icon_ammo", Color.white))
            {
                Fill(icon, bottle ? ArtSpec.Jade : ArtSpec.Brass);
            }

            GUI.Label(U(290f, 116f, 132f, 18f, s), world.PickupToast, center);
        }

        void DrawPickupPrompt()
        {
            SimWorld world = Root.World;
            if (world == null || world.PickupPromptT <= 0f || world.PickupPrompt.Length == 0)
            {
                return;
            }

            Rect panel = U(262f, 206f, 248f, 22f, s);
            Paper(panel);
            LabelCenter(panel, world.PickupPrompt, small);
        }

        void DrawGateToast()
        {
            SimWorld world = Root.World;
            if (world == null || world.GateToastT <= 0f || world.GateToast.Length == 0)
            {
                return;
            }

            Rect panel = U(262f, 86f, 248f, 22f, s);
            Paper(panel);
            LabelCenter(panel, world.GateToast, small);
        }

        void DrawStageToast()
        {
            SimWorld world = Root.World;
            if (world == null || world.StageToastT <= 0f || world.StageToast.Length == 0
                || Root.StageIntroT > 0f)
            {
                return;
            }

            Rect panel = U(262f, 62f, 248f, 22f, s);
            Paper(panel);
            LabelCenter(panel, world.StageToast, small);
        }

        bool AnyDowned()
        {
            for (int i = 0; i < Root.Players.Count; i++)
            {
                if (Root.Players[i].Downed)
                {
                    return true;
                }
            }

            return false;
        }

        bool DrawDowned()
        {
            SimWorld world = Root.World;
            if (world == null)
            {
                return false;
            }

            bool any = false;
            for (int i = 0; i < Root.Players.Count; i++)
            {
                SimPlayer p = Root.Players[i];
                if (!p.Downed)
                {
                    continue;
                }

                any = true;
                float top = 140f + i * 52f;
                Rect panel = U(262f, top, 228f, 46f, s);
                Paper(panel);

                GUI.Label(U(272f, top + 5f, 208f, 16f, s),
                    downText[i].Get(Mathf.CeilToInt(SimConst.BleedOutTime - p.DownT)), body);

                float ratio = Mathf.Clamp01(p.ReviveProgress / SimConst.ReviveTime);
                UiSkin.Bar(U(272f, top + 22f, 208f, 9f, s), ratio, "gold", s);
                GUI.Label(U(272f, top + 30f, 208f, 14f, s),
                    ratio > 0f ? reviveText[i].Get(Mathf.RoundToInt(ratio * 100f)) : "PARTNER: STAND CLOSE",
                    small);
            }

            return any;
        }

        void DrawJoinHint()
        {
            if (!SimConst.CoopEnabled
                || Root.Players.Count >= 2
                || (Root.World != null && (Root.World.BossActive || Root.World.BossDefeated)))
            {
                return;
            }

            Rect panel = U(176f, 228f, 264f, 20f, s);
            Paper(panel);
            LabelCenter(panel, "PLAYER 2   -   F2  OR  PAD START", small);
        }

        // ---- M14 aim / damage cues -------------------------------------------

        /// <summary>
        /// GameRoot hides the OS pointer while playing (GameRoot.SyncCursor), so the reticle is
        /// drawn here at the pointer position. An ink pass sits under the paper ticks so the
        /// crosshair stays readable on brick, sky, blood and on the paper plates.
        /// </summary>
        void DrawCrosshair()
        {
            if (Root.State != GameState.Playing || Root.Paused || Root.SettingsOpen
                || Root.StageIntroT > 0f || Mouse.current == null)
            {
                return;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            float x = pointer.x;
            float y = Screen.height - pointer.y;
            float gap = 3f * s;
            float len = 6f * s;
            float thick = 1.8f * s;

            Color ink = ArtSpec.Ink;
            ink.a = 0.6f;
            Color paper = ArtSpec.Paper;
            paper.a = 0.92f;

            CrossTicks(x, y, gap, len, thick + 1.6f * s, ink);
            Fill(new Rect(x - 1.6f * s, y - 1.6f * s, 3.2f * s, 3.2f * s), ink);
            CrossTicks(x, y, gap, len, thick, paper);
            Fill(new Rect(x - 0.7f * s, y - 0.7f * s, 1.4f * s, 1.4f * s), paper);
        }

        void CrossTicks(float x, float y, float gap, float len, float thick, Color color)
        {
            Fill(new Rect(x - gap - len, y - thick * 0.5f, len, thick), color);
            Fill(new Rect(x + gap, y - thick * 0.5f, len, thick), color);
            Fill(new Rect(x - thick * 0.5f, y - gap - len, thick, len), color);
            Fill(new Rect(x - thick * 0.5f, y + gap, thick, len), color);
        }

        /// <summary>
        /// Damage bearing: a two stroke chevron on the screen edge pointed at the last hit source,
        /// fading with world.HurtDirT. Hits that carry no bearing (unknown source) keep the weaker
        /// radial rays as their only cue, which GameRoot scales in LateUpdate.
        /// </summary>
        void DrawHurtDirection()
        {
            SimWorld world = Root.World;
            if (world == null || world.HurtDirT <= 0f || world.HurtDir.sqrMagnitude < 0.01f)
            {
                return;
            }

            float alpha = Mathf.Clamp01(world.HurtDirT / FxConst.HurtRayTime);
            Vector2 dir = new Vector2(world.HurtDir.x, -world.HurtDir.y);
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            float halfW = Mathf.Max(1f, cx - 22f * s);
            float halfH = Mathf.Max(1f, cy - 22f * s);
            float tx = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            Vector2 at = new Vector2(cx + dir.x * t, cy + dir.y * t);
            float deg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            Color ink = ArtSpec.Ink;
            ink.a = 0.55f * alpha;
            Color hot = ArtSpec.Crimson;
            hot.a = 0.95f * alpha;

            Matrix4x4 saved = GUI.matrix;
            for (int side = -1; side <= 1; side += 2)
            {
                GUIUtility.RotateAroundPivot(deg + 180f + side * 30f, at);
                Fill(new Rect(at.x + 1.2f * s, at.y - 3.4f * s, 16f * s, 6.8f * s), ink);
                Fill(new Rect(at.x + 2.4f * s, at.y - 2.2f * s, 13f * s, 4.4f * s), hot);
                GUI.matrix = saved;
            }
        }

        void DrawVictory()
        {
            SimWorld world = Root.World;
            if (world == null || !world.BossDefeated || Root.State != GameState.Playing)
            {
                return;
            }

            Rect panel = U(150f, 240f, 296f, 52f, s);
            Paper(panel);

            if (!ReferenceEquals(world.BossName, bossNameRef))
            {
                bossNameRef = world.BossName;
                bossDownLine = BuildBossDownLine(world.BossName);
            }

            LabelCenter(U(160f, 244f, 276f, 22f, s), bossDownLine, heading);

            int seconds = Mathf.FloorToInt(world.RunTime);
            if (seconds != victorySeconds || world.Kills != victoryKills)
            {
                victorySeconds = seconds;
                victoryKills = world.Kills;
                victoryLine = BuildVictoryLine(seconds, victoryKills);
            }

            LabelCenter(U(160f, 264f, 276f, 16f, s), victoryLine, small);
            LabelCenter(U(160f, 278f, 276f, 14f, s), "REPORT INCOMING", small);
        }

        /// <summary>Victory line, only called when the clock second or the kill count changed.</summary>
        static string BuildVictoryLine(int seconds, int kills)
        {
            return "TIME " + FormatClock(seconds) + "   KILLS " + kills;
        }

        /// <summary>Boss defeated banner, rebuilt only when the stage changes the boss name.</summary>
        static string BuildBossDownLine(string bossName)
        {
            return bossName + " DOWN";
        }

        void DrawHelp()
        {
            Rect panel = U(Safe, 296f, 320f, 52f, s);
            Paper(panel);
            GUI.Label(U(Safe + 10f, 301f, 300f, 14f, s), "P1  A/D RUN  SPACE JUMP x2  SHIFT DASH  CTRL ROLL", small);
            GUI.Label(U(Safe + 10f, 315f, 300f, 14f, s), "    1/2/3 WEAPON  R RELOAD  G MOLOTOV  MOUSE FIRE", small);
            GUI.Label(U(Safe + 10f, 329f, 300f, 14f, s),
                SimConst.CoopEnabled
                    ? "P2  F2 JOIN  ARROWS AIM  ENTER FIRE   F1 HELP+PERF"
                    : "    F1 HELP+PERF   F3 ART   MOUSE AIM", small);
        }

        void DrawFoldedHint()
        {
            Rect panel = U(Safe, 318f, 108f, 26f, s);
            Paper(panel);
            LabelCenter(panel, "F1  HELP", small);
        }

        /// <summary>
        /// F1 performance panel (M12). Frame time, the one second worst case, the Gen0/1/2
        /// collection rate, the managed heap, the per-frame allocation rate and the live entity /
        /// bullet / prop counts. The 12..202 x 150..226 band is clear of every other HUD element
        /// (checked by Tools/verify_ui_layout.py).
        /// </summary>
        void DrawPerf()
        {
            SimWorld world = Root.World;
            int entities = world != null ? world.Enemies.Count : 0;
            int bullets = world != null ? world.Bullets.Count : 0;
            int props = world != null ? world.Props.Count : 0;
            int tick = Root.TickCount;
            int frameTenths = Mathf.RoundToInt(frameMs * 10f);
            int worstTenths = Mathf.RoundToInt(frameMsWorst * 10f);
            int fps = Mathf.RoundToInt(fpsSmooth);
            int kbTenths = Mathf.RoundToInt(allocKb * 10f);
            int heapTenths = Mathf.RoundToInt(heapMb * 10f);

            int key = frameTenths * 31 + worstTenths;
            key = key * 31 + fps;
            key = key * 31 + gcPerSecond;
            key = key * 31 + gcGen1PerSecond;
            key = key * 31 + gcGen2PerSecond;
            key = key * 31 + kbTenths;
            key = key * 31 + heapTenths;
            key = key * 31 + entities;
            key = key * 31 + bullets;
            key = key * 31 + props;
            key = key * 31 + tick;

            if (key != perfKey)
            {
                perfKey = key;
                perfFrame = "FRAME " + (frameTenths / 10f).ToString("0.0") + " MS   " + fps + " FPS";
                perfGc = "MAX " + (worstTenths / 10f).ToString("0.0") + "   GC "
                         + gcPerSecond + "/" + gcGen1PerSecond + "/" + gcGen2PerSecond;
                perfAlloc = "HEAP " + (heapTenths / 10f).ToString("0.0") + " MB   "
                            + (kbTenths / 10f).ToString("0.0") + " KB/F";
                perfCount = "ENT " + entities + "   BUL " + bullets;
                perfAux = "PROP " + props + "   TICK " + tick;
            }

            Rect panel = U(12f, 150f, 190f, 76f, s);
            Paper(panel);
            GUI.Label(U(20f, 153f, 174f, 12f, s), "PERF   F1", small);
            UiSkin.Rule(U(20f, 165f, 174f, 1.5f, s), s);
            GUI.Label(U(20f, 168f, 174f, 12f, s), perfFrame, small);
            GUI.Label(U(20f, 179f, 174f, 12f, s), perfGc, small);
            GUI.Label(U(20f, 190f, 174f, 12f, s), perfAlloc, small);
            GUI.Label(U(20f, 201f, 174f, 12f, s), perfCount, small);
            GUI.Label(U(20f, 212f, 174f, 12f, s), perfAux, small);
        }

        // ---- boot menu -------------------------------------------------------

        void DrawMainMenu()
        {
            GUI.depth = -5;
            if (!UiSkin.DayCard())
            {
                UiSkin.DayCardFallback();
            }

            UiSkin.Veil(0.18f);

            if (Root.SettingsOpen)
            {
                Root.Settings.Draw(s);
                GUI.depth = 0;
                return;
            }

            Rect logo = U(120f, 8f, 400f, 125f, s);
            if (!UiSkin.Logo(logo))
            {
                LabelCenter(U(80f, 30f, 480f, 40f, s), "SHANGHAI NOIR", title);
                LabelCenter(U(80f, 74f, 480f, 18f, s), "RUN AND GUN", heading);
            }

            if (Root.MenuPage == 1)
            {
                DrawStageSelect();
            }
            else
            {
                DrawRootMenu();
            }

            string hint = Root.MenuPage == 1
                ? "UP / DOWN SELECT    ENTER START    ESC BACK"
                : "UP / DOWN SELECT    ENTER CONFIRM    ESC BACK";
            LabelCenter(U(40f, 330f, 560f, 16f, s), hint, small);
            GUI.depth = 0;
        }

        void DrawRootMenu()
        {
            int continueLevel = Root.ContinueLevel;
            if (continueLevel != menuContinue)
            {
                menuContinue = continueLevel;
                menuLabels[1] = "CONTINUE   STAGE " + continueLevel;
            }

            for (int i = 0; i < menuLabels.Length; i++)
            {
                Rect rect = U(44f, 148f + i * 34f, 300f, 30f, s);
                bool selected = i == Root.MenuIndex;
                GUIStyle style = selected ? buttonPrimary : button;
                if (UiSkin.Button(rect, menuLabels[i], style, s,
                        selected ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
                {
                    Root.MenuSelect(i);
                }
            }

            Rect info = U(364f, 148f, 232f, 170f, s);
            Paper(info);

            if (infoIndex != Root.MenuIndex || infoContinue != continueLevel
                || infoProgress != ProgressSignature())
            {
                infoIndex = Root.MenuIndex;
                infoContinue = continueLevel;
                infoProgress = ProgressSignature();
                switch (Root.MenuIndex)
                {
                    case 1:
                        infoLines[0] = "STAGE " + continueLevel + "   " + ZoneName(continueLevel);
                        infoLines[1] = "BEST  " + Best(continueLevel);
                        infoLines[2] = CampaignLine();
                        break;
                    case 2:
                        infoLines[0] = "THREE STAGES";
                        infoLines[1] = "LOCKED STAGES SHOW BEST TIME";
                        infoLines[2] = CampaignLine();
                        break;
                    case 3:
                        infoLines[0] = "MASTER / MUSIC / SFX";
                        infoLines[1] = "FULLSCREEN   RESOLUTION";
                        infoLines[2] = "KEY REBINDING";
                        break;
                    case 4:
                        infoLines[0] = "LEAVE THE NIGHT";
                        infoLines[1] = "PROGRESS IS ALREADY SAVED";
                        infoLines[2] = "";
                        break;
                    default:
                        infoLines[0] = "STAGE 1   " + ZoneName(1);
                        infoLines[1] = "BEST  " + Best(1);
                        infoLines[2] = "ENTER STARTS THE CAMPAIGN";
                        break;
                }
            }

            GUI.Label(U(376f, 156f, 208f, 20f, s), MenuTitles[Root.MenuIndex], heading);
            UiSkin.Rule(U(376f, 180f, 208f, 2f, s), s);
            GUI.Label(U(376f, 186f, 208f, 16f, s), infoLines[0], small);
            GUI.Label(U(376f, 202f, 208f, 16f, s), infoLines[1], small);
            GUI.Label(U(376f, 218f, 208f, 16f, s), infoLines[2], small);

            UiSkin.Image(U(430f, 238f, 126f, 76f, s), "ui_menu_photo", Color.white);
        }

        static string ZoneName(int level)
        {
            if (level == 3)
            {
                return "PARAMOUNT";
            }

            return level == 2 ? "DOCKS" : "ALLEY";
        }

        static string CampaignLine()
        {
            if (ProgressStore.CampaignComplete)
            {
                return "CAMPAIGN COMPLETE";
            }

            if (ProgressStore.StageThreeUnlocked)
            {
                return "STAGE 3 OPEN";
            }

            return ProgressStore.StageTwoUnlocked ? "STAGE 2 OPEN" : "STAGE 2 LOCKED";
        }

        /// <summary>Progress flags + three stored bests folded into one int; drives menu text caches.</summary>
        static int ProgressSignature()
        {
            int signature = 0;
            signature |= ProgressStore.StageTwoUnlocked ? 1 : 0;
            signature |= ProgressStore.StageThreeUnlocked ? 2 : 0;
            signature |= ProgressStore.CampaignComplete ? 4 : 0;
            for (int level = 1; level <= 3; level++)
            {
                signature = signature * 31 + Mathf.FloorToInt(ProgressStore.BestTime(level) * 10f);
            }

            return signature;
        }

        void DrawStageSelect()
        {
            Rect panel = U(80f, 56f, 480f, 250f, s);
            Paper(panel);

            GUI.Label(U(100f, 66f, 440f, 26f, s), "STAGE SELECT", heading);
            UiSkin.Rule(U(100f, 94f, 440f, 2f, s), s);

            int signature = ProgressSignature();
            if (signature != stageSignature)
            {
                stageSignature = signature;
                for (int i = 0; i < 3; i++)
                {
                    int level = i + 1;
                    bool unlocked = ProgressStore.IsUnlocked(level);
                    stageTitle[i] = "STAGE " + level + "   " + ZoneName(level);
                    stageStatus[i] = unlocked
                        ? "BEST  " + Best(level)
                        : "LOCKED   -   CLEAR STAGE " + (level - 1);
                }
            }

            for (int i = 0; i < 3; i++)
            {
                int level = i + 1;
                bool unlocked = ProgressStore.IsUnlocked(level);
                float top = 104f + i * 58f;
                Rect row = U(100f, top, 440f, 48f, s);
                bool clicked = UiSkin.Button(row, "", flat, s,
                    unlocked ? UiSkin.ButtonKind.Idle : UiSkin.ButtonKind.Locked);
                if (clicked)
                {
                    Root.MenuSelectStage(level);
                }

                Rect number = U(110f, top + 7f, 34f, 34f, s);
                UiSkin.Slot(number, unlocked, s);
                GUI.Label(number, SlotNames[i], heading);

                GUI.Label(U(154f, top + 5f, 240f, 18f, s), stageTitle[i], unlocked ? body : small);
                GUI.Label(U(154f, top + 25f, 300f, 16f, s), StageZones[i], small);

                LabelRight(U(100f, top + 5f, 380f, 18f, s), stageStatus[i], small);

                if (unlocked)
                {
                    UiSkin.Icon(U(510f, top + 14f, 18f, 18f, s), "ui_icon_check", Color.white);
                }
                else
                {
                    Rect lockIcon = U(510f, top + 14f, 18f, 18f, s);
                    if (!UiSkin.Icon(lockIcon, "ui_icon_lock", Color.white))
                    {
                        Fill(lockIcon, ArtSpec.Paper2);
                    }
                }
            }

            GUI.Label(U(100f, 284f, 440f, 16f, s),
                ProgressStore.CampaignComplete
                    ? "CAMPAIGN COMPLETE   -   ALL STAGES OPEN"
                    : "CLEAR A STAGE TO OPEN THE NEXT ONE",
                small);
        }

        // ---- stage clear report ----------------------------------------------

        void DrawResults()
        {
            SimWorld world = Root.World;
            if (world == null)
            {
                return;
            }

            GUI.depth = -5;
            if (!UiSkin.DayCard())
            {
                UiSkin.DayCardFallback();
            }

            UiSkin.Veil(0.62f);

            Rect panel = U(80f, 34f, 480f, 292f, s);
            Paper(panel);

            bool final = Root.LevelIndex == 3;
            string headingText = final
                ? "MISSION COMPLETE"
                : (Root.LevelIndex == 2 ? "STAGE 2 CLEAR" : "STAGE 1 CLEAR");
            string sub = final
                ? "No.76 HAS FALLEN   -   THE CAMPAIGN IS OVER"
                : (Root.LevelIndex == 2
                    ? "DOCKS SECURED   -   THE TRAIL LEADS TO No.76"
                    : "THE ALLEY IS CLEAR");

            GUI.Label(U(120f, 50f, 420f, 32f, s), headingText, title);
            UiSkin.Rule(U(120f, 92f, 400f, 2f, s), s);
            GUI.Label(U(122f, 102f, 420f, 16f, s), sub, small);

            GUI.Label(U(128f, 128f, 120f, 16f, s), "TIME", small);
            GUI.Label(U(128f, 152f, 120f, 16f, s), "KILLS", small);
            GUI.Label(U(128f, 176f, 120f, 16f, s), "ACCURACY", small);
            GUI.Label(U(252f, 124f, 120f, 22f, s), Clock(world.RunTime), heading);

            if (killsCache != world.Kills)
            {
                killsCache = world.Kills;
                killsText = killsCache.ToString();
            }

            int accuracy = Mathf.RoundToInt(world.Accuracy * 100f);
            if (accuracyCache != accuracy)
            {
                accuracyCache = accuracy;
                accuracyText = accuracy + "%";
            }

            GUI.Label(U(252f, 148f, 120f, 22f, s), killsText, heading);
            GUI.Label(U(252f, 172f, 120f, 22f, s), accuracyText, heading);

            string coop = null;
            if (!SimConst.CoopEnabled)
            {
                coop = null;
            }
            else if (!Root.HasSecondPlayer)
            {
                coop = "SOLO RUN   -   P2 DID NOT JOIN";
            }
            else
            {
                int p1 = Root.Players.Count > 0 ? Root.Players[0].Deaths : 0;
                int p2 = Root.Players.Count > 1 ? Root.Players[1].Deaths : 0;
                int key = p1 * 101 + p2;
                if (coopCache != key)
                {
                    coopCache = key;
                    coopText = "2 PLAYERS   P1 " + p1 + " DEATHS   P2 " + p2 + " DEATHS";
                }

                coop = coopText;
            }

            if (coop != null)
            {
                GUI.Label(U(128f, 200f, 220f, 16f, s), coop, small);
            }

            Rect stamp = U(372f, 122f, 168f, 62f, s);
            Paper(stamp);
            UiSkin.Slice(stamp, "ui_stamp_frame", s, Color.white);
            LabelCenter(U(380f, 130f, 152f, 18f, s), final ? "COMPLETE" : "CLEARED", heading);
            LabelCenter(U(380f, 150f, 152f, 22f, s), Clock(world.RunTime), body);

            bool previous = GUI.enabled;
            GUI.enabled = Root.ResultsDelay <= 0f;
            string next = final
                ? "ROLL CREDITS"
                : (Root.LevelIndex == 2 ? "CONTINUE TO STAGE 3" : "CONTINUE TO STAGE 2");
            Rect primary = U(190f, 224f, 260f, 36f, s);
            if (UiSkin.Button(primary, next, buttonPrimary, s, UiSkin.ButtonKind.Primary))
            {
                Root.ConfirmResults();
            }
            GUI.enabled = previous;

            LabelCenter(U(80f, 268f, 480f, 16f, s),
                Root.ResultsDelay > 0f ? "..." : "ENTER / SPACE / PAD A      ESC TITLE", small);
            LabelCenter(U(80f, 304f, 480f, 14f, s),
                "SHANGHAI NOIR   -   M12", small);

            GUI.depth = 0;
        }

        // ---- ending roll -----------------------------------------------------

        /// <summary>
        /// Ending roll. The M11 dawn plate stays full bleed; the roll and the end subtitle sit in
        /// a 320 u paper column on the left, clear of the two figures on the right.
        /// </summary>
        void DrawCredits()
        {
            GUI.depth = -5;
            bool painted = UiSkin.Story("story_ending");
            if (!painted)
            {
                if (!UiSkin.DayCard())
                {
                    UiSkin.DayCardFallback();
                }

                UiSkin.Veil(0.66f);
            }
            else
            {
                UiSkin.Veil(0.06f);
            }

            Rect panel = U(24f, 24f, 320f, 312f, s);
            Paper(panel);
            Fill(U(32f, 32f, 304f, 3f, s), ArtSpec.Gold);

            Rect logo = U(44f, 40f, 240f, 58f, s);
            if (!UiSkin.Logo(logo))
            {
                LabelCenter(U(44f, 50f, 240f, 30f, s), "SHANGHAI NOIR", heading);
            }

            LabelCenter(U(44f, 102f, 240f, 20f, s), "THE END", heading);
            LabelCenter(U(44f, 124f, 240f, 14f, s), "THE CITY KEEPS ITS SECRETS", small);
            UiSkin.Rule(U(44f, 142f, 240f, 2f, s), s);

            float scroll = Mathf.Max(0f, Root.CreditsTime - 1.2f) * 16f;
            Rect view = U(44f, 150f, 240f, 140f, s);
            GUI.BeginGroup(view);
            for (int i = 0; i < CreditLines.Length; i++)
            {
                float y = (i * 17f - scroll) * s;
                if (y < -18f * s || y > view.height)
                {
                    continue;
                }

                if (CreditHeader[i])
                {
                    GUI.Label(new Rect(0f, y, view.width, 16f * s), CreditLines[i], heading);
                    UiSkin.Rule(new Rect(0f, y + 15f * s, view.width, 2f * s), s);
                }
                else
                {
                    GUI.Label(new Rect(0f, y, view.width, 16f * s), CreditLines[i], small);
                }
            }

            GUI.EndGroup();

            LabelCenter(U(44f, 300f, 240f, 14f, s), "ENTER / SPACE / PAD A   -   BACK TO MENU", small);

            GUI.depth = 0;
        }

        // ---- frame text caches ----------------------------------------------

        /// <summary>
        /// Two ints rendered once. The game-equivalent of a formatting cache: the string is only
        /// rebuilt when an input changes, which keeps IMGUI at 0 B / frame once the HUD settles.
        /// </summary>
        sealed class CachedPair
        {
            readonly string separator;
            readonly string suffix;
            int first = int.MinValue;
            int second = int.MinValue;
            string value = "";

            public CachedPair(string separator, string suffix)
            {
                this.separator = separator;
                this.suffix = suffix;
            }

            public string Get(int a, int b)
            {
                if (a != first || b != second)
                {
                    first = a;
                    second = b;
                    value = a + separator + b + suffix;
                }

                return value;
            }
        }

        /// <summary>One int rendered once with a fixed prefix / suffix.</summary>
        sealed class CachedInt
        {
            readonly string prefix;
            readonly string suffix;
            int last = int.MinValue;
            string value = "";

            public CachedInt(string prefix, string suffix)
            {
                this.prefix = prefix;
                this.suffix = suffix;
            }

            public string Get(int number)
            {
                if (number != last)
                {
                    last = number;
                    value = prefix + number + suffix;
                }

                return value;
            }
        }
    }
}
