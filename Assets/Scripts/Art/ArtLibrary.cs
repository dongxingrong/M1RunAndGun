using System.Collections.Generic;
using UnityEngine;

namespace M0.Art
{
    /// <summary>
    /// Runtime sprite pipeline for the placeholder/final art folders (spec section 7).
    ///
    /// Files live one level below the spec tree, inside a Resources folder so they can be loaded
    /// without hand written .meta files:
    ///   Assets/Resources/Art/PH/PH_char_player_run_03.png
    ///   Assets/Resources/Art/Char/char_player_run_03.png
    /// Only the folder prefix changes; the file name formula is exactly the spec one, so dropping
    /// final art is still a pure "overwrite the PNG" operation.
    ///
    /// Sprites are rebuilt from the texture with the spec canvas, pivot and PPU=4, so import
    /// settings can never shift a character's feet or scale.
    /// </summary>
    public static class ArtLibrary
    {
        public struct Clip
        {
            public string Action;
            public int Frames;
            public float Fps;
            public bool Loop;

            public Clip(string action, int frames, float fps, bool loop)
            {
                Action = action;
                Frames = frames;
                Fps = fps;
                Loop = loop;
            }
        }

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Clip[]> clipTable = new Dictionary<string, Clip[]>();

        // Final is the shipping tier: the painted PNGs live in Resources and every getter falls
        // back to the placeholder / procedural path when a file is missing. The old default was
        // Placeholder, which is why a release build logged "frames loaded: 0" and drew the
        // procedural muzzle star instead of vfx_muzzle_*.png.
        static ArtQuality quality = ArtQuality.Final;

        public static int LoadedFrames { get; private set; }
        public static int MissingFrames { get; private set; }

        public static ArtQuality Quality
        {
            get { return quality; }
        }

        public static event System.Action QualityChanged;

        static ArtLibrary()
        {
            clipTable["player"] = new[]
            {
                new Clip("idle", 8, 12f, true),
                new Clip("walk", 8, 12f, true),
                new Clip("run", 8, 12f, true),
                new Clip("fire", 3, 24f, false),
                new Clip("fire_d0", 3, 24f, false),
                new Clip("fire_d1", 3, 24f, false),
                new Clip("fire_d2", 3, 24f, false),
                new Clip("fire_d3", 3, 24f, false),
                new Clip("fire_d4", 3, 24f, false),
                new Clip("fire_d5", 3, 24f, false),
                new Clip("fire_d6", 3, 24f, false),
                new Clip("fire_d7", 3, 24f, false),
                new Clip("reload", 4, 12f, false),
                new Clip("crouch", 2, 8f, true),
                new Clip("hurt", 2, 12f, false),
                new Clip("death", 8, 10f, false),
                new Clip("climb", 4, 12f, true),
                new Clip("hang", 2, 8f, true),
                new Clip("dash", 2, 18f, true)
            };

            Clip[] enemy =
            {
                new Clip("idle", 4, 8f, true),
                new Clip("walk", 6, 10f, true),
                new Clip("fire", 3, 24f, false),
                new Clip("hurt", 2, 12f, false),
                new Clip("death", 5, 10f, false),
                new Clip("crouch", 2, 8f, true)
            };

            clipTable["puppet"] = enemy;
            clipTable["spy"] = enemy;
            clipTable["ija"] = enemy;
            clipTable["ijaspy"] = enemy;

            clipTable["boss"] = new[]
            {
                new Clip("idle", 6, 8f, true),
                new Clip("walk", 6, 10f, true),
                new Clip("fire", 4, 20f, false),
                new Clip("hurt", 2, 12f, false),
                new Clip("death", 8, 10f, false),
                new Clip("roar", 4, 10f, true)
            };

            clipTable["dog"] = new[]
            {
                new Clip("idle", 4, 8f, true),
                new Clip("run", 8, 14f, true),
                new Clip("hurt", 2, 12f, false),
                new Clip("death", 4, 10f, false),
                new Clip("jump", 2, 10f, true)
            };
        }

