using UnityEditor;
using UnityEngine;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Import settings for the drawn artwork in Resources/ElectricRide/Art: keep the
    /// original size (no power-of-two rescale), clamp the edges, no mipmaps for the
    /// full-screen images and icons, mipmaps for the shop signs seen in 3D.
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/ElectricRide/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool screen = file.StartsWith("loading") || file.StartsWith("logo") || file.StartsWith("ui_");
            bool logo = file.StartsWith("logo");
            importer.textureType = logo ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (logo) importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            // floors tile across a shop; everything else is a single picture
            importer.wrapMode = file.StartsWith("floor_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = !screen;
            importer.alphaIsTransparency = file.StartsWith("logo") || file.StartsWith("ui_");
            importer.sRGBTexture = true;
            importer.maxTextureSize = 2048;
            importer.textureCompression = screen ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = screen ? 1 : file.StartsWith("floor_") ? 8 : 4;
        }
    }
}
