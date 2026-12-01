using UnityEditor;
using UnityEngine;

namespace BorrowedShadow.EditorTools
{
    /// <summary>Music is long: stream it from disk instead of decoding whole tracks into memory.</summary>
    public class MusicImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').StartsWith("Assets/Audio/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.75f;
            importer.defaultSampleSettings = s;
            importer.loadInBackground = true;
        }

        /// <summary>Menu pictures: shown 1:1 by the UI, so no mipmaps and no power-of-two stretching.</summary>
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (path.StartsWith("Assets/Resources/Title/"))
            {
                // Title page: wallpaper and desk wood, tiled across the page.
                var tile = (TextureImporter)assetImporter;
                tile.textureType = TextureImporterType.Default;
                tile.mipmapEnabled = true;
                tile.wrapMode = path.Contains("wallpaper") || path.Contains("wood") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                tile.alphaIsTransparency = true;
                tile.filterMode = FilterMode.Trilinear;
                return;
            }
            if (path.StartsWith("Assets/Resources/Scroll/") || path.StartsWith("Assets/Resources/Hud/"))
            {
                // Level-select scroll: the paper strip is 2143 px wide and the roll 2101 px tall, so allow 4096.
                var scroll = (TextureImporter)assetImporter;
                scroll.textureType = TextureImporterType.Default;
                scroll.alphaIsTransparency = true;
                scroll.mipmapEnabled = !path.StartsWith("Assets/Resources/Hud/"); // nine-sliced HUD paper: no seams from mip bleeding
                scroll.npotScale = TextureImporterNPOTScale.None;
                scroll.maxTextureSize = 8192;   // the scroll is 6429 px wide (Real-ESRGAN x3, ArtSource/Scroll/paper_x3.png)
                scroll.wrapMode = TextureWrapMode.Clamp;
                scroll.filterMode = FilterMode.Trilinear;
                scroll.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (path.StartsWith("Assets/Resources/Cursor/") || path == "Assets/Resources/GoalLeaf.png" || path == "Assets/Resources/KidPin.png")
            {
                // Mouse cursor frames: drawn at about half their size, so keep mipmaps; no compression on the thin rim.
                var cursor = (TextureImporter)assetImporter;
                cursor.textureType = TextureImporterType.Default;
                cursor.alphaIsTransparency = true;
                cursor.mipmapEnabled = true;
                cursor.wrapMode = TextureWrapMode.Clamp;
                cursor.filterMode = FilterMode.Trilinear;
                cursor.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (!path.StartsWith("Assets/UI/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.GUI;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
        }
    }
}
