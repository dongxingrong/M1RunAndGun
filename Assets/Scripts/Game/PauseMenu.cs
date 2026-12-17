using UnityEngine;
using M0.Art;

namespace M0.Game
{
    /// <summary>
    /// Pause overlay, M9 paper skin. GameRoot stops feeding the fixed 60 Hz simulation while
    /// Paused is true, so the world freezes exactly where it was. M10 moves the binding editor and
    /// the new audio / display options into SettingsPanel, which both this overlay and the boot
    /// menu open; audio is faded by AudioDirector instead of pausing the AudioListener.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public bool Paused { get; private set; }
        public GameRoot Root;
        public SettingsPanel Settings;

        GUIStyle title;
        GUIStyle body;
        GUIStyle small;
        GUIStyle button;
        GUIStyle buttonPrimary;
        float s = -1f;
        bool fontOn;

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
            if (!value && Settings != null)
            {
                Settings.Close();
            }
        }

        void OnGUI()
        {
            if (!Paused)
            {
                return;
            }

            float scale = Screen.height / ArtSpec.CanvasH;
            if (title == null || Mathf.Abs(scale - s) > 0.001f || fontOn != UiFont.Available)
            {
                s = scale;
                BuildStyles();
            }

            GUI.depth = -10;

            if (Settings != null && Settings.Open)
            {
                Settings.Draw(scale);
                GUI.color = Color.white;
                return;
            }

            UiSkin.Veil(0.74f);

            Rect panel = U(96f, 60f, 448f, 216f, s);
            UiSkin.Plate(panel, s);

            GUI.Label(U(114f, 70f, 300f, 30f, s), "PAUSED", title);
            GUI.Label(U(114f, 98f, 400f, 16f, s), "SIMULATION FROZEN   -   ESC / START RESUMES", small);
            UiSkin.Rule(U(114f, 116f, 412f, 2f, s), s);

            if (UiSkin.Button(U(114f, 126f, 122f, 26f, s), "RESUME", buttonPrimary, s,
                    UiSkin.ButtonKind.Primary))
            {
                SetPaused(false);
            }

            if (UiSkin.Button(U(244f, 126f, 132f, 26f, s), "RESTART STAGE", button, s,
                    UiSkin.ButtonKind.Idle) && Root != null)
            {
                Root.RestartStage();
            }

            if (UiSkin.Button(U(384f, 126f, 148f, 26f, s), "QUIT TO TITLE", button, s,
                    UiSkin.ButtonKind.Idle) && Root != null)
            {
                Root.EnterMenu();
            }

            if (UiSkin.Button(U(114f, 164f, 170f, 26f, s), "SETTINGS", button, s,
                    UiSkin.ButtonKind.Idle) && Settings != null)
            {
                Settings.OpenPanel();
            }

            GUI.Label(U(114f, 200f, 416f, 16f, s), "AUDIO / DISPLAY / KEY REBINDING", small);
            // M13: the join hint only belongs on the footer while co-op is actually available.
            GUI.Label(U(114f, 218f, 416f, 16f, s),
                M0.Sim.SimConst.CoopEnabled
                    ? "F3 ART QUALITY    F1 HELP+PERF    F2 JOIN"
                    : "F3 ART QUALITY    F1 HELP+PERF", small);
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

            fontOn = UiFont.Apply(title);
            UiFont.Apply(body);
            UiFont.Apply(small);
            UiFont.Apply(button);
            UiFont.Apply(buttonPrimary);
        }
    }
}
