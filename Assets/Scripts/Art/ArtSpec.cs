using UnityEngine;

namespace M0.Art
{
    /// <summary>Quality tier of the sprite pipeline. Final falls back to Placeholder, then Procedural.</summary>
    public enum ArtQuality
    {
        Procedural = 0,
        Placeholder = 1,
        Final = 2
    }

    /// <summary>
    /// Single source of truth for the art direction (GGC-Art v1.0 section 0 and 1).
    /// Design canvas is 640x360 with Y pointing down and the ground line at y = 318; the runtime
    /// world uses 1 Unity unit = 1 design unit (u) with Y up, so UnityY = 318 - designY.
    /// </summary>
    public static class ArtSpec
    {
        // ---- global constants -------------------------------------------------
        public const float CanvasW = 640f;
        public const float CanvasH = 360f;
        public const float GroundDesignY = 318f;
        public const float PPU = 4f;

        public const float LineOuter = 2.4f;
        public const float LineStruct = 1.4f;
        public const float LineDetail = 0.9f;

        public const float SafeEdge = 12f;
        public const float PanicW = 190f;
        public const float PanicH = 120f;

        public const int DecalCap = 24;

        // Parallax factors, only these six values are allowed (section 4).
        public const float ParallaxSky = 0f;
        public const float ParallaxFar = 0.18f;
        public const float ParallaxMid = 0.42f;
        public const float ParallaxPlay = 1f;
        public const float ParallaxFore = 1.25f;
        public const float ParallaxFx = 0.5f;

        /// <summary>Design-space (Y down) to world-space (Y up) conversion.</summary>
        public static float WorldY(float designY)
        {
            return GroundDesignY - designY;
        }

        // ---- section 1 palette ------------------------------------------------
        // 1.1 ink and paper
        public static readonly Color Ink = Hex("14100E");
        public static readonly Color Ink2 = Hex("2A211C");
        public static readonly Color Paper = Hex("F3E5CB");
        public static readonly Color Paper2 = Hex("D9C6A6");
        public static readonly Color WhiteHot = Hex("FFF6DC");

        // 1.2 sky and distance
        public static readonly Color Sky0 = Hex("08232A");
        public static readonly Color Sky1 = Hex("12424A");
        public static readonly Color Sky2 = Hex("256A67");
        public static readonly Color Far = Hex("2C6568");
        public static readonly Color Moon = Hex("FBF0CE");

        // 1.3 building materials
        public static readonly Color Brick = Hex("7A3B32");
        public static readonly Color BrickLt = Hex("9A5448");
        public static readonly Color BrickDk = Hex("4E241F");
        public static readonly Color Plaster = Hex("A8804F");
        public static readonly Color Wood = Hex("8A5A32");
        public static readonly Color WoodLt = Hex("B47C48");
        public static readonly Color Iron = Hex("3E454E");
        public static readonly Color Brass = Hex("D9A441");
        public static readonly Color Jade = Hex("2E8C74");
        public static readonly Color Lantern = Hex("D8382B");

        // 1.4 light and accents
        public static readonly Color Lamp = Hex("F6C877");
        public static readonly Color Window = Hex("FFE3A8");
        public static readonly Color Crimson = Hex("C8322B");
        public static readonly Color Gold = Hex("E8B44A");

        // 1.5 factions
        public static readonly Color PlayerBase = Hex("35525F");
        public static readonly Color PlayerLt = Hex("4E7488");
        public static readonly Color PlayerDk = Hex("243844");
        public static readonly Color PuppetBase = Hex("5F6A73");
        public static readonly Color PuppetLt = Hex("7A848C");
        public static readonly Color PuppetDk = Hex("414A52");
        public static readonly Color SpyBase = Hex("4A5748");
        public static readonly Color SpyLt = Hex("63705E");
        public static readonly Color SpyDk = Hex("333E32");
        public static readonly Color IjaBase = Hex("8A7A4E");
        public static readonly Color IjaLt = Hex("A69463");
        public static readonly Color IjaDk = Hex("665A38");
        public static readonly Color IjaSpyBase = Hex("3E4A36");
        public static readonly Color IjaSpyLt = Hex("55624A");
        public static readonly Color IjaSpyDk = Hex("2A3325");
        public static readonly Color BossBase = Hex("E4D5B4");
        public static readonly Color BossLt = Hex("F3E5CB");
        public static readonly Color BossDk = Hex("B3A585");
        public static readonly Color Skin = Hex("EBB98D");
        public static readonly Color SkinDk = Hex("C98D66");
        public static readonly Color RotBase = Hex("8A9B6A");
        public static readonly Color RotDk = Hex("6B7A50");
        public static readonly Color RotEye = Hex("FF6A44");

        // 1.6 blood and effects
        public static readonly Color Blood = Hex("B01B1B");
        public static readonly Color BloodLt = Hex("E23B2E");
        public static readonly Color BloodDk = Hex("6E0E0E");
        public static readonly Color Splat = Hex("8E1117");
        public static readonly Color Smoke = Hex("8C7E6C");

        /// <summary>Parses "#RRGGBB" into an opaque sRGB colour.</summary>
        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex))
            {
                return Color.white;
            }

            string value = hex[0] == '#' ? hex.Substring(1) : hex;
            int packed = 0;
            for (int i = 0; i < value.Length; i++)
            {
                packed = (packed << 4) | Nibble(value[i]);
            }

            if (value.Length == 6)
            {
                return new Color(
                    ((packed >> 16) & 0xFF) / 255f,
                    ((packed >> 8) & 0xFF) / 255f,
                    (packed & 0xFF) / 255f,
                    1f);
            }

            return new Color(
                ((packed >> 24) & 0xFF) / 255f,
                ((packed >> 16) & 0xFF) / 255f,
                ((packed >> 8) & 0xFF) / 255f,
                (packed & 0xFF) / 255f);
        }

        static int Nibble(char c)
        {
            if (c >= '0' && c <= '9')
            {
                return c - '0';
            }

            if (c >= 'a' && c <= 'f')
            {
                return c - 'a' + 10;
            }

            if (c >= 'A' && c <= 'F')
            {
                return c - 'A' + 10;
            }

            return 0;
        }

        /// <summary>Faction colour triple used by the procedural fallback and by placeholder art.</summary>
        public struct Faction
        {
            public Color Base;
            public Color Light;
            public Color Dark;
        }

        public static Faction FactionOf(string unitId)
        {
            Faction f = new Faction();
            switch (unitId)
            {
                case "player":
                    f.Base = PlayerBase;
                    f.Light = PlayerLt;
                    f.Dark = PlayerDk;
                    break;
                case "puppet":
                    f.Base = PuppetBase;
                    f.Light = PuppetLt;
                    f.Dark = PuppetDk;
                    break;
                case "spy":
                    f.Base = SpyBase;
                    f.Light = SpyLt;
                    f.Dark = SpyDk;
                    break;
                case "ija":
                    f.Base = IjaBase;
                    f.Light = IjaLt;
                    f.Dark = IjaDk;
                    break;
                case "ijaspy":
                    f.Base = IjaSpyBase;
                    f.Light = IjaSpyLt;
                    f.Dark = IjaSpyDk;
                    break;
                case "boss":
                    f.Base = BossBase;
                    f.Light = BossLt;
                    f.Dark = BossDk;
                    break;
                case "dog":
                    f.Base = RotBase;
                    f.Light = RotDk;
                    f.Dark = RotDk;
                    break;
                default:
                    f.Base = PuppetBase;
                    f.Light = PuppetLt;
                    f.Dark = PuppetDk;
                    break;
            }

            return f;
        }
    }
}
