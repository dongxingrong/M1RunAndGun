using System.Collections.Generic;
using UnityEngine;
using M0.Art;
using M0.Sim;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace M0.Game
{
    /// <summary>
    /// M10 settings page, shared by the boot menu and the pause overlay. Three tabs: audio gains,
    /// display mode / resolution and the key binding list. Every change is written to PlayerPrefs
    /// at once (AudioDirector polls the gains, Screen.SetResolution applies display), so there is
    /// no apply button. Mouse, arrow keys and the d-pad all drive the same rows.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        public GameRoot Root;
        public bool Open { get; private set; }

        enum Tab
        {
            Audio = 0,
            Display = 1,
            Keys = 2
        }

        const float Step = 0.05f;

        Tab tab = Tab.Audio;
        int row;
        float s = -1f;
        bool fontOn;

        GUIStyle title;
        GUIStyle body;
        GUIStyle small;
        GUIStyle button;
        GUIStyle buttonPrimary;
        GUIStyle rowLabel;
        GUIStyle right;

#if ENABLE_INPUT_SYSTEM
        BindingProfile profile = BindingProfile.Keyboard;
        RebindEntry pending;
        float pendingDelay;
#endif

        public void Toggle()
        {
            if (Open)
            {
                Close();
            }
            else
            {
                OpenPanel();
            }
        }

        public void OpenPanel()
        {
            Open = true;
            tab = Tab.Audio;
            row = 0;
#if ENABLE_INPUT_SYSTEM
            InputBindings.Ensure();
#endif
        }

        public void Close()
        {
            Open = false;
#if ENABLE_INPUT_SYSTEM
            pending = null;
            if (InputBindings.Rebinding)
            {
                InputBindings.CancelRebind();
            }
#endif
        }

        void Update()
        {
            if (!Open)
            {
                return;
            }

#if ENABLE_INPUT_SYSTEM
            if (pending != null && !InputBindings.Rebinding)
            {
                // One short beat so the click that opened the row is not captured as the binding.
                pendingDelay -= Time.unscaledDeltaTime;
                if (pendingDelay <= 0f)
                {
                    RebindEntry entry = pending;
                    pending = null;
                    InputBindings.StartRebind(entry);
                }
            }

            if (InputBindings.Rebinding)
            {
                return;
            }
#endif

            if (InputRouter.BackKeyPressed())
            {
                Close();
                return;
            }

            int move = InputRouter.MenuAxisPressed();
            if (move != 0)
            {
                MoveRow(move);
            }

            int change = InputRouter.ValueAxisPressed();
            if (change != 0)
            {
                Adjust(change);
            }

            if (InputRouter.ConfirmKeyPressed())
            {
                Activate();
            }
        }

        int RowCount
        {
            get
            {
                switch (tab)
                {
                    case Tab.Display:
                        return 2;
                    case Tab.Keys:
#if ENABLE_INPUT_SYSTEM
                        return EntryCount(profile);
#else
                        return 0;
#endif
                    default:
                        return 3;
                }
            }
        }

        void MoveRow(int delta)
        {
            int count = Mathf.Max(1, RowCount);
            row = (row + delta + count) % count;
        }

        void Adjust(int direction)
        {
            switch (tab)
            {
                case Tab.Audio:
                    if (row == 0)
                    {
                        GameSettings.Master = GameSettings.Master + direction * Step;
                    }
                    else if (row == 1)
                    {
                        GameSettings.Music = GameSettings.Music + direction * Step;
                    }
                    else
                    {
                        GameSettings.Sfx = GameSettings.Sfx + direction * Step;
                    }

                    break;
                case Tab.Display:
                    if (row == 0)
                    {
                        SetFullscreen(!GameSettings.Fullscreen);
                    }
                    else
                    {
                        CycleResolution(direction);
                    }

                    break;
            }
        }

        void Activate()
        {
            switch (tab)
            {
                case Tab.Audio:
                    Adjust(1);
                    break;
                case Tab.Display:
                    if (row == 0)
                    {
                        SetFullscreen(!GameSettings.Fullscreen);
                    }
                    else
                    {
                        CycleResolution(1);
                    }

                    break;
                case Tab.Keys:
#if ENABLE_INPUT_SYSTEM
                    RebindEntry entry = EntryAt(profile, row);
                    if (entry != null && !InputBindings.Rebinding)
                    {
                        pending = entry;
                        pendingDelay = 0.12f;
                    }
#endif
                    break;
            }
        }

        static void SetFullscreen(bool value)
        {
            GameSettings.Fullscreen = value;
            GameSettings.ApplyDisplay();
        }

        static void CycleResolution(int direction)
        {
            int next = GameSettings.ResolutionIndex + direction;
            if (next < 0)
            {
                next = GameSettings.ResolutionCount - 1;
            }
            else if (next >= GameSettings.ResolutionCount)
            {
                next = 0;
            }

            GameSettings.ResolutionIndex = next;
            GameSettings.ApplyDisplay();
        }

#if ENABLE_INPUT_SYSTEM
        static int EntryCount(BindingProfile target)
        {
            int count = 0;
            List<RebindEntry> entries = InputBindings.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Profile == target)
                {
                    count++;
                }
            }

            return count;
        }

        static RebindEntry EntryAt(BindingProfile target, int index)
        {
            int seen = 0;
            List<RebindEntry> entries = InputBindings.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Profile != target)
                {
                    continue;
                }

                if (seen == index)
                {
                    return entries[i];
                }

                seen++;
            }

            return null;
        }
