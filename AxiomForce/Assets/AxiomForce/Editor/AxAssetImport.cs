using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Applies the original import rules to every asset under
    /// <see cref="ResourcesAssetsRoot"/>, the Unity copy of the original's <c>app://assets/</c>.
    /// </summary>
    /// <remarks>
    /// <para>The original stores almost no per-file choice in its <c>.import</c> files for this project: every
    /// texture is lossless with the alpha border fixed, no clip loops (loops are set in code), and the
    /// only varying flag is mipmaps, which the original's default Linear filter never samples. So the rules are
    /// table-free: they follow from what the original actually draws.</para>
    /// <para>Textures: Sprite, 100 px per unit, centre pivot, Full Rect mesh, Bilinear (the original's default
    /// canvas filter is Linear, not Nearest), no mipmaps, uncompressed, Alpha Is Transparency (the original's
    /// <c>fix_alpha_border</c>), clamp wrap, never resized (max 8192, no power-of-two scaling).
    /// Textures that original draws with Nearest filtering are listed in <see cref="PointFilteredPaths"/>.</para>
    /// <para>Audio: the sample count is preserved (original sample rate, no forced mono) so clip length
    /// matches the original; long files stream, shorter ones stay compressed in memory, WAVs stay PCM.</para>
    /// <para>The postprocessor runs on first import and on every re-import, so settings cannot drift.
    /// <see cref="Apply"/> forces a re-import of the whole folder.</para>
    /// </remarks>
    public class AxAssetImport : AssetPostprocessor
    {
        /// <summary>Unity folder that mirrors the original's <c>app://assets/</c>; <c>app://assets/x</c> is <c>Resources/assets/x</c>.</summary>
        public const string ResourcesAssetsRoot = "Assets/AxiomForce/Resources/assets/";

        /// <summary>Pixels per Unity unit: 100 game pixels are one unit (see PixelSpace).</summary>
        public const float PixelsPerUnit = 100f;

        /// <summary>Largest texture side Unity may keep. The biggest the original image is 4608 px wide.</summary>
        public const int MaxTextureSize = 8192;

        /// <summary>Audio files larger than this are streamed from disk instead of held in memory.</summary>
        public const long StreamingThresholdBytes = 1_000_000;

        /// <summary>
        /// Paths (relative to <see cref="ResourcesAssetsRoot"/>, forward slashes, lower case) of textures that
        /// The original ONLY ever draws with <c>TextureFilterEnum.Nearest</c>, imported with Point filtering. Empty on
        /// purpose. In the original the filter belongs to the node that draws, not to the file: the same scene draws
        /// the level backdrop Nearest (CodeLevel sets it) and the player and HUD Linear, and a texture can be
        /// drawn both ways. Unity's import filter is per texture, so it cannot express that. Textures
        /// therefore import with the original's default (Bilinear), and Phase 5's sprite layer gives the
        /// Nearest draw sites (CodeLevel, the *Visual classes, WorldHostile, PalaceSentry, GenePod, ...) a
        /// material that samples with a point sampler. Use this set only for a texture proven to be Nearest everywhere.
        /// </summary>
        public static readonly HashSet<string> PointFilteredPaths = new();

        /// <summary>True when <paramref name="assetPath"/> is inside the original asset mirror.</summary>
        public static bool IsGameAsset(string assetPath) =>
            assetPath.StartsWith(ResourcesAssetsRoot, StringComparison.OrdinalIgnoreCase);

        /// <summary>Unity calls this before importing a texture; applies the sprite rules above.</summary>
        private void OnPreprocessTexture()
        {
            if (!IsGameAsset(assetPath)) return;
            ConfigureTexture((TextureImporter)assetImporter, assetPath);
        }

        /// <summary>Unity calls this before importing an audio clip; applies the length-preserving rules above.</summary>
        private void OnPreprocessAudio()
        {
            if (!IsGameAsset(assetPath)) return;
            ConfigureAudio((AudioImporter)assetImporter, assetPath);
        }

        /// <summary>
        /// Marker the SpriteFrames converter writes to <c>TextureImporter.userData</c> when it slices an
        /// atlas into several sprites. Only a marked texture stays in Multiple mode; every other texture
        /// is one Single sprite. (The 2D template's default preset starts new textures as Multiple, so the
        /// current mode cannot be trusted to mean "sliced on purpose".)
        /// </summary>
        public const string SlicedMarker = "axiomforce:sliced";

        /// <summary>
        /// Sets every texture rule on <paramref name="importer"/>. A texture marked with
        /// <see cref="SlicedMarker"/> keeps its slices; every other texture becomes a Single sprite.
        /// </summary>
        public static void ConfigureTexture(TextureImporter importer, string assetPath)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = importer.userData == SlicedMarker
                ? SpriteImportMode.Multiple
                : SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteExtrude = 0;
            importer.SetTextureSettings(settings);

            string relative = assetPath.Substring(ResourcesAssetsRoot.Length).ToLowerInvariant();
            bool glyph = IsInputGlyph(relative);
            importer.filterMode = glyph ? FilterMode.Trilinear :
                PointFilteredPaths.Contains(relative) ? FilterMode.Point : FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = glyph;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.crunchedCompression = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = MaxTextureSize;
            importer.isReadable = false;
            importer.streamingMipmaps = false;
        }

        /// <summary>Only the prompt glyph textures follow the original's LinearWithMipmaps draw path.</summary>
        public static bool IsInputGlyph(string relative) =>
            relative.StartsWith("ui/input_prompts/", StringComparison.OrdinalIgnoreCase) &&
            relative.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

        /// <summary>Reimports prompt glyphs without regenerating unrelated the original assets.</summary>
        public static void ApplyInputGlyphs() => AssetDatabase.ImportAsset(ResourcesAssetsRoot + "ui/input_prompts",
            ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

        /// <summary>Sets every audio rule on <paramref name="importer"/>.</summary>
        public static void ConfigureAudio(AudioImporter importer, string assetPath)
        {
            long bytes = new System.IO.FileInfo(assetPath).Length;
            bool isWav = assetPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
            bool wardlineScore = assetPath.Contains("/assets/music/wardline/", StringComparison.Ordinal);
            bool streams = wardlineScore || bytes > StreamingThresholdBytes;

            importer.forceToMono = false;
            importer.ambisonic = false;
            importer.loadInBackground = false;

            var s = importer.defaultSampleSettings;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.loadType = streams ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = isWav ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            s.quality = wardlineScore ? 0.65f : 1f;
            s.preloadAudioData = !streams;
            importer.defaultSampleSettings = s;
        }

        /// <summary>
        /// Re-imports every asset under the original mirror with the current rules. Safe to repeat.
        /// Run with <c>unity command script eval 'AxiomForce.Editor.AxAssetImport.Apply();'</c>.
        /// </summary>
        public static void Apply()
        {
            AssetDatabase.ImportAsset(ResourcesAssetsRoot.TrimEnd('/'),
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            Debug.Log("AxiomForce AxAssetImport applied.");
        }

        /// <summary>
        /// The whole Phase 4 import in order: apply the import rules, create
        /// the TMP font assets, and rebuild the path index. Safe to repeat.
        /// Run with <c>unity command script eval 'AxiomForce.Editor.AxAssetImport.ApplyAll();'</c>.
        /// </summary>
        public static void ApplyAll()
        {
            Apply();
            AxFontAssets.CreateAll();
            AssetIndexBuilder.Rebuild();
        }
    }
}
