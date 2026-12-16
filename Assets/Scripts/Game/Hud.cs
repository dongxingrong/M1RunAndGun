using UnityEngine;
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

        static readonly string[] StageCards =
        {
            "CLEAR THREE WAVES   -   BREAK THE BUTCHER",
            "PUSH THE DOCKS   -   DROP THE DOCKMASTER",
            "CLIMB TO No.76   -   END THE OVERSEER"
        };

        static readonly string[] StageZones =
        {
            "ALLEY / STREET / BAR / PLAZA",
            "DOCKS / WAREHOUSE / LOADING",
            "PARAMOUNT / BACKSTAGE / No.76"
        };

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
            }
            else
            {
                DrawFoldedHint();
            }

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
            float width = style.CalcSize(new GUIContent(text)).x;
            GUI.Label(new Rect(rect.xMax - width, rect.y, width, rect.height), text, style);
        }

        void LabelCenter(Rect rect, string text, GUIStyle style)
        {
            TextAnchor previous = style.alignment;
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(rect, text, style);
            style.alignment = previous;
        }

        static string Clock(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            int minutes = total / 60;
            int rest = total % 60;
            return minutes + ":" + (rest < 10 ? "0" : "") + rest;
        }

        static string Best(int level)
        {
            float time = ProgressStore.BestTime(level);
            return time > 0f ? Clock(time) : "--:--";
        }

        // ---- in-game HUD -----------------------------------------------------

        void DrawPlayerPanels()
        {
            for (int i = 0; i < Root.Players.Count; i++)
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
                    Mathf.RoundToInt(p.Hp) + "/" + Mathf.RoundToInt(p.MaxHp) + " HP", body);

                UiSkin.Bar(U(Safe + 8f, top + 26f, 228f, 11f, s), p.Hp / Mathf.Max(1f, p.MaxHp),
                    i == 0 ? "hp" : "gold", s);

                for (int k = 0; k < 3; k++)
                {
                    Rect chip = U(Safe + 8f + k * 43f, top + 42f, 40f, 16f, s);
                    UiSkin.Slot(chip, k == p.SlotIndex, s);
                    GUI.Label(chip, (k + 1).ToString(), center);
                }

                if (p.ReloadT > 0f)
                {
                    LabelCenter(U(Safe + 150f, top + 43f, 84f, 15f, s), "RELOAD", body);
                }
                else
                {
                    LabelCenter(U(Safe + 150f, top + 43f, 84f, 15f, s),
                        p.Mag + "/" + p.Reserve, body);
                }

                Rect bottle = U(Safe + 196f, top + 43f, 12f, 12f, s);
                if (!UiSkin.Icon(bottle, "ui_icon_molotov", Color.white))
                {
                    Fill(bottle, ArtSpec.Jade);
                }

                GUI.Label(U(Safe + 210f, top + 42f, 30f, 16f, s), "x" + p.Molotovs, small);

                if (p.Downed)
                {
                    Fill(U(Safe + 8f, top + 26f, 228f, 11f, s), ArtSpec.Ink);
                    Fill(U(Safe + 9f, top + 27f,
                        226f * (1f - Mathf.Clamp01(p.DownT / SimConst.BleedOutTime)),
                        9f, s), ArtSpec.Crimson);
                }
                else if (p.Dead)
                {
                    LabelCenter(U(Safe + 8f, top + 26f, 228f, 11f, s), "RESPAWN", small);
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
            float time = world != null ? world.RunTime : 0f;

            GUI.Label(U(392f, 16f, 228f, 18f, s), stage + "   " + zone, heading);
            GUI.Label(U(392f, 34f, 228f, 16f, s),
                "WAVE " + wave + "/" + total + "      TIME " + Clock(time), small);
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

            string phase;
            if (world.BossDefeated)
            {
                phase = "DOWN";
            }
            else if (world.Boss != null && world.Boss.Phase >= 2)
            {
                phase = "PHASE " + world.Boss.Phase;
            }
            else
            {
                phase = "PHASE 1";
            }

            GUI.Label(U(162f, 251f, 200f, 16f, s), world.BossName, body);
            LabelRight(U(150f, 251f, 274f, 16f, s), phase + PhaseHint(world), small);

            UiSkin.Bar(U(162f, 269f, 272f, 11f, s), ratio, "hp", s);
        }

        /// <summary>Stage 3 reads its own weak spot; stages 1 and 2 keep the back multiplier hint.</summary>
        static string PhaseHint(SimWorld world)
        {
            if (world.Boss == null)
            {
                return "";
            }

            return world.Boss.IsOverseer
                ? (world.Boss.CoreOpen ? "   CORE OPEN" : "   CORE SHUT")
                : "   BACK x2.5";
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

            string order = StageCards[level - 1];
            string[] parts = order.Split(new[] { "   -   " }, System.StringSplitOptions.None);
            for (int i = 0; i < parts.Length && i < 2; i++)
            {
                GUI.Label(U(44f, 154f + i * 20f, 240f, 18f, s), parts[i], body);
            }

            UiSkin.Rule(U(44f, 200f, 240f, 2f, s), s);
            GUI.Label(U(44f, 208f, 240f, 14f, s), StageZones[level - 1], small);

            UiSkin.Rule(U(44f, 232f, 240f, 2f, s), s);
            GUI.Label(U(44f, 240f, 240f, 14f, s), "No.76 / SHANGHAI 1937", small);

            int left = Mathf.CeilToInt(Root.StageIntroT);
            GUI.Label(U(44f, 282f, 240f, 14f, s),
                "ENTER / SPACE TO SKIP   " + left, small);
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
                    (i == 0 ? "P1" : "P2") + " DOWN   " + Mathf.CeilToInt(SimConst.BleedOutTime - p.DownT) + "s",
                    body);

                float ratio = Mathf.Clamp01(p.ReviveProgress / SimConst.ReviveTime);
                UiSkin.Bar(U(272f, top + 22f, 208f, 9f, s), ratio, "gold", s);
                GUI.Label(U(272f, top + 30f, 208f, 14f, s),
                    ratio > 0f ? "REVIVING  " + Mathf.RoundToInt(ratio * 100f) + "%" : "PARTNER: STAND CLOSE",
                    small);
            }

            return any;
        }

        void DrawJoinHint()
        {
            if (Root.Players.Count >= 2
                || (Root.World != null && (Root.World.BossActive || Root.World.BossDefeated)))
            {
                return;
            }

            Rect panel = U(176f, 228f, 264f, 20f, s);
            Paper(panel);
            LabelCenter(panel, "PLAYER 2   -   F2  OR  PAD START", small);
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
            LabelCenter(U(160f, 244f, 276f, 22f, s), world.BossName + " DOWN", heading);
            LabelCenter(U(160f, 264f, 276f, 16f, s),
                "TIME " + Clock(world.RunTime) + "   KILLS " + world.Kills, small);
            LabelCenter(U(160f, 278f, 276f, 14f, s), "REPORT INCOMING", small);
        }

        void DrawHelp()
        {
            Rect panel = U(Safe, 296f, 320f, 52f, s);
            Paper(panel);
            GUI.Label(U(Safe + 10f, 301f, 300f, 14f, s), "P1  A/D RUN  SPACE JUMP x2  SHIFT DASH  CTRL ROLL", small);
            GUI.Label(U(Safe + 10f, 315f, 300f, 14f, s), "    1/2/3 WEAPON  R RELOAD  G MOLOTOV  MOUSE FIRE", small);
            GUI.Label(U(Safe + 10f, 329f, 300f, 14f, s), "P2  F2 JOIN  ARROWS AIM  ENTER FIRE     F1 HELP", small);
        }

        void DrawFoldedHint()
        {
            Rect panel = U(Safe, 318f, 108f, 26f, s);
            Paper(panel);
            LabelCenter(panel, "F1  HELP", small);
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
            string[] labels =
            {
                "START   STAGE 1",
                "CONTINUE   STAGE " + Root.ContinueLevel,
                "STAGE SELECT",
                "SETTINGS",
                "QUIT"
            };

            for (int i = 0; i < labels.Length; i++)
            {
                Rect rect = U(44f, 148f + i * 34f, 300f, 30f, s);
                bool selected = i == Root.MenuIndex;
                GUIStyle style = selected ? buttonPrimary : button;
                if (UiSkin.Button(rect, labels[i], style, s,
                        selected ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
                {
                    Root.MenuSelect(i);
                }
            }

            Rect info = U(364f, 148f, 232f, 170f, s);
            Paper(info);

            string[] titleText = { "START", "CONTINUE", "STAGE SELECT", "SETTINGS", "QUIT" };
            string[] lines = new string[3];
            switch (Root.MenuIndex)
            {
                case 1:
                    lines[0] = "STAGE " + Root.ContinueLevel + "   " + ZoneName(Root.ContinueLevel);
                    lines[1] = "BEST  " + Best(Root.ContinueLevel);
                    lines[2] = CampaignLine();
                    break;
                case 2:
                    lines[0] = "THREE STAGES";
                    lines[1] = "LOCKED STAGES SHOW BEST TIME";
                    lines[2] = CampaignLine();
                    break;
                case 3:
                    lines[0] = "MASTER / MUSIC / SFX";
                    lines[1] = "FULLSCREEN   RESOLUTION";
                    lines[2] = "KEY REBINDING";
                    break;
                case 4:
                    lines[0] = "LEAVE THE NIGHT";
                    lines[1] = "PROGRESS IS ALREADY SAVED";
                    lines[2] = "";
                    break;
                default:
                    lines[0] = "STAGE 1   " + ZoneName(1);
                    lines[1] = "BEST  " + Best(1);
                    lines[2] = "ENTER STARTS THE CAMPAIGN";
                    break;
            }

            GUI.Label(U(376f, 156f, 208f, 20f, s), titleText[Root.MenuIndex], heading);
            UiSkin.Rule(U(376f, 180f, 208f, 2f, s), s);
            GUI.Label(U(376f, 186f, 208f, 16f, s), lines[0], small);
            GUI.Label(U(376f, 202f, 208f, 16f, s), lines[1], small);
            GUI.Label(U(376f, 218f, 208f, 16f, s), lines[2], small);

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

        void DrawStageSelect()
        {
            Rect panel = U(80f, 56f, 480f, 250f, s);
            Paper(panel);

            GUI.Label(U(100f, 66f, 440f, 26f, s), "STAGE SELECT", heading);
            UiSkin.Rule(U(100f, 94f, 440f, 2f, s), s);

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
                GUI.Label(number, level.ToString(), heading);

                GUI.Label(U(154f, top + 5f, 240f, 18f, s), "STAGE " + level + "   " + ZoneName(level),
                    unlocked ? body : small);
                GUI.Label(U(154f, top + 25f, 300f, 16f, s), StageZones[i], small);

                string status = unlocked
                    ? "BEST  " + Best(level)
                    : "LOCKED   -   CLEAR STAGE " + (level - 1);
                LabelRight(U(100f, top + 5f, 380f, 18f, s), status, small);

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
            GUI.Label(U(252f, 148f, 120f, 22f, s), world.Kills.ToString(), heading);
            GUI.Label(U(252f, 172f, 120f, 22f, s),
                Mathf.RoundToInt(world.Accuracy * 100f) + "%", heading);

            string coop;
            if (!Root.HasSecondPlayer)
            {
                coop = "SOLO RUN   -   P2 DID NOT JOIN";
            }
            else
            {
                int p1 = Root.Players.Count > 0 ? Root.Players[0].Deaths : 0;
                int p2 = Root.Players.Count > 1 ? Root.Players[1].Deaths : 0;
                coop = "2 PLAYERS   P1 " + p1 + " DEATHS   P2 " + p2 + " DEATHS";
            }

            GUI.Label(U(128f, 200f, 220f, 16f, s), coop, small);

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
                "SHANGHAI NOIR   -   M10", small);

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

            string[] lines =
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
                "M1 - M11   ONE BAD NIGHT IN SHANGHAI",
                "ALL STAGES UNLOCKED",
                "BEST TIMES SAVED"
            };

            float scroll = Mathf.Max(0f, Root.CreditsTime - 1.2f) * 16f;
            Rect view = U(44f, 150f, 240f, 140f, s);
            GUI.BeginGroup(view);
            for (int i = 0; i < lines.Length; i++)
            {
                float y = (i * 17f - scroll) * s;
                if (y < -18f * s || y > view.height)
                {
                    continue;
                }

                bool header = lines[i].Length > 0
                              && (lines[i] == "CAST" || lines[i] == "STAGES" || lines[i] == "ART"
                                  || lines[i] == "SOUND");
                if (header)
                {
                    GUI.Label(new Rect(0f, y, view.width, 16f * s), lines[i], heading);
                    UiSkin.Rule(new Rect(0f, y + 15f * s, view.width, 2f * s), s);
                }
                else
                {
                    GUI.Label(new Rect(0f, y, view.width, 16f * s), lines[i], small);
                }
            }

            GUI.EndGroup();

            LabelCenter(U(44f, 300f, 240f, 14f, s), "ENTER / SPACE / PAD A   -   BACK TO MENU", small);

            GUI.depth = 0;
        }
    }
}
