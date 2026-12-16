using System.Collections.Generic;
using UnityEngine;
using M0.Art;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace M0.Game
{
    /// <summary>
    /// Pause overlay, M9 paper skin. GameRoot stops feeding the fixed 60 Hz simulation while
    /// Paused is true, so the world freezes exactly where it was. The panel keeps the M3 binding
    /// editor: rows write their overrides to PlayerPrefs, and M9 adds restart / quit to title.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public bool Paused { get; private set; }
        public GameRoot Root;

        GUIStyle title;
        GUIStyle body;
        GUIStyle small;
        GUIStyle button;
        GUIStyle buttonPrimary;
        GUIStyle rowLabel;
        float s = -1f;

#if ENABLE_INPUT_SYSTEM
        BindingProfile tab = BindingProfile.Keyboard;
        RebindEntry pending;
        float pendingDelay;
#endif

        public void Toggle()
        {
            SetPaused(!Paused);
        }

        public void SetPaused(bool value)
        {
            if (Paused == value)
            {
                return;
            }

            Paused = value;
            AudioListener.pause = value;
            if (!value)
            {
#if ENABLE_INPUT_SYSTEM
                pending = null;
                pendingDelay = 0f;
                if (InputBindings.Rebinding)
                {
                    InputBindings.CancelRebind();
                }
#endif
            }
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (Paused && pending != null && !InputBindings.Rebinding)
            {
                // Wait one short beat so the mouse click that opened the row is not captured as
                // the new binding.
                pendingDelay -= Time.deltaTime;
                if (pendingDelay <= 0f)
                {
                    RebindEntry entry = pending;
                    pending = null;
                    InputBindings.StartRebind(entry);
                }
            }
#endif
        }

        void OnGUI()
        {
            if (!Paused)
            {
                return;
            }

            float scale = Screen.height / ArtSpec.CanvasH;
            if (title == null || Mathf.Abs(scale - s) > 0.001f)
            {
                s = scale;
                BuildStyles();
            }

            GUI.depth = -10;
            UiSkin.Veil(0.74f);

            Rect panel = U(96f, 16f, 448f, 328f, s);
            UiSkin.Plate(panel, s);

            GUI.Label(U(114f, 22f, 300f, 30f, s), "PAUSED", title);
            GUI.Label(U(114f, 50f, 400f, 16f, s), "SIMULATION FROZEN   -   ESC / START RESUMES", small);
            UiSkin.Rule(U(114f, 66f, 412f, 2f, s), s);

            if (UiSkin.Button(U(114f, 74f, 122f, 24f, s), "RESUME", buttonPrimary, s,
                    UiSkin.ButtonKind.Primary))
            {
                SetPaused(false);
            }

            if (UiSkin.Button(U(244f, 74f, 132f, 24f, s), "RESTART STAGE", button, s,
                    UiSkin.ButtonKind.Idle) && Root != null)
            {
                Root.RestartStage();
            }

            if (UiSkin.Button(U(384f, 74f, 142f, 24f, s), "QUIT TO TITLE", button, s,
                    UiSkin.ButtonKind.Idle) && Root != null)
            {
                Root.EnterMenu();
            }

#if ENABLE_INPUT_SYSTEM
            if (UiSkin.Button(U(114f, 106f, 150f, 20f, s), "KEYBOARD + MOUSE",
                    tab == BindingProfile.Keyboard ? buttonPrimary : button, s,
                    tab == BindingProfile.Keyboard ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
            {
                tab = BindingProfile.Keyboard;
            }

            if (UiSkin.Button(U(272f, 106f, 150f, 20f, s), "GAMEPAD",
                    tab == BindingProfile.Gamepad ? buttonPrimary : button, s,
                    tab == BindingProfile.Gamepad ? UiSkin.ButtonKind.Primary : UiSkin.ButtonKind.Idle))
            {
                tab = BindingProfile.Gamepad;
            }

            if (UiSkin.Button(U(430f, 106f, 96f, 20f, s), "RESET BINDS", button, s,
                    UiSkin.ButtonKind.Idle) && !InputBindings.Rebinding)
            {
                InputBindings.ResetOverrides();
            }

            int visible = 0;
            List<RebindEntry> entries = InputBindings.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                RebindEntry entry = entries[i];
                if (entry.Profile != tab)
                {
                    continue;
                }

                int column = visible / 7;
                int rowIndex = visible % 7;
                float x = 112f + column * 212f;
                float y = 136f + rowIndex * 23f;

                GUI.Label(U(x, y + 2f, 76f, 18f, s), entry.Label, rowLabel);
                string value = InputBindings.Rebinding ? "..." : entry.Current;
                if (UiSkin.Button(U(x + 78f, y, 96f, 19f, s), value, button, s,
                        UiSkin.ButtonKind.Idle) && !InputBindings.Rebinding)
                {
                    pending = entry;
                    pendingDelay = 0.12f;
                }

                visible++;
            }

            GUI.Label(U(112f, 300f, 416f, 16f, s),
                InputBindings.Rebinding || pending != null
                    ? "PRESS A KEY / BUTTON   -   ESC CANCELS"
                    : "CLICK A VALUE TO REBIND", small);
#else
            GUI.Label(U(114f, 110f, 416f, 16f, s), "REBINDING NEEDS THE NEW INPUT SYSTEM BACKEND", small);
            GUI.Label(U(114f, 130f, 416f, 16f, s), "PROJECT SETTINGS > PLAYER > ACTIVE INPUT HANDLING", small);
#endif

            UiSkin.Rule(U(112f, 318f, 416f, 2f, s), s);
            GUI.Label(U(112f, 324f, 416f, 16f, s), "F3 ART QUALITY   F1 HELP   F2 JOIN", small);
            GUI.color = Color.white;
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

            button = new GUIStyle(body);
            button.fontSize = Mathf.RoundToInt(10f * s);
            button.fontStyle = FontStyle.Bold;
            button.alignment = TextAnchor.MiddleLeft;
            button.padding = new RectOffset(Mathf.RoundToInt(12f * s), 0, 0, 0);
            button.normal.textColor = ArtSpec.Ink;
            button.hover.textColor = ArtSpec.Ink;
            button.active.textColor = ArtSpec.WhiteHot;

            buttonPrimary = new GUIStyle(button);
            buttonPrimary.normal.textColor = ArtSpec.Paper;
            buttonPrimary.hover.textColor = ArtSpec.WhiteHot;
            buttonPrimary.active.textColor = ArtSpec.WhiteHot;

            rowLabel = new GUIStyle(small);
            rowLabel.alignment = TextAnchor.MiddleLeft;

        }
    }
}