#endif

        // ---- drawing ---------------------------------------------------------

        public void Draw(float scale)
        {
            if (!Open)
            {
                return;
            }

            if (title == null || Mathf.Abs(scale - s) > 0.001f || fontOn != UiFont.Available)
            {
                s = scale;
                BuildStyles();
            }

            GUI.depth = -20;
            UiSkin.Veil(0.45f);
            UiSkin.Plate(U(56f, 26f, 528f, 308f, s), s);

            GUI.Label(U(76f, 34f, 280f, 28f, s), "SETTINGS", title);
            GUI.Label(U(76f, 61f, 320f, 14f, s), "M11   AUDIO / DISPLAY / KEYS", small);

            if (UiSkin.Button(U(456f, 34f, 108f, 26f, s), "CLOSE", button, s,
                    UiSkin.ButtonKind.Idle))
            {
                Close();
            }

            UiSkin.Rule(U(76f, 86f, 488f, 2f, s), s);

            DrawTab(U(76f, 92f, 118f, 24f, s), Tab.Audio, "AUDIO");
            DrawTab(U(202f, 92f, 118f, 24f, s), Tab.Display, "DISPLAY");
            DrawTab(U(328f, 92f, 118f, 24f, s), Tab.Keys, "KEYS");

            switch (tab)
            {
                case Tab.Display:
                    DrawDisplay();
                    break;
                case Tab.Keys:
                    DrawKeys();
                    break;
                default:
                    DrawAudio();
                    break;
            }

            string hint;
#if ENABLE_INPUT_SYSTEM
            hint = InputBindings.Rebinding || pending != null
                ? "PRESS A KEY / BUTTON   -   ESC CANCELS"
                : "ESC BACK   UP / DOWN ROW   LEFT / RIGHT ADJUST   ENTER ACTIVATE";
#else
            hint = "ESC BACK   MOUSE ONLY (REBINDING NEEDS THE NEW INPUT SYSTEM)";
#endif
            GUI.Label(U(76f, 308f, 470f, 16f, s), hint, small);
            GUI.color = Color.white;
        }

        void DrawTab(Rect rect, Tab target, string label)
        {
            bool selected = tab == target;
            if (UiSkin.Button(rect, label, selected ? buttonPrimary : button, s,
                    selected ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
            {
                tab = target;
                row = 0;
            }
        }

        void DrawAudio()
        {
            AudioRow(0, "MASTER", GameSettings.MasterPercent);
            AudioRow(1, "MUSIC", GameSettings.MusicPercent);
            AudioRow(2, "SFX", GameSettings.SfxPercent);

            GUI.Label(U(84f, 262f, 440f, 16f, s),
                "MASTER SCALES BOTH BUSES   -   CHANGE IS AUDIBLE AT ONCE", small);
            GUI.Label(U(84f, 282f, 440f, 16f, s), "DEFAULTS   80 / 70 / 90", small);
        }

        void AudioRow(int index, string label, int percent)
        {
            float y = 134f + index * 42f;
            Highlight(U(76f, y + 2f, 3f, 22f, s), index == row);

            GUI.Label(U(90f, y, 150f, 26f, s), label, body);

            if (UiSkin.Button(U(244f, y + 1f, 28f, 24f, s), "-", button, s, UiSkin.ButtonKind.Idle))
            {
                row = index;
                Adjust(-1);
            }

            float ratio = percent / 100f;
            if (index == 1)
            {
                UiSkin.Bar(U(280f, y + 6f, 180f, 13f, s), ratio, "jade", s);
            }
            else if (index == 2)
            {
                UiSkin.Bar(U(280f, y + 6f, 180f, 13f, s), ratio, "gold", s);
            }
            else
            {
                UiSkin.Bar(U(280f, y + 6f, 180f, 13f, s), ratio, "hp", s);
            }

            if (UiSkin.Button(U(468f, y + 1f, 28f, 24f, s), "+", button, s, UiSkin.ButtonKind.Idle))
            {
                row = index;
                Adjust(1);
            }

            GUI.Label(U(504f, y, 60f, 26f, s), percent + "%", right);
        }

        void DrawDisplay()
        {
            Highlight(U(76f, 136f, 3f, 22f, s), row == 0);
            GUI.Label(U(90f, 134f, 150f, 26f, s), "FULLSCREEN", body);
            if (UiSkin.Button(U(244f, 135f, 200f, 24f, s),
                    GameSettings.Fullscreen ? "FULLSCREEN" : "WINDOWED", button, s,
                    GameSettings.Fullscreen ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
            {
                row = 0;
                SetFullscreen(!GameSettings.Fullscreen);
            }

            Highlight(U(76f, 178f, 3f, 22f, s), row == 1);
            GUI.Label(U(90f, 176f, 150f, 26f, s), "RESOLUTION", body);
            if (UiSkin.Button(U(244f, 177f, 28f, 24f, s), "<", button, s, UiSkin.ButtonKind.Idle))
            {
                row = 1;
                CycleResolution(-1);
            }

            GUI.Label(U(280f, 176f, 140f, 26f, s), GameSettings.ResolutionLabel, body);

            if (UiSkin.Button(U(428f, 177f, 28f, 24f, s), ">", button, s, UiSkin.ButtonKind.Idle))
            {
                row = 1;
                CycleResolution(1);
            }

            GUI.Label(U(84f, 218f, 440f, 16f, s),
                "APPLIED IMMEDIATELY THROUGH Screen.SetResolution", small);
            GUI.Label(U(84f, 238f, 440f, 16f, s),
                "CURRENT WINDOW   " + Screen.width + " x " + Screen.height
                + (Screen.fullScreenMode == FullScreenMode.Windowed ? "   WINDOWED" : "   FULLSCREEN"), small);

            if (UiSkin.Button(U(84f, 262f, 150f, 24f, s), "RESET DISPLAY", button, s,
                    UiSkin.ButtonKind.Idle))
            {
                GameSettings.ResetDisplay();
            }

            GUI.Label(U(84f, 292f, 440f, 16f, s), "1280 x 720 WINDOWED IS THE PROJECT DEFAULT", small);
        }

        void DrawKeys()
        {
#if ENABLE_INPUT_SYSTEM
            // The gamepad page is P2's bind list, so it is hidden while co-op is disabled.
            if (!SimConst.CoopEnabled && profile != BindingProfile.Keyboard)
            {
                profile = BindingProfile.Keyboard;
                row = 0;
            }

            bool keyboard = profile == BindingProfile.Keyboard;
            if (UiSkin.Button(U(84f, 128f, 118f, 22f, s), "KEYBOARD + MOUSE",
                    keyboard ? buttonPrimary : button, s,
                    keyboard ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
            {
                profile = BindingProfile.Keyboard;
                row = 0;
            }

            if (SimConst.CoopEnabled
                && UiSkin.Button(U(208f, 128f, 118f, 22f, s), "GAMEPAD",
                    keyboard ? button : buttonPrimary, s,
                    keyboard ? UiSkin.ButtonKind.Idle : UiSkin.ButtonKind.Primary))
            {
                profile = BindingProfile.Gamepad;
                row = 0;
            }

            float resetX = SimConst.CoopEnabled ? 336f : 208f;
            if (UiSkin.Button(U(resetX, 128f, 140f, 22f, s), "RESET BINDS", button, s,
                    UiSkin.ButtonKind.Idle) && !InputBindings.Rebinding)
            {
                InputBindings.ResetOverrides();
            }

            int visible = 0;
            int selected = row;
            List<RebindEntry> entries = InputBindings.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                RebindEntry entry = entries[i];
                if (entry.Profile != profile)
                {
                    continue;
                }

                int column = visible / 7;
                int rowIndex = visible % 7;
                float x = 84f + column * 250f;
                float y = 160f + rowIndex * 20f;
                Highlight(U(x - 8f, y, 3f, 17f, s), visible == selected);

                GUI.Label(U(x, y + 1f, 96f, 17f, s), entry.Label, rowLabel);
                string value = InputBindings.Rebinding && visible == selected ? "..." : entry.Current;
                if (UiSkin.Button(U(x + 98f, y, 94f, 18f, s), value, button, s,
                        UiSkin.ButtonKind.Idle) && !InputBindings.Rebinding)
                {
                    row = visible;
                    pending = entry;
                    pendingDelay = 0.12f;
                }

                visible++;
            }
#else
            GUI.Label(U(84f, 132f, 440f, 16f, s), "REBINDING NEEDS THE NEW INPUT SYSTEM BACKEND", small);
            GUI.Label(U(84f, 152f, 440f, 16f, s),
                "PROJECT SETTINGS > PLAYER > ACTIVE INPUT HANDLING", small);
#endif
        }

        void Highlight(Rect rect, bool on)
        {
            if (!on)
            {
                return;
            }

            Color previous = GUI.color;
            GUI.color = ArtSpec.Crimson;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        static Rect U(float x, float y, float w, float h, float s)
        {
            return new Rect(x * s, y * s, w * s, h * s);
        }

        void BuildStyles()
        {
            title = new GUIStyle(GUI.skin.label);
            title.fontSize = Mathf.RoundToInt(18f * s);
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = ArtSpec.Ink;

            body = new GUIStyle(title);
            body.fontSize = Mathf.RoundToInt(10f * s);
            body.fontStyle = FontStyle.Normal;

            small = new GUIStyle(body);
            small.fontSize = Mathf.RoundToInt(9f * s);
            small.normal.textColor = ArtSpec.Ink2;

            right = new GUIStyle(body);
            right.alignment = TextAnchor.MiddleRight;

            button = new GUIStyle(body);
            button.fontSize = Mathf.RoundToInt(10f * s);
            button.fontStyle = FontStyle.Bold;
            button.alignment = TextAnchor.MiddleCenter;
            button.normal.textColor = ArtSpec.Ink;
            button.hover.textColor = ArtSpec.Ink;
            button.active.textColor = ArtSpec.WhiteHot;

            buttonPrimary = new GUIStyle(button);
            buttonPrimary.normal.textColor = ArtSpec.Paper;
            buttonPrimary.hover.textColor = ArtSpec.WhiteHot;
            buttonPrimary.active.textColor = ArtSpec.WhiteHot;

            rowLabel = new GUIStyle(small);
            rowLabel.alignment = TextAnchor.MiddleLeft;

            fontOn = UiFont.Apply(title);
            UiFont.Apply(body);
            UiFont.Apply(small);
            UiFont.Apply(button);
            UiFont.Apply(buttonPrimary);
            UiFont.Apply(rowLabel);
            UiFont.Apply(right);
        }
    }
}