        public static void SetQuality(ArtQuality value)
        {
            if (quality == value)
            {
                return;
            }

            quality = value;
            cache.Clear();
            LoadedFrames = 0;
            MissingFrames = 0;
            if (QualityChanged != null)
            {
                QualityChanged();
            }
        }

        public static ArtQuality Cycle()
        {
            SetQuality((ArtQuality)(((int)quality + 1) % 3));
            return quality;
        }

        public static Clip[] Clips(string unitId)
        {
            Clip[] clips;
            return clipTable.TryGetValue(unitId, out clips) ? clips : clipTable["puppet"];
        }

        public static int TotalFrames(string unitId)
        {
            int total = 0;
            Clip[] clips = Clips(unitId);
            for (int i = 0; i < clips.Length; i++)
            {
                total += clips[i].Frames;
            }

            return total;
        }

        /// <summary>Frame count for one action, 0 when the action is not authored for that unit.</summary>
        public static int FrameCount(string unitId, string action)
        {
            Clip[] clips = Clips(unitId);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].Action == action)
                {
                    return clips[i].Frames;
                }
            }

            return 0;
        }

        public static float ClipFps(string unitId, string action)
        {
            Clip[] clips = Clips(unitId);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].Action == action)
                {
                    return clips[i].Fps;
                }
            }

            return 12f;
        }

        public static bool ClipLoops(string unitId, string action)
        {
            Clip[] clips = Clips(unitId);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].Action == action)
                {
                    return clips[i].Loop;
                }
            }

            return true;
        }

        /// <summary>Canvas size of the unit in source pixels (spec section 3.1).</summary>
        public static Vector2 CanvasOf(string unitId)
        {
            switch (unitId)
            {
                case "boss":
                    return new Vector2(448f, 448f);
                case "dog":
                    return new Vector2(320f, 192f);
                default:
                    return new Vector2(320f, 320f);
            }
        }

        /// <summary>Pivot = bottom padding / canvas height, so feet land exactly on y = 318.</summary>
        public static Vector2 PivotOf(string unitId)
        {
            Vector2 canvas = CanvasOf(unitId);
            return new Vector2(0.5f, 32f / canvas.y);
        }

        /// <summary>Height of the unit silhouette in design units (spec section 2.1).</summary>
        public static float VisualHeight(string unitId)
        {
            switch (unitId)
            {
                case "boss":
                    return 96f;
                case "dog":
                    return 26f;
                case "ija":
                case "ijaspy":
                    return 58f;
                case "spy":
                    return 56f;
                case "puppet":
                    return 56f;
                default:
                    return 64f;
            }
        }

        public static Sprite Char(string unitId, string action, int index)
        {
            if (quality == ArtQuality.Procedural)
            {
                return null;
            }

            int count = FrameCount(unitId, action);
            if (count <= 0)
            {
                return null;
            }

            int frame = Mathf.Clamp(index, 0, count - 1);
            string name = "char_" + unitId + "_" + action + "_" + frame.ToString("00");
            Sprite sprite = Load(name, "Char", "PH_" + name);

            // Missing frame rule: reuse the previous frame, never jump the index.
            while (sprite == null && frame > 0)
            {
                frame--;
                name = "char_" + unitId + "_" + action + "_" + frame.ToString("00");
                sprite = Load(name, "Char", "PH_" + name);
            }

            return sprite;
        }

        public static Sprite Weapon(string weaponId)
        {
            if (quality == ArtQuality.Procedural)
            {
                return null;
            }

            string name = "weapon_" + weaponId;
            Sprite sprite = Load(name, "Weapon", "PH_" + name);
            return sprite;
        }

        // ---- environment / cover (M8) ---------------------------------------
        // Both have no PH silhouette: the procedural ArtDraw painter is the fallback, so they load
        // in Final *and* Placeholder. Procedural keeps the old M7 look.

        static readonly Dictionary<string, Sprite> envCache = new Dictionary<string, Sprite>();

        /// <summary>
        /// One 640 x 360 background layer. layer = sky / far / mid / play / fore / fx.
        /// Authored at 1 px = 1 u (PPU 1) with a bottom-left pivot; the play layer is the zone back
        /// wall, the other five feed the parallax stack. Returns null when the PNG is absent.
        /// </summary>
        public static Sprite Env(string zoneKey, string layer)
        {
            if (quality == ArtQuality.Procedural || string.IsNullOrEmpty(zoneKey))
            {
                return null;
            }

            string path = "Art/Env/env_" + zoneKey + "_" + layer + "_a";
            Sprite cached;
            if (envCache.TryGetValue(path, out cached))
            {
                return cached;
            }

            Texture2D texture = LoadTexture(path);
            Sprite sprite = null;
            if (texture != null)
            {
                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    Vector2.zero,
                    1f,
                    0u,
                    SpriteMeshType.FullRect);
                sprite.name = "env_" + zoneKey + "_" + layer;
            }

            envCache[path] = sprite;
            return sprite;
        }

        /// <summary>Cover silhouette size in design units, matches Tools/gen_env_cover_art.py.</summary>
        public static Vector2 CoverSize(string kind)
        {
            switch (kind)
            {
                case "metal":
                    return new Vector2(54f, 46f);
                case "masonry":
                    return new Vector2(64f, 56f);
                case "explosive":
                    return new Vector2(26f, 36f);
                default:
                    return new Vector2(60f, 40f);
            }
        }

        /// <summary>
        /// cover_{kind}_{state}.png at PPU 4, pivot bottom-left. state = intact / broken / ruined /
        /// debris. Null keeps the procedural ArtDraw.Crate / MetalPlate / StoneBlock / Barrel.
        /// </summary>
        public static Sprite Cover(string kind, string state)
        {
            if (quality == ArtQuality.Procedural)
            {
                return null;
            }

            string name = "cover_" + kind + "_" + state;
            string path = "Art/Cover/" + name;
            Sprite cached;
            if (envCache.TryGetValue(path, out cached))
            {
                return cached;
            }

            Texture2D texture = LoadTexture(path);
            Sprite sprite = null;
            if (texture != null)
            {
                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    Vector2.zero,
                    ArtSpec.PPU,
                    0u,
                    SpriteMeshType.FullRect);
                sprite.name = name;
            }

            envCache[path] = sprite;
            return sprite;
        }

        /// <summary>Cover tier id used by the file names.</summary>
        public static string CoverKind(M0.Sim.PropTier tier)
        {
            switch (tier)
            {
                case M0.Sim.PropTier.Metal:
                    return "metal";
                case M0.Sim.PropTier.Masonry:
                    return "masonry";
                case M0.Sim.PropTier.Explosive:
                    return "explosive";
                default:
                    return "wood";
            }
        }

        /// <summary>Weapon grip in canvas space: (5.0, 4.6) of a 32 x 16 u sheet, bottles centred.</summary>
        public static Vector2 WeaponPivot(string weaponId)
        {
            if (weaponId == "molotov")
            {
                return new Vector2(0.5f, 0.5f);
            }

            return new Vector2(5f / 32f, 4.6f / 16f);
        }

        // ---- VFX (spec 3.3 page D, 128 px cells, runtime pivot centre) --------
        // Every painted cell is 128 x 128 px and is rebuilt with PPU 4, so one cell spans 32 x 32
        // design units. The views divide the wanted world size by that span so a painted frame and
        // the procedural disc cover the same area. The old numbers (15 / 17 / 24 / 27 / 30.5 /
        // 31.5) did not match the files: sparks were drawn 2.1x, the blood flash 1.9x and the
        // muzzle 1.3x too large. VfxUnit reads the span from the sprite itself (M12 hotfix).
        public const float VfxCellU = 32.0f;
        public const float VfxFlashU = VfxCellU;
        public const float VfxSplatU = VfxCellU;
        public const float VfxPoolU = VfxCellU;
        public const float VfxMuzzleU = VfxCellU;
        public const float VfxSparkU = VfxCellU;
        public const float VfxExplosionU = VfxCellU;

        /// <summary>
        /// Design-unit width of a VFX sprite; falls back to the authored cell size when the sprite
        /// is missing so the procedural path keeps a sane divisor too.
        /// </summary>
        public static float VfxUnit(Sprite sprite)
        {
            if (sprite == null)
            {
                return VfxCellU;
            }

            float width = sprite.bounds.size.x;
            return width > 0.01f ? width : VfxCellU;
        }

        /// <summary>
        /// Final-only VFX cell. There is no placeholder counterpart: a null result keeps the
        /// procedural disc/spat pipeline of BloodView / FxView / ParticleFx alive.
        /// </summary>
        public static Sprite Vfx(string name)
        {
            if (quality != ArtQuality.Final)
            {
                return null;
            }

            string path = "Art/VFX/" + name;
            Sprite cached;
            if (cache.TryGetValue(path, out cached))
            {
                return cached;
            }

            Texture2D texture = LoadTexture(path);
            Sprite sprite = null;
            if (texture != null)
            {
                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    ArtSpec.PPU,
                    0u,
                    SpriteMeshType.FullRect);
                sprite.name = name;
                LoadedFrames++;
            }
            else
            {
                MissingFrames++;
            }

            cache[path] = sprite;
            return sprite;
        }

        /// <summary>Final first, placeholder second, null last (the view then keeps drawing quads).</summary>
        static Sprite Load(string name, string category, string placeholder)
        {
            string path = null;
            if (quality == ArtQuality.Final)
            {
                path = "Art/" + category + "/" + name;
                Sprite final = LoadSprite(path, name, category);
                if (final != null)
                {
                    return final;
                }
            }

            if (quality == ArtQuality.Procedural)
            {
                return null;
            }

            path = "Art/PH/" + placeholder;
            return LoadSprite(path, placeholder, "PH");
        }

        static Sprite LoadSprite(string resourcePath, string name, string category)
        {
            Sprite cached;
            if (cache.TryGetValue(resourcePath, out cached))
            {
                return cached;
            }

            Texture2D texture = LoadTexture(resourcePath);
            Sprite sprite = null;
            if (texture != null)
            {
                string trimmed = name.StartsWith("PH_") ? name.Substring(3) : name;
                bool isWeapon = trimmed.StartsWith("weapon_");
                Vector2 pivot = isWeapon
                    ? WeaponPivot(trimmed.Substring(7))
                    : PivotOf(UnitOf(name));
                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    pivot,
                    ArtSpec.PPU,
                    0u,
                    SpriteMeshType.FullRect);
                sprite.name = name;
                LoadedFrames++;
            }
            else
            {
                MissingFrames++;
            }

            cache[resourcePath] = sprite;
            return sprite;
        }

        static string UnitOf(string name)
        {
            // PH_char_player_run_03 / char_boss_idle_00 / weapon_mp18
            string[] parts = name.Split('_');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (parts[i] == "char")
                {
                    return parts[i + 1];
                }
            }

            return "player";
        }

        static Texture2D LoadTexture(string resourcePath)
        {
            Texture2D texture = Resources.Load<Texture2D>(resourcePath);
            if (texture == null)
            {
                Sprite spriteAsset = Resources.Load<Sprite>(resourcePath);
                if (spriteAsset != null)
                {
                    texture = spriteAsset.texture;
                }
            }

            if (texture != null)
            {
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
            }

            return texture;
        }
    }
}
