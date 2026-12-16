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

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 4f;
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
            if (file.IndexOf("_boss_", System.StringComparison.Ordinal) >= 0)
            {
                return new Vector2(0.5f, 32f / 448f);
            }

            if (file.IndexOf("_dog_", System.StringComparison.Ordinal) >= 0)
            {
                return new Vector2(0.5f, 32f / 192f);
            }

            if (file.IndexOf("weapon_", System.StringComparison.Ordinal) >= 0)
            {
                return new Vector2(0.172f, 0.328f);
            }

            return new Vector2(0.5f, 32f / 320f);
        }
    }
}
