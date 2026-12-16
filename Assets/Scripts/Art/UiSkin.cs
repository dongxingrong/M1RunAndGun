using System.Collections.Generic;
using UnityEngine;

namespace M0.Art
{
    /// <summary>
    /// Runtime IMGUI chrome for the M9 paper / month-card skin. Every plate, chip, bar frame and
    /// icon is loaded from Assets/Resources/Art/UI at PPU 4, so one design unit is four source
    /// pixels and the 9-slice borders keep their authored thickness at any window size.
    ///
    /// F3 cycles ArtQuality: Procedural skips every PNG and falls back to the old code-drawn
    /// panels, exactly like the sprite pipeline. Missing files fall back per element, so a partial
    /// UI folder still boots.
    /// </summary>
    public static class UiSkin
    {
        const string Dir = "Art/UI/";
        const string StoryDir = "Art/Story/";

        public enum ButtonKind
        {
            Idle = 0,
            Primary = 1,
            Locked = 2,
            Row = 3
        }

        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, bool> looked = new Dictionary<string, bool>();
        static readonly Dictionary<string, Texture2D> storyCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, bool> storyLooked = new Dictionary<string, bool>();
        static Texture2D white;

        /// <summary>9-slice borders in source pixels, mirrors Tools/gen_ui_art.py.</summary>
        static float BorderPx(string name)
        {
            switch (name)
            {
                case "ui_panel_paper":
                case "ui_panel_ink":
                case "ui_boss_frame":
                    return 20f;
                case "ui_btn_idle":
                case "ui_btn_hover":
                case "ui_btn_active":
                case "ui_btn_locked":
                case "ui_stamp_frame":
                    return 12f;
                default:
                    return 8f;
            }
        }

        public static bool Active
        {
            get { return ArtLibrary.Quality != ArtQuality.Procedural; }
        }

        public static Texture2D Tex(string name)
        {
            if (!Active)
            {
                return null;
            }

            return Load(cache, looked, Dir, name);
        }

        static Texture2D Load(Dictionary<string, Texture2D> store, Dictionary<string, bool> probed,
            string dir, string name)
        {
            Texture2D texture;
            if (store.TryGetValue(name, out texture))
            {
                return texture;
            }

            bool done;
            if (probed.TryGetValue(name, out done) && done)
            {
                return null;
            }

            probed[name] = true;
            texture = Resources.Load<Texture2D>(dir + name);
            if (texture == null)
            {
                Sprite sprite = Resources.Load<Sprite>(dir + name);
                if (sprite != null)
                {
                    texture = sprite.texture;
                }
            }

            if (texture != null)
            {
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
            }

            store[name] = texture;
            return texture;
        }

        public static bool Has(string name)
        {
            return Tex(name) != null;
        }

        static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = Texture2D.whiteTexture;
                }

