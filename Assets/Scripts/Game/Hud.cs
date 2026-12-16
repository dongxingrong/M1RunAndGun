using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Paper-and-ink IMGUI overlay (spec P0-4). One design unit is Screen.height / 360 pixels, so
    /// every panel keeps its 12 u safe border, the 9 u minimum font size and stays clear of the
    /// 190 x 120 u panic area in the bottom right corner.
    ///
    /// M2 adds the weapon slot readout (mag / reserve per gun), the molotov count, the butcher bar,
    /// the checkpoint toast and the co-op downed / revive prompt.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameRoot Root;
        public bool ShowHelp = true;

        GUIStyle title;
        GUIStyle body;
        GUIStyle small;
        GUIStyle button;
        Texture2D white;
        float s = -1f;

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

            GUI.depth = 0;

            float scale = Screen.height / ArtSpec.CanvasH;
            if (title == null || Mathf.Abs(scale - s) > 0.001f)
            {
                s = scale;
                BuildStyles();
            }

            if (Root.State == GameState.Menu)
            {
                DrawStartMenu();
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
            DrawCheckpoint();
            DrawPickupFeedback();
            DrawGateToast();
            DrawStageToast();
            DrawDowned();
            DrawJoinHint();
            DrawVictory();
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
            title.fontSize = Mathf.RoundToInt(11f * s);
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = ArtSpec.Ink;

            body = new GUIStyle(title);
            body.fontSize = Mathf.RoundToInt(10f * s);
            body.fontStyle = FontStyle.Normal;
            body.normal.textColor = ArtSpec.Ink;

            small = new GUIStyle(body);
            small.fontSize = Mathf.RoundToInt(9f * s);
            small.normal.textColor = ArtSpec.Ink2;

            button = new GUIStyle(GUI.skin.button);
            button.fontSize = Mathf.RoundToInt(10f * s);
            button.fontStyle = FontStyle.Bold;
            button.normal.textColor = ArtSpec.Paper;
            button.hover.textColor = ArtSpec.WhiteHot;
            button.active.textColor = ArtSpec.Ink;
            button.normal.background = SolidTexture(ArtSpec.Ink);
            button.hover.background = SolidTexture(ArtSpec.Ink2);
            button.active.background = SolidTexture(ArtSpec.Crimson);
        }

        static Texture2D SolidTexture(Color color)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.SetPixels(new[] { color, color, color, color });
            texture.Apply();
            return texture;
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

        /// <summary>Paper panel with a 2.4 u ink contour and a hard 4 u shadow.</summary>
        void PaperPanel(Rect rect)
        {
            float ink = ArtSpec.LineOuter * s;
            Fill(new Rect(rect.x + 4f * s, rect.y + 4f * s, rect.width, rect.height), new Color(ArtSpec.Ink.r, ArtSpec.Ink.g, ArtSpec.Ink.b, 0.45f));
            Fill(rect, ArtSpec.Paper);
            Fill(new Rect(rect.x, rect.y, rect.width, ink), ArtSpec.Ink);
            Fill(new Rect(rect.x, rect.yMax - ink, rect.width, ink), ArtSpec.Ink);
            Fill(new Rect(rect.x, rect.y, ink, rect.height), ArtSpec.Ink);
            Fill(new Rect(rect.xMax - ink, rect.y, ink, rect.height), ArtSpec.Ink);
        }

        // ---- panels ----------------------------------------------------------

        void DrawPlayerPanels()
        {
            for (int i = 0; i < Root.Players.Count; i++)
            {
                SimPlayer p = Root.Players[i];
                float top = ArtSpec.SafeEdge + i * 60f;
                Rect panel = U(ArtSpec.SafeEdge, top, 216f, 52f, s);
                PaperPanel(panel);

                Color accent = i == 0 ? ArtSpec.Crimson : ArtSpec.Gold;
                Fill(U(ArtSpec.SafeEdge + 8f, top + 24f, 200f, 10f, s), ArtSpec.Paper2);
                float pct = Mathf.Clamp01(p.Hp / p.MaxHp);
                Fill(U(ArtSpec.SafeEdge + 9.2f, top + 25.2f, 197.6f * pct, 7.6f, s), accent);

                string state;
                if (p.Downed)
                {
                    state = "DOWN";
                }
                else if (p.Dead)
                {
                    state = "RESPAWN";
                }
                else
                {
                    state = StateLabel(p);
                }

                GUI.Label(U(ArtSpec.SafeEdge + 8f, top + 4f, 204f, 18f, s),
                    (i == 0 ? "P1" : "P2") + "   " + state + "   " + Mathf.RoundToInt(p.Hp) + " HP", body);

                WeaponDef def = p.CurrentWeapon;
                string weapon;
                if (p.ReloadT > 0f)
                {
                    weapon = (p.SlotIndex + 1) + " " + def.Name + "  RELOAD";
                }
                else
                {
                    weapon = (p.SlotIndex + 1) + " " + def.Name + "  " + p.Mag + "/" + p.Reserve;
                }

                GUI.Label(U(ArtSpec.SafeEdge + 8f, top + 34f, 206f, 16f, s),
                    weapon + "   MOLOTOV " + p.Molotovs, small);

                // three slot pips, the active one filled with the player accent
                for (int k = 0; k < 3; k++)
                {
                    float px = ArtSpec.SafeEdge + 186f + (k % 3) * 9f;
                    float py = top + 34f + (k / 3) * 9f;
                    Fill(U(px, py, 7f, 7f, s), k == p.SlotIndex ? accent : ArtSpec.Paper2);
                }
            }
        }

        static string StateLabel(SimPlayer p)
        {
            if (p.Dashing)
            {
                return "DASH";
            }

            if (p.Rolling)
            {
                return "ROLL";
            }

            if (!p.OnGround)
            {
                return p.AirJumpsLeft > 0 ? "AIR+JUMP" : "AIR";
            }

            return Mathf.Abs(p.Vel.x) > 12f ? "RUN" : "READY";
        }

        void DrawStatus()
        {
            Rect panel = U(ArtSpec.CanvasW - ArtSpec.SafeEdge - 208f, ArtSpec.SafeEdge, 208f, 40f, s);
            PaperPanel(panel);

            SimWorld world = Root.World;
            string zone = world != null ? world.ZoneName : "ALLEY";
            string stage = world != null ? world.LevelLabel : "STAGE 1";
            int wave = world != null ? world.WaveNumber : 0;
            int total = world != null ? world.WaveTotal : 0;
            float time = world != null ? world.RunTime : 0f;

            GUI.Label(U(ArtSpec.CanvasW - ArtSpec.SafeEdge - 200f, ArtSpec.SafeEdge + 4f, 196f, 18f, s),
                stage + "  " + zone + "  W" + wave + "/" + total, small);
            GUI.Label(U(ArtSpec.CanvasW - ArtSpec.SafeEdge - 200f, ArtSpec.SafeEdge + 20f, 196f, 18f, s),
                "TIME " + Clock(time) + "   ART " + ArtLibrary.Quality.ToString().ToUpper(), small);
        }

        static string Clock(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            int minutes = total / 60;
            int rest = total % 60;
            return minutes + ":" + (rest < 10 ? "0" : "") + rest;
        }

        void DrawBossBar()
        {
            SimWorld world = Root.World;
            if (world == null || (!world.BossActive && !world.BossDefeated))
            {
                return;
            }

            Rect panel = U(140f, 286f, 300f, 28f, s);
            PaperPanel(panel);

            float ratio = world.BossDefeated || world.Boss == null
                ? 0f
                : Mathf.Clamp01(world.Boss.Hp / world.Boss.MaxHp);

            Fill(U(148f, 300f, 284f, 10f, s), ArtSpec.Paper2);
            Fill(U(149.2f, 301.2f, 281.6f * ratio, 7.6f, s), ArtSpec.Crimson);

            string bossName = world.BossName;
            string label;
            if (world.BossDefeated)
            {
                label = bossName + " DOWN";
            }
            else if (world.Boss != null && world.Boss.Phase >= 2)
            {
                label = bossName + "  PHASE " + world.Boss.Phase + PhaseHint(world);
            }
            else
            {
                label = bossName + "  PHASE 1" + PhaseHint(world);
            }

            GUI.Label(U(148f, 289f, 284f, 16f, s), label, small);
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
                : "   (BACK = x2.5)";
        }

        void DrawCheckpoint()
        {
            SimWorld world = Root.World;
            if (world == null || world.CheckpointToastT <= 0f)
            {
                return;
            }

            Rect panel = U(216f, 94f, 208f, 26f, s);
            PaperPanel(panel);
            GUI.Label(U(224f, 99f, 196f, 18f, s), "CHECKPOINT   -   AMMO RESUPPLIED", body);
        }

        void DrawPickupFeedback()
        {
            SimWorld world = Root.World;
            if (world == null)
            {
                return;
            }

            if (world.PickupToastT > 0f && world.PickupToast.Length > 0)
            {
                Rect panel = U(232f, 16f, 176f, 22f, s);
                PaperPanel(panel);
                GUI.Label(U(240f, 20f, 162f, 16f, s), world.PickupToast, body);
            }

            if (world.PickupPromptT > 0f && world.PickupPrompt.Length > 0)
            {
                Rect panel = U(196f, 218f, 248f, 22f, s);
                PaperPanel(panel);
                GUI.Label(U(204f, 222f, 234f, 16f, s), world.PickupPrompt, small);
            }
        }

        void DrawGateToast()
        {
            SimWorld world = Root.World;
            if (world == null || world.GateToastT <= 0f || world.GateToast.Length == 0)
            {
                return;
            }

            Rect panel = U(188f, 46f, 238f, 22f, s);
            PaperPanel(panel);
            GUI.Label(U(195f, 50f, 226f, 16f, s), world.GateToast, small);
        }

        void DrawStageToast()
        {
            SimWorld world = Root.World;
            if (world == null || world.StageToastT <= 0f || world.StageToast.Length == 0)
            {
                return;
            }

            Rect panel = U(236f, 60f, 168f, 22f, s);
            PaperPanel(panel);
            GUI.Label(U(244f, 64f, 154f, 16f, s), world.StageToast, small);
        }

        void DrawDowned()
        {
            SimWorld world = Root.World;
            if (world == null)
            {
                return;
            }

            for (int i = 0; i < Root.Players.Count; i++)
            {
                SimPlayer p = Root.Players[i];
                if (!p.Downed)
                {
                    continue;
                }

                Rect panel = U(206f, 146f + i * 58f, 228f, 52f, s);
                PaperPanel(panel);
                GUI.Label(U(214f, 151f + i * 58f, 214f, 18f, s),
                    (i == 0 ? "P1" : "P2") + " DOWN   " + Mathf.CeilToInt(SimConst.BleedOutTime - p.DownT) + "s", body);

                Fill(U(214f, 178f + i * 58f, 212f, 9f, s), ArtSpec.Paper2);
                float ratio = Mathf.Clamp01(p.ReviveProgress / SimConst.ReviveTime);
                Fill(U(215.2f, 179.2f + i * 58f, 209.6f * ratio, 6.6f, s), ArtSpec.Gold);

                GUI.Label(U(214f, 168f + i * 58f, 214f, 14f, s),
                    ratio > 0f ? "REVIVING  " + Mathf.RoundToInt(ratio * 100f) + "%" : "PARTNER: STAND CLOSE TO REVIVE", small);
            }
        }

        void DrawJoinHint()
        {
            if (Root.Players.Count >= 2 || (Root.World != null && Root.World.BossActive))
            {
                return;
            }

            Rect panel = U(180f, 240f, 260f, 26f, s);
            PaperPanel(panel);
            GUI.Label(U(188f, 245f, 250f, 18f, s), "PLAYER 2  -  F2  or  PAD START / A", body);
        }

        void DrawVictory()
        {
            SimWorld world = Root.World;
            if (world == null || !world.BossDefeated || Root.State != GameState.Playing)
            {
                return;
            }

            Rect panel = U(170f, 150f, 300f, 64f, s);
            PaperPanel(panel);
            GUI.Label(U(180f, 157f, 280f, 22f, s), world.BossName + " DOWN", title);
            GUI.Label(U(180f, 177f, 280f, 16f, s),
                "TIME " + Clock(world.RunTime) + "   KILLS " + world.Kills, small);
            GUI.Label(U(180f, 193f, 280f, 16f, s), "REPORT INCOMING", small);
        }


        // ---- boot menu and stage clear report --------------------------------

        void DrawStartMenu()
        {
            GUI.depth = -5;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.03f, 0.02f, 0.02f, 0.82f));

            Rect panel = U(112f, 34f, 416f, 292f, s);
            PaperPanel(panel);

            GUI.Label(U(130f, 42f, 380f, 28f, s), "M5   RUN AND GUN", title);
            GUI.Label(U(130f, 70f, 380f, 16f, s), "THREE STAGES   -   LOCAL CO-OP   -   64 u SCALE", small);

            if (GUI.Button(U(130f, 94f, 380f, 32f, s), "1   STAGE 1   ALLEY / STREET / BAR / PLAZA", button))
            {
                Root.StartLevel(1);
            }

            bool unlockedTwo = ProgressStore.StageTwoUnlocked;
            bool previous = GUI.enabled;
            GUI.enabled = unlockedTwo;
            string stageTwoLabel = unlockedTwo
                ? "2   STAGE 2   DOCKS / WAREHOUSE / LOADING"
                : "2   STAGE 2   LOCKED  -  CLEAR STAGE 1";
            if (GUI.Button(U(130f, 132f, 380f, 32f, s), stageTwoLabel, button) && unlockedTwo)
            {
                Root.StartLevel(2);
            }

            bool unlockedThree = ProgressStore.StageThreeUnlocked;
            GUI.enabled = unlockedThree;
            string stageThreeLabel = unlockedThree
                ? "3   STAGE 3   PARAMOUNT / BACKSTAGE / No.76"
                : "3   STAGE 3   LOCKED  -  CLEAR STAGE 2";
            if (GUI.Button(U(130f, 170f, 380f, 32f, s), stageThreeLabel, button) && unlockedThree)
            {
                Root.StartLevel(3);
            }

            GUI.enabled = previous;

            string bests = "BEST  1 " + Best(1) + "   2 " + Best(2) + "   3 " + Best(3);
            GUI.Label(U(130f, 208f, 380f, 16f, s), bests, body);
            GUI.Label(U(130f, 224f, 380f, 16f, s),
                ProgressStore.CampaignComplete ? "CAMPAIGN COMPLETE   -   ALL STAGES OPEN" : "CLEAR A STAGE TO OPEN THE NEXT ONE", small);

            GUI.Label(U(130f, 244f, 380f, 14f, s), "P1  A/D run  SPACE jump x2  SHIFT dash  CTRL roll  MOUSE fire", small);
            GUI.Label(U(130f, 258f, 380f, 14f, s), "P1  1/2/3 weapon  R reload  G molotov  ESC pause / rebind", small);
            GUI.Label(U(130f, 272f, 380f, 14f, s), "P2  F2 or pad START joins  ARROWS aim  ENTER fire", small);
            GUI.Label(U(130f, 288f, 380f, 16f, s), "1 / 2 / 3 PICK A STAGE   -   ENTER STARTS STAGE 1", small);

            GUI.depth = 0;
        }

        static string Best(int level)
        {
            float time = ProgressStore.BestTime(level);
            return time > 0f ? Clock(time) : "--:--";
        }

        void DrawResults()
        {
            SimWorld world = Root.World;
            if (world == null)
            {
                return;
            }

            GUI.depth = -5;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.03f, 0.02f, 0.02f, 0.72f));

            Rect panel = U(112f, 58f, 416f, 238f, s);
            PaperPanel(panel);

            bool final = Root.LevelIndex == 3;
            string heading = final ? "MISSION COMPLETE" : (Root.LevelIndex == 2 ? "STAGE 2 CLEAR" : "STAGE 1 CLEAR");
            string sub = final
                ? "No. 76 HAS FALLEN   -   THE CAMPAIGN IS OVER"
                : (Root.LevelIndex == 2 ? "DOCKS SECURED   -   THE TRAIL LEADS TO No. 76" : "THE ALLEY IS CLEAR");
            GUI.Label(U(130f, 68f, 380f, 26f, s), heading, title);
            GUI.Label(U(130f, 96f, 380f, 16f, s), world.BossName + " DOWN   -   " + sub, body);

            string accuracy = Mathf.RoundToInt(world.Accuracy * 100f) + "%";
            GUI.Label(U(130f, 124f, 180f, 16f, s), "TIME      " + Clock(world.RunTime), body);
            GUI.Label(U(130f, 144f, 180f, 16f, s), "KILLS     " + world.Kills, body);
            GUI.Label(U(130f, 164f, 180f, 16f, s), "ACCURACY  " + accuracy, body);

            string coop;
            if (!Root.HasSecondPlayer)
            {
                coop = "SOLO RUN";
            }
            else
            {
                int p1 = Root.Players.Count > 0 ? Root.Players[0].Deaths : 0;
                int p2 = Root.Players.Count > 1 ? Root.Players[1].Deaths : 0;
                coop = "2 PLAYERS   P1 " + p1 + " DEATHS   P2 " + p2 + " DEATHS";
            }

            GUI.Label(U(284f, 124f, 232f, 16f, s), "CO-OP", small);
            GUI.Label(U(284f, 140f, 232f, 16f, s), coop, small);
            GUI.Label(U(284f, 158f, 232f, 16f, s),
                Root.HasSecondPlayer ? "P2 ACTIVE AT CLEAR" : "P2 DID NOT JOIN", small);
            GUI.Label(U(284f, 176f, 232f, 16f, s), "SHOTS " + world.TotalShots + "   HITS " + world.TotalHits, small);
            if (final)
            {
                GUI.Label(U(130f, 246f, 380f, 14f, s), "ALL STAGES UNLOCKED   -   BEST TIMES SAVED", small);
            }

            bool previous = GUI.enabled;
            GUI.enabled = Root.ResultsDelay <= 0f;
            string next = final
                ? "ROLL CREDITS"
                : (Root.LevelIndex == 2 ? "CONTINUE TO STAGE 3" : "CONTINUE TO STAGE 2");
            if (GUI.Button(U(130f, 202f, 380f, 34f, s), next, button))
            {
                Root.ConfirmResults();
            }

            GUI.enabled = previous;

            GUI.Label(U(130f, 264f, 380f, 16f, s),
                Root.ResultsDelay > 0f ? "..." : "ENTER / SPACE / PAD A", small);

            GUI.depth = 0;
        }

        /// <summary>
        /// Ending roll. The simulation stays frozen behind the panel; the text scrolls on the real
        /// clock and the last line is the only input the player needs.
        /// </summary>
        void DrawCredits()
        {
            GUI.depth = -5;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.03f, 0.02f, 0.02f, 0.88f));

            Rect panel = U(88f, 34f, 464f, 292f, s);
            PaperPanel(panel);

            GUI.Label(U(108f, 44f, 424f, 28f, s), "M5   RUN AND GUN", title);
            GUI.Label(U(108f, 72f, 424f, 16f, s), "THE END", body);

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
                "PARAMOUNT / BACKSTAGE / No. 76",
                "",
                "M1-M5   ONE BAD NIGHT IN SHANGHAI",
                "ALL THREE STAGES UNLOCKED",
                "BEST TIMES SAVED"
            };

            float scroll = Mathf.Max(0f, Root.CreditsTime - 1.1f) * 13f;
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 108f + i * 15f - scroll;
                if (y < 96f || y > 288f)
                {
                    continue;
                }

                bool header = lines[i].Length > 0 && (lines[i] == "CAST" || lines[i] == "STAGES");
                GUI.Label(U(108f, y, 424f, 16f, s), lines[i], header ? body : small);
            }

            GUI.Label(U(108f, 300f, 424f, 16f, s), "ENTER / SPACE / PAD A   -   BACK TO MENU", small);

            GUI.depth = 0;
        }

        void DrawHelp()
        {
            Rect panel = U(ArtSpec.SafeEdge, ArtSpec.CanvasH - ArtSpec.SafeEdge - 50f, 330f, 50f, s);
            PaperPanel(panel);

            float x = ArtSpec.SafeEdge + 8f;
            float y = ArtSpec.CanvasH - ArtSpec.SafeEdge - 44f;
            GUI.Label(U(x, y, 320f, 14f, s), "P1  A/D run  SPACE jump x2  SHIFT dash  CTRL roll  ESC pause", small);
            GUI.Label(U(x, y + 13f, 320f, 14f, s), "    1/2/3 weapon  R reload  G molotov  MOUSE aim/fire", small);
            GUI.Label(U(x, y + 26f, 320f, 14f, s), "P2  F2 join  ARROWS aim  ENTER fire  NUMPAD 1-3 / . / 0", small);
        }

        void DrawFoldedHint()
        {
            Rect panel = U(ArtSpec.SafeEdge, ArtSpec.CanvasH - ArtSpec.SafeEdge - 26f, 96f, 24f, s);
            PaperPanel(panel);
            GUI.Label(U(ArtSpec.SafeEdge + 8f, ArtSpec.CanvasH - ArtSpec.SafeEdge - 22f, 90f, 18f, s), "F1  help", small);
        }
    }
}
