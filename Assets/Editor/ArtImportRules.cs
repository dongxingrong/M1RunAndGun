using UnityEditor;
using UnityEngine;

namespace M0.EditorTools
{
    /// <summary>
    /// Applies the sprite import contract from spec 3.2 to everything under Assets/Resources/Art:
    /// PPU 4, Single sprite, Full Rect mesh, no mip maps, Bilinear, Clamp, uncompressed, and the
    /// per category custom pivot (bottom padding / canvas height). Replacing a placeholder PNG with
    /// final art therefore needs no manual re-import step.
    /// </summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string path = assetPath.Replace('\\', '/');
            if (path.IndexOf("Assets/Resources/Art/", System.StringComparison.Ordinal) != 0)
            {
                return;
            }

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            string file = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            // Background layers are authored at 1 px = 1 u; characters / cover at PPU 4.
            importer.spritePixelsPerUnit = file.StartsWith("env_", System.StringComparison.Ordinal) ? 1f : 4f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.alphaIsTransparency = true;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = PivotFor(path);
            importer.SetTextureSettings(settings);
        }

        static Vector2 PivotFor(string path)
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (file.StartsWith("ui_", System.StringComparison.Ordinal))
            {
                // M9 skin is drawn by IMGUI; centred pivot keeps the sprite asset usable too
                return new Vector2(0.5f, 0.5f);
            }

            if (file.StartsWith("env_", System.StringComparison.Ordinal)
                || file.StartsWith("cover_", System.StringComparison.Ordinal))
            {
                // layers and cover silhouettes grow up/right from the ground contact point
                return Vector2.zero;
            }

            if (file.StartsWith("vfx_", System.StringComparison.Ordinal))
            {
                // effect cells are centred and positioned by the views, never by their feet
                return new Vector2(0.5f, 0.5f);
            }

            if (file.IndexOf("_boss_", System.StringComparison.Ordinal) >= 0)
            {
                return new Vector2(0.5f, 32f / 448f);
            }

            if (file.IndexOf("_dog_", System.StringComparison.Ordinal) >= 0)
            {
                return new Vector2(0.5f, 32f / 192f);
            }

            if (file.StartsWith("weapon_", System.StringComparison.Ordinal))
            {
                // guns grip at (5.0, 4.6) of the 32 x 16 u sheet, the bottle is centred
                return file == "weapon_molotov"
                    ? new Vector2(0.5f, 0.5f)
                    : new Vector2(5f / 32f, 4.6f / 16f);
            }

            return new Vector2(0.5f, 32f / 320f);
        }
    }
}
