using UnityEngine;

namespace M0.Art
{
    /// <summary>
    /// M11 UI typeface loader: GGC Press, a month-card / letterpress Latin built from the same
    /// 5 x 7 skeleton as the painted signage (Tools/gen_m11_font.py).
    ///
    /// The face is only used while the art tier is Placeholder or Final. ArtQuality.Procedural
    /// (F3) returns null so every caller keeps Unity's built-in font, exactly like UiSkin drops
    /// its PNGs. Missing file also returns null, so a stripped Resources folder still boots.
    /// </summary>
    public static class UiFont
    {
        const string ResourcePath = "Fonts/GgcPress";

        static Font font;
        static ArtQuality loaded = (ArtQuality)(-1);

        /// <summary>True while the custom face is available for the current art tier.</summary>
        public static bool Available
        {
            get { return Load() != null; }
        }

        /// <summary>Custom face, or null when F3 is Procedural / the TTF is absent.</summary>
        public static Font Load()
        {
            if (ArtLibrary.Quality == ArtQuality.Procedural)
            {
                return null;
            }

            if (loaded != ArtLibrary.Quality)
            {
                loaded = ArtLibrary.Quality;
                font = Resources.Load<Font>(ResourcePath);
            }

            return font;
        }

        /// <summary>Applies the face to a style. Returns false when the caller must keep the default.</summary>
        public static bool Apply(GUIStyle style)
        {
            Font face = Load();
            if (style == null || face == null)
            {
                return false;
            }

            style.font = face;
            return true;
        }
    }
}
