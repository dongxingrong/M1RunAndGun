using System.Collections.Generic;
using UnityEngine;
using M0.Art;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace M0.Game
{
    /// <summary>
    /// Pause overlay. GameRoot stops feeding the fixed 60 Hz simulation while Paused is true, so the
    /// world freezes exactly where it was. The binding list edits the Input System maps at runtime
    /// and writes their overrides to PlayerPrefs.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public bool Paused { get; private set; }

        GUIStyle title;
        GUIStyle body;
        GUIStyle small;
        GUIStyle button;
        GUIStyle row;
        float s = -1f;
        Texture2D white;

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

            if (white == null)
            {
                white = Texture2D.whiteTexture;
            }

            float scale = Screen.height / ArtSpec.CanvasH;
            if (title == null || Mathf.Abs(scale - s) > 0.001f)
            {
                s = scale;
                BuildStyles();
            }

            GUI.depth = -10;
            Color previous = GUI.color;
            GUI.color = new Color(0.03f, 0.02f, 0.02f, 0.72f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = previous;

            Rect panel = U(126f, 24f, 388f, 312f, s);
            PaperPanel(panel);

            GUI.Label(U(142f, 32f, 300f, 24f, s), "PAUSED", title);
            GUI.Label(U(142f, 56f, 356f, 14f, s), "SIMULATION FROZEN  -  ESC / START RESUMES", small);

            if (GUI.Button(U(142f, 76f, 150f, 22f, s), "RESUME", button))
            {
                SetPaused(false);
            }

#if ENABLE_INPUT_SYSTEM
            if (GUI.Button(U(300f, 76f, 150f, 22f, s), "RESET BINDS", button) && !InputBindings.Rebinding)
            {
                InputBindings.ResetOverrides();
            }

            if (GUI.Button(U(142f, 104f, 150f, 20f, s), "KEYBOARD + MOUSE",
                    tab == BindingProfile.Keyboard ? button : row))
            {
                tab = BindingProfile.Keyboard;
            }

            if (GUI.Button(U(300f, 104f, 150f, 20f, s), "GAMEPAD",
                    tab == BindingProfile.Gamepad ? button : row))
            {
                tab = BindingProfile.Gamepad;
            }

            float y0 = 130f;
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
                float x = 138f + column * 178f;
                float y = y0 + rowIndex * 19f;

                GUI.Label(U(x, y + 2f, 80f, 16f, s), entry.Label, small);
                string value = InputBindings.Rebinding ? "..." : entry.Current;
                if (!InputBindings.Rebinding && GUI.Button(U(x + 80f, y, 94f, 17f, s), value, row))
                {
                    pending = entry;
                    pendingDelay = 0.12f;
                }

                visible++;
            }

            if (InputBindings.Rebinding || pending != null)
            {
                GUI.Label(U(142f, 296f, 356f, 16f, s),
                    "PRESS A KEY / BUTTON  -  ESC CANCELS", body);
            }
#else
            GUI.Label(U(142f, 108f, 356f, 16f, s), "REBINDING NEEDS THE NEW INPUT SYSTEM BACKEND", small);
            GUI.Label(U(142f, 128f, 356f, 16f, s), "PROJECT SETTINGS > PLAYER > ACTIVE INPUT HANDLING", small);
#endif

            GUI.Label(U(142f, 322f, 356f, 14f, s), "F3 ART QUALITY   F1 HELP   F2 JOIN", small);
            GUI.color = Color.white;
        }

        static Rect U(float x, float y, float w, float h, float s)
        {
            return new Rect(x * s, y * s, w * s, h * s);
        }

        void BuildStyles()
        {
            title = new GUIStyle(GUI.skin.label);
            title.fontSize = Mathf.RoundToInt(20f * s);
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = ArtSpec.Ink;

            body = new GUIStyle(title);
            body.fontSize = Mathf.RoundToInt(11f * s);
            body.fontStyle = FontStyle.Normal;

            small = new GUIStyle(body);
            small.fontSize = Mathf.RoundToInt(9f * s);
            small.normal.textColor = ArtSpec.Ink2;

            button = new GUIStyle(GUI.skin.button);
            button.fontSize = Mathf.RoundToInt(9.5f * s);
            button.fontStyle = FontStyle.Bold;
            button.normal.textColor = ArtSpec.Paper;
            button.hover.textColor = ArtSpec.WhiteHot;
            button.active.textColor = ArtSpec.Ink;
            button.normal.background = SolidTexture(ArtSpec.Ink);
            button.hover.background = SolidTexture(ArtSpec.Ink2);
            button.active.background = SolidTexture(ArtSpec.Crimson);

            row = new GUIStyle(button);
            row.fontStyle = FontStyle.Normal;
            row.normal.textColor = ArtSpec.Ink;
            row.hover.textColor = ArtSpec.Crimson;
            row.normal.background = SolidTexture(ArtSpec.Paper2);
            row.hover.background = SolidTexture(ArtSpec.Paper);
            row.active.background = SolidTexture(ArtSpec.Gold);
        }

        static Texture2D SolidTexture(Color color)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.SetPixels(new[] { color, color, color, color });
            texture.Apply();
            return texture;
        }

        void PaperPanel(Rect rect)
        {
            Color previous = GUI.color;
            float ink = ArtSpec.LineOuter * s;
            GUI.color = new Color(ArtSpec.Ink.r, ArtSpec.Ink.g, ArtSpec.Ink.b, 0.5f);
            GUI.DrawTexture(new Rect(rect.x + 5f * s, rect.y + 5f * s, rect.width, rect.height), white);
            GUI.color = ArtSpec.Paper;
            GUI.DrawTexture(rect, white);
            GUI.color = ArtSpec.Ink;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, ink), white);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - ink, rect.width, ink), white);
            GUI.DrawTexture(new Rect(rect.x, rect.y, ink, rect.height), white);
            GUI.DrawTexture(new Rect(rect.xMax - ink, rect.y, ink, rect.height), white);
            GUI.color = previous;
        }
    }
}