                return white;
            }
        }

        static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, White);
            GUI.color = previous;
        }

        /// <summary>One source rectangle (top-left origin, normalised) into a screen rectangle.</summary>
        static void Blit(Rect dst, Texture2D texture, float u0, float v0, float u1, float v1, Color tint)
        {
            if (dst.width <= 0f || dst.height <= 0f)
            {
                return;
            }

            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(dst, texture, new Rect(u0, 1f - v1, u1 - u0, v1 - v0));
            GUI.color = previous;
        }

        /// <summary>Full texture into a rectangle, letterboxed to keep the source aspect.</summary>
        public static void Image(Rect rect, string name, Color tint)
        {
            Texture2D texture = Tex(name);
            if (texture == null)
            {
                return;
            }

            float srcAspect = texture.width / (float)texture.height;
            float dstAspect = rect.width / Mathf.Max(1f, rect.height);
            Rect dst = rect;
            if (dstAspect > srcAspect)
            {
                float w = rect.height * srcAspect;
                dst = new Rect(rect.x + (rect.width - w) * 0.5f, rect.y, w, rect.height);
            }
            else if (dstAspect < srcAspect)
            {
                float h = rect.width / srcAspect;
                dst = new Rect(rect.x, rect.y + (rect.height - h) * 0.5f, rect.width, h);
            }

            Blit(dst, texture, 0f, 0f, 1f, 1f, tint);
        }

        /// <summary>Stretch without preserving aspect (bars, fills).</summary>
        public static void Stretch(Rect rect, string name, Color tint)
        {
            Texture2D texture = Tex(name);
            if (texture != null)
            {
                Blit(rect, texture, 0f, 0f, 1f, 1f, tint);
            }
        }

        /// <summary>
        /// 9-slice draw. The border keeps its authored size (borderPx / PPU design units), which is
        /// what stops a 96 px plate from growing fat corners on a 480 u panel.
        /// </summary>
        public static void Slice(Rect rect, string name, float s, Color tint)
        {
            Texture2D texture = Tex(name);
            if (texture == null)
            {
                return;
            }

            float border = BorderPx(name) / ArtSpec.PPU * s;
            float u = BorderPx(name) / texture.width;
            float v = BorderPx(name) / texture.height;
            float maxU = 1f - u;
            float maxV = 1f - v;

            if (rect.width < border * 2f || rect.height < border * 2f)
            {
                Blit(rect, texture, 0f, 0f, 1f, 1f, tint);
                return;
            }

            float x0 = rect.x;
            float y0 = rect.y;
            float x1 = rect.xMax;
            float y1 = rect.yMax;
            float xa = x0 + border;
            float xb = x1 - border;
            float ya = y0 + border;
            float yb = y1 - border;

            Blit(new Rect(x0, y0, border, border), texture, 0f, 0f, u, v, tint);
            Blit(new Rect(xb, y0, border, border), texture, maxU, 0f, 1f, v, tint);
            Blit(new Rect(x0, yb, border, border), texture, 0f, maxV, u, 1f, tint);
            Blit(new Rect(xb, yb, border, border), texture, maxU, maxV, 1f, 1f, tint);

            Blit(new Rect(xa, y0, xb - xa, border), texture, u, 0f, maxU, v, tint);
            Blit(new Rect(xa, yb, xb - xa, border), texture, u, maxV, maxU, 1f, tint);
            Blit(new Rect(x0, ya, border, yb - ya), texture, 0f, v, u, maxV, tint);
            Blit(new Rect(xb, ya, border, yb - ya), texture, maxU, v, 1f, maxV, tint);

            Blit(new Rect(xa, ya, xb - xa, yb - ya), texture, u, v, maxU, maxV, tint);
        }

        /// <summary>
        /// Paper plate. Keeps the authored 2.4 u ink contour and a hard 4 u offset shadow; the
        /// procedural branch is the M5 panel, so the log still reads without any PNG.
        /// </summary>
        public static void Plate(Rect rect, float s, bool dark = false, bool shadow = true)
        {
            if (shadow)
            {
                Fill(new Rect(rect.x + 4f * s, rect.y + 4f * s, rect.width, rect.height),
                    new Color(ArtSpec.Ink.r, ArtSpec.Ink.g, ArtSpec.Ink.b, 0.45f));
            }

            string name = dark ? "ui_panel_ink" : "ui_panel_paper";
            if (Has(name))
            {
                Slice(rect, name, s, Color.white);
                return;
            }

            Fill(rect, dark ? ArtSpec.Ink2 : ArtSpec.Paper);
            float ink = ArtSpec.LineOuter * s;
            Color line = dark ? ArtSpec.Brass : ArtSpec.Ink;
            Fill(new Rect(rect.x, rect.y, rect.width, ink), line);
            Fill(new Rect(rect.x, rect.yMax - ink, rect.width, ink), line);
            Fill(new Rect(rect.x, rect.y, ink, rect.height), line);
            Fill(new Rect(rect.xMax - ink, rect.y, ink, rect.height), line);
            if (!dark)
            {
                Fill(new Rect(rect.x + ink * 1.4f, rect.y + ink * 1.4f, rect.width - ink * 2.8f, 1f * s),
                    ArtSpec.Paper2);
            }
        }

        /// <summary>Hairline rule; brass on paper, paper-2 on ink.</summary>
        public static void Rule(Rect rect, float s, bool dark = false)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, 1.5f * s), dark ? ArtSpec.Paper2 : ArtSpec.Brass);
        }

        /// <summary>Icon from Art/UI. Returns false when the PNG is absent (callers keep the label).</summary>
        public static bool Icon(Rect rect, string name, Color tint)
        {
            Texture2D texture = Tex(name);
            if (texture == null)
            {
                return false;
            }

            Blit(rect, texture, 0f, 0f, 1f, 1f, tint);
            return true;
        }

        /// <summary>Bar trough plus fill. fill = hp / gold / jade.</summary>
        public static void Bar(Rect rect, float ratio, string fill, float s)
        {
            if (Has("ui_bar_frame"))
            {
                Slice(rect, "ui_bar_frame", s, Color.white);
            }
            else
            {
                Fill(rect, ArtSpec.Ink);
                Fill(new Rect(rect.x + 1.5f * s, rect.y + 1.5f * s,
                    rect.width - 3f * s, rect.height - 3f * s), ArtSpec.Paper2);
            }

            float inset = 1.75f * s;
            Rect inner = new Rect(rect.x + inset, rect.y + inset,
                rect.width - inset * 2f, rect.height - inset * 2f);
            float clamped = Mathf.Clamp01(ratio);
            if (clamped <= 0.001f)
            {
                return;
            }

            Rect bar = new Rect(inner.x, inner.y, inner.width * clamped, inner.height);
            string name = fill == "gold"
                ? "ui_bar_fill_gold"
                : (fill == "jade" ? "ui_bar_fill_jade" : "ui_bar_fill_hp");
            if (Has(name))
            {
                Stretch(bar, name, Color.white);
            }
            else
            {
                Color color = fill == "gold" ? ArtSpec.Gold : (fill == "jade" ? ArtSpec.Jade : ArtSpec.Crimson);
                Fill(bar, color);
            }
        }

        /// <summary>Weapon chip: paper, crimson when it is the live slot, ink hatch when locked.</summary>
        public static void Slot(Rect rect, bool active, float s)
        {
            string name = active ? "ui_slot_active" : "ui_slot_frame";
            if (Has(name))
            {
                Slice(rect, name, s, Color.white);
                return;
            }

            Fill(rect, active ? ArtSpec.Crimson : ArtSpec.Paper);
            float ink = 1.5f * s;
            Fill(new Rect(rect.x, rect.y, rect.width, ink), ArtSpec.Ink);
            Fill(new Rect(rect.x, rect.yMax - ink, rect.width, ink), ArtSpec.Ink);
            Fill(new Rect(rect.x, rect.y, ink, rect.height), ArtSpec.Ink);
            Fill(new Rect(rect.xMax - ink, rect.y, ink, rect.height), ArtSpec.Ink);
        }

        /// <summary>
        /// Flat button: the skin paints the plate, IMGUI only handles input and text. Locked and
        /// primary keep distinct art so the menu hierarchy reads at a glance.
        /// </summary>
        public static bool Button(Rect rect, string label, GUIStyle style, float s, ButtonKind kind)
        {
            bool hot = kind != ButtonKind.Locked
                       && Event.current != null
                       && rect.Contains(Event.current.mousePosition);
            string name;
            switch (kind)
            {
                case ButtonKind.Primary:
                    name = "ui_btn_active";
                    break;
                case ButtonKind.Locked:
                    name = "ui_btn_locked";
                    break;
                default:
                    name = hot ? "ui_btn_hover" : "ui_btn_idle";
                    break;
            }

            if (Has(name))
            {
                Slice(rect, name, s, Color.white);
            }
            else
            {
                Fill(rect, kind == ButtonKind.Locked
                    ? ArtSpec.Paper2
                    : (kind == ButtonKind.Primary ? ArtSpec.Crimson : (hot ? ArtSpec.Gold : ArtSpec.Ink)));
                if (kind == ButtonKind.Idle || kind == ButtonKind.Row)
                {
                    Fill(rect, ArtSpec.Ink);
                    Fill(new Rect(rect.x + 1.5f * s, rect.y + 1.5f * s,
                        rect.width - 3f * s, rect.height - 3f * s),
                        hot ? ArtSpec.Gold : ArtSpec.Paper);
                }
            }

            return GUI.Button(rect, label, style);
        }

        /// <summary>Logo lock-up; false means the caller should draw its text title instead.</summary>
        public static bool Logo(Rect rect)
        {
            if (!Has("ui_logo_title"))
            {
                return false;
            }

            Image(rect, "ui_logo_title", Color.white);
            return true;
        }

        /// <summary>Month-card day scene, cover-fit to the screen.</summary>
        public static bool DayCard()
        {
            if (!Has("ui_menu_daycard"))
            {
                return false;
            }

            Cover(Tex("ui_menu_daycard"));
            return true;
        }

        /// <summary>M11 cutscene plate (640 x 360), cover-fit like the menu day scene.</summary>
        public static bool Story(string name)
        {
            Texture2D texture = StoryTex(name);
            if (texture == null)
            {
                return false;
            }

            Cover(texture);
            return true;
        }

        public static Texture2D StoryTex(string name)
        {
            if (!Active)
            {
                return null;
            }

            return Load(storyCache, storyLooked, StoryDir, name);
        }

        static void Cover(Texture2D texture)
        {
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            Fill(screen, ArtSpec.Ink2);
            float srcAspect = 640f / 360f;
            float dstAspect = screen.width / Mathf.Max(1f, screen.height);
            Rect dst = screen;
            if (dstAspect > srcAspect)
            {
                float w = screen.height * srcAspect;
                dst = new Rect((screen.width - w) * 0.5f, 0f, w, screen.height);
            }
            else
            {
                float h = screen.width / srcAspect;
                dst = new Rect(0f, (screen.height - h) * 0.5f, screen.width, h);
            }

            Blit(dst, texture, 0f, 0f, 1f, 1f, Color.white);
        }

        /// <summary>Ink veil so HUD text stays legible over the world / backdrop.</summary>
        public static void Veil(float alpha)
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(ArtSpec.Ink.r, ArtSpec.Ink.g, ArtSpec.Ink.b, alpha));
        }

        /// <summary>Procedural month-card stand-in: warm bands, ink frame, no PNG needed.</summary>
        public static void DayCardFallback()
        {
            float w = Screen.width;
            float h = Screen.height;
            float band = h * 0.30f;
            Fill(new Rect(0f, 0f, w, band), ArtSpec.Window);
            Fill(new Rect(0f, band, w, band * 0.6f), ArtSpec.Lamp);
            Fill(new Rect(0f, band * 1.6f, w, h - band * 1.6f), ArtSpec.Paper);
            Fill(new Rect(0f, 0f, w, 2f), ArtSpec.Ink);
            Fill(new Rect(0f, h - 2f, w, 2f), ArtSpec.Ink);
        }
    }
}
